using System;
using System.Collections.Generic;
using NeoModLoader.General;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace DiplomacyOverhaul
{
    // 集团窗口：复制原版的家族窗口，外观照旧，按家族填内容的组件拆掉，换成按集团填。
    // 标题是集团名，点一下改名（和原版改家族名一样）；顶部左边议席、议席占比、家族数，右边城市、人口、士兵，中间魁首家族的族徽；
    // 下面一组信息行写国家、魁首、立场，再是成员明细（原版「国家明细」那种带占比条的行，行首的表情是这家对集团的态度），
    // 最后是集团关系：照家族窗口的「家族关系」，同一议会里交好的集团（左）和交恶的集团（右）放魁首家族的旗帜，悬停看双方的好感。
    // 左侧页签：本页和议会（打开这个国家的议会窗口并选中这个集团）
    public static class BlocWindow
    {
        public const string WindowId = "vd_bloc";
        const string Prefab = "windows/clan";
        const string RowPrefab = "ui/KeyValueFieldStats";
        const string TipId = "vd_bloc_relation";
        // 双方好感的平均到这么多才算交好、交恶，和家族关系一样
        const int Threshold = 10;
        const string Good = "#43FF43", Bad = "#FB2C21";
        // 正在悬停的旗帜：窗口里的集团、旗帜上的集团
        static Bloc _tipSelf, _tipOther;

        static ScrollWindow _window;
        static View _view;
        static Kingdom _kingdom;
        static long _key;

        // 热重载：旧版本建的窗口引用着旧代码，拆掉，用到时重建
        public static void Init()
        {
            if (ScrollWindow._all_windows.TryGetValue(WindowId, out ScrollWindow old) && old != null)
            {
                if (old.gameObject.activeSelf) ScrollWindow.hideAllEvent(false);
                WindowHistory.list.RemoveAll(h => h.window == old || h.window == null);
                Object.Destroy(old.gameObject);
            }
            ScrollWindow._all_windows.Remove(WindowId);
            _window = null;
            _view = null;
            Core.Upsert(AssetManager.window_library, new WindowAsset { id = WindowId, icon_path = "vd_parliament" });
            Core.Upsert(AssetManager.tooltips, new TooltipAsset { id = TipId, prefab_id = "tooltips/tooltip_clan", callback = ShowTip });
        }

        public static void Open(Kingdom pKingdom, long pBloc)
        {
            if (pKingdom == null || !pKingdom.isAlive()) return;
            _kingdom = pKingdom;
            _key = pBloc;
            // 窗口刚打开时由启用时填一次；已经开着（比如点了集团关系里的旗帜）就直接重填
            bool open = _window != null && _window.gameObject.activeSelf;
            ScrollWindow.showWindow(WindowId);
            if (open) _view?.Show();
        }

        class View : MonoBehaviour
        {
            public NameInput name;
            public ClanBanner banner;
            public StatsIcon seats, members, cities, population, soldiers, share;
            public Transform stats, membersBox, content;
            public GameObject relations;
            public Image bar;
            public KeyValueField row;
            public readonly List<GameObject> spawned = new List<GameObject>();
            public Bloc bloc;

            void OnEnable() => Show();

            public void Show()
            {
                if (!Safety.On(Sys.Interface)) return;
                try { Fill(this); }
                catch (Exception e) { Safety.Fail(Sys.Interface, "集团窗口", e); }
            }
        }

        // 原版打开窗口时按 id 找预制件，找不到就打开「找不到窗口」；集团窗口在这里先建好
        internal static void Create()
        {
            ScrollWindow prefab = Resources.Load<ScrollWindow>(Prefab);
            var holder = new GameObject("vd_holder");
            holder.SetActive(false);
            try
            {
                ScrollWindow w = Object.Instantiate(prefab, holder.transform);
                var view = w.gameObject.AddComponent<View>();

                // 和家族对象绑着的组件全部拆掉：窗口本身、各块内容、页签
                foreach (WindowMetaElementBase c in w.GetComponentsInChildren<WindowMetaElementBase>(true)) Object.DestroyImmediate(c);
                foreach (StatsRowsContainer c in w.GetComponentsInChildren<StatsRowsContainer>(true)) Object.DestroyImmediate(c);
                foreach (WindowMetaTabButtonsContainer c in w.GetComponentsInChildren<WindowMetaTabButtonsContainer>(true)) Object.DestroyImmediate(c);
                Object.DestroyImmediate(w.GetComponent<ClanWindow>());

                Kill(w.transform.Find("Tabs Right"));
                Transform background = w.transform.Find("Background");
                Transform content = background.Find("Scroll View/Viewport/Content");
                Transform header = background.Find("Scroll View/Viewport/Header");

                // 标题：原版的改名框
                view.name = background.Find("NameInputElement").GetComponent<NameInput>();

                // 顶部：族徽和六格数值；族徽右下的改旗帜按钮、特质行不要
                Transform top = header.Find("header_top");
                header.Find("header_traits")?.gameObject.SetActive(false);
                view.banner = top.GetComponentInChildren<ClanBanner>(true);
                top.FindRecursive("Customization Icon")?.gameObject.SetActive(false);
                // 左边是在议会里的分量：议席、议席占比、家族数；右边是实力：城市、人口、士兵
                view.seats = Cell(top, "i_age", ParliamentWindow.IconPath, "vd_bloc_tip_seats");
                view.share = Cell(top, "i_renown", "ui/Icons/iconGraphs", "vd_bloc_tip_share");
                view.members = Cell(top, "i_members", "ui/Icons/iconClan", "vd_bloc_tip_members");
                view.cities = Cell(top, "i_kings", "ui/Icons/iconCity", "vd_bloc_tip_cities");
                view.population = Cell(top, "i_leaders", "ui/Icons/iconPopulation", "vd_bloc_tip_population");
                view.soldiers = Cell(top, "i_deaths", "ui/Icons/iconSoldier", "vd_bloc_tip_soldiers");

                // 内容区只留信息行和成员明细，集团关系那一行每次打开时现建；其余收起
                view.content = content;
                view.stats = content.Find("content_stats");
                Transform membersSection = content.Find("content_representation_kingdoms");
                foreach (Transform child in content)
                    child.gameObject.SetActive(child == view.stats || child == membersSection);
                view.membersBox = Section(membersSection, "vd_bloc_window_members");
                view.bar = membersSection.Find("bar_prefab").GetComponent<Image>();
                view.bar.gameObject.SetActive(false);
                view.row = Resources.Load<KeyValueField>(RowPrefab);

                // 页签：第一个是本页，再复制一个打开议会；原版其他页签不要
                Transform tabs = background.Find("Tabs");
                Transform info = tabs.Find("Info");
                foreach (Transform t in tabs)
                    if (t != info) t.gameObject.SetActive(false);
                foreach (WindowMetaTab t in tabs.GetComponentsInChildren<WindowMetaTab>(true)) Object.DestroyImmediate(t);
                info.GetComponent<Image>().sprite = SpriteTextureLoader.getSprite("ui/tab_button_vertical_selected");
                Tab(info, null, "vd_bloc_window_tab", null);
                GameObject parliament = Object.Instantiate(info.gameObject, tabs);
                parliament.name = "vd_parliament";
                parliament.SetActive(true);
                parliament.GetComponent<Image>().sprite = SpriteTextureLoader.getSprite("ui/tab_button_vertical");
                Tab(parliament.transform, ParliamentWindow.IconPath, "vd_parliament", () =>
                {
                    if (_kingdom != null && _kingdom.isAlive()) ParliamentWindow.OpenBloc(_kingdom, _key);
                });

                w.name = WindowId;
                w.screen_id = WindowId;
                w.transform.SetParent(CanvasMain.instance.transformWindows, false);
                ScrollWindow._all_windows[WindowId] = w;
                w.create();
                _window = w;
                _view = view;
            }
            finally
            {
                Object.Destroy(holder);
            }
        }

        static void Kill(Transform pNode)
        {
            if (pNode != null) Object.DestroyImmediate(pNode.gameObject);
        }

        static StatsIcon Cell(Transform pTop, string pName, string pIcon, string pTip)
        {
            Transform c = pTop.FindRecursive(pName);
            if (c == null) return null;
            StatsIcon icon = c.GetComponent<StatsIcon>();
            if (icon == null) return null;
            icon.getIcon().sprite = SpriteTextureLoader.getSprite(pIcon);
            TipButton tip = c.GetComponent<TipButton>();
            if (tip != null)
            {
                tip.textOnClick = pTip;
                // 原版这一格带着自己的说明，置成空串才不显示
                tip.textOnClickDescription = "";
                tip.text_description_2 = "";
            }
            return icon;
        }

        // 原版「明细」那一块：标题换成我们的，行放进底板里
        static Transform Section(Transform pSection, string pTitle)
        {
            pSection.Find("title")?.GetComponent<LocalizedText>()?.setKeyAndUpdate(pTitle);
            Transform box = pSection.Find("container");
            if (box.GetComponent<LayoutElement>() is LayoutElement layout) layout.ignoreLayout = false;
            if (pSection.GetComponent<LayoutElement>() is LayoutElement own) own.ignoreLayout = false;
            return box;
        }

        static void Tab(Transform pTab, string pIcon, string pTip, Action pClick)
        {
            Image icon = pTab.Find("Icon")?.GetComponent<Image>();
            if (icon != null && pIcon != null) icon.sprite = SpriteTextureLoader.getSprite(pIcon);
            TipButton tip = pTab.GetComponent<TipButton>();
            if (tip != null)
            {
                tip.textOnClick = pTip;
                tip.textOnClickDescription = null;
            }
            Button button = pTab.GetComponent<Button>();
            button.onClick = new Button.ButtonClickedEvent();
            if (pClick != null) button.onClick.AddListener(() => pClick());
        }

        // ---------- 填内容 ----------

        static void Fill(View pView)
        {
            if (!Config.game_loaded || _kingdom == null || !_kingdom.isAlive()) return;
            List<ParliamentClan> clans = Parliament.Clans(_kingdom);
            List<Bloc> blocs = Blocs.Of(_kingdom, clans);
            Bloc b = blocs.Find(x => x.Key == _key);
            pView.bloc = b;
            if (b == null)
            {
                _window?.clickHide();
                return;
            }
            Clan clan = b.leader.clan;
            string color = clan.getColor().color_text;

            // 原版的改名框关掉时会清掉所有监听，每次打开重新挂
            pView.name.inputField.onEndEdit.RemoveListener(OnRename);
            pView.name.inputField.onEndEdit.AddListener(OnRename);
            pView.name.setText(Blocs.Name(b));
            pView.name.textField.color = clan.getColor().getColorText();
            if (b.custom != null) pView.name.SetOutline();
            pView.banner?.load(clan);

            int total = Parliament.TotalSeats(clans), population = 0, soldiers = 0, cities = 0;
            foreach (ParliamentClan m in b.members)
                foreach (City city in m.cities)
                {
                    cities++;
                    population += city.getPopulationPeople();
                    soldiers += city.countWarriors();
                }
            pView.seats?.setValue(b.seats);
            pView.members?.setValue(b.members.Count);
            pView.cities?.setValue(cities);
            pView.population?.setValue(population);
            pView.soldiers?.setValue(soldiers);
            pView.share?.setValue(total > 0 ? Mathf.RoundToInt(b.seats * 100f / total) : 0, pEnding: "%");

            foreach (GameObject go in pView.spawned)
                if (go != null) Object.Destroy(go);
            pView.spawned.Clear();

            // 信息行：国家、魁首、立场
            string kingdomColor = _kingdom.getColor().color_text;
            Row(pView, pView.stats, LM.Get("vd_bloc_kingdom"), _kingdom.data.name, kingdomColor, "iconKingdom", null);
            Row(pView, pView.stats, LM.Get("vd_bloc_leader"), ClanName(b.leader), color, "iconClan", null);
            Row(pView, pView.stats, LM.Get("vd_bloc_stance"), LM.Get(ParliamentWindow.FactionKey(b.faction, _kingdom)), UiKit.Tag(ParliamentWindow.FactionColor(b.faction)), "vd_parliament", null);

            // 成员：魁首在前，其余按议席；占比是在集团里的议席占比，表情是对集团的态度
            var members = new List<ParliamentClan>(b.members);
            members.Sort((x, y) => x == b.leader ? -1 : y == b.leader ? 1 : y.seats.CompareTo(x.seats));
            foreach (ParliamentClan m in members)
            {
                string c = m.clan.getColor().color_text;
                KeyValueField f = Row(pView, pView.membersBox, ClanName(m) + Toolbox.coloredGreyPart(m.seats, c), Percent(m.seats, b.seats), c, Mood(Blocs.Affinity(m, b)), null);
                Bar(pView, f, m.seats, b.seats, c);
            }

            RelationsRow(pView, b, blocs);
            ScrollWindow.checkElements();
        }

        // 集团关系：复制家族关系用的那一行，排在成员明细后面
        static void RelationsRow(View pView, Bloc pSelf, List<Bloc> pBlocs)
        {
            if (pView.relations != null) Object.DestroyImmediate(pView.relations);
            var friends = new List<(Bloc bloc, float value)>();
            var rivals = new List<(Bloc bloc, float value)>();
            foreach (Bloc o in pBlocs)
            {
                if (o == pSelf) continue;
                float v = (Favor(pSelf, o) + Favor(o, pSelf)) / 2f;
                if (v >= Threshold) friends.Add((o, v));
                else if (v <= -Threshold) rivals.Add((o, v));
            }
            if (friends.Count == 0 && rivals.Count == 0) return;
            friends.Sort((x, y) => y.value.CompareTo(x.value));
            rivals.Sort((x, y) => x.value.CompareTo(y.value));
            GameObject row = ClanRelationsView.Template(pView.content);
            if (row == null) return;
            pView.relations = row;
            row.name = "vd_bloc_relations";
            row.transform.SetSiblingIndex(pView.membersBox.parent.GetSiblingIndex() + 1);
            // 这一行取自王国窗口，自带的标题比「明细」的小一号：藏起来，换成成员明细标题的复制品，两个标题一模一样
            Transform own = row.transform.Find("Title Diplomacy");
            Transform like = pView.membersBox.parent.Find("title");
            if (own != null && like != null)
            {
                GameObject title = Object.Instantiate(like.gameObject, row.transform);
                title.name = "vd_title";
                title.transform.SetSiblingIndex(own.GetSiblingIndex());
                title.GetComponent<LocalizedText>()?.setKeyAndUpdate("vd_bloc_relations");
                // 这一行不替子节点算尺寸，照成员明细标题排好后的大小摆（刚打开时还没排，取它的默认高度）
                var rt = (RectTransform)title.transform;
                RectTransform likeRt = (RectTransform)like;
                rt.sizeDelta = new Vector2(likeRt.rect.width > 0f ? likeRt.rect.width : 210f, likeRt.rect.height > 0f ? likeRt.rect.height : 13f);
                rt.anchoredPosition = ((RectTransform)own).anchoredPosition;
                own.gameObject.SetActive(false);
            }
            else own?.GetComponent<LocalizedText>()?.setKeyAndUpdate("vd_bloc_relations");
            Banners(row.transform.FindRecursive("RelationsWar"), "ContainerBannersWar", "vd_clan_friends", pSelf, friends);
            Banners(row.transform.FindRecursive("Relations"), "ContainerBannersAllies", "vd_clan_rivals", pSelf, rivals);
            row.SetActive(true);
        }

        static void Banners(Transform pBox, string pGrid, string pTitle, Bloc pSelf, List<(Bloc bloc, float value)> pList)
        {
            if (pBox == null) return;
            Transform title = pBox.Find("Title");
            if (title != null)
            {
                title.GetComponent<LocalizedText>()?.setKeyAndUpdate(pTitle);
                title.gameObject.SetActive(pList.Count == 0);
            }
            Transform grid = pBox.Find(pGrid);
            var prefab = Resources.Load<ClanBanner>("ui/PrefabBannerClan");
            if (grid == null || prefab == null) return;
            var scale = new Vector3(0.5f, 0.5f, 1f);
            foreach (var (other, _) in pList)
            {
                ClanBanner banner = Object.Instantiate(prefab, grid);
                banner.load(other.leader.clan);
                Bloc self = pSelf, target = other;
                if (banner.TryGetComponent(out TipButton tip))
                {
                    tip.setDefaultScale(scale);
                    tip.setHoverAction(() =>
                    {
                        _tipSelf = self;
                        _tipOther = target;
                        Tooltip.show(banner, TipId, new TooltipData { clan = target.leader.clan });
                    });
                }
                if (banner.TryGetComponent(out UiButtonHoverAnimation hover))
                {
                    hover.enabled = false;
                    hover.scale_size = 1f;
                    hover.default_scale = scale;
                }
                // 点旗帜打开那个集团的窗口
                if (banner.TryGetComponent(out Button button))
                {
                    button.onClick = new Button.ButtonClickedEvent();
                    long key = target.Key;
                    button.onClick.AddListener(() => Open(_kingdom, key));
                }
                var rt = (RectTransform)banner.transform;
                rt.SetAnchor(AnchorPresets.MiddleCenter);
                rt.localScale = scale;
                rt.anchoredPosition = Vector2.zero;
            }
        }

        // 悬停旗帜：原版家族提示的样子，标题是那个集团的名字，下面是双方的好感
        static void ShowTip(Tooltip pTooltip, string pType, TooltipData pData)
        {
            if (!Safety.On(Sys.Interface)) return;
            try
            {
                Bloc self = _tipSelf, other = _tipOther;
                Clan clan = pData?.clan;
                if (clan == null || self == null || other == null || other.leader.clan != clan) return;
                pTooltip.setSpeciesIcon(clan.getActorAsset().getSpriteIcon());
                LM.AddToCurrentLocale(TipId + "_kingdom", _kingdom != null ? _kingdom.data.name : "");
                pTooltip.setTitle(Blocs.Name(other), TipId + "_kingdom", clan.getColor().color_text);
                foreach (ClanBanner b in pTooltip.transform.FindAllRecursive<ClanBanner>()) b.load(clan);
                foreach (Transform c in pTooltip.transform)
                    if (c.GetComponent<GridLayoutGroup>() != null || c.GetComponent<TooltipClanTraitsRow>() != null) c.gameObject.SetActive(false);
                int theirs = Mathf.RoundToInt(Favor(other, self)), ours = Mathf.RoundToInt(Favor(self, other));
                pTooltip.addLineText("vd_rel_theirs", Signed(theirs), theirs >= 0 ? Good : Bad);
                pTooltip.addLineText("vd_rel_ours", Signed(ours), ours >= 0 ? Good : Bad);
            }
            catch (Exception e) { Safety.Fail(Sys.Interface, "集团关系提示", e); }
        }

        static string Signed(int pValue) => pValue > 0 ? "+" + pValue : pValue.ToString();

        static KeyValueField Row(View pView, Transform pBox, string pName, string pValue, string pColor, string pIcon, string pSecondary)
        {
            KeyValueField f = Object.Instantiate(pView.row, pBox);
            pView.spawned.Add(f.gameObject);
            f.name_text.text = Toolbox.coloredString(pName, pColor);
            f.value.text = Toolbox.coloredString(pValue, pColor);
            f.icon.sprite = SpriteTextureLoader.getSprite("ui/Icons/" + pIcon);
            f.icon.gameObject.SetActive(true);
            // 表情原图只有 13 格、没有留白，按 28 格的图标框画会比别的图标大一圈，缩到和它们一样大
            if (pIcon.StartsWith("iconMood")) f.icon.rectTransform.localScale = new Vector3(0.7f, 0.7f, 1f);
            if (f.icon_secondary != null)
            {
                bool two = pSecondary != null;
                if (two) f.icon_secondary.sprite = SpriteTextureLoader.getSprite("ui/Icons/" + pSecondary);
                f.icon_secondary.gameObject.SetActive(two);
            }
            f.gameObject.SetActive(true);
            return f;
        }

        // 和原版「明细」的占比条一样：行底下一条半透明的色条
        static void Bar(View pView, KeyValueField pField, int pAmount, int pTotal, string pColor)
        {
            float pct = pTotal > 0 ? (float)pAmount / pTotal : 0f;
            Image bar = Object.Instantiate(pView.bar.gameObject, pField.transform).GetComponent<Image>();
            bar.gameObject.SetActive(true);
            bar.name = "gen_percent_bar";
            RectTransform rt = bar.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(100f * pct * 0.5f, 8.5f);
            rt.anchoredPosition = new Vector2(-2f, 0f);
            bar.transform.SetAsFirstSibling();
            Color c = Toolbox.makeColor(pColor);
            c.a = 0.4f;
            bar.color = c;
        }

        static string Percent(int pAmount, int pTotal) => (pTotal > 0 ? Mathf.RoundToInt(pAmount * 100f / pTotal) : 0) + "%";

        // 态度：20 以上高兴，退出线以上平淡，以下不满
        static string Mood(float pFavor) => pFavor >= 20f ? "iconMoodHappy" : pFavor >= Blocs.LeaveLine ? "iconMoodNormal" : "iconMoodAngry";

        // 一个集团对另一个集团的态度：成员对它的好感按议席加权
        static float Favor(Bloc pFrom, Bloc pTo)
        {
            float sum = 0f;
            int seats = 0;
            foreach (ParliamentClan m in pFrom.members)
            {
                sum += m.seats * Blocs.Affinity(m, pTo);
                seats += m.seats;
            }
            return seats > 0 ? sum / seats : 0f;
        }

        static string ClanName(ParliamentClan pClan) => pClan.clan.name + (pClan.cadet ? " " + LM.Get("vd_parliament_cadet") : "");

        static void OnRename(string pText)
        {
            if (!Safety.On(Sys.Interface)) return;
            try
            {
                Bloc b = _view?.bloc;
                if (b == null || _kingdom == null || !_kingdom.isAlive()) return;
                string text = pText?.Trim();
                if (string.IsNullOrEmpty(text) || text == Blocs.Name(b)) return;
                Blocs.SetName(_kingdom, b, text);
                _view.name.SetOutline();
            }
            catch (Exception e) { Safety.Fail(Sys.Interface, "集团改名", e); }
        }
    }
}
