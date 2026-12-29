using System;
using System.Collections.Generic;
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

        static ListShell _view;
        static Comparison<BlocMapView.Entry> _sort = BySeats;
        static readonly List<Row> _rows = new List<Row>();

        public static void Init()
        {
            UiKit.DestroyWindow(WindowId);
            _view = null;
            Core.Upsert(AssetManager.window_library, new WindowAsset { id = WindowId, icon_path = "vd_parliament" });
            Core.Upsert(AssetManager.tooltips, new TooltipAsset { id = TipId, prefab_id = "tooltips/tooltip_meta_list", callback = ShowButtonTip });
        }

        static void ShowButtonTip(global::Tooltip pTooltip, string pType, TooltipData pData)
        {
            if (!Safety.On(Sys.Interface)) return;
            try
            {
                int count = 0;
                foreach (BlocMapView.Entry _ in BlocMapView.All()) count++;
                ListShell.ShowButtonTip(pTooltip, pType, pData, ParliamentWindow.IconPath, count);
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
            if (clans != null) ListShell.CloneButton(clans, pAt, ButtonId, ParliamentWindow.IconPath, TipId, Title, "vd_blocs_list_description");
        }

        static void Show()
        {
            if (_view == null || !Safety.On(Sys.Interface)) return;
            try { Fill(_view); }
            catch (Exception e) { Safety.Fail(Sys.Interface, "集团列表", e); }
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
            _rows.Clear();
            ListShell.Create(new ListShell.Setup
            {
                prefab = Prefab,
                id = WindowId,
                title = Title,
                icon = ParliamentWindow.IconPath,
                art = Art,
                all = "vd_bloc_list_all",
                empty = "vd_bloc_list_empty",
                template = Template,
                fill = Show,
                created = shell =>
                {
                    _view = shell;
                    shell.sorting.addButton(ParliamentWindow.IconPath, "vd_sort_by_seats", Show, () => _sort = BySeats);
                    shell.sorting.addButton("ui/Icons/iconClan", "sort_by_members", Show, () => _sort = ByMembers);
                    shell.sorting.addButton("ui/Icons/iconKingdom", "sort_by_kingdom", Show, () => _sort = ByKingdom);
                    _sort = BySeats;
                }
            });
        }

        static void Template(GameObject pTemplate)
        {
            Object.DestroyImmediate(pTemplate.GetComponent<ClanListElement>());
            pTemplate.GetComponent<Button>().onClick = new Button.ButtonClickedEvent();
            pTemplate.AddComponent<Pointer>();
            Transform icons = pTemplate.transform.Find("Icons");
            Counter(icons, "Age", ParliamentWindow.IconPath, "vd_bloc_tip_seats");
            Counter(icons, "Renown", "ui/Icons/iconClan", "vd_bloc_tip_members");
            Counter(icons, "Members", "ui/Icons/iconCity", "vd_bloc_tip_cities");
            icons.Find("Dead")?.gameObject.SetActive(false);
            pTemplate.transform.FindRecursive("Favorited")?.gameObject.SetActive(false);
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

        static Row NewRow(ListShell pView)
        {
            GameObject go = pView.NewRow(out GameObject wrapper);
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

        static void Fill(ListShell pView)
        {
            if (!Config.game_loaded) return;
            _entries.Clear();
            foreach (BlocMapView.Entry e in BlocMapView.All())
                if (e.kingdom.isAlive() && e.bloc.leader.voice != null) _entries.Add(e);
            _entries.Sort(_sort);
            if (pView.Reversed) _entries.Reverse();

            pView.noItems.SetActive(_entries.Count == 0);
            if (pView.counter != null) pView.counter.text = _entries.Count.ToString();
            while (_rows.Count < _entries.Count) _rows.Add(NewRow(pView));
            for (int i = 0; i < _rows.Count; i++)
            {
                Row row = _rows[i];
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
}
