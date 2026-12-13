using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DiplomacyOverhaul.Perf
{
    // 造新文明：清空现有文明后在大陆上分散投放种族，供截图、长期演化等需要全新世界的场景使用
    static class WorldDev
    {
        public static void Run(string[] a)
        {
            string mode = a.Length > 1 ? a[1] : "";
            if (mode == "new") New(a.Length > 2 ? a[2] : "standard");
            else if (mode == "wipe") Wipe();
            else if (mode == "civs" && a.Length > 4) Civs(a[2].Split(','), int.Parse(a[3]), int.Parse(a[4]), a.Length > 5 ? int.Parse(a[5]) : 40);
            else if (mode == "stat") Stat();
            else if (mode == "rename") Rename();
            else if (mode == "palette")
            {
                var list = AssetManager.kingdom_colors_library.list;
                for (int i = 0; i < list.Count; i++) Dev.Log($"  {i} {list[i].color_main} {list[i].color_main_2}");
            }
            else if (mode == "color" && a.Length > 3)
            {
                Kingdom k = Dev.FindKingdom(a[2].Replace('_', ' '));
                k.updateColor(AssetManager.kingdom_colors_library.list[int.Parse(a[3])]);
                Dev.Log($"  {k.name} -> {a[3]}");
            }
            else Dev.Log("! 用法：world new [尺寸=standard] | world wipe | world civs <种族,种族> <每族群数> <每群人数> [最小间距=40] | world stat | world rename | world palette | world color <国家> <色号>");
        }

        static void New(string pSize)
        {
            Config.customMapSize = pSize;
            World.world.generateNewMap();
            float started = Time.realtimeSinceStartup;
            bool seen_loading = false;
            Batch.Wait(() =>
            {
                if (SmoothLoader.isLoading()) seen_loading = true;
                if (!seen_loading && Time.realtimeSinceStartup - started < 10f) return false;
                if (SmoothLoader.isLoading() || !Config.game_loaded) return false;
                World.world.console?.Hide();
                Dev.Log($"  generated {pSize} {MapBox.width}x{MapBox.height} in {Time.realtimeSinceStartup - started:F1}s");
                return true;
            });
        }

        static void Wipe()
        {
            int units = 0, buildings = 0;
            foreach (Actor actor in World.world.units.ToList())
            {
                if (!actor.isAlive() || !actor.isSapient()) continue;
                actor.dieAndDestroy(AttackType.None);
                units++;
            }
            foreach (Building building in World.world.buildings.ToList())
            {
                if (!building.isAlive() || !(building.isCiv() || building.asset.city_building)) continue;
                building.startRemove();
                buildings++;
            }
            // 城市在失去全部区块后才会被原版回收，国家在失去全部城市后回收
            foreach (City city in World.world.cities.ToList())
                foreach (TileZone zone in city.zones.ToList()) city.removeZone(zone);
            Dev.Log($"  wiped units={units} buildings={buildings} cities={World.world.cities.Count} kingdoms={World.world.kingdoms.Count}");
        }

        // 每群落在一块可建城的平地上，群与群之间至少相隔 pGap 格
        static void Civs(string[] pRaces, int pGroups, int pSize, int pGap)
        {
            var picked = new List<WorldTile>();
            int total = pRaces.Length * pGroups;
            for (int tries = 0; picked.Count < total && tries < 20000; tries++)
            {
                WorldTile tile = World.world.tiles_list[Random.Range(0, World.world.tiles_list.Length)];
                if (!Good(tile)) continue;
                if (picked.Any(p => Toolbox.SquaredDistTile(p, tile) < pGap * pGap)) continue;
                picked.Add(tile);
            }
            int spawned = 0;
            for (int i = 0; i < picked.Count; i++)
            {
                string race = pRaces[i % pRaces.Length];
                for (int n = 0; n < pSize; n++)
                {
                    WorldTile around = World.world.GetTile(picked[i].x + Random.Range(-3, 4), picked[i].y + Random.Range(-3, 4));
                    if (around == null || !Good(around)) around = picked[i];
                    if (World.world.units.spawnNewUnit(race, around, pAdultAge: true) != null) spawned++;
                }
                Dev.Log($"  {race} @ {picked[i].x},{picked[i].y}");
            }
            Dev.Log($"  groups={picked.Count}/{total} units={spawned}");
        }

        static bool Good(WorldTile pTile)
        {
            TileTypeBase type = pTile.Type;
            return type.ground && !type.liquid && !type.mountains && !type.rocks && !type.block && pTile.region?.island != null && pTile.region.island.getTileCount() > 2000;
        }

        // 用原版名字生成器重起所有名字：文化的命名模板一并重置，之后新生成的名字也走原版生成器
        static void Rename()
        {
            foreach (Culture culture in World.world.cultures)
            {
                culture.data.name_template_set = culture.getActorAsset()?.name_template_sets?.GetRandom() ?? "";
                culture._name_set_asset = null;
                culture._onomastics_data.Clear();
            }
            int n = 0;
            foreach (Kingdom k in World.world.kingdoms) { k.setName(Gen(k.getActorAsset(), MetaType.Kingdom)); k.data.motto = NameGenerator.getName("kingdom_mottos"); k.data.removeString("vd_bloc_names"); n++; }
            foreach (City c in World.world.cities) { c.setName(Gen(c.getActorAsset(), MetaType.City)); n++; }
            foreach (Clan c in World.world.clans) { c.setName(Gen(c.getActorAsset(), MetaType.Clan)); n++; }
            foreach (Culture c in World.world.cultures) { c.setName(Gen(c.getActorAsset(), MetaType.Culture)); n++; }
            foreach (Language l in World.world.languages) { l.setName(Gen(l.getActorAsset(), MetaType.Language)); n++; }
            foreach (Religion r in World.world.religions) { r.setName(Gen(r.getActorAsset(), MetaType.Religion)); n++; }
            foreach (Alliance a in World.world.alliances) { a.setName(NameGenerator.getName("alliance_name")); a.data.motto = NameGenerator.getName("alliance_mottos"); n++; }
            foreach (Family f in World.world.families) { f.setName(Gen(f.getActorAsset(), MetaType.Family)); n++; }
            foreach (Actor u in World.world.units)
            {
                if (!u.isAlive() || !u.isSapient()) continue;
                u.setName(Gen(u.asset, MetaType.Unit, u.data.sex));
                n++;
            }
            Dev.Log($"  renamed {n}");
        }

        static string Gen(ActorAsset pAsset, MetaType pType, ActorSex pSex = ActorSex.Male)
        {
            string id = null;
            try { id = pAsset?.getNameTemplate(pType); } catch { }
            if (string.IsNullOrEmpty(id) || AssetManager.name_generator.get(id) == null)
                id = AssetManager.actor_library.get("human").getNameTemplate(pType);
            return NameGenerator.getName(id, pSex);
        }

        static void Stat()
        {
            int civ = World.world.kingdoms.Count(k => k.isCiv());
            Dev.Log($"  year={Date.getCurrentYear()} kingdoms={civ} cities={World.world.cities.Count} units={World.world.units.Count(u => u.isSapient())}");
            foreach (Kingdom k in World.world.kingdoms.Where(k => k.isCiv()).OrderByDescending(k => k.cities.Count).Take(12))
                Dev.Log($"  {k.name} cities={k.cities.Count} pop={k.getPopulationTotal()} race={k.getActorAsset()?.id}");
        }
    }
}
