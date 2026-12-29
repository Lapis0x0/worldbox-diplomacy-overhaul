using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace DiplomacyOverhaul.Perf
{
    // 开发命令通道：由 tools/dev.sh 写入 bin/dev/cmd.txt，逐帧顺序执行并输出至 bin/dev/out.log（仅存在 bin/ 目录时启用）。
    //
    // 命令列表（每行一条；执行规则见 Batch.cs）：
    //   load <存档目录>                       复制至 bin/dev/run_save 并加载，完成后继续
    //   save <存档目录>                       保存当前世界至指定目录
    //   years <年数> [速度=x20]               推进指定游戏年数，每年输出 @year
    //   run <秒> <速度>                       按指定速度推进指定真实秒数
    //   wait <秒>                             暂停世界并等待指定真实秒数
    //   camera reset | <x> <y> <zoom> | <国家> [zoom] | zoom <目标> <秒>   重置或移动镜头（按国家名对准首都）；zoom 平滑缩放
    //   opt <字段名|all> <on|off>             切换性能优化开关
    //   debugopt <选项> <on|off>              切换原版 DebugOption
    //   settings [页 id]                      打开模组设置窗口
    //   tune <id> <值>                        修改设置面板中的数值或开关
    //   setting <分组> <开关> <true|false>    修改模组配置项
    //   mil [guard [国家数]]                  输出军队/禁军/驻防/欠饷状态；guard 列出各国禁军编队详情
    //   measure <标签> <秒> <速度|paused> [detail] [mono]   统计帧耗时（detail 启用原版 Bench，mono 统计脚本 Update/LateUpdate）
    //   probe <类型.方法> ...                 为 detail 测量追加临时计时目标；无参数则清空
    //   shot <名字>                           截图至 bin/dev/shots/<名字>.png
    //   burst <名字> <张数> <间隔秒> [速度]   连续截图至 bin/dev/shots/<名字>_000.png
    //   pref <原版设置名> [on|off]            查询或修改原版布尔配置
    //   lang [语言 id]                        查询或切换游戏语言
    //   world new [尺寸] | wipe | civs <种族,...> <群数> <人数> [间距] | stat | rename | palette | color <国家> <色号>   造世界、重起英文名、换国家颜色
    //   record <名字> <秒数> [fps=30] | wait  后台录屏并保存为 jpg 序列；wait 等待录制结束
    //   rename <国家> <新名>                  修改国家名称
    //   layers                                按排序层与层内顺序统计活跃渲染器
    //   fav <items|units> <数量>              随机标记收藏物品或单位
    //   hudspam <每秒条数> <秒>               向左上角事件提示高频发送消息并统计同时存活条目数（非阻塞）
    //   uitree <窗口 id|res:路径> [深度]      输出窗口或预制件节点层级
    //   uihit <窗口 id> <节点路径>            在节点中心执行射线检测并列出命中对象
    //   uiclick <窗口 id> <路径或名称>        向节点发送点击事件并输出活跃窗口
    //   uipress <窗口 id> <节点名> [x y]      在节点中心（或节点内坐标）模拟完整射线按下/抬起/点击
    //   uidrag <窗口 id> <节点名> x1 y1 x2 y2  在节点内从 (x1,y1) 拖到 (x2,y2)（左上为原点、y 向下）
    //   uitype <窗口 id> <节点名> <文字>      向输入框写入文本并触发 onEndEdit
    //   uihover <窗口 id> <节点路径>          向节点发送 pointerEnter 事件
    //   uiscroll <窗口 id> <位置>             设置滚动视图纵向位置（1 顶端，0 底端）
    //   uitabs <窗口 id>                      列出窗口原版页签及其关联节点
    //   uifind <名字> [children]              搜索场景中同名节点（含未激活）
    //   uiselect <国家>                       选中并检视指定国家
    //   uiopen <窗口 id>                      打开指定窗口（基于当前选中对象）
    //   uiside [situation]                    触发右下角议会或局势侧边按钮
    //   power <神力 id>                       触发神力栏指定按钮
    //   mapclick <国家>                       按当前地图视图点击该国首都地块
    //   tab <页签 id>                         切换神力栏页签
    //   zones <1|-1|图层 id>                  轮换地图图层至步进或指定图层
    //   gcinfo | gc | heap <标签> [行数]      输出 GC 与托管堆信息 / 执行完整 GC / 遍历托管堆统计类型占用
    //   parl [list [数量]]                    列出城市最多国家的议会席位、立场、政策与议案
    //   parl stats | regime | boats [数量]    统计政策选项分布 / 政制分布 / 港口运输船与陆军均伤
    //   parl set <国家> <政策 id> <选项>      直接修改国家政策
    //   parl draft [数量] | sim <轮数>        输出各方提案评估 / 模拟多轮议会并还原状态
    //   parl show|session|open [国家] [页签]  查看议会 / 立即召开议会 / 打开议会窗口
    //   parl lock <国家> <政策 id>            切换政策锁定状态
    //   parl tribute | renown | tally [reset] 输出税收与贡赋明细 / 君主与城主声望 / 议案表决统计
    //   parl election [国家] | vote [国家]    打开选举窗口 / 模拟一次执政选举（不生效）
    //   parl rel [国家] [open <氏族名>]       输出氏族间好感明细或打开氏族窗口
    //   parl bill <国家> <政策 id> <选项>     模拟一次议案表决（不生效）
    //   parl bloc <国家> [序号] | blocs [国家|all]   打开集团窗口 / 输出集团成员与外交意向
    //   parl courts [reset] | found|court|leave <国家> <氏族> [目标]   拉拢统计 / 直接组建、拉拢或脱离集团
    //   branch stats|list|clan|split|annex|check|bench   支系统计、查询、分裂、吞并、一致性校验与耗时基准
    //   sit [国家] | open|set|end|tick|collapse|mutiny|regency|arrears|who|rebellion|crown|vacant|sim|decline|mandate|vassal|advance|window|strife
    //                                         局势查询、触发、调参、结案、推演与统计
    //   treasury [国家] | open|close|tabs|all|eff   国库账本查询、窗口、结算与行政效率统计
    //   works [国家] | stats                  国家营建名额与全球建筑分布统计
    //   arms [数量] | run | storage <国家>    军械制式与禁军装备统计 / 立即结算 / 城池仓库详情
    //   bench stress|realms|battle|run|arrow  构造压测帝国、议会测试世界、远程对射场景及运行基准测试
    //   watch <标签> <游戏秒> <速度>          按游戏时间统计 bench battle 参战单位状态并输出 @watch
    //   safety [fail <系统> [次数] | reset | throw [kingdom] on|off]   查询/模拟熔断状态及注入异常测试异常回退
    //   kings [kill | ages]                   统计无君主国家（kill 先击杀所有君主）或君主年龄与能力分布
    //   check                                 巡检附庸、城市、单位、军队、弹道与战争的引用完整性，输出 @violation
    //   year                                  输出 @year <当前年份>
    //   sprites <资源目录> [关键词]           列出贴图名称、纹理、尺寸与九宫格边距
    //   field <类型.字段> [值]                读写已加载程序集中的静态字段
    //   borders on|off|stats|palette|sieges|siege|annex|wars|verify|labels|lift|mouse|holes|probe
    //                                         平滑边界开关、性能统计、色板、攻城测试、边校验与调试探针
    //   mark <文字>                           原样输出标记行用于脚本分段
    public static class Dev
    {
        public static bool Enabled;
        static string _dir;
        static bool _ready;

        public static void Start(string pFolder)
        {
            Enabled = Directory.Exists(Path.Combine(pFolder, "bin"));
            if (!Enabled) return;
            _dir = Path.Combine(pFolder, "bin", "dev");
            Directory.CreateDirectory(_dir);
            Batch.Start(_dir);
            _ready = false;
            Measure.Abort();
            BattleDev.Abort();
        }

        public static void Stop()
        {
            if (Enabled) Batch.Stop();
            Measure.Abort();
            BattleDev.Abort();
            Enabled = false;
        }

        public static string Dir => _dir;

        public static readonly Dictionary<string, double> Timings = new Dictionary<string, double>();
        public static readonly Dictionary<string, (double ms, string kingdom)> Worst = new Dictionary<string, (double, string)>();
        const double SpikeMs = 16.0;
        public const double KingdomBudgetMs = 4.0;

        public static void Timed(string pName, long pStart, Kingdom pKingdom = null)
        {
            double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - pStart) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            if (pKingdom == null)
            {
                Timings[pName] = ms;
                if (ms > SpikeMs) Log($"@spike {pName} {ms:F1}ms");
                return;
            }
            Timings.TryGetValue(pName, out double sum);
            Timings[pName] = sum + ms;
            if (!Worst.TryGetValue(pName, out var worst) || ms > worst.ms) Worst[pName] = (ms, pKingdom.name);
            if (ms > KingdomBudgetMs) Log($"@spike {pName} {pKingdom.name} {ms:F1}ms");
        }

        internal static Kingdom FindKingdom(string pKey)
        {
            if (pKey == null) return World.world.kingdoms.OrderByDescending(k => k.countCities()).FirstOrDefault();
            if (long.TryParse(pKey, out long id)) return World.world.kingdoms.get(id) ?? throw new ArgumentException("没有国家 " + pKey);
            return World.world.kingdoms.FirstOrDefault(k => k.data.name == pKey) ?? throw new ArgumentException("没有国家 " + pKey);
        }

        public static void Log(string pLine)
        {
            if (pLine.TrimStart().StartsWith("!")) Batch.Fail(pLine.Trim());
            Debug.Log("[perf] " + pLine);
            try { File.AppendAllText(Path.Combine(_dir, "out.log"), pLine + "\n"); }
            catch { }
        }

        internal static void Update()
        {
            if (!_ready && Config.game_loaded && !SmoothLoader.isLoading())
            {
                _ready = true;
                Log("ready");
            }
            Measure.Tick();
            HudDev.Tick();
            BattleDev.Tick();
            SiegeDev.Tick();
            Batch.Update(_ready);
        }

        internal static void Run(string pLine)
        {
            string[] a = pLine.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            Log("> " + pLine);
            switch (a[0])
            {
                case "load": Load(pLine.Substring(5).Trim()); break;
                case "save":
                    {
                        string dir = pLine.Substring(5).Trim();
                        SaveManager.saveWorldToDirectory(dir);
                        Log($"  saved {dir} year={Date.getCurrentYear()}");
                    }
                    break;
                case "speed":
                    Log("! 没有 speed 命令：速度写在推进的那一条上，如 years 50 x5、measure base 30 x5");
                    break;
                case "pause":
                    Log("! 没有 pause 命令：世界默认停着，只有 years、run、measure、watch 让它走，走完就停");
                    break;
                case "run":
                {
                    float left = Time.realtimeSinceStartup + F(a[1]);
                    Batch.Run(a[2], () => Time.realtimeSinceStartup >= left);
                    break;
                }
                case "mark": Log(pLine); break;
                case "wait":
                    float until = Time.realtimeSinceStartup + F(a[1]);
                    Batch.Wait(() => Time.realtimeSinceStartup >= until);
                    break;
                case "years":
                {
                    int years = int.Parse(a[1]), first = Date.getCurrentYear(), last = first;
                    string speed = a.Length > 2 ? a[2] : "x20";
                    float began = Time.realtimeSinceStartup;
                    Batch.Run(speed, () =>
                    {
                        int now = Date.getCurrentYear();
                        if (now != last)
                        {
                            last = now;
                            Log($"@year {now} {now - first}/{years} {(Time.realtimeSinceStartup - began) / (now - first):0.0}秒/年 {speed}");
                        }
                        return now >= first + years;
                    });
                    break;
                }
                case "camera": Camera(a); break;
                case "debugopt":
                    DebugConfig.setOption((DebugOption)Enum.Parse(typeof(DebugOption), a[1]), a[2] == "on");
                    Log($"  {a[1]} = {DebugConfig.isOn((DebugOption)Enum.Parse(typeof(DebugOption), a[1]))}");
                    break;
                case "mil" when a.Length > 1 && a[1] == "guard":
                    foreach (Kingdom k in World.world.kingdoms.Where(k => k.isAlive() && k.isCiv()).OrderByDescending(k => k.countCities()).Take(a.Length > 2 ? int.Parse(a[2]) : 8))
                    {
                        Log($"  {k.name} cities={k.countCities()} capital={k.capital?.name ?? "-"} war={World.world.wars.hasWars(k)} ports={k.getCities().Sum(c => c.buildings.Count(b => b.component_docks != null && !b.isRekt()))} sectors={GuardAI.DescribeSectors(k)}");
                        foreach (City c in k.getCities())
                        {
                            var near = new List<string>();
                            foreach (City n in c.neighbours_cities)
                                if (n.kingdom != k) near.Add($"{n.name}({n.kingdom?.name ?? "-"}{(n.kingdom != null && Camp.Same(n.kingdom, k) ? ",同阵营" : "")})");
                            if (near.Count > 0) Log($"    边境 {c.name}: {string.Join(" ", near)}");
                        }
                        foreach (Army army in World.world.armies)
                            if (Guard.Is(army) && Orders.HasUnits(army) && Orders.KingdomOf(army) == k) Log("    " + GuardAI.Describe(army));
                    }
                    break;
                case "mil":
                {
                    int guardArmies = 0, guardUnits = 0, members = 0, foreign = 0, attacking = 0, stations = 0, armies = 0, unpaidCities = 0, unpaidKingdoms = 0;
                    foreach (Army army in World.world.armies)
                    {
                        armies++;
                        if (Guard.Is(army))
                        {
                            guardArmies++;
                            guardUnits += army.countUnits();
                            Kingdom owner = Orders.KingdomOf(army);
                            foreach (Actor u in army.units)
                                if (u.isAlive() && u.kingdom != owner) foreign++;
                        }
                        if (Orders.Target(army) != null) attacking++;
                        if (Orders.HasStation(army)) stations++;
                    }
                    foreach (Kingdom k in World.world.kingdoms)
                    {
                        if (!k.isAlive()) continue;
                        if (Guard.Penalty(k) > 0f) unpaidKingdoms++;
                        foreach (City c in k.getCities())
                        {
                            members += Guard.CountMembers(c);
                            if (Treasury.Penalty(c) > 0f) unpaidCities++;
                        }
                    }
                    int settled = 0, alive = 0, year = Date.getCurrentYear();
                    foreach (Kingdom k in World.world.kingdoms)
                    {
                        if (!k.isAlive()) continue;
                        alive++;
                        k.data.get("vd_year_settled", out int y, -1);
                        if (y == year) settled++;
                    }
                    Log($"  year={year} month={Date.getCurrentMonth()} settledThisYear={settled}/{alive} months={string.Join(",", World.world.kingdoms.Where(k => k.isAlive()).Select(k => k.id % 12 + 1).OrderBy(m => m))}");
                    var doing = World.world.armies.Where(x => Orders.HasUnits(x) && Orders.Target(x) != null && !x.getCaptain().isRekt())
                        .GroupBy(x => (Guard.Is(x) ? "禁军" : "地方军") + (x.getCaptain().current_tile.isSameIsland(Orders.Target(x).getTile()) ? "同岛:" : "跨海:")
                            + (x.getCaptain().isFighting() ? "交战" : x.getCaptain().ai?.task?.id ?? "-"))
                        .OrderByDescending(g => g.Count()).Select(g => g.Key + "×" + g.Count());
                    var sizes = World.world.armies.Where(x => Guard.Is(x) && Orders.HasUnits(x)).Select(x => x.countUnits()).ToList();
                    Log($"  禁军规模 编队={sizes.Count} 平均={(sizes.Count == 0 ? 0 : sizes.Average()):0} 1-4人={sizes.Count(n => n < 5)} 5-19人={sizes.Count(n => n >= 5 && n < 20)} 20-49人={sizes.Count(n => n >= 20 && n < 50)} 50人以上={sizes.Count(n => n >= 50)}");
                    var locals = World.world.armies.Where(x => !Guard.Is(x) && Orders.HasUnits(x) && x.getCity() != null && Orders.KingdomOf(x) != null
                        && World.world.wars.hasWars(Orders.KingdomOf(x)) && LocalAI.Conservative(Orders.KingdomOf(x))).ToList();
                    int away = locals.Count(x => Orders.GetGarrison(x) != null && Orders.GetGarrison(x) != x.getCity());
                    Log($"  交战国地方军 共={locals.Count} 出击={locals.Count(x => Orders.Target(x) != null)} 驻外城={away} 其中友邦城={locals.Count(x => Orders.GetGarrison(x) != null && Orders.GetGarrison(x).kingdom != Orders.KingdomOf(x))} 留本城={locals.Count(x => Orders.Target(x) == null && (Orders.GetGarrison(x) == null || Orders.GetGarrison(x) == x.getCity()))}"
                        + $" 本国无接壤={locals.Count(x => !Orders.KingdomOf(x).getCities().Any(c => c.neighbours_cities.Any(n => n.kingdom != null && n.kingdom.isEnemy(Orders.KingdomOf(x)))))}");
                    Log("  进攻中的队长 " + string.Join(" ", doing));
                    Log($"  military={Military.On} armies={armies} guardArmies={guardArmies} guardUnits={guardUnits} members={members} foreign={foreign} attacking={attacking} cityTargets={World.world.cities.Count(c => c.target_attack_city != null)} stations={stations} unpaidKingdoms={unpaidKingdoms} unpaidCities={unpaidCities}");
                    break;
                }
                case "settings":
                    SettingsWindow.Open(a.Length > 1 ? a[1] : null);
                    break;
                case "tune":
                {
                    Knob k = Tune.FindKnob(a[1]);
                    Toggle t = Tune.FindToggle(a[1]);
                    if (k != null) Tune.Set(k, float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture));
                    else if (t != null) Tune.Set(t, bool.Parse(a[2]));
                    Log($"  {a[1]} = {(k != null ? k.Value.ToString() : t != null ? t.On.ToString() : "未知")}");
                    break;
                }
                case "setting":
                    Settings.Set(a[1], a[2], bool.Parse(a[3]));
                    Log($"  {a[1]}.{a[2]} = {a[3]}");
                    break;
                case "opt":
                    if (!Opt.Set(a[1], a[2] == "on")) Log("! unknown opt " + a[1]);
                    Log("  " + Opt.Describe());
                    break;
                case "probe":
                    Measure.Probes.Clear();
                    Measure.Probes.AddRange(a.Skip(1));
                    Log("  probes: " + string.Join(" ", Measure.Probes));
                    break;
                case "measure":
                    if (a.Length < 4) { Log("! measure <标签> <秒> <速度|paused> [detail] [mono]"); break; }
                    if (a[3] != "paused") Batch.Run(a[3], () => !Measure.Running);
                    else Batch.Wait(() => !Measure.Running);
                    Measure.Begin(a[1], F(a[2]), a.Skip(4).Contains("detail"), a.Skip(4).Contains("mono"));
                    break;
                case "hudspam": HudDev.Start(F(a[1]), F(a[2])); break;
                case "watch":
                    if (a.Length < 4) { Log("! watch <标签> <游戏秒> <速度>"); break; }
                    Batch.Run(a[3], () => !BattleDev.Running);
                    BattleDev.Begin(a[1], F(a[2]));
                    break;
                case "burst":
                {
                    string dir = Path.Combine(_dir, "shots");
                    Directory.CreateDirectory(dir);
                    string name = a[1];
                    int total = int.Parse(a[2]), taken = 0;
                    float gap = F(a[3]), nextShot = 0f;
                    Func<bool> shoot = () =>
                    {
                        if (Time.realtimeSinceStartup < nextShot) return false;
                        if (taken >= total) return true;
                        ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"{name}_{taken:000}.png"));
                        taken++;
                        nextShot = Time.realtimeSinceStartup + gap;
                        return false;
                    };
                    if (a.Length > 4) Batch.Run(a[4], shoot);
                    else Batch.Wait(shoot);
                    break;
                }
                case "pref":
                    if (a.Length > 2) PlayerConfig.setOptionBool(a[1], a[2] == "on");
                    Log($"  {a[1]} = {PlayerConfig.optionBoolEnabled(a[1])}");
                    break;
                case "lang":
                    if (a.Length > 1) LocalizedTextManager.instance.setLanguage(a[1]);
                    // 其他模组在切换语言时报错会弹出控制台，遮挡截图
                    World.world.console.Hide();
                    Log("  language = " + LocalizedTextManager.instance.language);
                    break;
                case "record":
                    if (a[1] == "wait") Batch.Wait(() => RecordDev.Done);
                    else RecordDev.Start(Path.Combine(_dir, "shots", a[1]), F(a[2]), a.Length > 3 ? F(a[3]) : 30f);
                    break;
                case "shot":
                    string shots = Path.Combine(_dir, "shots");
                    Directory.CreateDirectory(shots);
                    ScreenCapture.CaptureScreenshot(Path.Combine(shots, a[1] + ".png"));
                    float shot_until = Time.realtimeSinceStartup + 1f;
                    Batch.Wait(() => Time.realtimeSinceStartup >= shot_until);
                    break;
                case "uitree":
                    if (a[1].StartsWith("res:")) UiTree(Resources.Load<GameObject>(a[1].Substring(4))?.transform, 0, a.Length > 2 ? int.Parse(a[2]) : 8);
                    else if (ScrollWindow._all_windows.TryGetValue(a[1], out ScrollWindow uw) && uw != null) UiTree(uw.transform, 0, a.Length > 2 ? int.Parse(a[2]) : 8);
                    else Log("  ! no window " + a[1]);
                    break;
                case "uihit":
                    if (ScrollWindow._all_windows.TryGetValue(a[1], out ScrollWindow hw) && hw != null)
                    {
                        RectTransform node = hw.transform.Find(a[2]) as RectTransform;
                        if (node == null) { Log("  ! no node " + a[2]); break; }
                        Canvas canvas = node.GetComponentInParent<Canvas>();
                        Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
                        Vector2 screen = RectTransformUtility.WorldToScreenPoint(cam, node.TransformPoint(node.rect.center));
                        var ped = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current) { position = screen };
                        var hits = new List<UnityEngine.EventSystems.RaycastResult>();
                        UnityEngine.EventSystems.EventSystem.current.RaycastAll(ped, hits);
                        Log($"  screen={screen} hits={hits.Count}");
                        foreach (var h in hits.Take(8))
                        {
                            Transform t = h.gameObject.transform;
                            string path = t.name;
                            for (Transform p = t.parent; p != null && path.Length < 160; p = p.parent) path = p.name + "/" + path;
                            Log($"    {path} sortingOrder={h.sortingOrder} depth={h.depth} module={h.module?.GetType().Name}");
                        }
                        foreach (Canvas c in node.GetComponentsInChildren<Canvas>(true))
                            Log($"    canvas {c.name} override={c.overrideSorting} order={c.sortingOrder} enabled={c.enabled}");
                    }
                    else Log("  ! no window " + a[1]);
                    break;
                case "uiclick":
                    if (ScrollWindow._all_windows.TryGetValue(a[1], out ScrollWindow cw) && cw != null && (cw.transform.Find(a[2]) ?? FindDeep(cw.transform, a[2])) is Transform target)
                    {
                        Log($"  before: current={(AccessTools.Field(typeof(ScrollWindow), "_current_window").GetValue(null) as ScrollWindow)?.screen_id ?? "null"} animating={ScrollWindow.isAnimationActive()}");
                        UnityEngine.EventSystems.ExecuteEvents.Execute(target.gameObject, new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current),
                            UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
                        Log("  open: " + string.Join(" ", ScrollWindow._all_windows.Where(kv => kv.Value != null && kv.Value.gameObject.activeInHierarchy).Select(kv => kv.Key)));
                        Log($"  after: current={(AccessTools.Field(typeof(ScrollWindow), "_current_window").GetValue(null) as ScrollWindow)?.screen_id ?? "null"}");
                    }
                    else Log("  ! no node " + a[1] + " " + (a.Length > 2 ? a[2] : ""));
                    break;
                case "uipress":
                    if (ScrollWindow._all_windows.TryGetValue(a[1], out ScrollWindow pw) && pw != null && FindDeep(pw.transform, a[2]) is Transform pressed)
                    {
                        var es = UnityEngine.EventSystems.EventSystem.current;
                        Canvas canvas = pressed.GetComponentInParent<Canvas>()?.rootCanvas;
                        Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
                        var rt = (RectTransform)pressed;
                        Vector3 at = a.Length > 4 ? new Vector3(rt.rect.xMin + F(a[3]), rt.rect.yMax - F(a[4])) : (Vector3)rt.rect.center;
                        Vector2 screen = RectTransformUtility.WorldToScreenPoint(cam, rt.TransformPoint(at));
                        var ped = new UnityEngine.EventSystems.PointerEventData(es) { position = screen, button = UnityEngine.EventSystems.PointerEventData.InputButton.Left, clickCount = 1 };
                        var hits = new List<UnityEngine.EventSystems.RaycastResult>();
                        es.RaycastAll(ped, hits);
                        Log($"  screen={screen} hits={string.Join(", ", hits.Take(4).Select(h => h.gameObject.name))}");
                        if (hits.Count > 0)
                        {
                            GameObject top = hits[0].gameObject;
                            ped.pointerCurrentRaycast = ped.pointerPressRaycast = hits[0];
                            GameObject down = UnityEngine.EventSystems.ExecuteEvents.ExecuteHierarchy(top, ped, UnityEngine.EventSystems.ExecuteEvents.pointerDownHandler)
                                ?? UnityEngine.EventSystems.ExecuteEvents.GetEventHandler<UnityEngine.EventSystems.IPointerClickHandler>(top);
                            ped.pointerPress = down;
                            // 抬起可能重建界面并销毁节点，名称须先取
                            string downName = down != null ? down.name : "null";
                            UnityEngine.EventSystems.ExecuteEvents.Execute(down, ped, UnityEngine.EventSystems.ExecuteEvents.pointerUpHandler);
                            UnityEngine.EventSystems.ExecuteEvents.Execute(down, ped, UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
                            Log($"  handler={downName} selected={(es.currentSelectedGameObject != null ? es.currentSelectedGameObject.name : "null")}");
                            if (down != null && down && down.GetComponent<UnityEngine.UI.InputField>() is UnityEngine.UI.InputField pf)
                                Log($"  input focused={pf.isFocused} text={pf.text}");
                        }
                    }
                    else Log("  ! no node " + a[1] + " " + (a.Length > 2 ? a[2] : ""));
                    break;
                case "uimove":
                    if (ScrollWindow._all_windows.TryGetValue(a[1], out ScrollWindow mw) && mw != null && FindDeep(mw.transform, a[2]) is RectTransform pointed)
                    {
                        Canvas canvas = pointed.GetComponentInParent<Canvas>()?.rootCanvas;
                        Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
                        var ped = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current)
                        {
                            position = RectTransformUtility.WorldToScreenPoint(cam, pointed.TransformPoint(new Vector3(pointed.rect.xMin + F(a[3]), pointed.rect.yMax - F(a[4]))))
                        };
                        var hits = new List<UnityEngine.EventSystems.RaycastResult>();
                        UnityEngine.EventSystems.EventSystem.current.RaycastAll(ped, hits);
                        if (hits.Count == 0) { Log("  ! no hit"); break; }
                        ped.pointerCurrentRaycast = hits[0];
                        UnityEngine.EventSystems.ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, ped, UnityEngine.EventSystems.ExecuteEvents.pointerMoveHandler);
                    }
                    else Log("  ! no node " + a[1] + " " + a[2]);
                    break;
                case "uidrop":
                    if (_held != null) Release(_held);
                    _held = null;
                    break;
                case "uidrag":
                    if (ScrollWindow._all_windows.TryGetValue(a[1], out ScrollWindow dw) && dw != null && FindDeep(dw.transform, a[2]) is Transform dragged)
                    {
                        var es = UnityEngine.EventSystems.EventSystem.current;
                        Canvas canvas = dragged.GetComponentInParent<Canvas>()?.rootCanvas;
                        Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
                        var rt = (RectTransform)dragged;
                        Vector2 Screen(float x, float y) => RectTransformUtility.WorldToScreenPoint(cam, rt.TransformPoint(new Vector3(rt.rect.xMin + x, rt.rect.yMax - y)));
                        Vector2 from = Screen(F(a[3]), F(a[4])), to = Screen(F(a[5]), F(a[6]));
                        var ped = new UnityEngine.EventSystems.PointerEventData(es) { position = from, pressPosition = from, button = UnityEngine.EventSystems.PointerEventData.InputButton.Left };
                        var hits = new List<UnityEngine.EventSystems.RaycastResult>();
                        es.RaycastAll(ped, hits);
                        if (hits.Count == 0) { Log("  ! no hit"); break; }
                        GameObject top = hits[0].gameObject;
                        ped.pointerCurrentRaycast = ped.pointerPressRaycast = hits[0];
                        ped.pointerPress = UnityEngine.EventSystems.ExecuteEvents.ExecuteHierarchy(top, ped, UnityEngine.EventSystems.ExecuteEvents.pointerDownHandler);
                        ped.pointerDrag = UnityEngine.EventSystems.ExecuteEvents.GetEventHandler<UnityEngine.EventSystems.IDragHandler>(top);
                        UnityEngine.EventSystems.ExecuteEvents.Execute(ped.pointerDrag, ped, UnityEngine.EventSystems.ExecuteEvents.initializePotentialDrag);
                        UnityEngine.EventSystems.ExecuteEvents.Execute(ped.pointerDrag, ped, UnityEngine.EventSystems.ExecuteEvents.beginDragHandler);
                        ped.dragging = true;
                        for (int i = 1; i <= 8; i++)
                        {
                            ped.position = Vector2.Lerp(from, to, i / 8f);
                            UnityEngine.EventSystems.ExecuteEvents.Execute(ped.pointerDrag, ped, UnityEngine.EventSystems.ExecuteEvents.dragHandler);
                        }
                        if (a.Length > 7 && a[7] == "hold") _held = ped;
                        else Release(ped);
                        Log($"  hit={top.name} down={ped.pointerPress?.name ?? "null"} drag={ped.pointerDrag?.name ?? "null"}");
                    }
                    else Log("  ! no node " + a[1] + " " + (a.Length > 2 ? a[2] : ""));
                    break;
                case "uitype":
                    if (ScrollWindow._all_windows.TryGetValue(a[1], out ScrollWindow tw) && tw != null && FindDeep(tw.transform, a[2])?.GetComponent<UnityEngine.UI.InputField>() is UnityEngine.UI.InputField typed)
                    {
                        typed.text = a[3];
                        typed.onEndEdit.Invoke(a[3]);
                        Log($"  {a[2]} <- {a[3]}");
                    }
                    else Log("  ! no input " + a[1] + " " + (a.Length > 2 ? a[2] : ""));
                    break;
                case "uitabs":
                    if (ScrollWindow._all_windows.TryGetValue(a[1], out ScrollWindow tabsWin) && tabsWin != null)
                        foreach (WindowMetaTab tab in tabsWin.GetComponentsInChildren<WindowMetaTab>(true))
                            Log($"  {tab.name} active={tab.gameObject.activeSelf}: " + string.Join(" ", tab.tab_elements.Where(e => e != null).Select(e => e.name)));
                    else Log("  ! no window " + a[1]);
                    break;
                case "uiscroll":
                    if (ScrollWindow._all_windows.TryGetValue(a[1], out ScrollWindow scrollWin) && scrollWin != null && scrollWin.GetComponentInChildren<UnityEngine.UI.ScrollRect>() is UnityEngine.UI.ScrollRect scrollRect)
                        scrollRect.verticalNormalizedPosition = F(a[2]);
                    else Log("  ! no scroll " + a[1]);
                    break;
                case "uihover":
                    if (ScrollWindow._all_windows.TryGetValue(a[1], out ScrollWindow hoverWin) && hoverWin != null && hoverWin.transform.Find(string.Join(" ", a.Skip(2))) is Transform hovered)
                    {
                        UnityEngine.EventSystems.ExecuteEvents.Execute(hovered.gameObject, new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current),
                            UnityEngine.EventSystems.ExecuteEvents.pointerEnterHandler);
                        // 列表条目以指针移动触发提示
                        UnityEngine.EventSystems.ExecuteEvents.Execute(hovered.gameObject, new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current),
                            UnityEngine.EventSystems.ExecuteEvents.pointerMoveHandler);
                    }
                    else Log("  ! no node " + a[1] + " " + (a.Length > 2 ? a[2] : ""));
                    break;
                case "power":
                    if (PowerButton.get(a[1]) is PowerButton pb)
                    {
                        if (pb.type == PowerButtonType.Active) pb.clickButton();
                        else pb.clickSpecial();
                        Log($"  selected={World.world.selected_power?.id ?? "none"} tip={WorldTip.instance.text.text.Replace("\n", " | ")}");
                    }
                    else Log("  ! no button " + a[1]);
                    break;
                case "powerarmy":
                    {
                        // powerarmy <国家>：手持「指挥军队」时选中该国人数最多的军队（正常操作依赖鼠标悬停）
                        Army big = Orders.ArmiesOf(FindKingdom(a[1])).OrderByDescending(x => x.countUnits()).FirstOrDefault();
                        if (big == null || World.world.selected_power?.id != Powers.CommandArmy) { Log("  ! no army or power"); break; }
                        Powers.SetArmy(big);
                        Log($"  army={big.name} units={big.countUnits()} map={World.world.selected_power.force_map_mode}");
                    }
                    break;
                case "powerat":
                    {
                        // powerat <城名|国家>：以当前选中的神力点击该城（国家取首都）所在地块
                        City at = World.world.cities.FirstOrDefault(c => c.isAlive() && c.name == a[1]) ?? FindKingdom(a[1])?.capital;
                        GodPower held = World.world.selected_power;
                        if (at == null || held?.click_special_action == null) { Log("  ! no city or power"); break; }
                        bool done = held.click_special_action(at.getTile(), held.id);
                        Log($"  {held.id} at {at.name}({at.kingdom?.name}) done={done} tip={WorldTip.instance.text.text.Replace("\n", " | ")}");
                    }
                    break;
                case "endwar":
                    {
                        Kingdom wk = FindKingdom(a[1]);
                        foreach (War w in new List<War>(wk.getWars()))
                        {
                            if (w.hasEnded() || !w.isMainAttacker(wk)) continue;
                            string foe = w.main_defender?.name;
                            if (a.Length > 3) PeaceTalks.Settle(w, a[2] == "win" ? wk : w.main_defender, a[2] == "win" ? w.main_defender : wk, (Treaty)int.Parse(a[3]));
                            else World.world.wars.endWar(w, a[2] == "win" ? WarWinner.Attackers : a[2] == "lose" ? WarWinner.Defenders : WarWinner.Peace);
                            Log($"  {wk.name} vs {foe}: {a[2]} overlord={Vassals.GetOverlord(wk)?.name ?? "-"}");
                        }
                    }
                    break;
                case "integration":
                    foreach (Kingdom v in Vassals.GetVassals(FindKingdom(a[1]))) Integration.Set(v, F(a[2]));
                    break;
                case "mapclick":
                    {
                        Kingdom mk = FindKingdom(a.Length > 1 ? a[1] : null);
                        MetaTypeAsset mode = World.world.getCachedMapMetaAsset();
                        if (mk == null || !mk.hasCapital() || mode == null) { Log("  ! no kingdom or map mode"); break; }
                        WorldTile tile = mk.capital.getTile();
                        Log($"  mode={mode.id} tile={tile?.pos} clicked={mode.click_action_zone(tile)}");
                    }
                    break;
                case "tab":
                    {
                        PowersTab shown = null;
                        foreach (PowersTab t in Resources.FindObjectsOfTypeAll<PowersTab>())
                            if (t.name == a[1] && t.gameObject.scene.IsValid()) shown = t;
                        if (shown != null) shown.tryToShowTab();
                        else Log("  ! no tab " + a[1]);
                    }
                    break;
                case "borders":
                    if (a[1] == "stats")
                    {
                        int calls = Borders.BorderMap.Calls;
                        Log($"@borders calls={calls} avg={(calls == 0 ? 0 : Borders.BorderMap.TotalMs / calls):F3}ms max={Borders.BorderMap.MaxMs:F2}ms whole={Borders.BorderMap.WholeMs:F2}ms shaped={Borders.BorderMap.Builds} recolored={Borders.BorderMap.Recolored} layer={Zones.getMapMetaAsset()?.id} option={Zones.getMapMetaAsset()?.getZoneOptionState()} fluid={Zones.getMapMetaAsset()?.isMetaZoneOptionSelectedFluid()} owned={Borders.BorderMap.Owns(Zones.getMapMetaAsset())} edges[{Borders.BorderMap.EdgeCounts}] hover={Borders.BorderMap.HoverName} mouse={World.world.getMouseTilePosCachedFrame()?.pos} overUI={World.world.isOverUI()}");
                        Borders.BorderMap.Calls = Borders.BorderMap.Builds = Borders.BorderMap.Recolored = 0;
                        Borders.BorderMap.TotalMs = Borders.BorderMap.MaxMs = 0;
                    }
                    else if (a[1] == "siege")
                    {
                        Log(SiegeDev.Start(a[2], F(a[3]), a.Length > 4 ? a[4] : null));
                        float siegeUntil = Time.realtimeSinceStartup + 0.5f;
                        Batch.Wait(() => Time.realtimeSinceStartup >= siegeUntil);
                    }
                    else if (a[1] == "lift") Borders.BorderMap.NoLift = a[2] == "off";
                    else if (a[1] == "holes") foreach (string line in Borders.BorderMap.DescribeHoles()) Log(line);
                    else if (a[1] == "labels") foreach (string line in Borders.BorderMap.DescribeLabels()) Log(line);
                    else if (a[1] == "mouse")
                    {
                        if (a[2] == "off") Dev_FakeMouse.Tile = null;
                        else if (a.Length > 3) Dev_FakeMouse.Tile = World.world.GetTile(int.Parse(a[2]), int.Parse(a[3]));
                        else Dev_FakeMouse.Tile = FindKingdom(a[2])?.capital?.getTile();
                        Log($"  mouse={Dev_FakeMouse.Tile?.pos}");
                    }
                    else if (a[1] == "probe")
                        foreach (string line in Borders.BorderMap.Probe(int.Parse(a[2]), int.Parse(a[3]), int.Parse(a[4]))) Log(line);
                    else if (a[1] == "bare")
                    {
                        Kingdom bk = FindKingdom(a[2]);
                        int reach = int.Parse(a[3]), cleared = 0;
                        foreach (int t in new HashSet<int>(Borders.BorderMap.LabelTiles(bk)))
                            foreach (City c in bk.getCities().ToList())
                                foreach (TileZone z in c.zones.ToList())
                                {
                                    WorldTile zt = z.centerTile;
                                    if (Mathf.Abs(zt.x - t % MapBox.width) > reach || Mathf.Abs(zt.y - t / MapBox.width) > reach) continue;
                                    c.removeZone(z);
                                    cleared++;
                                }
                        Log($"  {bk.name} cleared={cleared}");
                    }
                    else if (a[1] == "annex") Log(SiegeDev.Annex(a[2], a.Length > 3 ? a[3] : null));
                    else if (a[1] == "wars") Log(SiegeDev.Wars(int.Parse(a[2])));
                    else if (a[1] == "verify") Log(Borders.BorderMap.VerifyEdges());
                    else if (a[1] == "sieges")
                    {
                        foreach (City c in World.world.cities)
                        {
                            if (c.being_captured_by == null || c.last_visual_capture_ticks <= 0) continue;
                            WorldTile ct = c.getTile();
                            Log($"  {c.name}（{c.kingdom?.name}）← {c.being_captured_by.name} {c.last_visual_capture_ticks}% at {ct?.x} {ct?.y}");
                        }
                        foreach (string line in Borders.BorderMap.DescribeSieges()) Log(line);
                    }
                    else if (a[1] == "palette")
                        foreach (string line in Borders.BorderMap.DescribePalette()) Log(line);
                    else Borders.BorderMap.Enabled = a[1] == "on";
                    break;
                case "zones":
                    if (int.TryParse(a[1], out int step)) AssetManager.hotkey_library.switchZones(step);
                    else
                    {
                        for (int i = 0; i < 64 && Zones.getMapMetaAsset()?.id != a[1]; i++) AssetManager.hotkey_library.switchZones(1);
                        if (Zones.getMapMetaAsset()?.id != a[1]) { Log("! no layer " + a[1]); break; }
                    }
                    Log("  now: " + (Zones.getMapMetaAsset()?.id ?? "none"));
                    break;
                case "uifind":
                    foreach (Transform t in Resources.FindObjectsOfTypeAll<Transform>())
                    {
                        if (t.name != a[1] || !t.gameObject.scene.IsValid()) continue;
                        string path = t.name;
                        for (Transform p = t.parent; p != null; p = p.parent) path = p.name + "/" + path;
                        Log($"  {path} active={t.gameObject.activeInHierarchy} siblings={(t.parent != null ? t.parent.childCount : 0)} index={t.GetSiblingIndex()}");
                        if (a.Length > 2 && a[2] == "children")
                            for (int ci = 0; ci < t.childCount; ci++) Log($"    {ci} {t.GetChild(ci).name} active={t.GetChild(ci).gameObject.activeSelf}");
                    }
                    break;
                case "uihideall":
                    ScrollWindow.hideAllEvent(false);
                    break;
                case "layers":
                    {
                        foreach (SortingLayer layer in SortingLayer.layers) Log($"  layer {layer.value} {layer.name}");
                        var groups = new SortedDictionary<string, int>();
                        foreach (Renderer r in UnityEngine.Object.FindObjectsOfType<Renderer>())
                        {
                            if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                            string n = System.Text.RegularExpressions.Regex.Replace(r.gameObject.name, @"[\s\d()]+$", "");
                            string parent = r.transform.parent != null ? r.transform.parent.name : "-";
                            string k = $"{SortingLayer.GetLayerValueFromID(r.sortingLayerID),3} {r.sortingLayerName,-12} order={r.sortingOrder,4} {r.GetType().Name,-14} {parent}/{n}";
                            groups[k] = groups.TryGetValue(k, out int c) ? c + 1 : 1;
                        }
                        foreach (var g in groups) Log($"  {g.Key} ×{g.Value}");
                    }
                    break;
                case "rename":
                    {
                        Kingdom k = FindKingdom(a[1]);
                        string old = k.name;
                        k.setName(a[2]);
                        Log($"  {old} → {k.name}");
                    }
                    break;
                case "uiselect":
                    MetaType.Kingdom.getAsset().selectAndInspect(FindKingdom(a.Length > 1 ? a[1] : null), pCheckNameplate: false);
                    break;
                case "uiopen":
                    ScrollWindow.showWindow(a[1]);
                    break;
                case "uiside":
                    var side = AccessTools.Field(typeof(ParliamentWindow), "_side").GetValue(null) as UiMover;
                    var sideButton = side?.transform.Find(a.Contains("situation") ? "SituationButton" : "Button")?.GetComponent<UnityEngine.UI.Button>();
                    if (sideButton == null) Log("  ! no side button");
                    else if (a.Contains("hover"))
                    {
                        sideButton.GetComponent<HoverPointer>().show();
                        break;
                    }
                    else sideButton.onClick.Invoke();
                    Log("  open: " + string.Join(" ", ScrollWindow._all_windows.Where(kv => kv.Value != null && kv.Value.gameObject.activeInHierarchy).Select(kv => kv.Key)));
                    break;
                case "allocprobe":
                    try
                    {
                        foreach (int n in new[] { 100, 1000, 100000 })
                        {
                            long a0 = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
                            var junk = new object[n / 8];
                            long a1 = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
                            var list = new List<object>();
                            for (int i = 0; i < n / 32; i++) list.Add(new object());
                            long a2 = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
                            Log($"  used-size delta: array of ~{n}B -> {a1 - a0}; {n / 32} small objects (~{n / 32 * 16 + n / 4}B) -> {a2 - a1} ({junk.Length})");
                        }
                    }
                    catch (Exception e) { Log("  GetAllocatedBytesForCurrentThread failed: " + e.GetType().Name + " " + e.Message); }
                    break;
                case "gcinfo":
                    Log($"  incremental={UnityEngine.Scripting.GarbageCollector.isIncremental} mode={UnityEngine.Scripting.GarbageCollector.GCMode} slice_ns={UnityEngine.Scripting.GarbageCollector.incrementalTimeSliceNanoseconds} heap={UnityEngine.Profiling.Profiler.GetMonoHeapSizeLong() / 1048576}MB used={UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() / 1048576}MB total_alloc={System.GC.GetTotalMemory(false) / 1048576}MB");
                    break;
                case "gc":
                {
                    long before = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    System.GC.Collect();
                    System.GC.WaitForPendingFinalizers();
                    System.GC.Collect();
                    long after = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
                    Log($"  full gc {sw.ElapsedMilliseconds}ms: used {before / 1048576}MB -> {after / 1048576}MB, heap={UnityEngine.Profiling.Profiler.GetMonoHeapSizeLong() / 1048576}MB");
                    break;
                }
                case "heap": HeapWalk.Run(a[1], a.Length > 2 ? int.Parse(a[2]) : 40); break;
                case "fav": Fav(a[1], int.Parse(a[2])); break;
                case "parl": ParlDev.Run(a); break;
                case "branch": BranchDev.Run(a); break;
                case "sit": SituationDev.Run(a); break;
                case "reform": ReformDev.Run(a); break;
                case "arms": ArmsDev.Run(a); break;
                case "treasury": TreasuryDev.Run(a); break;
                case "works": WorksDev.Run(a); break;
                case "migrate": MigrationDev.Run(a); break;
                case "bench": BenchDev.Run(a); break;
                case "world": WorldDev.Run(a); break;
                case "check": CheckDev.Run(); break;
                case "year": Log("@year " + Date.getCurrentYear()); break;
                case "sprites":
                    foreach (Sprite sp in Resources.LoadAll<Sprite>(a[1]))
                        if (a.Length < 3 || sp.name.Contains(a[2]))
                            Log($"  {sp.name} tex={sp.texture?.name} rect={sp.rect} border={sp.border}");
                    break;
                case "kings" when a.Length > 1 && a[1] == "ages": KingAges(); break;
                case "kings": Kings(a.Length > 1 && a[1] == "kill"); break;
                case "safety":
                    if (a.Length > 2 && a[1] == "fail")
                    {
                        Sys sys = (Sys)Enum.Parse(typeof(Sys), a[2], true);
                        int n = a.Length > 3 ? int.Parse(a[3]) : 1;
                        for (int i = 0; i < n; i++) Safety.Fail(sys, "开发命令模拟", new InvalidOperationException("safety fail"));
                    }
                    else if (a.Length > 1 && a[1] == "reset") { Safety.Reset(); Isolation.Reset(); }
                    else if (a.Length > 3 && a[1] == "throw" && a[2] == "kingdom") Dev_ThrowInKingdomAI.On = a[3] == "on";
                    else if (a.Length > 3 && a[1] == "throw" && a[2] == "mod") IsolationDev.ThrowAsMod(a[3] == "on");
                    else if (a.Length > 2 && a[1] == "throw") Dev_ThrowInCity.On = a[2] == "on";
                    else if (a.Length > 2 && a[1] == "orphan") IsolationDev.Orphan(a[2]);
                    Log("  " + string.Join(" ", Enum.GetValues(typeof(Sys)).Cast<Sys>().Select(s => s + "=" + (Safety.On(s) ? "on" : "off"))));
                    break;
                case "field":
                {
                    int dot = a[1].LastIndexOf('.');
                    Type type = AccessTools.TypeByName(a[1].Substring(0, dot));
                    var field = type == null ? null : AccessTools.Field(type, a[1].Substring(dot + 1));
                    if (field == null || !field.IsStatic) { Log("! no static field " + a[1]); break; }
                    if (a.Length > 2) field.SetValue(null, Convert.ChangeType(a[2], field.FieldType, CultureInfo.InvariantCulture));
                    Log($"  {a[1]} = {field.GetValue(null)}");
                    break;
                }
                default: Log("! unknown command"); break;
            }
        }

        static void Kings(bool pKill)
        {
            if (pKill)
            {
                foreach (Kingdom k in new List<Kingdom>(World.world.kingdoms))
                    if (k.isAlive() && k.isCiv() && k.hasKing()) k.king.dieSimpleNone();
            }
            int total = 0, empty = 0;
            foreach (Kingdom k in World.world.kingdoms)
            {
                if (!k.isAlive() || !k.isCiv()) continue;
                total++;
                if (k.hasKing()) continue;
                empty++;
                Log($"  {k.data.name} 城 {k.countCities()} 首都城主 {(k.hasCapital() && k.capital.hasLeader() ? "有" : "无")} timer_new_king {k.data.timer_new_king:0.0}");
            }
            Log($"@kings {empty}/{total}");
        }

        static void KingAges()
        {
            int kings = 0, minors = 0;
            var abilities = new List<int>();
            foreach (Kingdom k in World.world.kingdoms)
            {
                if (!k.isAlive() || !k.isCiv() || !k.hasKing()) continue;
                kings++;
                Actor king = k.king;
                if (!king.isAdult()) minors++;
                int adults = 0, kids = 0;
                if (king.clan != null)
                    foreach (Actor u in king.clan.units)
                        if (u.isAlive() && u.kingdom == k) { if (u.isAdult()) adults++; else kids++; }
                abilities.Add(king.stewardship + king.intelligence);
                Log($"  {k.data.name} 城 {k.countCities()} 君主 {king.getName()} 年龄 {king.getAge()} 成年 {king.isAdult()} 幼儿 {king.isBaby()} 管理+智力 {king.stewardship + king.intelligence} 王室 成年 {adults} 未成年 {kids} 文化 {(k.hasCulture() && k.culture.hasTrait("ultimogeniture") ? "幼子继承" : "-")}");
            }
            var all = new List<int>();
            foreach (Actor a in World.world.units)
                if (a.isAlive() && a.isAdult() && a.kingdom != null && a.kingdom.isCiv()) all.Add(a.stewardship + a.intelligence);
            abilities.Sort(); all.Sort();
            string P(List<int> l, int pct) => l.Count == 0 ? "-" : l[System.Math.Min(l.Count - 1, l.Count * pct / 100)].ToString();
            Log($"@kingages minors={minors}/{kings} kings p10={P(abilities, 10)} p50={P(abilities, 50)} p90={P(abilities, 90)} adults({all.Count}) p10={P(all, 10)} p25={P(all, 25)} p50={P(all, 50)} p75={P(all, 75)} p90={P(all, 90)}");
        }

        // uidrag 附带 hold 时保留的拖动，由 uidrop 松开
        static UnityEngine.EventSystems.PointerEventData _held;

        static void Release(UnityEngine.EventSystems.PointerEventData pDrag)
        {
            UnityEngine.EventSystems.ExecuteEvents.Execute(pDrag.pointerPress, pDrag, UnityEngine.EventSystems.ExecuteEvents.pointerUpHandler);
            UnityEngine.EventSystems.ExecuteEvents.Execute(pDrag.pointerDrag, pDrag, UnityEngine.EventSystems.ExecuteEvents.endDragHandler);
        }

        static Transform FindDeep(Transform pRoot, string pName)
        {
            // 窗口重建时旧节点尚未销毁但已隐藏，优先匹配活跃节点
            foreach (Transform t in pRoot.GetComponentsInChildren<Transform>(false))
                if (t.name == pName) return t;
            foreach (Transform t in pRoot.GetComponentsInChildren<Transform>(true))
                if (t.name == pName) return t;
            return null;
        }

        static void Load(string pSource)
        {
            if (!File.Exists(Path.Combine(pSource, "map.wbox"))) { Log("! 没有存档 " + pSource); return; }
            string run = Path.Combine(_dir, "run_save");
            if (Directory.Exists(run)) Directory.Delete(run, true);
            Directory.CreateDirectory(run);
            foreach (string file in Directory.GetFiles(pSource))
            {
                string target = Path.Combine(run, Path.GetFileName(file));
                File.Copy(file, target);
                File.SetAttributes(target, FileAttributes.Normal);
            }
            SaveManager.setCurrentPathAndId(run, SaveManager.currentSlot);
            World.world.save_manager.startLoadSlot();
            float started = Time.realtimeSinceStartup;
            bool seen_loading = false;
            Batch.Wait(() =>
            {
                if (Time.realtimeSinceStartup - started > 180f) { Log("! 读档 180 秒没读完 " + pSource); return true; }
                if (SmoothLoader.isLoading()) seen_loading = true;
                if (!seen_loading && Time.realtimeSinceStartup - started < 30f) return false;
                if (SmoothLoader.isLoading() || !Config.game_loaded) return false;
                // 读档耗时较长时原版会自动弹出日志控制台并影响帧率，此处隐藏
                World.world.console?.Hide();
                Log($"  loaded in {Time.realtimeSinceStartup - started:F1}s units={World.world.units.Count}");
                return true;
            });
        }

        static void UiTree(Transform pNode, int pDepth, int pMax)
        {
            if (pNode == null)
            {
                Log("  ! not found");
                return;
            }
            var rt = pNode as RectTransform;
            string comps = string.Join(",", pNode.GetComponents<Component>().Where(c => c != null && !(c is Transform)).Select(c => c.GetType().Name));
            string box = rt != null ? $" pos={rt.anchoredPosition} size={rt.rect.size}" : "";
            var text = pNode.GetComponent<UnityEngine.UI.Text>();
            Log($"{new string(' ', 2 + pDepth * 2)}{pNode.name}{(pNode.gameObject.activeSelf ? "" : " (off)")} [{comps}]{box}{(text != null ? " \"" + text.text + "\"" : "")}");
            if (pDepth >= pMax) return;
            foreach (Transform c in pNode) UiTree(c, pDepth + 1, pMax);
        }

        static void Camera(string[] a)
        {
            MoveCamera camera = MoveCamera.instance;
            if (a[1] == "reset")
            {
                World.world.centerCamera();
                camera.resetZoom();
                return;
            }
            if (a[1] == "zoom")
            {
                // 按对数插值，镜头在各远近等级上停留的时间相同
                float from = camera.main_camera.orthographicSize, to = F(a[2]), seconds = F(a[3]), start = Time.realtimeSinceStartup;
                Batch.Wait(() =>
                {
                    float t = Mathf.Clamp01((Time.realtimeSinceStartup - start) / seconds);
                    camera.forceZoom(from * Mathf.Pow(to / from, Mathf.SmoothStep(0f, 1f, t)));
                    return t >= 1f;
                });
                return;
            }
            Vector3 pos = camera.main_camera.transform.position;
            if (!float.TryParse(a[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _))
            {
                City capital = FindKingdom(a[1]).capital;
                Vector2 at = capital.last_city_center;
                camera.main_camera.transform.position = new Vector3(at.x, at.y, pos.z);
                camera.forceZoom(a.Length > 2 ? F(a[2]) : 30f);
                return;
            }
            camera.main_camera.transform.position = new Vector3(F(a[1]), F(a[2]), pos.z);
            camera.forceZoom(F(a[3]));
        }

        static void Fav(string pKind, int pCount)
        {
            int done = 0;
            if (pKind == "items")
            {
                foreach (Item item in World.world.items.ToList().OrderBy(_ => Randy.random()))
                {
                    if (done >= pCount) break;
                    if (item.isFavorite() || item.getActor().isRekt()) continue;
                    item.switchFavorite();
                    done++;
                }
            }
            else
            {
                foreach (Actor unit in World.world.units.ToList().OrderBy(_ => Randy.random()))
                {
                    if (done >= pCount) break;
                    if (unit.isFavorite()) continue;
                    unit.switchFavorite();
                    done++;
                }
            }
            Log($"  favorited {done} {pKind}");
        }

        static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
    }

    // 挂在 Prefix 以确保世界更新抛出异常时开发命令通道仍可执行
    [SafeBy("Dev.Update 逐条命令兜住，只在开发时启用")]
    [HarmonyPatch(typeof(MapBox), "Update")]
    static class Dev_Update
    {
        static bool Prepare() => Dev.Enabled;

        static void Prefix() => Dev.Update();
    }

    [SafeBy("只在开发时启用，只换返回值")]
    [HarmonyPatch]
    static class Dev_FakeMouse
    {
        public static WorldTile Tile;

        static bool Prepare() => Dev.Enabled;

        [HarmonyPostfix, HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.getMouseTilePosCachedFrame))]
        static void Cached(ref WorldTile __result) { if (Tile != null) __result = Tile; }

        // 原版按这里的结果放大鼠标下国家的城市与军旗标记
        [HarmonyPostfix, HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.getMouseTilePos))]
        static void Live(ref WorldTile __result) { if (Tile != null) __result = Tile; }

        [HarmonyPostfix, HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.isOverUI))]
        static void OverUI(ref bool __result) { if (Tile != null) __result = false; }
    }

    [SafeBy("故意抛异常，只在开发时启用")]
    [HarmonyPatch(typeof(City), nameof(City.update))]
    static class Dev_ThrowInCity
    {
        public static bool On;
        public static Action Foreign;

        static bool Prepare() => Dev.Enabled;

        static void Prefix(City __instance)
        {
            if ((!On && Foreign == null) || __instance != World.world.cities.list[0]) return;
            if (On) throw new InvalidOperationException("safety throw");
            Foreign();
        }
    }

    [SafeBy("故意抛异常，只在开发时启用")]
    [HarmonyPatch(typeof(ai.behaviours.KingdomBehCheckKing), nameof(ai.behaviours.KingdomBehCheckKing.execute))]
    static class Dev_ThrowInKingdomAI
    {
        public static bool On;

        static bool Prepare() => Dev.Enabled;

        static void Prefix(Kingdom pKingdom)
        {
            if (On && pKingdom == World.world.kingdoms.list[0]) throw new InvalidOperationException("safety throw kingdom");
        }
    }
}
