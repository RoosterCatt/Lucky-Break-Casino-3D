using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Lbc
{
    /// <summary>
    /// One of the rooms outside the big hall: its own model with its own baked light, far away from the house. All are loaded and looked at once behind the
    /// loading picture; later only one is shown, and only on the computer of the player who is in it. The hall and the other players are not touched.
    /// Places in the tables below are written in the axes of the model scripts (z to the south) and turned round by P().
    /// </summary>
    public sealed class MobSet
    {
        public sealed class View { public Vector3 Eye, Look; public float Wide; public View(float x, float y, float z, float lx, float ly, float lz, float wide) { Eye = P(x, y, z); Look = P(lx, ly, lz); Wide = wide; } }
        public static Vector3 P(float x, float y, float z) => new Vector3(x, y, -z);
        private sealed class Lamp { public Vector3 At; public Color C; public float Watt, Range, Angle; public Vector3? To; public bool Shadow; }
        private static Lamp L(float x, float y, float z, float watt, float range, float r = 1, float g = .72f, float b = .42f, Vector3? to = null, float angle = 0, bool shadow = false) => new Lamp { At = P(x, y, z), Watt = watt, Range = range, C = new Color(r, g, b), To = to, Angle = angle, Shadow = shadow };
        private sealed class Plan { public Vector3 Eye, Min, Max; public float Soft = 1; public Lamp[] Lamps; public Dictionary<string, View> Views; }
        // lamps for what is not baked (people, the lid, the clothes): the same strength as in the bake is watt / 39.5
        private static readonly Dictionary<string, Plan> Plans = new Dictionary<string, Plan>
        {
            ["carpark"] = new Plan { Eye = P(-1, 2.2f, 6), Min = new Vector3(-24, -1, -17.5f), Max = new Vector3(24, 14, 14), Soft = 1.4f,
                Lamps = new[] { L(-8.2f, 6.2f, 0, 1600, 17), L(4.5f, 6.2f, .1f, 1600, 17, to: P(4.5f, 0, .1f), angle: 150, shadow: true), L(11.1f, 6.2f, 8.4f, 1600, 17), L(2.6f, 5.5f, 13.5f, 1700, 22, to: P(-2.5f, 0, 7), angle: 130, shadow: true), L(0, 3.3f, -11.6f, 700, 9), L(-5.75f, 1.5f, 4.95f, 16, 3, 1, .82f, .55f), L(-3.2f, 2.6f, 9.4f, 60, 6, 1, .78f, .52f) },
                Views = new Dictionary<string, View> { ["park"] = new View(-.6f, 1.68f, 11.6f, -1.1f, 2.1f, -14, 92), ["car"] = new View(-4.45f, 2.12f, 8.35f, -4.85f, .98f, 5.2f, 88), ["smoker"] = new View(1.75f, 1.58f, 2.35f, 3.15f, 1.18f, .45f, 80), ["door"] = new View(-3.9f, 1.62f, 6.6f, -5.2f, 1.2f, 3.0f, 85) } },
            ["backroom"] = new Plan { Eye = P(0, 1.4f, .9f), Min = new Vector3(-2.35f, -.1f, -3), Max = new Vector3(2.35f, 2.8f, 2.8f), Lamps = new[] { L(0, 1.9f, .05f, 95, 6, 1, .80f, .52f, P(0, 0, .05f), 150, true), L(0, 1.8f, .3f, 16, 5, 1, .8f, .52f) }, Views = new Dictionary<string, View> { ["room"] = new View(.05f, 1.27f, 1.50f, 0, .93f, -1.2f, 84) } },
            ["road"] = new Plan { Eye = P(0, 1.4f, -2), Min = new Vector3(-80, -4, -30), Max = new Vector3(80, 70, 80), Soft = 1.6f, Lamps = new[] { L(-2.49f, .68f, -1.03f, 2600, 40, 1, .90f, .70f, P(.66f, .10f, -12.03f), 46), L(-1.30f, .68f, -.69f, 2600, 40, 1, .90f, .70f, P(1.85f, .10f, -11.68f), 46, true), L(6, 14, 12, 3000, 60, .45f, .60f, 1), L(-3.2f, 1.9f, 2.2f, 14, 5, 1, .8f, .6f) }, Views = new Dictionary<string, View> { ["drive"] = new View(1.9f, 1.75f, 4.4f, -.3f, -.55f, -7, 88), ["stone"] = new View(1.05f, 1.02f, -4.45f, 1.35f, .52f, -7.2f, 74) } },
            ["washroom"] = new Plan { Eye = P(-.6f, 1.6f, .3f), Min = new Vector3(-3.1f, -.1f, -2.6f), Max = new Vector3(3.1f, 3, 2.2f), Lamps = new[] { L(-1.5f, 2.36f, -1.7f, 75, 6, 1, .84f, .62f), L(-.3f, 2.36f, -1.7f, 34, 6, 1, .84f, .62f, P(-.6f, 0, -.5f), 150, true), L(.6f, 2.36f, -1.7f, 34, 6, 1, .84f, .62f), L(1.2f, 2.7f, .9f, 30, 6, 1, .84f, .62f) }, Views = new Dictionary<string, View> { ["room"] = new View(-1.55f, 1.60f, 1.35f, -.25f, 1.22f, -2.0f, 86) } },
            ["kitchen"] = new Plan { Eye = P(.5f, 1.7f, -1.4f), Min = new Vector3(-3.3f, -.1f, -3.5f), Max = new Vector3(3.3f, 3.2f, 6.3f), Lamps = new[] { L(-.75f, 2.9f, -4.3f, 95, 7, .86f, .95f, 1), L(-.75f, 2.9f, -1.6f, 95, 7, .86f, .95f, 1, P(.6f, 0, -2.2f), 150, true), L(-.75f, 2.9f, 1.2f, 95, 7, .86f, .95f, 1), L(2.3f, 2, -2.3f, 60, 4, 1, .84f, .6f) }, Views = new Dictionary<string, View> { ["room"] = new View(.55f, 1.64f, 2.9f, .75f, 1.32f, -6, 88) } },
            ["home"] = new Plan { Eye = P(0, 1.5f, .3f), Min = new Vector3(-3, -.1f, -2.8f), Max = new Vector3(3, 2.7f, 2.4f), Lamps = new[] { L(-2.6f, .9f, .85f, 85, 6, 1, .68f, .36f), L(1.98f, 1.1f, -1.98f, 85, 6, 1, .68f, .36f), L(0, 2.45f, .6f, 55, 6, 1, .74f, .46f, P(0, 0, 0), 160, true) }, Views = new Dictionary<string, View> { ["room"] = new View(1.5f, 1.52f, 2.45f, -.75f, 1.02f, -2.2f, 90) } },
            ["cameras"] = new Plan { Eye = P(0, 1.5f, .3f), Min = new Vector3(-2.8f, -.1f, -2.7f), Max = new Vector3(2.8f, 2.7f, 2.5f), Lamps = new[] { L(0, 1.7f, -1.9f, 110, 5, .6f, .85f, 1), L(1.42f, 1.12f, -1.4f, 9, 2, 1, .78f, .48f), L(0, 2.4f, 1.4f, 60, 5, 1, .75f, .5f) }, Views = new Dictionary<string, View> { ["room"] = new View(.15f, 1.42f, .75f, .1f, 1.42f, -2.2f, 92) } },
        };

        private static readonly Dictionary<string, MobSet> _all = new Dictionary<string, MobSet>(); private static MobSet _now; private static float _fov; private static Texture _rooms; private static Vector4[] _min, _max, _eye; private static float _count; private static Vector4 _amb;
        public static MobSet Now => _now; public static bool Has(string name) => _all.ContainsKey(name); public static MobSet Get(string name) => _all.TryGetValue(name, out var s) ? s : null;
        public readonly string Name; public readonly Transform Root; public readonly GameObject Model; public readonly List<Person> People = new List<Person>(); private readonly Plan _plan; private readonly List<Pane> _panes = new List<Pane>(); private RenderTexture _room;

        private MobSet(string name, int number)
        {
            Name = name; _plan = Plans[name]; Root = new GameObject("Mob " + name).transform; Root.position = new Vector3(300 + number * 250, 0, 0); Model = Kit.Model("mob_" + name, Root);
            foreach (var r in Model.GetComponentsInChildren<Renderer>(true))
            {
                bool baked = false; foreach (var m in r.sharedMaterials) if (m != null && m.HasProperty("_Emission")) { baked |= m.GetFloat("_HasLightmap") > .5f; var e = m.GetColor("_Emission"); float peak = e.maxColorComponent; if (peak > 2.2f) m.SetColor("_Emission", new Color(e.r * 2.2f / peak, e.g * 2.2f / peak, e.b * 2.2f / peak, e.a)); }
                r.renderingLayerMask = baked ? Stage.BakedLayer : Stage.RoomLayer; r.shadowCastingMode = baked ? ShadowCastingMode.Off : ShadowCastingMode.On;
            }
            foreach (var l in _plan.Lamps)
            {
                var go = new GameObject("lamp"); go.transform.SetParent(Root, false); go.transform.localPosition = l.At; var li = go.AddComponent<Light>(); li.type = l.To.HasValue ? LightType.Spot : LightType.Point; if (l.To is Vector3 to) { var d = to - l.At; go.transform.localRotation = Quaternion.LookRotation(d, Mathf.Abs(d.normalized.y) > .98f ? Vector3.forward : Vector3.up); li.spotAngle = l.Angle; li.innerSpotAngle = l.Angle * .5f; }
                li.color = l.C.gamma; li.intensity = l.Watt / 39.5f; li.range = l.Range; li.shadows = l.Shadow ? LightShadows.Soft : LightShadows.None; li.shadowStrength = .9f; go.AddComponent<UniversalAdditionalLightData>().renderingLayers = Stage.RoomLayer;
            }
        }
        /// <summary>Somebody who belongs to the place, with a soft dark spot below the feet (the floor has its light baked in and knows nobody).</summary>
        public Person Add(string model, float x, float z, float turn, int seed, Color? top = null, Color? legs = null, bool sits = false, float y = 0)
        {
            var p = Person.Make(model, Root, P(x, y, z), turn, seed, top, legs); People.Add(p); if (!sits) { _dark ??= Kit.Clear(new Color(0, 0, 0, .62f), Shapes.Soft.texture); var q = Kit.Flat(Root, _dark, "dark"); q.transform.localPosition = P(x, y + .012f, z); q.transform.localScale = new Vector3(1.15f, 1, .95f); q.transform.SetParent(p.T, true); } return p;
        }
        private static Material _dark;
        /// <summary>A mirror of glass: the part canvas_mirror of the model, middle and size in metres, turned like in the scripts.</summary>
        public void Mirror(float x, float y, float z, float yaw, float w, float h) => _panes.Add(new Pane(this, P(x, y, z), Quaternion.Euler(0, -yaw, 0) * Vector3.back, w, h));

        public static IEnumerator Warm(Action<MobSet> furnish)
        {
            var w = System.Diagnostics.Stopwatch.StartNew(); double worst = 0; int n = 0; foreach (var name in Plans.Keys)
            {
                if (!Kit.Has("mob_" + name)) continue; double at = w.Elapsed.TotalMilliseconds; try { var s = new MobSet(name, n++); furnish(s); _all[name] = s; } catch (Exception e) { Debug.LogError("FAILED mob place " + name + ": " + e); continue; } worst = Math.Max(worst, w.Elapsed.TotalMilliseconds - at); yield return null;
                var set = _all[name]; set.Shine(); Use(name); foreach (var v in set._plan.Views.Keys) { for (int k = 0; k < 3; k++) { set.Aim(v, 1, Vector2.zero); foreach (var p in set.People) p.Tick(.03f); yield return null; } } Use(null); yield return null;
            }
            if (GameRoot.Testing || GameRoot.Arg("-peek") != null) Debug.Log($"PEEK mob places: {_all.Count} made ready in {w.Elapsed.TotalSeconds:0.0} s behind the loading picture");
        }
        /// <summary>Takes the round picture of this place for shine and soft light, as Stage does for the rooms of the house.</summary>
        private void Shine()
        {
            const int size = 128; Root.gameObject.SetActive(true); _room = new RenderTexture(size, size, 0, RenderTextureFormat.ARGBHalf) { dimension = TextureDimension.CubeArray, volumeDepth = 6, useMipMap = true, autoGenerateMips = false, filterMode = FilterMode.Trilinear }; _room.Create(); var shot = new RenderTexture(size, size, 24, RenderTextureFormat.ARGBHalf) { dimension = TextureDimension.Cube, useMipMap = true, autoGenerateMips = false }; shot.Create();
            var eye = new GameObject("eye").AddComponent<Camera>(); eye.enabled = false; eye.cullingMask = ~((1 << 5) | (1 << Pad.Layer)); eye.clearFlags = CameraClearFlags.SolidColor; eye.backgroundColor = Color.black; eye.nearClipPlane = .1f; eye.farClipPlane = 120; Stage.Plain(eye.gameObject.AddComponent<UniversalAdditionalCameraData>()); eye.transform.position = Root.position + _plan.Eye; var on = People.Where(p => p.Go.activeSelf).ToList(); foreach (var p in on) p.Go.SetActive(false); float was = Shader.GetGlobalFloat("_LbcRoomCount"); Shader.SetGlobalFloat("_LbcRoomCount", 0);
            for (int side = 0; side < 6; side++) eye.RenderToCubemap(shot, 1 << side); shot.GenerateMips(); for (int f = 0; f < 6; f++) for (int m = 0; m < _room.mipmapCount; m++) Graphics.CopyTexture(shot, f, m, _room, f, m); Shader.SetGlobalFloat("_LbcRoomCount", was); foreach (var p in on) p.Go.SetActive(true); UnityEngine.Object.Destroy(eye.gameObject); shot.Release(); Root.gameObject.SetActive(false);
        }

        /// <summary>Shows one place and hides the one before; null = back to the house, everything as it was.</summary>
        public static void Use(string name)
        {
            var next = name == null ? null : Get(name); if (next == _now) return;
            if (_now == null) { _fov = Stage.Cam.fieldOfView; _rooms = Shader.GetGlobalTexture("_LbcRooms"); _min = Shader.GetGlobalVectorArray("_LbcRoomMin"); _max = Shader.GetGlobalVectorArray("_LbcRoomMax"); _eye = Shader.GetGlobalVectorArray("_LbcRoomEye"); _count = Shader.GetGlobalFloat("_LbcRoomCount"); _amb = Shader.GetGlobalVector("_LbcAmbient"); Stage.KeyLight(null); }
            else _now.Root.gameObject.SetActive(false);
            House(true); _now = next; if (next == null) { Stage.Cam.fieldOfView = _fov; return; }
            next.Root.gameObject.SetActive(true); if (!_hooked) { _hooked = true; RenderPipelineManager.beginCameraRendering += (c, cam) => { if (_now != null) House(cam.transform.position.x < 150); }; } House(false);
        }
        private static bool _hooked, _house = true;
        /// <summary>The light belongs to where a camera stands, not to the player: the hall takes its room pictures again, one side a frame, while somebody is outside, and they must get the light of the hall.</summary>
        private static void House(bool on)
        {
            if (on == _house) return; _house = on; if (on) { Set(_rooms, _min, _max, _eye, _count, _amb); return; } _count = Shader.GetGlobalFloat("_LbcRoomCount"); var o = _now.Root.position; Vector4[] One(Vector3 v) { var a = new Vector4[16]; a[0] = o + v; return a; } Set(_now._room, One(_now._plan.Min), One(_now._plan.Max), One(_now._plan.Eye), 1, new Vector4(0, _now._plan.Soft, 0, 0));
        }
        private static void Set(Texture t, Vector4[] a, Vector4[] b, Vector4[] c, float n, Vector4 amb) { if (t != null) Shader.SetGlobalTexture("_LbcRooms", t); if (a != null) { Shader.SetGlobalVectorArray("_LbcRoomMin", a); Shader.SetGlobalVectorArray("_LbcRoomMax", b); Shader.SetGlobalVectorArray("_LbcRoomEye", c); } Shader.SetGlobalFloat("_LbcRoomCount", n); Shader.SetGlobalVector("_LbcAmbient", amb); }

        private Vector3 _at, _to; private float _wide = 90; private string _view;
        /// <summary>Puts the eye. blend 1 = at once, less = glide there. turn = where the mouse is, -1..1: the head follows it a little.</summary>
        public void Aim(string view, float blend, Vector2 turn, float side = 0)
        {
            if (_now != this || !_plan.Views.TryGetValue(view, out var v)) return; if (_view == null) blend = 1; _view = view; _at = Vector3.Lerp(_at, v.Eye, blend); _to = Vector3.Lerp(_to, v.Look, blend); _wide = Mathf.Lerp(_wide, v.Wide, blend); var c = Stage.Cam; float t = Time.time, wide = 2 * Mathf.Atan(Mathf.Tan(_wide * Mathf.Deg2Rad / 2) / 2.37f) * Mathf.Rad2Deg;
            var rot = Quaternion.LookRotation(_to - _at) * Quaternion.Euler(-turn.y * 2.5f + .12f * Mathf.Sin(t * .9f), turn.x * 5 + .15f * Mathf.Sin(t * .53f), 0); c.transform.SetPositionAndRotation(Root.position + _at + rot * new Vector3(0, .006f * Mathf.Sin(t * 1.4f), 0), rot); c.fieldOfView = wide; if (side != 0) c.transform.rotation = rot * Quaternion.Euler(0, side, 0); foreach (var p in _panes) p.Follow();
        }
        /// <summary>The eye of somebody who walks here. wide = height of the picture in degrees, as in the hall.</summary>
        public void Stand(Vector3 eye, Quaternion rot, float wide, float blend)
        {
            if (_now != this) return; var look = Quaternion.LookRotation(_view == null || blend >= 1 ? rot * Vector3.forward : _to - _at); if (_view == null) blend = 1; _view = "walk"; _at = Vector3.Lerp(_at, eye, blend); var now = Quaternion.Slerp(look, rot, blend); _to = _at + now * Vector3.forward * 4; _wide = Mathf.Lerp(_wide, 2 * Mathf.Atan(Mathf.Tan(wide * Mathf.Deg2Rad / 2) * 2.37f) * Mathf.Rad2Deg, blend); Stage.Cam.transform.SetPositionAndRotation(Root.position + _at, now); Stage.Cam.fieldOfView = 2 * Mathf.Atan(Mathf.Tan(_wide * Mathf.Deg2Rad / 2) / 2.37f) * Mathf.Rad2Deg; foreach (var p in _panes) p.Follow();
        }
        public void Leave() => _view = null;

        /// <summary>A flat mirror: a second camera stands behind the glass and looks through it as through a window.</summary>
        private sealed class Pane
        {
            private readonly Camera _cam; private readonly Transform _set; private readonly Vector3 _mid, _n; private readonly float _w, _h; private static readonly HashSet<Camera> _mine = new HashSet<Camera>();
            public Pane(MobSet set, Vector3 mid, Vector3 n, float w, float h)
            {
                _set = set.Root; _mid = mid; _n = n; _w = w; _h = h; int k = Mathf.RoundToInt(Mathf.Clamp(620 / Mathf.Max(w, h), 300, 640)); var t = new RenderTexture(Mathf.RoundToInt(w * k), Mathf.RoundToInt(h * k), 24, RenderTextureFormat.DefaultHDR) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Repeat, antiAliasing = 2 }; t.Create();
                var g = new GameObject("mirror eye"); g.transform.SetParent(set.Root, false); _cam = g.AddComponent<Camera>(); _cam.cullingMask = ~((1 << 5) | (1 << Pad.Layer)); _cam.clearFlags = CameraClearFlags.SolidColor; _cam.backgroundColor = Color.black; _cam.targetTexture = t; _cam.depth = -6; Stage.Plain(g.AddComponent<UniversalAdditionalCameraData>()); _mine.Add(_cam);
                if (_mine.Count == 1) { RenderPipelineManager.beginCameraRendering += (c, cam) => { if (_mine.Contains(cam)) GL.invertCulling = true; }; RenderPipelineManager.endCameraRendering += (c, cam) => { if (_mine.Contains(cam)) GL.invertCulling = false; }; }
                var m = Kit.Own(set.Model, "canvas_mirror"); if (m == null) return; m.SetTexture("_BaseMap", t); m.SetColor("_BaseColor", new Color(.93f, .95f, .94f)); m.SetColor("_Emission", Color.black); m.SetFloat("_Unlit", 1); m.SetFloat("_UvScale", 1);
            }
            public void Follow()
            {
                var mid = _set.position + _mid; var eye = Stage.Cam.transform.position; float d = Vector3.Dot(eye - mid, _n); var to = mid - eye; float far = to.magnitude; bool on = d > .05f && far < 16 && (far < 2.5f || Vector3.Angle(Stage.Cam.transform.forward, to) < 62); /* the picture is only made while somebody can see it */ if (_cam.enabled != on) _cam.enabled = on; if (!on) return; var back = eye - 2 * d * _n; _cam.transform.SetPositionAndRotation(back, Quaternion.LookRotation(_n)); var q = _cam.transform.InverseTransformPoint(mid);
                // turned round left to right, because the picture is seen from the other side of the glass
                _cam.nearClipPlane = d; _cam.farClipPlane = 60; _cam.projectionMatrix = Matrix4x4.Scale(new Vector3(-1, 1, 1)) * Matrix4x4.Frustum(q.x - _w / 2, q.x + _w / 2, q.y - _h / 2, q.y + _h / 2, d, 60);
            }
        }
    }
}
