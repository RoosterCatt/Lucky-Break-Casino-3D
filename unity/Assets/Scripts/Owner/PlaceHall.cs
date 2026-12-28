using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Casino.Manager;
using UnityEngine;

namespace Lbc
{
    /// <summary>What stands in the owner's hall. The rules say what is where; here the models follow: games, goods, crates and the lamps over the tables.
    /// A game's model is lent from a place nobody owns or built once and kept. When the owner mode ends everything goes back to where the building has it.</summary>
    public sealed partial class OwnerMode
    {
        /// <summary>Crates arrive here: the east end of the Promenade.</summary>
        public static readonly Vector3 BackDoor = new Vector3(23.2f, 0, 13);
        private PlaceWays _ways; private Transform _own; private bool _placeOn, _syncing; private int _plotsKnown = -1, _goodsKnown = -1;
        private readonly Dictionary<string, Station> _standing = new Dictionary<string, Station>(); private readonly Dictionary<string, GameObject> _goods = new Dictionary<string, GameObject>(), _crates = new Dictionary<string, GameObject>();
        private static Dictionary<Station, Plot> _home; private static Plot[] _homePlots; private static readonly List<Station> _made = new List<Station>(); private static Dictionary<string, (Type type, string title)> _types;

        // ---- begin and end

        private void PlaceBegin()
        {
            if (_home == null) { _home = GameRoot.Stations.ToDictionary(s => s, s => s.Plot); _homePlots = World.Plots; foreach (var s in GameRoot.Stations) PlaceWays.ShapeOf(s.Plot.kind); }
            _own = new GameObject("Own things").transform; _own.SetParent(_root); _ways = new PlaceWays(id => _g?.Plot(id) is PlotState p ? KindName(p.Kind) : "", () => _g != null && !_g.SecondVersion); _g.Ways = _ways; _g.PlaceChanged += OnPlace; _placeOn = true; if (_g.SecondVersion) PlaceModels.Door(_own, BackDoor);
            foreach (var s in _made) if (!GameRoot.Stations.Contains(s)) GameRoot.Stations.Add(s); if (_g.SecondVersion) { foreach (var m in _signs.Values) UnityEngine.Object.Destroy(m); _signs.Clear(); } HallClear(_g.SecondVersion); PlaceSync(); LookAll(); PlaceGlue(); double t = Time.realtimeSinceStartupAsDouble; int made = 0; while (made < 30 && Ahead()) made++; _aheadDay = _g.Day; if (made > 0) Debug.Log($"PLACE {made} models built ahead in {(Time.realtimeSinceStartupAsDouble - t) * 1000:0} ms");
        }
        private void PlaceEnd()
        {
            if (!_placeOn) return; _placeOn = false; HoldEnd(); _build = false; CardClose(); if (_g != null) { _g.PlaceChanged -= OnPlace; _g.Ways = null; } LookBackToBuilt(); HallClear(false);
            foreach (var s in _made) { Park(s); GameRoot.Stations.Remove(s); } World.Plots = _homePlots; World.Things.Clear(); foreach (var p in _homePlots) { p.Pos = new Vector3(p.x, 0, -p.z); p.Rot = Quaternion.Euler(0, -p.yaw, 0); }
            foreach (var h in _home) { if (h.Key.Plot != h.Value) { World.Lend(h.Key.Plot, h.Value); h.Key.Plot = h.Value; } h.Key.Root.SetPositionAndRotation(h.Value.Pos, h.Value.Rot); }
            _lost.Clear(); _standing.Clear(); _goods.Clear(); _crates.Clear(); if (_own != null) UnityEngine.Object.Destroy(_own.gameObject); PlaceLamps.Home(); _plotsKnown = _goodsKnown = -1;
        }

        // ---- the hall follows the rules

        private static string KindName(GameKind k) => k.ToString().ToLowerInvariant();
        private static Vector3 Pos(double x, double z) => new Vector3((float)x, 0, -(float)z); private static Quaternion Rot(double yaw) => Quaternion.Euler(0, -(float)yaw, 0);
        private void OnPlace(string id) { if (_hold != null && _hold.Id == null && _hold.S != null && _g.Plot(id) != null) _standing[id] = _hold.S; if (_g.Plot(id) == null && _g.FindGood(id) == null && _g.LookOf(id) != null) { LookAll(); return; } PlaceSync(); Reroute(id); }

        /// <summary>Puts every model where the rules have it. Cheap when nothing changed.</summary>
        private void PlaceSync()
        {
            if (_g == null || _syncing) return; _syncing = true; var plots = _homePlots.ToDictionary(p => p.id); var all = new List<Plot>(_homePlots);
            foreach (var p in World.Plots) if (!plots.ContainsKey(p.id) && _g.Plot(p.id) != null) { plots[p.id] = p; all.Add(p); }
            foreach (var p in _g.Plots)
            {
                if (!plots.TryGetValue(p.Id, out var w)) { w = new Plot { id = p.Id, kind = KindName(p.Kind), variant = p.Variant, Rot = Quaternion.identity, Pos = BackDoor }; plots[p.Id] = w; all.Add(w); } else if (p.Kind == GameKind.Slot && w.variant % Machines != p.Variant % Machines) { all.Remove(w); w = new Plot { id = p.Id, kind = w.kind, variant = p.Variant, extra = w.extra, Pos = w.Pos, Rot = w.Rot }; plots[p.Id] = w; all.Add(w); /* another machine was chosen; the plan of the hall itself stays as it is */ } if (!p.Stored) { w.Pos = Pos(p.X, p.Z); w.Rot = Rot(p.Yaw); }
            }
            World.Plots = all.ToArray(); foreach (string id in _standing.Keys.Where(k => !(_g.Plot(k) is PlotState p) || !p.Owned).ToList()) _standing.Remove(id);
            foreach (var p in _g.Plots) if (p.Owned && !p.Stored) { var s = StationOf(p, plots[p.Id]); if (_hold == null || _hold.S != s) s.Root.SetPositionAndRotation(plots[p.Id].Pos, plots[p.Id].Rot); }
            World.Things.Clear(); foreach (string k in _goods.Keys.Where(k => _g.FindGood(k) == null || _g.FindGood(k).Stored).ToList()) { UnityEngine.Object.Destroy(_goods[k]); _goods.Remove(k); }
            foreach (var g in _g.OwnGoods)
            {
                if (g.Stored) continue; var info = Goods.Find(g.Good); if (info == null) continue; if (!_goods.TryGetValue(g.Key, out var m)) _goods[g.Key] = m = PlaceModels.Good(info, _own); m.transform.SetPositionAndRotation(Pos(g.X, g.Z), Rot(g.Yaw));
                if (!info.OnWall) World.Things.Add(new World.Thing { Id = g.Key, Pos = Pos(g.X, g.Z), Rot = Rot(g.Yaw), Half = new Vector2((float)info.Width, (float)info.Depth) / 2 });
            }
            Crates(); PlaceLamps.Set(all.Where(p => !p.extra && (_g.Plot(p.id) is PlotState q && (q.Owned ? !q.Stored : !_g.SecondVersion && !q.Free))), _own); _plotsKnown = PlotsNow(); _goodsKnown = _g.OwnGoods.Count; _syncing = false; Refill();
        }
        /// <summary>The rules say nothing when a game is sold, so its owner is counted.</summary>
        private int PlotsNow() { int n = _g.Plots.Count; foreach (var p in _g.Plots) if (p.Owned) n += 1000; return n; }
        private bool Stands(string id) => _g.Plot(id) is PlotState p && p.Owned && !p.Stored;

        private static int Machines => Casino.Core.Slots.SlotCatalog.All.Count;
        /// <summary>The model for a game: its own, a spare one, or a new one.</summary>
        private Station StationOf(PlotState p, Plot w)
        {
            if (p.Kind == GameKind.Slot && _standing.TryGetValue(p.Id, out var old) && old.Plot.variant % Machines != p.Variant % Machines) { _standing.Remove(p.Id); Park(old); } if (!_standing.TryGetValue(p.Id, out var s)) _standing[p.Id] = s = GameRoot.Stations.FirstOrDefault(x => x.Plot == w && !_standing.ContainsValue(x) && (_hold == null || _hold.S != x)) ?? Spare(KindName(p.Kind), p.Variant) ?? Make(w); foreach (var t in GameRoot.Stations) if (t != s && t.Plot.id == w.id) Park(t); if (s.Plot != w) { World.Lend(s.Plot, w); s.Plot = w; } return s;
        }
        /// <summary>A model without a place. (The rules use the number of a sold game again, two models must never answer to one name.)</summary>
        private static void Park(Station s) { var p = new Plot { id = "spare", kind = s.Plot.kind, variant = s.Plot.variant, Pos = s.Plot.Pos, Rot = s.Plot.Rot }; World.Lend(s.Plot, p); s.Plot = p; s.Root.gameObject.SetActive(false); }
        private Station Spare(string kind, int variant) => GameRoot.Stations.FirstOrDefault(s => IsSpare(s, kind, variant));
        private bool IsSpare(Station s, string kind, int variant)
        {
            bool Same(int a) => kind == "slot" ? a % Casino.Core.Slots.SlotCatalog.All.Count == variant % Casino.Core.Slots.SlotCatalog.All.Count : kind != "blackjack" || a % 3 == variant % 3;
            return s.Plot.kind == kind && s != _hold?.S && !_standing.ContainsValue(s) && Same(s.Plot.variant) && (_made.Contains(s) || s.Plot.extra || _g.SecondVersion && !(_g.Plot(s.Plot.id) is PlotState q && q.Owned));
        }
        private static Queue<string> _soon; private static ResourceRequest _coming; private static string _comingName; private static readonly List<UnityEngine.Object> _kept = new List<UnityEngine.Object>();
        /// <summary>The shop's models and wallpapers come from the disk in the background, one after the other, so that the first sofa does not stop the picture.</summary>
        private void Soon()
        {
            if (_coming != null) { if (!_coming.isDone) return; if (_comingName.StartsWith("good_")) Kit.Known(_comingName, _coming.asset as GameObject); else if (_coming.asset != null) _kept.Add(_coming.asset); _coming = null; return; }
            if (_soon == null) { _soon = new Queue<string>(); var goods = Goods.All.OrderBy(g => g.Level).ToList(); foreach (var g in goods) if (!g.IsSurface) _soon.Enqueue("good_" + g.Id); foreach (var g in goods) if (g.IsSurface && g.Kind != GoodKind.Neon) foreach (string part in new[] { "", "_n", "_r" }) _soon.Enqueue("paint_" + g.Id + part); }
            if (_soon.Count == 0) return; _comingName = _soon.Dequeue(); _coming = _comingName.StartsWith("good_") ? Resources.LoadAsync<GameObject>("models/" + _comingName) : Resources.LoadAsync<Texture2D>("textures/" + _comingName);
        }
        private int _aheadDay;
        /// <summary>To build a model takes a tenth of a second: one more of every machine and two more of every table the house has are made ahead, while it loads and behind the day report. true = made one.</summary>
        private bool Ahead()
        {
            if (!_g.SecondVersion) return false; foreach (var p in _g.Plots) if (p.Owned && GameRoot.Stations.Count(s => IsSpare(s, KindName(p.Kind), p.Variant)) < (p.Kind == GameKind.Slot ? 1 : 2)) { Make(new Plot { id = "spare", kind = KindName(p.Kind), variant = p.Variant, Pos = BackDoor, Rot = Quaternion.identity }); return true; } return false;
        }
        internal static bool MakeTold; // only for the measurement in PlaceFirst
        private static Station Make(Plot w)
        {
            _types ??= typeof(GameRoot).Assembly.GetTypes().Select(t => (t, a: t.GetCustomAttribute<GameAttribute>())).Where(x => x.a != null).ToDictionary(x => x.a.Kind, x => (x.t, x.a.Title));
            var (type, title) = _types[w.kind]; var s = (Station)Activator.CreateInstance(type); s.Plot = w; s.Title = title; s.Root = new GameObject(w.id).transform; s.Root.SetPositionAndRotation(w.Pos, w.Rot); var tm = System.Diagnostics.Stopwatch.StartNew(); s.Build(); double tb = tm.Elapsed.TotalMilliseconds; Crowd.PullIn(s); if (MakeTold) Debug.Log($"PEEK MAKE {w.kind} {w.variant} {w.id}: build {tb:0.0} ms, all {tm.Elapsed.TotalMilliseconds:0.0}"); s.Root.gameObject.SetActive(false); GameRoot.Stations.Add(s); _made.Add(s); return s;
        }
        /// <summary>Crates at the back door, two on each other. What somebody carries is not there.</summary>
        private void Crates()
        {
            int n = 0; float under = 0; var want = new HashSet<string>(); void One(string id, string name) { if (_hold != null && _hold.Id == id) return; want.Add(id); if (!_crates.TryGetValue(id, out var c)) _crates[id] = c = PlaceModels.Crate(_own, name, Big(id)); int i = n++; if (i % 2 == 0) under = Big(id) ? .71f : .43f; c.transform.SetPositionAndRotation(new Vector3((i / 2 % 2 == 0 ? 22.9f : 21.7f) - i / 4 * .98f, i % 2 * under, i / 2 % 2 == 0 ? 12.45f : 13.5f /* a plant of the building stands at the back */), Quaternion.Euler(0, 90 + i * 37 % 15 - 7, 0)); }
            foreach (var p in _g.Plots) if (p.Owned && p.Stored && _g.HasArrived(p) && n < 60) One(p.Id, NameOf(p.Id)); foreach (var g in _g.OwnGoods) if (g.Stored && _g.HasArrived(g) && n < 60 && Big(g.Key)) One(g.Key, NameOf(g.Key)); foreach (var g in _g.OwnGoods) if (g.Stored && _g.HasArrived(g) && n < 60 && !Big(g.Key)) One(g.Key, NameOf(g.Key));
            foreach (string k in _crates.Keys.Where(k => !want.Contains(k)).ToList()) { UnityEngine.Object.Destroy(_crates[k]); _crates.Remove(k); }
        }
        private bool Big(string id) => _g.Plot(id) != null || _g.FindGood(id) is PlacedGood g && Goods.Find(g.Good) is GoodInfo i && i.Width * i.Depth > .5;
        private string NameOf(string id) => _g.Plot(id) is PlotState p ? p.Kind == GameKind.Slot ? Casino.Core.Slots.SlotCatalog.All[p.Variant % Casino.Core.Slots.SlotCatalog.All.Count].Name : Catalog.Game(p.Kind).Name : _g.FindGood(id) is PlacedGood g ? Goods.Find(g.Good)?.Name ?? g.Good : id;

        /// <summary>People who walk, wait at the moved game or stand where something is now look for a new way.</summary>
        private readonly Queue<int> _lost = new Queue<int>(); /* two of them in each picture, a way costs time */
        private void Reroute(string id) { foreach (var f in _figs) { var q = _g.FindGuest(f.Key); if (q == null) continue; if (f.Value.P.Walking || q.TargetPlotId == id || World.Inside(f.Value.P.T.position) && f.Value.P.Pose != Pose.Sit) _lost.Enqueue(f.Key); } foreach (var c in _crew) if (c.Walking) { var tag = (object[])c.Tag; c.Stop(); tag[1] = 0f; } }

        private float _lookT;
        /// <summary>Every frame after the camera.</summary>
        private void PlaceFrame(Ui ui, float dt)
        {
            if (!_placeOn) return; if (_g.SecondVersion) Soon(); PlaceLamps.Show(Stage.CeilingShown); if (_plotsKnown != PlotsNow() || _goodsKnown != _g.OwnGoods.Count) PlaceSync();
            if ((_lookT += dt) > .5f) { _lookT = 0; if (_g.Phase == GamePhase.Closed && _aheadDay != _g.Day + 1 && !Ahead()) _aheadDay = _g.Day + 1; int due = 0; foreach (var p in _g.Plots) if (p.Owned && p.Stored && _g.HasArrived(p)) due++; foreach (var g in _g.OwnGoods) if (g.Stored && _g.HasArrived(g)) due++; if (_hold != null && _hold.Id != null && _hold.Stored) due--; if (due != _crates.Count) Crates(); foreach (var p in _g.Plots) if (p.Owned && p.Stored && !_standing.ContainsKey(p.Id)) { StationOf(p, World.Plots.First(w => w.id == p.Id)).Root.gameObject.SetActive(false); break; } /* the model is ready before the crate is opened */ }
            for (int i = 0; i < 2 && _lost.Count > 0; i++) if (_figs.TryGetValue(_lost.Dequeue(), out var lost)) lost.Aim = "";
            Holding(ui, dt);
        }
    }

    /// <summary>The brass lamps over the tables. They are part of the building's ceiling; here they are cut out of it once, so that each can go with its table.</summary>
    internal static class PlaceLamps
    {
        private sealed class Part { public Material Mat; public Vector3[] V, N; public Vector2[] U, U2; public int[] T; }
        private static Dictionary<string, List<Part>> _parts; private static float _top = 6.7f; private static readonly Dictionary<(string, int), List<(Mesh, Material)>> _meshes = new Dictionary<(string, int), List<(Mesh, Material)>>();
        private sealed class Lamp { public GameObject Go; public int High; public string Kind; public Light Light; } private static readonly Dictionary<string, Lamp> _lamps = new Dictionary<string, Lamp>(); private static readonly Dictionary<string, Light> _lights = new Dictionary<string, Light>(); private static readonly Dictionary<Light, Vector3> _lightHome = new Dictionary<Light, Vector3>(); private static bool _shown = true; private static List<(MeshFilter f, Mesh was, Mesh cut)> _ceiling;
        private static bool Has(string kind) => kind == "blackjack" || kind == "ultimate" || kind == "roulette" || kind == "baccarat" || kind == "craps" || kind == "poker";

        /// <summary>A lamp for each of these plots, at its table; all others are gone.</summary>
        public static void Set(IEnumerable<Plot> plots, Transform root)
        {
            if (_parts == null) Cut(); foreach (var c in _ceiling) c.f.sharedMesh = c.cut; var left = new HashSet<string>(_lamps.Keys);
            foreach (var p in plots) if (Has(p.kind) && _parts.TryGetValue(p.kind, out var parts))
            {
                left.Remove(p.id); float room = World.ZoneAt(p.Pos)?.ceiling ?? 7; int high = Mathf.RoundToInt((room - (room > 6 ? .3f : .1f)) * 100); if (!_lamps.TryGetValue(p.id, out var l)) _lamps[p.id] = l = new Lamp();
                if (l.Go == null || l.High != high) { if (l.Go != null) UnityEngine.Object.Destroy(l.Go); l.High = high; l.Kind = p.kind; l.Go = new GameObject("lamp of " + p.id); l.Go.transform.SetParent(root, false); foreach (var (mesh, mat) in Meshes(p.kind, high)) { var g = new GameObject(mat.name); g.transform.SetParent(l.Go.transform, false); g.AddComponent<MeshFilter>().sharedMesh = mesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.renderingLayerMask = Stage.BakedLayer; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; } l.Go.SetActive(_shown); }
                l.Go.transform.SetPositionAndRotation(p.Pos, p.Rot); if (l.Light == null) { if (_lights.TryGetValue(p.id, out var own)) l.Light = own; else if (_lights.Count > 0) { l.Light = UnityEngine.Object.Instantiate(_lights.Values.First(), root); } } if (l.Light != null) { l.Light.enabled = true; l.Light.transform.position = p.Pos + Vector3.up * (p.kind == "poker" ? 2.195f : 2.365f); }
            }
            foreach (string id in left) { var l = _lamps[id]; UnityEngine.Object.Destroy(l.Go); if (l.Light != null) { if (_lightHome.ContainsKey(l.Light)) l.Light.enabled = false; else UnityEngine.Object.Destroy(l.Light.gameObject); } _lamps.Remove(id); } foreach (var l in _lights) if (!_lamps.ContainsKey(l.Key)) l.Value.enabled = false;
        }
        public static void Show(bool on) { if (_shown == on) return; _shown = on; foreach (var l in _lamps.Values) if (l.Go != null) l.Go.SetActive(on); }
        /// <summary>Back to the building's own ceiling.</summary>
        public static void Home() { if (_parts == null) return; foreach (var l in _lamps.Values) { if (l.Go != null) UnityEngine.Object.Destroy(l.Go); if (l.Light != null && !_lightHome.ContainsKey(l.Light)) UnityEngine.Object.Destroy(l.Light.gameObject); } _lamps.Clear(); foreach (var c in _ceiling) c.f.sharedMesh = c.was; foreach (var l in _lightHome) { l.Key.transform.position = l.Value; l.Key.enabled = true; } }

        /// <summary>Cords and rods end at the ceiling of the room the table stands in.</summary>
        private static List<(Mesh, Material)> Meshes(string kind, int high)
        {
            if (_meshes.TryGetValue((kind, high), out var list)) return list; _meshes[(kind, high)] = list = new List<(Mesh, Material)>(); float up = high / 100f - (kind == "poker" ? 3.7f : _top);
            foreach (var p in _parts[kind]) { var m = new Mesh { name = "lamp", vertices = Array.ConvertAll(p.V, v => v.y > 3 ? v + Vector3.up * up : v), normals = p.N, uv = p.U }; if (p.U2.Length > 0) m.uv2 = p.U2; m.triangles = p.T; m.RecalculateBounds(); list.Add((m, p.Mat)); } return list;
        }
        private static void Cut()
        {
            _parts = new Dictionary<string, List<Part>>(); _ceiling = new List<(MeshFilter, Mesh, Mesh)>(); var plots = World.Plots.Where(p => !p.extra && Has(p.kind)).ToArray(); var lights = GameObject.Find("Lights"); if (lights != null) foreach (var l in lights.GetComponentsInChildren<Light>()) foreach (var p in plots) { var d = l.transform.position - new Vector3(p.x, 0, -p.z); if (d.y > 2 && d.y < 2.5f && d.x * d.x + d.z * d.z < .1f) { _lights[p.id] = l; _lightHome[l] = l.transform.position; } }
            foreach (var f in Stage.Hall.GetComponentsInChildren<MeshFilter>(true))
            {
                string n = f.name; if (!n.StartsWith("ceil_main_") && !n.StartsWith("ceil_poker_") || !n.EndsWith("_brass") && !n.EndsWith("_lamp") && !n.EndsWith("_shade_green") && !n.EndsWith("_shade_in")) continue; var was = f.sharedMesh; if (was == null || !was.isReadable) continue;
                Matrix4x4 to = f.transform.localToWorldMatrix; var v = was.vertices; var nn = was.normals; var u = was.uv; var u2 = was.uv2; var cut = UnityEngine.Object.Instantiate(was); bool any = false; var mats = f.GetComponent<Renderer>().sharedMaterials; float most = n.StartsWith("ceil_poker") ? 3.72f : 6.72f; for (int i = 0; i < v.Length; i++) v[i] = to.MultiplyPoint3x4(v[i]);
                for (int sub = 0; sub < was.subMeshCount; sub++)
                {
                    var t = was.GetTriangles(sub); var keep = new List<int>(t.Length); var mine = new Dictionary<Plot, List<int>>(); for (int k = 0; k < t.Length; k += 3)
                    {
                        var c = (v[t[k]] + v[t[k + 1]] + v[t[k + 2]]) / 3; Plot hit = null; if (c.y > 2.1f && c.y < most) foreach (var p in plots) { var l = Quaternion.Inverse(Quaternion.Euler(0, -p.yaw, 0)) * (c - new Vector3(p.x, 0, -p.z)); if (Mathf.Abs(l.x) < 1.6f && Mathf.Abs(l.z) < .32f) { hit = p; break; } }
                        if (hit == null) { keep.Add(t[k]); keep.Add(t[k + 1]); keep.Add(t[k + 2]); } else { if (!mine.TryGetValue(hit, out var w)) mine[hit] = w = new List<int>(); w.Add(t[k]); w.Add(t[k + 1]); w.Add(t[k + 2]); any = true; }
                    }
                    cut.SetTriangles(keep, sub); foreach (var pair in mine)
                    {
                        var p = pair.Key; if (plots.First(x => x.kind == p.kind) != p) continue; var at = new Vector3(p.x, 0, -p.z); var turn = Quaternion.Inverse(Quaternion.Euler(0, -p.yaw, 0)); var ids = pair.Value.Distinct().ToList(); var back = new Dictionary<int, int>(); for (int i = 0; i < ids.Count; i++) back[ids[i]] = i;
                        if (!_parts.TryGetValue(p.kind, out var list)) _parts[p.kind] = list = new List<Part>(); list.Add(new Part { Mat = mats[sub], V = ids.Select(i => turn * (v[i] - at)).ToArray(), N = ids.Select(i => turn * to.MultiplyVector(nn[i])).ToArray(), U = ids.Select(i => u[i]).ToArray(), U2 = u2.Length > 0 ? ids.Select(i => u2[i]).ToArray() : new Vector2[0], T = pair.Value.Select(i => back[i]).ToArray() });
                    }
                }
                if (any) _ceiling.Add((f, was, cut)); else UnityEngine.Object.Destroy(cut);
            }
            if (GameRoot.Testing) Debug.Log("SOAK PLACE lamps cut: " + string.Join(", ", _parts.Select(p => p.Key + " " + p.Value.Sum(x => x.T.Length / 3))) + ", lights " + _lights.Count);
        }
    }
}
