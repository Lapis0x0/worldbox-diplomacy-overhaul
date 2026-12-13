using System.Collections.Generic;
using HarmonyLib;

namespace DiplomacyOverhaul.Perf
{
    // 单格边缘色仅依赖本格及上下邻居；增量重画 tiles_dirty 及其上下邻格，与原版 9 区块重画等价
    [HarmonyPatch(typeof(WorldLayerEdges), nameof(WorldLayerEdges.redraw))]
    static class Edges_Redraw
    {
        static readonly Dictionary<int, UnityEngine.Color32> _ours = new Dictionary<int, UnityEngine.Color32>();

        static bool Prefix(WorldLayerEdges __instance)
        {
            if (!Opt.edges_incremental) return true;
            try { return Run(__instance); }
            catch (System.Exception e) { Perf.Fail(nameof(Opt.edges_incremental), e); return true; }
        }

        static bool Run(WorldLayerEdges __instance)
        {
            HashSet<MapChunk> dirty_chunks = __instance._dirty_chunks;
            if (dirty_chunks.Count == 0) return false;
            foreach (WorldTile tile in World.world.tiles_dirty)
            {
                Redraw(__instance, tile);
                if (tile.tile_up != null) Redraw(__instance, tile.tile_up);
                if (tile.tile_down != null) Redraw(__instance, tile.tile_down);
            }
            if (Opt.verify) Verify(__instance);
            dirty_chunks.Clear();
            __instance.updatePixels();
            return false;
        }

        static void Redraw(WorldLayerEdges pLayer, WorldTile pTile)
        {
            pLayer.pixels[pTile.data.tile_id] = Toolbox.clear;
            pLayer.redrawTile(pTile);
        }

        static void Verify(WorldLayerEdges pLayer)
        {
            var chunks = new HashSet<MapChunk>(pLayer._dirty_chunks);
            foreach (MapChunk chunk in pLayer._dirty_chunks) chunks.UnionWith(chunk.neighbours_all);
            _ours.Clear();
            foreach (MapChunk chunk in chunks)
                foreach (WorldTile tile in chunk.tiles)
                    _ours[tile.data.tile_id] = pLayer.pixels[tile.data.tile_id];
            int diff = 0;
            string example = null;
            foreach (MapChunk chunk in chunks)
            {
                foreach (WorldTile tile in chunk.tiles)
                {
                    Redraw(pLayer, tile);
                    UnityEngine.Color32 a = _ours[tile.data.tile_id], b = pLayer.pixels[tile.data.tile_id];
                    if (a.r == b.r && a.g == b.g && a.b == b.b && a.a == b.a) continue;
                    diff++;
                    example ??= $"tile {tile.x},{tile.y} type={tile.Type.id} ours={a} vanilla={b}";
                }
            }
            Verifier.Report("edges_incremental", diff, chunks.Count * 256, example);
        }
    }
}
