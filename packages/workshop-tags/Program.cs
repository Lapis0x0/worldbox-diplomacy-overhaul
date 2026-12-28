using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Steamworks;
using Steamworks.Ugc;

// 参数：接口库路径 物品ID [--apply 标签...]。不带 --apply 时只显示现有标签
static class Program
{
    const uint AppId = 1206560;

    static async Task<int> Main(string[] args)
    {
        string library = args[0];
        ulong id = ulong.Parse(args[1]);
        bool apply = args.Length > 2 && args[2] == "--apply";
        string[] tags = args.Skip(3).ToArray();
        if (apply && tags.Length == 0) { Console.Error.WriteLine("没有给出标签"); return 1; }

        NativeLibrary.SetDllImportResolver(typeof(SteamClient).Assembly, (name, _, _) =>
            name.Contains("steam_api") ? NativeLibrary.Load(library) : IntPtr.Zero);

        SteamClient.Init(AppId);
        try
        {
            if (!SteamClient.IsLoggedOn) { Console.Error.WriteLine("Steam 客户端处于离线状态，先在客户端里重新连接"); return 1; }

            Item? found = await Item.GetAsync(id).WaitAsync(TimeSpan.FromSeconds(20));
            if (found is not Item item) { Console.Error.WriteLine($"找不到物品 {id}"); return 1; }
            if (item.Result != Result.OK) { Console.Error.WriteLine($"读取物品 {id} 失败：{item.Result}"); return 1; }
            Console.WriteLine($"{item.Title}（{id}）现有标签：{string.Join("、", item.Tags)}");
            if (item.Owner.Id != SteamClient.SteamId) { Console.Error.WriteLine("当前 Steam 账号不是物品作者"); return 1; }
            if (!apply) return 0;

            // SetItemTags 整组替换，不会保留没列出的旧标签
            Editor editor = new Editor(id);
            foreach (string tag in tags) editor = editor.WithTag(tag);
            PublishResult result = await editor.SubmitAsync().WaitAsync(TimeSpan.FromSeconds(60));
            Console.WriteLine($"提交结果：{result.Result}");
            return result.Result == Result.OK ? 0 : 1;
        }
        finally { SteamClient.Shutdown(); }
    }
}
