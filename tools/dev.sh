#!/bin/bash
# 给正在运行的游戏发一批开发命令（列表见 Code/Perf/Dev/Dev.cs，执行规则见 Batch.cs），等执行完后打印这次的输出。
# 用法：tools/dev.sh "load bin/bench/saves/tamriel_910" "years 10" "parl blocs all"
# 世界默认停着，只有 years、run、measure、watch 让它走。一条失败整批中止，返回 1；已有一批在跑返回 2。
# 中断这个脚本（Ctrl-C、被杀）游戏会取消这一批。进度（@year）打在标准错误。相对路径按仓库根目录解析
set -euo pipefail
cd "$(dirname "$0")/.."
root="$PWD"
dir="bin/dev"
pgrep -qx WorldBox || { echo "✗ 游戏没有在运行" >&2; exit 1; }
mkdir -p "$dir"
touch "$dir/out.log"
token="t$(date +%s)$RANDOM"
tmp="$dir/cmd.$token"
done=0
{
  echo "batch $token"
  for c in "$@"; do
    if [[ "$c" == load\ * && "${c#load }" != /* ]]; then c="load $root/${c#load }"; fi
    if [[ "$c" == save\ * && "${c#save }" != /* ]]; then c="save $root/${c#save }"; fi
    echo "$c"
  done
} > "$tmp"

# 没等到结果就退出：收回还没被取走的命令，取走了就让游戏取消
leave() {
  local rc=$?
  if [ -f "$dir/cmd.txt" ] && [ "$tmp" -ef "$dir/cmd.txt" ]; then rm -f "$dir/cmd.txt"
  elif [ "$done" = 0 ]; then echo "$token" > "$dir/cancel.tmp" && mv "$dir/cancel.tmp" "$dir/cancel"; fi
  rm -f "$tmp"
  exit "$rc"
}
trap leave EXIT
trap 'exit 130' INT
trap 'exit 143' TERM HUP

start=$(wc -l < "$dir/out.log")
touch "$dir/alive"
# 硬链接在目标已存在时失败：两个脚本同时发不会互相盖掉
if ! ln "$tmp" "$dir/cmd.txt" 2>/dev/null; then
  done=1
  echo "✗ 上一批命令还没被游戏取走（$dir/cmd.txt）" >&2; exit 2
fi

new() { tail -n +$((start + 1)) "$dir/out.log"; }
timeout="${DEV_TIMEOUT:-900}"   # 没有新输出的时长
waited=0
lines=$start
while :; do
  now=$(wc -l < "$dir/out.log")
  if [ "$now" -ne "$lines" ]; then
    tail -n +$((lines + 1)) "$dir/out.log" | head -n $((now - lines)) | grep "^@year" >&2 || true
    lines=$now; waited=0
    new | grep -qE "^@(done|failed|busy) $token" && break
  fi
  if ! pgrep -qx WorldBox; then done=1; new; echo "✗ 游戏退出了" >&2; exit 1; fi
  if [ "$waited" -ge "$timeout" ]; then new; echo "✗ $timeout 秒没有新输出，取消" >&2; exit 1; fi
  touch "$dir/alive"
  sleep 1; waited=$((waited + 1))
done
done=1
new | grep -vE "^@(batch|done|failed|busy) $token" || true
if new | grep -q "^@busy $token"; then echo "✗ 游戏正在跑另一批命令"; exit 2; fi
if why=$(new | grep "^@failed $token"); then echo "✗ 中止：${why#@failed "$token" }"; exit 1; fi
