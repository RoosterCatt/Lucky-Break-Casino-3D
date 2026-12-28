using System.Globalization;
using System.Linq;
using UnityEngine;

namespace Lbc
{
    /// <summary>Only for pictures and tests: mode:GuestMode:at-x,z,yaw   drink-plot   refuse-plot (offer, then a click on No)   broke-plot   poor-plot   mouse-x,y (mouse-off)   count-plot (people who walk between the eye and the table, until count-end)   cross-plot (the same, and six guests are sent across there again and again)</summary>
    internal sealed class GuestShots : MonoBehaviour
    {
        private static GuestShots _run; private string _click; private int _in, _frames, _near, _worst, _now, _touch, _touching; private Station _table; private System.Collections.Generic.List<Crowd.Member> _cross; private int _trips;
        public static bool Show(GuestMode m, string what)
        {
            int cut = what.IndexOf('-'); if (cut < 0) return false; string kind = what.Substring(0, cut), rest = what.Substring(cut + 1);
            if (kind == "at") { var n = rest.Split(',').Select(q => float.Parse(q, CultureInfo.InvariantCulture)).ToArray(); GuestMob.Demo("floor"); m.PutAt(new Vector3(n[0], 0, n[1]), n[2]); return true; }
            if (kind == "count" || kind == "cross") { if (_run?._table != null) Debug.Log($"SOAK VIEW {_run._table.Plot.id}: {_run._frames} pictures, somebody walks between eye and table in {_run._near}, most at once {_run._worst}, within half a metre of the table in {_run._touch}" + (_run._cross == null ? "" : $", {_run._trips} ways across")); if (_run?._cross != null) foreach (var g in _run._cross) Crowd.Release(g, true); Run()._table = null; if (rest != "end") { _run._table = GameRoot.Stations.First(q => q.Plot.id == rest); _run._frames = _run._near = _run._worst = _run._trips = _run._touch = 0; } _run._cross = null; if (kind == "cross") { _run._cross = Crowd.Everybody.Where(g => Crowd.JobOf(g) == "guest" && !g.Held && !g.P.Moving && !Crowd.Sits(g)).Take(6).ToList(); foreach (var g in _run._cross) Crowd.Keep(g); } return true; }
            if (kind == "mouse") { Ui.Robot = rest != "off"; if (Ui.Robot) { var n = rest.Split(','); Ui.RobotMouse = new Vector2(int.Parse(n[0]), int.Parse(n[1])); } return true; }
            if (kind != "drink" && kind != "refuse" && kind != "broke" && kind != "poor") return false;
            var s = GameRoot.Stations.First(q => q.Plot.id == rest); bool drink = kind == "drink" || kind == "refuse"; if (drink) GuestMob.Demo("floor"); m.SitAt(s); s.Demo(drink ? 1 : 0); if (drink) GuestMob.TestDrink();
            if (kind == "refuse") { Run()._click = "No, thank you"; _run._in = 10; }
            if (kind == "poor") { s.Leave(); s.Sit(); Session.Wallet.ApplyRound(Session.Balance, 0); }
            if (kind == "broke") { s.Leave(); s.Sit(); decimal all = Session.Balance; Session.Wallet.ApplyRound(all, 0); Hud.Result(all, 0, false); Hud.Toast("Place a bet first"); } return true;
        }
        private static GuestShots Run() { if (_run == null) _run = new GameObject("GuestShots").AddComponent<GuestShots>(); return _run; }
        private void Update()
        {
            if (_click != null && --_in <= 0)
            {
                if (_in == 0) { Ui.Robot = true; return; } if (_in == -2) { var b = GameRoot.Ui.Seen.FirstOrDefault(x => x.label == _click); if (b.label == null) Debug.LogError("SOAK no button " + _click); Ui.RobotMouse = b.at; Ui.RobotClick = true; }
                if (_in == -3) { Ui.RobotClick = Ui.Robot = false; _click = null; }
            }
            if (_table == null || !_table.Seated) return; _frames++; var cam = Stage.Cam; float far = Vector3.Distance(cam.transform.position, _table.Root.position) + .2f; _now = _touching = 0;
            if (_cross != null) for (int i = 0; i < _cross.Count; i++) { var g = _cross[i]; if (g.P.Moving || g.P.Go == null || (_frames + i * 7) % 20 != 0) continue; var eye = _table.Views[0].eye; float side = _table.Root.InverseTransformPoint(g.P.T.position).x > 0 ? -1 : 1; for (int k = 0; k < 20; k++) { var to = _table.Root.TransformPoint(new Vector3(side * (2.4f + k * .15f), 0, eye.z * (.3f + i * .2f))); to.y = 0; if (!World.Free(to)) continue; if (_trips < _cross.Count) { g.P.T.position = to; _trips++; } else if (Crowd.Send(g, to, null)) _trips++; break; } }
            foreach (var p in Person.All) { if (p.Go == null || !p.Go.activeSelf || !p.Walking) continue; for (float up = .3f; up < 1.8f; up += .3f) { var v = cam.WorldToViewportPoint(p.T.position + Vector3.up * up); if (v.z > 0 && v.z < far && v.x > 0 && v.x < 1 && v.y > 0 && v.y < 1) { _now++; var l = _table.Root.InverseTransformPoint(p.T.position); var f = World.Footprint(_table.Plot.kind) / 2; if (new Vector2(Mathf.Max(0, Mathf.Abs(l.x) - f.x), Mathf.Max(0, Mathf.Abs(l.z) - f.y)).magnitude < .5f) _touching++; break; } } }
            if (_now > 0) _near++; if (_touching > 0) _touch++; _worst = Mathf.Max(_worst, _now);
        }
    }
}
