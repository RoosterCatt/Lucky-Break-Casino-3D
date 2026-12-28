using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Lbc.Meet;
using UnityEngine;

namespace Lbc
{
    /// <summary>For test runs: -robot "meet:0" plays every encounter once on the real floor; -shots "a=meet:hover.look:1.5:0,2" makes pictures.</summary>
    internal static class EncounterTest
    {
        private static bool _guards; public static int Bad; private static Queue<int> _answers = new Queue<int>(); private static float _wait; private static string _id; private static bool _on; private static float _since;
        private static GuestMode G => (GuestMode)GameRoot.Mode;
        private static readonly Dictionary<string, string> Where = new Dictionary<string, string> { ["felt"] = "blackjack-1", ["table"] = "blackjack-1", ["stool"] = "slot-3" };
        /// <summary>Puts the player into a fitting place and starts the encounter.</summary>
        public static bool Stage(string id, string answers, string plot = null)
        {
            _guards = id.StartsWith("guards."); if (_guards) return GuardTest.Stage(id); var t = Encounters.Engine.Tales[id]; _id = id; _wait = 0; _since = 0; _answers = new Queue<int>((answers ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(int.Parse)); Encounters.Engine.Break(0); Encounters.Force(null); G.StandUp(); string spot = plot ?? (t.Seat ? t.When.SelectMany(w => w).Select(w => Where.TryGetValue(w, out var p) ? p : null).FirstOrDefault(p => p != null) : null); int who = 0;
            if (id == "staff.cage") { var c = World.Points.cage.Clerk; for (int i = 0; i < 36 && who == 0; i++) { var at = c + Quaternion.Euler(0, i * 10, 0) * Vector3.forward * 1.9f; if (!World.Free(at)) continue; G.PlaceAt(at, 0); who = -99; } who = 0; }
            else if (spot != null) G.SitAt(GameRoot.Stations.First(s => s.Plot.id == spot), 0);
            else
            { // beside somebody who fits: a slot player for the slot scenes, somebody standing for the others
                bool slot = id.StartsWith("hover") || id.StartsWith("stool"); string job = t.When.SelectMany(w => w).FirstOrDefault(w => w.StartsWith("p-") && w != "p-staff")?.Substring(2) ?? (id == "talk.staff" ? "guard" : "guest"); var l = Crowd.Everybody.Where(g => Crowd.JobOf(g) == job && !g.Held && !g.P.Moving && (slot ? g.There && g.Seat?.Kind == "slot" : !Crowd.Sits(g))).OrderBy(g => Mathf.Abs(g.P.T.position.x) + Mathf.Abs(g.P.T.position.z - 4)).ToList();
                foreach (var g in l) { var c = g.P.T; for (int i = 0; i < 9; i++) { var at = c.position + Quaternion.Euler(0, (slot ? c.eulerAngles.y + 180 : c.eulerAngles.y) + (i + 1) / 2 * 20 * (i % 2 == 0 ? 1 : -1), 0) * Vector3.forward * 1.35f; if (!World.Free(at)) continue; G.PlaceAt(at, Quaternion.LookRotation(c.position - at).eulerAngles.y); Encounters.Force(null); who = Encounters.IdOf(g.P); break; } if (who != 0) break; }
            }
            if (who == 0 && id.StartsWith("bump")) return false; /* nobody stands anywhere just now: without this the scene would begin with somebody far away */ _on = Encounters.Force(id, who); return _on;
        }
        /// <summary>Looks at the speaker and answers.</summary>
        public static void Frame(float dt)
        {
            if (_guards) { GuardTest.Frame(dt); return; } _since += dt; var p = Encounters.Speaker; if (p != null && p.Go != null && G.At == null) G.LookAt(p.HeadAt + Vector3.down * .22f); if ((_wait -= dt) > 0) return; if (Encounters.Asking) { if (_answers.Count == 0) return; _wait = 1.2f; Encounters.Act("reply", _answers.Dequeue()); } else if (Encounters.Fighting && _answers.Count > 0) { _wait = 1; Encounters.Act("fight", _answers.Dequeue()); }
        }
        public static IEnumerator Run()
        {
            Bad = 0; Time.captureDeltaTime = .1f; var r = new System.Random(3); int done = 0, spoken = 0, fights = 0; decimal start = Session.Balance, total = Purse.Total; if (Session.Balance < 1000) { Session.Wallet.ApplyRound(0, 1000); start = Session.Balance; } int people = Crowd.Everybody.Count; Encounters.SetLevel(0); float longest = 0; string slow = "";
            foreach (var t in Encounters.Engine.Tales.Values.Where(t => t.Id != "common").ToList())
            {
                Guards.TestNew(); Encounters.Engine.Break(0); yield return null; yield return null; var mem = Encounters.Engine.MemoryOf(0); if (t.Cast.Any(c => c.how == "foe" || c.how == "pal" || c.how == "ghost")) { int like = t.Cast.Any(c => c.how == "foe") ? -4 : 4; mem.People["oskar"] = new Memory.Known { Key = "oskar", Name = "Oskar", Model = "person_man", Seed = 9106, Like = like, Face = t.Cast.Any(c => c.how == "ghost") ? 7 : 0 }; }
                bool ok = false; for (int i = 0; i < 40 && !ok; i++) { ok = Stage(t.Id, null); if (!ok) for (int k = 0; k < 20; k++) yield return null; } if (!ok) { Bad++; Debug.LogError("SOAK MEET could not start " + t.Id); continue; } done++; float len = 0; bool said = false, fight = false;
                while (Encounters.Running && len < 320) { len += .1f; said |= Encounters.Speaking; fight |= Encounters.Fighting; if (r.Next(9) == 0) { if (Encounters.Asking) Encounters.Act("reply", r.Next(4)); else if (Encounters.Pressing) Encounters.Act("press"); else if (Encounters.Fighting) Encounters.Act("fight", r.Next(3)); else if (Encounters.Item) Encounters.Act("take"); } yield return null; }
                if (len > longest) { longest = len; slow = t.Id; } if (said) spoken++; if (fight) fights++; if (Encounters.Running) { Bad++; Debug.LogError("SOAK MEET never ended: " + t.Id); } if (!said && t.Id != "trick.wallet") Debug.Log("SOAK MEET nobody spoke in " + t.Id); for (int i = 0; i < 400 && Encounters.HeldCount > 0; i++) yield return null; if (Encounters.HeldCount > 0 && !Encounters.Running /* the next one may have begun by itself */) { Bad++; Debug.LogError($"SOAK MEET {t.Id} still holds (now {Encounters.Subject}, guards {Guards.Now} {Guards.TestGripes} {Guards.TestWay}) " + string.Join("; ", Crowd.Everybody.Where(g => g.Held).Select(g => $"{g.P.Name ?? g.P.Go.name} {Crowd.JobOf(g)} moving {g.P.Moving} walking {g.P.Walking} {g.P.Pose} asked {g.Asked} tries {g.Tries} at {g.P.T.position} to {g.Goal}"))); foreach (var g in Crowd.Everybody) g.Held = false; }
            }
            for (int n = 0; n < 6; n++) // six quarrels on purpose: each must become a fight and end
            {
                Guards.TestNew(); Encounters.Engine.Break(0); yield return null; yield return null; bool ok = false; for (int i = 0; i < 40 && !ok; i++) { ok = Stage("bump.drink", "2,3"); if (!ok) for (int k = 0; k < 20; k++) yield return null; } bool fight = false; float len = 0, box = 0; string said = "";
                while (Encounters.Running && len < 200) { len += .1f; if (Encounters.LastLine != "" && !said.EndsWith(Encounters.LastLine)) said += " / " + Encounters.LastLine; if (Encounters.Fighting) { fight = true; box += .1f; if (r.Next(6) == 0) Encounters.Act("fight", r.Next(3)); } else Frame(.1f); yield return null; }
                if (fight) fights++; if (!fight || Encounters.Running || box > 25) { Bad++; Debug.LogError($"SOAK MEET quarrel {n}: started {ok}, fight {fight} of {box:0} s, {len:0} s, running {Encounters.Running}, guards {Guards.Now} {Guards.TestGripes} {Guards.TestWay} shown out {Guards.Shown},{said}"); }
            }
            G.StandUp(); yield return null; yield return null; bool money = start + Purse.Total - total == Session.Balance; if (!money) Bad++; foreach (string e in Encounters.Engine.Errors) { Bad++; Debug.LogError("SOAK MEET " + e); } Debug.Log($"SOAK MEET {done} encounters played on the floor, {spoken} with speech, {fights} with a fight, longest {longest:0} s ({slow}); {Purse.Count} bookings of together {Purse.Total - total}, money {(money ? "adds up" : "DOES NOT ADD UP")}; people {people} before, {Crowd.Everybody.Count} after; {Bad} failures"); Encounters.SetLevel(2); Time.captureDeltaTime = 1 / 30f;
        }
    }
}
