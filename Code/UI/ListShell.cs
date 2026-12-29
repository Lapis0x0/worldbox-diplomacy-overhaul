using System;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace DiplomacyOverhaul
{
    // 以原版列表窗口预制件搭建的自定义列表窗口；条目由使用方填充
    public class ListShell : MonoBehaviour
    {
        public SortingTab sorting;
        public Transform list;
        public GameObject noItems, template, wrapper;
        public Text counter;
        public float height;
        public Action fill;

        void OnEnable() => fill?.Invoke();

        public class Setup
        {
            public string prefab, id, title, icon, art, all, empty;
            public Action<GameObject> template;
            public Action fill;
            // 窗口激活前调用，可在此添加排序按钮；未添加时移除排序栏
            public Action<ListShell> created;
        }

        public static void Create(Setup pSetup)
        {
            ScrollWindow prefab = Resources.Load<ScrollWindow>(pSetup.prefab);
            var holder = new GameObject("vd_holder");
            holder.SetActive(false);
            try
            {
                ScrollWindow w = Object.Instantiate(prefab, holder.transform);
                ListWindow list = w.GetComponent<ListWindow>();

                if (list._tab_favorite != null) DestroyImmediate(list._tab_favorite.gameObject);
                if (list._tab_dead != null) DestroyImmediate(list._tab_dead.gameObject);
                WindowMetaTabButtonsContainer tabs = list._tabs_container;
                Kill(tabs.transform.Find("Statistics"));
                Kill(w.transform.Find("Tabs Right"));
                Transform content = list._content_list;
                Kill(content.Find("title_favorites"));
                Kill(content.Find("title_dead"));
                Transform scrolled = content.parent;
                Kill(scrolled.Find("content_statistics"));
                Kill(scrolled.Find("window_content_total_breakdown_rows"));

                Sprite icon = SpriteTextureLoader.getSprite(pSetup.icon);
                list._art.sprite = SpriteTextureLoader.getSprite(pSetup.art);
                list._tab_list_icon.sprite = list._title_icon_left.sprite = list._title_icon_right.sprite = icon;
                list._no_items_icon_left.sprite = list._no_items_icon_right.sprite = icon;
                list._no_items_description.setKeyAndUpdate(pSetup.empty);
                content.Find("title_list/title_tab")?.GetComponent<LocalizedText>()?.setKeyAndUpdate(pSetup.all);
                w.titleText.GetComponent<LocalizedText>()?.setKeyAndUpdate(pSetup.title);
                WindowMetaTab tab = list._tab_list;
                tab.GetComponent<TipButton>().textOnClick = pSetup.all;
                tab.tab_action.AddListener(_ => tabs.showTab(tab));

                ListShell shell = w.gameObject.AddComponent<ListShell>();
                shell.sorting = list._sorting_tab;
                shell.list = list._list_transform;
                shell.noItems = list._no_items;
                shell.counter = list._title_counter;
                var store = new GameObject("vd_templates");
                store.transform.SetParent(w.transform, false);
                store.SetActive(false);
                shell.template = Instantiate(list._list_element_prefab, store.transform);
                pSetup.template(shell.template);
                shell.height = shell.template.GetComponent<RectTransform>().sizeDelta.y;
                shell.wrapper = Resources.Load<GameObject>("ui/list_element_empty");
                shell.fill = pSetup.fill;

                // 移除原版 ListWindow 组件，避免其在 OnEnable 时按原版数据自动填充列表。
                DestroyImmediate(list);
                pSetup.created(shell);
                bool sortable = shell.sorting._buttons.Count > 0;
                if (!sortable) Kill(shell.sorting.transform.parent);

                w.name = pSetup.id;
                w.screen_id = pSetup.id;
                w.transform.SetParent(CanvasMain.instance.transformWindows, false);
                ScrollWindow._all_windows[pSetup.id] = w;
                w.create();
                if (sortable) shell.sorting.enableFirstIfNone();
            }
            finally
            {
                Object.Destroy(holder);
            }
        }

        public GameObject NewRow(out GameObject pWrapper)
        {
            pWrapper = Instantiate(wrapper, list);
            LayoutElement layout = pWrapper.GetComponent<LayoutElement>();
            if (layout != null) layout.minHeight = height;
            GameObject row = Instantiate(template, pWrapper.transform);
            row.transform.localPosition = Vector3.zero;
            return row;
        }

        // 当前排序按钮是否为反序
        public bool Reversed
        {
            get
            {
                SortButton current = sorting.getCurrentButton();
                return current != null && current.getState() == SortButtonState.Down;
            }
        }

        static void Kill(Transform pNode)
        {
            if (pNode != null) DestroyImmediate(pNode.gameObject);
        }

        // 复制原版列表按钮；先在未激活容器下实例化并修改属性，避免挂入父节点前以原属性触发初始化。
        public static void CloneButton(PowerButton pSource, int pAt, string pId, string pIcon, string pTip, string pTitle, string pDescription)
        {
            var holder = new GameObject("vd_holder");
            holder.SetActive(false);
            GameObject button = Instantiate(pSource.gameObject, holder.transform);
            button.name = pId;
            PowerButton power = button.GetComponent<PowerButton>();
            power.open_window_id = pId;
            if (power.icon != null) power.icon.sprite = SpriteTextureLoader.getSprite(pIcon);
            TipButton tip = button.GetComponent<TipButton>();
            if (tip != null)
            {
                tip.type = pTip;
                tip.textOnClick = pTitle;
                tip.textOnClickDescription = pDescription;
            }
            button.transform.SetParent(pSource.transform.parent, false);
            button.transform.SetSiblingIndex(pAt);
            Object.Destroy(holder);
        }

        // 列表按钮的悬停面板：显示当前数量
        public static void ShowButtonTip(global::Tooltip pTooltip, string pType, TooltipData pData, string pIcon, int pCount)
        {
            AssetManager.tooltips.showNormal(pTooltip, pType, pData);
            Transform total = pTooltip.transform.FindRecursive("i_total");
            if (total != null && total.GetComponent<StatsIcon>() is StatsIcon icon)
            {
                icon.enable_animation = false;
                icon.setValue(pCount);
                icon.getIcon().sprite = SpriteTextureLoader.getSprite(pIcon);
            }
            pTooltip.transform.FindRecursive("i_destroyed")?.gameObject.SetActive(false);
        }

        // 移除热重载前的同名按钮；Destroy 延至帧末执行，先移出父节点，避免旧按钮占位影响插入位置
        public static void RemoveButtons(Transform pTab, params string[] pNames)
        {
            for (int i = pTab.childCount - 1; i >= 0; i--)
            {
                GameObject child = pTab.GetChild(i).gameObject;
                if (Array.IndexOf(pNames, child.name) < 0) continue;
                PowerButton old = child.GetComponent<PowerButton>();
                if (old != null)
                {
                    PowerButton.power_buttons.Remove(old);
                    PowerButton.toggle_buttons.Remove(old);
                }
                child.SetActive(false);
                child.transform.SetParent(null, false);
                Object.Destroy(child);
            }
        }
    }

    // 原版按 ID 在 windows/ 查找预制件，自定义窗口需在 checkWindowExist 时按需创建。
    [HarmonyPatch(typeof(ScrollWindow), nameof(ScrollWindow.checkWindowExist))]
    static class Patch_ListWindows
    {
        static Action Creator(string pId)
        {
            switch (pId)
            {
                case BlocListWindow.WindowId: return BlocListWindow.Create;
                case BlocWindow.WindowId: return BlocWindow.Create;
                case SituationListWindow.WindowId: return SituationListWindow.Create;
                default: return null;
            }
        }

        static bool Prefix(string pWindowID, ref bool __result)
        {
            Action create = Creator(pWindowID);
            if (create == null || ScrollWindow._all_windows.ContainsKey(pWindowID) || !Safety.On(Sys.Interface)) return true;
            try
            {
                create();
                __result = true;
                return false;
            }
            catch (Exception e)
            {
                Safety.Fail(Sys.Interface, "窗口创建 " + pWindowID, e);
                return true;
            }
        }
    }
}
