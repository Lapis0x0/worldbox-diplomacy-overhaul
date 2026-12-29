using System;
using System.IO;
using System.Reflection;
using HarmonyLib;
using NeoModLoader.api;
using NeoModLoader.General;
using NeoModLoader.utils;
using UnityEngine;

namespace DiplomacyOverhaul
{
    // Start 需保持幂等，以支持开发热重载在已注册资源的实例中重复执行
    public static class Core
    {
        const string HarmonyId = "lapis0x0.diplomacy_overhaul";

        static Harmony _harmony;

        // NML 停用加载失败的模组时不会卸载补丁，须自行卸载，防止已挂载的补丁在资源未注册时继续运行
        public static void Start(ModConfig pConfig, string pFolder)
        {
            try { Load(pConfig, pFolder); }
            catch
            {
                Stop();
                throw;
            }
        }

        static void Load(ModConfig pConfig, string pFolder)
        {
            Settings.Config = pConfig;
            Tune.Load();
            Perf.Perf.Start();
            Perf.Dev.Start(pFolder);
            LoadIcons(pFolder);
            _harmony = new Harmony(HarmonyId);
            _harmony.PatchAll(typeof(Core).Assembly);
            if (Perf.Dev.Enabled) Safety.Audit(_harmony);
            Vassals.Init();
            Independence.Init();
            Feudal.Init();
            Government.Init();
            Policies.Init();
            Efficiency.Init();
            Cycle.Init();
            Assimilation.Init();
            Treasury.Init();
            Military.Init();
            Buildings.Init();
            Parliament.Init();
            Blocs.Init();
            Situations.Init();
            Reforms.Init();
            PeaceTalks.Init();
            Appanage.Init();
            DirectRule.Init();
            Integration.Init();
            WorldLogs.Init();
            AllianceView.Init();
            BlocMapView.Init();
            Powers.Init();
            Orders.Init();
            Visuals.Init();
            SituationMarks.Init();
            Borders.BorderMap.Init();
            BoxCommand.Init();
            ParliamentWindow.Init();
            ElectionWindow.Init();
            ClanRelationsView.Init();
            VassalsView.Init();
            TreasuryWindow.Init();
            ClanPoliticsTab.Init();
            SituationWindow.Init();
            ReformWindow.Init();
            SettingsWindow.Init();
            BlocListWindow.Init();
            SituationListWindow.Init();
            BlocWindow.Init();
            ModTab.Build();
            BlocMapView.BuildButton();
            SituationListWindow.BuildButtons();
        }

        public static void Stop()
        {
            Perf.Dev.Stop();
            _harmony?.UnpatchSelf();
            _harmony = null;
        }

        // 重新注册图标并清除 SpriteTextureLoader 缓存，使热重载生效
        static void LoadIcons(string pFolder)
        {
            string root = Path.Combine(pFolder, "GameResources");
            if (!Directory.Exists(root)) return;
            foreach (string file in Directory.GetFiles(root, "*.png", SearchOption.AllDirectories))
            {
                Sprite[] sprites = SpriteLoadUtils.LoadSprites(file);
                if (sprites.Length == 0) continue;
                string path = file.Substring(root.Length + 1).Replace('\\', '/');
                path = path.Substring(0, path.Length - ".png".Length);
                ResourcesPatch.PatchResource(path, sprites[0]);
                SpriteTextureLoader._cached_sprites.Remove(path);
            }
        }

        // 已存在资源时原地更新字段与委托，保持既有外部引用有效
        public static T Upsert<T>(AssetLibrary<T> pLibrary, T pAsset) where T : Asset
        {
            if (!pLibrary.dict.TryGetValue(pAsset.id, out T existing)) return pLibrary.add(pAsset);
            foreach (FieldInfo field in typeof(T).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                Type type = field.FieldType;
                if (typeof(Delegate).IsAssignableFrom(type) || type.IsPrimitive || type.IsEnum || type == typeof(string))
                    field.SetValue(existing, field.GetValue(pAsset));
            }
            return existing;
        }
    }
}
