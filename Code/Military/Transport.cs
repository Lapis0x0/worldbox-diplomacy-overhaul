using System;
using System.Collections.Generic;
using HarmonyLib;
using life.taxi;
using tools;

namespace DiplomacyOverhaul
{
    // 每支军队独立创建摆渡请求并定位至队长位置，避免原版同岛拼单仅在首人处接载
    public static class Transport
    {
        internal static bool Quiet;

        public static void Dispatch(Army pArmy, WorldTile pTarget)
        {
            if (!Tune.Transport.On) return;
            Kingdom kingdom = Orders.KingdomOf(pArmy);
            if (kingdom == null) return;
            var units = new List<Actor>();
            foreach (Actor unit in pArmy.units)
            {
                if (!unit.isRekt() && !unit.is_inside_boat) units.Add(unit);
            }
            if (units.Count == 0) return;

            foreach (Actor unit in units)
            {
                TaxiRequest old = TaxiManager.getRequestForActor(unit);
                if (old == null || old.isState(TaxiRequestState.Transporting)) continue;
                // 借用原版 embarkToBoat 将单位从旧请求名单中移除
                old.embarkToBoat(unit);
                if (old.countActors() == 0 && old.isState(TaxiRequestState.Pending)) TaxiManager.cancelRequest(old);
            }

            Actor lead = pArmy.getCaptain();
            if (lead == null || lead.isRekt() || lead.is_inside_boat) lead = units[0];
            var request = new TaxiRequest(lead, kingdom, lead.current_tile, pTarget);
            foreach (Actor unit in units) request.addActor(unit);
            TaxiManager.list.Add(request);

            Boat boat = PickBoat(kingdom, lead.current_tile, pTarget);
            if (boat == null)
            {
                if (!Quiet) WorldTip.showNow("vd_tip_no_boat", true, "top");
                return;
            }
            boat.taxi_request = request;
            request.assign(boat);
            boat.actor.setTask("boat_transport_go_load", true, false, true);
        }

        // 原版仅在有进攻目标时让士兵上船；此处为跨海驻扎/扎营代为触发登船，单支军队每月最多重派一次
        static readonly Dictionary<long, double> _boarded = WorldCache.Map<long, double>();

        internal static void Board(Army pArmy, WorldTile pTarget)
        {
            if (!Tune.Transport.On) return;
            Actor lead = pArmy.getCaptain();
            if (lead == null || lead.isRekt()) return;
            TaxiRequest request = TaxiManager.getRequestForActor(lead);
            if (request == null)
            {
                double now = World.world.getCurWorldTime();
                if (_boarded.TryGetValue(pArmy.id, out double last) && now >= last && now - last < Clock.MonthLength) return;
                _boarded[pArmy.id] = now;
                bool quiet = Quiet;
                Quiet = true;
                try { Dispatch(pArmy, pTarget); }
                finally { Quiet = quiet; }
                return;
            }
            if (!request.hasAssignedBoat() || request.state != TaxiRequestState.Loading) return;
            foreach (Actor unit in pArmy.units)
            {
                if (unit.isRekt() || unit.is_inside_boat || !request.hasActor(unit)) continue;
                if (unit.ai?.task?.id == "force_into_a_boat") continue;
                unit.setTask("force_into_a_boat", true, false, true);
            }
        }

        static int Dist(WorldTile a, WorldTile b) => (a.x - b.x) * (a.x - b.x) + (a.y - b.y) * (a.y - b.y);

        static bool IsIdleTransport(Actor pActor, out Boat pBoat)
        {
            pBoat = null;
            if (pActor.isRekt() || !pActor.asset.is_boat_transport) return false;
            pBoat = pActor.getSimpleComponent<Boat>();
            return pBoat != null && pBoat.taxi_request == null && !pBoat.hasPassengers();
        }

        static WorldTile OceanTileTowards(Docks pDocks, WorldTile pTarget)
        {
            if (pDocks.tiles_ocean.Count == 0) pDocks.recalculateOceanTiles();
            if (pDocks.tiles_ocean.Count == 0) return null;
            WorldTile ocean = pDocks.tiles_ocean[0];
            WorldTile landing = OceanHelper.findTileForBoat(ocean, pTarget);
            return landing != null && landing.isSameIsland(ocean) ? ocean : null;
        }

        // 原版规则：船只母港与军队同大陆时士兵会步行至母港登船，故优先为最近可达港口配船
        static Boat PickBoat(Kingdom pKingdom, WorldTile pArmy, WorldTile pTarget)
        {
            Docks port = null;
            WorldTile portOcean = null;
            int best = int.MaxValue;
            var allDocks = new List<Docks>();
            foreach (City city in pKingdom.getCities())
            {
                foreach (Building b in city.buildings)
                {
                    Docks docks = b.component_docks;
                    if (docks == null || b.isRekt()) continue;
                    allDocks.Add(docks);
                    // 港口位于水面，须用 Docks.getIsland() 获取其所属城市的大陆
                    if (docks.getIsland() != pArmy.region.island) continue;
                    WorldTile ocean = OceanTileTowards(docks, pTarget);
                    if (ocean == null) continue;
                    int d = Dist(b.current_tile, pArmy);
                    if (d < best)
                    {
                        best = d;
                        port = docks;
                        portOcean = ocean;
                    }
                }
            }

            if (port == null)
            {
                return NearestIdleBoat(pKingdom, pArmy, null) ?? Spawn(allDocks.Count > 0 ? allDocks.GetRandom() : null);
            }

            Boat boat = NearestIdleBoat(pKingdom, port.building.current_tile, portOcean);
            if (boat == null) return Spawn(port);
            if (boat.actor.getHomeBuilding() != port.building) port.addBoatToDock(boat.actor);
            return boat;
        }

        static Boat NearestIdleBoat(Kingdom pKingdom, WorldTile pNear, WorldTile pSameWater)
        {
            Boat best = null;
            int bestDist = int.MaxValue;
            foreach (City city in pKingdom.getCities())
            {
                foreach (Actor actor in city._boats)
                {
                    if (!IsIdleTransport(actor, out Boat boat)) continue;
                    if (pSameWater != null && !actor.current_tile.isSameIsland(pSameWater)) continue;
                    int d = Dist(actor.current_tile, pNear);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        best = boat;
                    }
                }
            }
            return best;
        }

        static Boat Spawn(Docks pDocks)
        {
            if (pDocks == null) return null;
            if (pDocks.tiles_ocean.Count == 0) pDocks.recalculateOceanTiles();
            if (pDocks.tiles_ocean.Count == 0) return null;
            City home = pDocks.building.city;
            string assetId = home?.getActorAsset().architecture_asset.actor_asset_id_transport;
            if (string.IsNullOrEmpty(assetId)) return null;
            Actor actor = World.world.units.createNewUnit(assetId, pDocks.tiles_ocean.GetRandom());
            if (actor == null) return null;
            pDocks.addBoatToDock(actor);
            return actor.getSimpleComponent<Boat>();
        }
    }

    // 阻止原版 AI 将已有有效摆渡请求的单位并入其他请求
    [HarmonyPatch(typeof(TaxiManager), nameof(TaxiManager.newRequest))]
    static class Patch_TaxiNewRequest
    {
        static bool Prefix(Actor pActor)
        {
            if (!Safety.On(Sys.Military)) return true;
            try
            {
                if (!Military.On) return true;
                TaxiRequest current = TaxiManager.getRequestForActor(pActor);
                return current == null || current.isState(TaxiRequestState.Finished);
            }
            catch (Exception e) { Safety.Fail(Sys.Military, "军队摆渡", e); return true; }
        }
    }

    // 以下三处原版读取所属城的进攻目标，改读所在军队的目标
    [HarmonyPatch(typeof(ai.behaviours.BehCityActorWarriorTaxiCheck), nameof(ai.behaviours.BehCityActorWarriorTaxiCheck.execute))]
    static class Patch_AttackTaxi
    {
        static bool Prefix(Actor pActor, ref ai.behaviours.BehResult __result)
        {
            if (!Safety.On(Sys.Military)) return true;
            try
            {
                if (!Military.On) return true;
                __result = ai.behaviours.BehResult.Stop;
                City here = pActor.current_tile.zone_city;
                if (here != null && here.kingdom.isEnemy(pActor.kingdom)) return false;
                TileZone zone = Orders.AttackZone(pActor);
                if (zone == null || zone.centerTile.isSameIsland(pActor.current_tile)) return false;
                TaxiManager.newRequest(pActor, zone.centerTile);
                __result = ai.behaviours.BehResult.Continue;
                return false;
            }
            catch (Exception e) { Safety.Fail(Sys.Military, "出征登船", e); return true; }
        }
    }

    // 有指令的军队由指令决定去向，士兵不自行乘船返回户籍城
    [HarmonyPatch(typeof(ai.behaviours.BehTaxiCheck), nameof(ai.behaviours.BehTaxiCheck.execute))]
    static class Patch_ReturnTaxi
    {
        static bool Prefix(Actor pActor, ref ai.behaviours.BehResult __result)
        {
            if (!Safety.On(Sys.Military)) return true;
            try
            {
                if (!Military.On || !pActor.isWarrior() || !pActor.hasArmy()) return true;
                if (Orders.Target(pActor.army) == null && !Orders.HasStation(pActor.army)) return true;
                __result = ai.behaviours.BehResult.Stop;
                return false;
            }
            catch (Exception e) { Safety.Fail(Sys.Military, "返乡登船", e); return true; }
        }
    }

    [HarmonyPatch(typeof(ai.behaviours.BehBoatTransportCheck), nameof(ai.behaviours.BehBoatTransportCheck.execute))]
    static class Patch_BoatDestination
    {
        static bool Prefix(ai.behaviours.BehBoatTransportCheck __instance, Actor pActor, ref ai.behaviours.BehResult __result)
        {
            if (!Safety.On(Sys.Military)) return true;
            try
            {
                if (!Military.On || !__instance.boat.hasPassengers()) return true;
                WorldTile dest = null;
                foreach (Actor unit in __instance.boat.getPassengers())
                {
                    if (unit.isRekt() || !unit.hasArmy()) continue;
                    dest = Orders.AttackZone(unit)?.centerTile ?? Orders.Destination(unit.army);
                    if (dest != null) break;
                }
                if (dest == null) return true;
                __instance.checkHomeDocks(pActor);
                __instance.boat.taxi_target = dest;
                pActor.beh_tile_target = dest;
                __result = __instance.forceTask(pActor, "boat_transport_go_unload", false);
                return false;
            }
            catch (Exception e) { Safety.Fail(Sys.Military, "运兵航向", e); return true; }
        }
    }
}
