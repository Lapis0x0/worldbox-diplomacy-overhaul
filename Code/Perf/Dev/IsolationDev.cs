using System;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace DiplomacyOverhaul.Perf
{
    // 构造异常归因的测试局面：其他模组抛出异常、单位没有所属国家
    static class IsolationDev
    {
        static Actor _unit;
        static Kingdom _kingdom;
        static ActorAsset _asset;

        // 以另一个已加载模组的 UID 为程序集名，动态生成抛异常的方法，使堆栈落在该模组名下
        public static void ThrowAsMod(bool pOn)
        {
            Dev_ThrowInCity.Foreign = null;
            if (!pOn) return;
            foreach (NeoModLoader.api.IMod mod in NeoModLoader.WorldBoxMod.LoadedMods)
            {
                NeoModLoader.api.ModDeclare decl = mod?.GetDeclaration();
                if (decl == null || mod.GetType().FullName == typeof(Main).FullName) continue;
                TypeBuilder type = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName(decl.UID), AssemblyBuilderAccess.Run)
                    .DefineDynamicModule("main").DefineType("DevForeign", TypeAttributes.Public);
                ILGenerator il = type.DefineMethod("Throw", MethodAttributes.Public | MethodAttributes.Static, typeof(void), Type.EmptyTypes).GetILGenerator();
                il.Emit(OpCodes.Ldstr, "safety throw mod");
                il.Emit(OpCodes.Newobj, AccessTools.Constructor(typeof(InvalidOperationException), new[] { typeof(string) }));
                il.Emit(OpCodes.Throw);
                Dev_ThrowInCity.Foreign = (Action)type.CreateType().GetMethod("Throw").CreateDelegate(typeof(Action));
                Dev.Log($"  以模组 {decl.Name} 的名义抛出异常");
                return;
            }
            Dev.Log("! 没有加载其他模组");
        }

        // plain：只清空国家；species：同时把物种的野生王国改为未登记的 id；off：恢复
        public static void Orphan(string pMode)
        {
            if (_unit != null)
            {
                _unit.asset = _asset;
                _unit.kingdom = _kingdom;
                _unit = null;
            }
            if (pMode == "off") return;
            foreach (Actor a in World.world.units)
            {
                if (a == null || !a.isAlive() || a.kingdom == null || !a.kingdom.wild) continue;
                _unit = a;
                _asset = a.asset;
                _kingdom = a.kingdom;
                break;
            }
            if (_unit == null) { Dev.Log("! 没有野生单位"); return; }
            if (pMode == "species")
            {
                var clone = (ActorAsset)AccessTools.Method(typeof(object), "MemberwiseClone").Invoke(_asset, null);
                clone.id = "vd_dev_orphan";
                clone.kingdom_id_wild = "vd_dev_missing";
                _unit.asset = clone;
            }
            _unit.kingdom = null;
            Dev.Log($"  {_unit.asset.id} 已没有所属国家");
        }
    }
}
