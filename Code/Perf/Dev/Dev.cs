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
    // 开发用的命令通道：tools/dev.sh 把命令写进 bin/dev/cmd.txt，这里每帧按顺序执行，
    // 结果追加到 bin/dev/out.log。只有模组目录里有 bin/ 时才启用，玩家那边不会触发。
    //
    // 命令（每行一条）：
    //   load <存档目录>          复制到 bin/dev/run_save 后读档，等读完再继续
    //   save <存档目录>          把眼下的世界存到这个目录
    //   years <年数> [速度=x20]   让世界走这么多游戏年，每过一年打一行 @year；要让世界跑一段时间用它，别自己轮询
    //   run <秒> <速度>          让世界走这么多真实秒
    //   wait <秒>                世界停着，等这么多真实秒（等界面、动画）
    //   camera reset | camera <x> <y> <zoom> | camera <国家> [zoom]（对准首都）
    //   opt <字段名|all> <on|off>
    //   debugopt <选项> <on|off>   切换原版调试菜单的选项（DebugOption 的名字）
    //   settings [页 id]         打开模组设置窗口（如 settings vd_page_cycle）
    //   tune <id> <值>           改一项设置面板里的数值或开关（如 tune vd_t_prime_at 80）
    //   mil                      军队大修的状态：军队、禁军编队和人数、驻扎中的军队、欠饷的国家和城市
    //   mil guard [国家数]        各国禁军编队的人数、任务、所在的城、驻守或巡逻了几年、防区
    //   setting <分组> <开关> <true|false>   改模组设置，如 setting vd_group_perf vd_perf_enabled false
    //   measure <标签> <秒> <速度|paused> [detail] [mono]   让世界按这个速度走着测帧时间（paused 停着测，只剩渲染）；detail 同时打开原版 Bench 分项计时，
    //                           mono 给所有脚本的 Update/LateUpdate 计时（都有额外开销）
    //   probe <类型.方法> ...     detail 测量时额外计时这些方法（同名重载都算），不带参数则清空
    //   shot <名字>              截图到 bin/dev/shots/<名字>.png
    //   burst <名字> <张数> <间隔秒> [速度]   连拍（写了速度时世界走着拍）到 bin/dev/shots/<名字>_000.png……
    //   pref <原版设置名> [on|off] 查看或改一项原版开关（如 tooltip_units、marks_plots）
    //   record <名字> <秒数> [每秒帧数=30] | record wait   在后台录屏（后面的命令照常执行），缩到宽 1280 的 jpg 存进 bin/dev/shots/<名字>/，用 ffmpeg 合成视频；wait 等录完
    //   rename <国家> <新名>     给国家改名
    //   layers                   各排序层上正开着的渲染器（按层、层内序号、名字归类计数），查谁压在谁上面
    //   fav <items|units> <数量>  随机设一些收藏（走玩家切换收藏的同一个方法）
    //   hudspam <每秒条数> <秒>  往左上角事件提示里塞消息，结束时打印同时存活的条目数；不阻塞，可以接着 measure
    //   uitree <窗口 id|res:资源路径> [深度]   打印窗口或预制件的节点层级：名字、是否激活、组件、位置和尺寸、文字
    //   uihit <窗口 id> <节点路径>   在节点中心做一次界面点击检测，列出挡在那里的东西
    //   uiclick <窗口 id> <节点路径或名字> 对节点发一次点击，打印点完之后开着的窗口
    //   uipress <窗口 id> <节点名>  在节点中心按真实射线点一下，打印打到了谁、输入框是否进入编辑
    //   uitype <窗口 id> <节点名> <文字>   往输入框里填字并结束输入（不走点击）
    //   uihover <窗口 id> <节点路径> 鼠标移到节点上，看悬停提示
    //   uiscroll <窗口 id> <位置>   把窗口的滚动区拉到这个位置（1 顶端，0 底端）
    //   uitabs <窗口 id>          列出窗口的每个原版页签和它切换显示的内容节点
    //   power <神力 id>          像玩家点一下神力栏里这个按钮，如 power vd_bloc_layer 打开集团地图视图
    //   mapclick <国家>          按当前地图视图在这个国家首都的地块上点一下
    //   tab <页签 id>            切到神力栏的这个页签，如 tab noosphere
    //   zones <1|-1|图层 id>     等于按一下 X / Z 轮换地图图层，或一直轮换到这个图层（如 zones kingdom），打印换到的图层
    //   uifind <名字> [children]  找场景里叫这个名字的节点（含未激活的），打印完整路径；children 再列出子节点
    //   uiside [situation]        点右下角的议会按钮（或上面的局势按钮），打印点完之后开着的窗口
    //   uiopen <窗口 id>        打开窗口，内容是当前选中的对象（先 uiselect）
    //   gcinfo                   打印 GC 模式和托管堆大小
    //   heap <标签> [行数]        遍历托管堆，按类型统计个数和大小（很慢）
    //   gc                       强制完整回收，打印回收前后的占用（得到活对象的大小）
    //   parl [list [数量]]        列出城市最多的几个国家的议会：议席、氏族立场、政策、议案
    //   parl stats               各项政策每个选项有多少国家在用
    //   parl regime              各个政制名称有几个国家在用、是哪几个、领袖叫什么
    //   parl set <国家> <政策 id> <选项>   直接改一个国家的政策
    //   parl boats [数量]         城市最多的几个国家每个港口的运输船数、陆上单位的平均伤害
    //   parl draft [数量]         城市最多的几个国家：各股势力的处境、意识形态、各项政策的理想位置、忠诚修正，和它当提案人时收益最高的几项
    //   parl sim <轮数>           每个国家连开几轮议会（立场不变，不写世界日志），统计议案、政策分布和地方势力的忠诚修正，算完恢复原样
    //   parl trait <国家> <氏族名> [特质 id|clear|open]   给议会里的一个氏族加减政见特质，打印它的立场和派系；open 打开氏族窗口；不带参数数各政见有几家
    //   parl show|session|open [国家 id 或名字] [页签]   查看一个国家的议会；session 让它立即开一次议会；open 打开议会窗口（页签 domestic|military|diplomacy，再跟政策 id 展开这一项）
    //   parl lock <国家> <政策 id>   切换这项政策的锁定
    //   parl tribute             各国的税收体制、原版贡赋特质、实际上缴比例、附庸贡赋和政见不合合计
    //   parl election [国家]       打开选举与任命窗口
    //   parl vote [国家]           按眼下的议会选一次执政，只打印候选人（能力、声望、分量）和票数，不生效
    //   parl renown              各国国王的声望，城主声望和能力的分布
    //   parl rel [国家] [open <氏族名>]   各股势力两两之间的好感和明细；open 打开那个家族的窗口
    //   parl bill <国家> <政策 id> <选项>   按眼下的议会表决一份议案，只打印各氏族的票，不生效
    //   parl tally [reset]       表决过的议案数和通过数（玩家的不算），reset 清零
    //   parl bloc <国家> [序号]    打开第几个集团（按议席从大到小）的集团窗口
    //   parl blocs [国家|all]      各集团的成员和成员对集团的好感，每股势力眼下想拉拢谁、想不想脱离集团；all 每个国家一行集团概况
    //   parl courts [reset]       各国拉拢的发起、完成和结果，没成的卡在哪一步
    //   parl found <国家> <氏族> <氏族>   两家直接结成集团（已有集团时把后一家拉进前一家的集团）
    //   parl court <国家> <氏族> <目标>   这一家立即拉拢目标一次（送礼、记恩情、够了就入伙）
    //   parl leave <国家> <氏族>    这一家立即脱离集团
    //   branch stats | branch list [国家] | branch clan <氏族名> | branch split <国家> <氏族名> [城数] | branch annex <国家> <被并国家> | branch check [打乱次数] | branch bench
    //                           支系：总数；一国、一个氏族的支系；一家带着城自立；吞并；自查（同位唯一、打乱顺序、连跑两次、重新读取、悬空引用）；认一遍的耗时
    //   sit [国家] | sit open <局势 id> <国家> | sit set <局势 id> <国家> <进度> | sit end <局势 id> <国家> left|right [结局 id]
    //                           | sit tick <国家> [年数] | sit collapse <国家> | sit mutiny <国家> [outsider] | sit regency <国家> | sit arrears <国家> <年数> | sit who <国家> | sit rebellion <国家> | sit crown <国家> | sit vacant <国家> | sit sim <局势 id> [次数] [each|unpaid] | sit decline <国家> | sit mandate <国家> <天命> | sit vassal <国家> <宗主> [整合度] | sit advance <国家> | sit window <国家> | sit strife [reset]
    //                           局势：列出进行中的局势、推力明细和两头各结局的概率；立即开局（兵变走正式开局、不掷骰子，open vd_sit_mutiny <国家> unpaid 按欠饷开局；党争按开局条件判定一次，够格才开）；拨进度；直接走到一头（可以指定这一头的结局）；只给这个国家推进几年；让它进入崩溃期；反复掷兵变直到发生（outsider 先让战功最高的非王室将领脱离家族）；把禁军积欠设成几年的饷；直接开王权旁落；兵变会由谁领头；列出各家对王室的好感后引发大叛乱、列出起事各方；开共和国称帝；让王室绝嗣并开王位空悬；按眼下的议会推演统计两头比例和年数（兵变另算各结局的概率，unpaid 按欠饷推演）；推进到衰落期；直接设天命（衰落期同步王朝衰落的进度）；把国家收为附庸（测附庸的局势）；王朝周期推进一个阶段；打开局势窗口；各国的党争（两党、进度、推力、行政效率和通过线的修正、解散的议会）和开局、各结局的场数，reset 清零
    //   treasury [国家] | treasury open [国家] | treasury close | treasury tabs | treasury all | treasury eff   一个国家的国库账本（今年、去年）和账簿；open 打开国库窗口；close 立即结一次年账；tabs 列出王国窗口页签栏；all 列出两城以上各国的国库、禁军、积欠和账簿里的欠饷记录；eff 列出两城以上各国的行政效率、城市上限和收缴损耗
    //   works [国家] | works stats   一个国家每座城的建筑数、营建名额和增幅；stats 是全世界各类建筑的城数和领地格子数分布
    //   arms [数量] | arms run | arms storage <国家>   城市最多的几个国家的军械制式、禁军装备分布；run 立即结算一次军械；storage 列出一个国家每座城的兵和仓库装备
    //   bench stress <附庸数>      城市最多的国家把最小的几个国家收为附庸、吞并其余所有国家，造一个大帝国（tools/perf-check.sh 用）
    //   bench realms <国家数>      测议会用：城市最多的几个国家留下，其余国家的城并入首都最近的那个；关掉叛乱和外交（停战）
    //   bench battle <每边人数>     两个最大的国家开战，在两国之间的平地造一道带缺口的山脊，两边各放一批拿弓的战士（测远程视线类模组）
    //   watch <标签> <游戏秒> <速度>       统计 bench battle 放下的兵：存活、射箭和命中、隔山射出的箭、各状态（射击/射程内被挡/接近中/没目标/卡住）占比、
    //                           翻过山脊的、扎堆的、忽略名单长度，写一行 @watch（见 BattleDev.cs）
    //   bench run                 直接调用议会、好感、各定期结算系统等重函数计时，每项一行 @bench <名字> <毫秒>
    //   bench arrow [stale|restore|null]   射一支箭，把它记下的国家换成已销毁的国家，检查弹道兜底（变体见 BenchDev.Arrow）
    //   safety [fail <系统> [次数] | reset | throw on|off | throw kingdom on|off]   各系统熔断状态；fail 模拟某个系统的补丁出错，reset 全部恢复；
    //                           throw 让第一座城的原版更新每帧抛异常，检查原版每帧更新的兜底；
    //                           throw kingdom 让第一个国家检查国王时每次都抛异常，检查逐个国家的兜底
    //   kings [kill]             没有国王（执政）的国家，最后一行 @kings <无主数>/<国家数>；kill 先让所有国王死去
    //   kings ages               各国君主的年龄、是否成年、管理 + 智力、王室里成年和未成年的人数；最后一行是未成年君主数，以及君主和全世界成年人管理 + 智力的分位数
    //   check                    巡检对象之间的关系（附庸、城市、单位、军队、弹道、战争指向的国家都还在），每条违规一行 @violation（tools/soak.sh 用）
    //   year                     写一行 @year <当前年份>
    //   sprites <资源目录> [关键词]  列出目录下的贴图名、所在纹理、尺寸和九宫格边距
    //   field <类型.字段> [值]     读或改任意已加载程序集里的静态字段（测其他模组用），如 field mountain_barrier.barrier_bench.mode 1
    //   borders on|off|stats|palette   平滑边界开关；stats 打印上次清零以来每次上色的平均和最大耗时、最近一次整张重画的耗时、重算几何的块数、各方换色的次数，并清零；
    //                           palette 列出当前图层各方的填充、墨线、浅带和原版颜色；sieges 列出正在被攻的城、进攻方、进度和城中心坐标，各场推进线的方向、可信度和战线记忆；
    //                           siege <城名> <秒> [国名] 挑一个邻国（或给定的国家）宣战，在给定秒数内把这座城的攻城进度推到 99%，然后放手（不易手，见 SiegeDev.cs）；
    //                           annex <城名> [国名] 把这座城划给这个国家（不给就是挨着的一个别国）；wars <对数> 让若干对接壤、不属同一宗藩的国家开战（测打仗时的开销）；verify 全图重新判边，和增量维护的结果逐格比；
    //                           labels 地图国名：各处标注的字号、屏幕上多高、首尾位置，最近一次刷新和最慢一次重排的耗时（并清零）；
    //                           lift on|off 截图时关掉悬停、外交高亮；mouse <国家>|<x> <y>|off 把鼠标所在格钉在这个国家首都（或这一格）；holes 并入的空洞（块数、并给哪座城、位置）；probe <x> <y> <格数> 一行格子的显示归属、边、贴图颜色
    //   mark <文字>              原样写一行，脚本分段用
    //   执行规则（世界默认停着、出错整批中止、取消）见 Batch.cs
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

        // 开发时各定期结算系统的耗时：每月的记最近一次，单次超过一帧（16ms）写一行 @spike；
        // 年结算按国家计，Timings 累加各国，Worst 记最贵的那个国家，单个国家单项超过预算（4ms）写一行 @spike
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

        // 开发命令里的国家参数：id 或国名；不给时是城市最多的国家
        internal static Kingdom FindKingdom(string pKey)
        {
            if (pKey == null) return World.world.kingdoms.OrderByDescending(k => k.countCities()).FirstOrDefault();
            if (long.TryParse(pKey, out long id)) return World.world.kingdoms.get(id) ?? throw new ArgumentException("没有国家 " + pKey);
            return World.world.kingdoms.FirstOrDefault(k => k.data.name == pKey) ?? throw new ArgumentException("没有国家 " + pKey);
        }

        public static void Log(string pLine)
        {
            // 以 ! 开头的是命令失败，整批中止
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
                    // save <存档目录>：把眼下的世界存到这个目录（用来做预热过的测试档）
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
                    int guardArmies = 0, guardUnits = 0, members = 0, stations = 0, armies = 0, unpaidCities = 0, unpaidKingdoms = 0;
                    foreach (Army army in World.world.armies)
                    {
                        armies++;
                        if (Guard.Is(army)) { guardArmies++; guardUnits += army.countUnits(); }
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
                    Log($"  military={Military.On} armies={armies} guardArmies={guardArmies} guardUnits={guardUnits} members={members} stations={stations} unpaidKingdoms={unpaidKingdoms} unpaidCities={unpaidCities}");
                    break;
                }
                case "settings":
                    SettingsWindow.Open(a.Length > 1 ? a[1] : null);
                    break;
                case "tune":
                {
                    // 和玩家在设置窗口里改一样：数值设成 a[2]，开关设成 true/false
                    Knob k = Tune.FindKnob(a[1]);
                    Toggle t = Tune.FindToggle(a[1]);
                    if (k != null) Tune.Set(k, float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture));
                    else if (t != null) Tune.Set(t, bool.Parse(a[2]));
                    Log($"  {a[1]} = {(k != null ? k.Value.ToString() : t != null ? t.On.ToString() : "未知")}");
                    break;
                }
                case "setting":
                    // 和玩家在设置窗口里点开关一样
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
                    // burst <名字> <张数> <间隔秒>：连拍，文件名 <名字>_000.png……，看动画用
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
                    // pref <原版设置名> [on|off]：查看或改一项原版开关（录屏时临时关掉悬停提示之类）
                    if (a.Length > 2) PlayerConfig.setOptionBool(a[1], a[2] == "on");
                    Log($"  {a[1]} = {PlayerConfig.optionBoolEnabled(a[1])}");
                    break;
                case "record":
                    // record <名字> <秒数> [每秒帧数]：在后台录，批处理接着往下走；record wait 等录完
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
                    // uitree <窗口 id> [深度]：打印窗口的节点层级（名字、是否激活、组件、位置和尺寸）
                    if (a[1].StartsWith("res:")) UiTree(Resources.Load<GameObject>(a[1].Substring(4))?.transform, 0, a.Length > 2 ? int.Parse(a[2]) : 8);
                    else if (ScrollWindow._all_windows.TryGetValue(a[1], out ScrollWindow uw) && uw != null) UiTree(uw.transform, 0, a.Length > 2 ? int.Parse(a[2]) : 8);
                    else Log("  ! no window " + a[1]);
                    break;
                case "uihit":
                    // uihit <窗口 id> <节点路径>：在这个节点中心的屏幕位置做一次界面点击检测，列出从上到下挡在那里的东西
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
                    // uiclick <窗口 id> <节点路径>：对这个节点发一次点击，打印点完之后开着的窗口
                    // 路径找不到时按节点名在窗口里找第一个（设置窗口的控件按设置项起名，如 inc_vd_t_prime_at）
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
                    // uipress <窗口 id> <节点名>：在节点中心按真实射线点一下（按下、抬起、点击都发给射线打到的最上层），
                    // 打印打到了谁、点完选中的是谁；点的是输入框就打印它是否进入编辑
                    if (ScrollWindow._all_windows.TryGetValue(a[1], out ScrollWindow pw) && pw != null && FindDeep(pw.transform, a[2]) is Transform pressed)
                    {
                        var es = UnityEngine.EventSystems.EventSystem.current;
                        Canvas canvas = pressed.GetComponentInParent<Canvas>()?.rootCanvas;
                        Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
                        var rt = (RectTransform)pressed;
                        Vector2 screen = RectTransformUtility.WorldToScreenPoint(cam, rt.TransformPoint(rt.rect.center));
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
                            UnityEngine.EventSystems.ExecuteEvents.Execute(down, ped, UnityEngine.EventSystems.ExecuteEvents.pointerUpHandler);
                            UnityEngine.EventSystems.ExecuteEvents.Execute(down, ped, UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
                            Log($"  handler={down?.name ?? "null"} selected={es.currentSelectedGameObject?.name ?? "null"}");
                            if (down != null && down.GetComponent<UnityEngine.UI.InputField>() is UnityEngine.UI.InputField pf)
                                Log($"  input focused={pf.isFocused} text={pf.text}");
                        }
                    }
                    else Log("  ! no node " + a[1] + " " + (a.Length > 2 ? a[2] : ""));
                    break;
                case "uitype":
                    // uitype <窗口 id> <节点名> <文字>：往这个输入框里填字并结束输入，和玩家打完字回车一样
                    if (ScrollWindow._all_windows.TryGetValue(a[1], out ScrollWindow tw) && tw != null && FindDeep(tw.transform, a[2])?.GetComponent<UnityEngine.UI.InputField>() is UnityEngine.UI.InputField typed)
                    {
                        typed.text = a[3];
                        typed.onEndEdit.Invoke(a[3]);
                        Log($"  {a[2]} <- {a[3]}");
                    }
                    else Log("  ! no input " + a[1] + " " + (a.Length > 2 ? a[2] : ""));
                    break;
                case "uitabs":
                    // uitabs <窗口 id>：列出窗口的每个原版页签和它切换显示的内容节点
                    if (ScrollWindow._all_windows.TryGetValue(a[1], out ScrollWindow tabsWin) && tabsWin != null)
                        foreach (WindowMetaTab tab in tabsWin.GetComponentsInChildren<WindowMetaTab>(true))
                            Log($"  {tab.name} active={tab.gameObject.activeSelf}: " + string.Join(" ", tab.tab_elements.Where(e => e != null).Select(e => e.name)));
                    else Log("  ! no window " + a[1]);
                    break;
                case "uiscroll":
                    // uiscroll <窗口 id> <位置>：把窗口的滚动区拉到这个位置，1 是顶端、0 是底端
                    if (ScrollWindow._all_windows.TryGetValue(a[1], out ScrollWindow scrollWin) && scrollWin != null && scrollWin.GetComponentInChildren<UnityEngine.UI.ScrollRect>() is UnityEngine.UI.ScrollRect scrollRect)
                        scrollRect.verticalNormalizedPosition = F(a[2]);
                    else Log("  ! no scroll " + a[1]);
                    break;
                case "uihover":
                    // uihover <窗口 id> <节点路径>：鼠标移到这个节点上，用来看悬停提示。路径可以带空格（Scroll View）
                    if (ScrollWindow._all_windows.TryGetValue(a[1], out ScrollWindow hoverWin) && hoverWin != null && hoverWin.transform.Find(string.Join(" ", a.Skip(2))) is Transform hovered)
                        UnityEngine.EventSystems.ExecuteEvents.Execute(hovered.gameObject, new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current),
                            UnityEngine.EventSystems.ExecuteEvents.pointerEnterHandler);
                    else Log("  ! no node " + a[1] + " " + (a.Length > 2 ? a[2] : ""));
                    break;
                case "power":
                    // power <神力 id>：像玩家点一下神力栏里这个按钮（地图视图的开关也算）
                    if (PowerButton.get(a[1]) is PowerButton pb) pb.clickSpecial();
                    else Log("  ! no button " + a[1]);
                    break;
                case "mapclick":
                    // mapclick <国家>：在这个国家首都的地块上，按当前地图视图点一下（和玩家在地图上点一样）
                    {
                        Kingdom mk = FindKingdom(a.Length > 1 ? a[1] : null);
                        MetaTypeAsset mode = World.world.getCachedMapMetaAsset();
                        if (mk == null || !mk.hasCapital() || mode == null) { Log("  ! no kingdom or map mode"); break; }
                        WorldTile tile = mk.capital.getTile();
                        Log($"  mode={mode.id} tile={tile?.pos} clicked={mode.click_action_zone(tile)}");
                    }
                    break;
                case "tab":
                    // tab <页签 id>：切到神力栏的这个页签，如 tab noosphere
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
                        // mouse <国家> | mouse <x> <y> | mouse off：把鼠标所在格钉在这个国家首都（或这一格），不管真实鼠标；测悬停
                        if (a[2] == "off") Dev_FakeMouse.Tile = null;
                        else if (a.Length > 3) Dev_FakeMouse.Tile = World.world.GetTile(int.Parse(a[2]), int.Parse(a[3]));
                        else Dev_FakeMouse.Tile = FindKingdom(a[2])?.capital?.getTile();
                        Log($"  mouse={Dev_FakeMouse.Tile?.pos}");
                    }
                    else if (a[1] == "probe")
                        foreach (string line in Borders.BorderMap.Probe(int.Parse(a[2]), int.Parse(a[3]), int.Parse(a[4]))) Log(line);
                    else if (a[1] == "annex") Log(SiegeDev.Annex(a[2], a.Length > 3 ? a[3] : null));
                    else if (a[1] == "wars") Log(SiegeDev.Wars(int.Parse(a[2])));
                    else if (a[1] == "verify") Log(Borders.BorderMap.VerifyEdges());
                    else if (a[1] == "sieges")
                    {
                        // 正在被攻的城：城名、进攻方、进度、城中心坐标（可以拿去摆镜头）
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
                    // zones <1|-1>：等于按一下 X / Z 轮换地图图层；zones <图层 id>：一直往后轮换到这个图层（如 zones kingdom）。打印换到的图层
                    if (int.TryParse(a[1], out int step)) AssetManager.hotkey_library.switchZones(step);
                    else
                    {
                        for (int i = 0; i < 64 && Zones.getMapMetaAsset()?.id != a[1]; i++) AssetManager.hotkey_library.switchZones(1);
                        if (Zones.getMapMetaAsset()?.id != a[1]) { Log("! no layer " + a[1]); break; }
                    }
                    Log("  now: " + (Zones.getMapMetaAsset()?.id ?? "none"));
                    break;
                case "uifind":
                    // uifind <名字>：找场景里（含未激活的）叫这个名字的节点，打印完整路径和兄弟节点数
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
                    // layers：各绘制层（排序层的先后、层内序号）上正开着的渲染器，按名字归类计数；看谁压在谁上面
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
                    // rename <国家> <新名>：给国家改名（走原版的改名，记入改名历史）
                    {
                        Kingdom k = FindKingdom(a[1]);
                        string old = k.name;
                        k.setName(a[2]);
                        Log($"  {old} → {k.name}");
                    }
                    break;
                case "uiselect":
                    // uiselect <国家>：和在地图上点选一个王国一样
                    MetaType.Kingdom.getAsset().selectAndInspect(FindKingdom(a.Length > 1 ? a[1] : null), pCheckNameplate: false);
                    break;
                case "uiopen":
                    // uiopen <窗口 id>：打开窗口，看的是当前选中的对象（先 uiselect）
                    ScrollWindow.showWindow(a[1]);
                    break;
                case "uiside":
                    // uiside [situation]：点右下角的议会按钮，或者上面的局势按钮
                    var side = AccessTools.Field(typeof(ParliamentWindow), "_side").GetValue(null) as UiMover;
                    var sideButton = side?.transform.Find(a.Length > 1 && a[1] == "situation" ? "SituationButton" : "Button")?.GetComponent<UnityEngine.UI.Button>();
                    if (sideButton == null) Log("  ! no side button");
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
                case "arms": ArmsDev.Run(a); break;
                case "treasury": TreasuryDev.Run(a); break;
                case "works": WorksDev.Run(a); break;
                case "bench": BenchDev.Run(a); break;
                case "check": CheckDev.Run(); break;
                case "year": Log("@year " + Date.getCurrentYear()); break;
                case "sprites":
                    // sprites <资源目录> [关键词]：列出这个目录下的贴图名、所在纹理、尺寸和九宫格边距，找原版贴图的路径用
                    foreach (Sprite sp in Resources.LoadAll<Sprite>(a[1]))
                        if (a.Length < 3 || sp.name.Contains(a[2]))
                            Log($"  {sp.name} tex={sp.texture?.name} rect={sp.rect} border={sp.border}");
                    break;
                case "kings" when a.Length > 1 && a[1] == "ages": KingAges(); break;
                case "kings": Kings(a.Length > 1 && a[1] == "kill"); break;
                case "safety":
                    // safety fail <系统> [次数]：模拟这个系统的补丁出错，检查熔断；safety reset：全部恢复
                    if (a.Length > 2 && a[1] == "fail")
                    {
                        Sys sys = (Sys)Enum.Parse(typeof(Sys), a[2], true);
                        int n = a.Length > 3 ? int.Parse(a[3]) : 1;
                        for (int i = 0; i < n; i++) Safety.Fail(sys, "开发命令模拟", new InvalidOperationException("safety fail"));
                    }
                    else if (a.Length > 1 && a[1] == "reset") Safety.Reset();
                    else if (a.Length > 3 && a[1] == "throw" && a[2] == "kingdom") Dev_ThrowInKingdomAI.On = a[3] == "on";
                    else if (a.Length > 2 && a[1] == "throw") Dev_ThrowInCity.On = a[2] == "on";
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

        // 没有国王（执政）的国家：几座城、首都有没有城主、离上次检查国王的计时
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

        // 各国君主的年龄、是否成年、王室里成年人和幼儿的人数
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
            // 全世界文明国家的成年人，管理 + 智力的分布
            var all = new List<int>();
            foreach (Actor a in World.world.units)
                if (a.isAlive() && a.isAdult() && a.kingdom != null && a.kingdom.isCiv()) all.Add(a.stewardship + a.intelligence);
            abilities.Sort(); all.Sort();
            string P(List<int> l, int pct) => l.Count == 0 ? "-" : l[System.Math.Min(l.Count - 1, l.Count * pct / 100)].ToString();
            Log($"@kingages minors={minors}/{kings} kings p10={P(abilities, 10)} p50={P(abilities, 50)} p90={P(abilities, 90)} adults({all.Count}) p10={P(all, 10)} p25={P(all, 25)} p50={P(all, 50)} p75={P(all, 75)} p90={P(all, 90)}");
        }

        static Transform FindDeep(Transform pRoot, string pName)
        {
            // 窗口刚重建时旧节点还没销毁（已隐藏），先找显示着的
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
                // 读档慢时原版会弹出日志控制台，它会拖慢帧率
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
            Vector3 pos = camera.main_camera.transform.position;
            if (!float.TryParse(a[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _))
            {
                // camera <国家> [zoom]：对准它的首都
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

    // 挂在帧首：世界更新抛异常时帧末的补丁不会执行，开发命令照样要能跑
    [SafeBy("Dev.Update 逐条命令兜住，只在开发时启用")]
    [HarmonyPatch(typeof(MapBox), "Update")]
    static class Dev_Update
    {
        static bool Prepare() => Dev.Enabled;

        static void Prefix() => Dev.Update();
    }

    // borders mouse：鼠标所在格钉在给定的格子上，界面不挡（原版悬停、平滑边界的悬停都按它取）
    [SafeBy("只在开发时启用，只换返回值")]
    [HarmonyPatch]
    static class Dev_FakeMouse
    {
        public static WorldTile Tile;

        static bool Prepare() => Dev.Enabled;

        [HarmonyPostfix, HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.getMouseTilePosCachedFrame))]
        static void Cached(ref WorldTile __result) { if (Tile != null) __result = Tile; }

        [HarmonyPostfix, HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.isOverUI))]
        static void OverUI(ref bool __result) { if (Tile != null) __result = false; }
    }

    [SafeBy("故意抛异常，只在开发时启用")]
    [HarmonyPatch(typeof(City), nameof(City.update))]
    static class Dev_ThrowInCity
    {
        public static bool On;

        static bool Prepare() => Dev.Enabled;

        static void Prefix(City __instance)
        {
            if (On && __instance == World.world.cities.list[0]) throw new InvalidOperationException("safety throw");
        }
    }

    // 第一个国家检查国王时每次都抛异常，检查逐个国家的兜底：其他国家照常检查国王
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
