using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Lbc
{
    public enum Pose { Stand, Walk, Sit, Deal, Serve, Lean, Cheer, Floor }
    /// <summary>What the arms do while somebody stands or sits idle.</summary>
    public enum Arms { Hang, Front, Phone, Glass, Tray, Back, Hip, Cross, Pocket }
    public enum Mood { None, Cheer, Slump, Clap, Talk }

    /// <summary>
    /// A guest or somebody of the staff: rigid parts moved by code. Forward is the person's +Z. The feet are placed first and the
    /// legs bent to reach them, so nobody slides over the floor.
    /// </summary>
    public sealed partial class Person
    {
        // ---- what a people model must bring. The names of its parts stand only here (order = enum J).
        // Needed: pelvis (origin between the hips), below it torso, leg_l/r; torso > head, arm_l/r > forearm_l/r; leg > shin (reaches to the sole).
        // Wanted: hand_l/r (end of the forearm, things are held there), foot_l/r (ankle, kept flat on the floor). Every part hangs straight down
        // or stands straight up when its turn is zero; the model looks to file +z. tint_ materials: skin, hair, primary, secondary.
        private enum J { Pelvis, Torso, Head, ArmL, ArmR, ForeL, ForeR, LegL, LegR, ShinL, ShinR, HandL, HandR, FootL, FootR }
        private static readonly string[] Bones = { "pelvis", "torso", "head", "arm_l", "arm_r", "forearm_l", "forearm_r", "leg_l", "leg_r", "shin_l", "shin_r", "hand_l", "hand_r", "foot_l", "foot_r" };

        // ---- the cast (tools/blender/cast.py). Hair: colours of Hair that suit the person.
        public static readonly string[] Men = { "person_man", "person_man2", "person_man3", "person_man4", "person_man5" }, Women = { "person_woman", "person_woman2", "person_woman3", "person_woman4", "person_woman5" };
        /// <summary>Everybody who can be a guest.</summary>
        public static readonly string[] Guests = Men.Concat(Women).ToArray();
        private static readonly int[] Dark = { 0, 4 }, Grey = { 5 }, Any = { 0, 1, 2, 3, 4, 6 };
        private static int[] HairOf(string model) => model switch { "person_man2" or "person_man3" or "person_woman" or "person_woman3" or "person_dealer2" or "person_guard" or "person_cashier" => Dark, "person_man4" or "person_woman4" or "person_pitboss" => Grey, _ => Any };

        private sealed class Skinned { public Mesh Mesh, Far; public Material[] Mats; }
        private static readonly Dictionary<string, Skinned> _skins = new Dictionary<string, Skinned>();
        /// <summary>Everybody in the room, staff too.</summary>
        public static readonly List<Person> All = new List<Person>();

        public GameObject Go; public Transform T => Go.transform; public Pose Pose = Pose.Stand; public float SeatHeight = .62f; public float Speed = 1.15f; public string Name; public object Tag; public Arms Arms;
        /// <summary>How the person moves now, metres a second.</summary>
        public Vector3 Velocity { get; private set; }
        /// <summary>Set by the crowd: turns the wanted velocity into one that keeps clear of others. Without it the person walks straight along the way.</summary>
        public Func<Person, Vector3, float, Vector3> Guide;
        /// <summary>Away from the eye: the body moves on, the limbs do not.</summary>
        public bool Unseen;

        private readonly Transform[] _b = new Transform[Bones.Length]; private readonly Vector3[] _now = new Vector3[Bones.Length], _to = new Vector3[Bones.Length]; private float _hip, _thigh, _shin, _size = 1; private Vector3 _hipAt, _hipNow;
        private float _t, _seed, _walk, _gait, _pace, _change = 9, _gesture = 9, _gestureRate = 1.6f, _mood; private int _kind; private Mood _moodKind; private Pose _was; private System.Random _r;
        private float _look, _headTurn, _headNod, _glanceT, _glanceTurn, _glanceNod, _side = 1, _sideNow, _sideT, _bodyTurn; private Vector3? _lookAt; private float _lookT; private float? _face;
        private List<Vector3> _way; private int _at; private Action _arrive;
        // sitting down and getting up: from, beside the chair, to
        private Vector3 _g0, _g1, _g2; private float _gy0, _gy2, _gt = -1, _glong; private bool _gdown; private Action _gdone;
        private SkinnedMeshRenderer _skin; private Skinned _model; private Material[] _nearMats, _farMats; private bool _far; private SkinnedMeshRenderer[] _body; private Material _own; private int _lod; private float _saved; private float _blinkT = 2, _smile; private int _blink = -1, _grin = -1; private readonly List<GameObject> _held = new List<GameObject>();
        /// <summary>For the net game: where somebody else moves this person to, and what others need to see the same.</summary>
        /* a scene holds the arms: upper arm, forearm, outwards, inwards, left and then right */ public float[] Pull; public Vector3? Drive; public float DriveYaw; /* the head of a player against the shoulders, degrees to the right and up; without it the person looks about */ public Vector2? Gaze; public int Seed, GestureCount; public Mood MoodNow => _mood > 0 ? _moodKind : Mood.None; public int GestureNow => _gesture < 1 ? _kind : -1;
        public bool Walking => _way != null; public bool Moving => _way != null || _gt >= 0;

        private static readonly Color[] Skin = { Pal.Hex("#F0C7A2"), Pal.Hex("#E3AE84"), Pal.Hex("#C98A5E"), Pal.Hex("#9A623D"), Pal.Hex("#6C4128"), Pal.Hex("#F5D5B8") }, Hair = { Pal.Hex("#2A1B12"), Pal.Hex("#4B2E1A"), Pal.Hex("#8A5A2B"), Pal.Hex("#C79A4E"), Pal.Hex("#15120F"), Pal.Hex("#8E8B86"), Pal.Hex("#7A2E17") },
            Tops = { Pal.Hex("#ECE8DF"), Pal.Hex("#C9D3DE"), Pal.Hex("#3A4658"), Pal.Hex("#55606B"), Pal.Hex("#2B2B30"), Pal.Hex("#6B5A4A"), Pal.Hex("#8A8173"), Pal.Hex("#4E5B4C"), Pal.Hex("#6A3A40"), Pal.Hex("#39586E"), Pal.Hex("#B7A68A"), Pal.Hex("#7B8794"), Pal.Hex("#1F2A3C"), Pal.Hex("#8C6A4A"), Pal.Hex("#5A4A5E"), Pal.Hex("#D8CDBB"), Pal.Hex("#7C1D2D"), Pal.Hex("#22524A") }, Legs = { Pal.Hex("#1E1E24"), Pal.Hex("#2C3447"), Pal.Hex("#4A4038"), Pal.Hex("#6D6453"), Pal.Hex("#2F2430"), Pal.Hex("#3A4A66") };

        public static Person Make(string model, Transform parent, Vector3 at, float turn, int seed, Color? top = null, Color? legs = null)
        {
            var p = new Person { Seed = seed, _seed = seed % 97 * .37f, _r = new System.Random(seed * 7 + 1) }; p.Go = new GameObject(model); p.T.SetParent(parent, false); p.T.localPosition = at; p.T.localRotation = Quaternion.Euler(0, turn, 0); All.RemoveAll(o => o.Go == null); All.Add(p); if (!Kit.Has(model)) return p;
            var body = Kit.Model(model, p.T, default, 180); for (int i = 0; i < Bones.Length; i++) p._b[i] = Kit.Find(body, Bones[i]);
            var pel = p._b[0]; if (pel != null) { p._hipAt = p._hipNow = pel.localPosition; p._hip = p._hipAt.y; p._thigh = p._b[(int)J.LegL].position.y - p._b[(int)J.ShinL].position.y; p._shin = p._hip - p._thigh; }
            p.Living(body); if (p._body == null) p.Merge(model, body); var r = new System.Random(seed); T Pick<T>(T[] a) => a[r.Next(a.Length)];
            if (p._body != null) { var hair = Hair[Pick(HairOf(model))]; var up = top ?? Pick(Tops); var low = legs ?? Pick(Legs); float tan = .9f + (float)r.NextDouble() * .16f; p._own.SetColor("_TintHair", hair); p._own.SetColor("_TintTop", up); p._own.SetColor("_TintLow", low); p._own.SetColor("_TintSkin", new Color(tan, tan * (.985f + (float)r.NextDouble() * .03f), tan)); }
            else { Kit.Tint(p.Go, "tint_skin", Pick(Skin)); Kit.Tint(p.Go, "tint_hair", Pick(Hair)); if (top.HasValue || !model.Contains("dealer") && !model.Contains("guard") && !model.Contains("bartender")) { var a = Pick(Tops); var b = Pick(Legs); Kit.Tint(p.Go, "tint_primary", top ?? a); Kit.Tint(p.Go, "tint_secondary", legs ?? b); } }
            p._size = .95f + (float)r.NextDouble() * .1f; body.transform.localScale = Vector3.one * p._size; p._t = (float)r.NextDouble() * 10; p.Speed = 1f + (float)r.NextDouble() * .35f; bool old = HairOf(model) == Grey, lady = model.Contains("woman") || model.Contains("waitress"); int[] kinds = old ? new[] { 4, 4, 2, 6 } : lady ? new[] { 0, 1, 2, 5, 5 } : new[] { 0, 1, 2, 3, 3, 6 }; p._way0 = kinds[r.Next(kinds.Length)]; if (seed % 1000 == 41 || model == "person_guard") p._way0 = 3; p.Speed *= Ways[p._way0].Fast; if (p._skin != null) p._nearMats = p._skin.sharedMaterials; p._was = p.Pose; return p;
        }

        /// <summary>The people made with a skeleton bring three bodies for near, middle and far, one material and a face that can blink and smile.</summary>
        private void Living(GameObject body)
        {
            var all = body.GetComponentsInChildren<SkinnedMeshRenderer>(true); if (all.Length == 0) return; SkinnedMeshRenderer By(string n) => all.FirstOrDefault(x => x.name == n) ?? all[0];
            _body = new[] { By("body"), By("body_mid"), By("body_far") }; _own = new Material(_body[0].sharedMaterial) { name = "person" }; foreach (var x in all) { x.sharedMaterial = _own; x.quality = x == _body[0] ? SkinQuality.Bone4 : x == _body[1] ? SkinQuality.Bone2 : SkinQuality.Bone1; x.shadowCastingMode = x == _body[2] ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On; x.enabled = x == _body[0]; }
            _blink = _body[0].sharedMesh.GetBlendShapeIndex("blink"); _grin = _body[0].sharedMesh.GetBlendShapeIndex("smile"); Fingers();
        }
        private void Near(float dt)
        {
            if (_lod != 0 || dt <= 0) return; _blinkT -= dt; if (_blinkT < -.17f) _blinkT = Rnd(1.8f, 6); if (_blink >= 0) _body[0].SetBlendShapeWeight(_blink, _blinkT < 0 ? 100 * Mathf.Clamp01(1.5f * Mathf.Sin(-_blinkT / .17f * Mathf.PI)) : 0);
            float want = _mood > 0 ? _moodKind switch { Mood.Cheer => 85, Mood.Clap => 60, Mood.Talk => 30, Mood.Slump => 0, _ => 10 } : 6 + _seed % 1 * 14; _smile = Mathf.Lerp(_smile, want, 1 - Mathf.Exp(-dt * 4)); if (_grin >= 0) _body[0].SetBlendShapeWeight(_grin, _smile); Face2();
        }
        /// <summary>All parts become one mesh moved by bones: far fewer draw calls for a full room. A second one has a single material, for people far away.</summary>
        private void Merge(string model, GameObject body)
        {
            var parts = body.GetComponentsInChildren<MeshFilter>(); if (parts.Length == 0) return;
            if (!_skins.TryGetValue(model, out var skin))
            {
                var pos = new List<Vector3>(); var nrm = new List<Vector3>(); var uv = new List<Vector2>(); var w = new List<BoneWeight>(); var tris = new Dictionary<Material, List<int>>(); var order = new List<Material>(); var bind = new Matrix4x4[parts.Length]; var toBody = body.transform.worldToLocalMatrix;
                for (int i = 0; i < parts.Length; i++)
                {
                    var f = parts[i]; var m = f.sharedMesh; var mx = toBody * f.transform.localToWorldMatrix; bind[i] = mx.inverse; int off = pos.Count; pos.AddRange(m.vertices.Select(v => mx.MultiplyPoint3x4(v))); nrm.AddRange(m.normals.Select(v => mx.MultiplyVector(v).normalized)); uv.AddRange(m.uv); w.AddRange(Enumerable.Repeat(new BoneWeight { boneIndex0 = i, weight0 = 1 }, m.vertexCount));
                    var ms = f.GetComponent<MeshRenderer>().sharedMaterials; for (int s = 0; s < ms.Length; s++) { if (!tris.TryGetValue(ms[s], out var l)) { tris[ms[s]] = l = new List<int>(); order.Add(ms[s]); } l.AddRange(m.GetTriangles(s).Select(x => x + off)); }
                }
                Mesh Build(string name) { var mesh = new Mesh { name = name, indexFormat = pos.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 }; mesh.SetVertices(pos); mesh.SetNormals(nrm); mesh.SetUVs(0, uv); mesh.boneWeights = w.ToArray(); mesh.bindposes = bind; return mesh; }
                var near = Build(model); near.subMeshCount = order.Count; for (int s = 0; s < order.Count; s++) near.SetTriangles(tris[order[s]], s); near.RecalculateBounds(); _skins[model] = skin = new Skinned { Mesh = near, Mats = order.ToArray() };
                if (order.Count > 3) { for (int s = 0; s < order.Count; s++) foreach (int v in tris[order[s]]) uv[v] = new Vector2((s + .5f) / order.Count, .5f); 
                    // points closer than 2 cm fall together; nobody sees that from far away
                    var cell = new Dictionary<(int, int, int, int, int), int>(); var to = new int[pos.Count]; var keep = new List<int>(); const float g0 = .02f; for (int v = 0; v < pos.Count; v++) { var q = pos[v]; var key = (Mathf.RoundToInt(q.x / g0), Mathf.RoundToInt(q.y / g0), Mathf.RoundToInt(q.z / g0), w[v].boneIndex0, Mathf.RoundToInt(uv[v].x * 100)); if (!cell.TryGetValue(key, out int n)) { cell[key] = n = keep.Count; keep.Add(v); } to[v] = n; }
                    var ft = new List<int>(); foreach (var m in order) { var l = tris[m]; for (int k = 0; k < l.Count; k += 3) { int a = to[l[k]], b = to[l[k + 1]], c = to[l[k + 2]]; if (a != b && b != c && a != c) { ft.Add(a); ft.Add(b); ft.Add(c); } } }
                    int all = pos.Count; pos = keep.Select(v => pos[v]).ToList(); nrm = keep.Select(v => nrm[v]).ToList(); uv = keep.Select(v => uv[v]).ToList(); w = keep.Select(v => w[v]).ToList(); var far = Build(model + " far"); far.SetTriangles(ft, 0); if (GameRoot.Testing) Debug.Log($"SOAK people {model}: {all} points near, {keep.Count} far");
                    far.RecalculateBounds(); skin.Far = far; }
            }
            var bones = parts.Select(x => x.transform).ToArray(); foreach (var f in parts) { UnityEngine.Object.Destroy(f.GetComponent<MeshRenderer>()); UnityEngine.Object.Destroy(f); }
            var g = new GameObject("skin"); g.transform.SetParent(body.transform, false); var r = g.AddComponent<SkinnedMeshRenderer>(); r.sharedMesh = skin.Mesh; r.sharedMaterials = skin.Mats; r.bones = bones; r.rootBone = body.transform; r.localBounds = new Bounds(new Vector3(0, .9f, 0), new Vector3(1.6f, 2.2f, 1.6f)); r.updateWhenOffscreen = false; r.quality = SkinQuality.Bone1; _skin = r; _model = skin;
        }
        private static readonly Dictionary<Texture, Color> _mean = new Dictionary<Texture, Color>();
        private static Color Mean(Texture t)
        {
            if (t == null) return Color.white; if (_mean.TryGetValue(t, out var c)) return c; var a = RenderTexture.GetTemporary(256, 256, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); Graphics.Blit(t, a); RenderTexture.active = a; var x = new Texture2D(256, 256, TextureFormat.RGBA32, false); x.ReadPixels(new Rect(0, 0, 256, 256), 0, 0); RenderTexture.active = null; RenderTexture.ReleaseTemporary(a); Vector4 sum = Vector4.zero; var px = x.GetPixels(); foreach (var q in px) sum += (Vector4)q; UnityEngine.Object.Destroy(x); return _mean[t] = (Color)(sum / px.Length);
        }
        /// <summary>People far away; the floor mirror leaves them out.</summary>
        public const int FarLayer = 28; /* the player himself: only mirrors show him */ public const int SelfLayer = 27;
        /// <summary>One draw call instead of nine when the person is small in the picture.</summary>
        private void Detail()
        {
            if (_body == null && _model?.Far == null || Stage.Cam == null || Close) return; float d = (T.position - Stage.Cam.transform.position).magnitude * Mathf.Tan(Stage.Cam.fieldOfView * .5f * Mathf.Deg2Rad);
            if (_body != null)
            {
                int lod = d > (_lod > 1 ? 4.6f : 5) ? 2 : d > (_lod > 0 ? 1.9f : 2.1f) ? 1 : 0; if (lod == _lod) return; _lod = lod; for (int i = 0; i < 3; i++) { _body[i].enabled = i == lod; _body[i].gameObject.layer = lod == 2 ? FarLayer : 0; }
                _far = lod == 2; foreach (var h in _held) if (h != null) h.SetActive(!_far && !_desk); return;
            }
            bool far = d > (_far ? 3.9f : 4.4f); if (far == _far) return; _far = far;
            if (far && _farMats == null) { int n = _nearMats.Length; var tex = new Texture2D(n, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp }; for (int i = 0; i < n; i++) { var m = _nearMats[i]; var c = m.GetColor("_BaseColor") * Mean(m.GetTexture("_BaseMap")); c.a = 1; tex.SetPixel(i, 0, c); } tex.Apply(); int plain = Mathf.Max(0, Array.FindIndex(_nearMats, m => m.GetTexture("_BaseMap") == null)); var one = new Material(_nearMats[plain]) { name = "person far" }; one.SetTexture("_BaseMap", tex); one.SetColor("_BaseColor", Color.white); _farMats = new[] { one }; }
            _skin.gameObject.layer = far ? FarLayer : 0; _skin.sharedMesh = far ? _model.Far : _model.Mesh; _skin.sharedMaterials = far ? _farMats : _nearMats; foreach (var h in _held) if (h != null) h.SetActive(!far);
        }

        // ---- orders

        /// <summary>Walks a way (world points) and calls back at the end.</summary>
        public void Walk(List<Vector3> way, Action arrive = null) { _way = way; _at = 0; _arrive = arrive; _gt = -1; _face = null; Pose = Pose.Walk; }
        public void Stop() { _way = null; _arrive = null; _gt = -1; _gdone = null; if (Pose == Pose.Walk) Pose = Pose.Stand; }
        /// <summary>Goes the last step to a chair, turns and sits down. side: -1 or 1 = around the chair on that side, 0 = straight.</summary>
        public void SitDown(Vector3 seat, float yaw, float height, int side = 0, Action done = null) { Stop(); SeatHeight = height; seat.y = 0; Glide(seat, seat + Quaternion.Euler(0, yaw, 0) * new Vector3(side * .4f, 0, -.12f), yaw, side == 0 ? 1.1f : 1.7f, true, done); }
        /// <summary>Gets up from a chair and steps to a free place beside it.</summary>
        public void GetUp(Vector3 to, int side = 0, Action done = null) { var p = T.position; to.y = 0; var d = to - p; Glide(to, p + T.rotation * new Vector3(side * .4f, 0, -.12f), Quaternion.LookRotation(d.sqrMagnitude < .001f ? T.forward : d).eulerAngles.y, side == 0 ? 1.2f : 1.7f, false, done); Pose = Pose.Stand; }
        private void Glide(Vector3 to, Vector3 by, float yaw, float seconds, bool down, Action done) { _g0 = T.position; _g1 = by; _g2 = to; _gy0 = T.eulerAngles.y; _gy2 = yaw; _gt = 0; _glong = seconds; _gdown = down; _gdone = done; }
        /// <summary>Turns on the spot.</summary>
        public void Face(float yaw) => _face = yaw;
        /// <summary>Hand movement. 0 one hand over the table, 1 both hands, 2 press a button, 3 drink, 4 pull a lever, 5 sweep the table, 6 a punch, 7 point at somebody.</summary>
        public void Gesture(int kind = 0) { GestureCount++; _kind = kind; if (DeskGesture(kind)) return; _gesture = 0; _gestureRate = (kind == 3 ? .42f : kind == 5 ? .9f : kind == 2 ? 2.4f : kind == 6 ? 2.1f : kind == 7 ? .6f : kind == 8 ? .45f : 1.6f) * (.9f + (float)_r.NextDouble() * .2f); }
        public void Feel(Mood m, float seconds) { _moodKind = m; _mood = seconds; }
        /// <summary>Turns the head, degrees to the person's right.</summary>
        public void LookTo(float degrees) => _look = degrees;
        /// <summary>Looks at a point of the room for a while.</summary>
        public void LookAt(Vector3 at, float seconds) { _lookAt = at; _lookT = seconds; }
        public Vector3 HeadAt => _b[(int)J.Head] != null ? _b[(int)J.Head].position + Vector3.up * .12f : T.position + Vector3.up * 1.6f;
        /// <summary>Hangs a thing into a hand; it keeps upright.</summary>
        public void Hold(GameObject thing, bool left, Vector3 at) { var h = _b[(int)(left ? J.HandL : J.HandR)] ?? _b[(int)(left ? J.ForeL : J.ForeR)]; if (h == null) { UnityEngine.Object.Destroy(thing); return; } thing.transform.SetParent(h, false); thing.transform.localPosition = _body != null ? new Vector3(left ? -.035f : .035f, -.09f, 0) : at; /* in the palm */ _held.Add(thing); thing.SetActive(!_far && !_desk); }
        public void DropAll() { foreach (var h in _held) if (h != null) UnityEngine.Object.Destroy(h); _held.Clear(); }

        // ---- everybody walks in an own way: length of step, swing of the arms, how far they stand off, lean, sway of the hips, roll and turn of the shoulders, speed
        private readonly struct Way { public readonly float Step, Swing, Out, Lean, Sway, Roll, Turn, Fast, Sag; public Way(float step, float swing, float wide, float lean, float sway, float roll, float turn, float fast, float sag) { Step = step; Swing = swing; Out = wide; Lean = lean; Sway = sway; Roll = roll; Turn = turn; Fast = fast; Sag = sag; } }
        private static readonly Way[] Ways = { new Way(1, 1, 0, 0, .012f, 1, 1, 1, 0), /* in a hurry */ new Way(1.12f, 1.4f, 0, -4.5f, .006f, .6f, 1.2f, 1.22f, 0), /* strolls */ new Way(.86f, .6f, 1, 2.5f, .022f, 2, .7f, .8f, 0), /* broad shoulders */ new Way(.98f, .85f, 8, 1.5f, .02f, 4, 1.9f, .95f, 0), /* old */ new Way(.68f, .5f, 3, -8, .02f, 2.5f, .6f, .7f, .035f), /* light, from the hips */ new Way(.92f, .9f, 3, 1, .034f, -2, 1.3f, .97f, 0), /* tired */ new Way(.8f, .4f, 1, -5, .014f, 1.5f, .5f, .78f, .015f) };
        private int _way0; /// <summary>A guest: changes the posture of the arms now and then while standing.</summary>
        public bool Easy; private float _easyT = 6; private Arms _first; private bool _firstKnown;
        private void Ease(float dt) { if (!Easy || (_easyT -= dt) > 0 || _way != null || _mood > 0) return; _easyT = Rnd(6, 18); if (!_firstKnown) { _firstKnown = true; _first = Arms; } if (_first == Arms.Glass || _first == Arms.Phone) return; var of = new[] { Arms.Hang, Arms.Hang, Arms.Front, Arms.Hip, Arms.Back, Arms.Cross, Arms.Cross, Arms.Pocket, _first }; Arms = of[_r.Next(of.Length)]; }

        // ---- every frame

        private float Rnd(float a, float b) => a + (float)_r.NextDouble() * (b - a);
        private void Set(J j, float x, float y = 0, float z = 0) => _to[(int)j] = new Vector3(x, y, z);

        private void Travel(float dt)
        {
            var from = T.position; if (Drive.HasValue) { var by = Drive.Value - from; T.SetPositionAndRotation(Drive.Value, Quaternion.Euler(0, DriveYaw, 0)); if (dt > 0) Velocity = Vector3.Lerp(Velocity, by.sqrMagnitude > 4 ? Vector3.zero : by / dt, 1 - Mathf.Exp(-dt * 12)); return; }
            if (_gt >= 0)
            {
                _gt = Mathf.Min(1, _gt + dt / _glong); float k = _gt, m = _gdown ? Mathf.Clamp01(k / .72f) : Mathf.Clamp01((k - .28f) / .72f); m = m * m * (3 - 2 * m); T.position = Vector3.Lerp(Vector3.Lerp(_g0, _g1, m), Vector3.Lerp(_g1, _g2, m), m); T.rotation = Quaternion.Slerp(Quaternion.Euler(0, _gy0, 0), Quaternion.Euler(0, _gy2, 0), m);
                if (_gdown && k > .6f) Pose = Pose.Sit; if (k >= 1) { _gt = -1; var a = _gdone; _gdone = null; a?.Invoke(); }
            }
            else if (_way != null)
            {
                var goal = _way[_at]; bool last = _at == _way.Count - 1; var d = goal - from; d.y = 0; float dist = d.magnitude;
                if (Guide == null) { float step = Speed * dt; if (dist <= step + .02f) { T.position = goal; Next(); } else { T.position += d / dist * step; T.rotation = Quaternion.Slerp(T.rotation, Quaternion.LookRotation(d), 1 - Mathf.Exp(-dt * 7)); } }
                else if (dist < (last ? .07f : .3f)) Next();
                else
                {
                    float v = last ? Mathf.Min(Speed, .3f + dist * 1.5f) : Speed; float off = Vector3.Angle(T.forward, d); if (off > 60) v *= Mathf.Lerp(1, .15f, (off - 60) / 80); /* turn first, then go */ var want = Guide(this, d / dist * v, dt); _pace = Mathf.MoveTowards(_pace, want.magnitude, dt * 3); if (want.sqrMagnitude > .0001f) { T.position += want.normalized * Mathf.Min(_pace, want.magnitude) * dt; }
                    var look = want.sqrMagnitude > .02f ? want : d; float yaw = T.eulerAngles.y, to = Quaternion.LookRotation(look).eulerAngles.y, by = Mathf.DeltaAngle(yaw, to); T.rotation = Quaternion.Euler(0, yaw + Mathf.Sign(by) * Mathf.Min(Mathf.Abs(by) * (1 - Mathf.Exp(-dt * 5)), 210 * dt), 0);
                }
            }
            else if (_face.HasValue) { float by = Mathf.DeltaAngle(T.eulerAngles.y, _face.Value); if (Mathf.Abs(by) < 1.5f) { _face = null; } else T.rotation = Quaternion.Euler(0, T.eulerAngles.y + Mathf.Sign(by) * Mathf.Min(Mathf.Abs(by) * (1 - Mathf.Exp(-dt * 4)) + 8 * dt, 130 * dt), 0); }
            if (_way == null) _pace = 0; if (dt > 0 && Go != null) Velocity = (T.position - from) / dt; /* who arrives at the door is gone by now */
        }
        private void Next() { if (++_at < _way.Count) return; _way = null; Pose = Pose.Stand; var a = _arrive; _arrive = null; a?.Invoke(); }

        /// <summary>Bends hip and knee so that the sole reaches a point under the hip: forward and down.</summary>
        private void Leg(J leg, J shin, J foot, float forward, float down, float side)
        {
            float d = Mathf.Clamp(Mathf.Sqrt(forward * forward + down * down), .2f, (_thigh + _shin) * .9985f), a = Mathf.Atan2(forward, down), b = Mathf.Acos(Mathf.Clamp((_thigh * _thigh + d * d - _shin * _shin) / (2 * _thigh * d), -1, 1)), k = Mathf.PI - Mathf.Acos(Mathf.Clamp((_thigh * _thigh + _shin * _shin - d * d) / (2 * _thigh * _shin), -1, 1));
            Set(leg, (a + b) * Mathf.Rad2Deg, 0, side); Set(shin, -k * Mathf.Rad2Deg); Set(foot, -(a + b - k) * Mathf.Rad2Deg);
        }
        /// <summary>One foot of the walk: on the floor it stays where it is (runs back under the body), then it swings forward.</summary>
        private static void Foot(float phase, float half, out float z, out float lift) { phase -= Mathf.Floor(phase); const float st = .56f; if (phase < st) { z = Mathf.Lerp(half, -half, phase / st); lift = phase > .46f ? (phase - .46f) * .3f : 0; } else { float k = (phase - st) / (1 - st); z = Mathf.Lerp(-half, half, k * k * (3 - 2 * k)); lift = .03f * (1 - k) + Mathf.Sin(k * Mathf.PI) * .055f; } }

        public void Tick(float dt)
        {
            if (Go == null || _b[0] == null) return; Travel(dt); if (Go == null) return; _t += dt; _gesture += dt * _gestureRate; if (_mood > 0) _mood -= dt; if (_lookAt.HasValue && (_lookT -= dt) < 0) _lookAt = null; if (dt <= 0) return; MoveHands(dt);
            float speed = Velocity.magnitude; bool turning = _face.HasValue && Mathf.Abs(Mathf.DeltaAngle(T.eulerAngles.y, _face.Value)) > 12; _gait = Mathf.MoveTowards(_gait, speed > .08f && Pose != Pose.Sit && Pose != Pose.Floor ? 1 : turning ? .45f : 0, dt * 3.2f); var way = Ways[_way0]; float stride = (.72f + .5f * Mathf.Clamp(speed, .3f, 2.6f)) * _size * way.Step; _walk += speed > .08f ? speed * dt / stride : turning ? dt * .8f : 0;
            Detail(); if (Unseen) return; if (_body != null)
            {
                Near(dt); _saved += dt; int every = _lod == 2 ? 3 : _lod == 1 ? 2 : 1; if (every > 1 && (Time.frameCount + (int)(_seed * 100)) % every != 0) return; // small people move their limbs less often
                dt = Mathf.Min(.1f, _saved); _saved = 0;
            }
            if (Pose != _was) { _was = Pose; _change = 0; } _change += dt;
            float slow = Mathf.Sin(_t * (.35f + _seed % 1 * .2f) + _seed * 3), breathe = Mathf.Sin(_t * (1.35f + _seed % .7f * .4f) + _seed), lean = -2.5f - _seed % 2.5f, twist = 0, hips = 0, drop = -.008f, nod = 0, turn = 0, chin = 0, aL = 2 + slow * 1.5f, aR = 2 - slow * 1.5f, fL = 13, fR = 13, oL = 6, oR = 6, iL = 0, iR = 0;

            // the head: now and then a new point to look at, quick to go there, long to stay
            if ((_glanceT -= dt) < 0) { _glanceT = Rnd(1.2f, 5.5f); bool ahead = _r.Next(100) < 45; float wide = Pose == Pose.Deal || Pose == Pose.Sit || Pose == Pose.Lean ? 26 : Pose == Pose.Walk ? 24 : 52; _glanceTurn = ahead ? Rnd(-6, 6) : Rnd(-wide, wide); _glanceNod = Rnd(-7, 4); }
            turn = _glanceTurn + _look; nod = _glanceNod; if (_lookAt.HasValue) { var to = _lookAt.Value - HeadAt; var l = Quaternion.Inverse(T.rotation) * to; float yaw = Mathf.Atan2(l.x, l.z) * Mathf.Rad2Deg; if (Mathf.Abs(yaw) < 115) { turn = Mathf.Clamp(yaw, -72, 72); nod = Mathf.Clamp(Mathf.Atan2(l.y, new Vector2(l.x, l.z).magnitude) * Mathf.Rad2Deg, -38, 25); } }

            Ease(dt); bool standing = Pose != Pose.Sit && Pose != Pose.Floor; if (standing)
            {
                // weight on one leg, then on the other
                if ((_sideT -= dt) < 0) { _sideT = Rnd(4, 13); _side = Pose == Pose.Deal || Pose == Pose.Serve || Pose == Pose.Lean ? Rnd(-.5f, .5f) : _side > 0 ? -Rnd(.6f, 1) : Rnd(.6f, 1); } _sideNow = Mathf.Lerp(_sideNow, _side, 1 - Mathf.Exp(-dt * 2.2f)); float still = 1 - _gait, w = _sideNow * still; hips = w * .035f * _size;
                float half = stride * .28f * (turning && speed < .08f ? .12f : 1); Foot(_walk, half, out float zL, out float uL); Foot(_walk + .5f, half, out float zR, out float uR); float bob = Mathf.Cos(_walk * Mathf.PI * 4); float free = .5f + .5f * Mathf.Abs(w); drop = Mathf.Lerp(-.006f - Mathf.Abs(w) * .012f, -.019f - .013f * bob - way.Sag, _gait); float h = _thigh + _shin + drop;
                float sL = w > 0 ? .07f * free * w : 0, sR = w < 0 ? -.07f * free * w : 0; Leg(J.LegL, J.ShinL, J.FootL, Mathf.Lerp(.015f + sL, zL, _gait), h - uL * _gait, 2.5f * still); Leg(J.LegR, J.ShinR, J.FootR, Mathf.Lerp(-.01f + sR, zR, _gait), h - uR * _gait, -2.5f * still);
                float s = Mathf.Cos(_walk * Mathf.PI * 2); if (_gait > 0) { float g = _gait * Mathf.Clamp01(speed / 1.1f); lean += g * (way.Lean - 2.5f); twist = s * 5 * g * way.Turn; chin = s * way.Roll * g; hips += Mathf.Sin(_walk * Mathf.PI * 2) * way.Sway * g; oL += way.Out * g; oR += way.Out * g; float swing = 19 * way.Swing; aL -= s * swing * g; aR += s * swing * g; fL += g * (10 - s * 7); fR += g * (10 + s * 7); turn *= 1 - .3f * g; }
                switch (Arms)
                {
                    case Arms.Front: aL = 20; aR = 20; fL = fR = 48; iL = iR = 34; oL = oR = 3; break;
                    case Arms.Back: aL = aR = -22; fL = fR = 14; iL = iR = 30; oL = oR = 8; lean += 1; break;
                    case Arms.Phone: aR = 26; fR = 104; iR = 24; oR = 2; if (!_lookAt.HasValue) { nod = -30 + _glanceNod * .4f; turn = turn * .15f + 6; } break;
                    case Arms.Glass: aR = 14 + slow * 2; fR = 88 + slow * 4; iR = 14; break;
                    case Arms.Hip: aL = -14; oL = 36; fL = 82; iL = 62; break;
                    case Arms.Cross: aL = 30; aR = 36; fL = 92; fR = 84; iL = iR = 62; oL = oR = 10; lean += 1.5f; break;
                    case Arms.Pocket: aR = -8; oR = 16; fR = 34; iR = 12; break;
                    case Arms.Tray: aL = 12; fL = 96; oL = 5; break;
                }
                lean -= w * w * 1; chin += w * 3;
            }
            switch (Pose)
            {
                case Pose.Sit:
                    float low = Mathf.InverseLerp(.64f, .46f, SeatHeight), open = 3 + _seed % 4; drop = SeatHeight + .1f - _hip; float knee = Mathf.Lerp(62, 82, low); Set(J.LegL, 82, 0, open); Set(J.LegR, 82 - _seed % 5, 0, -open); Set(J.ShinL, -knee); Set(J.ShinR, -knee - _seed % 7); Set(J.FootL, knee - 82); Set(J.FootR, knee - 82);
                    aL = Mathf.Lerp(34, 50, low) + slow * 2.5f; aR = Mathf.Lerp(36, 52, low) - slow * 2.5f; fL = fR = Mathf.Lerp(62, 66, low); lean = -5 - _seed % 5 + slow * 1.6f; twist = slow * 2; if (Arms == Arms.Hang || Arms == Arms.Glass) { if (Arms == Arms.Hang) { aL = 30; fL = 52; iL = 24; aR = 30; fR = 52; iR = 24; } else { aR = 30; fR = 80; } } break;
                case Pose.Deal: aL = 27 + slow * 2; aR = 27 - slow * 2; fL = 62; fR = 62; oL = oR = 9; iL = iR = 8; lean = -5; nod -= 14; break;
                case Pose.Serve: aL = 24; fL = 80; aR = 28 + Mathf.Sin(_t * 5) * 8; fR = 84 + Mathf.Cos(_t * 5) * 12; nod -= 20; break;
                case Pose.Lean: lean = -13; aL = aR = 46; fL = fR = 44; nod -= 12; break;
                case Pose.Cheer: Feel(Mood.Cheer, .2f); break;
                case Pose.Floor: drop = .14f - _hip; Set(J.LegL, 84, 0, 7); Set(J.LegR, 86, 0, -9); Set(J.ShinL, -14); Set(J.ShinR, -4); Set(J.FootL, 8); Set(J.FootR, 4); lean = 16 + slow * 2; aL = aR = -34; fL = fR = 6; oL = oR = 14; iL = iR = 0; nod -= 6; break;
            }
            if (_mood > 0) switch (_moodKind)
            {
                case Mood.Cheer: float up = Mathf.Sin(_t * 9 + _seed); aL = 152 + up * 12; aR = 156 - up * 12; fL = fR = 24; oL = oR = 20; iL = iR = 0; if (standing) drop += Mathf.Abs(up) * .02f; lean = 2; nod = 8; break;
                case Mood.Slump: lean -= 11; nod = -28; turn *= .3f; aL = standing ? 6 : aL - 8; aR = standing ? 6 : aR - 8; break;
                case Mood.Clap: float c = Mathf.Abs(Mathf.Sin(_t * 9)); aL = aR = 42; fL = fR = 72; oL = oR = 2; iL = iR = 8 + c * 24; break;
                case Mood.Talk: float n = Mathf.PerlinNoise(_t * .9f, _seed), q = Mathf.PerlinNoise(_seed, _t * 1.1f); if (Arms != Arms.Glass && Arms != Arms.Phone) { aR += 26 * n; fR += 62 * n; iR += 10 * q; } if (Arms == Arms.Hang || Arms == Arms.Glass) { aL += 22 * q; fL += 52 * q; } nod += Mathf.Sin(_t * 4.3f) * 4 * n; twist += (n - .5f) * 8; break;
            }
            if (_gesture < 1)
            {
                float g = Mathf.Sin(_gesture * Mathf.PI); switch (_kind)
                {
                    case 8: float hi = Mathf.Clamp01(g * 1.8f); aR = Mathf.Lerp(aR, 128, hi); fR = Mathf.Lerp(fR, 52 + Mathf.Sin(_gesture * 34) * 6, hi); oR = Mathf.Lerp(oR, 24 + Mathf.Sin(_gesture * 34) * 20, hi); iR *= 1 - hi; break; /* waves to somebody */
                    case 0: aR += g * 30; fR -= g * 34; twist -= g * 10; oR += g * 12; break;
                    case 1: aR += g * 26; aL += g * 26; fR -= g * 26; fL -= g * 26; lean -= g * 7; break;
                    case 2: aR = Mathf.Lerp(aR, 48, g); fR = Mathf.Lerp(fR, 50, g); iR *= 1 - g; lean -= g * 2; break;
                    case 3: float m = Mathf.SmoothStep(0, 1, Mathf.Min(1, g * 1.5f)); aR = Mathf.Lerp(aR, 50, m); fR = Mathf.Lerp(fR, 128, m); iR = Mathf.Lerp(iR, 22, m); nod += m * 10; turn *= 1 - m; break;
                    case 4: aR = Mathf.Lerp(aR, 92 - 50 * _gesture, g); fR = Mathf.Lerp(fR, 20, g); oR += g * 14; twist -= g * 8; lean -= g * 4; break;
                    case 5: aR += g * 34; fR -= g * 30; oR += Mathf.Cos(_gesture * Mathf.PI) * 24 * g; twist += Mathf.Cos(_gesture * Mathf.PI) * 14 * g; lean -= g * 6; break;
                    case 6: float hit = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.3f, .5f, _gesture)) * Mathf.SmoothStep(1, 0, Mathf.InverseLerp(.62f, 1, _gesture)), back = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0, .28f, _gesture)) * (1 - Mathf.InverseLerp(.3f, .45f, _gesture)); aR = Mathf.Lerp(aR, -30, back); fR = Mathf.Lerp(fR, 118, back); aR = Mathf.Lerp(aR, 86, hit); fR = Mathf.Lerp(fR, 8, hit); aL = Mathf.Lerp(aL, 38, g); fL = Mathf.Lerp(fL, 105, g); iL = Mathf.Lerp(iL, 20, g); iR *= 1 - g; twist += back * 22 - hit * 26; lean -= hit * 9; break;
                    case 7: float p = Mathf.SmoothStep(0, 1, Mathf.Min(1, g * 1.8f)); aR = Mathf.Lerp(aR, 78, p); fR = Mathf.Lerp(fR, 6 + Mathf.Sin(_gesture * 40) * 4, p); oR *= 1 - p; iR *= 1 - p; twist -= p * 6; lean -= p * 3; break;
                }
            }
            if (_sign > 0) SignArms(ref aL, ref fL, ref oL, ref iL, ref aR, ref fR, ref oR, ref iR); if (Pull != null) { aL = Pull[0]; fL = Pull[1]; oL = Pull[2]; iL = Pull[3]; aR = Pull[4]; fR = Pull[5]; oR = Pull[6]; iR = Pull[7]; }
            if (_body != null)
            {
                // palms: towards the body when the arm hangs, down over a table or on the knees, up under a tray
                float flat = Pose == Pose.Floor ? -60 : Pose == Pose.Sit || Pose == Pose.Deal || Pose == Pose.Lean ? 68 : _gait > .5f ? 12 : 22, hL = flat, hR = flat; if (Arms == Arms.Tray && standing) hL = -78; if (Arms == Arms.Glass || Arms == Arms.Phone) hR = -4; if (Arms == Arms.Hip) hL = 40; if (_mood > 0 && _moodKind == Mood.Clap) hL = hR = 0; if (_mood > 0 && _moodKind == Mood.Cheer) hL = hR = 10;
                if (_gesture < 1) { float g = Mathf.Sin(_gesture * Mathf.PI); hR = Mathf.Lerp(hR, _kind == 3 ? 0 : 68, g); if (_kind == 1) hL = Mathf.Lerp(hL, 68, g); }
                Set(J.HandL, 0, hL); Set(J.HandR, 0, -hR);
            }
            bool led = Gaze.HasValue && !(_gesture < 1 && _kind == 3); if (led) { turn = Mathf.Clamp(Gaze.Value.x, -Neck.End, Neck.End); nod = Mathf.Clamp(Gaze.Value.y, -45, 35); }
            // part of a wide look comes from the shoulders
            float quick = 1 - Mathf.Exp(-dt * (led ? 12 : 6)), body = led || standing && _gait < .5f || Pose == Pose.Sit ? Mathf.Clamp(turn * .22f, -16, 16) : 0; _bodyTurn = Mathf.Lerp(_bodyTurn, body, 1 - Mathf.Exp(-dt * 3)); _headTurn = Mathf.Lerp(_headTurn, turn - _bodyTurn, quick); _headNod = Mathf.Lerp(_headNod, nod, quick);
            if (_body != null) { Stretch(dt, out float bend, out float round); lean += bend; twist += round; }
            Set(J.Torso, lean + breathe * .7f, twist + _bodyTurn, chin); Set(J.Head, _headNod - lean * .7f, _headTurn - twist * .6f, -chin * .8f); Set(J.ArmL, aL + breathe * .5f, 0, oL); Set(J.ArmR, aR + breathe * .5f, 0, -oR); Set(J.ForeL, fL, iL); Set(J.ForeR, fR, -iR);
            float soft = Mathf.Lerp(5, 22, Mathf.Clamp01(_change / .9f)), kk = 1 - Mathf.Exp(-dt * soft), arm = 1 - Mathf.Exp(-dt * Mathf.Min(soft, 11)); for (int i = 1; i < _b.Length; i++) { if (_b[i] == null || _body == null && (i == (int)J.HandL || i == (int)J.HandR)) continue; _now[i] = Vector3.Lerp(_now[i], _to[i], i >= (int)J.LegL ? kk : arm); _b[i].localRotation = Quaternion.Euler(_now[i]); }
            _hipNow = Vector3.Lerp(_hipNow, _hipAt + new Vector3(hips, drop, 0), 1 - Mathf.Exp(-dt * Mathf.Min(soft, 16))); _b[0].localPosition = _hipNow; if (_body != null) { LayHands(dt); PlaceHands(dt); } foreach (var h in _held) if (h != null) h.transform.rotation = Quaternion.Euler(0, T.eulerAngles.y, 0);
        }
        public void Remove() { if (_glass != null) UnityEngine.Object.Destroy(_glass.gameObject); if (Go != null) UnityEngine.Object.Destroy(Go); if (_own != null) UnityEngine.Object.Destroy(_own); if (_faceMat != null) UnityEngine.Object.Destroy(_faceMat); if (_farMats != null) { UnityEngine.Object.Destroy(_farMats[0].GetTexture("_BaseMap")); UnityEngine.Object.Destroy(_farMats[0]); _farMats = null; } Go = null; All.Remove(this); }
    }
}
