# 开销

模组逻辑的开销取决于两件事：被调得多频繁、每次多贵。两者相乘，再看它随国家、城市、氏族、附庸、单位的数量怎么增长。测试档里的国家不大，增长快的写法在测试档里看不出来，到了玩家的大世界才爆发：附庸贡赋的风险曾经在每股势力、每个选项里各算一遍，测试档里最大的帝国（13 个氏族、3 个附庸）起草一次议案要 12 秒。

写代码时按本文的两张表过一遍；`tools/perf-lint.sh` 从这两张表读规则，列出改动里新加的热入口和昂贵调用。

## 频率

### 每帧、每个单位

几千个单位每帧都可能走到，补丁里只能做常数时间的事：读字段、查一两次 `data`，不遍历任何列表。

| 原版方法 | 补丁 | 说明 |
|---|---|---|
| `BatchActors.b4_checkTaskVerifier`、`b6_0_updateDecision`、`b6_updateAI` | `Guard.cs` | 接管了单位循环，每个单位每帧三次 |
| `Actor.updateStats` | `Policies.cs`（单位伤害倍数） | 属性变脏的单位都要重算，跑在并行线程上，不能碰 Unity 接口和非线程安全的缓存 |
| `Actor.isAbleToSkipPriorityLevels` | `Orders.cs` | 每次决策 |
| 军队、攻城的行为（`BehCheckCityActorArmyGroup`、`BehFindRandomTile`、`BehCityActorCheckAttack`） | `Orders.cs`、`Guard.cs`、`Siege.cs` | 每个执行这一步行为的单位，行为之间有随机等待 |
| `DiplomacyManager.getRelation` | `Compat.cs` | 原版到处调，每次拼一个字符串作键 |
| `ProjectileManager.updateProjectiles`、`Projectile.checkHitOnNearbyUnits` | `Isolation.cs`、`Compat.cs` | 每支飞行中的箭每帧 |
| `BehGenerateLootFromHouse.execute` | `Buildings.cs`（市场） | 每个居民每次回家生钱，几千人口的世界每秒上百次 |

### 每帧、每座城或每个王国

| 原版方法 | 补丁 | 说明 |
|---|---|---|
| `City.updateCapture` | `Siege.cs` | 每座城每 0.1 秒 |
| `City.update`、`War.update` 和各子系统的 `update` | `Isolation.cs` | 每帧每座城、每场战争、每个子系统，只挂 Finalizer |
| `War.update` | `PeaceTalks.cs` | 每场战争每帧 |
| 城市 AI（`CityBehCheckAttackZone`、`CityBehCheckArmy`、`CityBehCheckLeader.checkFindLeader`）、`City.isOkToSendArmy` | `Orders.cs`、`Guard.cs`、`Offices.cs` | 每座城的决策节奏 |
| `KingdomBehCheckKing` | `Regime.cs`、`Succession.cs` | 每个王国的决策节奏 |
| `City.getArmyMaxMultiplier`、`City.getLimitOfBuildingsType`、`CityBehCheckFarms.behFindTileForFarm`、`BuildingTower.checkTargets` | `Buildings.cs` | 城市的征兵和建造判定（建造每城 5 秒 × 约 15 项）、城市状态重算、每座箭塔装填；兵额倍数还被屏幕上的城市名牌读 |
| `ArmyManager.update` | `Guard.cs` | 每帧；`Guard.Tick` 每秒一次，所有军队在同一帧 |
| `ZoneCalculator.checkFadeAndSelectionColors`、`TileZone.getAllianceOnZone` | `KingdomView.cs`、`AllianceView.cs` | 地图染色时每个区块一次（不管要不要重画） |
| `ZoneCalculator.redrawZones` | `BorderMap.cs` | 每帧；接手的图层自己画：每 0.1 秒比一遍各块的城，至多每 0.05 秒对一遍各城（含攻城进度）和各方的颜色，交战关系每秒一遍，只重画变了的块。地图国名：国界有重画时每 0.5 秒、否则每 2 秒对一遍网格（约 0.7ms），重排每次至多 4ms |
| `NameplateText.getStringForNameplate`、`NameplateLibrary.actionAlliance` | `KingdomView.cs`、`AllianceView.cs` | 屏幕上每个名牌 |
| `NameplateLibrary.actionKingdom` | `BorderMap.Labels.cs` | 每帧；王国图层写着地图国名时跳过原版名牌，只读开关和图层 |

### 计算回调

原版自己决定什么时候调，次数往往比看上去多：

- **好感**（`OpinionAsset.calc`）：`getOpinion` 每调用一次，就把这对王国两个方向的全部好感项重算一遍，模组的约 8 项都在里面。原版 AI 挑战争目标、结盟、密谋时成批调用。
- **忠诚**（`LoyaltyAsset.calc`）：每座城最多每 3 个游戏秒算一次；城市列表、城市提示框、选中城市时强制重算，列表里每一行一次。

回调里只做常数时间的事；要算贵的东西，按年缓存（如 `Parliament.CityModifiers`）。

### 定期结算

`Clock.cs` 的每月结算把所有国家放在同一帧里跑，单个国家几毫秒，乘上国家数就是一次顿卡。年结算按国家错开到 12 个月（见[时间](README.md#时间)），一帧里只有约十二分之一的国家，但一个大国自己的结算仍然在一帧里做完。按国家算的东西要看最大的国家要多久：城市、氏族、附庸最多的那一个。

**预算**：年结算的每一项，单个国家不超过 4ms。开发时按国家给每一项计时，超了在 `out.log` 里写一行 `@spike clock.<项> <国家> <耗时>`；`tools/perf-check.sh` 在大帝国压力档上报出每一项在最贵的那个国家的耗时（`clock.<项>.worst`），超过 4ms 标出来。新系统加进年结算，先看这一项。每月的结算和以前一样，整项超过一帧（16ms）写 `@spike`。

| 节奏 | 内容 |
|---|---|
| 每年 | 政体、国运、整合度、同化、国库、军械、营建、议会（到期的国家开会：表决、生效、起草下一期）、局势（进行中的局势推进一次） |
| 每月 | 支系认定、附庸战争同步、禁军名额、禁军 AI、地方军 AI |

### 界面

- 王国页签里的窗口（议会、选举、国库）开着时每 0.5 秒刷新一次，算一遍数据指纹，变了才重建那一块
- 悬停提示每次移入算一次
- 点按钮时算一次

界面一次几十毫秒能接受，但每 0.5 秒都花几十毫秒就是持续掉帧。

## 新增热入口

改动里出现这些写法，说明加了新的入口，先按上面确定它属于哪一档频率。

| 写法 | 说明 |
|---|---|
| `[HarmonyPatch(` | 新补丁：查原版方法被谁调、多频繁 |
| `calc =` | 好感或忠诚回调 |
| `Run("` | `Clock.cs` 的定期结算 |
| `_shell = new KingdomTabWindow(` | 每 0.5 秒刷新的窗口 |

## 昂贵调用

单次贵，或者随世界规模增长。出现在上面任何一档频率里，或者出现在别的循环里，都要算一下乘起来是多少。

| 调用 | 代价 | 怎么用 |
|---|---|---|
| `getOpinion(` | 重算这对王国双向的全部好感项，约 0.2ms | 同一轮计算里同一对王国只取一次，不要放进按档位、按选项的循环 |
| `isOpinionTowardsKingdomGood(` | 内部调 `getOpinion` | 同上 |
| `Clans(` | 重建整个议会：所有城、所有氏族、每个氏族最多 50 个成员 | 一轮计算里建一次往下传 |
| `Branches.Settle(` | 遍历全世界的城和氏族，没变化的只比城上的记号（18 国约 0.15ms） | 每月一次；`Clans` 遇到没认过的势力时自己会调 |
| `Outsider(` | 给议会外的家族算处境和意识形态：遍历本国所有城、这一家最多 50 个成员 | 只在议会名单里找不到发起方时调 |
| `PickRegent(` | 遍历王室全部成员，再看议会里各家 | 只在王权旁落开局时调 |
| `Strongman(` | 遍历一个国家的全部单位找杀敌最多的队长 | 只在开局时调，不进每月、每年的推进 |
| `Vote(` | 议会表决里，掌权家族要把每股地方势力的不满全算一遍；`Regime.Vote` 要重建议会 | 不要按选项重复表决同一个议案 |
| `UnrestRisk(` | 每股地方势力 × 每项政策 | 只取决于政策和档位，同一轮起草里用 `RiskMemo`；起草期间各股势力的理想位置、各项政策是否适用和现在的档位记在 `DraftMemo`，不重求 |
| `Discontent(` | 每项政策 × 每档 | — |
| `Options(` | 带 `Kingdom` 的重载要把每个选项上每股势力的得失算一遍，再建好感矩阵 | 只在起草时用；起草里得失表和好感矩阵各建一次往下传 |
| `Matrix(` | 议会里两两之间的好感，P² 次，每次查恩怨缓存、两次 `Pow` | 一轮起草建一次往下传 |
| `Draft(` | 每股势力 × 每个选项 × 表决：氏族数的三次方 | 只在开议会时 |
| `Tally(` | 重建集团，每股势力算一次得失和好感；`Decline.Tally` 另算一次治理（遍历全国的城和附庸） | 每个进行中的局势每年一次；界面用时按刷新缓存，不放进按势力的循环 |
| `Affinity(` | 对集团里每个成员各算一次家族好感 | 循环里要用时先取一次；密谋检查用集团快照里的好感表（`Blocs.SnapshotOf`） |
| `SnapshotOf(` | 第一次取时重建议会和两两好感（`Clans` 加 `Matrix`），之后每个国家每年一次 | 只给密谋的条件和动机用；执行密谋时按眼下的议会现算 |
| `LayoutLabels(` | 一方的地图国名：每一片建距离场，试 17 个方向，每个方向二分字号；最大的一方 6～11ms | 只在 `Relayout` 里调，受每次刷新 4ms 的预算约束 |
| `GetVassals(` | 遍历全部王国，分配一个列表 | 循环里要用时先取一次 |
| `HasVassals(` | 遍历全部王国 | 同上 |
| `BlocPower(` | `GetVassals` 加每个附庸的实力 | 同上 |
| `BlocCities(` | `GetVassals` 加每个附庸的城数 | 同上 |
| `IsEmpire(` | 内部调 `BlocCities` | 同上 |
| `Camp.Power(` | 遍历全部王国 | 要每个阵营的数时用 `Camp.Warriors()` 一次算全 |
| `Camp.Population(` | 遍历全部王国 | 同上 |
| `Camp.Warriors(` | 遍历全部王国 | 同上 |
| `.units)` | 遍历一个王国、城市或家族的全部单位 | 不要放进按城、按军队的循环 |
| `getUnits()` | 同上 | 同上 |
| `World.world.units` | 遍历全世界的单位 | 一轮最多一次 |
| `World.world.kingdoms` | 遍历全部王国 | 不要放进按王国的循环（王国数的平方） |
| `Sectors(` | 每年第一次调用时遍历这个国家全部区块和相邻区块，之后查缓存 | 只在禁军和平部署里用；要每月重算时先想清楚，全世界加起来约为地图区块数 × 8 |
| `World.world.armies` | 遍历全部军队 | 不要放进按城的循环，先按城建索引（见 `GuardAI.Pressure`） |
| `World.world.cities` | 遍历全部城市 | 同上 |
| `recalculateNeighbourCities(` | 原版重算一座城的邻城 | 不要在广度搜索里每个节点调 |
| `Mainland(` | 从首都广度搜索全部本土城市 | 一轮算一次往下传 |
| `distanceBetweenKingdom(` | 原版按两国城市两两比较 | 先用便宜的条件筛掉候选 |
| `setStatsDirty(` | 单位下一帧重算全部属性 | 对全国单位调用会造成一次属性重算高峰，只在数值真的变了时调 |
| `Extra(` | 王朝衰落另加的应得天命：重建议会和集团，每股势力取一次对王室的好感 | 衰落期的国家每年一次 |
| `TopGeneral(` | 遍历一个国家的全部单位 | 只在掷中夺权、局势开局和落幕时用 |
| `NearestDefender(` | 遍历守方全国单位 | 只给队长用 |
| `NearestIntruder(` | 遍历所有交战国的全部单位 | — |
| `LM.AddToCurrentLocale(` | 拼字符串、改语言表 | 不放在每帧的路径上 |
| `StrongestNeighbor(` | 遍历本国每座城的邻城 | 一轮算一次往下传 |
| `Reserve(` | 内部调 `StrongestNeighbor` | 同上 |
| `NeedGap(`、`FrontShare(` | 遍历这股势力的城，读营建每年存的缓存 | 议会理想位置里用，每股势力每项政策一次；不要放进按城的循环 |
