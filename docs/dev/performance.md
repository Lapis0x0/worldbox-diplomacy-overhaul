# 性能优化

模组内置一组语义等价的性能优化（源码位于 `Code/Perf/`），通过消除原版重复计算与冗余内存分配提升大地图帧率，不改变任何模拟结果。在 909 年、约 4000 人口、2.5 万栋建筑的大地图基准档（x5 速）下，平均帧时间由 33ms 降至 26ms（帧率提升约 20%），每帧内存分配减半，GC 顿卡显著减少。

提交给原版开发者的英文技术报告（含分项原理、实测与验证）见 [worldbox_perf_report.pdf](worldbox_perf_report.pdf)。

## 开关与容错

- 设置「性能」页提供总开关（默认开启）。关闭后全部优化即时停用并回退原版；重新开启时先全量重建增量索引。
- 每项优化对应 `Opt` 中的独立开关字段，补丁入口优先校验。
- 单项优化运行时抛出异常时，仅禁用该项、本次调用回退原版并记日志，直至重启或热重载。

## 独立发行版（性能大修）

同一套优化亦独立打包为模组「性能大修」（GUID `lapis0x0_performance_overhaul`）：

- `Code/Perf/` 顶层源码为双模组共享，仅允许依赖 `PerfHost` 与 `SafeBy`；外交大修的实现位于 `Code/Core/PerfHost.cs`，独立版外壳位于 `packages/performance-overhaul/`（NML 编译仓库目录时自动跳过 `packages`）。开发工具 `Code/Perf/Dev/` 仅随外交大修编译。
- 独立版在 `mod.json` 中将外交大修声明为可选依赖，双装时外交大修优先加载，独立版于 `OnModLoad` 检测到外交大修后跳过挂载补丁（补丁须于 `OnModLoad` 挂载，延至 `Init` 会导致 arm64 原生版卡死）。
- 编译检查：`dotnet build packages/performance-overhaul/PerformanceOverhaul.csproj`；打包脚本：`tools/package-perf.sh`（输出至 `bin/dist/PerformanceOverhaul-v<版本>.zip`）；独立发版：`tools/release-perf.sh`、`tools/workshop.sh perf`。

## 优化清单

| 字段 | 原版开销来源 | 优化方案 | 等价性保证 |
|---|---|---|---|
| `edges_incremental` | 地块变更时重绘所在区块及周围 8 区块 | 仅重绘变更地块及其正上、正下邻居 | 单像素边缘色仅依赖本块与上下邻块 |
| `favorites_cache` | 收藏按钮与地图图标高频全表遍历物品/单位 | 维护收藏缓存，每 0.5s 及切换收藏时重建 | 读取缓存项时仍逐项执行原版条件检查 |
| `visual_throttle` | 国界每帧重绘、统计面板每 5 帧全量计数、氏族物种图标每帧重算 | 国界 0.1s、统计面板 25 帧、图标 0.2s 刷新 | 仅降频画面刷新，不影响模拟状态 |
| `wild_buildings_lazy` | 任意野生植物生灭均触发次 tick 全量扫描野生建筑 | 延迟至实际消费前重建（遗迹刷鼠、蔓延衰退、干旱/霜冻枯死） | 原版仅此三处读取该列表 |
| `city_buildings_partial` | 任一区域变动触发全部城市重建建筑列表 | 仅重建发生变动的城市 | 补齐原版缺失的变更通知（见下节） |
| `enemy_search_noalloc` | 索敌遍历列表产生枚举器堆分配（每帧最大分配源） | 改用索引循环遍历 | 遍历顺序及随机数消耗序列完全一致 |
| `stats_container_pool` | 单位重算属性时反复丢弃并新建属性容器 | 每线程维护独立对象池复用容器 | 容器生命周期严格归属单一属性表 |
| `sim_zones_buildings` | 每次重算遍历全图建筑（实际仅 ~20 / 1296 区块变动） | 按区块维护建筑索引，仅重新登记变动区块 | 依哈希槽位排序保持与原版一致的登记顺序 |
| `history_hud_cap` | 消息密集时超 10 行的旧条目不断重置滑动与淡出计时导致积压 | 正在滑出的条目上限保留 3 条，更早条目直接回收 | 仅提前回收已滑出项，不影响弹出与历史记录 |

### 关键实现说明

- **城市建筑列表通知补齐**：补全区域划入新城、`City.setKingdom`、`City.updateCityStatus`（不稳定排序改变列表顺序）及建筑状态/拆除/销毁通知；由于短方法（如 `TileZone.setDirty`）易被 Mono 内联导致补丁遗漏，每次重建前直接扫描区域脏标记。
- **事件提示积压抑制**：`HistoryHud.newText` 每次调用 `recalcPositions` 会重置全部超限条目的 `moveToAndDestroy` 计时；消息间隔 < 1s 时条目无法回收并持续消耗 `Update` 与画布合批。前缀补丁在列表达 13 条时自下标 0 调用 `makeInactive` 回收（基准档 x5、160 条/秒压测：关闭时帧时 93–184ms 峰值 1s，开启后稳定 67ms；可用 `hudspam <每秒条数> <秒>` 复测）。
- **区块建筑登记顺序**：索敌与建筑检索依赖列表顺序。通过反射调用 Mono `HashSet` 私有方法 `InternalIndexOf` 获取底层槽位号排序以严格还原原版顺序；运行时不可用时自动降级禁用本项。

## 等价性对照验证

开启 `Opt.verify` 后同帧双跑新旧算法并逐项比对。基准档 40 秒验证结果全部零差异（`mismatches=0`）：

```bash
tools/dev.sh "load bin/bench/saves/tamriel_910" "opt verify on" "run 3 x5" "measure verify 40 x5" "opt verify off"
```

| 验证项 | 比对内容 | 样本规模 |
|---|---|---|
| 地图边缘 | 逐像素比对 | 2500 万像素 |
| 城市建筑列表 | 每城列表与顺序 | 2 万城次 |
| 区块建筑列表 | 登记建筑与顺序 | 8 万栋次 |
| 索敌 | 候选列表与选中目标 | 36 万列表 / 1.8 万次选择 |
| 属性容器 | 并发独占性校验 | 12 万容器 |
| 收藏缓存 | 按钮状态与图标数 | 逐帧 |

原版大版本更新后须重新运行对照验证，发现不一致项先行禁用排查。

## 开发命令与测量工具

存在 `bin/` 目录时启用 `Code/Perf/Dev/` 命令通道（命令表见 `Dev.cs` 顶部）：

- `tools/game.sh start|stop|restart|status`：启停或重启游戏并等待世界就绪（自动切回启动前前台应用）。
- `tools/dev.sh "命令" ...`：批处理发送开发命令。世界默认暂停，仅 `years`、`run`、`measure`、`watch` 推进时间并在结束或异常中止时恢复暂停与原速（支持心跳检测与 `DEV_TIMEOUT` 超时）。
- `tools/ab.sh <字段名|all> [轮数] [秒数] [速度]`：加载基准档交替对比开关帧耗与分配量。
- `tools/perf-check.sh [--save] [轮数]`：发版前性能回归校验，对比 `bin/bench/perf/baseline.txt` 标出退化 > 100% 或年结单国 > 4ms 的函数，并校验日志异常为 0。
- `tools/soak.sh [游戏年数=30] [速度=x20]`：长跑稳定性测试，周期采样帧时间并运行 `check` 巡检对象引用一致性，汇总异常、熔断与 > 16ms 尖峰（`@spike`）。
- 战斗行为回归：`bench battle <每边人数>` 生成标准地形与铁弓方阵，`watch <标签> <游戏秒>` 按游戏时间每秒采样统计；`field <类型.字段> [值]` 支持读写已加载程序集静态字段。
- 基准档位于 `bin/bench/saves/tamriel_910`（读档前复制至 `bin/dev/run_save`，不污染玩家存档槽）。

**测量注意事项**：
- 对比帧耗勿带 `detail`（额外计时有开销）；arm64 原生版 HarmonyX 补丁泛型或运行中方法会卡死，`detail` 与 `probe` 须避开这两类目标。
- `measure` 自动关闭 VSync 与帧率上限；暂停态测量可分离纯渲染耗时（Mac HiDPI 下画布像素 4 倍于逻辑分辨率，显著抬高渲染耗时）。
- 避免跨时段直接对比绝对帧耗（受世界演进、笔记本降频与原版 300s 同步自动存档影响），始终使用 `ab.sh` 交替采样；原版 x2–x20 每帧单次模拟，x40 每帧两次；Apple 芯片经 Rosetta 转译绝对耗时高于 Windows，但相对优化比例一致。
- 原版实现约束：极短方法（`CityManager.setDirtyBuildings`、`TileZone.setDirty`）会被 Mono 内联；泛型类方法计时拿不到 `__originalMethod`；读取 `Building.name` 会抛异常。

## 已评估但放弃的方案

- **居民住房增量缓存**：单位迁城与房屋归属变更缺乏可靠原版通知。
- **单位移动多线程**：可并行段仅 ~1.5ms，单批仅 256 单位，线程调度开销抵消收益。
- **隔帧双倍步长模拟**：平均帧耗降 ~25%，但快慢帧交替体感不佳，且大步长集中触发计时器抵消后续收益。
- **视口外单位粗算**：单帧仅 ~10% 单位执行 AI（上限省 < 3ms），且拉远进地图模式后全图均在视野内。
- **单位主循环重写**：基准档 x5（arm64 帧耗 ~31ms、模拟 22ms）下，单位开销均匀分散于二十余道子工序（`b6_update_ai` 3.3ms、`updateDirtyMetaContainersAndCleanup` 4.4ms、`ActorMove.goTo` 3.3ms 中完整 A* 2.25ms），全量并行化理论上限仅省 4–5ms（~15%）。
- **寻路复用与异步化**：热点为 `socialize_go_to_target`（20%）与 `warrior_army_follow_leader`（18%），复用会改变行为；单次 A* 仅 25–80µs，跨线程交接得不偿失。
