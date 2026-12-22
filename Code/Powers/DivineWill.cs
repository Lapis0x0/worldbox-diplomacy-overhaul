using System.Collections.Generic;
using NeoModLoader.General;
using UnityEngine;

namespace DiplomacyOverhaul
{
    // 「收回神意」神力：清除玩家在立场坐标图上拖动氏族留下的立场偏移与入团保护，三档分别作用于国家、家族与集团。
    // 集团归属不变，此后由各氏族自行去留
    public static class DivineWill
    {
        public const string PowerId = "vd_withdraw_will";

        class Target
        {
            public string name;
            public readonly List<Branch> branches = new List<Branch>();
            public readonly List<City> cities = new List<City>();
        }

        static ModePower _mode;

        public static void Init()
        {
            WorldCache.OnClear(() => _hovered = null);
            _mode = ModePower.Register(new ModePower
            {
                id = PowerId,
                names = new[] { "vd_annex_kingdom", "vd_will_clan", "vd_bloc_window_tab" },
                dots = new[] { "kingdom_on", "units_on", "banner_on" },
                prompt = () => LM.Get(new[] { "vd_tip_pick_release", "vd_tip_pick_will_clan", "vd_tip_pick_will_bloc" }[_mode.Mode]),
                onSwitch = () =>
                {
                    _hovered = null;
                    // 原版氏族视图默认以君主的氏族标示全国，看不出各城归属，故用城市视图
                    AssetManager.powers.get(PowerId).force_map_mode = _mode.Mode == 0 ? MetaType.Kingdom : MetaType.City;
                }
            });
            Core.Upsert(AssetManager.powers, new GodPower
            {
                id = PowerId,
                name = PowerId,
                force_map_mode = MetaType.Kingdom,
                can_drag_map = true,
                select_button_action = _ =>
                {
                    _mode.Begin();
                    return false;
                },
                click_special_action = (pTile, _) => Click(pTile)
            });
        }

        static Target TargetAt(City pCity)
        {
            Kingdom k = pCity.kingdom;
            var target = new Target { name = k.data.name };
            if (_mode.Mode == 0)
            {
                target.branches.AddRange(Branches.Where(b => b.kingdom == k.id));
                target.cities.AddRange(k.getCities());
                return target;
            }
            List<ParliamentClan> clans = Parliament.Clans(k);
            ParliamentClan holder = clans.Find(c => c.cities.Contains(pCity));
            if (holder == null) return null;
            target.name = holder.clan.name;
            if (_mode.Mode == 1)
            {
                target.branches.AddRange(Branches.Where(b => b.clan == holder.clan));
                var holdings = new List<(City city, Clan clan, bool cadet)>();
                foreach (Kingdom other in World.world.kingdoms)
                    if (other.isAlive() && other.isCiv()) Parliament.Holdings(other, holdings);
                foreach (var (city, clan, _) in holdings)
                    if (clan == holder.clan) target.cities.Add(city);
                return target;
            }
            Bloc bloc = Blocs.Find(Blocs.Of(k, clans), holder);
            if (bloc == null) return target;
            target.name = Blocs.Name(bloc);
            foreach (ParliamentClan m in bloc.members)
            {
                if (m.branch != null) target.branches.Add(m.branch);
                target.cities.AddRange(m.cities);
            }
            return target;
        }

        static bool Click(WorldTile pTile)
        {
            if (Powers.KingdomAt(pTile) == null) return false;
            Target target = TargetAt(pTile.zone.city);
            if (target == null) return false;
            bool any = false;
            foreach (Branch b in target.branches) any |= Withdraw(b);
            bool alone = _mode.Mode == 2 && target.cities.Count == 0;
            Powers.Tip(LM.Get(alone ? "vd_tip_will_no_bloc" : any ? "vd_tip_will_withdrawn" : "vd_tip_will_none").Replace("$name$", target.name));
            return any;
        }

        static bool Withdraw(Branch pBranch)
        {
            Kingdom k = World.world.kingdoms.get(pBranch.kingdom);
            bool any = k != null && Blocs.Unprotect(k, pBranch.id);
            if (pBranch.gx == 0f && pBranch.gy == 0f) return any;
            pBranch.gx = pBranch.gy = 0f;
            Branches.SaveVoice(pBranch);
            return true;
        }

        // ---- 悬停高亮 ----

        const float HoverSeconds = 0.5f;
        static City _hovered;
        static float _hoverUntil;
        static List<City> _hoverCities;

        // 点击 pCity 所影响的城市；每帧调用，结果短暂缓存。换城时显示其所属家族或集团
        internal static List<City> Covered(City pCity)
        {
            bool moved = _hovered != pCity;
            if (moved || Time.unscaledTime > _hoverUntil)
            {
                Target target = TargetAt(pCity);
                _hovered = pCity;
                _hoverUntil = Time.unscaledTime + HoverSeconds;
                _hoverCities = target?.cities;
                if (moved && _mode.Mode > 0 && target != null) Powers.Tip(target.name);
            }
            return _hoverCities;
        }
    }
}
