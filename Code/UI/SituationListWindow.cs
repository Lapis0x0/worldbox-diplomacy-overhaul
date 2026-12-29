using System;
using System.Collections.Generic;
using NeoModLoader.General;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace DiplomacyOverhaul
{
    // 全球进行中局势的列表，版式沿用原版「计划与阴谋」窗口
    public static class SituationListWindow
    {
        public const string WindowId = "vd_situation_list";
        const string TipId = "vd_tooltip_meta_list_situations";
        const string TipText = "vd_situation_list_tip";
        const float StageW = 52f;

        static ListShell _view;
        static readonly List<Row> _rows = new List<Row>();

        public static void Init()
        {
            UiKit.DestroyWindow(WindowId);
            _view = null;
            Core.Upsert(AssetManager.window_library, new WindowAsset { id = WindowId, icon_path = "vd_situation" });
            Core.Upsert(AssetManager.tooltips, new TooltipAsset { id = TipId, prefab_id = "tooltips/tooltip_meta_list", callback = ShowButtonTip });
        }

        static void ShowButtonTip(global::Tooltip pTooltip, string pType, TooltipData pData)
        {
            if (!Safety.On(Sys.Interface)) return;
            try { ListShell.ShowButtonTip(pTooltip, pType, pData, Situations.IconPath, Situations.AllOngoing().Count); }
            catch (Exception e) { Safety.Fail(Sys.Interface, "局势按钮面板", e); }
        }

        // 列表与地图标记开关各一，插在原版战争列表与战争标记这一列之后
        public static void BuildButtons()
        {
            PowerButton marks = PowerButton.get("marks_wars");
            if (marks == null) return;
            Transform tab = marks.transform.parent;
            ListShell.RemoveButtons(tab, WindowId, SituationMarks.PowerId);
            if (!Settings.ParliamentEnabled) return;
            PowerButton list = null;
            foreach (Transform child in tab)
            {
                PowerButton b = child.GetComponent<PowerButton>();
                if (b != null && b.type == PowerButtonType.Window && b.open_window_id == "list_plots") { list = b; break; }
            }
            if (list == null) return;
            int at = marks.transform.GetSiblingIndex() + 1;
            ListShell.CloneButton(list, at, WindowId, Situations.IconPath, TipId, "vd_situation", "vd_situation_list_description");
            SituationMarks.BuildButton(marks, at + 1);

            PowersTab powers = tab.GetComponent<PowersTab>();
            if (powers != null) powers._children = -1;
        }

        internal static void Create()
        {
            _rows.Clear();
            ListShell.Create(new ListShell.Setup
            {
                prefab = "windows/list_plots",
                id = WindowId,
                title = "vd_situation",
                icon = Situations.IconPath,
                art = AssetManager.list_window_library.getByMetaType(MetaType.Plot).art_path,
                all = "vd_situation_list_all",
                empty = "vd_situation_list_empty",
                template = Template,
                fill = Show,
                created = shell => _view = shell
            });
        }

        static void Template(GameObject pTemplate)
        {
            Object.DestroyImmediate(pTemplate.GetComponent<PlotListElement>());
            pTemplate.GetComponent<Button>().onClick = new Button.ButtonClickedEvent();
            pTemplate.AddComponent<Pointer>();
            Transform t = pTemplate.transform;

            // 原版图标悬停读取密谋对象；去除组件并停用射线检测，由整行响应点击与悬停
            Transform banner = t.Find("Plot Banner");
            Object.DestroyImmediate(banner.GetComponent<PlotBanner>());
            foreach (Graphic g in banner.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
            banner.Find("explorable_element_locked")?.gameObject.SetActive(false);
            banner.Find("TiltEffect/Background")?.gameObject.SetActive(false);

            // 人数一格改为当前阶段的名称
            Transform icons = t.Find("Icons");
            Transform stage = icons.Find("Members");
            Object.DestroyImmediate(stage.GetComponent<CountUpOnClick>());
            foreach (Graphic g in stage.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
            stage.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var rect = (RectTransform)stage;
            RectTransform age = (RectTransform)icons.Find("Duration");
            GridLayoutGroup grid = icons.GetComponent<GridLayoutGroup>();
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = new Vector2(StageW, grid.cellSize.y);
            rect.anchoredPosition = new Vector2(grid.cellSize.x + grid.spacing.x, 0f);
            Transform container = stage.Find("Container");
            Text text = container.Find("Text").GetComponent<Text>();
            text.transform.SetParent(stage, false);
            Object.DestroyImmediate(container.gameObject);
            text.name = "Stage";
            var tr = text.rectTransform;
            tr.anchorMin = Vector2.zero;
            tr.anchorMax = Vector2.one;
            tr.pivot = new Vector2(0.5f, 0.5f);
            tr.offsetMin = new Vector2(2f, 0f);
            tr.offsetMax = new Vector2(-2f, 0f);
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 4;
            text.resizeTextMaxSize = 8;

            StatBar bar = t.GetComponentInChildren<StatBar>(true);
            bar.transform.Find("Icon")?.gameObject.SetActive(false);
            foreach (Graphic g in bar.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
        }

        class Row
        {
            public GameObject root;
            public Text name, stage;
            public int size;
            public Image icon;
            public UiUnitAvatarElement avatar;
            public CountUpOnClick age;
            public StatBar bar;
            public Image fill;
            public Pointer pointer;
        }

        static Row NewRow(ListShell pView)
        {
            GameObject go = pView.NewRow(out GameObject wrapper);
            Transform t = go.transform;
            StatBar bar = go.GetComponentInChildren<StatBar>(true);
            var row = new Row
            {
                root = wrapper,
                name = t.Find("Name").GetComponent<Text>(),
                stage = t.Find("Icons/Members/Stage").GetComponent<Text>(),
                icon = t.Find("Plot Banner/TiltEffect/Icon").GetComponent<Image>(),
                avatar = go.GetComponentInChildren<UiUnitAvatarElement>(true),
                age = t.Find("Icons/Duration").GetComponent<CountUpOnClick>(),
                bar = bar,
                fill = bar.bar.GetComponent<Image>(),
                pointer = go.GetComponent<Pointer>()
            };
            row.size = row.name.fontSize;
            go.GetComponent<Button>().onClick.AddListener(() =>
            {
                Situations.Ongoing s = row.pointer.entry;
                if (s != null && s.kingdom.isAlive()) SituationWindow.Open(s.kingdom, s.def);
            });
            return row;
        }

        static void Show()
        {
            if (_view == null || !Safety.On(Sys.Interface)) return;
            try { Fill(_view); }
            catch (Exception e) { Safety.Fail(Sys.Interface, "局势列表", e); }
        }

        static void Fill(ListShell pView)
        {
            if (!Config.game_loaded) return;
            List<Situations.Ongoing> entries = Situations.AllOngoing();
            entries.Sort(ByProgress);

            pView.noItems.SetActive(entries.Count == 0);
            if (pView.counter != null) pView.counter.text = entries.Count.ToString();
            while (_rows.Count < entries.Count) _rows.Add(NewRow(pView));
            for (int i = 0; i < _rows.Count; i++)
            {
                bool on = i < entries.Count;
                _rows[i].root.SetActive(on);
                if (on) Show(_rows[i], entries[i]);
            }
            ScrollWindow.checkElements();
        }

        static void Show(Row pRow, Situations.Ongoing pEntry)
        {
            Kingdom k = pEntry.kingdom;
            pRow.pointer.entry = pEntry;
            pRow.name.text = k.data.name + " · " + Situations.Text(k, pEntry.def.id);
            pRow.name.color = k.getColor().getColorText();
            // 标题含国名，仅在超出宽度时缩小字号
            pRow.name.fontSize = pRow.size;
            float width = pRow.name.rectTransform.rect.width, need = pRow.name.preferredWidth;
            if (need > width) pRow.name.fontSize = Mathf.Max(5, Mathf.FloorToInt(pRow.size * width / need));
            pRow.icon.sprite = SpriteTextureLoader.getSprite(pEntry.def.icon ?? Situations.IconPath);
            int stage = Situations.StageOf(pEntry.def, pEntry.progress);
            Color color = SituationWindow.StageColor(stage);
            pRow.stage.text = Situations.Text(k, pEntry.def.id + "_stage" + stage);
            pRow.stage.color = Color.Lerp(color, Color.white, 0.25f);
            pRow.fill.color = color;
            pRow.age.setValue(pEntry.months / 12);
            pRow.bar.setBar(Mathf.Round(pEntry.progress), 100f, "%");
            Actor lead = Situations.Lead(k, pEntry.def);
            pRow.avatar.gameObject.SetActive(lead != null);
            if (lead != null) pRow.avatar.show(lead);
        }

        static int ByProgress(Situations.Ongoing a, Situations.Ongoing b)
        {
            int c = b.progress.CompareTo(a.progress);
            return c != 0 ? c : a.kingdom.id.CompareTo(b.kingdom.id);
        }

        // 仅监听移动与移出，不拦截拖拽与滚轮事件以保持 ScrollRect 正常滚动。
        class Pointer : MonoBehaviour, IPointerMoveHandler, IPointerExitHandler
        {
            public Situations.Ongoing entry;

            public void OnPointerMove(PointerEventData pData)
            {
                if (!InputHelpers.mouseSupported || global::Tooltip.anyActive() || entry == null || !entry.kingdom.isAlive() || !Safety.On(Sys.Interface)) return;
                try { ShowTip(gameObject, entry); }
                catch (Exception e) { Safety.Fail(Sys.Interface, "局势列表面板", e); }
            }

            public void OnPointerExit(PointerEventData pData) => global::Tooltip.hideTooltip();
        }

        static void ShowTip(GameObject pRow, Situations.Ongoing pEntry)
        {
            var sb = new System.Text.StringBuilder(Situations.Desc(pEntry.kingdom, pEntry.def)
                .Replace("$clan$", SituationWindow.InitiatorName(pEntry.kingdom, pEntry.def)).Replace("$kingdom$", pEntry.kingdom.data.name));
            foreach ((string _, string text, Color color) in SituationWindow.Outlook(pEntry.kingdom, pEntry.def))
                sb.Append("\n\n<color=").Append("#" + ColorUtility.ToHtmlStringRGB(color)).Append('>').Append(text).Append("</color>");
            // 提示框说明按语言键读取，动态文本须先登记
            LM.AddToCurrentLocale(TipText, sb.ToString());
            UiTip.Show(pRow, Situations.Key(pEntry.kingdom, pEntry.def.id), TipText);
        }
    }
}
