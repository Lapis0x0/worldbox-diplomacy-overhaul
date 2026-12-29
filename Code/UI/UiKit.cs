using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace DiplomacyOverhaul
{
    // 按内容键重建的区域。pScope 不变时各滚动列表按节点名保留位置，改变时回到顶部
    public class UiSection
    {
        public readonly RectTransform root;
        string _key;
        long _scope = -1;

        public UiSection(RectTransform pRoot) => root = pRoot;

        public bool Built => _key != null;

        public void Reset() => _key = null;

        public bool Rebuild(string pKey, long pScope, Action pBuild)
        {
            if (_key == pKey) return false;
            var scrolls = new Dictionary<string, float>();
            if (_scope == pScope)
            {
                foreach (ScrollRect sr in root.GetComponentsInChildren<ScrollRect>()) scrolls[sr.name] = sr.content.anchoredPosition.y;
            }
            UiKit.Clear(root);
            _key = pKey;
            _scope = pScope;
            pBuild();
            foreach (ScrollRect sr in root.GetComponentsInChildren<ScrollRect>())
            {
                if (!scrolls.TryGetValue(sr.name, out float y)) continue;
                float max = Mathf.Max(0f, sr.content.rect.height - ((RectTransform)sr.transform).rect.height);
                sr.content.anchoredPosition = new Vector2(sr.content.anchoredPosition.x, Mathf.Clamp(y, 0f, max));
            }
            return true;
        }

        public static implicit operator RectTransform(UiSection pSection) => pSection.root;
    }

    // UGUI 辅助工具：所有坐标均以父节点左上角为原点、y 轴向下。
    public static class UiKit
    {
        public static readonly Color Ink = Hex("#f4f1e8");
        public static readonly Color Muted = Hex("#cfc8b4");
        public static readonly Color Gold = Hex("#ffb52e");
        public static readonly Color HeaderGold = Hex("#ffa827");
        public static readonly Color Line = Hex("#5d6253");
        public static readonly Color Edge = Hex("#1a1a18");
        public const string Slot = "ui/special/windowInnerSlicedRound";

        public static Color Hex(string pHex)
        {
            ColorUtility.TryParseHtmlString(pHex, out Color c);
            return c;
        }

        public static string Tag(Color pColor) => "#" + ColorUtility.ToHtmlStringRGB(pColor);

        // 沿用原版建窗流程而非 NML WindowCreator：后者建完会调用收起并清空当前窗口记录，导致已打开窗口无法切换。
        public static ScrollWindow CreateEmptyWindow(string pId, string pTitleKey)
        {
            if (ScrollWindow._all_windows.TryGetValue(pId, out ScrollWindow existing) && existing != null) return existing;
            ScrollWindow window = UnityEngine.Object.Instantiate(Resources.Load<ScrollWindow>("windows/empty"), CanvasMain.instance.transformWindows);
            window.screen_id = pId;
            window.name = pId;
            LocalizedText title = window.titleText.GetComponent<LocalizedText>();
            title.key = pTitleKey;
            if (!title.autoField) LocalizedTextManager.addTextField(title);
            ScrollWindow._all_windows[pId] = window;
            // 原版返回按钮按窗口 ID 索引 window_library。
            if (!AssetManager.window_library.dict.ContainsKey(pId))
                AssetManager.window_library.add(new WindowAsset { id = pId, icon_path = "iconAye" });
            window.create();
            window.gameObject.SetActive(false);
            return window;
        }

        // 销毁在帧末生效，先停用以免本帧内仍被查找到
        public static void Clear(Transform pParent)
        {
            for (int i = pParent.childCount - 1; i >= 0; i--)
            {
                GameObject child = pParent.GetChild(i).gameObject;
                child.SetActive(false);
                UnityEngine.Object.Destroy(child);
            }
        }

        public static void DestroyWindow(string pId)
        {
            if (ScrollWindow._all_windows.TryGetValue(pId, out ScrollWindow old) && old != null)
            {
                // 销毁旧窗口前须先关闭并清理 WindowHistory，否则原版切窗状态机卡死或遍历已销毁窗口报错。
                if (old.gameObject.activeSelf) ScrollWindow.hideAllEvent(false);
                WindowHistory.list.RemoveAll(h => h.window == old || h.window == null);
                UnityEngine.Object.Destroy(old.gameObject);
            }
            ScrollWindow._all_windows.Remove(pId);
            if (AssetManager.window_library.dict.TryGetValue(pId, out WindowAsset asset))
            {
                AssetManager.window_library.dict.Remove(pId);
                AssetManager.window_library.list.Remove(asset);
            }
        }

        // 在原版窗口中加装页签：复制 pTemplate 按钮，名称与悬停说明取 pName 对应的语言键，点击后切换内容并调用 pShown
        public static void AddMetaTab(Component pWindow, WindowMetaTabButtonsContainer pContainer, Transform pTemplate, string pName,
            string pIcon, int pIndex, List<Transform> pElements, Action pShown, bool pActive = true)
        {
            Transform tabs = pTemplate.parent;
            GameObject button = UnityEngine.Object.Instantiate(pTemplate.gameObject, tabs);
            button.name = pName;
            foreach (Component c in button.GetComponents<Component>())
                if (c is DragOrderElement || c is UnityEngine.EventSystems.EventTrigger) UnityEngine.Object.DestroyImmediate(c);
            button.transform.SetSiblingIndex(pIndex);
            Image icon = button.transform.Find("Icon")?.GetComponent<Image>();
            if (icon != null) icon.sprite = SpriteTextureLoader.getSprite(pIcon);
            TipButton tip = button.GetComponent<TipButton>();
            if (tip != null)
            {
                tip.textOnClick = pName;
                tip.textOnClickDescription = pName + "_description";
                tip.text_description_2 = "";
            }
            WindowMetaTab tab = button.GetComponent<WindowMetaTab>();
            tab.tab_elements = pElements;
            Transform header = pWindow.transform.Find("Background/Scroll View/Viewport/Header/header_top");
            if (header != null) pElements.Insert(0, header);
            tab.tab_action = new WindowMetaTabEvent();
            tab.tab_action.AddListener(t =>
            {
                pContainer.showTab(t);
                pShown();
            });
            AccessTools.Field(typeof(WindowMetaTab), "container").SetValue(tab, pContainer);
            EditTabs(pContainer, l => { if (!l.Contains(tab)) l.Add(tab); });
            button.SetActive(pActive);
            RefillTabs(pContainer);
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)tabs);
        }

        public static bool RemoveMetaTab(WindowMetaTabButtonsContainer pContainer, Transform pTabs, string pName)
        {
            Transform old = pTabs?.Find(pName);
            if (old == null) return false;
            WindowMetaTab tab = old.GetComponent<WindowMetaTab>();
            if (tab != null && pContainer != null)
            {
                EditTabs(pContainer, l => l.Remove(tab));
                if (pContainer.isActiveTab(tab)) pContainer.showTab("Info");
            }
            UnityEngine.Object.DestroyImmediate(old.gameObject);
            return true;
        }

        public static void RefillTabs(WindowMetaTabButtonsContainer pContainer) =>
            AccessTools.Method(typeof(WindowMetaTabButtonsContainer), "refillTabsWithContent")?.Invoke(pContainer, null);

        // 替换新列表：原版切换页签时可能正遍历 _tabs，直接修改会触发集合修改异常。
        static void EditTabs(WindowMetaTabButtonsContainer pContainer, Action<List<WindowMetaTab>> pEdit)
        {
            var field = AccessTools.Field(typeof(WindowMetaTabButtonsContainer), "_tabs");
            if (!(field.GetValue(pContainer) is List<WindowMetaTab> old)) return;
            var copy = new List<WindowMetaTab>(old);
            pEdit(copy);
            field.SetValue(pContainer, copy);
        }

        public static RectTransform Box(Transform pParent, float pX, float pY, float pW, float pH, string pName = "box")
        {
            var go = new GameObject(pName, typeof(RectTransform));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(pParent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(pX, -pY);
            rt.sizeDelta = new Vector2(pW, pH);
            return rt;
        }

        public static RectTransform Sliced(Transform pParent, string pSprite, float pX, float pY, float pW, float pH)
        {
            RectTransform rt = Box(pParent, pX, pY, pW, pH, "slot");
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = SpriteTextureLoader.getSprite(pSprite);
            img.type = Image.Type.Sliced;
            img.raycastTarget = false;
            return rt;
        }

        public static RectTransform Rect(Transform pParent, float pX, float pY, float pW, float pH, Color pColor)
        {
            RectTransform rt = Box(pParent, pX, pY, pW, pH, "rect");
            Image img = rt.gameObject.AddComponent<Image>();
            img.color = pColor;
            img.raycastTarget = false;
            return rt;
        }

        public static RectTransform Swatch(Transform pParent, float pX, float pY, float pSize, Color pColor, float pAlpha)
        {
            RectTransform rt = Rect(pParent, pX, pY, pSize, pSize, new Color(pColor.r, pColor.g, pColor.b, pAlpha));
            var outline = rt.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(Edge.r, Edge.g, Edge.b, pAlpha);
            outline.effectDistance = new Vector2(0.5f, -0.5f);
            return rt;
        }

        public static RectTransform Icon(Transform pParent, string pSprite, float pX, float pY, float pSize) =>
            Picture(pParent, SpriteTextureLoader.getSprite(pSprite), pX, pY, pSize, pSize);

        public static RectTransform Picture(Transform pParent, Sprite pSprite, float pX, float pY, float pW, float pH)
        {
            RectTransform rt = Box(pParent, pX, pY, pW, pH, "icon");
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = pSprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return rt;
        }

        public static RectTransform Avatar(Transform pParent, Actor pActor, float pX, float pY, float pSize)
        {
            RectTransform frame = Rect(pParent, pX, pY, pSize, pSize, Hex("#2c2f29"));
            var outline = frame.gameObject.AddComponent<Outline>();
            outline.effectColor = Edge;
            outline.effectDistance = new Vector2(0.8f, -0.8f);
            Sprite sprite = AvatarSprite(pActor);
            if (sprite != null) Picture(frame, sprite, pSize * 0.1f, pSize * 0.1f, pSize * 0.8f, pSize * 0.8f);
            if (pActor != null && pActor.isAlive())
            {
                Image bg = frame.GetComponent<Image>();
                bg.raycastTarget = true;
                var button = frame.gameObject.AddComponent<UnityEngine.UI.Button>();
                button.targetGraphic = bg;
                button.onClick.AddListener(() => { if (pActor.isAlive()) ActionLibrary.openUnitWindow(pActor); });
            }
            return frame;
        }

        static Sprite AvatarSprite(Actor pActor)
        {
            if (pActor == null || !pActor.isAlive()) return null;
            try
            {
                var data = new ActorAvatarData();
                data.setData(pActor);
                AnimationContainerUnit cont = DynamicActorSpriteCreatorUI.getContainerForUI(pActor);
                return data.getColoredSprite(cont.walking.frames[0], cont);
            }
            catch (Exception)
            {
                return null;
            }
        }

        public static RectTransform ClanBanner(Transform pParent, Clan pClan, float pX, float pY, float pW, float pH)
        {
            RectTransform rt = Box(pParent, pX, pY, pW, pH, "banner");
            if (pClan == null) return rt;
            ColorAsset color = pClan.getColor();
            Picture(rt, pClan.getBackgroundSprite(), 0f, 0f, pW, pH).GetComponent<Image>().color = color.getColorMainSecond();
            Picture(rt, pClan.getIconSprite(), 0f, 0f, pW, pH).GetComponent<Image>().color = color.getColorBanner();
            return rt;
        }

        public static Color ClanColor(Clan pClan) => pClan != null ? pClan.getColor().getColorMain() : Muted;

        public static Color ClanText(Clan pClan)
        {
            Color c = ClanColor(pClan);
            float luma = 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;
            return luma < 0.45f ? Color.Lerp(c, Color.white, (0.45f - luma) / 0.45f * 0.7f) : c;
        }

        public static RectTransform Frame(RectTransform pTarget, float pInset)
        {
            RectTransform rt = Sliced(pTarget, "ui/special/buttonSelected", 0f, 0f, 0f, 0f);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(pInset, pInset);
            rt.offsetMax = new Vector2(-pInset, -pInset);
            rt.GetComponent<Image>().fillCenter = false;
            return rt;
        }

        public static RectTransform Button(Transform pParent, float pX, float pY, float pW, float pH, string pSprite, Action pClick)
        {
            RectTransform rt = Box(pParent, pX, pY, pW, pH, "button");
            Image img = rt.gameObject.AddComponent<Image>();
            if (pSprite != null)
            {
                img.sprite = SpriteTextureLoader.getSprite(pSprite);
                img.type = Image.Type.Sliced;
            }
            else img.color = new Color(0f, 0f, 0f, 0f);
            var button = rt.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = img;
            button.onClick.AddListener(() => pClick());
            return rt;
        }

        public static RectTransform Text(Transform pParent, string pText, float pX, float pY, float pW, float pH, int pSize, Color pColor, TextAnchor pAlign, bool pBold = false, float pShadow = 0.6f)
        {
            RectTransform rt = Box(pParent, pX, pY, pW, pH, "text");
            UnityEngine.UI.Text t = rt.gameObject.AddComponent<UnityEngine.UI.Text>();
            t.font = LocalizedTextManager.current_font;
            t.fontSize = pSize;
            if (pBold) t.fontStyle = FontStyle.Bold;
            t.color = pColor;
            t.alignment = pAlign;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.text = pText;
            var shadow = rt.gameObject.AddComponent<Shadow>();
            shadow.effectColor = Hex("#151515");
            shadow.effectDistance = new Vector2(pShadow, -pShadow);
            return rt;
        }

        public static float Measure(string pText, int pSize, bool pBold = false)
        {
            Font font = LocalizedTextManager.current_font;
            FontStyle style = pBold ? FontStyle.Bold : FontStyle.Normal;
            font.RequestCharactersInTexture(pText, pSize, style);
            float w = 0f;
            foreach (char c in pText)
            {
                if (font.GetCharacterInfo(c, out CharacterInfo info, pSize, style)) w += info.advance;
                else w += pSize;
            }
            return w;
        }

        public static string Fit(string pText, int pSize, float pWidth, bool pBold = false)
        {
            if (Measure(pText, pSize, pBold) <= pWidth) return pText;
            for (int n = pText.Length - 1; n > 0; n--)
            {
                string s = pText.Substring(0, n) + "…";
                if (Measure(s, pSize, pBold) <= pWidth) return s;
            }
            return "…";
        }

        public static void Header(Transform pParent, float pX, float pY, float pW, string pText, string pIcon)
        {
            RectTransform bar = Sliced(pParent, "ui/special/background_tab_content", pX, pY, pW, 20f);
            Icon(bar, pIcon, 6f, 3f, 14f);
            Icon(bar, pIcon, pW - 20f, 3f, 14f);
            Text(bar, pText, 0f, 0f, pW, 18f, 9, HeaderGold, TextAnchor.MiddleCenter);
        }

        public static RectTransform Scroll(Transform pParent, string pName, float pX, float pY, float pW, float pH, float pContentH)
        {
            RectTransform view = Box(pParent, pX, pY, pW, pH, pName);
            view.gameObject.AddComponent<RectMask2D>();
            Image hit = view.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            RectTransform content = Box(view, 0f, 0f, pW, Mathf.Max(pH, pContentH), "content");
            var scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = pContentH > pH;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 8f;
            return content;
        }

        public static System.Collections.Generic.List<Vector3> SeatLayout(int pCount, float pW, float pH, out float pSize) =>
            SeatLayout(pCount, pW, pH, 0f, out pSize, out _);

        public struct Ring
        {
            public float cx, cy, rIn, rOut;
        }

        public static System.Collections.Generic.List<Vector3> SeatLayout(int pCount, float pW, float pH, float pReserve, out float pSize, out Ring pRing) =>
            SeatLayout(new[] { pCount }, pW, pH, pReserve, out pSize, out pRing, out _);

        // 分段半圆席位排布：按 pSegments 从左至右切分扇区，相邻段间各留半格使边界落于席位间隙；pBounds 为各段边界弧度（π 在左），返回点按从左至右、同角由内向外排序。
        public static System.Collections.Generic.List<Vector3> SeatLayout(int[] pSegments, float pW, float pH, float pReserve, out float pSize, out Ring pRing, out float[] pBounds)
        {
            var result = new System.Collections.Generic.List<Vector3>();
            int count = 0;
            foreach (int n in pSegments) count += Mathf.Max(0, n);
            pSize = 6f;
            pRing = default;
            pBounds = new float[pSegments.Length + 1];
            if (count <= 0) return result;
            float rFull = pW / 2f - 4f, rIn = rFull * 0.465f;
            float cx = pW / 2f, cy = pH - 3f, rOut = Mathf.Clamp(Mathf.Sqrt(rIn * rIn + 400f * 2f / Mathf.PI * count), rIn + 12f, rFull - pReserve);
            pRing = new Ring { cx = cx, cy = cy, rIn = rIn, rOut = rOut };
            float[] bestRadii = null;
            float bestScore = float.MaxValue;
            for (int rows = 1; rows <= 16; rows++)
            {
                var radii = new float[rows];
                float sum = 0f;
                for (int i = 0; i < rows; i++)
                {
                    radii[i] = rows == 1 ? rOut - 5f : rIn + (rOut - rIn) * i / (rows - 1);
                    sum += radii[i];
                }
                float along = Mathf.PI * sum / count;
                float radial = rows == 1 ? rOut - rIn : (rOut - rIn) / (rows - 1);
                float score = Mathf.Abs(Mathf.Log(radial / along));
                if (score < bestScore)
                {
                    bestScore = score;
                    bestRadii = radii;
                    pSize = Mathf.Clamp(Mathf.Min(along, radial) * 0.74f, 3.5f, 9f);
                }
            }
            int before = 0;
            for (int si = 0; si < pSegments.Length; si++)
            {
                int n = Mathf.Max(0, pSegments[si]);
                float u1 = si == 0 ? 0f : (before - 0.5f) / Mathf.Max(1, count - 1);
                before += n;
                float u2 = si == pSegments.Length - 1 ? 1f : (before - 0.5f) / Mathf.Max(1, count - 1);
                u1 = Mathf.Clamp01(u1);
                u2 = Mathf.Clamp01(u2);
                pBounds[si] = Mathf.PI * (1f - u1);
                pBounds[si + 1] = Mathf.PI * (1f - u2);
                if (n == 0) continue;
                int[] counts = RowCounts(n, bestRadii);
                var pos = new System.Collections.Generic.List<(float t, float r, Vector3 p)>();
                for (int ri = 0; ri < bestRadii.Length; ri++)
                {
                    int k = counts[ri];
                    if (k == 0) continue;
                    float r = bestRadii[ri];
                    float padL = u1 > 0f ? 0.5f : 0f, padR = u2 < 1f ? 0.5f : 0f;
                    float steps = k - 1 + padL + padR;
                    for (int j = 0; j < k; j++)
                    {
                        float u = steps <= 0f ? (u1 + u2) / 2f : u1 + (u2 - u1) * (j + padL) / steps;
                        float t = Mathf.PI * (1f - u);
                        pos.Add((t, r, new Vector3(cx + r * Mathf.Cos(t), cy - r * Mathf.Sin(t))));
                    }
                }
                pos.Sort((a, b) => a.t != b.t ? b.t.CompareTo(a.t) : a.r.CompareTo(b.r));
                foreach (var p in pos) result.Add(p.p);
            }
            return result;
        }

        static int[] RowCounts(int pCount, float[] pRadii)
        {
            float total = 0f;
            foreach (float r in pRadii) total += r;
            var counts = new int[pRadii.Length];
            var rest = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<float, int>>();
            int left = pCount;
            for (int i = 0; i < pRadii.Length; i++)
            {
                float raw = pCount * pRadii[i] / total;
                counts[i] = Mathf.FloorToInt(raw);
                left -= counts[i];
                rest.Add(new System.Collections.Generic.KeyValuePair<float, int>(raw - counts[i], i));
            }
            rest.Sort((a, b) => b.Key.CompareTo(a.Key));
            for (int i = 0; i < rest.Count && left > 0; i++, left--) counts[rest[i].Value]++;
            return counts;
        }
    }
}
