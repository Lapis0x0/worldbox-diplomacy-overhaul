using System.Collections;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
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
            // 原生 arm64 版屏幕默认格式为 BGRA8，不支持异步读回，固定为 RGBA32
            var full = new RenderTexture(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32);
            var small = new RenderTexture(Width, height, 0, RenderTextureFormat.ARGB32);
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
                    System.Threading.Interlocked.Increment(ref pending);
                    // 读回回调在主线程执行；JPG 编码与写盘交给线程池，不占用帧时间
                    AsyncGPUReadback.Request(small, 0, TextureFormat.RGBA32, r =>
                    {
                        if (r.hasError)
                        {
                            System.Threading.Interlocked.Decrement(ref pending);
                            return;
                        }
                        byte[] raw = r.GetData<byte>().ToArray();
                        Task.Run(() =>
                        {
                            try { File.WriteAllBytes(path, ImageConversion.EncodeArrayToJPG(raw, GraphicsFormat.R8G8B8A8_UNorm, (uint)Width, (uint)height, 0, 90)); }
                            finally { System.Threading.Interlocked.Decrement(ref pending); }
                        });
                    });
                }
                while (System.Threading.Volatile.Read(ref pending) > 0) yield return null;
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
