using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace DiplomacyOverhaul
{
    public static class BlocListWindow
    {
        public const string WindowId = "vd_bloc_list";
        public const string ButtonId = "vd_bloc_list";
        const string Title = "vd_blocs", TipId = "vd_tooltip_meta_list_blocs";
        const string Prefab = "windows/list_clans";
        const string Art = "ui/illustrations/art_clans";

        static ScrollWindow _window;
        static View _view;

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
            Core.Upsert(AssetManager.tooltips, new TooltipAsset { id = TipId, prefab_id = "tooltips/tooltip_meta_list", callback = ShowButtonTip });
        }

        static void ShowButtonTip(global::Tooltip pTooltip, string pType, TooltipData pData)
        {
            if (!Safety.On(Sys.Interface)) return;
            try
            {
                AssetManager.tooltips.showNormal(pTooltip, pType, pData);
                int count = 0;
                foreach (BlocMapView.Entry _ in BlocMapView.All()) count++;
                Transform total = pTooltip.transform.FindRecursive("i_total");
                if (total != null && total.GetComponent<StatsIcon>() is StatsIcon icon)
                {
                    icon.enable_animation = false;
                    icon.setValue(count);
                    icon.getIcon().sprite = SpriteTextureLoader.getSprite(ParliamentWindow.IconPath);
                }
                pTooltip.transform.FindRecursive("i_destroyed")?.gameObject.SetActive(false);
            }
            catch (Exception e) { Safety.Fail(Sys.Interface, "集团按钮面板", e); }
        }

        public static void BuildButton(Transform pTab, int pAt)
        {
            PowerButton clans = null;
            foreach (Transform child in pTab)
            {
                PowerButton b = child.GetComponent<PowerButton>();
                if (b != null && b.type == PowerButtonType.Window && b.open_window_id == "list_clans") { clans = b; break; }
            }
            GameObject button;
            if (clans == null) button = new GameObject(ButtonId, typeof(RectTransform));
            else
            {
                // 先在未激活容器下实例化并修改属性，避免挂入父节点前以原属性触发初始化。
                var holder = new GameObject("vd_holder");
                holder.SetActive(false);
                button = Object.Instantiate(clans.gameObject, holder.transform);
                button.name = ButtonId;
                PowerButton power = button.GetComponent<PowerButton>();
                power.open_window_id = WindowId;
                if (power.icon != null) power.icon.sprite = SpriteTextureLoader.getSprite(ParliamentWindow.IconPath);
                TipButton tip = button.GetComponent<TipButton>();
                if (tip != null)
                {
                    tip.type = TipId;
                    tip.textOnClick = Title;
                    tip.textOnClickDescription = "vd_blocs_list_description";
                }
                button.transform.SetParent(pTab, false);
                Object.Destroy(holder);
            }
            button.transform.SetParent(pTab, false);
            button.transform.SetSiblingIndex(pAt);
        }

        class View : MonoBehaviour
        {
            public SortingTab sorting;
            public Transform list;
            public GameObject noItems, template, wrapper;
            public Text counter;
            public float height;
            public Comparison<BlocMapView.Entry> sort;
            public readonly List<Row> rows = new List<Row>();

            void OnEnable() => Show();

            public void Show()
            {
                if (!Safety.On(Sys.Interface)) return;
                try { Fill(this); }
                catch (Exception e) { Safety.Fail(Sys.Interface, "集团列表", e); }
            }
        }

        class Row
        {
            public GameObject root;
            public Text name;
            public ClanBanner banner;
            public UiUnitAvatarElement avatar;
            public Image species;
            public CountUpOnClick seats, members, cities;
            public Pointer pointer;
        }

        internal static void Create()
        {
            ScrollWindow prefab = Resources.Load<ScrollWindow>(Prefab);
            var holder = new GameObject("vd_holder");
            holder.SetActive(false);
            try
            {
                ScrollWindow w = Object.Instantiate(prefab, holder.transform);
                ListWindow list = w.GetComponent<ListWindow>();

                if (list._tab_favorite != null) Object.DestroyImmediate(list._tab_favorite.gameObject);
                if (list._tab_dead != null) Object.DestroyImmediate(list._tab_dead.gameObject);
                Transform tabs = list._tabs_container.transform;
                Kill(tabs.Find("Statistics"));
                Kill(w.transform.Find("Tabs Right"));
                Transform content = list._content_list;
                Kill(content.Find("title_favorites"));
                Kill(content.Find("title_dead"));
                Transform scrolled = content.parent;
                Kill(scrolled.Find("content_statistics"));
                Kill(scrolled.Find("window_content_total_breakdown_rows"));

                Sprite icon = SpriteTextureLoader.getSprite(ParliamentWindow.IconPath);
                list._art.sprite = SpriteTextureLoader.getSprite(Art);
                list._tab_list_icon.sprite = list._title_icon_left.sprite = list._title_icon_right.sprite = icon;
                list._no_items_icon_left.sprite = list._no_items_icon_right.sprite = icon;
                list._no_items_description.setKeyAndUpdate("vd_bloc_list_empty");
                content.Find("title_list/title_tab")?.GetComponent<LocalizedText>()?.setKeyAndUpdate("vd_bloc_list_all");
                w.titleText.GetComponent<LocalizedText>()?.setKeyAndUpdate(Title);
                WindowMetaTab tab = list._tab_list;
                tab.GetComponent<TipButton>().textOnClick = "vd_bloc_list_all";
                tab.tab_action.AddListener(_ => list._tabs_container.showTab(tab));

                View view = w.gameObject.AddComponent<View>();
                view.sorting = list._sorting_tab;
                view.list = list._list_transform;
                view.noItems = list._no_items;
                view.counter = list._title_counter;
                var store = new GameObject("vd_templates");
                store.transform.SetParent(w.transform, false);
                store.SetActive(false);
                view.template = Template(list._list_element_prefab, store.transform);
                view.height = view.template.GetComponent<RectTransform>().sizeDelta.y;
                view.wrapper = Resources.Load<GameObject>("ui/list_element_empty");

                // 移除原版 ListWindow 组件，避免其在 OnEnable 时按氏族数据自动填充列表。
                Object.DestroyImmediate(list);

                view.sorting.addButton(ParliamentWindow.IconPath, "vd_sort_by_seats", view.Show, () => view.sort = BySeats);
                view.sorting.addButton("ui/Icons/iconClan", "sort_by_members", view.Show, () => view.sort = ByMembers);
                view.sorting.addButton("ui/Icons/iconKingdom", "sort_by_kingdom", view.Show, () => view.sort = ByKingdom);
                view.sort = BySeats;

                w.name = WindowId;
                w.screen_id = WindowId;
                w.transform.SetParent(CanvasMain.instance.transformWindows, false);
                ScrollWindow._all_windows[WindowId] = w;
                w.create();
                view.sorting.enableFirstIfNone();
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

        static GameObject Template(GameObject pPrefab, Transform pHolder)
        {
            GameObject t = Object.Instantiate(pPrefab, pHolder);
            Object.DestroyImmediate(t.GetComponent<ClanListElement>());
            t.GetComponent<Button>().onClick = new Button.ButtonClickedEvent();
            t.AddComponent<Pointer>();
            Transform icons = t.transform.Find("Icons");
            Counter(icons, "Age", ParliamentWindow.IconPath, "vd_bloc_tip_seats");
            Counter(icons, "Renown", "ui/Icons/iconClan", "vd_bloc_tip_members");
            Counter(icons, "Members", "ui/Icons/iconCity", "vd_bloc_tip_cities");
            icons.Find("Dead")?.gameObject.SetActive(false);
            t.transform.FindRecursive("Favorited")?.gameObject.SetActive(false);
            return t;
        }

        static void Counter(Transform pIcons, string pName, string pIcon, string pTip)
        {
            Transform c = pIcons.Find(pName);
            if (c == null) return;
            Image image = c.Find("Container/Icon")?.GetComponent<Image>();
            if (image != null) image.sprite = SpriteTextureLoader.getSprite(pIcon);
            TipButton tip = c.GetComponent<TipButton>();
            if (tip != null)
            {
                tip.textOnClick = pTip;
                tip.textOnClickDescription = "";
                tip.text_description_2 = "";
            }
        }

        static Row NewRow(View pView)
        {
            GameObject wrapper = Object.Instantiate(pView.wrapper, pView.list);
            LayoutElement layout = wrapper.GetComponent<LayoutElement>();
            if (layout != null) layout.minHeight = pView.height;
            GameObject go = Object.Instantiate(pView.template, wrapper.transform);
            go.transform.localPosition = Vector3.zero;
            Transform t = go.transform;
            var row = new Row
            {
                root = wrapper,
                name = t.FindRecursive("Name")?.GetComponent<Text>(),
                banner = t.Find("Clan Banner")?.GetComponent<ClanBanner>(),
                avatar = go.GetComponentInChildren<UiUnitAvatarElement>(true),
                species = t.FindRecursive("Species")?.GetComponent<Image>(),
                seats = t.Find("Icons/Age")?.GetComponent<CountUpOnClick>(),
                members = t.Find("Icons/Renown")?.GetComponent<CountUpOnClick>(),
                cities = t.Find("Icons/Members")?.GetComponent<CountUpOnClick>(),
                pointer = go.GetComponent<Pointer>()
            };
            Button button = go.GetComponent<Button>();
            button.onClick.AddListener(() =>
            {
                BlocMapView.Entry e = row.pointer.entry;
                if (e != null && e.kingdom.isAlive()) BlocWindow.Open(e.kingdom, e.bloc.Key);
            });
            return row;
        }

        static readonly List<BlocMapView.Entry> _entries = new List<BlocMapView.Entry>();

        static void Fill(View pView)
        {
            if (!Config.game_loaded) return;
            _entries.Clear();
            foreach (BlocMapView.Entry e in BlocMapView.All())
                if (e.kingdom.isAlive() && e.bloc.leader.voice != null) _entries.Add(e);
            _entries.Sort(pView.sort ?? BySeats);
            SortButton current = pView.sorting.getCurrentButton();
            if (current != null && current.getState() == SortButtonState.Down) _entries.Reverse();

            pView.noItems.SetActive(_entries.Count == 0);
            if (pView.counter != null) pView.counter.text = _entries.Count.ToString();
            while (pView.rows.Count < _entries.Count) pView.rows.Add(NewRow(pView));
            for (int i = 0; i < pView.rows.Count; i++)
            {
                Row row = pView.rows[i];
                bool on = i < _entries.Count;
                row.root.SetActive(on);
                if (on) Show(row, _entries[i]);
            }
            ScrollWindow.checkElements();
        }

        static void Show(Row pRow, BlocMapView.Entry pEntry)
        {
            Bloc b = pEntry.bloc;
            pRow.pointer.entry = pEntry;
            if (pRow.name != null)
            {
                pRow.name.text = Blocs.Name(b);
                pRow.name.color = pEntry.clan.getColor().getColorText();
            }
            pRow.banner?.load(pEntry.clan);
            if (pRow.species != null) pRow.species.sprite = pEntry.clan.getActorAsset().getSpriteIcon();
            Actor voice = b.leader.voice;
            if (pRow.avatar != null)
            {
                if (voice != null && voice.isAlive()) pRow.avatar.show(voice);
                else pRow.avatar.gameObject.SetActive(false);
            }
            pRow.seats?.setValue(b.seats);
            pRow.members?.setValue(b.members.Count);
            pRow.cities?.setValue(pEntry.cities.Count);
        }

        static int BySeats(BlocMapView.Entry a, BlocMapView.Entry b) => b.bloc.seats.CompareTo(a.bloc.seats);

        static int ByMembers(BlocMapView.Entry a, BlocMapView.Entry b)
        {
            int c = b.bloc.members.Count.CompareTo(a.bloc.members.Count);
            return c != 0 ? c : BySeats(a, b);
        }

        static int ByKingdom(BlocMapView.Entry a, BlocMapView.Entry b)
        {
            if (a.kingdom == b.kingdom) return BySeats(a, b);
            int c = b.kingdom.getPopulationPeople().CompareTo(a.kingdom.getPopulationPeople());
            return c != 0 ? c : a.kingdom.id.CompareTo(b.kingdom.id);
        }

        // 仅监听移动与移出，不拦截拖拽与滚轮事件以保持 ScrollRect 正常滚动。
        class Pointer : MonoBehaviour, IPointerMoveHandler, IPointerExitHandler
        {
            public BlocMapView.Entry entry;

            public void OnPointerMove(PointerEventData pData)
            {
                if (!InputHelpers.mouseSupported || global::Tooltip.anyActive() || entry == null || !Safety.On(Sys.Interface)) return;
                try { BlocMapView.ShowTip(entry); }
                catch (Exception e) { Safety.Fail(Sys.Interface, "集团列表面板", e); }
            }

            public void OnPointerExit(PointerEventData pData) => global::Tooltip.hideTooltip();
        }
    }

    // 原版按 ID 在 windows/ 查找预制件，自定义集团列表与集团窗口需在 checkWindowExist 时按需创建。
    [HarmonyPatch(typeof(ScrollWindow), nameof(ScrollWindow.checkWindowExist))]
    static class Patch_BlocListWindow
    {
        static bool Prefix(string pWindowID, ref bool __result)
        {
            bool list = pWindowID == BlocListWindow.WindowId, bloc = pWindowID == BlocWindow.WindowId;
            if (!list && !bloc || ScrollWindow._all_windows.ContainsKey(pWindowID) || !Safety.On(Sys.Interface)) return true;
            try
            {
                if (list) BlocListWindow.Create();
                else BlocWindow.Create();
                __result = true;
                return false;
            }
            catch (Exception e)
            {
                Safety.Fail(Sys.Interface, list ? "集团列表窗口" : "集团窗口", e);
                return true;
            }
        }
    }
}
