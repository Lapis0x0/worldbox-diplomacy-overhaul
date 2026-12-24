using System.Collections.Generic;
using UnityEngine;

namespace DiplomacyOverhaul
{
    public static class Visuals
    {
        static readonly Color ColorSource = new Color(1f, 1f, 1f, 0.35f);
        static readonly Color ColorTarget = new Color(1f, 0.15f, 0.15f, 0.3f);
        static readonly Color ColorRally = new Color(0.3f, 1f, 0.4f, 0.3f);

        static Color TargetColor(Kingdom pSource, City pTarget) =>
            pSource != null && Orders.Friendly(pTarget.kingdom, pSource) ? ColorRally : ColorTarget;

        public static void Init()
        {
            Register(new QuantumSpriteAsset
            {
                id = "vd_arrows",
                id_prefab = "p_mapArrow_line",
                base_scale = 0.5f,
                draw_call = DrawArrows,
                render_map = true,
                render_gameplay = true
            });
            Register(new QuantumSpriteAsset
            {
                id = "vd_zones",
                id_prefab = "p_mapZone",
                base_scale = 1f,
                draw_call = DrawZones,
                render_map = true,
                add_camera_zoom_multiplier = false
            });
            QuantumSpriteAsset armies = AssetManager.quantum_sprites.get("armies");
            if (armies != null) armies.draw_call = DrawArmyFlags;
            QuantumSpriteAsset targets = AssetManager.quantum_sprites.get("arrows_army_targets");
            if (targets != null) targets.draw_call = DrawAttackTargets;
            QuantumSpriteAsset debug = AssetManager.quantum_sprites.get("debug_kingdom_attack_targets");
            if (debug != null) debug.draw_call = DrawDebugTargets;
        }

        // 原版按城市目标绘制，仅能显示地方军；此处按军队目标绘制，禁军一并显示
        static void DrawAttackTargets(QuantumSpriteAsset pAsset)
        {
            if (!Military.On)
            {
                QuantumSpriteLibrary.drawArrowsArmyAttackTargets(pAsset);
                return;
            }
            if (!PlayerConfig.optionBoolEnabled("marks_armies") || !PlayerConfig.optionBoolEnabled("army_targets")) return;
            foreach (Army army in World.world.armies)
            {
                Actor captain = Attacker(army);
                if (captain?.beh_tile_target == null) continue;
                Color color = captain.kingdom.getColor().getColorMainSecond();
                QuantumSpriteLibrary.drawArrowQuantumSprite(pAsset, captain.current_tile.posV3, captain.beh_tile_target.posV3, ref color, captain.city);
            }
        }

        static void DrawDebugTargets(QuantumSpriteAsset pAsset)
        {
            if (!Military.On)
            {
                QuantumSpriteLibrary.debugDrawArrowsKingdomAttackTarget(pAsset);
                return;
            }
            foreach (Army army in World.world.armies)
            {
                Actor captain = Attacker(army);
                if (captain == null) continue;
                QuantumSpriteLibrary.drawArrowQuantumSprite(pAsset, captain.current_tile.posV3, Orders.AttackZone(captain).centerTile.posV3, ref Toolbox.color_red);
            }
        }

        static Actor Attacker(Army pArmy)
        {
            if (pArmy?.data == null || !pArmy.hasCaptain()) return null;
            Actor captain = pArmy.getCaptain();
            return !captain.isRekt() && captain.current_tile != null && captain.isKingdomCiv() && Orders.AttackZone(captain) != null ? captain : null;
        }

        static readonly Sprite LocalFlag = SpriteTextureLoader.getSprite("civ/icons/minimap_flag");
        static readonly Sprite GuardFlag = GuardFlagSprite();

        static Sprite GuardFlagSprite()
        {
            Sprite ours = SpriteTextureLoader.getSprite("ui/Icons/vd_flag_guard");
            if (ours == null) return LocalFlag;
            return Sprite.Create(ours.texture, ours.textureRect, new Vector2(0.5f, LocalFlag.pivot.y / LocalFlag.rect.height), LocalFlag.pixelsPerUnit);
        }

        static readonly Color CountAttack = new Color(1f, 0.45f, 0.4f);
        static readonly Color CountStation = new Color(0.5f, 1f, 0.55f);

        static void ShowCount(QuantumSpriteWithText pSprite, string pText, Color pColor)
        {
            TextMesh text = pSprite.text;
            text.gameObject.SetActive(true);
            text.text = pText;
            text.color = pColor;
            Renderer renderer = text.GetComponent<Renderer>();
            renderer.sortingLayerID = pSprite.sprite_renderer.sortingLayerID;
            renderer.sortingOrder = pSprite.sprite_renderer.sortingOrder;
        }

        static List<Army> CommandedArmies()
        {
            if (!World.world.isAnyPowerSelected()) return BoxCommand.SelectedArmies();
            var list = new List<Army>();
            if (Selected(Powers.CommandArmy) && Powers.AliveArmy(Powers._army)) list.Add(Powers._army);
            return list;
        }

        static void DrawArmyFlags(QuantumSpriteAsset pAsset)
        {
            if (!Military.On)
            {
                QuantumSpriteLibrary.drawArmies(pAsset);
                return;
            }
            if (!PlayerConfig.optionBoolEnabled("marks_armies")) return;
            if (global::Zones.showArmyZones() && global::Zones.showMapNames()) return;
            List<Army> selected = CommandedArmies();
            bool show_all = DebugConfig.isOn(DebugOption.ShowAmountNearArmy);
            int num = 0;
            for (int i = 0; i < World.world.armies.list.Count; i++)
            {
                if (num > 2) break;
                Army army = World.world.armies.list[i];
                if (!army.hasCaptain()) continue;
                Actor captain = army.getCaptain();
                if (captain.isInMagnet() || !captain.current_zone.visible || !captain.isKingdomCiv()) continue;
                Kingdom kingdom = captain.kingdom;
                var sprite = (QuantumSpriteWithText)QuantumSpriteLibrary.drawQuantumSprite(pAsset, captain.current_position, null, kingdom, captain.city);
                bool commanded = Orders.IsCommanded(army);
                if (show_all || commanded || selected.Contains(army))
                    ShowCount(sprite, army.countUnits().ToString(),
                        !commanded ? Color.white : Orders.IsForced(army) ? CountAttack : CountStation);
                else sprite.text.gameObject.SetActive(false);
                if (!pAsset.group_system.is_within_active_index) num++;
                sprite.setSprite(DynamicSprites.getIcon(Guard.Is(army) ? GuardFlag : LocalFlag, kingdom.getColor()));
            }
        }

        // 热重载时资源已存在，Upsert 仅替换绘制回调并保留既有渲染对象
        internal static void Register(QuantumSpriteAsset pAsset)
        {
            QuantumSpriteAsset asset = Core.Upsert(AssetManager.quantum_sprites, pAsset);
            // 原版每帧遍历 _array 缓存，运行期新增资产须置空以触发重建
            AssetManager.quantum_sprites._array = null;
            if (asset.group_system != null) return;
            QuantumSpriteGroupSystem system = new GameObject(asset.id).AddComponent<QuantumSpriteGroupSystem>();
            system.create(asset);
            asset.group_system = system;
            system.turn_off_renderer = asset.turn_off_renderer;
        }

        static bool Selected(string pPower) => World.world.isSelectedPower(pPower);

        static bool AnyOwnPowerSelected() =>
            Selected(Powers.MakeVassal) || Selected(Powers.InciteIndependence) || Selected(Powers.GreatRebellion) || Selected(Powers.Mandate) || Selected(Powers.ReleaseCity)
            || Selected(Powers.CommandArmy) || Selected(Powers.ReleaseArmy)
            || Selected(Annexation.PowerId)
            || Selected(DivineWill.PowerId)
            || Selected(Powers.MoveCapital);

        static Kingdom Alive(Kingdom k) => k != null && !k.isRekt() && !k.isNeutral() ? k : null;
        static City Alive(City c) => c != null && !c.isRekt() ? c : null;

        static City HoveredCity()
        {
            City city = World.world.getMouseTilePosCachedFrame()?.zone_city;
            return city != null && !city.isRekt() && city.kingdom != null && !city.kingdom.isNeutral() ? city : null;
        }

        static void DrawArrows(QuantumSpriteAsset pAsset)
        {
            if (!InputHelpers.mouseSupported || World.world.isBusyWithUI()) return;
            Vector2 mouse = World.world.getMousePos();
            Kingdom source = Alive(Powers._source);

            if (Selected(Powers.CommandArmy) && Powers.AliveArmy(Powers._army))
            {
                ArmyArrow(pAsset, Powers._army, mouse);
            }
            else if (!World.world.isAnyPowerSelected())
            {
                foreach (Army army in BoxCommand.SelectedArmies()) ArmyArrow(pAsset, army, mouse);
            }
            else if (Selected(Powers.CommandArmy) && Powers._command.Second && source != null)
            {
                foreach (Army army in Orders.ArmiesOf(source)) ArmyArrow(pAsset, army, mouse);
            }
            else if (Selected(Powers.ReleaseArmy))
            {
                Kingdom kingdom = HoveredCity()?.kingdom;
                foreach (Army army in World.world.armies)
                    if ((kingdom == null || Orders.KingdomOf(army) == kingdom) && Orders.IsCommanded(army)) DestinationArrow(pAsset, army);
            }
            else if (Selected(Powers.MakeVassal) && Alive(Powers._lord) != null)
            {
                foreach (City city in Powers._lord.getCities()) Arrow(pAsset, city, mouse);
            }
            else if (Selected(Powers.MoveCapital))
            {
                City to = HoveredCity(), from = Alive(to?.kingdom.capital);
                if (from != null && from != to) Arrow(pAsset, from, mouse);
            }
            else if (Selected(Annexation.PowerId) && Alive(Annexation._annexer) != null)
            {
                foreach (City city in Annexation._annexer.getCities()) Arrow(pAsset, city, mouse);
            }
        }

        static void ArmyArrow(QuantumSpriteAsset pAsset, Army pArmy, Vector2 pTo)
        {
            Actor lead = pArmy.getCaptain();
            if (lead == null || lead.isRekt()) lead = pArmy.units[0];
            Color color = pArmy.getColor().getColorMainSecond();
            QuantumSpriteLibrary.drawArrowQuantumSprite(pAsset, lead.current_position, pTo, ref color);
        }

        static void DestinationArrow(QuantumSpriteAsset pAsset, Army pArmy)
        {
            WorldTile to = Orders.Destination(pArmy);
            if (to != null) ArmyArrow(pAsset, pArmy, to.posV);
        }

        static void Arrow(QuantumSpriteAsset pAsset, City pFrom, Vector2 pTo)
        {
            WorldTile tile = pFrom.getTile();
            if (tile == null) return;
            Color color = pFrom.kingdom.getColor().getColorMainSecond();
            QuantumSpriteLibrary.drawArrowQuantumSprite(pAsset, tile.posV, pTo, ref color);
        }

        static void DrawZones(QuantumSpriteAsset pAsset)
        {
            if (World.world.isBusyWithUI()) return;
            City hovered = HoveredCity();
            if (!World.world.isAnyPowerSelected())
            {
                List<Army> armies = BoxCommand.SelectedArmies();
                if (armies.Count > 0 && hovered != null)
                    Zones(pAsset, hovered.zones, BoxCommand.AllStationedAt(armies, World.world.getMouseTilePosCachedFrame())
                        ? ColorSource : TargetColor(Orders.KingdomOf(armies[0]), hovered));
                return;
            }
            if (!AnyOwnPowerSelected()) return;
            Kingdom source = Alive(Powers._source);
            Kingdom lord = Alive(Powers._lord);

            if (Selected(Powers.CommandArmy) && !Powers._command.Second)
            {
                Army army = Powers.AliveArmy(Powers._army) ? Powers._army : null;
                if (army != null && hovered != null && Powers.ArmyUnderCursor() != army)
                    Zones(pAsset, hovered.zones, hovered == Orders.GetGarrison(army) ? ColorSource : TargetColor(Orders.KingdomOf(army), hovered));
            }
            else if (Selected(Powers.CommandArmy))
            {
                if (source != null) Kingdom(pAsset, source, ColorSource);
                if (hovered != null)
                {
                    if (source == null) Kingdom(pAsset, hovered.kingdom, ColorSource);
                    else Zones(pAsset, hovered.zones, TargetColor(source, hovered));
                }
            }
            else if (Selected(Powers.MakeVassal))
            {
                if (lord != null) Kingdom(pAsset, lord, ColorSource);
                if (hovered != null && hovered.kingdom != lord) Kingdom(pAsset, hovered.kingdom, lord != null ? ColorTarget : ColorSource);
            }
            else if (Selected(Powers.Mandate))
            {
                if (hovered != null) Kingdom(pAsset, hovered.kingdom, Cycle.PhaseColor(hovered.kingdom) ?? ColorSource);
            }
            else if (Selected(Powers.InciteIndependence) || Selected(Powers.GreatRebellion))
            {
                if (hovered != null) Kingdom(pAsset, hovered.kingdom, ColorSource);
            }
            else if (Selected(Annexation.PowerId))
            {
                Kingdom annexer = Alive(Annexation._annexer);
                if (annexer != null) Kingdom(pAsset, annexer, ColorSource);
                if (hovered == null || hovered.kingdom == annexer) return;
                if (annexer == null) Kingdom(pAsset, hovered.kingdom, ColorSource);
                else if (Annexation._mode.Second) Kingdom(pAsset, hovered.kingdom, ColorTarget);
                else Zones(pAsset, hovered.zones, ColorTarget);
            }
            else if (Selected(Powers.ReleaseArmy))
            {
                if (hovered != null && Orders.CommandedOf(hovered.kingdom).Count > 0)
                    Kingdom(pAsset, hovered.kingdom, ColorSource);
            }
            else if (Selected(DivineWill.PowerId))
            {
                if (hovered == null || DivineWill.Covered(hovered) is not List<City> covered) return;
                foreach (City city in covered) Zones(pAsset, city.zones, ColorSource);
            }
            else if (Selected(Powers.MoveCapital))
            {
                if (hovered == null) return;
                City capital = Alive(hovered.kingdom.capital);
                if (capital != null) Zones(pAsset, capital.zones, ColorSource);
                if (capital != hovered) Zones(pAsset, hovered.zones, ColorTarget);
            }
            else if (Selected(Powers.ReleaseCity))
            {
                if (hovered != null) Zones(pAsset, hovered.zones, ColorSource);
            }
        }

        static void Zones(QuantumSpriteAsset pAsset, List<TileZone> pZones, Color pColor) =>
            QuantumSpriteLibrary.colorZones(pAsset, pZones, pColor);

        static void Kingdom(QuantumSpriteAsset pAsset, Kingdom pKingdom, Color pColor)
        {
            foreach (City city in pKingdom.getCities()) Zones(pAsset, city.zones, pColor);
        }
    }
}
