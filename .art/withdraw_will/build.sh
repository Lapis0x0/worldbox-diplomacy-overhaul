#!/bin/bash
# 重新生成「收回神意」图标，输出到 GameResources/ui/Icons/
# 两轮模型草图（prompt_ideas.txt、prompt_variant.txt）均未采用，改用原版 iconStrongMinded 的小人与双弧，额头印记换成照 iconKings 缩小的皇冠
# 原版图标先用 ../extract_icons.py 抽到 $ICONS 目录
set -euo pipefail
cd "$(dirname "$0")"
out=../../GameResources/ui/Icons/vd_power_withdraw_will.png
py=${PYTHON:-python3}
[ -f "$ICONS/iconStrongMinded.png" ] || $py ../extract_icons.py "$ICONS" iconStrongMinded
$py compose.py "$ICONS" "$out"
