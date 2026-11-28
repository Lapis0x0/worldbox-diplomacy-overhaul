using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace DiplomacyOverhaul.Perf
{
    // 远程对射的测试场面和行为统计，测改战斗 AI、视线一类的东西用（自家的或别的模组）。
    //   bench battle <每边人数>：城市最多的两个国家开战，在两国首都之间找一块 64×48 的平地，
    //     正中造一道南北向的山脊（两端和中间留缺口），两边各放一批拿铁弓的战士，每人记下阵营，存档后还认得
    //   watch <标签> <游戏秒>：按游戏时间每秒把这批兵统计一遍，结束时写一行 @watch。
    //     帧率不同的写法同样的真实时间里游戏走得不一样多，所以按游戏时间算
    static class BattleDev
    {
        const string KeySide = "vd_dev_battle";      // 1 西边，2 东边
        const string KeyRidge = "vd_dev_battle_x";   // 山脊所在的 x

        public static void Battle(int pPerSide)
        {
            var ks = World.world.kingdoms.Where(k => k.isAlive() && k.isCiv() && k.hasCapital())
                .OrderByDescending(k => k.countCities()).Take(2).ToList();
            if (ks.Count < 2) { Dev.Log("! 不到两个有首都的国家"); return; }
            Kingdom ka = ks[0], kb = ks[1];
            if (!ka.isEnemy(kb)) World.world.diplomacy.startWar(ka, kb, WarTypeLibrary.normal, false);

            const int W = 64, H = 48;
            Vector2Int mid = (ka.capital.getTile().pos + kb.capital.getTile().pos) / 2;
            int bestX = -1, bestY = -1, bestD = int.MaxValue;
            for (int x0 = 0; x0 + W < MapBox.width; x0 += 8)
                for (int y0 = 0; y0 + H < MapBox.height; y0 += 8)
                {
                    int dx = x0 + W / 2 - mid.x, dy = y0 + H / 2 - mid.y;
                    int d = dx * dx + dy * dy;
                    if (d >= bestD || !Flat(x0, y0, W, H)) continue;
                    bestD = d; bestX = x0; bestY = y0;
                }
            if (bestX < 0) { Dev.Log("! 找不到够大的平地"); return; }
            int cx = bestX + W / 2, cy = bestY + H / 2;

            for (int y = cy - 18; y <= cy + 18; y++)
            {
                if (y >= cy - 2 && y <= cy + 1) continue;
                for (int x = cx; x <= cx + 1; x++) MapAction.terraformMain(World.world.GetTile(x, y), TileLibrary.mountains);
            }

            EquipmentAsset bow = (AssetManager.items.get("bow_iron") ?? AssetManager.items.get("bow_wood")) as EquipmentAsset;
            int spawned = Spawn(ka, 1, pPerSide, bestX + 2, cx - 6, cy, cx, bow) + Spawn(kb, 2, pPerSide, cx + 7, bestX + W - 2, cy, cx, bow);
            Dev.Log($"  {ka.data.name} vs {kb.data.name}  center={cx},{cy}  spawned={spawned}  war={ka.isEnemy(kb)}");
            Dev.Log($"@battle {cx} {cy}");
        }

        static bool Flat(int x0, int y0, int w, int h)
        {
            for (int x = x0; x < x0 + w; x += 2)
                for (int y = y0; y < y0 + h; y += 2)
                {
                    WorldTile t = World.world.GetTile(x, y);
                    if (t == null || !t.Type.ground || t.Type.block || t.Type.liquid) return false;
                }
            return true;
        }

        static int Spawn(Kingdom pKingdom, int pSide, int pCount, int pXMin, int pXMax, int pCy, int pRidge, EquipmentAsset pBow)
        {
            int n = 0;
            for (int i = 0; i < pCount * 3 && n < pCount; i++)
            {
                WorldTile t = World.world.GetTile(Random.Range(pXMin, pXMax + 1), Random.Range(pCy - 20, pCy + 21));
                if (t == null || t.Type.block || t.Type.liquid) continue;
                Actor u = World.world.units.spawnNewUnit(pKingdom.getSpecies(), t, false, false, 0f, null, false, true);
                if (u == null) continue;
                u.joinCity(pKingdom.capital);
                u.setProfession(UnitProfession.Warrior);
                if (pBow != null)
                {
                    u.equipment.weapon.takeAwayItem();
                    u.equipment.weapon.setItem(World.world.items.generateItem(pBow, pKingdom, "bench", 1, u), u);
                    u.setStatsDirty();
                }
                u.data.set(KeySide, pSide);
                u.data.set(KeyRidge, pRidge);
                n++;
            }
            return n;
        }

        // ---------- watch ----------

        public static bool Running { get; private set; }
        static string _label;
        static double _start, _end, _lastSample;
        static Harmony _harmony;

        static int _samples, _alive0A, _alive0B, _aliveA, _aliveB;
        static int _shots, _crossShots, _hits;
        // 各状态的「人·秒」累计
        static long _units, _shooting, _blocked, _blockedFallback, _approach, _idle, _stuck, _crossed, _crowd3, _ignore;
        static int _maxTile;
        static readonly Dictionary<long, int> _lastTile = new Dictionary<long, int>();
        static readonly Dictionary<int, int> _perTile = new Dictionary<int, int>();

        public static void Begin(string pLabel, float pGameSeconds)
        {
            _label = pLabel;
            _start = World.world.getCurWorldTime();
            _end = _start + pGameSeconds;
            _lastSample = _start;
            _samples = 0; _shots = 0; _crossShots = 0; _hits = 0;
            _units = _shooting = _blocked = _blockedFallback = _approach = _idle = _stuck = _crossed = _crowd3 = _ignore = 0;
            _maxTile = 0;
            _lastTile.Clear();
            _alive0A = _alive0B = -1;
            _harmony = new Harmony("vd_dev_watch");
            _harmony.Patch(AccessTools.Method(typeof(ProjectileManager), nameof(ProjectileManager.spawn)),
                postfix: new HarmonyMethod(typeof(BattleDev), nameof(SpawnPostfix)));
            _harmony.Patch(AccessTools.Method(typeof(Projectile), "checkHitOnNearbyUnits"),
                postfix: new HarmonyMethod(typeof(BattleDev), nameof(HitPostfix)));
            Running = true;
        }

        public static void Abort()
        {
            if (!Running) return;
            Running = false;
            _harmony?.UnpatchSelf();
            _harmony = null;
        }

        public static void Tick()
        {
            if (!Running) return;
            double now = World.world.getCurWorldTime();
            if (now - _lastSample >= 1.0)
            {
                _lastSample = now;
                Sample();
            }
            if (now < _end) return;
            Abort();
            Count(out _aliveA, out _aliveB);
            double u = System.Math.Max(1, _units);
            string P(long v) => (v / u * 100).ToString("F1");
            Dev.Log($"@watch {_label} t={now - _start:F0}s samples={_samples} alive={_alive0A}→{_aliveA},{_alive0B}→{_aliveB} dead={_alive0A - _aliveA + _alive0B - _aliveB}" +
                    $" shots={_shots} hits={_hits} hit%={(_shots == 0 ? 0 : _hits * 100.0 / _shots):F1} cross_shots={_crossShots}" +
                    $" | shoot={P(_shooting)}% blocked={P(_blocked)}%(fallback {P(_blockedFallback)}%) approach={P(_approach)}% idle={P(_idle)}% stuck={P(_stuck)}%" +
                    $" crossed={P(_crossed)}% crowd3={P(_crowd3)}% max_tile={_maxTile} ignore={_ignore / u:F2}");
        }

        static void Count(out int pA, out int pB)
        {
            pA = pB = 0;
            foreach (Actor a in World.world.units)
            {
                if (!a.isAlive()) continue;
                a.data.get(KeySide, out int side);
                if (side == 1) pA++;
                else if (side == 2) pB++;
            }
        }

        static void Sample()
        {
            // 刚生成或刚读档的单位要过一个 tick 才进单位名单，开局人数在第一次采样时记
            if (_alive0A < 0) Count(out _alive0A, out _alive0B);
            _samples++;
            _perTile.Clear();
            var seen = new List<Actor>();
            foreach (Actor a in World.world.units)
            {
                if (!a.isAlive()) continue;
                a.data.get(KeySide, out int side);
                if (side == 0) continue;
                seen.Add(a);
                WorldTile tile = a.current_tile;
                _perTile.TryGetValue(tile.tile_id, out int c);
                _perTile[tile.tile_id] = c + 1;
            }
            // 测高山屏障时：被挡住的兵里，有多少拿的是「一个都看不见时兜底锁定」的目标
            var fallback = AccessTools.TypeByName("mountain_barrier.barrier_fast") is System.Type fb
                ? AccessTools.Field(fb, "_fallback")?.GetValue(null) as Dictionary<long, long> : null;
            foreach (Actor a in seen)
            {
                _units++;
                a.data.get(KeySide, out int side);
                a.data.get(KeyRidge, out int ridge);
                WorldTile tile = a.current_tile;
                if (side == 1 ? tile.x > ridge + 1 : tile.x < ridge) _crossed++;
                int here = _perTile[tile.tile_id];
                if (here >= 3) _crowd3++;
                if (here > _maxTile) _maxTile = here;
                _ignore += a.countTargetsToIgnore();

                bool shooting = false;
                BaseSimObject t = a.has_attack_target ? a.attack_target : null;
                if (t == null || !t.isAlive()) _idle++;
                else
                {
                    // 原版的射程公式，不经过任何补丁
                    float range = a.getAttackRange() + t.stats["size"];
                    bool inRange = Toolbox.SquaredDistVec2Float(a.current_position, t.current_position) < range * range;
                    if (!inRange) _approach++;
                    else if (Blocked(tile, t.current_tile))
                    {
                        _blocked++;
                        if (fallback != null && fallback.TryGetValue(a.getID(), out long fid) && fid == t.getID()) _blockedFallback++;
                    }
                    else { _shooting++; shooting = true; }
                }
                long id = a.getID();
                if (!shooting && t != null && _lastTile.TryGetValue(id, out int last) && last == tile.tile_id) _stuck++;
                _lastTile[id] = tile.tile_id;
            }
        }

        // 统计用的视线：中间格是高峰就挡；是山也挡，除非射手站在丘陵上。起点终点不算
        static bool Blocked(WorldTile pFrom, WorldTile pTo)
        {
            bool hill = pFrom.Type == TileLibrary.hills;
            int x = pFrom.x, y = pFrom.y, x1 = pTo.x, y1 = pTo.y;
            int dx = Mathf.Abs(x1 - x), dy = Mathf.Abs(y1 - y), sx = x < x1 ? 1 : -1, sy = y < y1 ? 1 : -1, err = dx - dy;
            while (true)
            {
                int e2 = err * 2;
                if (e2 > -dy) { err -= dy; x += sx; }
                if (e2 < dx) { err += dx; y += sy; }
                if (x == x1 && y == y1) return false;
                TileTypeBase type = World.world.tiles_map[x, y].Type;
                if (type != null && (type.summit || (type.mountains && !hill))) return true;
            }
        }

        static bool Flagged(BaseSimObject pObj)
        {
            if (pObj == null || !pObj.isActor()) return false;
            pObj.a.data.get(KeySide, out int side);
            return side != 0;
        }

        [SafeBy("只在 watch 期间临时挂上，自己兜住异常")]
        static void SpawnPostfix(BaseSimObject pInitiator, BaseSimObject pTargetObject, Vector3 pTargetPosition)
        {
            try
            {
                if (!Flagged(pInitiator)) return;
                _shots++;
                WorldTile from = pInitiator.current_tile;
                WorldTile to = pTargetObject?.current_tile ?? World.world.GetTile((int)pTargetPosition.x, (int)pTargetPosition.y);
                if (from != null && to != null && from != to && Blocked(from, to)) _crossShots++;
            }
            catch (System.Exception e) { Dev.Log("! watch spawn " + e.Message); }
        }

        [SafeBy("只在 watch 期间临时挂上，自己兜住异常")]
        static void HitPostfix(Projectile __instance, AttackDataResult __result)
        {
            try
            {
                if (__result.state == ApplyAttackState.Hit && Flagged(__instance.by_who)) _hits++;
            }
            catch (System.Exception e) { Dev.Log("! watch hit " + e.Message); }
        }
    }
}
