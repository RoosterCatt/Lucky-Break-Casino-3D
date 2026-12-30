using System.Collections.Generic;
using UnityEngine;

namespace Lbc
{
    /// <summary>The fish of the Club: small ones that keep to their half of the tank and one big one. They only look alive; nothing in the game depends on them.</summary>
    internal sealed class FishTank : MonoBehaviour
    {
        // the tank of floor4.py: middle (0, 7.3 south), half length 2.7, half depth .56, water from .86 to 2.24; the picture of the water stands in the middle
        private const float Z = -7.3f, Half = 2.25f, Deep = .29f; private struct Fish { public Transform T; public float Size, Speed, Phase, Height, Side; }
        private readonly List<Fish> _fish = new List<Fish>(); private static Mesh _body; private static Material[] _skins; private static readonly string[] Skins = { "#E8741C", "#D9B23A", "#C7CED6", "#B8331F" };

        internal static void Fill(Transform house)
        {
            if (_body == null) _body = Body(); if (_skins == null || _skins[0] == null) { _skins = new Material[Skins.Length]; for (int i = 0; i < Skins.Length; i++) { var c = Pal.Hex(Skins[i]); var m = _skins[i] = new Material(Kit.Shader) { name = "fish" + i }; m.SetColor("_BaseColor", c); m.SetColor("_Emission", c.linear * .35f); } }
            var root = new GameObject("fish"); root.transform.SetParent(house, false); var tank = root.AddComponent<FishTank>();
            for (int i = 0; i < 13; i++)
            {
                bool big = i == 0; var go = new GameObject("fish"); go.transform.SetParent(root.transform, false); go.AddComponent<MeshFilter>().sharedMesh = _body; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = _skins[big ? 2 : i % 4]; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                float s = big ? .46f : .15f + i * 37 % 7 * .014f; go.transform.localScale = Vector3.one * s; tank._fish.Add(new Fish { T = go.transform, Size = s, Speed = big ? .10f : .16f + i * 53 % 11 * .012f, Phase = i * 2.4f, Height = big ? 1.42f : 1.08f + i * 29 % 13 * .078f, Side = i % 2 == 0 ? 1 : -1 });
            }
            tank.Update();
        }
        private void Update()
        {
            float t = Time.time; foreach (var f in _fish)
            {   // a long flat ellipse in its own half; the nose points along the way, the tail swings
                float a = f.Phase + t * f.Speed * f.Side, x = Mathf.Cos(a) * Half, z = Mathf.Sin(a) * (f.Size > .4f ? .06f : .15f), dx = -Mathf.Sin(a) * Half * f.Side, dz = Mathf.Cos(a) * .15f * f.Side; f.T.localPosition = new Vector3(x, f.Height + .05f * Mathf.Sin(t * .4f + f.Phase), Z + f.Side * Deep + z);
                f.T.localRotation = Quaternion.Euler(0, Mathf.Atan2(dx, dz) * Mathf.Rad2Deg + Mathf.Sin(t * (f.Size > .4f ? 3 : 8) + f.Phase) * 9, 0);
            }
        }
        /// <summary>One metre long, nose towards +Z: a body of rings, tail and fins on both sides.</summary>
        private static Mesh Body()
        {
            float[] at = { .5f, .44f, .32f, .14f, -.06f, -.22f, -.30f }, high = { .0f, .075f, .14f, .175f, .135f, .06f, .035f }; const int n = 12; var v = new List<Vector3>(); var tri = new List<int>();
            for (int i = 0; i < at.Length; i++) for (int k = 0; k <= n; k++) { float w = k * 2 * Mathf.PI / n; v.Add(new Vector3(Mathf.Cos(w) * high[i] * .48f, Mathf.Sin(w) * high[i], at[i])); }
            for (int i = 0; i < at.Length - 1; i++) for (int k = 0; k < n; k++) { int a = i * (n + 1) + k, b = a + n + 1; tri.AddRange(new[] { a, b, a + 1, b, b + 1, a + 1 }); }
            void Fin(params Vector3[] p) { int o = v.Count; v.AddRange(p); v.AddRange(p); tri.AddRange(new[] { o, o + 1, o + 2, o + 5, o + 4, o + 3 }); }
            Fin(new Vector3(0, 0, -.28f), new Vector3(0, .17f, -.52f), new Vector3(0, .0f, -.42f)); Fin(new Vector3(0, 0, -.28f), new Vector3(0, .0f, -.42f), new Vector3(0, -.17f, -.52f)); Fin(new Vector3(0, .15f, .20f), new Vector3(0, .25f, -.02f), new Vector3(0, .12f, -.10f)); Fin(new Vector3(.05f, -.05f, .20f), new Vector3(.12f, -.13f, .06f), new Vector3(.05f, -.09f, .10f)); Fin(new Vector3(-.05f, -.05f, .20f), new Vector3(-.12f, -.13f, .06f), new Vector3(-.05f, -.09f, .10f));
            var m = new Mesh { name = "fish" }; m.SetVertices(v); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }
    }
}
