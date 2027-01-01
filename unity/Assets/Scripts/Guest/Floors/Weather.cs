using System.Collections.Generic;
using UnityEngine;

namespace Lbc
{
    /// <summary>The weather at the windows of the Penthouse: now and then it rains. Two layers of thin streaks outside the glass; nothing in the game depends on them.</summary>
    internal sealed class Weather : MonoBehaviour
    {
        private const float High = 7, West = 19.3f, North = 21.3f, South = 7; /* the glass of floor6.py: north side, and east and west down to 7 m north of the middle */
        private readonly List<Transform> _layers = new List<Transform>(); private static Mesh[] _meshes; private static Material _wet;
        /// <summary>For pictures: 0 dry, 1 rain, below 0 as the clouds like.</summary>
        internal static float Force = -1;

        internal static void Fill(Transform house)
        {
            if (_meshes == null || _meshes[0] == null) _meshes = new[] { Streaks(420, 3), Streaks(520, 8) };
            if (_wet == null) { _wet = new Material(Kit.Shader) { name = "rain" }; var c = new Color(.34f, .40f, .52f); _wet.SetColor("_BaseColor", Color.black); _wet.SetColor("_Emission", c.linear); _wet.SetFloat("_Unlit", 1); /* the streaks are seen from both sides and have no normals */ }
            var root = new GameObject("weather"); root.transform.SetParent(house, false); var w = root.AddComponent<Weather>();
            foreach (var m in _meshes) { var go = new GameObject("rain"); go.transform.SetParent(root.transform, false); go.AddComponent<MeshFilter>().sharedMesh = m; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = _wet; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; w._layers.Add(go.transform); }
            w.Update();
        }
        private void Update()
        {
            // about two minutes of rain in six; it begins and ends with one layer
            float t = Time.time, wet = Force >= 0 ? Force : Mathf.Clamp01((Mathf.Sin(t * Mathf.PI * 2 / 360 + .4f) - .30f) * 4);
            for (int i = 0; i < _layers.Count; i++) { bool on = wet > i * .5f; if (_layers[i].gameObject.activeSelf != on) _layers[i].gameObject.SetActive(on); if (on) _layers[i].localPosition = new Vector3(0, -1 - t * (8.5f + i * 1.7f) % High, 0); }
        }
        /// <summary>Thin crosses, a field of seven metres height, twice on top of each other, so that it can fall without an end.</summary>
        private static Mesh Streaks(int n, float deep)
        {
            var r = new System.Random(n); float R(float a, float b) => a + (float)r.NextDouble() * (b - a); var v = new List<Vector3>(); var tri = new List<int>(); float side = North - South;
            for (int i = 0; i < n; i++)
            {
                float s = R(0, 2 * West + 2 * side), o = R(.1f, deep), y = R(0, High), l = R(.25f, .60f), w = .0022f + o * .0007f; var at = s < side ? new Vector3(-West - o, y, South + s) : s < side + 2 * West ? new Vector3(s - side - West, y, North + o) : new Vector3(West + o, y, South + s - side - 2 * West);
                for (int k = 0; k < 2; k++) foreach (var d in new[] { new Vector3(w, 0, 0), new Vector3(0, 0, w) }) { int q = v.Count; var p = at + Vector3.up * (k * High); v.Add(p - d); v.Add(p + d); v.Add(p + d + Vector3.up * l); v.Add(p - d + Vector3.up * l); tri.AddRange(new[] { q, q + 1, q + 2, q, q + 2, q + 3, q, q + 2, q + 1, q, q + 3, q + 2 }); }
            }
            var m = new Mesh { name = "rain", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; m.SetVertices(v); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }
    }
}
