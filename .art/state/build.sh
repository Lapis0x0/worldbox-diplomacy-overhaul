#!/bin/bash
# 重新生成国政图标，输出到 GameResources/ui/Icons/
# draft.png 是让模型自由发挥的一轮（prompt.txt，参考图为原版图标、本模组全部图标与侧栏四个邻居），用上排中间的卷轴与羽毛笔
set -euo pipefail
cd "$(dirname "$0")"
out=../../GameResources/ui/Icons
py=${PYTHON:-python3}
$py ../pixelize_grid.py draft.png 2 3 "$out/" - vd_state - - - - >/dev/null
echo "已生成 $out/vd_state.png"
