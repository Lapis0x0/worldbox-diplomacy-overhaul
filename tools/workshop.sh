#!/bin/bash
# 用 SteamCMD 更新创意工坊物品：上传发布包里的文件、封面，更新说明取更新日志这个版本的一节。
# 标题、简介、可见性不动，简介在网页上改。
#   tools/workshop.sh          外交大修
#   tools/workshop.sh perf     性能大修。packages/performance-overhaul/workshop_id 为空时新建物品（设为私密），
#                              把新 ID 写进这个文件，提交它
#   加 --cover                 只换封面（仓库里的 preview.png），不上传文件、不加更新说明。
#                              发版之间换封面用这个：整包重推会把还没发版的代码顶着旧版本号推给订阅者
# Steam 账号名放在 bin/steam_user；登录状态由 SteamCMD 缓存，第一次要在终端里手动登录：
#   HOME=~/.steamcmd steamcmd +login <账号名> +quit
# macOS 上 SteamCMD 默认和 Steam 客户端共用 ~/Library/Application Support/Steam，
# 客户端一启动就会清掉 SteamCMD 的登录缓存，所以给它单独的 HOME
set -euo pipefail
cd "$(dirname "$0")/.."

fail() { echo "✗ $*" >&2; exit 1; }

app_id=1206560          # WorldBox
target=""
cover_only=""
for arg in "$@"; do
  case "$arg" in
    --cover) cover_only=1 ;;
    *) target="$arg" ;;
  esac
done
case "$target" in
  "")
    item_id=3817246294  # 外交大修
    mod_dir=.
    changelog=CHANGELOG.md
    package=tools/package.sh
    folder=DiplomacyOverhaul
    title=""
    ;;
  perf)
    id_file=packages/performance-overhaul/workshop_id
    item_id=$([ -f "$id_file" ] && tr -d '[:space:]' < "$id_file" || true)
    mod_dir=packages/performance-overhaul
    changelog=$mod_dir/CHANGELOG.md
    package=tools/package-perf.sh
    folder=PerformanceOverhaul
    title="Performance Overhaul 性能大修"
    ;;
  *) fail "用法：tools/workshop.sh [perf] [--cover]" ;;
esac

command -v steamcmd >/dev/null || fail "没装 SteamCMD：brew install --cask steamcmd"
[ -s bin/steam_user ] || fail "bin/steam_user 里没有 Steam 账号名"
user=$(tr -d '[:space:]' < bin/steam_user)
steam_home="$HOME/.steamcmd"
mkdir -p "$steam_home"

if [ -n "$cover_only" ]; then
  [ -n "$item_id" ] || fail "还没有创意工坊物品"
  preview="$(cd "$mod_dir" && pwd)/preview.png"
  [ -f "$preview" ] || fail "没有 $preview"
  stage="$(mktemp -d)"
  trap 'rm -rf "$stage"' EXIT
  printf '"workshopitem"\n{\n\t"appid"\t"%s"\n\t"publishedfileid"\t"%s"\n\t"previewfile"\t"%s"\n}\n' "$app_id" "$item_id" "$preview" > "$stage/item.vdf"
  log="$stage/steamcmd.log"
  HOME="$steam_home" steamcmd +@NoPromptForPassword 1 +login "$user" +workshop_build_item "$stage/item.vdf" +quit 2>&1 | tee "$log" | grep -E "Uploading|Success|ERROR|FAILED|Failed|failed" || true
  grep -q "Success" "$log" || { tail -20 "$log" >&2; fail "上传没成功"; }
  echo "✓ 已换封面：https://steamcommunity.com/sharedfiles/filedetails/?id=$item_id"
  exit 0
fi

version=$(python3 -c 'import json, sys; print(json.load(open(sys.argv[1], encoding="utf-8"))["version"])' "$mod_dir/mod.json")
notes=$(tools/release-notes.sh "$version" "$changelog")
[ -n "$notes" ] || fail "$changelog 里没有 $version 的说明"
echo "版本 $version"

stage="$(mktemp -d)"
trap 'rm -rf "$stage"' EXIT
zip=$($package "$stage")
unzip -q "$zip" -d "$stage"
content="$stage/$folder"
[ -f "$content/mod.json" ] || fail "发布包里没有 mod.json"

# 新建物品：ID 填 0，带上标题，可见性设为私密，简介在网页上写好再公开
new=""
if [ -z "$item_id" ]; then
  new=1
  item_id=0
  echo "还没有创意工坊物品，新建一个（私密）"
fi

vdf="$stage/item.vdf"
CONTENT="$content" PREVIEW="$content/preview.png" NOTES="$notes" APP="$app_id" ITEM="$item_id" TITLE="$title" NEW="$new" python3 - > "$vdf" <<'PY'
import os
import re
# SteamCMD 解析 VDF 不认反斜杠转义，遇到直引号就当字符串结束：说明里的直引号成对换成弯引号
def curly(s): return re.sub(r'"([^"\n]*)"', '“\\1”', s).replace('"', '”')
def q(s): return '"' + curly(s) + '"'
fields = [("appid", os.environ["APP"]), ("publishedfileid", os.environ["ITEM"]),
          ("contentfolder", os.environ["CONTENT"]), ("previewfile", os.environ["PREVIEW"]),
          ("changenote", os.environ["NOTES"])]
if os.environ["NEW"]:
    fields += [("title", os.environ["TITLE"]), ("visibility", "2")]
print('"workshopitem"\n{')
for k, v in fields: print(f'\t{q(k)}\t{q(v)}')
print('}')
PY

log="$stage/steamcmd.log"
# 登录状态失效时直接报错，不停在输入密码的提示上
HOME="$steam_home" steamcmd +@NoPromptForPassword 1 +login "$user" +workshop_build_item "$vdf" +quit 2>&1 | tee "$log" | grep -E "Uploading|Success|ERROR|FAILED|Failed|failed|PublishFileID" || true
grep -q "Success" "$log" || { tail -20 "$log" >&2; fail "上传没成功"; }

if [ -n "$new" ]; then
  item_id=$(grep -oE "PublishFileID[^0-9]*[0-9]+" "$log" | grep -oE "[0-9]+$" | tail -1)
  [ -n "$item_id" ] || fail "上传成功了，但日志里找不到新物品的 ID，去创意工坊「我的作品」里找，写进 $id_file"
  echo "$item_id" > "$id_file"
  echo "✓ 新物品 $item_id 已写进 $id_file，记得提交"
fi
echo "✓ 已更新创意工坊：https://steamcommunity.com/sharedfiles/filedetails/?id=$item_id"
