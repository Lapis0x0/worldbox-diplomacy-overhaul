using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace DiplomacyOverhaul.Perf
{
    // record <名字> <秒数> [每秒帧数]：按帧录屏，缩到宽 1280 存成 bin/dev/shots/<名字>/000.jpg……，再用 ffmpeg 合成视频。
    // 连拍（burst）每张都是全分辨率 png，一张要半秒多，录不了动画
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
                    // Metal 上截进来的图是倒的，缩小时顺便翻过来
                    Graphics.Blit(full, small, new Vector2(1f, -1f), new Vector2(0f, 1f));
                    string path = Path.Combine(pDir, $"{taken:000}.jpg");
                    taken++;
                    pending++;
                    // 异步读回，不卡住画面；回调在主线程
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
