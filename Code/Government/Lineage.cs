using System;
using HarmonyLib;

namespace DiplomacyOverhaul
{
    // 原版仅在父母在任时赋予氏族；此处改为沿承嗣线向下延续最多 Generations 代
    public static class Lineage
    {
        const string KeyGen = "vd_clan_gen";
        const int Generations = 3;

        public static void MarkOffice(Actor pActor)
        {
            if (pActor == null || pActor.data == null) return;
            pActor.data.set(KeyGen, 0);
        }

        // 未记录代数的族人多为原版在任者的子女，默认按 1 代处理
        static int Gen(Actor pActor)
        {
            if (pActor.isKing() || pActor.isCityLeader()) return 0;
            pActor.data.get(KeyGen, out int gen, 1);
            return gen;
        }

        public static void OnBirth(Actor pParent1, Actor pParent2, Actor pBaby)
        {
            if (pBaby.hasClan())
            {
                pBaby.data.set(KeyGen, 1);
                return;
            }
            Actor heir = LineParent(pParent1, pParent2, pBaby);
            if (heir == null || !heir.hasClan()) return;
            int gen = Gen(heir) + 1;
            if (gen > Generations || heir.clan.isFull()) return;
            pBaby.setClan(heir.clan);
            pBaby.data.set(KeyGen, gen);
        }

        static Actor LineParent(Actor pParent1, Actor pParent2, Actor pBaby)
        {
            if (pParent2 == null) return pParent1;
            Culture culture = pBaby.culture ?? pParent1.culture;
            bool matri = culture != null && culture.hasTrait("matriarchy");
            bool line1 = matri ? pParent1.isSexFemale() : pParent1.isSexMale();
            bool line2 = matri ? pParent2.isSexFemale() : pParent2.isSexMale();
            if (line1 != line2) return line1 ? pParent1 : pParent2;
            if (!pParent1.hasClan()) return pParent2;
            if (!pParent2.hasClan()) return pParent1;
            return Gen(pParent2) < Gen(pParent1) ? pParent2 : pParent1;
        }
    }

    [HarmonyPatch(typeof(BabyHelper), nameof(BabyHelper.applyParentsMeta))]
    static class Patch_LineageBirth
    {
        static void Postfix(Actor pParent1, Actor pParent2, Actor pBaby)
        {
            if (!Safety.On(Sys.Government)) return;
            try { Lineage.OnBirth(pParent1, pParent2, pBaby); }
            catch (Exception e) { Safety.Fail(Sys.Government, "出生传承", e); }
        }
    }

    [HarmonyPatch(typeof(City), nameof(City.setLeader))]
    static class Patch_LineageLeader
    {
        static void Postfix(City __instance, Actor pActor)
        {
            if (!Safety.On(Sys.Government)) return;
            try { if (pActor != null && __instance.leader == pActor) Lineage.MarkOffice(pActor); }
            catch (Exception e) { Safety.Fail(Sys.Government, "城主任职标记", e); }
        }
    }
}
