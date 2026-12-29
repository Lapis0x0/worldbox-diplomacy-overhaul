using System;
using System.Collections.Generic;
using HarmonyLib;
using NeoModLoader.General;
using UnityEngine;
using UnityEngine.UI;

namespace DiplomacyOverhaul
{
    // 不注册进 MetaTypeLibrary（避免牵连原版窗口/列表/历史），仅在选取当前地图视图时替换，并借用氏族 map_mode 复写名牌。
    public static class BlocMapView
    {
        public const string PowerId = "vd_bloc_layer";
        const string OptionId = "vd_map_bloc_layer";
        const string SpaceName = "_space_vd_bloc";

        static MetaTypeAsset _asset;

        internal static bool Active => _asset != null && Settings.ParliamentEnabled && PlayerConfig.dict.TryGetValue(OptionId, out PlayerOptionData d) && d.boolVal;

        public static void Init()
        {
            OptionAsset option = Core.Upsert(AssetManager.options_library, new OptionAsset { id = OptionId, type = OptionType.Bool });
            // 开关仅驻留内存而不写入原版配置，重启后默认关闭。
            if (!PlayerConfig.dict.ContainsKey(OptionId)) PlayerConfig.dict[OptionId] = new PlayerOptionData(OptionId) { boolVal = false };

            Core.Upsert(AssetManager.powers, new GodPower
            {
                id = PowerId,
                name = PowerId,
                unselect_when_window = true,
                map_modes_switch = true,
                toggle_name = OptionId,
                toggle_action = Toggle
            });

            Core.Upsert(AssetManager.tooltips, new TooltipAsset { id = TipId, prefab_id = "tooltips/tooltip_clan", callback = FillTip });

            _asset = new MetaTypeAsset
            {
                id = "vd_bloc",
                map_mode = MetaType.Clan,
                option_id = OptionId,
                option_asset = option,
                get_selected = () => null,
                draw_zones = Draw,
                check_cursor_highlight = Highlight,
                check_tile_has_meta = (pZone, _, _) => Guard("集团视图", () => Of(pZone?.city) != null),
                tile_get_metaobject = (pZone, _) => Of(pZone?.city)?.clan,
                check_cursor_tooltip = Tooltip,
                click_action_zone = Click
            };
            Borders.BorderMap.Register(_asset, _metaOf);
        }

        static void Toggle(string pPower)
        {
            if (!Safety.On(Sys.Interface)) return;
            try
            {
                GodPower power = AssetManager.powers.get(pPower);
                WorldTip.instance.showToolbarText(power);
                PlayerOptionData data = PlayerConfig.dict[OptionId];
                data.boolVal = !data.boolVal;
                if (data.boolVal) PowerLibrary.disableAllOtherMapModes(pPower);
                else WorldTip.instance.startHide();
            }
            catch (Exception e) { Safety.Fail(Sys.Interface, "集团视图开关", e); }
        }

        public static void BuildButton()
        {
            PowerButton clan = PowerButton.get("clan_layer");
            if (clan == null) return;
            Transform tab = clan.transform.parent;
            for (int i = tab.childCount - 1; i >= 0; i--)
            {
                GameObject child = tab.GetChild(i).gameObject;
                if (child.name != PowerId && child.name != SpaceName && child.name != BlocListWindow.ButtonId) continue;
                PowerButton old = child.GetComponent<PowerButton>();
                if (old != null)
                {
                    PowerButton.power_buttons.Remove(old);
                    PowerButton.toggle_buttons.Remove(old);
                }
                child.SetActive(false);
                // Destroy 延至帧末执行，先移出父节点，避免旧按钮占位影响下方的插入位置
                child.transform.SetParent(null, false);
                UnityEngine.Object.Destroy(child);
            }
            if (!Settings.ParliamentEnabled) return;

            // 插在氏族列表与氏族图层这一列之前
            int at = clan.transform.GetSiblingIndex();
            if (at > 0 && tab.GetChild(at - 1).GetComponent<PowerButton>() is PowerButton list && list.open_window_id == "list_clans") at--;
            BlocListWindow.BuildButton(tab, at);

            // 先在未激活容器下实例化并重命名再挂入父节点：PowerButton 启用时按节点名检索 GodPower。
            var holder = new GameObject("vd_holder");
            holder.SetActive(false);
            GameObject button = UnityEngine.Object.Instantiate(clan.gameObject, holder.transform);
            button.name = PowerId;
            Image icon = button.transform.Find("Icon")?.GetComponent<Image>();
            if (icon != null) icon.sprite = SpriteTextureLoader.getSprite(ParliamentWindow.IconPath);
            for (int i = 0; i < 3; i++)
            {
                Transform dot = button.transform.Find("toggle_" + i);
                if (dot != null) UnityEngine.Object.DestroyImmediate(dot.gameObject);
            }
            button.transform.SetParent(tab, false);
            button.transform.SetSiblingIndex(at + 1);
            UnityEngine.Object.Destroy(holder);
            button.GetComponent<PowerButton>()?.checkToggleIcon();

            PowersTab powers = tab.GetComponent<PowersTab>();
            if (powers != null) powers._children = -1;
        }

        internal static MetaTypeAsset Current(MetaTypeAsset pVanilla) => pVanilla == null && Active ? _asset : pVanilla;

        internal class Entry
        {
            public Kingdom kingdom;
            public Bloc bloc;
            public Clan clan;
            public readonly List<City> cities = new List<City>();
        }

        class Cache
        {
            public string raw;
            public int year;
            public readonly Dictionary<City, Entry> cities = new Dictionary<City, Entry>();
            public readonly List<Entry> blocs = new List<Entry>();

            public bool Gone
            {
                get
                {
                    foreach (Entry e in blocs)
                        foreach (ParliamentClan m in e.bloc.members)
                            if (m.Gone) return true;
                    return false;
                }
            }
        }

        static readonly Dictionary<long, Cache> _caches = WorldCache.Map<long, Cache>();
        static int _refreshed = -1;

        // 每帧至多重建一个国家的集团缓存，错峰分散年初全图议会重算开销；列表只在打开时读取一次，须一次补齐（pAll）。
        static void Refresh(bool pAll = false)
        {
            if (!pAll && _refreshed == Time.frameCount) return;
            _refreshed = Time.frameCount;
            int year = Date.getCurrentYear();
            bool rebuilt = false;
            _alive.Clear();
            foreach (Kingdom k in World.world.kingdoms)
            {
                if (!k.isAlive() || !k.isCiv()) continue;
                string raw = Blocs.Raw(k);
                if (raw.Length == 0) continue;
                _alive.Add(k.id);
                if (rebuilt && !pAll || _caches.TryGetValue(k.id, out Cache c) && c.raw == raw && c.year == year && !c.Gone) continue;
                rebuilt = true;
                c = new Cache { raw = raw, year = year };
                foreach (Bloc b in Blocs.Of(k, Parliament.Clans(k)))
                {
                    var e = new Entry { kingdom = k, bloc = b, clan = b.leader.clan };
                    foreach (ParliamentClan m in b.members)
                        foreach (City city in m.cities)
                        {
                            e.cities.Add(city);
                            c.cities[city] = e;
                        }
                    c.blocs.Add(e);
                }
                _caches[k.id] = c;
            }
            if (_caches.Count == _alive.Count) return;
            _gone.Clear();
            foreach (long id in _caches.Keys)
                if (!_alive.Contains(id)) _gone.Add(id);
            foreach (long id in _gone) _caches.Remove(id);
        }

        static readonly HashSet<long> _alive = new HashSet<long>();
        static readonly List<long> _gone = new List<long>();

        internal static Entry Of(City pCity)
        {
            if (pCity.isRekt() || pCity.kingdom.isRekt()) return null;
            Refresh();
            return _caches.TryGetValue(pCity.kingdom.id, out Cache c) && c.cities.TryGetValue(pCity, out Entry e) ? e : null;
        }

        internal static IEnumerable<Entry> All()
        {
            Refresh(true);
            foreach (Cache c in _caches.Values)
                foreach (Entry e in c.blocs) yield return e;
        }

        static T Guard<T>(string pWhere, Func<T> pBody)
        {
            if (!Safety.On(Sys.Interface)) return default;
            try { return pBody(); }
            catch (Exception e)
            {
                Safety.Fail(Sys.Interface, pWhere, e);
                return default;
            }
        }

        static IMetaObject MetaOf(TileZone pZone) => Of(pZone?.city)?.clan;
        static readonly MetaZoneGetMetaSimple _metaOf = MetaOf;

        static void Draw(MetaTypeAsset pAsset) => Guard("集团视图上色", () =>
        {
            ZoneCalculator zones = World.world.zone_calculator;
            foreach (Kingdom k in World.world.kingdoms)
                foreach (City city in k.getCities())
                    foreach (TileZone zone in city.zones)
                    {
                        zones.drawBegin();
                        zones.drawZoneMeta(zone, pAsset, _metaOf);
                        zones.drawEnd(zone);
                    }
            return true;
        });

        static void Highlight(MetaTypeAsset pAsset, WorldTile pTile, QuantumSpriteAsset pQAsset) => Guard("集团视图高亮", () =>
        {
            Entry e = Of(pTile?.zone?.city);
            if (e == null) return false;
            foreach (City city in e.cities)
                if (!city.isRekt()) QuantumSpriteLibrary.colorZones(pQAsset, city.zones, pQAsset.color);
            return true;
        });

        internal static string PlateName(Entry pEntry) =>
            LM.Get("vd_bloc_plate").Replace("$kingdom$", pEntry.kingdom.data.name).Replace("$bloc$", Blocs.Name(pEntry.bloc));

        const string TipId = "vd_bloc", TipKingdom = "vd_bloc_tip_kingdom";
        static Entry _tip;

        internal static void ShowTip(Entry pEntry)
        {
            _tip = pEntry;
            global::Tooltip.hideTooltip(pEntry.clan, true, TipId);
            global::Tooltip.show(pEntry.clan, TipId, new TooltipData { clan = pEntry.clan, tooltip_scale = 0.7f, is_sim_tooltip = true });
        }

        static void FillTip(global::Tooltip pTooltip, string pType, TooltipData pData)
        {
            if (!Safety.On(Sys.Interface)) return;
            try
            {
                Entry e = _tip;
                if (e == null || e.clan != pData.clan || e.kingdom.isRekt()) return;
                Bloc b = e.bloc;
                string color = e.clan.getColor().color_text;
                LM.AddToCurrentLocale(TipKingdom, e.kingdom.data.name);
                pTooltip.setTitle(Blocs.Name(b), TipKingdom, color);
                pTooltip.setSpeciesIcon(e.clan.getActorAsset().getSpriteIcon());
                foreach (ClanBanner banner in pTooltip.transform.FindAllRecursive<ClanBanner>()) banner.load(e.clan);
                pTooltip.transform.FindRecursive("TooltipTraitsRow")?.gameObject.SetActive(false);

                Icon(pTooltip, "i_age", ParliamentWindow.IconPath, "vd_bloc_tip_seats", b.seats);
                Icon(pTooltip, "i_population", null, "vd_bloc_tip_members", b.members.Count);

                string Name(ParliamentClan pc) => pc.clan.name + (pc.cadet ? " " + LM.Get("vd_parliament_cadet") : "");
                pTooltip.addLineText("vd_bloc_leader", Name(b.leader), color);
                pTooltip.addLineText("vd_bloc_stance", LM.Get(ParliamentWindow.FactionKey(b.faction, e.kingdom)), UiKit.Tag(ParliamentWindow.FactionColor(b.faction)));
                pTooltip.addLineBreak();
                var members = new List<ParliamentClan>(b.members);
                members.Sort((x, y) => x == b.leader ? -1 : y == b.leader ? 1 : y.seats.CompareTo(x.seats));
                foreach (ParliamentClan m in members)
                    pTooltip.addLineIntText(Name(m), m.seats, null, false);
            }
            catch (Exception ex) { Safety.Fail(Sys.Interface, "集团面板", ex); }
        }

        static void Icon(global::Tooltip pTooltip, string pName, string pSprite, string pTip, int pValue)
        {
            Transform icon = pTooltip.transform.FindRecursive(pName);
            if (icon == null) return;
            if (pSprite != null && icon.Find("Icon")?.GetComponent<Image>() is Image image) image.sprite = SpriteTextureLoader.getSprite(pSprite);
            if (icon.GetComponent<TipButton>() is TipButton tip) tip.textOnClick = pTip;
            icon.GetComponent<StatsIcon>()?.setValue(pValue);
        }

        static bool Tooltip(TileZone pZone, MetaTypeAsset pAsset, int pZoneOption) => Guard("集团视图提示", () =>
        {
            Entry e = Of(Borders.BorderMap.Shown(pZone, pAsset)?.city);
            if (e == null) return false;
            ShowTip(e);
            return true;
        });

        internal static readonly Dictionary<NameplateText, Entry> _plates = WorldCache.Map<NameplateText, Entry>();

        internal static Entry PlateUnderCursor()
        {
            NameplateText over = World.world.nameplate_manager.cursor_over_text;
            return Active && over != null && _plates.TryGetValue(over, out Entry e) ? e : null;
        }

        static bool Click(WorldTile pTile, string pPower) => Guard("集团视图点击", () =>
        {
            Entry e = Of(Borders.BorderMap.Shown(pTile)?.zone?.city);
            if (e == null) return false;
            BlocWindow.Open(e.kingdom, e.bloc.Key);
            return true;
        });
    }

    [HarmonyPatch(typeof(Zones), nameof(Zones.getMapMetaAsset))]
    static class Patch_BlocMapAsset
    {
        static void Postfix(ref MetaTypeAsset __result)
        {
            if (!Safety.On(Sys.Interface)) return;
            try { __result = BlocMapView.Current(__result); }
            catch (Exception e) { Safety.Fail(Sys.Interface, "集团视图", e); }
        }
    }

    // 原版 Z/X 轮换依赖固定数组 _meta_zones，将集团图层动态插入氏族图层之前。
    [HarmonyPatch(typeof(HotkeyLibrary), "switchZones")]
    static class Patch_BlocMapHotkey
    {
        static bool Prefix(HotkeyLibrary __instance, int pIndexChange)
        {
            if (!Safety.On(Sys.Interface) || !Settings.ParliamentEnabled) return true;
            try
            {
                MetaType[] vanilla = __instance._meta_zones;
                // 集团图层排在氏族图层之前
                int ours = Array.IndexOf(vanilla, MetaType.Clan);
                if (ours < 0) return true;
                int count = vanilla.Length + 1;
                int at;
                if (BlocMapView.Active) at = ours;
                else
                {
                    int i = Array.IndexOf(vanilla, Zones.getCurrentMapBorderMode(pCheckOnlyOption: true));
                    at = i < 0 ? -1 : i >= ours ? i + 1 : i;
                }
                int next = ((at + pIndexChange) % count + count) % count;
                string power;
                if (next == ours) power = BlocMapView.PowerId;
                else power = AssetManager.meta_type_library.getAsset(vanilla[next > ours ? next - 1 : next]).power_option_zone_id;
                GodPower god = AssetManager.powers.get(power);
                god.toggle_action(power);
                PowerButtonSelector.instance.checkToggleIcons();
                WorldTip.instance.showToolbarText(god);
                return false;
            }
            catch (Exception e)
            {
                Safety.Fail(Sys.Interface, "轮换地图图层", e);
                return true;
            }
        }
    }

    [HarmonyPatch(typeof(NameplateManager), "findObjectForTooltip")]
    static class Patch_BlocPlateTooltip
    {
        static void Postfix(ref NanoObject __result)
        {
            if (!Safety.On(Sys.Interface)) return;
            try
            {
                if (__result == null || !(BlocMapView.PlateUnderCursor() is BlocMapView.Entry e)) return;
                BlocMapView.ShowTip(e);
                __result = null;
            }
            catch (Exception ex) { Safety.Fail(Sys.Interface, "集团名牌面板", ex); }
        }
    }

    [HarmonyPatch(typeof(MetaTypeAsset), nameof(MetaTypeAsset.selectAndInspect))]
    static class Patch_BlocPlateClick
    {
        static bool Prefix(bool pFromNameplate)
        {
            if (!pFromNameplate || !Safety.On(Sys.Interface)) return true;
            try
            {
                if (!(BlocMapView.PlateUnderCursor() is BlocMapView.Entry e)) return true;
                BlocWindow.Open(e.kingdom, e.bloc.Key);
                return false;
            }
            catch (Exception ex)
            {
                Safety.Fail(Sys.Interface, "点集团名牌", ex);
                return true;
            }
        }
    }

    [HarmonyPatch(typeof(NameplateManager), "getCurrentMode")]
    static class Patch_BlocMapNameplateMode
    {
        static void Postfix(ref MetaType __result)
        {
            if (!Safety.On(Sys.Interface)) return;
            try
            {
                if (BlocMapView.Active && !Zones.hasPowerForceMapMode() && Zones.showMapNames() && Zones.getCurrentMapBorderMode().isNone()) __result = MetaType.Clan;
            }
            catch (Exception e) { Safety.Fail(Sys.Interface, "集团视图名牌", e); }
        }
    }

    [HarmonyPatch(typeof(NameplateLibrary), "actionClan")]
    static class Patch_BlocMapNameplates
    {
        static readonly System.Func<NameplateText, string, int, string> Format =
            AccessTools.MethodDelegate<System.Func<NameplateText, string, int, string>>(AccessTools.Method(typeof(NameplateText), "getStringForNameplate"));
        static readonly System.Action<NameplateText, string, Vector3, int> SetText =
            AccessTools.MethodDelegate<System.Action<NameplateText, string, Vector3, int>>(AccessTools.Method(typeof(NameplateText), "setText"));
        static readonly System.Action<NameplateText, int> SetPriority =
            AccessTools.MethodDelegate<System.Action<NameplateText, int>>(AccessTools.Method(typeof(NameplateText), "setPriority"));

        static bool Prefix(NameplateManager pManager, NameplateAsset pAsset)
        {
            if (!Safety.On(Sys.Interface) || !BlocMapView.Active || Zones.getCurrentMapBorderMode() != MetaType.None) return true;
            try
            {
                BlocMapView._plates.Clear();
                foreach (BlocMapView.Entry e in BlocMapView.All())
                {
                    City best = null;
                    int bestSeats = -1;
                    foreach (City city in e.cities)
                    {
                        if (city.isRekt() || !World.world.move_camera.isWithinCameraViewNotPowerBar(city.city_center)) continue;
                        int seats = Parliament.CitySeats(city);
                        if (seats > bestSeats) { best = city; bestSeats = seats; }
                    }
                    if (best == null) continue;
                    NameplateText plate = pManager.prepareNext(pAsset, e.clan);
                    plate.showTextClanCity(e.clan, best);
                    SetText(plate, Format(plate, BlocMapView.PlateName(e), e.bloc.seats), best.city_center, 10);
                    SetPriority(plate, e.bloc.seats);
                    BlocMapView._plates[plate] = e;
                }
                return false;
            }
            catch (Exception ex)
            {
                Safety.Fail(Sys.Interface, "集团视图名牌", ex);
                return true;
            }
        }
    }
}
