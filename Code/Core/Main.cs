using System;
using System.Collections.Generic;
using System.IO;
using NeoModLoader.api;
using NeoModLoader.constants;
using Newtonsoft.Json;

namespace DiplomacyOverhaul
{
    public class Main : BasicMod<Main>
    {
        // 兼容旧模组 ID（shizhiyun_diplomacy_overhaul）遗留的配置文件
        const string OldConfigFile = "SHIZHIYUN_DIPLOMACY_OVERHAUL.config";

        protected override void OnModLoad()
        {
            string folder = GetDeclaration().FolderPath;
            MoveOldSettings(GetConfig());
            Core.Start(GetConfig(), folder);
            DevReload.Install(gameObject, folder, GetConfig());
            LogInfo("外交大修 loaded");
        }

        void MoveOldSettings(ModConfig pConfig)
        {
            string old = Path.Combine(Paths.ModsConfigPath, OldConfigFile);
            if (!File.Exists(old)) return;
            try
            {
                var groups = JsonConvert.DeserializeObject<Dictionary<string, List<ModConfigItem>>>(File.ReadAllText(old));
                int moved = 0;
                if (groups != null)
                    foreach (var group in groups)
                    foreach (ModConfigItem item in group.Value)
                    {
                        try
                        {
                            pConfig[group.Key][item.Id].SetValue(item.GetValue(), true);
                            moved++;
                        }
                        catch (KeyNotFoundException) { }
                    }
                pConfig.Save();
                File.Move(old, old + ".moved");
                LogInfo($"已从旧的模组 ID 搬来 {moved} 项设置");
            }
            catch (Exception e)
            {
                LogWarning("搬旧设置失败，按默认设置启动：" + e.Message);
            }
        }
    }
}
