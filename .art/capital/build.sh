#!/bin/bash
# 重新生成迁都神力图标，输出到 GameResources/ui/Icons/
# ideas_1.png 是让模型自由发挥的一轮（prompt_ideas.txt，参考图为本模组神力图标与原版图标），用左上的板车载王座
# 自动量出的块边长偏小（约 16），按草图实际的 32 像素还原
set -euo pipefail
cd "$(dirname "$0")"
out=../../GameResources/ui/Icons
py=${PYTHON:-python3}
$py ../pixelize_grid.py ideas_1.png 2 3 "$out/" vd_power_move_capital@32 - - - - - >/dev/null
echo "已生成 $out/vd_power_move_capital.png"
