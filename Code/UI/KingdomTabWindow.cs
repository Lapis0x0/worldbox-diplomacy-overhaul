using System;
using System.Collections.Generic;
using NeoModLoader.General;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace DiplomacyOverhaul
{
    // 从王国窗口左侧页签栏打开的页（议会、选举与任命、局势）：页签栏里的按钮、窗口外框、
    // 复制过来的页签栏、按屏幕缩放。几页共用一个窗口，各页的内容拼在自己的 root 下，
    // 在这几页之间切换只换显示哪个 root、改外框大小，不像换窗口那样滑出滑入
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
        // 系统关掉时页签栏里不显示这个窗口的按钮
        public Func<bool> enabled = () => true;
        // 按钮插在原版哪个页签前面（不设时按 pIndex 排），显示时藏起原版的哪个空位，让页签栏保持原来的长度
        public string before, spacer;

        // 共用的窗口，眼下显示的页，Fit 把窗口里各部件往右挪了多少
        static ScrollWindow _window;
        static KingdomTabWindow _active;
        static float _shift;

        public ScrollWindow window => _window;
        public RectTransform root;

        // pIndex：在页签栏里排第几个（概览是 0）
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

        // 热重载：旧版本建的窗口和按钮引用着旧代码，全部拆掉，用到时重建。
        // 共用的窗口拆掉后，各页的内容跟着没了，下次打开时都重新建
        public void Init()
        {
            DestroyWindow(id); // 以前每页各开一个窗口
            DestroyWindow(WindowId);
            _window = null;
            _active = null;
            _tabsBar = null;
            _t = 1f;
            foreach (KingdomTabWindow w in All) w.root = null;
            foreach (UnityEngine.UI.Button b in Resources.FindObjectsOfTypeAll<UnityEngine.UI.Button>())
            {
                if (b != null && b.name == _button) Object.DestroyImmediate(b.gameObject);
            }
            // 按钮平时在王国窗口显示概览页时加上，重开窗口可能直接停在别的页签，这里马上加回去
            KingdomWindow tabs = KingdomTabs();
            if (tabs != null) EnsureButtons(tabs);
        }

        static void DestroyWindow(string pId)
        {
            if (ScrollWindow._all_windows.TryGetValue(pId, out ScrollWindow old) && old != null)
            {
                // 开着的窗口直接拆掉会让原版的窗口切换卡住，先关掉
                if (old.gameObject.activeSelf) ScrollWindow.hideAllEvent(false);
                // 原版的窗口历史还记着旧窗口，拆掉后再切页签会在历史里碰到已销毁的窗口而报错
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

        // ---------- 王国窗口里的按钮 ----------

        public static void EnsureButtons(KingdomWindow pWindow)
        {
            foreach (KingdomTabWindow w in All) w.EnsureButton(pWindow);
        }

        // 照原版的页签复制一个，去掉页签组件：别的页签在窗口里换内容，这里点了打开单独的窗口
        void EnsureButton(KingdomWindow pWindow)
        {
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
                tip.textOnClick = id;
                tip.textOnClickDescription = id + "_description";
                tip.text_description_2 = "";
            }
            UnityEngine.UI.Button button = go.GetComponent<UnityEngine.UI.Button>();
            button.onClick = new UnityEngine.UI.Button.ButtonClickedEvent();
            button.onClick.AddListener(() => _open(SelectedMetas.selected_kingdom));
            SetButtonActive(tabs, go, enabled());
        }

        void SetButtonActive(Transform pTabs, GameObject pButton, bool pActive)
        {
            pButton.SetActive(pActive);
            if (spacer != null) pTabs.Find(spacer)?.gameObject.SetActive(!pActive);
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)pTabs);
        }

        // 开关改了：按钮马上跟着显示或隐藏，关掉时窗口开着就关上
        public void Refresh()
        {
            KingdomWindow tabs = KingdomTabs();
            if (tabs != null) EnsureButton(tabs);
            if (!enabled() && IsOpen) ScrollWindow.hideAllEvent(false);
        }

        // ---------- 窗口 ----------

        // 第一次打开这一页时建它的 root（共用的窗口没有就先建）；返回 true 表示刚建好，内容要重新拼
        public bool Create()
        {
            if (root != null) return false;
            EnsureWindow();
            var go = new GameObject(id + "_root", typeof(RectTransform));
            go.SetActive(false);
            root = go.GetComponent<RectTransform>();
            root.SetParent(_window.transform.Find("Background"), false);
            // 贴着外框顶边：换页时外框变大小，内容跟着标题走，不和标题叠在一起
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

        internal static void Tick() => _active?._tick?.Invoke();

        // 关闭按钮离顶边、右边的距离和王国窗口一样
        static readonly Vector2 CloseInset = new Vector2(15.8f, 7.5f);

        // 窗口已经开着（显示别的页或别的王国）就在窗口里换，没开才照原版打开窗口
        public void Show(Kingdom pKingdom)
        {
            bool open = _window.gameObject.activeSelf && ScrollWindow.isCurrentWindow(WindowId);
            Select(open && _active != this);
            BuildTabs();
            LM.AddToCurrentLocale(id + "_window_title", pKingdom.data.name);
            _window.titleText.GetComponent<LocalizedText>().setKeyAndUpdate(id + "_window_title");
            if (!open) ScrollWindow.showWindow(WindowId);
            Fit();
        }

        // 在窗口里换页时外框缓缓变到新的大小，新一页的内容同时淡入
        const float SwitchTime = 0.18f;
        // 外框眼下的大小，换页动画的起点和进度（1 是不在动）
        static Vector2 _size, _from;
        static float _t = 1f;
        static CanvasGroup _fade;
        // 复制的页签栏和它离外框左上角的距离，外框变大小时跟着摆
        static Transform _tabsBar;
        static Vector3 _tabsOffset;

        // 只显示这一页的内容；pAnimate 时外框从眼下的大小动到这一页的大小，否则直接摆好
        void Select(bool pAnimate)
        {
            _active = this;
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
            // 缩放跟着外框的大小一起变，不在换页那一下跳
            _active.Fit();
        }

        // 外框、关闭按钮、标题、页签栏按这个大小摆
        static void Layout(Vector2 pSize)
        {
            _size = pSize;
            RectTransform bg = (RectTransform)_window.transform.Find("Background");
            bg.sizeDelta = pSize;
            Place(_window.transform.Find("CloseBackground"), new Vector3(pSize.x / 2f - CloseInset.x, pSize.y / 2f - CloseInset.y));
            Place(_window.titleText.transform, new Vector3(0f, pSize.y / 2f - 2f));
            if (_tabsBar != null) _tabsBar.localPosition = new Vector3(bg.rect.xMin, bg.rect.yMax) + _tabsOffset;
        }

        // Fit 挪过窗口的直接子节点，摆的时候把挪过的量加回去
        static void Place(Transform pPart, Vector3 pPos)
        {
            if (pPart == null) return;
            pPart.localPosition = pPos + (pPart.parent == _window.transform ? new Vector3(_shift, 0f) : Vector3.zero);
        }

        // 左侧页签栏：照王国窗口的页签栏复制一份，自己那格选中，点别的格回到王国窗口的那一页或换到别的页。
        // 每次打开、换页都重新复制，跟着王国窗口当前显示哪些页签
        void BuildTabs()
        {
            Transform background = _window.transform.Find("Background");
            Transform old = background.Find(TabsName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            KingdomWindow kingdomTabs = KingdomTabs();
            if (kingdomTabs == null) return;
            // 热重载后王国窗口还没重新打开过，按钮还没加回去
            EnsureButtons(kingdomTabs);
            RectTransform source = kingdomTabs.transform.Find("Background/Tabs") as RectTransform;
            if (source == null) return;

            // 先复制到一个没激活的节点下，原版页签组件不会初始化，拆掉后再挂到窗口上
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
                bool self = t.name == _button;
                t.GetComponent<Image>().sprite = SpriteTextureLoader.getSprite(self ? "ui/tab_button_vertical_selected" : "ui/tab_button_vertical");
                button.onClick = new UnityEngine.UI.Button.ButtonClickedEvent();
                if (self) continue;
                string tab = t.name;
                KingdomTabWindow other = All.Find(w => w._button == tab);
                if (other != null) button.onClick.AddListener(() => other._open(Current));
                else button.onClick.AddListener(() => OpenKingdomTab(tab));
            }

            // 和王国窗口里一样，贴着窗口左上角
            RectTransform from = (RectTransform)source.parent;
            RectTransform to = (RectTransform)background;
            go.transform.SetParent(background, false);
            _tabsOffset = source.localPosition - new Vector3(from.rect.xMin, from.rect.yMax);
            _tabsBar = go.transform;
            go.transform.localPosition = new Vector3(to.rect.xMin, to.rect.yMax) + _tabsOffset;
            Object.Destroy(holder);
        }

        const string TabsName = WindowId + "_tabs";

        // 窗口当前显示的王国
        public static Kingdom Current;

        static void OpenKingdomTab(string pTab)
        {
            if (Current == null || !Current.isAlive()) return;
            SelectedMetas.selected_kingdom = Current;
            ScrollWindow.showWindow(KingdomWindowId);
            if (ScrollWindow._all_windows.TryGetValue(KingdomWindowId, out ScrollWindow kingdomWindow) && kingdomWindow != null)
                kingdomWindow.tabs.showTab(pTab);
        }

        // 窗口比原版的宽，屏幕窄时放不下：在左边原版工具栏和屏幕右边之间，整体缩小到能完整显示（连同左侧页签栏），
        // 还挤的话往右挪。窗口自身的位置归原版的滑入动画管，挪的是窗口里的各个部件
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
            // 工具栏随窗口打开从屏幕外滑进来，按它滑到的位置算，不看动画走到哪了
            RectTransform toolbar = canvas.transform.Find("WindowToolbarContainer/WindowToolbar") as RectTransform;
            UiMover mover = toolbar != null && toolbar.gameObject.activeInHierarchy ? toolbar.GetComponent<UiMover>() : null;
            if (mover != null && mover.visible)
            {
                Vector3 edge = toolbar.parent.TransformPoint(mover.initPos + new Vector3(toolbar.rect.xMax * toolbar.localScale.x, 0f));
                left = Mathf.Max(left, parent.InverseTransformPoint(edge).x);
            }
            // 窗口居中，按伸得最远的一边算（页签栏伸在背景左边外面）。按外框眼下的大小算，换页动画里跟着变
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

    // 每半秒检查一次内容有没有变化
    public class KingdomTabWindowTicker : MonoBehaviour
    {
        float _timer;

        void Update()
        {
            KingdomTabWindow.Animate();
            _timer -= Time.unscaledDeltaTime;
            if (_timer > 0f) return;
            _timer = 0.5f;
            KingdomTabWindow.Tick();
        }
    }
}
