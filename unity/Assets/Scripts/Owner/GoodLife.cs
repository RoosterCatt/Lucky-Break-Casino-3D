using System.Collections.Generic;
using UnityEngine;

namespace Lbc
{
    /// <summary>Small life in some goods: fish swim, water turns, the lamps of the big sign run. Sits on the model that PlaceModels.Good makes.</summary>
    internal sealed class GoodLife : MonoBehaviour
    {
        private readonly List<(Transform t, Vector3 at, float wide, float pace, float phase)> _fish = new List<(Transform, Vector3, float, float, float)>(); private Transform _water, _fall; private readonly List<Material> _run = new List<Material>();
        private static readonly Dictionary<Material, Color> _full = new Dictionary<Material, Color>(); private static int _frame;
        private void Start()
        {
            foreach (var t in GetComponentsInChildren<Transform>(true)) { if (t.name.StartsWith("fish_")) { int i = _fish.Count; _fish.Add((t, t.localPosition, Mathf.Min(.5f, 1.0f - Mathf.Abs(t.localPosition.x)), .35f + .09f * (i * 5 % 4), i * 1.9f)); } else if (t.name == "turn_water") _water = t; else if (t.name == "turn_fall") _fall = t; }
            foreach (var r in GetComponentsInChildren<Renderer>(true)) foreach (var m in r.sharedMaterials) if (m != null && m.name.StartsWith("good_chase_")) { _run.Add(m); if (!_full.ContainsKey(m)) _full[m] = m.GetColor("_Emission"); }
        }
        private void Update()
        {
            if (Stage.Cam != null && (Stage.Cam.transform.position - transform.position).sqrMagnitude > 900) return; float now = Time.time;
            foreach (var (t, at, wide, pace, phase) in _fish) { float a = now * pace + phase; t.localPosition = at + new Vector3(Mathf.Sin(a) * wide, Mathf.Sin(a * 1.7f) * .03f, 0); t.localRotation = Quaternion.Euler(0, 90 - 90 * Mathf.Clamp(Mathf.Cos(a) * 4, -1, 1) + Mathf.Sin(now * 7 + phase) * 5, 0); }
            if (_water != null) _water.localRotation = Quaternion.Euler(0, now * 5 % 360, 0); if (_fall != null) _fall.localRotation = Quaternion.Euler(0, now * -9 % 360, 0);
            if (_run.Count > 0 && _frame != Time.frameCount) { _frame = Time.frameCount; foreach (var m in _run) { int k = m.name[11] - '0'; m.SetColor("_Emission", _full[m] * ((int)(now * 5) % 3 == k ? 1.15f : .22f)); } }
        }
    }
}
