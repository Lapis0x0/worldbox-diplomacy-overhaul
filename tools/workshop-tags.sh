#!/bin/bash
# 查看或修改创意工坊物品的标签，不上传文件，不动标题、简介和封面。
# SteamCMD 会忽略 tags 字段，网页也没有入口，所以借本机已登录的 Steam 客户端提交。
#   tools/workshop-tags.sh                         查看外交大修的标签
#   tools/workshop-tags.sh perf                    查看性能大修的标签
#   tools/workshop-tags.sh [perf] --apply 标签...  整组替换标签，没列出的旧标签会被移除
# SteamCMD 登录同一账号（tools/workshop.sh）会把客户端挤下线且不自动重连，需要先在客户端里重新连接。
# 可用标签见 NML 上传窗口：Mod（必须有，NML 靠它搜索）、Gameplay、Civilizations、UI & QoL 等
set -euo pipefail
cd "$(dirname "$0")/.."

item_id=3817246294
if [ "${1:-}" = perf ]; then
  item_id=$(tr -d '[:space:]' < packages/performance-overhaul/workshop_id)
  shift
fi
pgrep -q steam_osx || { echo "✗ 先启动并登录 Steam" >&2; exit 1; }

dotnet=$(command -v dotnet || echo "$HOME/.dotnet/dotnet")
library="$HOME/Library/Application Support/Steam/steamapps/common/worldbox-native/worldbox.app/Contents/PlugIns/libsteam_api.bundle"
project=packages/workshop-tags
"$dotnet" build "$project" -nologo -v q -o bin/workshop-tags >/dev/null || { "$dotnet" build "$project" -nologo -v q -o bin/workshop-tags; exit 1; }
# .NET 在 macOS 上设的环境变量原生库读不到，App ID 从这里传入
SteamAppId=1206560 SteamGameId=1206560 "$dotnet" bin/workshop-tags/WorkshopTags.dll "$library" "$item_id" "$@"
