using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static DiplomacyOverhaul.UiKit;

namespace DiplomacyOverhaul
{
    // 疆域地图：已推及的部分自首都逐城漫开，前沿位置即各城进度。打开窗口时世界暂停，
    // 推进动画由打开页面、切换改革、颁行与废除触发
    public static partial class ReformWindow
    {
        static readonly RealmMap _realm = new RealmMap();
        static RawImage _map;
        static RectTransform _ring, _mapBox;

        const float SweepOpen = 1f, SweepSelect = 0.5f, SweepAct = 1.5f, ReliefHold = 0.8f;
        // 待播放的动画时长，0 为直接显示；由触发处写入，下次重建地图时取用
        static float _sweep;
        static float _sweepAt = -1f, _sweepTime, _span;
        static float[] _from, _to, _delay;
        // 播完后应恢复的实际进度，仅革除积弊颁行时使用
        static float[] _rest;
        static bool _enacted;
        static RealmMap.CityPaint[] _paints;
        // 当前所示进度，颁行与废除自此处起播
        static readonly Dictionary<City, float> _shown = WorldCache.Map<City, float>();

        static readonly Color32 LitGold = Hex("#e0a22a"), LitRed = Hex("#a84834"), DarkRed = Hex("#5a2e26"), FlatRed = Hex("#96402f");
        static readonly Color32 DarkActive = Hex("#4a4632"), DarkHeld = Hex("#6b6d68"), DarkSupport = Hex("#8a6a26"), DarkPlain = Hex("#3a3e33");

        // 明暗表示是否已推及，色相表示态度：金为不反对或反对被压制，红为反对。
        // 尚未立项的一级没有推进可言，整城按态度着色
        static RealmMap.CityPaint PaintOf(CityRow r)
        {
            bool preview = SelState == ReformState.Open || SelState == ReformState.Locked;
            if (r.held) return new RealmMap.CityPaint { lit = LitGold, dark = DarkHeld };
            switch (r.mark)
            {
                case CityMark.Dissent:
                case CityMark.Resist: return new RealmMap.CityPaint { lit = LitRed, dark = preview ? FlatRed : DarkRed };
                case CityMark.Active: return new RealmMap.CityPaint { lit = LitGold, dark = DarkActive };
                case CityMark.Support: return new RealmMap.CityPaint { lit = LitGold, dark = DarkSupport };
                default: return new RealmMap.CityPaint { lit = LitGold, dark = DarkPlain };
            }
        }

        static void Map(float pX, float pY, float pW, float pH)
        {
            _mapBox = Rect(_body, pX, pY, pW, pH, Hex("#2b548c"));
            _mapBox.gameObject.AddComponent<Outline>().effectColor = Edge;
            _map = null;
            _ring = null;
            float sweep = _sweep;
            _sweep = 0f;
            if (!_realm.Build(_kingdom, pW / pH, sweep == SweepOpen)) return;
            // 已推行的改革只在颁行、废除时播放
            Aim(sweep != SweepAct && SelState == ReformState.Done ? 0f : sweep);
            RectTransform img = Box(_mapBox, 0f, 0f, pW, pH, "map");
            _map = img.gameObject.AddComponent<RawImage>();
            _map.texture = _realm.texture;
            _map.raycastTarget = true;

            foreach (City c in _kingdom.getCities())
            {
                Vector2 at = MapPoint(c, pW, pH);
                if (c.isCapitalCity())
                {
                    RectTransform badge = Rect(_mapBox, at.x - 5f, at.y - 5f, 10f, 10f, Hex("#2c2f29"));
                    badge.gameObject.AddComponent<Outline>().effectColor = Gold;
                    Icon(badge, Reforms.Icon, 1f, 1f, 8f);
                }
                else
                {
                    RectTransform dot = Rect(_mapBox, at.x - 1f, at.y - 1f, 2f, 2f, Ink);
                    dot.gameObject.AddComponent<Outline>().effectColor = Edge;
                }
            }
            _ring = Sliced(_mapBox, "ui/special/buttonSelected", 0f, 0f, 12f, 12f);
            _ring.GetComponent<Image>().fillCenter = false;
            MapRing();
        }

        // 定出各城的目标进度与起播次序：前进时先近后远，后退时先远后近
        static void Aim(float pSweep)
        {
            List<City> cities = _realm.cities;
            int n = cities.Count;
            var from = new float[n];
            var to = new float[n];
            _delay = new float[n];
            _paints = new RealmMap.CityPaint[n];
            for (int i = 0; i < n; i++)
            {
                CityRow r = _rows.Find(x => x.city == cities[i]);
                if (r == null) continue;
                _paints[i] = PaintOf(r);
                to[i] = r.f;
                from[i] = pSweep == SweepAct && _shown.TryGetValue(cities[i], out float f) ? f : pSweep > 0f ? 0f : to[i];
            }
            // 革除积弊推完即清空进度，颁行时仍播至全国推满
            _rest = null;
            if (pSweep == SweepAct && _enacted && _dom == Reforms.Relief)
            {
                _rest = (float[])to.Clone();
                for (int i = 0; i < n; i++) to[i] = 1f;
            }
            _enacted = false;
            bool back = false, any = false;
            int first = int.MaxValue, last = 0;
            for (int i = 0; i < n; i++)
            {
                if (from[i] == to[i]) continue;
                any = true;
                back |= to[i] < from[i];
                first = Mathf.Min(first, _realm.hops[i]);
                last = Mathf.Max(last, _realm.hops[i]);
            }
            for (int i = 0; i < n; i++)
            {
                if (from[i] > 0f || to[i] > 0f) _realm.Aim(i, j => to[j] >= 0.999f);
                if (any) _delay[i] = Mathf.Max(0, back ? last - _realm.hops[i] : _realm.hops[i] - first);
            }
            _from = from;
            _to = to;
            _span = any ? last - first + 1f : 0f;
            _sweepTime = pSweep;
            _sweepAt = any ? Time.unscaledTime : -1f;
            Advance(any ? 0f : 1f);
        }

        // 按动画进度（0–1）更新各城所示进度并重绘
        static void Advance(float pAt)
        {
            _shown.Clear();
            for (int i = 0; i < _paints.Length; i++)
            {
                float p = Mathf.Lerp(_from[i], _to[i], Mathf.Clamp01(pAt * _span - _delay[i]));
                _paints[i].progress = pAt >= 1f ? _to[i] : p;
                _shown[_realm.cities[i]] = _paints[i].progress;
            }
            _realm.Paint(_paints);
        }

        static void MapFrame()
        {
            if (_sweepAt < 0f || _map == null) return;
            float passed = Time.unscaledTime - _sweepAt, t = Mathf.Clamp01(passed / _sweepTime);
            if (t >= 1f && _rest != null)
            {
                if (passed < _sweepTime + ReliefHold && Settled()) return;
                if (passed >= _sweepTime + ReliefHold)
                {
                    _to = _rest;
                    _rest = null;
                    _sweepAt = -1f;
                }
            }
            else if (t >= 1f) _sweepAt = -1f;
            // 起步快、收尾缓
            Advance(1f - (1f - t) * (1f - t));
        }

        static bool Settled()
        {
            for (int i = 0; i < _paints.Length; i++) if (_paints[i].progress != _to[i]) return false;
            return true;
        }

        static Vector2 MapPoint(City pCity, float pW, float pH)
        {
            Vector2 at = _realm.Point(pCity);
            return new Vector2(at.x * pW, (1f - at.y) * pH);
        }

        static void MapRing()
        {
            if (_ring == null || _mapBox == null) return;
            // 只圈出悬停过的城；默认显示首都时不加圈
            City c = _hover != null && _hover.isAlive() && _hover.kingdom == _kingdom ? _hover : null;
            if (c == null) { _ring.gameObject.SetActive(false); return; }
            UnityEngine.Rect r = _mapBox.rect;
            Vector2 at = MapPoint(c, r.width, r.height);
            _ring.gameObject.SetActive(true);
            _ring.anchoredPosition = new Vector2(at.x - 6f, -(at.y - 6f));
        }

        static City MapCity(Vector2 pNorm)
        {
            City c = _realm.CityAt(pNorm);
            return c != null && c.isAlive() && c.kingdom == _kingdom ? c : null;
        }
    }
}
