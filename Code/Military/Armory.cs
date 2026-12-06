using System;
using System.Linq;
using System.Collections.Generic;
using ai.behaviours;
using HarmonyLib;
using UnityEngine;

namespace DiplomacyOverhaul
{
    // 军械：国家给禁军、各城给本城的地方兵置办制式装备（一种近战武器或弓，加同一材质的头盔、胸甲、靴子）。
    // 每年发完军饷后结算，先国家后城市。国家留出两年禁军军饷，余下的按「军械拨款」的比例置办；
    // 城市留出两年地方兵军饷和一栋建筑的钱，余下的拿一半置办。
    // 材料：国家先按官价收购各城仓库的存货，钱进卖方城市的仓库；城市只用自己仓库的。普通金属不够的向商队买，
    // 秘银、精金只能靠本国（本城）。
    // 装备最差的士兵先换：先从仓库里挑比身上好的（不比制式差的直接用，差的先凑合），再花钱买。
    // 换下的自家造的装备回炉，按材料官价退一半；士兵自己的旧装备还给户籍城的仓库。
    // 九成士兵达到现行制式后，第二年才升一档（新兵年年有，不等全军）；士兵自己有更好的装备就留着。
    // 自家造的装备由出钱的一方修：每年按损耗收修理费，原版的免费修理不管它们
    public static class Armory
    {
        const string KeyTier = "vd_arms_tier";            // kingdom.data / city.data：现行制式的档次
        const string KeyCommon = "vd_arms_common";        // kingdom.data / city.data：一半以上的兵够得着的最高一档，-1 是简陋
        internal const string KeyRole = "vd_arms_role";   // actor.data：兵种，第一次领制式时定下
        const string FlagOfficial = "vd_arms_official";   // item.data：国家造的装备
        const string FlagLocal = "vd_arms_local";         // item.data：城市造的装备
        const int RoleMelee = 1, RoleArcher = 2;

        const int CityBuildReserve = 100;    // 城市再留一栋最贵的建筑的钱（原版要 100 金子）
        const float CityBudgetRate = 0.5f;   // 城市拿储备以外的几成置办
        const int OfficialTries = 3;         // 国家造的装备抽几次词条（原版民间打造是 1 次）
        const int LocalTries = 2;            // 城市造的
        const int CityReserve = 10;          // 每座城留底的材料，原版打造装备要仓库里有 10 份以上
        const float RepairShare = 0.5f;      // 修满一件全坏的装备花它价钱的几成，同原版修理费的系数
        const float MeltShare = 0.5f;        // 回炉退回材料官价的几成
        const float ArcherShare = 0.25f;     // 弓手的比例
        const float ArcherShareBowLovers = 0.5f;
        const float UpgradeShare = 0.9f;     // 多少士兵达到现行制式才升档

        static readonly float[] BudgetRates = { 0f, 0.25f, 0.5f, 1f };
        const int Replacements = 1;          // 补缺换损：只补发，不升级制式

        // 制式的档次：材质、要的材料和份数、每份的官价和商队的价钱（0 是商队不卖）。
        // 各档武器的伤害加成是设置项（Tune.WeaponDamage，按档次顺序）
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
        // 修理按原版遍历装备栏的顺序（头盔、护甲、武器、靴子），只看自家会发的这四类
        static readonly EquipmentType[] RepairSlots = { EquipmentType.Helmet, EquipmentType.Armor, EquipmentType.Weapon, EquipmentType.Boots };

        // 出钱置办军械的一方：国家（city 为空）给禁军，城市给本城的地方兵
        class Arsenal
        {
            public Kingdom kingdom;
            public City city;
            public List<Actor> members;
            public int reserve;
            public int capacity;   // 编制人数：升档看达标的人数占编制的比例，打空了不算达标
            public float rate;
            public bool upgrades;

            public BaseSystemData Data => city != null ? (BaseSystemData)city.data : kingdom.data;
            public string Flag => city != null ? FlagLocal : FlagOfficial;
            public int Tries => city != null ? LocalTries : OfficialTries;
            public Culture Culture => city != null ? city.getCulture() : kingdom.getCulture();
            public int Gold => city != null ? city.getResourcesAmount("gold") : Treasury.Get(kingdom);

            // 材料和回收的来源：国家是本国各城，城市只有自己
            public IEnumerable<City> Stores => city != null ? new[] { city } : kingdom.getCities();

            // 本国（本城）的存货每份多少钱：城市用自己的不花钱
            public int DomesticPrice(Tier pTier) => city != null ? 0 : pTier.price;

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

        // 界面显示的档次：大部分兵实际穿到哪一档，每年结算时统计；还没统计过的显示制式
        static string CommonKey(BaseSystemData pData)
        {
            pData.get(KeyCommon, out int v, -2);
            if (v == -2) v = TierOf(pData);
            return v < 0 ? "vd_arms_tier_none" : "vd_arms_tier_" + v;
        }

        public static string TierKey(Kingdom pKingdom) => CommonKey(pKingdom.data);

        public static string TierKey(City pCity) => CommonKey(pCity.data);

        // 一件装备的价钱：本国（本城）存货按官价，不够的按商队的价钱，加上工钱（按档次）。材料凑不齐返回 -1
        static int Cost(Arsenal pArsenal, Tier pTier)
        {
            int domestic = Mathf.Min(pTier.amount, Stock(pArsenal.Stores, pTier.resource));
            int rest = pTier.amount - domestic;
            if (rest > 0 && pTier.import == 0) return -1;
            int cost = domestic * pArsenal.DomesticPrice(pTier) + rest * pTier.import + Mathf.CeilToInt(pTier.value / 10f);
            return pArsenal.city != null ? cost : Efficiency.Price(pArsenal.kingdom, cost);
        }

        // 一件装备按商队价算的价钱（秘银、精金按官价），修理费照这个算
        static int ListPrice(Tier pTier) =>
            pTier.amount * (pTier.import > 0 ? pTier.import : pTier.price) + Mathf.CeilToInt(pTier.value / 10f);

        public static bool IsOfficial(Item pItem) => pItem?.data != null && pItem.data.hasFlag(FlagOfficial);

        public static bool IsLocal(Item pItem) => pItem?.data != null && pItem.data.hasFlag(FlagLocal);

        // 拿着国家、城市造的武器，单位伤害乘的倍数。原版武器只加几点固定伤害，比不过按比例减伤的护甲；
        // 按档次再乘一个比例，铜到钢之间就能拉开差距。坏了的减半，同原版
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

        // 升到这一档要材料够全军换装：商队卖的总买得到，秘银、精金看本国（本城）的存货
        static bool Available(Arsenal pArsenal, Tier pTier) =>
            pTier.import > 0 || Stock(pArsenal.Stores, pTier.resource) >= pArsenal.members.Count * Slots.Length * pTier.amount;

        public static void UpdateAll()
        {
            if (!Military.On || !Tune.Armory.On) return;
            foreach (Kingdom k in Clock.Settling())
            {
                if (!k.isAlive() || !k.isCiv()) continue;
                int option = Policies.Value(k, Policies.Arms);
                if (option > 0)
                    Update(new Arsenal
                    {
                        kingdom = k,
                        members = Members(k),
                        reserve = Treasury.Reserve(k),
                        capacity = k.getCities().Sum(c => Guard.Quota(c)),
                        rate = BudgetRates[option],
                        upgrades = option > Replacements
                    });
            }
        }

        // 地方兵按城错开结算：每座城按编号固定一个月，一年结一次，免得大国的所有城挤在国家结算的那一帧。
        // 没有记录的城（新城、旧存档）当作今年结过，明年到自己的月份再结；卡顿跳过了那个月就在下一年补上
        const string KeyCitySettled = "vd_arms_settled";   // city.data：地方兵军械结算过的年份

        static int CityMonth(City pCity) => (int)(pCity.id % 12) + 1;

        public static void UpdateCities()
        {
            if (!Military.On) return;
            int year = Date.getCurrentYear(), month = Date.getCurrentMonth();
            foreach (Kingdom k in new List<Kingdom>(World.world.kingdoms))
            {
                if (!k.isAlive() || !k.isCiv()) continue;
                foreach (City city in new List<City>(k.getCities()))
                {
                    city.data.get(KeyCitySettled, out int done, -1);
                    if (done < 0)
                    {
                        city.data.set(KeyCitySettled, year);
                        continue;
                    }
                    if (done >= year || (month < CityMonth(city) && done >= year - 1)) continue;
                    UpdateCity(city);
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

        // 统计大部分兵实际穿到哪一档：一个兵按他最差的那件算，取一半以上的兵够得着的最高一档。没有兵时不显示统计，照制式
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
            // 装备分先算好再排：比较的结果和每次现算一样，排出的顺序也一样
            var scores = new Dictionary<Actor, int>(members.Count);
            foreach (Actor a in members) scores[a] = Score(a);
            members.Sort((x, y) => scores[x].CompareTo(scores[y]));
            foreach (Actor a in members) Role(a, archers, ref archerCount, ref assigned);

            Reclaim(pArsenal, melee, tier);

            int budget = Mathf.FloorToInt((pArsenal.Gold - pArsenal.reserve) * pArsenal.rate);
            if (budget <= 0) return;
            int fill = FillTier(pArsenal, tier, budget);
            int spent = 0;
            bool broke = false;
            foreach (Actor a in members)
            {
                a.data.get(KeyRole, out int role, RoleMelee);
                foreach (EquipmentType slot in Slots)
                {
                    string subtype = slot == EquipmentType.Weapon ? (role == RoleArcher ? "bow" : melee) : SlotName(slot);
                    if (!Needs(a, slot, subtype, tier)) continue;
                    int top = a.equipment.getSlot(slot).getItem() == null ? fill : tier;
                    broke = !Issue(pArsenal, a, slot, subtype, top, tier, budget - spent, ref spent);
                    if (broke) break;
                }
                if (broke) break;
            }
            pArsenal.Spend(spent);
        }

        // 达到制式的兵够不够 pNeed 个：数够就停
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

        // 空着的部位按哪一档发：今年的钱够把空位都配齐的最高一档，最低是铜。
        // 平时只补几个新兵，照制式发；打光后缺口大，先发便宜的凑合，以后按装备最差的先换慢慢换成制式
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

        // 修自家造的装备：先于置办新装备，用储备以外的钱，不按比例。修理费按损耗的比例算，钱不够就停
        static void Repair(Arsenal pArsenal, int pBudget)
        {
            float spent = 0f;
            bool broke = false;
            float factor = pArsenal.city != null ? 1f : Efficiency.CostFactor(pArsenal.kingdom);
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

        // 回收：仓库里的装备，挑比身上好的发给不到制式的士兵，每次拿最好的一件（同档的取仓库顺序里的第一件）。
        // 武器要合兵种：弓手只拿弓，近战兵只拿近战武器。
        // 开始时把各城仓库按部位建一次索引（档次从高到低，同档按城、仓库里的顺序），不再每个兵每个部位扫一遍全部仓库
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
                    string subtype = type == EquipmentType.Weapon ? (role == RoleArcher ? "bow" : pMelee) : SlotName(type);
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
                    // 换下的旧装备可能放回户籍城的仓库（满了会挤掉一件更差的）：按那座城仓库的现状重建这一类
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

        // 禁军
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

        // 本城的地方兵
        internal static List<Actor> LocalMembers(City pCity)
        {
            var list = new List<Actor>();
            List<Actor> warriors = Warriors(pCity);
            if (warriors == null) return list;
            foreach (Actor a in warriors)
                if (a.isAlive() && !Guard.IsMember(a) && a.understandsHowToUseItems()) list.Add(a);
            return list;
        }

        // 文化偏好的近战武器，没有就用剑
        static string MeleeWeapon(Culture pCulture)
        {
            if (pCulture != null)
                foreach (string s in pCulture._preferred_weapons_craft_subtypes)
                    if (s != "bow" && AssetManager.items.get(s + "_" + Tiers[0].material) != null) return s;
            return "sword";
        }

        static float ArcherShareOf(Culture pCulture) =>
            pCulture != null && pCulture.hasTrait("bow_lovers") ? ArcherShareBowLovers : ArcherShare;

        // 兵种第一次领制式时定下：手里拿着弓的当弓手，其余按比例补足弓手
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

        // 这个兵的这件装备不到制式：空着、档次不到，或同一档次但材质、武器种类和制式不一样（比制式好的不算）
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

        // 这个兵还有装备不到这一档的制式
        static bool Short(Actor pActor, string pMelee, int pTier)
        {
            pActor.data.get(KeyRole, out int role, RoleMelee);
            foreach (EquipmentType slot in Slots)
            {
                string subtype = slot == EquipmentType.Weapon ? (role == RoleArcher ? "bow" : pMelee) : SlotName(slot);
                if (Needs(pActor, slot, subtype, pTier)) return true;
            }
            return false;
        }

        // 发一件：从 pTop 往下挑材料买得到的一档。钱不够返回 false，今年不再置办。
        // 普通金属商队总有，凑不齐材料的只会是秘银、精金，这时退到钢。
        // 只换比手上好的；同一档次的只在发制式时换（换成制式的材质和武器种类）
        static bool Issue(Arsenal pArsenal, Actor pActor, EquipmentType pSlot, string pSubtype, int pTop, int pStandard, int pBudget, ref int pSpent)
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
                Item item = World.world.items.generateItem(asset, pActor.kingdom, pArsenal.city?.name ?? pArsenal.kingdom.name, pArsenal.Tries, pActor);
                item.data.addFlag(pArsenal.Flag);
                Retire(pArsenal, pActor, slot);
                slot.setItem(item, pActor);
                pActor.setStatsDirty();
                return true;
            }
            return true;
        }

        // 换下这件旧装备：自家造的回炉，退钱（玩家收藏的、永恒的不能销毁，照私物处理）；
        // 别处来的、士兵自己的还给户籍城的仓库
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

        // 仓库里能拿来打装备的材料：每座城留底，多出的才用
        static int Stock(IEnumerable<City> pCities, string pResource)
        {
            int sum = 0;
            foreach (City city in pCities)
                sum += Mathf.Max(0, city.getResourcesAmount(pResource) - CityReserve);
            return sum;
        }

        internal static int Stock(Kingdom pKingdom, string pResource) => Stock(pKingdom.getCities(), pResource);

        // 用仓库里的存货：存货多的城先出，按官价付钱给它（城市用自己的不付钱）。不够的部分是向商队买的，钱流出本国
        static void Buy(Arsenal pArsenal, string pResource, int pAmount, int pPrice)
        {
            while (pAmount > 0)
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
                if (pPrice > 0) seller.addResourcesToRandomStockpile("gold", n * pPrice);
                pAmount -= n;
            }
        }
    }

    // 原版士兵在有兵营的城里免费修装备。禁军身上的国家造装备、地方兵身上的城市造装备由出钱的一方修
    // （见 Armory.Repair），这里跳过；其余照抄原版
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
                // 已经修了一部分就不再交给原版，免得再扣一遍钱
                if (!repaired) return true;
                pActor.setStatsDirty();
                __result = BehResult.Continue;
                return false;
            }
        }
    }
}
