#!/bin/bash
# 启动 / 退出 / 重启游戏，等到模组加载完成（开发用）
# 用法：tools/game.sh start|stop|restart|status
set -euo pipefail
log="$HOME/Library/Logs/mkarpenko/WorldBox/Player.log"
# 按进程名精确匹配（Steam 原版和 arm64 原生副本都叫 WorldBox）
proc="WorldBox"

running() { pgrep -qx "$proc"; }

# 卡死的游戏主线程不响应 TERM：等 15 秒再强制结束，确认进程真的没了才算退出
stop() {
  running || return 0
  pkill -TERM -x "$proc" || true
  for _ in $(seq 15); do running || return 0; sleep 1; done
  pkill -KILL -x "$proc" || true
  for _ in $(seq 10); do running || return 0; sleep 1; done
  echo "✗ 游戏进程没有退出：$(pgrep -x "$proc" | tr '\n' ' ')" >&2
  return 1
}

# 当前前台应用的 bundle id
front() { lsappinfo info -only bundleid "$(lsappinfo front)" 2>/dev/null | grep -o 'bundleID="[^"]*"' | cut -d'"' -f2 || true; }

# 游戏全屏会独占一个桌面空间，启动时系统会切过去。启动期间（和就绪后几秒）每 0.3 秒看一眼，
# 游戏或 Steam 抢到前台就把原来的应用切回来；游戏在后台照常运行
give_back() {
  local prev="$1" until=$(( $(date +%s) + 400 ))
  case "$prev" in ""|com.mkarpenko.worldbox|com.valvesoftware.steam) return 0 ;; esac
  while [ "$(date +%s)" -lt "$until" ] && [ ! -f "$2" ]; do
    case "$(front)" in com.mkarpenko.worldbox|com.valvesoftware.steam) open -b "$prev" ;; esac
    sleep 0.3
  done
  for _ in $(seq 20); do
    case "$(front)" in com.mkarpenko.worldbox|com.valvesoftware.steam) open -b "$prev" ;; esac
    sleep 0.3
  done
  rm -f "$2"
}

start() {
  running && { echo "游戏已在运行"; return 0; }
  local flag rc=0; flag=$(mktemp -u "${TMPDIR:-/tmp}/wb_started.XXXXXX")
  give_back "$(front)" "$flag" </dev/null >/dev/null 2>&1 &
  disown
  launch || rc=$?
  touch "$flag"
  return "$rc"
}

launch() {
  local t0; t0=$(date +%s)
  open "steam://rungameid/1206560"
  for _ in $(seq 180); do
    sleep 1
    # 启动时 Player.log 会被换成新文件，旧文件里的内容不算
    [ -f "$log" ] && [ "$(stat -f %B "$log")" -ge "$t0" ] || continue
    if grep -q "外交大修 loaded" "$log"; then
      # 模组加载后还要等第一张地图生成
      for _ in $(seq 120); do
        sleep 1
        grep -q "\[perf\] ready" "$log" && { echo "游戏已启动"; return 0; }
      done
      echo "✗ 模组已加载，但没等到世界就绪" >&2; return 1
    fi
    # 只看本模组的编译结果，别的模组编译失败不影响
    if grep -q "Failed to compile mod 外交大修" "$log"; then
      echo "✗ 模组编译失败：" >&2; grep -A20 "Failed to compile mod 外交大修" "$log" | grep "error CS" | head -20 >&2; return 1
    fi
  done
  echo "✗ 启动超时" >&2; return 1
}

case "${1:-}" in
  start) start ;;
  stop) stop && echo "游戏已退出" ;;
  restart) stop; sleep 2; start ;;
  status) running && echo "运行中" || echo "未运行" ;;
  *) echo "用法：$0 start|stop|restart|status" >&2; exit 2 ;;
esac
