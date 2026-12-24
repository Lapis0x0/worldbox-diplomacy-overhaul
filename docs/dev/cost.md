# 开销

模组逻辑的性能开销由「调用频率 × 单次代价」及其随国家、城市、氏族、附庸与单位规模的增长阶数共同决定。中小规模测试档难以暴露高阶复杂度问题，而在大型世界中会迅速退化（例如早期附庸贡赋风险在「势力 × 选项」内重复计算，曾导致 13 氏族、3 附庸帝国单次议案起草耗时 12 秒）。

编写或审查代码时应对照本文两张规则表；`tools/perf-lint.sh` 直接解析下方「新增热入口」与「昂贵调用」表格以检出改动中的性能风险。

## 调用频率分级

### 每帧 / 每单位

每帧可能覆盖数千单位，补丁内仅允许常数时间操作（字段读取、少量 `data` 查询），严禁遍历任何集合。

| 原版方法 | 补丁位置 | 触发特征 |
|---|---|---|
| `BatchActors.b4_checkTaskVerifier`、`b6_0_updateDecision`、`b6_updateAI` | `Isolation.cs` | 接管单位批循环，每单位每帧 3 次 |
| `Actor.updateStats` | `Policies.cs`（单位伤害倍数） | 属性标脏时并行线程执行，严禁访问 Unity 接口或非线程安全缓存 |
| `Actor.isAbleToSkipPriorityLevels` | `Orders.cs` | 每次单位决策 |
| 军队与攻城行为（`BehCheckCityActorArmyGroup`、`BehFindRandomTile`、`BehCityActorCheckAttack`、`BehVerifierAttackZone`、`BehCityActorWarriorTaxiCheck`、`BehTaxiCheck`、`BehBoatTransportCheck`、`City.checkIfWarriorStillOk`） | `Orders.cs`、`Guard.cs`、`Siege.cs`、`Transport.cs` | 每个执行对应行为的单位 |
| `DiplomacyManager.getRelation` | `Compat.cs` | 原版高频调用，内部存在字符串键拼接 |
| `ProjectileManager.updateProjectiles`、`Projectile.checkHitOnNearbyUnits` | `Isolation.cs`、`Compat.cs` | 每支飞行中弹道每帧执行 |
| `BehGenerateLootFromHouse.execute` | `Buildings.cs`（市场） | 居民归家产金时执行，大世界每秒数百次 |

### 每帧 / 每城或每王国

| 原版方法 | 补丁位置 | 触发特征 |
|---|---|---|
| `City.updateCapture` | `Siege.cs` | 每城每 0.1 秒 |
| `City.update`、`War.update` 及各子系统 `update` | `Isolation.cs` | 每帧每对象/子系统，仅挂 Finalizer |
| `War.update` | `PeaceTalks.cs` | 每场战争每帧 |
| 城市 AI（`CityBehCheckAttackZone`、`CityBehCheckArmy`、`CityBehCheckLeader.checkFindLeader`） | `Orders.cs`、`Guard.cs`、`Offices.cs` | 随城市决策周期 |
| `KingdomBehCheckKing` | `Regime.cs`、`Succession.cs` | 随王国决策周期 |
| `City.getArmyMaxMultiplier`、`City.getLimitOfBuildingsType`、`CityBehCheckFarms.behFindTileForFarm`、`BuildingTower.checkTargets` | `Buildings.cs` | 征兵、建造（每城 5s × ~15 项）、状态重算、箭塔装填及城市名牌读取 |
| `ArmyManager.update` | `Guard.cs` | 每帧；`Guard.Tick` 每秒全军同帧执行 |
| `ZoneCalculator.checkFadeAndSelectionColors`、`TileZone.getAllianceOnZone` | `KingdomView.cs`、`AllianceView.cs` | 地图染色阶段每区块一次 |
| `ZoneCalculator.redrawZones` | `BorderMap.cs` | 每帧入口；几何 0.1s、映射/颜色 0.05s、交战 1s 增量更新；国名网格 0.5s/2s（~0.7ms），排布预算 ≤ 4ms |
| `NameplateText.getStringForNameplate`、`NameplateLibrary.actionAlliance` | `KingdomView.cs`、`AllianceView.cs` | 屏幕内每个名牌每帧 |
| `NameplateLibrary.actionKingdom` | `BorderMap.Labels.cs` | 每帧；启用地图国名时仅读开关与图层即跳过 |

### 计算回调

由原版按需高频触发，内部须保持常数时间，昂贵计算应按年缓存（如 `Parliament.CityModifiers`）：
- **好感**（`OpinionAsset.calc`）：每次调用 `getOpinion` 重算双边全部好感项（含模组 ~8 项），AI 挑宣战/结盟/密谋时成批触发。
- **忠诚**（`LoyaltyAsset.calc`）：常态每城每 3 游戏秒一次，但城市列表、提示框与选中城市会强制逐行重算。

### 定期结算

`Clock.cs` 的月度结算同帧遍历全部国家，须防累积卡顿；年度结算按国家错峰分摊至 12 个月（见[时间与结算调度](README.md#时间与结算调度)），但单个大国的年结仍在单帧内完成。

**性能预算**：年度结算各项单国耗时须 **≤ 4ms**（超限向 `out.log` 输出 `@spike clock.<项> <国家> <耗时>`，`tools/perf-check.sh` 汇总压力档最慢单国耗时 `clock.<项>.worst`）；月度结算整项耗时须 **≤ 16ms**。

| 周期 | 结算模块 |
|---|---|
| 每年 | 政体、王朝周期、整合度、内战选边（仅宗主处于内战的附庸）、同化、国库、移民、军械、营建、议会（表决与起草）、局势推进 |
| 每月 | 支系认定、附庸战争同步、禁军名额、禁军军械续发、禁军调度、地方军调度 |

### 界面刷新

- 王国页签窗口（议会、改革、选举、局势、国库）开启时每 0.5s 校验数据指纹，仅变动区块重建。
- 悬停提示于移入时计算一次，按钮操作于点击时计算一次。单次数十毫秒可接受，但 0.5s 轮询须严控耗时。

## 新增热入口

改动包含以下模式即引入了新入口，须先按上文确定其频率分级：

| 写法 | 说明 |
|---|---|
| `[HarmonyPatch(` | 新增补丁：须核查原版方法调用方与调用频率 |
| `calc =` | 好感或忠诚计算回调 |
| `Run("` | `Clock.cs` 定期结算任务 |
| `_shell = new KingdomTabWindow(` | 0.5 秒周期刷新的王国页签窗口 |

## 昂贵调用

下列调用单次开销较高或随世界规模增长，出现在高频入口或嵌套循环中时必须核算总复杂度：

| 调用 | 开销特征 | 使用约束 |
|---|---|---|
| `getOpinion(` | 重算两国双向全部好感项（~0.2ms） | 同轮计算对同对国家仅取一次，禁入档位/选项循环 |
| `isOpinionTowardsKingdomGood(` | 内部调用 `getOpinion` | 同上 |
| `OptionOpen(` | 新增档逐次查询改革等级、开关与熔断状态 | 循环内用 `Parliament.OpenMask`，起草期间每项政策只查一次 |
| `Clans(` | 重建全议会（全城、全氏族、每族至多 50 人） | 同轮计算仅建一次并向下传递 |
| `Reforms.Stances(` | 内部调用 `Parliament.Clans` 与 `Blocs.Of` | 年结与界面构建各调一次；密谋判定与忠诚回调用 `CachedStances`（年结或等级变化时失效） |
| `Reforms.Coverage(` | 遍历本国全部城市 | 年结、玩家操作与界面构建时调用，不进入忠诚、属性等高频回调 |
| `Branches.Settle(` | 遍历全图城市与氏族（无变动仅比对标记，18 国 ~0.15ms） | 仅每月执行；`Clans` 遇未认定势力时自动补调 |
| `Outsider(` | 计算议会外氏族处境与意识形态（遍历本国全城及至多 50 族人） | 仅在议会列表未命中发起方时调用 |
| `PickRegent(` | 遍历王室全员及议会各方 | 仅在王权旁落开局时调用 |
| `Strongman(` | 遍历一国全部单位寻找战功最高队长 | 仅开局调用，禁入月度/年度推进 |
| `Vote(` | 掌权氏族须重算全部地方势力不满；`Regime.Vote` 重建议会 | 禁止按选项重复表决同一议案 |
| `UnrestRisk(` | 地方势力数 × 政策数 | 同轮起草通过 `RiskMemo` 与 `DraftMemo` 缓存 |
| `Discontent(` | 政策数 × 档位数 | 避免在高频路径重复求值；起草期间各势力对现行政策的不满经 `DraftMemo` 只算一次，换算某项政策时只重算该项 |
| `Options(` | 带 `Kingdom` 重载重算全部选项得失并构建好感矩阵 | 仅限起草阶段，得失表与矩阵单次构建复用 |
| `Matrix(` | 议会两两好感矩阵（$P^2$ 次查缓存与幂衰减） | 单轮起草仅构建一次并传递 |
| `Draft(` | 势力数 × 选项数 × 表决（立方阶复杂度） | 仅限议会会期调用 |
| `Tally(` | 重建集团并逐势力算得失与好感；`Decline.Tally` 另算全国治理 | 进行中局势每年一次；界面按刷新缓存，禁入势力循环 |
| `Affinity(` | 遍历集团全部成员计算氏族好感 | 循环外预取；密谋判定复用年度快照 `Blocs.SnapshotOf` |
| `SnapshotOf(` | 首次调用构建 `Clans` + `Matrix`，随后每国每年缓存 | 仅用于密谋条件与动机；正式执行实时重算 |
| `LayoutLabels(` | 单方地图国名排布（距离场 + 17 方向 + 二分字号，最大单方 6–11ms） | 仅在 `Relayout` 中调用并受 4ms 预算约束 |
| `GetVassals(` | 遍历全图王国并分配列表 | 循环外预取 |
| `HasVassals(` | 遍历全图王国 | 同上 |
| `BlocPower(` | `GetVassals` 加各附庸实力 | 同上 |
| `BlocCities(` | `GetVassals` 加各附庸城数 | 同上 |
| `IsEmpire(` | 内部调用 `BlocCities` | 同上 |
| `Camp.Power(` | 遍历全图王国 | 需全阵营数据时改用 `Camp.Warriors()` 一次汇总 |
| `Camp.Population(` | 遍历全图王国 | 同上 |
| `Camp.Warriors(` | 遍历全图王国 | 同上 |
| `.units)` | 遍历王国、城市或氏族全部单位 | 禁入按城或按军队循环 |
| `getUnits()` | 同上 | 同上 |
| `World.world.units` | 遍历全图全部单位 | 单轮至多一次 |
| `World.world.kingdoms` | 遍历全图全部王国 | 禁入按王国循环（防平方阶） |
| `Sectors(` | 年度首次遍历全国及邻接区块，随后查缓存 | 仅用于禁军和平部署（全图约 区块数 × 8） |
| `Guard.Members(` | 遍历全图军队及该国全部禁军 | 仅用于年结、军械续发与欠饷变动；征兵路径用缓存 60 帧的 `KingdomMembers` |
| `Evacuate(` | 遍历该城全部单位 | 仅用于城市易主与毁灭 |
| `World.world.armies` | 遍历全图全部军队 | 禁入按城循环，先按城建索引（见 `GuardAI.Pressure`） |
| `World.world.cities` | 遍历全图全部城市 | 同上 |
| `recalculateNeighbourCities(` | 原版重算单城邻城 | 禁止在广度搜索节点内调用 |
| `Mainland(` | 自首都广度搜索全部本土城市 | 单轮计算一次并传递 |
| `distanceBetweenKingdom(` | 原版两国城市两两测距 | 先以廉价条件过滤候选 |
| `setStatsDirty(` | 标记单位次帧重算全部属性 | 全军调用会引发峰值，仅在数值实质变动时触发 |
| `Extra(` | 王朝衰落附加应得天命：重建议会与集团并查王室好感 | 衰落期国家每年一次 |
| `TopGeneral(` | 遍历一国全部单位 | 仅用于夺权判定、局势开局与落幕 |
| `NearestDefender(` | 遍历守方全国单位 | 仅限队长调用 |
| `NearestIntruder(` | 遍历全部交战国单位 | 仅限驻扎迎敌逻辑（敌国列表按城主国缓存一帧） |
| `LM.AddToCurrentLocale(` | 字符串拼接并写入本地化表 | 禁入每帧路径 |
| `StrongestNeighbor(` | 遍历本国各城邻城 | 单轮计算一次并传递 |
| `Reserve(` | 内部调用 `StrongestNeighbor` | 同上 |
| `NeedGap(`、`FrontShare(` | 遍历势力各城读取营建年度缓存 | 议会理想位置每势力每政策一次，禁入按城循环 |
