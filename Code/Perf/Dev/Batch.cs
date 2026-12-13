using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace DiplomacyOverhaul.Perf
{
    static class Batch
    {
        const float HeartbeatSeconds = 10f, StuckSeconds = 10f;

        static string _dir;
        static string _token;
        static string _speedBefore;
        static string _failure;
        static string _line;
        static readonly Queue<string> _queue = new Queue<string>();

        static Func<bool> _blocker;
        static bool _running;
        static int _resumed;
        static double _lastTime;
        static float _stuck;

        static float _poll, _silence;
        static DateTime _alive;

        static string P(string pName) => Path.Combine(_dir, pName);

        public static void Start(string pDir)
        {
            _dir = pDir;
            _token = null;
            _queue.Clear();
            _blocker = null;
            _running = false;
        }

        public static void Stop()
        {
            if (_token != null) End("热重载，剩下的命令没跑");
        }

        public static void Fail(string pReason)
        {
            if (_token != null && _failure == null) _failure = pReason;
        }

        public static void Wait(Func<bool> pDone)
        {
            _blocker = pDone;
        }

        public static void Run(string pSpeed, Func<bool> pDone)
        {
            SetSpeed(pSpeed);
            _running = true;
            Config.paused = false;
            _stuck = 0f;
            _lastTime = World.world.getCurWorldTime();
            _blocker = pDone;
        }

        public static string CheckSpeed(string pSpeed)
        {
            if (!AssetManager.time_scales.has(pSpeed))
                throw new ArgumentException($"没有 {pSpeed} 这个速度，可用：{string.Join(" ", AssetManager.time_scales.list.Select(s => s.id))}");
            return pSpeed;
        }

        static void SetSpeed(string pSpeed) => Config.setWorldSpeed(CheckSpeed(pSpeed));

        public static void Update(bool pReady)
        {
            _poll += Time.unscaledDeltaTime;
            if (_poll >= 0.5f)
            {
                _poll = 0f;
                Poll(pReady);
            }
            if (_token == null) return;
            // 读档期间暂停状态由原版控制，不可覆盖
            if (!SmoothLoader.isLoading())
            {
                if (_running && Config.paused) _resumed++;
                Config.paused = !_running;
            }
            if (_running) Watch();
            while (_token != null)
            {
                if (_failure != null) { End(_failure); return; }
                if (_blocker != null)
                {
                    bool done;
                    try { done = _blocker(); }
                    catch (Exception e) { done = true; Fail(_line + "：" + e); }
                    if (!done) return;
                    Settle();
                    continue;
                }
                if (_queue.Count == 0) { End(null); return; }
                _line = _queue.Dequeue();
                try { Dev.Run(_line); }
                catch (Exception e) { Fail($"{_line}：{e.Message}"); Debug.LogError(e); }
            }
        }

        static void Settle()
        {
            _blocker = null;
            if (!_running) return;
            _running = false;
            Config.paused = true;
        }

        static void Watch()
        {
            double now = World.world.getCurWorldTime();
            if (now != _lastTime)
            {
                _lastTime = now;
                _stuck = 0f;
                return;
            }
            // 钳制单帧步长，避免单帧长卡顿误触发停滞超时
            _stuck += Mathf.Min(Time.unscaledDeltaTime, 1f);
            if (_stuck < StuckSeconds) return;
            string why = SmoothLoader.isLoading() ? "正在读档" : ScrollWindow.isWindowActive() ? "有窗口开着（" + string.Join(" ", ScrollWindow._all_windows
                .Where(kv => kv.Value != null && kv.Value.gameObject.activeInHierarchy).Select(kv => kv.Key)) + "）" : Config.paused ? "一直被暂停" : "原因不明";
            Fail($"{_line}：世界 {StuckSeconds:0} 秒没有走，{why}");
        }

        static void Poll(bool pReady)
        {
            if (File.Exists(P("cmd.txt")))
            {
                string[] lines = File.ReadAllLines(P("cmd.txt")).Select(l => l.Trim()).Where(l => l.Length > 0).ToArray();
                File.Delete(P("cmd.txt"));
                string token = lines.Length > 0 && lines[0].StartsWith("batch ") ? lines[0].Substring(6).Trim() : null;
                if (token == null) Dev.Log("! 命令要由 tools/dev.sh 发（第一行 batch <编号>）");
                else if (_token != null) Dev.Log("@busy " + token);
                else if (!pReady) Dev.Log($"@failed {token} 世界还没就绪");
                else Begin(token, lines.Skip(1));
            }
            if (_token == null) return;
            if (File.Exists(P("cancel")))
            {
                string target = File.ReadAllText(P("cancel")).Trim();
                File.Delete(P("cancel"));
                if (target == _token) { End("已取消"); return; }
            }
            // 按固定轮询步长累计静默时间，避免系统休眠或单帧长卡顿误判心跳超时
            DateTime alive = File.Exists(P("alive")) ? File.GetLastWriteTimeUtc(P("alive")) : default;
            if (alive != _alive)
            {
                _alive = alive;
                _silence = 0f;
            }
            else _silence += 0.5f;
            if (_silence >= HeartbeatSeconds) End("调用方不在了，已取消");
        }

        static void Begin(string pToken, IEnumerable<string> pLines)
        {
            _token = pToken;
            _speedBefore = Config.time_scale_asset?.id;
            _failure = null;
            _line = "";
            _resumed = 0;
            _silence = 0f;
            _queue.Clear();
            foreach (string line in pLines) _queue.Enqueue(line);
            Dev.Log("@batch " + pToken);
        }

        static void End(string pFailure)
        {
            string token = _token;
            _token = null;
            _queue.Clear();
            _blocker = null;
            _running = false;
            _failure = null;
            if (Measure.Running) Measure.Abort();
            BattleDev.Abort();
            Config.paused = true;
            if (_speedBefore != null) Config.setWorldSpeed(_speedBefore);
            if (_resumed > 0) Dev.Log($"@note 执行期间游戏被暂停了 {_resumed} 次，已自动恢复");
            Dev.Log(pFailure == null ? "@done " + token : $"@failed {token} {pFailure.Replace('\n', ' ')}");
        }
    }
}
