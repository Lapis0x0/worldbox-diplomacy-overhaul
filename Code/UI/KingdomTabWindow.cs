using System;
using System.Collections.Generic;
using NeoModLoader.General;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace DiplomacyOverhaul
{
    // 王国窗口多页签容器：各自定义页共享同一 ScrollWindow，切换时仅切换 root 显隐与外框尺寸，避免整窗滑入滑出。
    public class KingdomTabWindow
    {
        const string KingdomWindowId = "kingdom";
        const string WindowId = "vd_kingdom_tab";
        const float Margin = 6f, TitleSpace = 20f;

        static readonly List<KingdomTabWindow> All = new List<KingdomTabWindow>();

        public readonly string id;
        readonly string _button, _icon;
        readonly int _index;
        readonly Action<Kingdom> _open;
        readonly Action _tick;
        public readonly float W, H;
        public Func<bool> enabled = () => true;
        public string before, spacer;

        // 同组页面：成员以 host 指向组长，共用组长的侧栏按钮，以窗口右侧的页签互相切换；sideKey 为组长侧栏按钮的名称
        public KingdomTabWindow host;
        public string sideKey;
        public Func<Kingdom, bool> mark;
        public Action<Kingdom, GameObject> pageTip;
        KingdomTabWindow _last;

        KingdomTabWindow Owner => host ?? this;

        static ScrollWindow _window;
        static KingdomTabWindow _active;
        static float _shift;

        public ScrollWindow window => _window;
        public RectTransform root;

        public KingdomTabWindow(string pId, string pIcon, int pIndex, float pW, float pH, Action<Kingdom> pOpen, Action pTick)
        {
            id = pId;
            _button = pId + "_button";
            _icon = pIcon;
            _index = pIndex;
            W = pW;
            H = pH;
            _open = pOpen;
            _tick = pTick;
            All.RemoveAll(w => w.id == pId);
            All.Add(this);
            All.Sort((a, b) => a._index.CompareTo(b._index));
        }

        public void Init()
        {
            DestroyWindow(id);
            DestroyWindow(WindowId);
            _window = null;
            _active = null;
            _tabsBar = null;
            _pages = null;
            _t = 1f;
            foreach (KingdomTabWindow w in All) w.root = null;
            foreach (UnityEngine.UI.Button b in Resources.FindObjectsOfTypeAll<UnityEngine.UI.Button>())
            {
                if (b != null && b.name == _button) Object.DestroyImmediate(b.gameObject);
            }
            KingdomWindow tabs = KingdomTabs();
            if (tabs != null) EnsureButtons(tabs);
        }

        static void DestroyWindow(string pId)
        {
            if (ScrollWindow._all_windows.TryGetValue(pId, out ScrollWindow old) && old != null)
            {
                // 销毁旧窗口前须先关闭并清理 WindowHistory，否则原版切窗状态机卡死或遍历已销毁窗口报错。
                if (old.gameObject.activeSelf) ScrollWindow.hideAllEvent(false);
                WindowHistory.list.RemoveAll(h => h.window == old || h.window == null);
                Object.Destroy(old.gameObject);
            }
            ScrollWindow._all_windows.Remove(pId);
            if (AssetManager.window_library.dict.TryGetValue(pId, out WindowAsset asset))
            {
                AssetManager.window_library.dict.Remove(pId);
                AssetManager.window_library.list.Remove(asset);
            }
        }

        static KingdomWindow KingdomTabs() =>
            ScrollWindow._all_windows.TryGetValue(KingdomWindowId, out ScrollWindow w) && w != null ? w.GetComponent<KingdomWindow>() : null;

        public bool IsOpen => _active == this && _window != null && _window.gameObject.activeInHierarchy;

        public static void EnsureButtons(KingdomWindow pWindow)
        {
            foreach (KingdomTabWindow w in All) w.EnsureButton(pWindow);
        }

        void EnsureButton(KingdomWindow pWindow)
        {
            if (host != null) return;
            Transform tabs = pWindow.transform.Find("Background/Tabs");
            if (tabs == null) return;
            Transform existing = tabs.Find(_button);
            if (existing != null)
            {
                if (existing.gameObject.activeSelf != enabled()) SetButtonActive(tabs, existing.gameObject, enabled());
                return;
            }
            Transform template = tabs.Find("Villages");
            if (template == null) return;
            GameObject go = Object.Instantiate(template.gameObject, tabs);
            go.name = _button;
            Transform anchor = before != null ? tabs.Find(before) : null;
            go.transform.SetSiblingIndex(anchor != null ? anchor.GetSiblingIndex() : _index);
            foreach (Component c in go.GetComponents<Component>())
            {
                if (c is WindowMetaTab || c is DragOrderElement || c is ScrollableButton || c is UnityEngine.EventSystems.EventTrigger) Object.DestroyImmediate(c);
            }
            go.GetComponent<Image>().sprite = SpriteTextureLoader.getSprite("ui/tab_button_vertical");
            Image icon = go.transform.Find("Icon")?.GetComponent<Image>();
            if (icon != null) icon.sprite = SpriteTextureLoader.getSprite(_icon);
            TipButton tip = go.GetComponent<TipButton>();
            if (tip != null)
            {
                tip.textOnClick = sideKey ?? id;
                tip.textOnClickDescription = (sideKey ?? id) + "_description";
                tip.text_description_2 = "";
            }
            UnityEngine.UI.Button button = go.GetComponent<UnityEngine.UI.Button>();
            button.onClick = new UnityEngine.UI.Button.ButtonClickedEvent();
            button.onClick.AddListener(() => OpenLast(SelectedMetas.selected_kingdom));
            SetButtonActive(tabs, go, enabled());
        }

        // 侧栏按钮回到组内上次停留的页面
        void OpenLast(Kingdom pKingdom) => (_last != null && _last.enabled() ? _last : this)._open(pKingdom);

        void SetButtonActive(Transform pTabs, GameObject pButton, bool pActive)
        {
            pButton.SetActive(pActive);
            if (spacer != null) pTabs.Find(spacer)?.gameObject.SetActive(!pActive);
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)pTabs);
        }

        public void Refresh()
        {
            KingdomWindow tabs = KingdomTabs();
            if (tabs != null) EnsureButton(tabs);
            if (!enabled() && IsOpen) ScrollWindow.hideAllEvent(false);
        }

        public bool Create()
        {
            if (root != null) return false;
            EnsureWindow();
            var go = new GameObject(id + "_root", typeof(RectTransform));
            go.SetActive(false);
            root = go.GetComponent<RectTransform>();
            root.SetParent(_window.transform.Find("Background"), false);
            // 锚定外框顶边，防止换页改变外框高度时内容与标题重叠。
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 1f);
            root.pivot = new Vector2(0.5f, 1f);
            root.sizeDelta = new Vector2(W, H);
            root.anchoredPosition = Vector2.zero;
            return true;
        }

        static void EnsureWindow()
        {
            if (_window != null) return;
            _shift = 0f;
            _window = UiKit.CreateEmptyWindow(WindowId, WindowId);
            Transform background = _window.transform.Find("Background");
            background.Find("Scroll View")?.gameObject.SetActive(false);
            background.GetComponent<Image>().type = Image.Type.Sliced;
            _window.gameObject.AddComponent<KingdomTabWindowTicker>();
        }

        internal static void Tick()
        {
            _active?._tick?.Invoke();
            if (_active != null && _window.gameObject.activeSelf) _active.RefreshPages();
        }

        // 每帧回调：只用于需要即时响应指针的页签（如改革页的悬停）
        public Action frame;

        internal static void Frame() => _active?.frame?.Invoke();

        static readonly Vector2 CloseInset = new Vector2(15.8f, 7.5f);

        public void Show(Kingdom pKingdom)
        {
            bool open = _window.gameObject.activeSelf && ScrollWindow.isCurrentWindow(WindowId);
            Select(open && _active != this);
            BuildTabs();
            BuildPages();
            LM.AddToCurrentLocale(id + "_window_title", pKingdom.data.name);
            _window.titleText.GetComponent<LocalizedText>().setKeyAndUpdate(id + "_window_title");
            if (!open) ScrollWindow.showWindow(WindowId);
            Fit();
        }

        const float SwitchTime = 0.18f;
        static Vector2 _size, _from;
        static float _t = 1f;
        static CanvasGroup _fade;
        static Transform _tabsBar;
        static Vector3 _tabsOffset;

        void Select(bool pAnimate)
        {
            _active = this;
            Owner._last = this;
            foreach (KingdomTabWindow w in All)
            {
                if (w.root != null) w.root.gameObject.SetActive(w == this);
            }
            _fade = root.GetComponent<CanvasGroup>();
            if (_fade == null) _fade = root.gameObject.AddComponent<CanvasGroup>();
            if (pAnimate)
            {
                _from = _size;
                _t = 0f;
                _fade.alpha = 0f;
            }
            else
            {
                _t = 1f;
                _fade.alpha = 1f;
                Layout(new Vector2(W, H));
            }
        }

        internal static void Animate()
        {
            if (_t >= 1f || _active == null) return;
            _t = Mathf.Min(1f, _t + Time.unscaledDeltaTime / SwitchTime);
            float e = 1f - (1f - _t) * (1f - _t) * (1f - _t);
            Layout(Vector2.Lerp(_from, new Vector2(_active.W, _active.H), e));
            if (_fade != null) _fade.alpha = e;
            _active.Fit();
        }

        static void Layout(Vector2 pSize)
        {
            _size = pSize;
            RectTransform bg = (RectTransform)_window.transform.Find("Background");
            bg.sizeDelta = pSize;
            Place(_window.transform.Find("CloseBackground"), new Vector3(pSize.x / 2f - CloseInset.x, pSize.y / 2f - CloseInset.y));
            Place(_window.titleText.transform, new Vector3(0f, pSize.y / 2f - 2f));
            if (_tabsBar != null) _tabsBar.localPosition = new Vector3(bg.rect.xMin, bg.rect.yMax) + _tabsOffset;
        }

        // ---- 同组页签：排在右边框外，与左侧原版页签栏同一起始高度；手机端无悬停，名称直接写在页签上 ----

        const float PagesY = 88f, PagesInset = 4f, PageW = 23f, PageGap = 1f, PageIcon = 15f, PageTextY = 27f, PageChar = 9f;
        const int PageFont = 7;
        static readonly Color MarkColor = UiKit.Hex("#ffd23a");

        static RectTransform _pages;
        static readonly List<(KingdomTabWindow page, GameObject mark)> _marks = new List<(KingdomTabWindow, GameObject)>();

        List<KingdomTabWindow> Pages() => All.FindAll(w => w.Owner == Owner && w.enabled());

        void BuildPages()
        {
            if (_pages != null) Object.DestroyImmediate(_pages.gameObject);
            _pages = null;
            _marks.Clear();
            List<KingdomTabWindow> pages = Pages();
            if (pages.Count < 2) return;
            float length = 0f;
            foreach (KingdomTabWindow w in pages) length = Mathf.Max(length, PageTextLength(LM.Get(w.id)));
            float height = PageTextY + length + 6f;
            _pages = UiKit.Box(_window.transform.Find("Background"), -PagesInset, PagesY, PageW, pages.Count * (height + PageGap), "vd_pages");
            _pages.anchorMin = _pages.anchorMax = Vector2.one;
            _pages.anchoredPosition = new Vector2(-PagesInset, -PagesY);
            float y = 0f;
            foreach (KingdomTabWindow w in pages)
            {
                KingdomTabWindow page = w;
                RectTransform tab = UiKit.Button(_pages, 0f, y, PageW, height, null, () =>
                {
                    if (page == _active) return;
                    Tooltip.hideTooltip();
                    page._open(Current);
                });
                tab.name = page.id + "_page";
                // 原版左侧页签贴图水平镜像
                RectTransform back = UiKit.Sliced(tab, page == this ? "ui/tab_button_vertical_selected" : "ui/tab_button_vertical", PageW, 0f, PageW, height);
                back.localScale = new Vector3(-1f, 1f, 1f);
                UiKit.Icon(tab, page._icon, (PageW - PageIcon) / 2f, 9f, PageIcon);
                PageText(tab, LM.Get(page.id), length);
                RectTransform dot = UiKit.Rect(tab, PageW - 9f, 3f, 6f, 6f, UiKit.Edge);
                UiKit.Rect(dot, 1f, 1f, 4f, 4f, MarkColor);
                _marks.Add((page, dot.gameObject));
                if (page.pageTip != null) tab.gameObject.AddComponent<HoverPointer>().show = () => page.pageTip(Current, tab.gameObject);
                y += height + PageGap;
            }
            RefreshPages();
        }

        // 中文逐字竖排，其余文字整体顺时针旋转 90°
        static bool Stacked(string pText)
        {
            foreach (char c in pText) if (c < 0x2E80) return false;
            return true;
        }

        static float PageTextLength(string pText) => Stacked(pText) ? pText.Length * PageChar : UiKit.Measure(pText, PageFont);

        static void PageText(RectTransform pTab, string pText, float pLength)
        {
            float top = PageTextY + (pLength - PageTextLength(pText)) / 2f;
            if (Stacked(pText))
            {
                for (int i = 0; i < pText.Length; i++)
                    UiKit.Text(pTab, pText[i].ToString(), 0f, top + i * PageChar, PageW, PageChar, PageFont, Color.white, TextAnchor.MiddleCenter);
                return;
            }
            RectTransform text = UiKit.Text(pTab, pText, 0f, 0f, pLength, 10f, PageFont, Color.white, TextAnchor.MiddleCenter);
            text.pivot = new Vector2(0.5f, 0.5f);
            text.anchoredPosition = new Vector2(PageW / 2f, -(PageTextY + pLength / 2f));
            text.localRotation = Quaternion.Euler(0f, 0f, -90f);
        }

        void RefreshPages()
        {
            int count = Pages().Count;
            if (_marks.Count != (count < 2 ? 0 : count))
            {
                BuildPages();
                return;
            }
            bool alive = Current != null && Current.isAlive();
            foreach ((KingdomTabWindow page, GameObject dot) in _marks)
            {
                bool on = alive && page.mark != null && page.mark(Current);
                if (dot.activeSelf != on) dot.SetActive(on);
            }
        }

        static void Place(Transform pPart, Vector3 pPos)
        {
            if (pPart == null) return;
            pPart.localPosition = pPos + (pPart.parent == _window.transform ? new Vector3(_shift, 0f) : Vector3.zero);
        }

        void BuildTabs()
        {
            Transform background = _window.transform.Find("Background");
            Transform old = background.Find(TabsName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            KingdomWindow kingdomTabs = KingdomTabs();
            if (kingdomTabs == null) return;
            EnsureButtons(kingdomTabs);
            RectTransform source = kingdomTabs.transform.Find("Background/Tabs") as RectTransform;
            if (source == null) return;

            // 先在未激活容器下实例化并移除原版页签组件，防止其在挂入窗口前初始化。
            var holder = new GameObject(TabsName + "_holder");
            holder.SetActive(false);
            GameObject go = Object.Instantiate(source.gameObject, holder.transform);
            go.name = TabsName;
            foreach (Component c in go.GetComponentsInChildren<Component>(true))
            {
                if (c is PlatformRemover) Object.DestroyImmediate(c);
            }
            foreach (Component c in go.GetComponentsInChildren<Component>(true))
            {
                if (c is WindowMetaTab || c is WindowMetaTabButtonsContainer || c is DragOrderElement || c is ScrollableButton || c is UnityEngine.EventSystems.EventTrigger) Object.DestroyImmediate(c);
            }
            foreach (Transform t in go.transform)
            {
                UnityEngine.UI.Button button = t.GetComponent<UnityEngine.UI.Button>();
                if (button == null) continue;
                bool self = t.name == Owner._button;
                t.GetComponent<Image>().sprite = SpriteTextureLoader.getSprite(self ? "ui/tab_button_vertical_selected" : "ui/tab_button_vertical");
                button.onClick = new UnityEngine.UI.Button.ButtonClickedEvent();
                if (self) continue;
                string tab = t.name;
                KingdomTabWindow other = All.Find(w => w._button == tab);
                if (other != null) button.onClick.AddListener(() => other.OpenLast(Current));
                else button.onClick.AddListener(() => OpenKingdomTab(tab));
            }

            RectTransform from = (RectTransform)source.parent;
            RectTransform to = (RectTransform)background;
            go.transform.SetParent(background, false);
            _tabsOffset = source.localPosition - new Vector3(from.rect.xMin, from.rect.yMax);
            _tabsBar = go.transform;
            go.transform.localPosition = new Vector3(to.rect.xMin, to.rect.yMax) + _tabsOffset;
            Object.Destroy(holder);
        }

        const string TabsName = WindowId + "_tabs";

        public static Kingdom Current;

        static void OpenKingdomTab(string pTab)
        {
            if (Current == null || !Current.isAlive()) return;
            SelectedMetas.selected_kingdom = Current;
            ScrollWindow.showWindow(KingdomWindowId);
            if (ScrollWindow._all_windows.TryGetValue(KingdomWindowId, out ScrollWindow kingdomWindow) && kingdomWindow != null)
                kingdomWindow.tabs.showTab(pTab);
        }

        // 窄屏适配：在左侧工具栏与屏幕右缘间等比缩放；因窗口自身坐标受原版滑入动画控制，横向偏移直接施加于其直接子节点。
        public void Fit()
        {
            Canvas canvas = _window.GetComponentInParent<Canvas>();
            Transform parent = _window.transform.parent;
            if (canvas == null || parent == null) return;
            var corners = new Vector3[4];
            ((RectTransform)canvas.transform).GetWorldCorners(corners);
            float left = parent.InverseTransformPoint(corners[0]).x;
            float right = parent.InverseTransformPoint(corners[2]).x;
            float height = parent.InverseTransformPoint(corners[2]).y - parent.InverseTransformPoint(corners[0]).y;
            // 工具栏带滑入动画，按其最终目标位置 mover.initPos 计算左边界。
            RectTransform toolbar = canvas.transform.Find("WindowToolbarContainer/WindowToolbar") as RectTransform;
            UiMover mover = toolbar != null && toolbar.gameObject.activeInHierarchy ? toolbar.GetComponent<UiMover>() : null;
            if (mover != null && mover.visible)
            {
                Vector3 edge = toolbar.parent.TransformPoint(mover.initPos + new Vector3(toolbar.rect.xMax * toolbar.localScale.x, 0f));
                left = Mathf.Max(left, parent.InverseTransformPoint(edge).x);
            }
            float side = _size.x / 2f;
            foreach (Transform c in _window.transform.Find("Background"))
            {
                if (!c.gameObject.activeSelf) continue;
                UnityEngine.Rect r = ((RectTransform)c).rect;
                side = Mathf.Max(side, -(c.localPosition.x + r.xMin), c.localPosition.x + r.xMax);
            }
            side += Margin;
            float s = Mathf.Min(1f, (right - left) / (2f * side), height / (_size.y + 2f * (TitleSpace + Margin)));
            float shift = Mathf.Max(0f, left - (-s * side)) / s;
            _window.transform.localScale = new Vector3(s, s, 1f);
            foreach (Transform c in _window.transform) c.localPosition += new Vector3(shift - _shift, 0f, 0f);
            _shift = shift;
        }
    }

    public class KingdomTabWindowTicker : MonoBehaviour
    {
        float _timer;

        void Update()
        {
            KingdomTabWindow.Animate();
            KingdomTabWindow.Frame();
            _timer -= Time.unscaledDeltaTime;
            if (_timer > 0f) return;
            _timer = 0.5f;
            KingdomTabWindow.Tick();
        }
    }
}
