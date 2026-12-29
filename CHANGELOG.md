# 更新日志 Changelog

每个版本的中文、英文说明。GitHub Release 和创意工坊的更新说明都从这里取。

## 0.18.0

### 中文

1. 引入「革除积弊」改革：可反复推行的特殊改革，削减积弊但会留下沉疴
2. 引入改革倒退机制，城市易手或改朝换代后，已推行的改革会降低一级
3. 引入改革消退机制，中断的改革会逐年失去未完成的进度
4. 新增集团推动改革，集团领袖可按自身立场在国内推行改革
5. 新增局势列表与地图标记，可查看全世界正在进行的局势
6. 优化改革系统的内容，引入激进、保守、集权、分权四个方向的改革路线
7. 优化派系之争的妥协结局，两派和解时可能会废除被反对的改革
8. 优化改革页的疆域地图样式与动画效果
9. 优化未达条件的小国与附庸国的改革页面设计
10. 优化摄政与执政选举，未成年人不再担任摄政、重臣或参选执政，年幼的新君更容易触发「王权旁落」
11. 优化氏族特质，移除四个政见特质，家族立场统一改由立场图拖动调整
12. 优化局势窗口的落幕记录，保留年限由 20 年延长至 50 年
13. 优化国政、选举与局势窗口的标题，国名与政体合为一行
14. 优化军队的归属与调度逻辑
15. 优化国家禁军规模的控制逻辑，减少部分情况下国家反复欠饷的问题
16. 优化地图国名展示算法的设计与观感
17. 修复大国可能会威逼无人地区为附庸的问题
18. 修复攻城途中进攻方灭亡或城市被毁时，平滑边界报错并可能停用的问题
19. 修复守军覆灭后，城市边缘的箭塔仍会阻止占领的问题，攻城部队现在会主动拆除箭塔
20. 修复氏族消亡后，支系认定偶发报错并导致新支系丢失家族恩怨的问题
21. 修复集团改名后，议会议席图仍显示原名的问题

### English

1. Introduced the Purge of Decay reform: a special reform that can be enacted repeatedly, reducing Decay but leaving Old Wounds
2. Introduced reform regression: enacted reforms drop one tier when a city changes hands or a new dynasty takes over
3. Introduced reform fading: interrupted reforms lose their unfinished progress year by year
4. Added bloc-led reforms: bloc leaders can push reforms in their kingdom according to their own stance
5. Added a situation list and map icons for viewing every ongoing situation in the world
6. Improved the Reforms system with four reform paths: Radical, Conservative, Central and Local
7. Improved the compromise outcome of Factional Strife: reforms the blocs oppose may be abolished when they reconcile
8. Improved the look and animation of the territory map on the Reforms page
9. Improved the Reforms page for vassals and small kingdoms that do not yet qualify
10. Improved regencies and consul elections: minors can no longer serve as regents or chief ministers or run for consul, and young new rulers are more likely to trigger Power Behind the Throne
11. Improved clan traits: removed the four political traits, with clan stances now adjusted only by dragging on the stance chart
12. Improved the record of ended situations, now kept for 50 years instead of 20
13. Improved the titles of the State Affairs, Elections and Situations windows, with the kingdom name and government on one line
14. Improved how armies are assigned and deployed
15. Improved how kingdoms control the size of their central guard, reducing repeated unpaid wages in some cases
16. Improved the placement and look of kingdom names on the map
17. Fixed major powers sometimes coercing uninhabited areas into vassalage
18. Fixed smooth borders throwing errors and possibly shutting down when the attacker fell or the city was destroyed mid-siege
19. Fixed watchtowers at the city's edge still blocking capture after all defenders were killed; besieging troops now tear them down
20. Fixed occasional errors in cadet branch detection after a clan died out, which made new branches lose their family grudges
21. Fixed the parliament seat chart still showing a bloc's old name after it was renamed

## 0.17.0

### 中文

1. 引入「改革」系统，与议会合并为「国政」页签
2. 新增移民政策，国家可出资迁移居民，重建战后人口流失的城市或扩充首都
3. 新增立场图拖动操作，拖动家族可改写其立场，拖动集团边线可增减其成员
4. 新增「收回神意」神力，可清除拖动对国家、家族或集团留下的影响
5. 新增「迁都」神力，可将任一城市设为所属国家的首都
6. 新增附庸起兵、独立、兵败与大叛乱的世界日志播报
7. 合并「移交城市」与「吞并王国」为「吞并」神力
8. 合并「举国进攻」与「指挥军队」，重复点击按钮即可切换指挥单支或全国军队
9. 优化派系之争的结局，解散议会可能引发内战
10. 优化已有的局势内战逻辑，现在附庸国可能会选择加入宗主国的内战
11. 优化政权更换的天命规则，新政权将承接旧政权的部分积弊
12. 优化国政与局势快捷按钮，悬停即可查看待决议案、改革与局势的去向和剩余时间
13. 优化设置面板，同一功能的开关与数值归入一处，并新增攻城推进线、战线、省界与易手翻牌的单独开关
14. 优化联盟视图，未结盟的国家不再显示内部城界
15. 优化部分国家的天命周期退出判断逻辑
16. 优化议会与军械系统结算的性能消耗
17. 优化外交大修的报错拦截与异常归因逻辑
18. 修复战败附庸时败方行省随之独立的问题，行省改为先并入本土，再随败方整体变为附庸
19. 修复盟友对新附庸宣战时，宗主国被卷入攻守两方、附庸与行省集体独立的问题
20. 修复家族「政治」页无法拖动宗室的问题，王室与宗室现可分别调整立场
21. 修复偶发的地图国名只剩发光轮廓的 bug
22. 修复拉近地图后国名以半透明大幅字体停留在画面上的问题
23. 修复荒废城市在地图上被标注为 NEUTRAL 的问题

### English

1. Introduced the Reforms system, merged with Parliament into the State Affairs tab
2. Added a Migration policy: kingdoms can fund resettlement to rebuild cities depopulated by war or to grow the capital
3. Added dragging on the stance chart: drag a clan to change its stance, or drag a bloc's outline to add or remove members
4. Added the Withdraw Divine Will power, which clears the effects of dragging on a kingdom, clan or bloc
5. Added the Move Capital power, which makes any city the capital of its kingdom
6. Added world log entries for vassal uprisings, independence, defeats and great rebellions
7. Merged Transfer City and Annex Kingdom into a single Annex power
8. Merged Kingdom Offensive into Command Army: click the button again to switch between commanding a single army and all of a kingdom's armies
9. Improved the outcomes of Factional Strife: dissolving parliament may now trigger a civil war
10. Improved civil wars from situations: vassals may now choose to join their overlord's civil war
11. Improved Mandate rules for regime changes: the new regime inherits part of the old one's Decay
12. Improved the State Affairs and Situations shortcut buttons: hover to see where pending bills, reforms and situations are heading and the time remaining
13. Improved the settings panel: switches and values of the same feature are now grouped together, with new separate switches for siege fronts, war fronts, province borders and flip on capture
14. Improved the alliance view: kingdoms without an alliance no longer show internal city borders
15. Improved how some kingdoms are judged to have left the Mandate cycle
16. Improved the performance of parliament and armament settlement
17. Improved Diplomacy Overhaul's error interception and attribution
18. Fixed the loser's provinces becoming independent when it was vassalized in defeat; provinces now merge into its homeland first, then become part of the vassal
19. Fixed an ally declaring war on a new vassal dragging the overlord onto both sides and freeing its vassals and provinces all at once
20. Fixed cadet branches not being draggable on the clan Politics tab; royal and cadet branches can now be adjusted separately
21. Fixed country names on the map occasionally showing only a glowing outline
22. Fixed country names lingering on screen as huge translucent text after zooming in
23. Fixed ruined cities being labeled NEUTRAL on the map

## 0.16.0

### 中文

1. 为平滑边界引入类 hoi4 的大地图国名展示
2. 新增氏族政治页签，支持拖动调整氏族立场与集团归属
3. 优化可视化战线的算法实现，修复战场热点推进方向混乱、攻城中途推进线跳变的问题，提高激烈交战场景下的地图性能表现
4. 修复集团立场名误读其他国家的政体，导致悬停提示报错、联盟图层出错的问题

### English

1. Introduced HOI4-style country names on the world map for smooth borders
2. Added a Politics tab to the clan window for dragging a clan's stance and bloc membership
3. Optimized the visual frontline algorithm, fixing erratic advance directions at battle hotspots and jumping push lines mid-siege, and improved map performance in heavy fighting
4. Fixed bloc stance names reading another kingdom's regime, which caused tooltip errors and broke the alliance layer

## 0.15.1

### 中文

1. 优化「平滑边界」，国家内部零星的无主地并入四周的版图
2. 优化局势的结局说明
3. 修复「平滑边界」下鼠标悬停或选中的势力版图持续闪烁的问题
4. 修复局势窗口中已落幕局势的起因说明显示未替换的占位符的问题
5. 修复集团图层按钮下方多出三个无效模式图标的问题

### English

1. Improved Smooth Borders: small unclaimed pockets inside a realm now merge into the surrounding territory
2. Improved situation outcome descriptions
3. Fixed the territory of a hovered or selected faction flickering constantly under Smooth Borders
4. Fixed unreplaced placeholders in the cause description of ended situations in the situations window
5. Fixed three useless mode icons appearing under the bloc layer button

## 0.15.0

### 中文

1. 引入「派系之争」局势
2. 引入「行政效率」机制
3. 引入「平滑边界」和战争战线动画
4. 新增集团面板（与氏族、文化等保持一致），支持自定义集团名称
5. 优化选举机制，家族投票遵循集团一致原则
6. 优化集团机制设计，强化国家内部的集团斗争
7. 重绘设置面板，提供更详细、更系统的自定义项
8. 移除「中兴」密谋，去除局势中衰落期的「各方」增益，修复部分国家难以衰落的数值问题
9. 优化局势通知，开局和各结局都会弹出世界日志，开局时首都上方弹出图标
10. 优化已有系统的 UI 动画设计与兼容性
11. 优化大地图右下角议会和局势的标题文案
12. 优化部分文案表述，统一设计风格
13. 修复普通共和国执政会从国库税收领取百亿补贴的 bug
14. 修复家族跨国时，各国分支的立场与恩怨相互干扰的问题
15. 修复局势与政权更替中的多处逻辑问题，并统一改朝换代的判定
16. 修复切换页签时模组面板偶发残留、无法关闭的问题

### English

1. Introduced the Factional Strife situation
2. Introduced the Administrative Efficiency mechanic
3. Introduced smooth borders and war front animations
4. Added a bloc panel (consistent with clans, cultures and others), with support for custom bloc names
5. Improved elections: clans now vote following the principle of bloc unity
6. Improved the bloc mechanics to intensify bloc struggles within kingdoms
7. Redesigned the settings panel with more detailed and systematic customization options
8. Removed the Restoration plot, removed the decline-phase Powers bonus in situations, and fixed values that made some kingdoms hard to decline
9. Improved situation notifications: the start and every outcome of a situation now post a world log, and an icon pops up above the capital when a situation begins
10. Improved the animation design and compatibility of existing UI
11. Improved the parliament and situation titles at the bottom right of the map
12. Improved wording in parts of the text for a consistent style
13. Fixed rulers of ordinary republics drawing subsidies in the tens of billions from treasury taxes
14. Fixed branches of a clan in different kingdoms interfering with each other's stances and grudges
15. Fixed multiple logic issues in situations and regime changes, and unified how dynastic change is determined
16. Fixed mod panels occasionally lingering and unable to close when switching tabs

## 0.14.0

### 中文

1. 引入局势系统
2. 新增单独媾和，参战国可与敌方主国单独议和并退出战争；优化大叛乱的战争日志 UI 呈现
3. 共和国的自治派改名为联邦派
4. 优化禁军欠饷机制，欠饷改为逐年累积，拖欠越久军队越涣散，衰落期朝廷的财政纪律随之松弛
5. 优化历史统治者的头衔展示逻辑
6. 优化同化政策的速度曲线
7. 优化军械和议会年度结算的性能表现
8. 修复城市自立为国时因新君主不具备建国条件而导致模拟卡死的问题

### English

1. Introduced the Situations system
2. Added separate peace: belligerents can make peace with the enemy's main kingdom on their own and leave the war; improved the UI presentation of the Great Rebellion's war log
3. Renamed the republic's Autonomists to Federalists
4. Improved Guard back pay: arrears now accumulate year by year, the longer the pay is owed the more the troops fall into disarray, and fiscal discipline slackens during decline
5. Improved how past rulers' titles are displayed
6. Improved the speed curve of assimilation policies
7. Improved the performance of the yearly armament and parliament settlements
8. Fixed the simulation freezing when a city broke away as a kingdom and its new ruler did not meet the requirements to found one

## 0.13.1

### 中文

1. 新增「集团列表」，与原版氏族、王国列表并列，可按议席、家族数或国家排序浏览各国议会集团
2. 优化议会席位图的集团显示，保留按派系排列的连贯座次，并统一集团配色与其立场一致
3. 优化议会窗口布局，移除家族列表下方的选中详情，扩大家族列表的可视区域
4. 优化异常拦截，原版或其他模组的错误被拦截后不再弹出控制台，避免误报为本模组故障
5. 修复家族年中覆灭后议会密谋反复抛出空引用异常的问题

### English

1. Added a Bloc List alongside the vanilla Clan and Kingdom lists, for browsing every kingdom's parliament blocs sorted by seats, member clans or kingdom
2. Improved how blocs are shown on the parliament seat chart: seats keep their continuous faction ordering, and bloc colors now match their stance
3. Improved the parliament window layout: removed the selection details below the clan list and enlarged the clan list's visible area
4. Improved error interception: errors from the base game or other mods no longer pop up the console after being intercepted, so they are not mistaken for faults in this mod
5. Fixed parliament plots repeatedly throwing null reference exceptions after a clan was wiped out mid-year

## 0.13.0

### 中文

1. 引入「议会集团」机制
2. 优化制式武器的战斗收益，提高军械升级带来的实际差距
3. 优化军械配给逻辑
4. 优化异常保护的提示，改为在世界日志中显示，并区分原版、本模组与其他模组引发的错误
5. 优化系统运行的稳定性
6. 修复查看单位时伤害倍率重复叠加、宗主与附庸间转让城市误计天命的问题

### English

1. Introduced Parliament Blocs
2. Improved the combat payoff of standard-issue weapons, widening the real gap between armament tiers
3. Improved armament distribution logic
4. Improved fault-protection notices: they now appear in the world log and distinguish errors from the base game, this mod and other mods
5. Improved overall system stability
6. Fixed unit damage multipliers stacking repeatedly when inspecting a unit, and city transfers between overlord and vassal being miscounted toward the Mandate

## 0.12.0

### 中文

1. 引入禁军的边境巡逻与换防机制，并修复禁军分散成多支未满员编队的问题
2. 新增宗主王国窗口的附庸栏，按整合度排列附庸，悬停可查看附庸信息
3. 新增议案投票明细，悬停议案中的家族可查看其投赞成或反对的原因
4. 优化年度结算机制，降低主线程负载
5. 优化异常隔离的错误报告，异常源自其他模组时在日志和持续出错提示中标明出错模组
6. 修复与部分性能优化模组冲突时，长期运行后大部分国家可能王位空缺、无法继位的问题，并引入逐对象的异常隔离与持续出错提示
7. 修复王族家族窗口的家族关系中将自家宗室列为其他家族、显示为与自身交好的问题

### English

1. Introduced border patrols and garrison rotation for the Guard, and fixed the Guard splitting into several understrength units
2. Added a Vassals row to the overlord's kingdom window, listing vassals by integration; hover to see vassal details
3. Added a vote breakdown for bills: hover a clan on a bill to see why it voted for or against
4. Optimized the annual settlement to reduce main-thread load
5. Improved fault-isolation error reports: when an exception comes from another mod, the log and the persistent error notice name that mod
6. Fixed a conflict with some performance-optimization mods that could leave most kingdoms' thrones vacant with no succession after long sessions, and introduced per-object fault isolation with persistent error notices
7. Fixed the royal clan's Clan Relations listing its own cadet branch as another clan that is friendly to itself

## 0.11.0

### 中文

1. 引入「营建」机制，为市场、神庙、兵营等原版建筑赋予实际效果，由国库出资在各城建造建筑
2. 「军械拨款」改为「财政重心」并移入内政，决定国库资金在营建与禁军军备之间的分配
3. 引入「家族好感」机制，家族间会积累人情与积怨并影响议会决策
4. 引入「宪章」机制，玩家锁定的政策改为写入国家宪章，议会无权再提议更改
5. 新增「推行政策提示」设置项，可关闭国家推行政策时左上角弹出的提示
6. 新增巴西葡萄牙语翻译
7. 修复关闭「叛乱」世界法则后，衰落的王朝仍会自发爆发大叛乱的问题

### English

1. Introduced Public Works: markets, temples, barracks and other vanilla buildings now have real effects, and the treasury funds construction in cities
2. Armament is now Fiscal Priority and has moved to Domestic, deciding how treasury funds are split between public works and the Guard's arms
3. Introduced Clan Relations: clans build up favors and grudges with each other that sway parliament's decisions
4. Introduced Charters: policies locked by the player are now written into the national charter, and parliament can no longer propose changing them
5. Added a "Policy notices" setting to turn off the top-left popup when a kingdom enacts a policy
6. Added Brazilian Portuguese translation
7. Fixed declining dynasties still breaking out into Great Rebellions on their own after the Rebellion world law was turned off

## 0.10.1

### 中文

1. 优化附庸贡赋与税收集权的平衡，加重高额贡赋对附庸关系、集权税制对地方忠诚的负面影响
2. 优化议会和调整国策时的性能表现
3. 修复大国召开议会时主线程长时间阻塞、交战中弹道异常导致画面与操作无响应的问题，并引入异常隔离与按系统熔断机制
4. 修复君主驾崩或执政出缺期间各城忠诚度骤降引发的叛乱密谋，在新君主或新执政上任、人心回稳后仍照常执行，导致叛乱集中爆发的问题
5. 修复附庸国境内叛乱爆发后战争很快自动结束、叛军直接独立的问题；宗主现在会按整合度出兵协助附庸平叛
6. 修复附庸国领袖反复发起并立即作废联盟密谋的问题
7. 修复与「平滑边界」等接管地图边界绘制的模组同时使用时，附庸与行省的宗主配色失效的问题

### English

1. Rebalanced vassal tribute and tax centralization: heavy tribute now hurts vassal relations, and centralized taxation hurts local loyalty, more severely
2. Improved performance of parliament sessions and policy changes
3. Fixed the main thread stalling for long periods when large kingdoms convene parliament, and abnormal projectiles in battle freezing the screen and input; introduced exception isolation and per-system circuit breakers
4. Fixed rebellion plots, started while city loyalty collapsed during the interregnum after a monarch's death or a ruler leaving office, still going ahead after the new monarch or ruler took office and loyalty recovered, causing waves of rebellions
5. Fixed rebellions inside a vassal ending in peace shortly after breaking out, letting the rebels gain independence outright; the overlord now sends troops by Integration to help the vassal put the rebellion down
6. Fixed vassal rulers repeatedly starting alliance plots that were immediately cancelled
7. Fixed overlord colors for vassals and provinces not showing when used together with mods that take over map border drawing, such as Smooth Borders

## 0.10.0

### 中文

1. 引入「政制」机制，根据国家政策自动改变对应的命名与议会称呼
2. 引入「国库」页面，可以实时追踪国家财政状况
3. 添加「宗室」势力；优化游戏内的议会 AI 决策表现
4. 新增氏族政见特质，可以在氏族编辑器里决定家族在议会中的立场
5. 为禁军添加专门的军旗
6. 重做设置页面，可自由关闭模组的各个模块
7. 优化议会页的交互体验；支持锁定议案政策
8. 优化共和国执政的选举机制，纳入声望因素
9. 优化共和国的派系命名，保王派和共和派改称元老派和自治派
10. 优化共和国的图标，王国窗口和议会里领袖头上的皇冠换成金橄榄冠
11. 优化小国议会的立场，增加多样性
12. 优化王国/帝国判定，附庸的城市也会被计入
13. 优化联盟视图的悬停提示，宗主国和附庸的人口、兵力合并显示
14. 优化税收制度的上缴比例
15. 修复长期战争中禁军人数下降反而更容易升级军械的问题
16. 修复处于战争状态的国家可能会被他国威逼称臣的问题

### English

1. Added regime names: a kingdom's name and what its parliament is called now change automatically with its policies
2. Added the "Treasury" page to track a kingdom's finances in real time
3. Added the "Cadets" bloc for royal relatives in parliament; improved the parliament AI's decisions
4. Added clan political-stance traits: set a family's stance in parliament from the clan editor
5. Added a dedicated banner for the central guard
6. Reworked the settings page: each module of the mod can now be turned off freely
7. Improved the parliament page's interaction; bill policies can now be locked
8. Improved how republics elect their consul, now taking renown into account
9. Improved republic faction names: the Royalists and Republicans are now the Senators and Autonomists
10. Improved the republic icon: the crown over the leader in the kingdom window and parliament is now a golden olive wreath
11. Improved the stances of small kingdoms' parliaments for more variety
12. Improved the kingdom/empire check: vassal cities now count too
13. Improved the alliance view tooltip: an overlord's and its vassals' population and army are shown combined
14. Improved the share of taxes sent to the treasury
15. Fixed the central guard upgrading its equipment more easily as its numbers shrank in long wars
16. Fixed kingdoms at war sometimes being pressured into submission by other kingdoms

## 0.9.2

### 中文

1. 新增军械系统，国家按「军械拨款」议案、地方自筹经费，为禁军和地方军统一配发、维修制式装备
2. 新增「交还指挥」神力：点一个国家，它所有听你命令的军队重新交给 AI 指挥
3. 优化异常处理，个别单位出错时不再导致整个世界停止运行

### English

1. Added the armory system: the state funds standard equipment through the "Armory Funding" bill and local regions raise their own funds, to equip and repair gear for both the central guard and local armies
2. Added the "Return Command" power: click a kingdom to hand all of its armies under your command back to the AI
3. Improved error handling: a single unit's error no longer stops the whole world

## 0.9.1

### 中文

1. 优化央地博弈机制，提高集权状态下地方对于中央的不满
2. 各处界面和日志里的领袖称呼现在会随政体变化，并修复当选日志的乱码问题
3. 修复禁军机制可能导致游戏画面卡住、无法操作的问题

### English

1. Improved the struggle between the crown and local regions: heavy centralization now breeds more local discontent
2. Ruler titles across the UI and logs now change with the government type, and fixed garbled text in election logs
3. Fixed the central guard sometimes freezing the game screen and making it unresponsive

## 0.9.0

### 中文

1. 新增「中央禁军」机制，由地方向中央供给兵员并由国家统一指挥
2. 优化经济系统，新增国库与军饷机制
3. 优化新机制下的战争 ai，分化中央禁军和地方军的决策逻辑
4. 引入「附庸贡赋」议案，附庸国可能会向宗主国上缴收入
5. 新增宗室继位：王室无人继承时，附庸里的宗室将会继承王位，封国并入宗主
6. 新增各政体领袖的称呼，如帝国的皇帝、公国的公爵、军事共和国的护国公
7. 优化宗主和附庸的领土划分机制，减少版图里的飞地和犬牙交错
8. 优化氏族机制，提高家族传承几率
9. 削弱强制同化政策的效果
10. 议会窗口现在对于所有国家都会显示议席半圆，取消原本对于城市数量的限制
11. 选举与任命窗口里的头像现在可以点击以查看人物详情
12. 修复强大国家无视联盟，直接威逼联盟成员称臣的问题

### English

1. New Central Guard mechanic: cities send troops up to the capital, and the kingdom commands them directly
2. Improved the economy with a new treasury and army pay system
3. Improved war AI under the new mechanics, with separate decision logic for the central guard and local armies
4. New Vassal Tribute bill: vassals may hand part of their income to their overlord
5. New royal-kin succession: when the royal line has no heir, royal kin in a vassal inherit the throne and their realm merges into the overlord
6. New titles for rulers of each government, such as Emperor for empires, Duke for duchies and Lord Protector for military republics
7. Improved how land is divided between overlords and vassals, reducing enclaves and tangled borders
8. Improved clans, making family lines more likely to carry on
9. Weakened the Forced Assimilation policy
10. The parliament window now shows the seat arc for every kingdom, no longer limited by city count
11. Portraits in the Elections & Offices window can now be clicked to view the person's details
12. Fixed strong kingdoms ignoring alliances and forcing alliance members to submit

## 0.8.0

### 中文

1. 引入动态议会与国家政策机制
2. 引入全新的选举机制，新增「选举与任命」窗口
3. 天命值现在会影响国家军队的战斗力
4. 新增沉疴机制，王朝平定大叛乱后会留下沉疴，缩短之后的王朝周期
5. 中兴密谋失败时会降低天命值
6. 王朝衰落期的城市忠诚改为随天命值下降而不是机械的随时间推移
7. 去除原版攻下城市后全国所有城市忠诚大幅提升的设定
8. 修复宗主的盟友可能会对宗主的附庸宣战的问题
9. 修复帝国进入崩溃期后，城市和附庸的不满会消失的问题
10. 修复打开模组设置页时刷「missing text」报错的问题

### English

1. New dynamic parliament and national policy system
2. New election system, with a new Elections & Offices window
3. Mandate now affects the strength of a kingdom's army
4. New Old Wounds mechanic: a dynasty that puts down a great rebellion is left with old wounds that shorten its later cycles
5. A failed Restoration plot now lowers Mandate
6. City loyalty during dynastic decline now falls with Mandate instead of mechanically over time
7. Removed the vanilla rule where conquering a city sharply raises loyalty in every city of the kingdom
8. Fixed an overlord's allies being able to declare war on the overlord's vassals
9. Fixed city and vassal discontent disappearing once an empire enters collapse
10. Fixed "missing text" errors spamming when opening the mod settings page

## 0.7.0

### 中文

1. 新增战争和谈机制，战争会按战果以和平、赔款、割让附庸或称臣结束，取代原来的投降
2. 引入天命值系统，王朝周期改为由天命值驱动，受城市忠诚、君主能力、附庸整合度、民生和战争胜负影响
3. 添加新的附庸类型：世袭行省；宗主分封出去的附庸默认直接成为行省或世袭行省
4. 国王新增「收归直辖」密谋，国土未达治理上限时会将行省的城市收归直接统治
5. 王国视图下，行省的颜色与宗主国保持一致
6. 优化附庸叛乱逻辑：附庸独立时退出随宗主参加的战争，宗主作战期间离心的附庸更容易起兵
7. 优化战争机制和附庸攻城后的分配逻辑
8. 重新设计并绘制模组相关图标
9. 修复宗主国规模缩小后不再经历王朝周期、仍能长期保有大量附庸的问题
10. 修复与其他模组同时使用时，好感计算出错导致报错刷屏的问题

### English

1. New war peace talks: wars now end by peace, reparations, ceding vassals, or submission depending on how they went, replacing the old capitulation
2. New Mandate system: dynastic cycles are now driven by Mandate, which is shaped by city loyalty, ruler ability, vassal integration, living conditions, and war outcomes
3. New vassal type: Hereditary Province; vassals granted out by an overlord now become provinces or hereditary provinces right away
4. New king plot: Direct Rule, which brings a province's cities under direct rule when the kingdom is below its governance limit
5. Provinces now share their overlord's color in the kingdom map view
6. Improved vassal rebellion: vassals leave their overlord's wars when they declare independence, and disloyal vassals are more likely to rise up while their overlord is at war
7. Improved war mechanics and how cities conquered by vassals are assigned
8. Redesigned and redrew the mod's icons
9. Fixed overlords that had shrunk no longer going through dynastic cycles and keeping many vassals for a long time
10. Fixed error spam from opinion calculation when used together with other mods

## 0.6.0

### 中文

1. 新增附庸整合度机制，附庸类型会随整合度变化而变化，并影响对应国家的外交行为
2. 添加新的附庸类型：行省
3. 国王新增「中兴」和「分封宗室」密谋
4. 优化联盟视图下的展示逻辑
5. 去除原版代码中的大量重复计算，约优化提高 20% 的性能
6. 修复开启原版「军队旁显示人数」选项后，未选中的军队不显示人数的问题
7. 修复右键盟友附庸国的城市时，军队直接向其宣战而不是前往驻扎的问题

### English

1. New vassal integration system: a vassal's type changes with its integration and shapes its kingdom's diplomacy
2. New vassal type: Province
3. New king plots: Restoration and Appanage
4. Improved how the alliance map view is displayed
5. Removed a large amount of redundant computation from the base game, improving performance by about 20%
6. Fixed unselected armies not showing their size when the base game's "Show Amount Near Army" option is enabled
7. Fixed armies declaring war on an ally's vassal instead of garrisoning when you right-click its city

## 0.5.0

### 中文

**政体改版**
- 取消城邦。政体分君主制和共和国两大类：君主制按国力显示王国或帝国；共和国分共和国、商人共和国、军事共和国
- 附庸按原来的政体称公国或自治领，独立后恢复
- 新国家按文化倾向决定政体，崇尚外交、财富的文化更容易建立共和国
- 不同政体各有倾向：共和国不轻易开战、城市更安定；商人共和国最不爱打仗；军事共和国好战成性；帝国更容易让邻国称臣

**政体变迁**
- 共和国由各家族轮流执政，执政任满换人
- 王室绝嗣时，君主国可能改制为共和国，不再分崩离析
- 鼎盛的大共和国可能被野心勃勃的执政改为帝国
- 王朝崩溃时将领可能夺权，建立新王朝或军事共和国

**外交**
- 大国会把叛乱的城市、超出治理能力的新领土分封为附庸
- 新密谋「威逼称臣」：强国的国王遣使威逼弱小的邻国俯首称臣
- 独立密谋、威逼称臣都可以在原版密谋编辑器里让国王强制发起
- 地图名牌和悬停提示的国名后面显示政体，可在设置里关闭
- 分封、投降、称臣、政体变迁记入左上角的世界日志

**军队**
- 缩远的地图上也能框选军队，右键下令：别国城市进攻，本国和友方城市驻扎，城外空地扎营；右键原驻地解除命令，Esc 取消选择
- 驻扎的军队真正守城：敌军进城就去打最近的那个；可以驻扎在宗主、附庸、盟友的城里协防
- 军队在国内任何一座城都能补员，下令时士兵立刻放下手头的事跟上
- 选中的军队在旗子上显示人数

### English

**Government overhaul**
- City-states are gone. Realms are now monarchies or republics: monarchies show as Kingdom or Empire by size; republics come as Republic, Merchant Republic or Military Republic
- Vassals are titled Duchy or Dominion depending on their former government, and get it back on independence
- New realms pick a government from their culture; cultures valuing diplomacy or wealth lean towards republics
- Each government has its own temper: republics are slow to go to war and have calmer cities; merchant republics hate war most; military republics are always spoiling for a fight; empires cow their neighbours more easily

**Governments change with history**
- Great families take turns leading a republic; leaders step down when their term ends
- When a royal line dies out, a monarchy may become a republic instead of falling apart
- A great republic at its height may be turned into an empire by an ambitious leader
- When a dynasty collapses, a general may seize power and found a new dynasty or a military republic

**Diplomacy**
- Great realms grant rebellious cities and conquests beyond their reach to new vassals
- New plot "Demand Tribute": the king of a mighty realm sends envoys to make a weak neighbour submit
- The independence and tribute plots can be forced from the vanilla plot editor
- Nameplates and tooltips show the government after the realm's name (can be turned off in settings)
- Grants, surrenders, submissions and changes of government are recorded in the world log

**Armies**
- Box-select armies on the zoomed-out map and right-click to order them: attack foreign cities, garrison your own or friendly cities, camp on open ground; right-click their post again to release them, Esc to deselect
- Garrisons actually defend their city, going after the nearest intruder; armies can garrison an overlord's, vassal's or ally's city
- Armies take in recruits in any city of their own realm, and soldiers drop what they are doing when ordered
- Selected armies show their headcount on the flag
