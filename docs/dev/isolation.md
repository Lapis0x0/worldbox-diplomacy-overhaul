# 异常隔离

原版每帧更新未设异常保护：模拟流程中城市、单位、建筑、军队、国家、外交、密谋、战争、弹道、状态效果依次执行，随后运行玩家输入、名牌与渲染。任一环节抛出未捕获异常，该帧后续步骤即全数跳过；若异常条件持续存在，将导致每帧循环报错、画面冻结与日志暴涨，并因跨系统状态依赖（如弹道未登记引发国家提前移除）演变为永久卡死。

模组建立双层防护体系，分别隔离模组侧补丁与原版侧更新环。

## 模组侧：补丁保护与按系统熔断

模组按系统划分隔离域（`Safety.cs` 的 `Sys`：附庸、和谈、政体、王朝周期、议会、军事、国库、界面显示）。所有前缀、后缀补丁遵循统一模式：

1. 入口检查 `Safety.On(系统)`，系统已停用则直接放行原版。
2. 核心逻辑包裹于 `try` 块，异常交由 `Safety.Fail(系统, 位置, 异常)` 记录并回退原版（前缀返回 `true`）。

两类例外：
- **状态已变更的替换型补丁**：若异常前已完成不可逆状态写入（如国库已扣款、税款已分账、船只已建造、执政已选举、政体已改制），记录执行阶段，在 `catch` 中阻止回退原版重复执行。
- **引用清理补丁**：如国家销毁时释放附庸，不受熔断限制，防止遗留指向已销毁对象的悬空引用。

`Clock` 的年度与月度结算遵循同一系统归属保护。注入原版的计算委托（城市忠诚、国家好感 `calc`）通过 `Safety.Loyalty` / `Safety.Opinion` 包装，异常或熔断时替换型条目回退原版委托，新增条目返回 0。

- **熔断策略**：同一系统在 30 秒内累计异常 5 次，本局自动停用该系统全部补丁与定时结算并回退原版，左上角弹出一次通知「某某功能出错，本局已暂停」；读档或新建世界后恢复。开发命令 `safety fail <系统> <次数>` 可模拟触发。
- **启动审计**：开发模式启动时扫描全部前缀与后缀补丁，方法体不含 `try` 且未标注 `[SafeBy("理由")]` 者记为 `@unguarded` 并汇总 `@audit` 总数至 `out.log`。

## 原版侧：逐环异常拦截与归因

拦截原版及第三方模组漏出的异常，单点故障仅丢弃当前对象本帧结果，保障后续流程继续运转（日志前缀 `[外交大修]`）。

- **日志节流与级别**：按「位置 + 异常类型」计数（高频时不重复采集堆栈）。首次记录完整堆栈；同一位置 60 秒内异常达 10 次视为持续故障，再记一次堆栈并向玩家弹出一次通知（每局至多一次，仅弹窗不入历史）。若归因确认为原版或第三方模组，日志降级为 `Warning` 且不弹窗（避免原版收到首条 `Error` 时误弹带本模组前缀的控制台；`perf-check.sh` 与 `soak.sh` 仍计入统计）；归属本模组、NML 或未知来源则记 `Error`。
- **异常归因（`Culprit`）**：拆解 `AggregateException` 内层异常，自栈顶跳过运行时、Unity 与 Harmony 框架帧（`mscorlib`、`System.*`、`UnityEngine.*`、`0Harmony`），还原 Harmony 动态方法为原方法：命中第三方模组时反查 `WorldBoxMod.LoadedMods` 输出模组名（或命名空间），命中原版时标注「出错的代码在原版里」。仅在写日志时执行，零常态开销。

**拦截覆盖范围**：
- **单位批处理**：`BatchActors.b4_checkTaskVerifier`、`b6_0_updateDecision`、`b6_updateAI`（由 `Guard.cs` 接管循环）逐单位捕获；首次异常调用 `cancelAllBeh` 中止动作，复发时先移出军队再中止。
- **通用批处理**：`Batch.runUpdater`（挂于 `Batch<Actor>`，因引用类型共享泛型代码覆盖全部批次）挂 Finalizer。
- **逐对象更新**（`Patch_IsolateObjects`）：`City.update`、`War.update`、`Kingdom.updateCiv`（异常时放弃当前任务并休眠 5 秒，避免阻塞后续国家立王）、`Alliance.update`、`Clan.checkMembersForNewChief`、`Army.checkCaptainExistence`、`Plot.updateProgress` / `updateAnimations`（异常取消密谋）、`Status.update` / `updateAnimationFrame`（异常结束状态）。
- **子系统与主循环**：`MapBox` 各子系统 `update`、`updateSimulation`、`PlayerControl.updateControls`、`NameplateManager.update`、`renderStuff` 均独立挂载 Finalizer。
- **并行属性重算**：不经 `runUpdater`，由并行阶段内模组补丁各自捕获。
- **弹道更新**：`ProjectileManager.updateProjectiles` 逐支捕获，异常弹道立即移除，防止阻塞后续登记。

开发命令 `safety throw on` 可注入单城每帧异常以验证隔离与日志节流。

## 原版已知缺陷修复

- **已销毁国家的飞行弹道**：弹道每帧按发射时记录的国家索敌，若该国已被销毁（`asset` 清空）则每帧空引用卡死。索敌前校验国家有效性，失效时回退至射手当前国家，仍无效则判未命中正常落地；同时按路径记录绕过弹道检查提前销毁国家的调用栈（可用 `bench arrow` 复现）。
- **半成品国家销毁死循环**：原版 `City.makeOwnKingdom` 未校验新君主物种是否存在文明王国或是否残留已销毁国家引用，导致生成无 `asset` 的残缺国家并在次帧销毁写日志时永久抛空引用。模组所有自立建国入口统一通过 `Feudal.CanFound` 预检；并由 `Patch_BrokenKingdomLog` 在销毁无 `asset` 国家时跳过灭亡日志。

## 根因治理与巡检

异常隔离仅阻断故障扩散，根因仍须修复。最常见根因是持有已销毁对象引用（如城市丢失后原版 `Army.getKingdom` 返回已销毁旧国）；模组中读取军队所属国家一律使用 `Orders.KingdomOf`（已销毁返回 `null`）。

`tools/perf-check.sh` 校验运行期异常计数为 0；`check` 开发命令与 `tools/soak.sh` 长跑巡检用于发现不抛异常的引用一致性破坏（如失效宗主、孤立单位）。
