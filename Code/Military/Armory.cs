using System;
using System.Linq;
using System.Collections.Generic;
using ai.behaviours;
using HarmonyLib;
using UnityEngine;

namespace DiplomacyOverhaul
{
    public static class Armory
    {
        const string KeyTier = "vd_arms_tier";
        const string KeyCommon = "vd_arms_common";
        // 禁军本年尚未发放的预算、补缺档次与每月发放件数
        const string KeyLeft = "vd_arms_left", KeyFill = "vd_arms_fill", KeyBatch = "vd_arms_batch", KeySince = "vd_arms_since";
        const int MinBatch = 60, Months = 12;
        internal const string KeyRole = "vd_arms_role";
        const string FlagOfficial = "vd_arms_official";
        const string FlagLocal = "vd_arms_local";
        const int RoleMelee = 1, RoleArcher = 2;

        const int CityBuildReserve = 100;
        const float CityBudgetRate = 0.5f;
        const int OfficialTries = 3;
        const int LocalTries = 2;
        const int CityReserve = 10; // 原版打造装备要求仓库存量超过 10
        const float RepairShare = 0.5f;
        const float MeltShare = 0.5f;
        const float ArcherShare = 0.25f;
        const float ArcherShareBowLovers = 0.5f;
        const float UpgradeShare = 0.9f;

        static readonly float[] BudgetRates = { 0f, 0.25f, 0.5f, 1f };
        const int Replacements = 1;

        struct Tier
        {
            public string material, resource;
            public int amount, price, import, value;
        }

        internal const int MetalPrice = 2, MetalImport = 5;

        static readonly Tier[] Tiers =
        {
            new Tier { material = "copper", resource = "common_metals", amount = 1, price = MetalPrice, import = MetalImport, value = 10 },
            new Tier { material = "bronze", resource = "common_metals", amount = 2, price = MetalPrice, import = MetalImport, value = 15 },
            new Tier { material = "iron", resource = "common_metals", amount = 3, price = MetalPrice, import = MetalImport, value = 30 },
            new Tier { material = "steel", resource = "common_metals", amount = 4, price = MetalPrice, import = MetalImport, value = 40 },
            new Tier { material = "mythril", resource = "mythril", amount = 1, price = 20, value = 50 },
            new Tier { material = "adamantine", resource = "adamantine", amount = 1, price = 40, value = 70 },
        };

        static readonly EquipmentType[] Slots = { EquipmentType.Weapon, EquipmentType.Helmet, EquipmentType.Armor, EquipmentType.Boots };
        // 沿用原版装备栏遍历顺序，仅处理制式四类部位
        static readonly EquipmentType[] RepairSlots = { EquipmentType.Helmet, EquipmentType.Armor, EquipmentType.Weapon, EquipmentType.Boots };

        class Arsenal
        {
            public Kingdom kingdom;
            public City city;
            public List<Actor> members;
            public int reserve;
            public int capacity;
            public float rate;
            public bool upgrades;

            public BaseSystemData Data => city != null ? (BaseSystemData)city.data : kingdom.data;
            public string Flag => city != null ? FlagLocal : FlagOfficial;
            public int Tries => city != null ? LocalTries : OfficialTries;
            public Culture Culture => city != null ? city.getCulture() : kingdom.getCulture();
            public int Gold => city != null ? city.getResourcesAmount("gold") : Treasury.Get(kingdom);

            public IEnumerable<City> Stores => city != null ? new[] { city } : kingdom.getCities();

            public int DomesticPrice(Tier pTier) => city != null ? 0 : pTier.price;

            // 单次结算内仅清点一次库存，买料时同步扣减
            readonly Dictionary<string, int> _stock = new Dictionary<string, int>();

            public int StockOf(string pResource)
            {
                if (!_stock.TryGetValue(pResource, out int n)) _stock[pResource] = n = Stock(Stores, pResource);
                return n;
            }

            public void Used(string pResource, int pAmount) => _stock[pResource] = StockOf(pResource) - pAmount;

            public void Spend(int pAmount)
            {
                if (pAmount <= 0) return;
                if (city != null) city.takeResource("gold", Mathf.Min(pAmount, Gold));
                else Ledger.Record(kingdom, Ledger.Flow.Arms, Treasury.Take(kingdom, pAmount));
            }

            public void Refund(int pAmount)
            {
                if (pAmount <= 0) return;
                if (city != null) city.addResourcesToRandomStockpile("gold", pAmount);
                else
                {
                    Treasury.Add(kingdom, pAmount);
                    Ledger.Record(kingdom, Ledger.Flow.Arms, -pAmount);
                }
            }
        }

        public static float BudgetRate(int pOption) => BudgetRates[pOption];

        static int TierOf(BaseSystemData pData)
        {
            pData.get(KeyTier, out int v, 0);
            return Mathf.Clamp(v, 0, Tiers.Length - 1);
        }

        public static int TierOf(Kingdom pKingdom) => TierOf(pKingdom.data);

        public static int TierOf(City pCity) => TierOf(pCity.data);

        static string CommonKey(BaseSystemData pData)
        {
            pData.get(KeyCommon, out int v, -2);
            if (v == -2) v = TierOf(pData);
            return v < 0 ? "vd_arms_tier_none" : "vd_arms_tier_" + v;
        }

        public static string TierKey(Kingdom pKingdom) => CommonKey(pKingdom.data);

        public static string TierKey(City pCity) => CommonKey(pCity.data);

        static int Cost(Arsenal pArsenal, Tier pTier)
        {
            int domestic = Mathf.Min(pTier.amount, pArsenal.StockOf(pTier.resource));
            int rest = pTier.amount - domestic;
            if (rest > 0 && pTier.import == 0) return -1;
            int cost = domestic * pArsenal.DomesticPrice(pTier) + rest * pTier.import + Mathf.CeilToInt(pTier.value / 10f);
            return pArsenal.city != null ? cost : Efficiency.Price(pArsenal.kingdom, Mathf.RoundToInt(cost * Reforms.ArmsCostFactor(pArsenal.kingdom)));
        }

        static int ListPrice(Tier pTier) =>
            pTier.amount * (pTier.import > 0 ? pTier.import : pTier.price) + Mathf.CeilToInt(pTier.value / 10f);

        public static bool IsOfficial(Item pItem) => pItem?.data != null && pItem.data.hasFlag(FlagOfficial);

        public static bool IsLocal(Item pItem) => pItem?.data != null && pItem.data.hasFlag(FlagLocal);

        // 原版武器固定伤害难以对抗比例减伤护甲，按材质档次叠加伤害倍率（破损减半）
        public static float WeaponFactor(Actor pActor)
        {
            if (!Military.On || !Tune.Armory.On || !pActor.canUseItems()) return 1f;
            Item item = pActor.equipment.weapon.getItem();
            if (!IsOfficial(item) && !IsLocal(item)) return 1f;
            string material = item.getAsset().material;
            for (int t = 0; t < Tiers.Length; t++)
                if (Tiers[t].material == material)
                    return 1f + Tune.WeaponDamage[t].Share * (item.isBroken() ? 0.5f : 1f);
            return 1f;
        }

        static bool Available(Arsenal pArsenal, Tier pTier) =>
            pTier.import > 0 || pArsenal.StockOf(pTier.resource) >= pArsenal.members.Count * Slots.Length * pTier.amount;

        public static void UpdateAll()
        {
            if (!Military.On || !Tune.Armory.On) return;
            foreach (Kingdom k in Clock.Settling())
                if (k.isAlive() && k.isCiv()) UpdateKingdom(k);
        }

        internal static void UpdateKingdom(Kingdom pKingdom)
        {
            pKingdom.data.removeInt(KeyLeft);
            Arsenal arsenal = Official(pKingdom);
            if (arsenal != null) Update(arsenal);
        }

        static Arsenal Official(Kingdom k)
        {
            int option = Policies.Value(k, Policies.Arms);
            return option == 0 ? null : new Arsenal
            {
                kingdom = k,
                members = Members(k),
                reserve = Treasury.Reserve(k),
                capacity = k.getCities().Sum(c => Guard.Quota(c)),
                rate = BudgetRates[option],
                upgrades = option > Replacements
            };
        }

        internal static int Pending(Kingdom pKingdom)
        {
            pKingdom.data.get(KeyLeft, out int left, 0);
            return left;
        }

        // 年结算后逐月续发，避免大军换装集中于单帧
        internal static void Continue(Kingdom pKingdom)
        {
            int left = Pending(pKingdom);
            if (left <= 0) return;
            Arsenal arsenal = Tune.Armory.On ? Official(pKingdom) : null;
            if (arsenal == null || arsenal.members.Count == 0)
            {
                pKingdom.data.removeInt(KeyLeft);
                return;
            }
            // 国库暂时买不起最低档一件时余款结转，不做全军排序与清点
            if (Mathf.Min(left, arsenal.Gold - arsenal.reserve) < Cost(arsenal, Tiers[0])) return;
            pKingdom.data.get(KeyFill, out int fill, 0);
            SortByScore(arsenal.members);
            Deliver(arsenal, MeleeWeapon(arsenal.Culture), TierOf(pKingdom), fill, left);
            Census(arsenal);
        }

        // 按城市 ID 分月错峰结算，避免大国所有城市集中于单帧；未记录的城市视为本年已结算
        const string KeyCitySettled = "vd_arms_settled";

        static int CityMonth(City pCity) => (int)(pCity.id % 12) + 1;

        public static void UpdateCities()
        {
            if (!Military.On) return;
            int year = Date.getCurrentYear(), month = Date.getCurrentMonth();
            foreach (Kingdom k in new List<Kingdom>(World.world.kingdoms))
            {
                if (!k.isAlive() || !k.isCiv()) continue;
                Continue(k);
                foreach (City city in new List<City>(k.getCities()))
                {
                    city.data.get(KeyCitySettled, out int done, -1);
                    if (done < 0)
                    {
                        city.data.set(KeyCitySettled, year);
                        continue;
                    }
                    if (done >= year || (month < CityMonth(city) && done >= year - 1)) continue;
                    if (Tune.Armory.On) UpdateCity(city);
                    city.data.set(KeyCitySettled, year);
                }
            }
        }

        internal static void UpdateCity(City pCity) =>
            Update(new Arsenal
            {
                kingdom = pCity.kingdom,
                city = pCity,
                members = LocalMembers(pCity),
                capacity = pCity.getMaxWarriors() - Guard.Quota(pCity),
                reserve = Mathf.CeilToInt(Guard.CountLocal(pCity) * Treasury.PayPerWarrior * Treasury.ReserveYears) + CityBuildReserve,
                rate = CityBudgetRate,
                upgrades = true
            });

        static void Update(Arsenal pArsenal)
        {
            Equip(pArsenal);
            Census(pArsenal);
        }

        static void Census(Arsenal pArsenal)
        {
            List<Actor> members = pArsenal.members;
            if (members.Count == 0)
            {
                pArsenal.Data.removeInt(KeyCommon);
                return;
            }
            int[] counts = new int[Tiers.Length];
            foreach (Actor a in members)
            {
                int worst = int.MaxValue;
                foreach (EquipmentType slot in Slots)
                    worst = Mathf.Min(worst, a.equipment.getSlot(slot).getItem()?.getAsset().equipment_value ?? 0);
                for (int t = Tiers.Length - 1; t >= 0; t--)
                    if (worst >= Tiers[t].value) { counts[t]++; break; }
            }
            int common = -1, reached = 0;
            for (int t = Tiers.Length - 1; t >= 0; t--)
            {
                reached += counts[t];
                if (reached * 2 < members.Count) continue;
                common = t;
                break;
            }
            pArsenal.Data.set(KeyCommon, common);
        }

        static void Equip(Arsenal pArsenal)
        {
            List<Actor> members = pArsenal.members;
            if (members.Count == 0) return;

            string melee = MeleeWeapon(pArsenal.Culture);
            int tier = TierOf(pArsenal.Data);
            if (pArsenal.upgrades && tier < Tiers.Length - 1
                && Reaches(members, melee, tier, Mathf.Max(pArsenal.capacity, members.Count) * UpgradeShare)
                && Available(pArsenal, Tiers[tier + 1]))
            {
                tier++;
                pArsenal.Data.set(KeyTier, tier);
            }

            Repair(pArsenal, pArsenal.Gold - pArsenal.reserve);

            float archers = ArcherShareOf(pArsenal.Culture);
            int archerCount = 0, assigned = 0;
            foreach (Actor a in members)
            {
                a.data.get(KeyRole, out int role, 0);
                if (role == 0) continue;
                assigned++;
                if (role == RoleArcher) archerCount++;
            }
            SortByScore(members);
            foreach (Actor a in members) Role(a, archers, ref archerCount, ref assigned);

            Reclaim(pArsenal, melee, tier);

            int budget = Mathf.FloorToInt((pArsenal.Gold - pArsenal.reserve) * pArsenal.rate);
            if (budget <= 0) return;
            int fill = FillTier(pArsenal, tier, budget);
            if (pArsenal.city == null)
            {
                int needs = 0;
                foreach (Actor a in members)
                {
                    a.data.get(KeyRole, out int role, RoleMelee);
                    foreach (EquipmentType slot in Slots)
                        if (Needs(a, slot, Subtype(slot, role, melee), tier)) needs++;
                }
                pArsenal.Data.set(KeyFill, fill);
                pArsenal.Data.set(KeySince, (float)World.world.getCurWorldTime());
                pArsenal.Data.set(KeyBatch, Mathf.Max(MinBatch, Mathf.CeilToInt(needs / (float)Months)));
            }
            Deliver(pArsenal, melee, tier, fill, budget);
        }

        static void SortByScore(List<Actor> pMembers)
        {
            var scores = new Dictionary<Actor, int>(pMembers.Count);
            foreach (Actor a in pMembers) scores[a] = Score(a);
            pMembers.Sort((x, y) => scores[x].CompareTo(scores[y]));
        }

        static string Subtype(EquipmentType pSlot, int pRole, string pMelee) =>
            pSlot == EquipmentType.Weapon ? (pRole == RoleArcher ? "bow" : pMelee) : SlotName(pSlot);

        // 禁军达到单月件数上限即停，余下预算留待次月；城市军备规模小，一次发完
        static void Deliver(Arsenal pArsenal, string pMelee, int pTier, int pFill, int pBudget)
        {
            int limit = int.MaxValue;
            float since = float.MaxValue;
            if (pArsenal.city == null)
            {
                pArsenal.Data.get(KeyBatch, out limit, MinBatch);
                pArsenal.Data.get(KeySince, out since, float.MaxValue);
            }
            int cash = Mathf.Min(pBudget, pArsenal.Gold - pArsenal.reserve);
            int spent = 0, issued = 0;
            bool broke = false;
            foreach (Actor a in pArsenal.members)
            {
                a.data.get(KeyRole, out int role, 0);
                if (role == 0) continue;
                foreach (EquipmentType slot in Slots)
                {
                    if (issued >= limit) break;
                    string subtype = Subtype(slot, role, pMelee);
                    if (!Needs(a, slot, subtype, pTier)) continue;
                    Item item = a.equipment.getSlot(slot).getItem();
                    // 本年已按补缺档次配发的低档装备留待次年更换，避免逐月重复采购
                    if (item != null && IsOfficial(item) && (float)item.data.created_time >= since) continue;
                    int top = item == null ? pFill : pTier;
                    broke = !Issue(pArsenal, a, slot, subtype, top, pTier, cash - spent, ref spent, ref issued);
                    if (broke) break;
                }
                if (broke || issued >= limit) break;
            }
            pArsenal.Spend(spent);
            if (pArsenal.city != null) return;
            // 仅受件数上限或国库现款限制时结转；余款买不起下一件或全军无可配发则清除
            if (issued >= limit || (broke && cash < pBudget)) pArsenal.Data.set(KeyLeft, pBudget - spent);
            else pArsenal.Data.removeInt(KeyLeft);
        }

        static bool Reaches(List<Actor> pMembers, string pMelee, int pTier, float pNeed)
        {
            int count = 0;
            foreach (Actor a in pMembers)
            {
                if (count >= pNeed) return true;
                if (!Short(a, pMelee, pTier)) count++;
            }
            return count >= pNeed;
        }

        static int FillTier(Arsenal pArsenal, int pTier, int pBudget)
        {
            int empty = 0;
            foreach (Actor a in pArsenal.members)
                foreach (EquipmentType slot in Slots)
                    if (a.equipment.getSlot(slot).getItem() == null) empty++;
            if (empty == 0) return pTier;
            for (int t = pTier; t > 0; t--)
            {
                int cost = Cost(pArsenal, Tiers[t]);
                if (cost >= 0 && cost * empty <= pBudget) return t;
            }
            return 0;
        }

        static void Repair(Arsenal pArsenal, int pBudget)
        {
            float spent = 0f;
            bool broke = false;
            float factor = pArsenal.city != null ? 1f : Efficiency.CostFactor(pArsenal.kingdom) * Reforms.ArmsCostFactor(pArsenal.kingdom);
            foreach (Actor a in pArsenal.members)
            {
                bool repaired = false;
                foreach (EquipmentType type in RepairSlots)
                {
                    Item item = a.equipment.getSlot(type).getItem();
                    if (item == null || !item.data.hasFlag(pArsenal.Flag) || !item.needRepair()) continue;
                    int t = System.Array.FindIndex(Tiers, x => x.material == item.getAsset().material);
                    if (t < 0) continue;
                    float fee = ListPrice(Tiers[t]) * factor * RepairShare * (1f - item.getDurabilityCurrent() / (float)item.getDurabilityMax());
                    broke = spent + fee > pBudget;
                    if (broke) break;
                    spent += fee;
                    item.data.durability = item.getDurabilityMax();
                    repaired = true;
                }
                if (repaired) a.setStatsDirty();
                if (broke) break;
            }
            pArsenal.Spend(Mathf.CeilToInt(spent));
        }

        static void Reclaim(Arsenal pArsenal, string pMelee, int pTier)
        {
            var cities = new List<City>(pArsenal.Stores);
            var cityIndex = new Dictionary<City, int>(cities.Count);
            for (int i = 0; i < cities.Count; i++) cityIndex[cities[i]] = i;
            var index = new List<Stored>[Slots.Length];
            for (int s = 0; s < Slots.Length; s++)
            {
                index[s] = new List<Stored>();
                for (int i = 0; i < cities.Count; i++) AddStored(index[s], cities[i], i, Slots[s]);
                index[s].Sort(StoredOrder);
            }
            foreach (Actor a in pArsenal.members)
            {
                a.data.get(KeyRole, out int role, RoleMelee);
                for (int s = 0; s < Slots.Length; s++)
                {
                    if (index[s].Count == 0) continue;
                    EquipmentType type = Slots[s];
                    string subtype = Subtype(type, role, pMelee);
                    if (!Needs(a, type, subtype, pTier)) continue;
                    ActorEquipmentSlot slot = a.equipment.getSlot(type);
                    int current = slot.getItem()?.getAsset().equipment_value ?? 0;
                    Stored best = null;
                    foreach (Stored st in index[s])
                    {
                        if (st.value <= current) break;
                        if (type == EquipmentType.Weapon && (role == RoleArcher ? st.asset.group_id != "bow" : st.asset.attack_type != WeaponType.Melee)) continue;
                        best = st;
                        break;
                    }
                    if (best == null) continue;
                    best.city.data.equipment.getEquipmentList(type).Remove(best.item.id);
                    best.city._storage_version++;
                    index[s].Remove(best);
                    Retire(pArsenal, a, slot);
                    slot.setItem(best.item, a);
                    // 退役旧装备可能回存户籍城仓库并顶替较差装备，须重建该城该部位索引
                    if (a.city != null && cityIndex.TryGetValue(a.city, out int ci))
                    {
                        index[s].RemoveAll(x => x.cityIdx == ci);
                        AddStored(index[s], a.city, ci, type);
                        index[s].Sort(StoredOrder);
                    }
                }
            }
        }

        class Stored
        {
            public Item item;
            public EquipmentAsset asset;
            public City city;
            public int value, cityIdx, seq;
        }

        static void AddStored(List<Stored> pList, City pCity, int pCityIdx, EquipmentType pType)
        {
            List<long> ids = pCity.data.equipment.getEquipmentList(pType);
            for (int i = 0; i < ids.Count; i++)
            {
                Item item = World.world.items.get(ids[i]);
                if (item == null || item.isCursed()) continue;
                EquipmentAsset asset = item.getAsset();
                pList.Add(new Stored { item = item, asset = asset, city = pCity, value = asset.equipment_value, cityIdx = pCityIdx, seq = i });
            }
        }

        static readonly Comparison<Stored> StoredOrder = (x, y) =>
            x.value != y.value ? y.value.CompareTo(x.value) : x.cityIdx != y.cityIdx ? x.cityIdx.CompareTo(y.cityIdx) : x.seq.CompareTo(y.seq);

        static List<Actor> Warriors(City pCity) =>
            pCity._professions_dict.TryGetValue(UnitProfession.Warrior, out List<Actor> list) ? list : null;

        internal static List<Actor> Members(Kingdom pKingdom)
        {
            var list = new List<Actor>();
            foreach (City city in pKingdom.getCities())
            {
                List<Actor> warriors = Warriors(city);
                if (warriors == null) continue;
                foreach (Actor a in warriors)
                    if (a.isAlive() && Guard.IsMember(a) && a.understandsHowToUseItems()) list.Add(a);
            }
            return list;
        }

        internal static List<Actor> LocalMembers(City pCity)
        {
            var list = new List<Actor>();
            List<Actor> warriors = Warriors(pCity);
            if (warriors == null) return list;
            foreach (Actor a in warriors)
                if (a.isAlive() && !Guard.IsMember(a) && a.understandsHowToUseItems()) list.Add(a);
            return list;
        }

        static string MeleeWeapon(Culture pCulture)
        {
            if (pCulture != null)
                foreach (string s in pCulture._preferred_weapons_craft_subtypes)
                    if (s != "bow" && AssetManager.items.get(s + "_" + Tiers[0].material) != null) return s;
            return "sword";
        }

        static float ArcherShareOf(Culture pCulture) =>
            pCulture != null && pCulture.hasTrait("bow_lovers") ? ArcherShareBowLovers : ArcherShare;

        static int Role(Actor pActor, float pShare, ref int pArchers, ref int pAssigned)
        {
            pActor.data.get(KeyRole, out int role, 0);
            if (role != 0) return role;
            bool bow = pActor.equipment.weapon.getItem()?.getAsset().group_id == "bow";
            role = bow || pArchers < pShare * (pAssigned + 1) ? RoleArcher : RoleMelee;
            pActor.data.set(KeyRole, role);
            pAssigned++;
            if (role == RoleArcher) pArchers++;
            return role;
        }

        static string SlotName(EquipmentType pSlot) =>
            pSlot == EquipmentType.Helmet ? "helmet" : pSlot == EquipmentType.Armor ? "armor" : "boots";

        static int Score(Actor pActor)
        {
            int sum = 0;
            foreach (EquipmentType slot in Slots)
                sum += pActor.equipment.getSlot(slot).getItem()?.getAsset().equipment_value ?? 0;
            return sum;
        }

        static bool Needs(Actor pActor, EquipmentType pSlot, string pSubtype, int pTier)
        {
            Item item = pActor.equipment.getSlot(pSlot).getItem();
            if (item == null) return true;
            if (item.isCursed()) return false;
            EquipmentAsset asset = item.getAsset();
            int value = asset.equipment_value;
            int standard = Tiers[pTier].value;
            if (value > standard) return false;
            if (value < standard) return true;
            return asset.material != Tiers[pTier].material || asset.group_id != pSubtype;
        }

        static bool Short(Actor pActor, string pMelee, int pTier)
        {
            pActor.data.get(KeyRole, out int role, RoleMelee);
            foreach (EquipmentType slot in Slots)
            {
                string subtype = Subtype(slot, role, pMelee);
                if (Needs(pActor, slot, subtype, pTier)) return true;
            }
            return false;
        }

        static bool Issue(Arsenal pArsenal, Actor pActor, EquipmentType pSlot, string pSubtype, int pTop, int pStandard, int pBudget, ref int pSpent, ref int pIssued)
        {
            ActorEquipmentSlot slot = pActor.equipment.getSlot(pSlot);
            int current = slot.getItem()?.getAsset().equipment_value ?? 0;
            for (int t = pTop; t >= 0; t--)
            {
                Tier tier = Tiers[t];
                if (tier.value < current || (tier.value == current && t < pStandard)) break;
                EquipmentAsset asset = AssetManager.items.get(pSubtype + "_" + tier.material) as EquipmentAsset;
                if (asset == null) continue;
                int cost = Cost(pArsenal, tier);
                if (cost < 0) continue;
                if (cost > pBudget) return false;
                Buy(pArsenal, tier.resource, tier.amount, pArsenal.DomesticPrice(tier));
                pSpent += cost;
                pIssued++;
                Item item = World.world.items.generateItem(asset, pActor.kingdom, pArsenal.city?.name ?? pArsenal.kingdom.name, pArsenal.Tries, pActor);
                item.data.addFlag(pArsenal.Flag);
                Retire(pArsenal, pActor, slot);
                slot.setItem(item, pActor);
                pActor.setStatsDirty();
                return true;
            }
            return true;
        }

        // 不可销毁装备（如收藏/永恒）不回炉，按私物退回户籍城仓库
        static void Retire(Arsenal pArsenal, Actor pActor, ActorEquipmentSlot pSlot)
        {
            Item old = pSlot.getItem();
            if (old == null) return;
            pSlot.takeAwayItem();
            int t = System.Array.FindIndex(Tiers, x => x.material == old.getAsset().material);
            if (old.data.hasFlag(pArsenal.Flag) && old.isDestroyable() && t >= 0)
            {
                pArsenal.Refund(Mathf.FloorToInt(Tiers[t].amount * Tiers[t].price * MeltShare));
                return;
            }
            pActor.city?.tryToPutItem(old);
        }

        static int Stock(IEnumerable<City> pCities, string pResource)
        {
            int sum = 0;
            foreach (City city in pCities)
                sum += Mathf.Max(0, city.getResourcesAmount(pResource) - CityReserve);
            return sum;
        }

        internal static int Stock(Kingdom pKingdom, string pResource) => Stock(pKingdom.getCities(), pResource);

        static void Buy(Arsenal pArsenal, string pResource, int pAmount, int pPrice)
        {
            while (pAmount > 0 && pArsenal.StockOf(pResource) > 0)
            {
                City seller = null;
                int best = 0;
                foreach (City city in pArsenal.Stores)
                {
                    int surplus = city.getResourcesAmount(pResource) - CityReserve;
                    if (surplus <= best) continue;
                    seller = city;
                    best = surplus;
                }
                if (seller == null) return;
                int n = Mathf.Min(best, pAmount);
                seller.takeResource(pResource, n);
                pArsenal.Used(pResource, n);
                if (pPrice > 0) seller.addResourcesToRandomStockpile("gold", n * pPrice);
                pAmount -= n;
            }
        }
    }

    // 拦截原版装备修理检查，跳过由 Armory.Repair 统一维护的制式装备
    [HarmonyPatch(typeof(BehCheckCanRepairEquipment), nameof(BehCheckCanRepairEquipment.execute))]
    static class Patch_CheckRepair
    {
        static bool Prefix(Actor pActor, ref BehResult __result)
        {
            if (!Military.On || !Safety.On(Sys.Military)) return true;
            try
            {
                BehResult result = BehResult.Stop;
                if (pActor.hasEquipment())
                {
                    foreach (ActorEquipmentSlot slot in pActor.equipment)
                    {
                        Item item = slot.getItem();
                        if (!item.needRepair() || Patch_Repair.Maintained(pActor, item)) continue;
                        int cost = (int)(item.getAsset().cost_gold * SimGlobals.m.item_repair_cost_multiplier);
                        if (pActor.money >= cost) result = BehResult.Continue;
                    }
                }
                __result = result;
                return false;
            }
            catch (Exception e)
            {
                Safety.Fail(Sys.Military, "检查要不要修装备", e);
                return true;
            }
        }
    }

    [HarmonyPatch(typeof(BehRepairEquipment), nameof(BehRepairEquipment.execute))]
    static class Patch_Repair
    {
        internal static bool Maintained(Actor pActor, Item pItem) =>
            Guard.IsMember(pActor) ? Armory.IsOfficial(pItem) : Armory.IsLocal(pItem);

        static bool Prefix(Actor pActor, ref BehResult __result)
        {
            if (!Military.On || !Safety.On(Sys.Military)) return true;
            bool repaired = false;
            try
            {
                foreach (ActorEquipmentSlot slot in pActor.equipment)
                {
                    Item item = slot.getItem();
                    if (!item.needRepair() || Maintained(pActor, item)) continue;
                    int cost = (int)(item.getAsset().cost_gold * SimGlobals.m.item_repair_cost_multiplier);
                    if (!pActor.hasEnoughMoney(cost)) continue;
                    pActor.spendMoney(cost);
                    item.fullRepair();
                    repaired = true;
                }
                if (repaired) pActor.setStatsDirty();
                __result = BehResult.Continue;
                return false;
            }
            catch (Exception e)
            {
                Safety.Fail(Sys.Military, "修装备", e);
                // 已完成部分修理时不再回退原版，避免重复扣费
                if (!repaired) return true;
                pActor.setStatsDirty();
                __result = BehResult.Continue;
                return false;
            }
        }
    }
}
