using System;
using System.Collections.Generic;
using System.Linq;
using Casino.Manager;
using UnityEngine;

namespace Lbc
{
    /// <summary>Wallpaper, floor, ceiling and neon of each room. The building's models are divided once into rooms and walls; painting changes one material there.
    /// A picture "textures/paint_&lt;id&gt;" is used when there is one, until then a present picture in the right colour (table Look below).</summary>
    public sealed partial class OwnerMode
    {
        private string _paint; private Wall _paintWall = Wall.All; private int _paintShelf; private float _paintAt; private static readonly string[] PaintShelves = { "Walls", "Floor", "Ceiling", "Neon" };
        /// <summary>Opens the page of a room: the phone's Shop may call it.</summary>
        public void PlacePaint(string area) { HoldEnd(); _pick = null; _pickGuest = 0; _paint = area; }

        private void PaintPage(Ui ui)
        {
            if (_g.RoomOf(_paint) is not RoomInfo room || World.Zones.All(z => z.id != _paint)) { _paint = null; return; } float w = 450, h = 640, x = ui.W - w - 20, y = 112; ui.Panel(x, y, w, h); if (!CardHead(ui, x, y, w, room.Name, "Style " + room.Style + " of 100")) return; float yy = y + 88; ui.Bar(x + 22, yy, w - 44, 12, room.Style / 100f, room.Style > 60 ? Pal.Win : Pal.Gold); yy += 22; ui.Text(room.Hint, x + 22, yy, 18, Pal.Dim); yy += 34;
            float tw = (w - 44) / 4; for (int i = 0; i < 4; i++) if (ui.Button(x + 22 + i * tw, yy, tw - 6, 38, PaintShelves[i], true, Act.None, _paintShelf == i)) { _paintShelf = i; _paintAt = 0; } yy += 46; if (_paintShelf == 0) { var names = new[] { "All", "North", "East", "South", "West" }; float ww = (w - 44) / 5; for (int i = 0; i < 5; i++) if (ui.Button(x + 22 + i * ww, yy, ww - 6, 34, names[i], true, Act.None, (int)_paintWall == i)) _paintWall = (Wall)i; } yy += 42;
            var kind = GoodKind.Wallpaper + _paintShelf; var items = Goods.All.Where(g => g.Kind == kind).ToList(); var wall = _paintShelf == 0 ? _paintWall : Wall.All; const int fit = 6; int first = Mathf.Clamp((int)_paintAt, 0, Mathf.Max(0, items.Count - fit)); for (int k = 0; k < fit && first + k < items.Count; k++, yy += 54)
            { var g = items[first + k]; var may = _g.CanPaint(_paint, g.Id, wall); var (tex, c, _) = LookOfGood(g); ui.Round(x + 22, yy, 48, 48, 8, Color.white); if (tex != null) ui.Texture(tex, x + 24, yy + 2, 44, 44, c); else ui.Round(x + 24, yy + 2, 44, 44, 7, c); if (ui.Button(x + 80, yy, w - 102, 48, g.Name, may.Ok, Act.None, false, may.Ok ? Session.Money(_g.PaintPrice(_paint, g.Id, wall)) + "   " + g.Taste : may.Message)) Tell(_g.Paint(_paint, g.Id, wall)); }
            float by = y + h - 56; if (items.Count > fit) { if (ui.Button(x + 22, by, 90, 42, "<", first > 0)) _paintAt = Mathf.Max(0, first - fit); if (ui.Button(x + w - 112, by, 90, 42, ">", first + fit < items.Count)) _paintAt = first + fit; }
        }

        // ---- how the goods look: picture that is there now, colour, size of the pattern

        private static readonly Dictionary<string, (string tex, string colour)> Looks = new Dictionary<string, (string, string)>
        {
            ["wall-cream"] = ("~hall_damask", "#F2E2BC"), ["wall-damask"] = ("hall_damask", "#FFFFFF"), ["wall-leaves"] = ("hall_damask_green", "#C8FFB0"), ["wall-night"] = ("~hall_damask", "#2C3E86"), ["wall-diamond"] = ("~hall_tuft", "#D8A63C"), ["wall-steel"] = (null, "#A8B0B8"), ["wall-brick"] = ("mob_brick", "#FFFFFF"), ["wall-palms"] = ("~hall_damask", "#3E9C94"), ["wall-silk"] = ("hall_damask_green", "#FFFFFF"), ["wall-circuit"] = ("~hall_deck", "#2E7C9C"), ["wall-show"] = ("mob_curtain", "#FFFFFF"), ["wall-leather"] = ("hall_tuft", "#8A5038"),
            ["floor-red"] = ("hall_carpet_a", "#FFFFFF"), ["floor-oak"] = ("hall_wood_floor", "#FFFFFF"), ["floor-stars"] = ("hall_carpet_b", "#FFFFFF"), ["floor-black"] = ("mob_check", "#FFFFFF"), ["floor-marble"] = ("hall_marble_cream", "#FFFFFF"), ["floor-glass"] = ("hall_deck", "#90D8FF"), ["floor-jade"] = ("~hall_marble_cream", "#5FAE8A"), ["floor-royal"] = ("hall_carpet_c", "#FFFFFF"),
            ["ceiling-stucco"] = (null, "#EDE6DA"), ["ceiling-mirror"] = (null, "#C8D2DC"), ["ceiling-stars"] = ("mob_stars", "#FFFFFF"), ["ceiling-glass"] = ("~hall_damask", "#E8B860"),
            ["neon-red"] = (null, "#FF2A2A"), ["neon-blue"] = (null, "#2A7CFF"), ["neon-gold"] = (null, "#FFB62A"), ["neon-violet"] = (null, "#A040FF"), ["neon-green"] = (null, "#30FF70"), ["neon-white"] = (null, "#F4F6FF")
        };
        private static (Texture2D tex, Color c, bool own) LookOfGood(GoodInfo g) { var own = Resources.Load<Texture2D>("textures/paint_" + g.Id); if (own != null) return (own, Color.white, true); Looks.TryGetValue(g.Id, out var l); return (l.tex == null ? null : l.tex[0] == '~' ? Grey(l.tex.Substring(1)) : Resources.Load<Texture2D>("textures/" + l.tex), Pal.Hex(l.colour ?? "#FFFFFF"), false); }
        private static readonly Dictionary<string, Texture2D> _grey = new Dictionary<string, Texture2D>();
        /// <summary>The pattern of a picture without its colour, so that it can take any other.</summary>
        internal static Texture2D Grey(string name)
        {
            if (_grey.TryGetValue(name, out var t) && t != null) return t; var from = Resources.Load<Texture2D>("textures/" + name); if (from == null) return null; var rt = RenderTexture.GetTemporary(512, 512, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); var was = RenderTexture.active; Graphics.Blit(from, rt); RenderTexture.active = rt; t = new Texture2D(512, 512, TextureFormat.RGBA32, true) { name = "grey " + name, wrapMode = TextureWrapMode.Repeat, anisoLevel = 8 }; t.ReadPixels(new Rect(0, 0, 512, 512), 0, 0, false); RenderTexture.active = was; RenderTexture.ReleaseTemporary(rt);
            var px = t.GetPixels32(); float sum = 0; var l = new float[px.Length]; for (int i = 0; i < px.Length; i++) sum += l[i] = Mathf.Max(px[i].r, Mathf.Max(px[i].g, px[i].b)); float k = 200 / Mathf.Max(1, sum / px.Length); for (int i = 0; i < px.Length; i++) { byte b = (byte)Mathf.Min(255, l[i] * k); px[i] = new Color32(b, b, b, 255); } t.SetPixels32(px); t.Apply(true, true); return _grey[name] = t;
        }

        // ---- the building in pieces: one submesh for each room and wall

        private sealed class Piece { public Renderer R; public int Slot; public string Area; public GoodKind Kind; public Wall Wall; public Material Was; }
        private static List<Piece> _pieces; private static List<(MeshFilter f, Mesh was, Material[] mats, Mesh cut, Material[] cutMats)> _split; private static readonly Dictionary<(Material, string), Material> _papers = new Dictionary<(Material, string), Material>(); private bool _painted;

        private Func<GoodKind, string> _testLook; // pictures of patterns the test house could not buy yet
        private void LookAll()
        {
            if (_g.SecondVersion && _pieces == null) Split(); /* while the house is loading */ if (_g.Looks.Count == 0 && !_painted && _testLook == null) return; if (_pieces == null) Split(); if (!_painted) foreach (var s in _split) { s.f.sharedMesh = s.cut; s.f.GetComponent<Renderer>().sharedMaterials = s.cutMats; } _painted = true;
            foreach (var byR in _pieces.GroupBy(p => p.R)) { var ms = byR.Key.sharedMaterials; foreach (var p in byR) { var l = _g.LookOf(p.Area); string good = l == null ? "" : p.Kind switch { GoodKind.Floor => l.Floor, GoodKind.Ceiling => l.Ceiling, GoodKind.Neon => l.Neon, _ => p.Wall switch { Wall.North => l.North, Wall.East => l.East, Wall.South => l.South, _ => l.West } }; if (_testLook != null) good = _testLook(p.Kind) ?? good; ms[p.Slot] = good == "" ? p.Was : Paper(p.Was, good); } byR.Key.sharedMaterials = ms; } Stage.RefreshProbes();
        }
        private void LookBackToBuilt() { if (!_painted) return; _painted = false; foreach (var s in _split) { s.f.sharedMesh = s.was; s.f.GetComponent<Renderer>().sharedMaterials = s.mats; } Stage.RefreshProbes(); }
        /// <summary>Own pictures: metres for one picture, rough, metal, floor mirror, glow. The same metres stand in tools/blender/goods_tex.py.</summary>
        private static readonly Dictionary<string, (float size, float rough, float metal, float mirror, float glow)> Paints = new Dictionary<string, (float, float, float, float, float)>
        {
            ["wall-cream"] = (1.2f, .7f, 0, 0, 0), ["wall-damask"] = (2, .7f, 0, 0, 0), ["wall-leaves"] = (2.6f, .75f, 0, 0, 0), ["wall-night"] = (2.4f, .6f, 0, 0, 0), ["wall-diamond"] = (1.2f, .42f, .25f, 0, 0), ["wall-steel"] = (2.4f, .36f, .75f, 0, 0), ["wall-brick"] = (2.4f, .9f, 0, 0, 0), ["wall-palms"] = (2.6f, .75f, 0, 0, 0), ["wall-silk"] = (1.6f, .5f, 0, 0, 0), ["wall-circuit"] = (2.4f, .4f, 0, 0, 1), ["wall-show"] = (2, .85f, 0, 0, 0), ["wall-leather"] = (1.2f, .4f, 0, 0, 0),
            ["floor-red"] = (3, .95f, 0, 0, 0), ["floor-oak"] = (2.4f, .36f, 0, .12f, 0), ["floor-stars"] = (3, .95f, 0, 0, 0), ["floor-black"] = (3.2f, .14f, 0, .35f, 0), ["floor-marble"] = (4, .14f, 0, .35f, 0), ["floor-glass"] = (2.4f, .16f, 0, .3f, .45f), ["floor-jade"] = (3, .15f, 0, .35f, 0), ["floor-royal"] = (3, .95f, 0, 0, 0)
        };
        /// <summary>Metres of one picture on the built surface (MATS in hall_scene.py).</summary>
        private static float TileOf(string n) => n.Contains("damask") ? 1.3f : n.Contains("carpet") || n.Contains("floor_wood") ? 3 : n.Contains("floor_deck") || n.Contains("metal") ? 2 : n.Contains("marble") || n.Contains("stone") ? 4 : 1;
        private static Material Paper(Material was, string good)
        {
            if (_papers.TryGetValue((was, good), out var m)) return m; var g = Goods.Find(good); var (tex, c, _) = LookOfGood(g); m = new Material(was) { name = "paint " + good }; if (g.Kind == GoodKind.Neon) { float peak = Mathf.Max(1, was.GetColor("_Emission").maxColorComponent); m.SetColor("_Emission", c.linear * peak); m.SetColor("_BaseColor", c * .5f); return _papers[(was, good)] = m; }
            if (Resources.Load<Texture2D>("textures/paint_" + good) is Texture2D own && Paints.TryGetValue(good, out var p))
            {
                var bump = Resources.Load<Texture2D>("textures/paint_" + good + "_n") ?? (p.rough > .9f && g.Kind == GoodKind.Floor ? Resources.Load<Texture2D>("textures/hall_pile_n") : null); var dull = Resources.Load<Texture2D>("textures/paint_" + good + "_r"); m.SetTexture("_BaseMap", own); m.SetColor("_BaseColor", Color.white); m.SetFloat("_UvScale", was.GetFloat("_UvScale") * TileOf(was.name) / p.size); m.SetFloat("_HasNormal", bump != null ? 1 : 0); if (bump != null) m.SetTexture("_NormalMap", bump); m.SetFloat("_NormalStrength", 1); m.SetFloat("_HasRough", dull != null ? 1 : 0); if (dull != null) m.SetTexture("_RoughMap", dull);
                m.SetFloat("_Roughness", p.rough); m.SetFloat("_Metallic", p.metal); if (g.Kind == GoodKind.Floor) m.SetFloat("_Reflect", p.mirror); if (p.glow > 0) { m.SetTexture("_EmissionMap", own); m.SetColor("_Emission", Color.white * p.glow); } return _papers[(was, good)] = m;
            }
            m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", c); m.SetFloat("_HasNormal", 0); m.SetFloat("_HasRough", 0); bool shiny = g.Id == "floor-marble" || g.Id == "floor-black" || g.Id == "floor-jade" || g.Id == "floor-glass" || g.Id == "ceiling-mirror" || g.Id == "wall-steel"; m.SetFloat("_Roughness", shiny ? .18f : .8f); m.SetFloat("_Metallic", g.Id == "wall-steel" || g.Id == "ceiling-mirror" ? .7f : 0); if (g.Kind == GoodKind.Floor) m.SetFloat("_Reflect", shiny ? .35f : 0); if (g.Id == "floor-glass" || g.Id == "ceiling-stars" || g.Id == "wall-circuit") { m.SetTexture("_EmissionMap", tex); m.SetColor("_Emission", c.linear * .35f); } return _papers[(was, good)] = m;
        }
        private static void Split()
        {
            _pieces = new List<Piece>(); _split = new List<(MeshFilter, Mesh, Material[], Mesh, Material[])>(); foreach (var f in Stage.Hall.GetComponentsInChildren<MeshFilter>(true))
            {
                var was = f.sharedMesh; var r = f.GetComponent<Renderer>(); if (was == null || r == null || !was.isReadable) continue; var mats = r.sharedMaterials; bool Any(string n) => n.Contains("damask") || n.Contains("carpet") || n.Contains("floor_") || n.Contains("plaster") || n.Contains("ceiling_dark") || n.Contains("neon") || n.Contains("marble") || n.Contains("stone") || n.Contains("metal"); if (!mats.Any(m => m != null && Any(m.name)) || f.name.Contains("brass_floor")) continue;
                Vector3[] v = null, nn = null; var lists = new List<List<int>>(); var newMats = new List<Material>(); var to = f.transform.localToWorldMatrix; bool any = false; for (int sub = 0; sub < was.subMeshCount; sub++)
                {
                    var mat = mats[Mathf.Min(sub, mats.Length - 1)]; var keep = new List<int>(); int slot = lists.Count; lists.Add(keep); newMats.Add(mat); var t = was.GetTriangles(sub); if (mat == null || !Any(mat.name)) { keep.AddRange(t); continue; } if (v == null) { v = was.vertices; nn = was.normals; for (int i = 0; i < v.Length; i++) { v[i] = to.MultiplyPoint3x4(v[i]); nn[i] = to.MultiplyVector(nn[i]); } }
                    var parts = new Dictionary<(string, GoodKind, Wall), int>(); string n = mat.name; for (int k = 0; k < t.Length; k += 3)
                    {
                        var c = (v[t[k]] + v[t[k + 1]] + v[t[k + 2]]) / 3; var d = nn[t[k]]; Zone z = null; foreach (var a in World.Zones) if (a.Area.Contains(new Vector2(c.x + d.x * .3f, c.z + d.z * .3f))) { z = a; break; } GoodKind? kind = null; Wall wall = Wall.All;
                        if (z != null) { if (n.Contains("neon")) kind = GoodKind.Neon; else if (d.y > .9f && c.y < .04f) kind = GoodKind.Floor; else if (d.y < -.9f && c.y > z.ceiling - .7f) kind = GoodKind.Ceiling; else if (Mathf.Abs(d.y) < .2f && c.y < z.ceiling + .1f && !n.Contains("marble") && (c.y > 3.3f && n.Contains("damask") /* the walls over the arches */ || World.Solids.Any(s => s.height > 5 && !s.id.StartsWith("column") && c.x > s.Area.xMin - .15f && c.x < s.Area.xMax + .15f && c.z > s.Area.yMin - .15f && c.z < s.Area.yMax + .15f))) { kind = GoodKind.Wallpaper; wall = Mathf.Abs(d.x) > Mathf.Abs(d.z) ? d.x < 0 ? Wall.East : Wall.West : d.z < 0 ? Wall.North : Wall.South; } }
                        var list = keep; if (kind.HasValue) { any = true; if (!parts.TryGetValue((z.id, kind.Value, wall), out int at)) { parts[(z.id, kind.Value, wall)] = at = lists.Count; lists.Add(new List<int>()); newMats.Add(mat); _pieces.Add(new Piece { R = r, Slot = at, Area = z.id, Kind = kind.Value, Wall = wall, Was = mat }); } list = lists[at]; } list.Add(t[k]); list.Add(t[k + 1]); list.Add(t[k + 2]);
                    }
                }
                if (!any) continue; var cut = UnityEngine.Object.Instantiate(was); cut.subMeshCount = lists.Count; for (int i = 0; i < lists.Count; i++) cut.SetTriangles(lists[i], i, false); cut.RecalculateBounds(); _split.Add((f, was, mats, cut, newMats.ToArray()));
            }
            if (GameRoot.Testing) Debug.Log("SOAK PLACE rooms: " + string.Join("; ", World.Zones.Select(z => z.id + " " + string.Join(",", _pieces.Where(p => p.Area == z.id).Select(p => p.Kind == GoodKind.Wallpaper ? p.Wall.ToString() : p.Kind.ToString()).Distinct()))));
        }
    }
}
