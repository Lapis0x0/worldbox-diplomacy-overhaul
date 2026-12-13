using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace DiplomacyOverhaul.Perf
{
    static class RecordDev
    {
        const int Width = 1280;
        public static bool Done { get; private set; } = true;

        public static void Start(string pDir, float pSeconds, float pFps)
        {
            if (Directory.Exists(pDir)) Directory.Delete(pDir, true);
            Directory.CreateDirectory(pDir);
            Done = false;
            World.world.StartCoroutine(Record(pDir, pSeconds, pFps));
        }

        static IEnumerator Record(string pDir, float pSeconds, float pFps)
        {
            int height = Mathf.RoundToInt(Width * (float)Screen.height / Screen.width);
            var full = new RenderTexture(Screen.width, Screen.height, 0);
            var small = new RenderTexture(Width, height, 0);
            var wait = new WaitForEndOfFrame();
            float end = Time.realtimeSinceStartup + pSeconds, next = 0f;
            int taken = 0, pending = 0;
            try
            {
                while (Time.realtimeSinceStartup < end)
                {
                    yield return wait;
                    if (Time.realtimeSinceStartup < next) continue;
                    next = Time.realtimeSinceStartup + 1f / pFps;
                    ScreenCapture.CaptureScreenshotIntoRenderTexture(full);
                    // Metal 后端截图在 Y 轴倒置，缩放时同步垂直翻转
                    Graphics.Blit(full, small, new Vector2(1f, -1f), new Vector2(0f, 1f));
                    string path = Path.Combine(pDir, $"{taken:000}.jpg");
                    taken++;
                    pending++;
                    // AsyncGPUReadback 异步读回不阻塞渲染，回调在主线程执行
                    AsyncGPUReadback.Request(small, 0, TextureFormat.RGB24, r =>
                    {
                        pending--;
                        if (r.hasError) return;
                        var tex = new Texture2D(Width, height, TextureFormat.RGB24, false);
                        tex.LoadRawTextureData(r.GetData<byte>());
                        File.WriteAllBytes(path, tex.EncodeToJPG(90));
                        Object.Destroy(tex);
                    });
                }
                while (pending > 0) yield return null;
                Dev.Log($"  record {taken} 帧 / {pSeconds} 秒");
            }
            finally
            {
                full.Release();
                small.Release();
                Done = true;
            }
        }
    }
}
