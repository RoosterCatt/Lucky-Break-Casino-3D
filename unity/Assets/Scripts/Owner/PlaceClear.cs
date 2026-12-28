using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Lbc
{
    /// <summary>A new house begins with a free main floor: the desks and rope posts that are built into the hall's model are sunk below the ground and taken
    /// off the walking grid. Old houses and the guest's evening keep them.</summary>
    public sealed partial class OwnerMode
    {
        private static Solid[] _allSolids; private static List<(MeshFilter f, List<int> at, List<Vector3> was)> _sunk; private static bool _cleared;
        private static bool InTheWay(Solid s) => (s.kind == "podium" || s.kind == "rope") && World.ZoneAt(new Vector3(s.Area.center.x, 0, s.Area.center.y))?.id == "pit";
        /// <summary>Call it before the walking grid is filled: grid, blocks and ways notice the new list by themselves.</summary>
        private static void HallClear(bool clear)
        {
            if (clear == _cleared) return; _cleared = clear; if (_allSolids == null) _allSolids = World.Solids; World.Solids = clear ? _allSolids.Where(s => !InTheWay(s)).ToArray() : _allSolids;
            if (_pieces == null) Split(); /* first, so that the painted copies are cleared too */ if (_sunk == null) FindSunk();
            foreach (var (f, at, was) in _sunk) { var meshes = new HashSet<Mesh> { f.sharedMesh }; foreach (var s in _split) if (s.f == f) { meshes.Add(s.was); meshes.Add(s.cut); } foreach (var m in meshes) { var v = m.vertices; for (int i = 0; i < at.Count; i++) v[at[i]] = clear ? was[i] + Vector3.down * 50 : was[i]; m.vertices = v; } } FreeLight(clear); Stage.RefreshProbes();
        }
        /// <summary>The baked light holds dark spots where the things stood. "hall_lm0_free" is the same light with these spots mended (tools/blender/goods_light.py).</summary>
        private static void FreeLight(bool clear)
        {
            for (int k = 0; k < 3; k++) { var with = Resources.Load<Texture2D>("textures/hall_lm" + k); var without = Resources.Load<Texture2D>("textures/hall_lm" + k + "_free"); if (with == null || without == null) continue; Texture from = clear ? with : without, to = clear ? without : with; foreach (var m in Stage.Hall.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Concat(_pieces.Select(p => p.Was)).Concat(_papers.Values).Concat(_split.SelectMany(s => s.mats)).Where(m => m != null && m.HasProperty("_Lightmap")).Distinct().ToList()) if (m.GetTexture("_Lightmap") == from) m.SetTexture("_Lightmap", to); }
        }
        private static void FindSunk()
        {
            _sunk = new List<(MeshFilter, List<int>, List<Vector3>)>(); const float more = .17f; /* foot of a post */ var boxes = _allSolids.Where(InTheWay).Select(s => (min: s.Area.min - Vector2.one * more, max: s.Area.max + Vector2.one * more, top: s.height + .45f)).ToArray(); int tris = 0;
            foreach (var f in Stage.Hall.GetComponentsInChildren<MeshFilter>(true))
            {
                var m = f.sharedMesh; if (m == null || !m.isReadable || f.name.StartsWith("ceil_") || f.GetComponent<Renderer>() is not Renderer r || !boxes.Any(b => r.bounds.min.x < b.max.x && r.bounds.max.x > b.min.x && r.bounds.min.z < b.max.y && r.bounds.max.z > b.min.y)) continue;
                var v = m.vertices; var t = m.triangles; var box = new sbyte[v.Length]; for (int i = 0; i < v.Length; i++) { var p = f.transform.TransformPoint(v[i]); box[i] = -1; for (int k = 0; k < boxes.Length; k++) if (p.x > boxes[k].min.x && p.x < boxes[k].max.x && p.z > boxes[k].min.y && p.z < boxes[k].max.y && p.y < boxes[k].top) { box[i] = (sbyte)k; break; } }
                var take = new HashSet<int>(); for (int i = 0; i < t.Length; i += 3) { int a = t[i], b = t[i + 1], c = t[i + 2]; if (box[a] < 0 || box[b] < 0 || box[c] < 0) continue; float top = Mathf.Max(f.transform.TransformPoint(v[a]).y, f.transform.TransformPoint(v[b]).y, f.transform.TransformPoint(v[c]).y); if (top < .0115f) continue; /* the floor itself stays */ take.Add(a); take.Add(b); take.Add(c); tris++; }
                if (take.Count > 0) { var at = take.ToList(); _sunk.Add((f, at, at.Select(i => v[i]).ToList())); }
            }
            if (GameRoot.Testing) Debug.Log($"SOAK CLEAR {boxes.Length} things, {tris} triangles in {_sunk.Count} meshes: " + string.Join(", ", _sunk.Select(s => s.f.name)));
        }
    }
}
