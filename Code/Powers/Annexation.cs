using NeoModLoader.General;

namespace DiplomacyOverhaul
{
    // 「吞并」神力：先选吞并方，再选目标；两档分别为吞并城市与吞并国家
    public static class Annexation
    {
        public const string PowerId = "vd_annex";

        internal static Kingdom _annexer;
        internal static ModePower _mode;

        public static void Init()
        {
            WorldCache.OnClear(() => _annexer = null);
            _mode = ModePower.Register(new ModePower
            {
                id = PowerId,
                names = new[] { "vd_annex_city", "vd_annex_kingdom" },
                dots = new[] { "cities_on", "kingdom_on" },
                prompt = () => Annexer != null ? TargetTip(Annexer) : LM.Get("vd_tip_pick_annexer"),
                onSwitch = () => AssetManager.powers.get(PowerId).force_map_mode = _mode.Second ? MetaType.Kingdom : MetaType.City
            });
            Core.Upsert(AssetManager.powers, new GodPower
            {
                id = PowerId,
                name = PowerId,
                force_map_mode = MetaType.City,
                can_drag_map = true,
                select_button_action = _ =>
                {
                    _annexer = null;
                    _mode.Begin();
                    return false;
                },
                click_special_action = (pTile, _) => Click(pTile)
            });
        }

        static Kingdom Annexer => _annexer != null && !_annexer.isRekt() ? _annexer : null;

        static bool Click(WorldTile pTile)
        {
            Kingdom k = Powers.KingdomAt(pTile);
            if (k == null) return false;
            Kingdom annexer = Annexer;
            if (annexer == null)
            {
                _annexer = k;
                Powers.Tip(TargetTip(k));
                return false;
            }
            if (annexer == k)
            {
                _annexer = null;
                WorldTip.showNow("vd_tip_cancelled", true, "top");
                return false;
            }
            City city = pTile.zone.city;
            string cityName = city.data.name, from = k.data.name;
            bool all = _mode.Second || k.countCities() <= 1;
            string error = all ? CityActions.Annex(annexer, k) : CityActions.TransferCity(city, annexer);
            if (error != null)
            {
                WorldTip.showNow(error, true, "top");
                return false;
            }
            // 保留吞并方，以便连续选取目标
            Powers.Tip(LM.Get(all ? "vd_tip_annexed" : "vd_tip_annexed_city").Replace("$survivor$", annexer.data.name)
                .Replace("$absorbed$", from).Replace("$city$", cityName));
            return true;
        }

        static string TargetTip(Kingdom pAnnexer) =>
            LM.Get(_mode.Second ? "vd_tip_pick_annexed" : "vd_tip_pick_annexed_city").Replace("$kingdom$", pAnnexer.data.name);
    }
}
