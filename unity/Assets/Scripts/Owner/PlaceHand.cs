using System;
using System.Collections.Generic;
using System.Linq;
using Casino.Manager;
using UnityEngine;

namespace Lbc
{
    /// <summary>A thing in the owner's hands: carried in its crate, or as a see-through copy that is green where it fits. The same for walking and from above.</summary>
    public sealed partial class OwnerMode
    {
        private sealed class Hold
        {
            /// <summary>null: from the catalogue of build mode, not bought yet.</summary>
            public string Id, Good; public GameKind Kind; public int Variant; public bool Wall, Big, Stored, Open; /* the station that serves as the see-through copy */ public Station S; public GameObject Copy, Crate, Cart; public Vector3 At, Asked; public float Yaw, AskedYaw = -999, Wait; public bool Fits, Aimed; public string Why = ""; public Vector2 Size;
            public readonly List<(Renderer r, Material[] was, bool on)> Coat = new List<(Renderer, Material[], bool)>(); public bool? Shown;
        }
        private Hold _hold; private Vector3? _aimTest; private static Material _fits, _not; private string _near; private int _nearGuest; private float _step;
        /// <summary>Set by the phone: true while it is in the player's hand.</summary>
        public Func<bool> PhoneUp = () => false;
        /// <summary>A thing in the hand, build mode or an open card: the phone stays in the pocket.</summary>
        public bool PlaceBusy => _hold != null || _build || PlaceCardOpen; private bool PlaceCardOpen => _walk && (_pick != null || _pickGuest != 0 || _paint != null);
        /// <summary>Something else has the mouse and the keys: the phone, a file, a question, the report.</summary>
        private bool PlaceStill => PhoneUp() || _footFile || _desk != Desk.None || _g.PendingDecision != null || _g.Phase == GamePhase.Closed || _g.Phase == GamePhase.Lost || _invite || FamilyCard || FamilyOver;
        /// <summary>The phone's side answers here (glue in PlacePhone.cs): the desk, the counter or a guest who owes is in front, E belongs to them.</summary>
        partial void PlaceTaken(ref bool taken); partial void PlaceGlue();
        private float PlaceSpeed => _hold == null || _hold.Open ? 1 : _hold.Big ? .72f : .88f;

        // ---- take and put back

        /// <summary>The crate goes into the hands or onto the trolley.</summary>
        private void Carry(string id) { HoldEnd(); _pick = null; _paint = null; _hold = New(id); _hold.Stored = true; _hold.Crate = PlaceModels.Crate(_own, NameOf(id), _hold.Big); if (_hold.Big) _hold.Cart = PlaceModels.Trolley(_own); Crates(); Sound.Play("chip_stack", null, .5f); }
        private Hold New(string id) { var h = new Hold { Id = id, Big = Big(id) }; if (_g.Plot(id) is PlotState p) { h.Kind = p.Kind; h.Variant = p.Variant; h.Yaw = p.Stored ? -Mathf.Round(_yaw / 90) * 90 : (float)p.Yaw; h.Size = SizeOf(p.Kind); } else { var g = _g.FindGood(id); var i = Goods.Find(g.Good); h.Good = g.Good; h.Wall = i.OnWall; h.Yaw = g.Stored ? -Mathf.Round(_yaw / 90) * 90 : (float)g.Yaw; h.Size = new Vector2((float)i.Width, (float)i.Depth); } return h; }
        private static Vector2 SizeOf(GameKind k) { var (w, d) = Goods.SizeOf(k); return new Vector2((float)w, (float)d); }
        /// <summary>Moves a thing that stands: its own model is the see-through copy until it is put down.</summary>
        private void MoveThing(string id) { HoldEnd(); CardClose(); _hold = New(id); OpenIt(); }
        private void FromShop(GameKind kind, int variant) { float yaw = _hold?.Yaw ?? 0; HoldEnd(); _hold = new Hold { Kind = kind, Variant = variant, Big = true, Yaw = yaw, Size = SizeOf(kind) }; OpenIt(); }
        private void FromShop(GoodInfo good) { float yaw = _hold?.Yaw ?? 0; HoldEnd(); _hold = new Hold { Good = good.Id, Wall = good.OnWall, Yaw = yaw, Size = new Vector2((float)good.Width, (float)good.Depth) }; OpenIt(); }

        /// <summary>From now on the see-through copy shows where it would stand.</summary>
        private void OpenIt()
        {
            var h = _hold; h.Open = true; if (h.Crate != null) h.Crate.SetActive(false); if (h.Cart != null) h.Cart.SetActive(false); if (_fits == null) { _fits = Kit.Clear(new Color(.25f, 1, .45f, .34f)); _not = Kit.Clear(new Color(1, .22f, .16f, .36f)); }
            if (h.Good == null) { h.S = h.Id != null ? StationOf(_g.Plot(h.Id), World.Plots.First(w => w.id == h.Id)) : Spare(KindName(h.Kind), h.Variant) ?? Make(new Plot { id = "new", kind = KindName(h.Kind), variant = h.Variant, Rot = Quaternion.identity }); h.S.Root.gameObject.SetActive(true); h.Copy = h.S.Root.gameObject; if (h.S.Dealer != null) h.S.Dealer.Go.SetActive(false); }
            else if (h.Id != null && _goods.TryGetValue(h.Id, out var m)) h.Copy = m; else h.Copy = PlaceModels.Good(Goods.Find(h.Good), _own);
            foreach (var r in h.Copy.GetComponentsInChildren<Renderer>()) h.Coat.Add((r, r.sharedMaterials, r.enabled)); foreach (var c in h.Coat) if (c.r.GetComponent<TMPro.TMP_Text>() != null) c.r.enabled = false; _ways.InHand = h.Id == null && h.Good == null ? KindName(h.Kind) : ""; h.Copy.SetActive(false);
        }
        private void Coat(bool fits) { var h = _hold; if (h.Shown == fits) return; h.Shown = fits; var m = fits ? _fits : _not; foreach (var c in h.Coat) if (c.r != null) c.r.sharedMaterials = Enumerable.Repeat(m, c.was.Length).ToArray(); }

        /// <summary>Whatever is in the hand goes back to where the rules have it.</summary>
        private void HoldEnd()
        {
            var h = _hold; if (h == null) return; _hold = null; foreach (var c in h.Coat) if (c.r != null) { c.r.sharedMaterials = c.was; c.r.enabled = c.on; } if (h.Crate != null) UnityEngine.Object.Destroy(h.Crate); if (h.Cart != null) UnityEngine.Object.Destroy(h.Cart);
            if (h.S != null) { string id = _standing.FirstOrDefault(p => p.Value == h.S).Key; if (h.S.Dealer != null) h.S.Dealer.Go.SetActive(true); if (id != null && Stands(id)) { var w = World.Plots.First(p => p.id == id); h.S.Root.SetPositionAndRotation(w.Pos, w.Rot); h.S.Root.gameObject.SetActive(true); } else h.S.Root.gameObject.SetActive(false); }
            else if (h.Copy != null) { if (h.Id != null && _goods.TryGetValue(h.Id, out var m) && m == h.Copy) { var g = _g?.FindGood(h.Id); h.Copy.SetActive(true); if (g != null) h.Copy.transform.SetPositionAndRotation(Pos(g.X, g.Z), Rot(g.Yaw)); } else UnityEngine.Object.Destroy(h.Copy); }
            if (_g != null && _placeOn) Crates();
        }

        // ---- every frame

        private void Holding(Ui ui, float dt)
        {
            var h = _hold; bool still = PauseMenu.IsOpen || PlaceStill; if (_walk && h == null && !still) { LookFor(ui); return; } _near = null; _nearGuest = 0; if (h == null) return; if (!_walk && !_build && h.Stored) { HoldEnd(); return; }
            if (!h.Open)
            {
                var flat = Quaternion.Euler(0, _yaw, 0); _step += dt * (Keys.Walk().sqrMagnitude > .01f ? 9 : 0); var bob = Vector3.up * Mathf.Sin(_step) * .012f; if (h.Big) { h.Cart.transform.SetPositionAndRotation(_pos + flat * Vector3.forward * 1.25f, flat); h.Crate.transform.SetPositionAndRotation(_pos + flat * Vector3.forward * 1.27f + Vector3.up * .172f + bob * .3f, flat); } else h.Crate.transform.SetPositionAndRotation(_pos + flat * new Vector3(0, .72f, .82f) + bob, flat);
                if (!still && (ui.Key(Act.Use) || _walk && ui.Clicked && !ui.Over)) { OpenIt(); Sound.Play("door", null, .5f); } else if (!still && Ui.RightClick) HoldEnd(); return;
            }
            if (still) return; bool free = Keys.Held(Act.Sprint); if (free ? Keys.Held(Act.PlaceTurn) : ui.Key(Act.PlaceTurn)) h.Yaw += free ? 90 * dt : 15; float wheel = _walk ? Input.mouseScrollDelta.y : 0; /* from above the wheel zooms */ if (Mathf.Abs(wheel) > .01f) h.Yaw += free ? wheel * 3 : Mathf.Sign(wheel) * 15; if (h.Yaw >= 360) h.Yaw -= 360; if (h.Yaw < 0) h.Yaw += 360;
            h.Aimed = Aim(ui, h); if (h.Copy.activeSelf != h.Aimed) h.Copy.SetActive(h.Aimed); if (!h.Aimed) { if (Ui.RightClick) PutBack(); return; }
            h.Wait -= dt; bool moved = (h.At - h.Asked).sqrMagnitude > .0004f || Mathf.Abs(h.Yaw - h.AskedYaw) > .5f; if (moved && h.Wait <= 0) Ask(h); h.Copy.transform.SetPositionAndRotation(h.At, Rot(h.Yaw)); Coat(h.Fits);
            if (ui.Clicked && !ui.Over || _walk && ui.Key(Act.Use)) PutDown(); else if (Ui.RightClick) PutBack();
        }
        private void Ask(Hold h) { h.Wait = .045f; h.Asked = h.At; h.AskedYaw = h.Yaw; var r = h.Id != null ? _g.CanPlace(h.Id, h.At.x, -h.At.z, h.Yaw) : h.Good != null ? _g.CanBuildGood(h.Good, h.At.x, -h.At.z, h.Yaw) : _g.CanBuildGame(h.Kind, h.At.x, -h.At.z, h.Yaw); h.Fits = r.Ok; h.Why = r.Message; }
        private void PutDown()
        {
            var h = _hold; Ask(h); if (!h.Fits) { Sound.Play("button_back", null, .6f); Hud.Toast(h.Why, Pal.Lose); return; } var at = h.At; CommandResult r;
            if (h.Id != null) { r = _g.Place(h.Id, at.x, -at.z, h.Yaw); if (r.Ok) { HoldEnd(); PlaceSync(); } }
            else { r = h.Good != null ? _g.BuildGood(h.Good, at.x, -at.z, h.Yaw) : _g.BuildGame(h.Kind, h.Variant, at.x, -at.z, h.Yaw); if (r.Ok) { float yaw = h.Yaw; HoldEnd(); PlaceSync(); /* the next one of the same kind follows the mouse at once */ if (h.Good != null) FromShop(Goods.Find(h.Good)); else FromShop(h.Kind, h.Variant); _hold.Yaw = yaw; } }
            Tell(r); _dirty = false; /* PlaceSync did it */ if (r.Ok) Sound.Play("door", at, .5f);
        }
        private void PutBack() { bool stored = _hold.Stored; string id = _hold.Id; HoldEnd(); Sound.Play("button_back", null, .5f); if (stored && _walk) Carry(id); else if (_build) _shopPick = null; }
        /// <summary>One step back with Escape: true when something was put away.</summary>
        private bool PlaceEscape() { if (_hold != null) { if (_hold.Open) PutBack(); else HoldEnd(); return true; } if (_paint != null) { _paint = null; return true; } if (_build) { _build = false; return true; } if (PlaceCardOpen) { CardClose(); return true; } return false; }
        private void CardClose() { _pick = null; _pickGuest = 0; _paint = null; }

        /// <summary>Where the copy would stand: under the view or the mouse, drawn to its neighbours.</summary>
        private bool Aim(Ui ui, Hold h)
        {
            var c = Stage.Cam.transform; var ray = _walk ? new Ray(c.position, c.forward) : GameRoot.MouseRay(ui); if (!_walk && ui.Over && h.Copy.activeSelf) return true; Vector3 at;
            if (h.Wall)
            {
                if (!_walk) { float k = (1.7f - ray.origin.y) / ray.direction.y; ray = new Ray(ray.origin + ray.direction * k, ray.direction); at = ray.origin; } else at = Vector3.zero; float best = _walk ? 6 : 1.6f; bool hit = false; Vector3 n = default; Vector3 found = default;
                foreach (var s in World.Solids) if (s.height > 2.7f) foreach (var d in Sides)
                {
                    float edge = d.x != 0 ? s.Area.center.x + d.x * s.Area.width / 2 : s.Area.center.y + d.z * s.Area.height / 2; Vector3 p; float far; if (_walk) { float run = d.x != 0 ? ray.direction.x : ray.direction.z, from = d.x != 0 ? ray.origin.x : ray.origin.z; if (run * (d.x + d.z) > -.01f) continue; far = (edge - from) / run; if (far < 0 || far > best) continue; p = ray.origin + ray.direction * far; } else { p = at; if (d.x != 0) p.x = edge; else p.z = edge; far = (p - at).magnitude; if (far > best) continue; }
                    float along = d.x != 0 ? p.z : p.x, lo = d.x != 0 ? s.Area.yMin : s.Area.xMin, hi = d.x != 0 ? s.Area.yMax : s.Area.xMax; if (hi - lo < h.Size.x || along < lo - .2f || along > hi + .2f) continue; along = Mathf.Clamp(along, lo + h.Size.x / 2, hi - h.Size.x / 2); if (d.x != 0) p.z = along; else p.x = along; p.y = 0; var q = p + d * (h.Size.y / 2 + .01f); if (World.ZoneAt(q) == null) continue; best = far; hit = true; n = d; found = q;
                }
                if (!hit) return false; h.At = found; h.Yaw = Mathf.Repeat(-Quaternion.LookRotation(-n).eulerAngles.y, 360); return true;
            }
            if (_walk) { var f = Quaternion.Euler(0, _yaw, 0) * Vector3.forward; float far = ray.direction.y < -.05f ? -ray.origin.y / ray.direction.y * new Vector2(ray.direction.x, ray.direction.z).magnitude : 6; float half = h.Size.magnitude / 2; at = _pos + f * Mathf.Clamp(far, half + .55f, half + 4); }
            else { if (_aimTest is Vector3 fix) ray = new Ray(fix + Vector3.up, Vector3.down); if (ray.direction.y > -.05f) return false; at = ray.origin - ray.direction * (ray.origin.y / ray.direction.y); }
            at.y = 0; if (!Keys.Held(Act.Crouch)) at = Snap(at, h); h.At = at; return true;
        }
        private static readonly Vector3[] Sides = { Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
        private Vector3 Snap(Vector3 at, Hold h)
        {
            at.x = Mathf.Round(at.x * 20) / 20; at.z = Mathf.Round(at.z * 20) / 20; float best = .4f; var found = at; void Near(string id, double x, double z, double yaw, Vector2 size)
            {
                if (id == h.Id) return; float turn = Mathf.Repeat(h.Yaw - (float)yaw + .01f, 90); if (turn > .1f) return; var p = Pos(x, z); if ((p - at).sqrMagnitude > 30) return; bool cross = Mathf.Abs(Mathf.DeltaAngle(h.Yaw, (float)yaw)) is var a && a > 45 && a < 135; var s = cross ? new Vector2(h.Size.y, h.Size.x) : h.Size; var rot = Rot(yaw); var l = Quaternion.Inverse(rot) * (at - p); float w = (size.x + s.x) / 2 + .02f, d = (size.y + s.y) / 2 + .02f;
                foreach (var t in new[] { new Vector3(w, 0, 0), new Vector3(-w, 0, 0), new Vector3(0, 0, d), new Vector3(0, 0, -d), new Vector3(l.x, 0, 0), new Vector3(0, 0, l.z) }) { float far = (t - l).magnitude; if (far < best * (t.x == l.x || t.z == l.z ? .5f : 1)) { best = far; found = p + rot * t; } }
            }
            foreach (var p in _g.Plots) if (p.Owned && !p.Stored) Near(p.Id, p.X, p.Z, p.Yaw, SizeOf(p.Kind)); foreach (var g in _g.OwnGoods) if (!g.Stored && Goods.Find(g.Good) is GoodInfo i && !i.OnWall) Near(g.Key, g.X, g.Z, g.Yaw, new Vector2((float)i.Width, (float)i.Depth)); return found;
        }

        // ---- on foot with empty hands: what stands in front

        private void LookFor(Ui ui)
        {
            _near = null; _nearGuest = 0; if (PlaceCardOpen) return; var o = Stage.Cam.transform.position; var f = Stage.Cam.transform.forward; float best = 99; void Try(string id, int guest, Vector3 mid, float wide, float reach) { var d = mid - o; float along = Vector3.Dot(d, f); if (along < .2f || along > reach + wide) return; float off = (d - f * along).magnitude - wide; if (off > .25f) return; float score = along + Mathf.Max(0, off) * 4; if (score < best) { best = score; _near = id; _nearGuest = guest; } }
            foreach (var c in _crates) Try(c.Key, 0, c.Value.transform.position + Vector3.up * .3f, .35f, 2.6f); foreach (var g in _goods) if (g.Value != null) { bool wall = Goods.Find(_g.FindGood(g.Key)?.Good ?? "")?.OnWall == true; Try(g.Key, 0, g.Value.transform.position + Vector3.up * (wall ? 1.7f : .5f), .4f, 2.4f); }
            foreach (var p in _g.Plots) if (p.Owned && !p.Stored) { var s = SizeOf(p.Kind); Try(p.Id, 0, Pos(p.X, p.Z) + Vector3.up * .95f, Mathf.Min(s.x, s.y) * .5f, 3); } foreach (var g in _figs) if (!_g.SecondVersion || _g.FindGuest(g.Key)?.Debt <= 0) Try(null, g.Key, g.Value.P.T.position + Vector3.up * (g.Value.P.Pose == Pose.Sit ? 1.05f : 1.4f), .16f, 2.4f);
            if (_near == null && _nearGuest == 0) return; bool taken = false; PlaceTaken(ref taken); foreach (var m in _men.Values) { var h = m.P.T.position + Vector3.up * (m.P.Pose == Pose.Sit ? 1.05f : 1.3f) - o; float far = Vector3.Dot(f, h); if (far > .3f && far < 3.6f && Vector3.Cross(f, h).magnitude < .55f) taken = true; } if (taken) { _near = null; _nearGuest = 0; return; } if (!ui.Key(Act.Use)) return; if (_nearGuest != 0) { _pickGuest = _nearGuest; _pick = null; } else if (_crates.ContainsKey(_near)) Carry(_near); else { _pick = _near; _pickGuest = 0; } Sound.Play("button", null, .5f);
        }

        /// <summary>The good under the mouse, from above.</summary>
        private string GoodUnder(Ray ray) { if (ray.direction.y > -.05f) return null; string best = null; float near = .45f; foreach (var g in _goods) if (g.Value != null) { var at = g.Value.transform.position; var i = Goods.Find(_g.FindGood(g.Key)?.Good ?? ""); if (i == null) continue; float y = i.OnWall ? 1.7f : .4f; var p = ray.origin + ray.direction * ((y - ray.origin.y) / ray.direction.y); p.y = 0; float far = (p - at).magnitude - (float)Math.Max(i.Width, i.Depth) / 2; if (far < near) { near = far; best = g.Key; } } return best; }

        // ---- what is on the screen

        private void PlaceScreen(Ui ui)
        {
            if (!_placeOn) return; if (_build && !_walk) BuildBar(ui); if (_paint != null) PaintPage(ui); if (_walk) { if (PlaceCardOpen) { if (_pick != null) ThingCard(ui); else if (_pickGuest != 0) PersonCard(ui); } else if (!PhoneUp()) ui.Circle(ui.W / 2, ui.H / 2, 3, new Color(1, .95f, .85f, .55f)); }
            string e = Keys.Name(Act.Use), turn = Keys.Name(Act.PlaceTurn); var h = _hold; if (h == null) { if (_walk && _near != null) ui.Prompt(e, _crates.ContainsKey(_near) ? Big(_near) ? "Take it on the trolley" : "Carry it" : "Look at it", NameOf(_near)); else if (_walk && _nearGuest != 0 && _g.FindGuest(_nearGuest) is Guest q) ui.Prompt(e, "Look closer", q.Name); return; }
            string name = h.Id != null ? NameOf(h.Id) : h.Good != null ? Goods.Find(h.Good).Name : Catalog.Game(h.Kind).Name; if (!h.Open) { Hint(ui, name, e + "  open it here     right click  put it back", Pal.Gold); return; } if (!h.Aimed) { Hint(ui, name, h.Wall ? "Look at a wall" : "Look at the floor", Pal.Gold); return; }
            Hint(ui, h.Fits ? name + ": fits" : h.Why, (_walk ? "Click  place     wheel or " + turn : "Click  place     " + turn) + "  turn     " + Keys.Name(Act.Sprint) + "  turn freely     " + Keys.Name(Act.Crouch) + "  no snapping     right click  back", h.Fits ? Pal.Win : Pal.Lose);
        }
        private static void Hint(Ui ui, string big, string small, Color c) { float w = Mathf.Max(Ui.Width(big, 30, Face.Bold), Ui.Width(small, 19)) + 56, y = ui.H - (ui.H < 1000 ? 210 : 236); ui.Round(ui.W / 2 - w / 2, y, w, 82, 14, Pal.Glass); ui.Center(big, ui.W / 2, y + 27, 30, c); ui.Center(small, ui.W / 2, y + 60, 19, Pal.Cream, Face.Text); }
    }
}
