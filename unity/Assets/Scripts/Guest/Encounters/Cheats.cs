using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Casino.Mob;
using UnityEngine;

namespace Lbc
{
    // Other guests who are caught: watched and let go, walked out between two guards, bats for those who refuse, a chase. One scene at a time, seen from across the room.
    public static partial class Guards
    {
        internal static readonly string[] Kinds = { "watched", "walked", "sleeve", "bats", "chase", "cutoff" };
        private sealed class Scene
        {
            public string Kind; public Crowd.Member C; public readonly List<Crowd.Member> G = new List<Crowd.Member>(); public readonly Stack<IEnumerator> Run = new Stack<IEnumerator>(); public readonly List<GameObject> Bats = new List<GameObject>(); public float T, Look, Wait, Block, Talk; public bool Led, Asked, Warned, Ended; public Vector3 Seat;
            public Crowd.Member A => G[0]; public Crowd.Member B => G[G.Count - 1];
        }
        private static Scene _scene; private static float _cheatT = 300; private static int _found; private static int _next = -1; private static float _dt; private static readonly List<float> _arrivals = new List<float>();
        internal static string Playing => _scene?.Kind; internal static Vector3 SceneAt => _scene != null && Here(_scene.C) ? _scene.C.P.T.position : Vector3.zero; internal static int Played, Cut; internal static string CutWhy = "";
        internal static bool SceneHasBats => _scene != null && _scene.Bats.Count > 0; internal static Pose ScenePose => _scene != null && Here(_scene.C) ? _scene.C.P.Pose : Pose.Stand; internal static bool SceneLed => _scene != null && _scene.Led;
        private static bool InScene(Crowd.Member g) => _scene != null && (_scene.C == g || _scene.G.Contains(g));

        // the arms, as angles: upper arm, forearm, outwards, inwards; left and then right
        private static readonly float[] Shoulder = { 6, 16, 8, 0, 34, 118, 12, 6 }, Raised = { 40, 70, 10, 10, 128, 62, 14, 0 }, Struck = { 30, 60, 10, 8, 46, 12, 0, 26 }, GripsRight = { 6, 14, 8, 0, 34, 42, 34, 0 }, GripsLeft = { 34, 42, 34, 0, 6, 14, 8, 0 }, Surrender = { 128, 62, 24, 0, 128, 62, 24, 0 }, Pulled = { -16, 34, 26, 0, -16, 34, 26, 0 }, Guarding = { 104, 84, 6, 22, 104, 84, 6, 22 };

        private static void Scenes(float dt)
        {
            for (int i = _arrivals.Count - 1; i >= 0; i--) if ((_arrivals[i] -= dt) < 0 && (_arrivals[i] < -30 || !Crowd.AtTheDoor)) { _arrivals.RemoveAt(i); double t = Ms; Crowd.Arrive(); Lap("new guest", t); break; }
            if (_scene == null) { if (!Auto || Encounters.Level == 0 || (_cheatT -= dt) > 0) return; if (_visit != null || _gripes.Count > 0 || GuestMob.Hunted || Encounters.Running) { _cheatT = 8; return; } _cheatT = Begin(null) ? UnityEngine.Random.Range(360f, 600f) * (Encounters.Level == 1 ? 1.8f : Encounters.Level == 3 ? .7f : 1) : 12; return; }
            var s = _scene; s.T += dt; _dt = dt; bool gone = !Here(s.C) || s.G.Any(g => !Here(g)); if (gone || s.T > 170 || GuestMob.Hunted) { if (!s.Ended) { Cut++; CutWhy += " " + s.Kind + (gone ? " somebody gone" : " too long") + $" at {s.T:0} s"; if (!gone && s.T > 170) Out(s.C, false); } EndScene(); return; }
            if ((s.Look -= dt) < 0) { s.Look = 1.3f; Around(s); } Standers(s, dt); foreach (var b in s.Bats) if (b != null && !b.activeSelf) b.SetActive(true); if (s.Led) Lead(s, dt); if ((s.Wait -= dt) > 0) return;
            for (int k = 0; k < 12 && _scene == s; k++) { if (s.Run.Count == 0) { Played++; s.Ended = true; EndScene(); return; } var top = s.Run.Peek(); if (!top.MoveNext()) { s.Run.Pop(); continue; } if (top.Current is IEnumerator inner) { s.Run.Push(inner); continue; } if (top.Current is float f) s.Wait = f; return; }
        }
        /// <summary>Starts a scene; without a name one that was not seen for a while. False when nobody fits just now.</summary>
        internal static bool Begin(string kind)
        {
            if (_scene != null || !On) return false; var me = _mode.Place; float yaw = _mode.At != null ? _mode.At.Root.eulerAngles.y : _mode.Yaw; if (_next < 0) _next = UnityEngine.Random.Range(0, Kinds.Length); kind ??= Kinds[_next * 5 % 6]; Crowd.Member c = null; float best = -99; bool table = kind != "watched";
            foreach (var g in Crowd.Everybody)
            {
                if (g.JobNo != 0 || g.Held || g.Extra || g.Asked || !Here(g) || !g.There || g.P.Moving || !g.P.Go.activeSelf || InCast(g) || GuestMob.InCast(g)) continue; float d = Far(g.P.T.position, me); if (d < 4.5f || d > 26) continue; var to = g.P.T.position - me; to.y = 0;
                float score = -Mathf.Abs(d - 10) * .12f + Vector3.Dot(to.normalized, Quaternion.Euler(0, yaw, 0) * Vector3.forward) * 1.5f + (g.Seat?.At != null == table ? 1.2f : 0) + UnityEngine.Random.value; if (score > best) { best = score; c = g; }
            }
            if (c == null) return false; var s = new Scene { Kind = kind, C = c, Seat = c.P.T.position }; int need = kind == "watched" ? 1 : 2; for (int i = 0; i < need; i++) { Crowd.Member near = null; float reach = 75; foreach (var g in Crowd.Everybody) if (Crowd.JobOf(g) == "guard" && !g.Held && (!g.P.Moving || g.P.Walking) && Here(g) && !InCast(g) && !s.G.Contains(g)) { float d = Far(g.P.T.position, c.P.T.position); if (d < reach) { reach = d; near = g; } } if (near == null) return false; s.G.Add(near); }
            _next = (_next + 1) % Kinds.Length; Crowd.Keep(c); foreach (var g in s.G) Crowd.Keep(g); _found = 0; _scene = s; s.Run.Push(kind == "watched" ? Look(s) : kind == "chase" ? Chase(s) : kind == "bats" ? Refuses(s) : kind == "cutoff" ? CutOff(s) : Walked(s, kind == "sleeve")); return true;
        }
        private static void EndScene()
        {
            var s = _scene; _scene = null; FrontDoor.Open = false; if (s == null) return; Unlead(s); foreach (var b in s.Bats) if (b != null) UnityEngine.Object.Destroy(b); s.G.Add(s.C); foreach (var g in s.G) if (Here(g)) { g.P.Pull = null; g.P.Speed = 1.15f; if (g.P.Pose == Pose.Floor) g.P.Pose = Pose.Stand; if (g.P.Arms == Arms.Cross || g.P.Arms == Arms.Hip) g.P.Arms = g == s.C ? Arms.Hang : Arms.Front; Crowd.Release(g, true); }
        }
        private static void Say(Crowd.Member g, string[] l, int temper = 0) { if (Here(g)) Encounters.Shout(g.P, Pick(l), temper, 3, true); }
        private static void Stop(Crowd.Member g) { g.P.Stop(); g.Then = null; g.Asked = false; }

        // ---- the scenes

        private static IEnumerator Look(Scene s)
        { // from a distance first, then the question, then nothing
            yield return Go(s.A, () => s.C.P.T.position, 3.6f, 40, 1.3f); s.A.P.Arms = Arms.Cross; Turn(s.A.P, s.C.P.T.position); s.C.P.LookAt(s.A.P.HeadAt, 1.5f); yield return 3.5f; s.C.P.LookAt(s.A.P.HeadAt, 2); yield return 1.5f;
            yield return Go(s.A, () => s.C.P.T.position, 1.35f, 15, 1.2f); Turn(s.A.P, s.C.P.T.position); s.C.P.LookAt(s.A.P.HeadAt, 9); s.A.P.Arms = Arms.Hip; Say(s.A, Lines4.AskG); yield return 3.2f; Say(s.C, Lines4.AskC, 1); s.C.P.Gesture(1); yield return 3.2f; s.A.P.Arms = Arms.Hang; s.A.P.Gesture(2); yield return 1.4f; Say(s.A, Lines4.AskEnd); yield return 2.8f; Say(s.C, Lines4.AskOff, 1); s.C.P.Gesture(5); yield return 1.6f;
        }
        private static IEnumerator Walked(Scene s, bool loud)
        {
            yield return Arrive(s); Say(s.A, loud ? Lines4.SleeveG : Lines4.ComeG); s.A.P.Gesture(7); yield return 3.1f; Say(s.C, loud ? Lines4.SleeveC : Lines4.ComeC, loud ? 2 : 0); s.C.P.Gesture(1); yield return 2.4f; yield return Rise(s);
            if (loud) { s.C.P.Gesture(4); s.C.P.Pull = Guarding; yield return .8f; s.C.P.Pull = null; } else { s.C.P.Feel(Mood.Slump, 2); yield return 1.2f; }
            yield return Escort(s, loud, loud ? Lines4.SleeveOn : null);
        }
        private static IEnumerator Refuses(Scene s)
        {
            yield return Arrive(s); Say(s.A, Lines4.NoG); s.A.P.Gesture(7); yield return 2.8f; Say(s.C, Lines4.NoC, 3); s.C.P.Gesture(5); yield return 2.4f; yield return Rise(s); s.C.P.Arms = Arms.Hip;
            foreach (var g in s.G) { Bat(s, g); g.P.Pull = Shoulder; } Sound.Play("button_back", s.A.P.T.position, .8f, .6f); Say(s.A, Lines4.BatG, 1); yield return .6f; Gossip(s, Lines4.Bats); Encounters.Gasp(s.C.P.T.position); yield return 2.4f;
            s.A.P.Pull = Raised; Say(s.C, Lines4.BatC, 3); s.C.P.Gesture(4); yield return 1.8f; yield return Close(s, s.A); Turn(s.C.P, s.A.P.T.position); s.C.P.Gesture(1); yield return .25f; Crowd.Nudge(s.A, Back(s.A, s.C, .55f)); Sound.Play("footstep_marble_1", s.A.P.T.position, 1, .7f); yield return 1.1f; // the cheat pushes
            yield return Close(s, s.A); s.A.P.Pull = Raised; s.C.P.Arms = Arms.Hang; s.C.P.Pull = Guarding; yield return .7f; s.A.P.Pull = Struck; yield return .13f; Sound.Play("punch", s.C.P.T.position + Vector3.up); Encounters.Gasp(s.C.P.T.position); s.C.P.Pull = null; s.C.P.Feel(Mood.Slump, .5f); yield return .3f;
            Stop(s.C); s.C.P.Feel(Mood.None, 0); s.C.P.Pose = Pose.Floor; yield return .4f; Crowd.Nudge(s.A, Back(s.A, s.C, .5f)); /* off his feet */ s.A.P.Pull = Shoulder; s.B.P.Pull = Shoulder; Say(s.A, Lines4.HitG, 1); yield return 3.2f; Gossip(s, Lines4.Gossip); Say(s.B, Lines4.UpG); yield return 2f; s.C.P.Pose = Pose.Stand; yield return .8f; Say(s.C, Lines4.UpC, 1); yield return 1f;
            yield return Escort(s, true, null);
        }
        private static IEnumerator Chase(Scene s)
        {
            yield return Arrive(s, 3.4f); Say(s.A, Lines4.ComeG); s.A.P.Gesture(7); yield return 1.6f; yield return Rise(s); s.C.P.Speed = 3.3f; foreach (var g in s.G) g.P.Speed = 2.7f; Say(s.C, Lines4.RunC, 2); var door = Crowd.DoorAt; var hide = door; float most = -99; for (int i = 0; i < 24; i++) { double from = Ms; var q = Crowd.Spare(); Lap("place", from); float d = Far(q, s.C.P.T.position), v = -Mathf.Abs(d - 13) + Mathf.Min(8, Far(q, s.A.P.T.position)) * .3f; if (v > most) { most = v; hide = q; } if (i % 3 == 2) yield return null; } // a few places in each frame
            Send(s.C, hide, null); yield return .7f; Say(s.A, Lines4.RunG, 2); yield return Follow(s, hide, 14); foreach (var g in s.G) Stop(g); yield return .6f;
            s.C.P.Arms = Arms.Front; if (Far(s.A.P.T.position, _mode.Place) < 14 && _mode.At == null && !Encounters.Running && !Encounters.Holds && _visit == null)
            { // did you see somebody?
                yield return Go(s.A, () => _mode.Place, 1.7f, 9, 2); if (Far(s.A.P.T.position, _mode.Place) < 2.4f && Encounters.Tell("guard.where", Encounters.IdOf(s.A.P))) { _found = 0; float t = 0; while ((Encounters.InPlay(s.A.P)) && (t += _dt) < 40) yield return null; Crowd.Keep(s.A); if (_found == 1) Hud.Toast("The guards know where to look", Pal.Win); if (_found < 0) yield return 5f; }
            }
            s.C.P.Speed = 3.1f; foreach (var g in s.G) g.P.Speed = 3.2f; yield return Go(s.A, () => s.C.P.T.position, 6, 16, 3.2f); Say(s.C, Lines4.RunC, 2); Send(s.C, door, null); yield return Follow(s, door, 22); Stop(s.C); yield return Arrive(s, 1.3f); Say(s.A, Lines4.GotG); s.C.P.Pull = Surrender; yield return 2.4f; s.C.P.Pull = null; Say(s.C, Lines4.GotC, 1); yield return 2f; yield return Escort(s, true, null);
        }
        private static IEnumerator CutOff(Scene s)
        { // one asks, the other one already stands in the way with a bat
            yield return Go(s.A, () => s.C.P.T.position, 1.6f, 40, 1.6f); Say(s.A, Lines4.SleeveG); s.A.P.Gesture(7); Turn(s.A.P, s.C.P.T.position); s.C.P.LookAt(s.A.P.HeadAt, 3); Bat(s, s.B); s.B.P.Pull = Shoulder; yield return 2.2f; yield return Rise(s); Say(s.C, Lines4.RunC, 2); s.C.P.Speed = 2.8f; var at = s.C.P.T.position; Send(s.C, Crowd.DoorAt, null); s.B.P.Speed = 2.6f; float t = 0, again = 0;
            while ((t += _dt) < 14 && Far(s.B.P.T.position, s.C.P.T.position) > 2.3f) { if ((again -= _dt) < 0) { again = .7f; if (!s.B.P.Moving || t > 1) Send(s.B, s.C.P.T.position + s.C.P.T.forward * 1.6f is var ahead && World.Free(ahead) ? ahead : s.C.P.T.position, null); if (!s.C.P.Moving) Send(s.C, Crowd.DoorAt, null); } yield return null; }
            Stop(s.C); Stop(s.B); Turn(s.B.P, s.C.P.T.position); Turn(s.C.P, s.B.P.T.position); s.B.P.Pull = Raised; Say(s.B, Lines4.CutG, 1); Gossip(s, Lines4.Bats); yield return 2f; s.C.P.Pull = Surrender; Say(s.C, Lines4.CutC, 1); yield return 2.6f; s.B.P.Pull = Shoulder; yield return Go(s.A, () => s.C.P.T.position, 1.3f, 14, 2); s.C.P.Pull = null; yield return Escort(s, true, null);
        }

        // ---- pieces

        private static IEnumerator Go(Crowd.Member g, Func<Vector3> to, float near, float most, float speed)
        {
            float t = 0, again = 0; g.P.Speed = speed; Vector3 aim = Vector3.one * 999; while ((t += _dt) < most) { var at = to(); if (Far(g.P.T.position, at) < near && (!g.P.Moving || g.P.Walking)) break; if ((again -= _dt) < 0 && (!g.P.Moving || g.P.Walking && Far(aim, at) > 1.2f)) { again = .8f; aim = at; var d = g.P.T.position - at; Send(g, Crowd.Beside(at, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, Mathf.Max(.95f, near - .3f), g) ?? at, null); } yield return null; }
            if (g.P.Walking) Stop(g); Turn(g.P, to());
        }
        private static IEnumerator Arrive(Scene s, float near = 1.5f)
        { // all of them come; the first one who is there waits for the other
            float t = 0; var again = new float[s.G.Count]; while ((t += _dt) < 45) { bool all = true; for (int i = 0; i < s.G.Count; i++) { var g = s.G[i]; g.P.Speed = 1.6f; var c = s.C.P.T.position; if (Far(g.P.T.position, c) < near + i * .5f && (!g.P.Moving || g.P.Walking)) { if (g.P.Walking) Stop(g); Turn(g.P, c); continue; } all = false; if ((again[i] -= _dt) < 0 && !g.P.Moving) { again[i] = 1; var d = g.P.T.position - c; Send(g, Crowd.Beside(c, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg + i * 70, near - .35f, g) ?? c, null); } } if (all) break; yield return null; } s.C.P.LookAt(s.A.P.HeadAt, 4);
        }
        /// <summary>Up from the chair and turned round to the guards.</summary>
        private static IEnumerator Rise(Scene s)
        {
            float t = 0; var c = s.C; if (c.P.Pose == Pose.Sit) { Vector3 to = c.P.T.position - c.P.T.forward * 1.1f; Send(c, Crowd.Beside(c.P.T.position, c.P.T.eulerAngles.y + 180, 1.25f, c) ?? to, null); while ((t += _dt) < 6 && (c.P.Moving || c.Asked || c.P.Pose == Pose.Sit)) yield return null; if (c.P.Walking) Stop(c); } else Crowd.GetFree(c); if (c.P.Arms == Arms.Glass || c.P.Arms == Arms.Phone || c.P.Arms == Arms.Pocket) { c.P.DropAll(); c.P.Arms = Arms.Hang; } Turn(c.P, s.A.P.T.position); yield return .5f;
        }
        private static IEnumerator Close(Scene s, Crowd.Member g) { float t = 0; while ((t += _dt) < 3 && Far(g.P.T.position, s.C.P.T.position) > 1.15f) { if (!g.P.Moving) Crowd.Nudge(g, s.C.P.T.position + (g.P.T.position - s.C.P.T.position).normalized * .98f); yield return null; } if (g.P.Walking) Stop(g); Turn(g.P, s.C.P.T.position); }
        private static Vector3 Back(Crowd.Member g, Crowd.Member from, float far) { var d = g.P.T.position - from.P.T.position; d.y = 0; return g.P.T.position + d.normalized * far; }
        private static IEnumerator Follow(Scene s, Vector3 to, float most) { float t = 0, again = 0; while ((t += _dt) < most && Far(s.C.P.T.position, to) > 1.1f) { if ((again -= _dt) < 0) { again = .9f; if (!s.C.P.Moving && !s.C.Asked) Send(s.C, to, null); var g = s.G[(int)(t / .9f) % s.G.Count]; if (Far(g.P.T.position, s.C.P.T.position) > 2.2f) Send(g, s.C.P.T.position, null); } yield return null; } }
        /// <summary>Out through the front door between two guards, who hold the arms.</summary>
        private static IEnumerator Escort(Scene s, bool hard, string[] protest)
        {
            foreach (var g in s.G) { Stop(g); g.P.Pull = null; if (g.P.Arms == Arms.Hip || g.P.Arms == Arms.Cross) g.P.Arms = Arms.Hang; } foreach (var b in s.Bats) if (b != null) UnityEngine.Object.Destroy(b); s.Bats.Clear(); Stop(s.C); s.C.P.Arms = Arms.Hang; s.C.P.Speed = 1.25f; foreach (var g in s.G) { Crowd.Escort.Add(g.P); g.P.Drive = g.P.T.position; g.P.DriveYaw = g.P.T.eulerAngles.y; } Crowd.Escort.Add(s.C.P); s.Led = true; yield return .9f; if (hard) s.C.P.Pull = Pulled; Gossip(s, Lines4.Gossip);
            var door = Crowd.DoorAt; float t = 0, again = 0, say = 3; while ((t += _dt) < 80 && Far(s.C.P.T.position, door) > .8f) { if ((again -= _dt) < 0 && !s.C.P.Moving) { again = 1; Send(s.C, door, null); } if (protest != null && (say -= _dt) < 0) { say = 5; Say(s.C, protest, 2); } if (!hard && t % 6 < _dt) s.C.P.Feel(Mood.Slump, 3); yield return null; }
            Stop(s.C); Unlead(s); s.C.P.Pull = null; Turn(s.A.P, door + Crowd.Outwards); Turn(s.B.P, door + Crowd.Outwards); Sound.Play("door", door, .9f); FrontDoor.Open = true; yield return .9f; if (hard) { s.C.P.Pull = Pulled; s.A.P.Gesture(4); yield return .25f; } s.C.P.Pull = null; s.C.P.Pose = Pose.Walk; var from = s.C.P.T.position; s.C.P.DriveYaw = Quaternion.LookRotation(Crowd.Outwards).eulerAngles.y; for (float k = 0; k < 1; k += _dt / 1.7f) { s.C.P.Drive = from + Crowd.Outwards * (k * 2.4f); yield return null; } FrontDoor.Open = false; s.C.P.Drive = null; s.Ended = true; double was = Ms; Out(s.C, true); Lap("gone", was); Played++; s.C = s.A; yield return .3f; Say(s.A, Lines4.AskEnd.Take(0).Concat(new[] { "And stay out.", "Mind the step.", "Good night. Do not hurry back." }).ToArray()); s.A.P.Gesture(5); yield return 1.6f; EndScene();
        }
        private static void Out(Crowd.Member c, bool door) { if (!Here(c)) return; bool extra = c.Extra; Crowd.TakeOut(c); if (!extra) _arrivals.Add(door ? 9 : 2); }
        private static void Lead(Scene s, float dt)
        { // the guards keep beside, or behind where it is narrow
            var c = s.C.P; var fwd = c.Velocity.sqrMagnitude > .05f ? new Vector3(c.Velocity.x, 0, c.Velocity.z).normalized : c.T.forward; var right = new Vector3(fwd.z, 0, -fwd.x); for (int i = 0; i < s.G.Count; i++)
            {
                var g = s.G[i].P; if (!g.Drive.HasValue) continue; float side = i == 0 ? 1 : -1; var to = c.T.position + right * (side * .54f) - fwd * .1f; bool beside = World.Free(to); if (!beside) to = c.T.position - fwd * (.72f + i * .55f); to.y = 0; var at = Vector3.MoveTowards(g.Drive.Value, to, dt * 2.7f); bool moves = (at - g.Drive.Value).sqrMagnitude > dt * dt * .01f; g.Drive = at; g.DriveYaw = Mathf.LerpAngle(g.DriveYaw, Quaternion.LookRotation(fwd).eulerAngles.y, 1 - Mathf.Exp(-dt * 7)); g.Pose = moves ? Pose.Walk : Pose.Stand; g.Pull = beside && Far(at, to) < .3f ? i == 0 ? GripsLeft : GripsRight : null;
            }
        }
        private static void Unlead(Scene s) { s.Led = false; Crowd.Escort.Clear(); if (Here(s.C)) s.C.P.Drive = null; foreach (var g in s.G) if (Here(g)) { g.P.Drive = null; g.P.Pull = null; if (g.P.Pose == Pose.Walk && !g.P.Walking) g.P.Pose = Pose.Stand; } }
        private static void Bat(Scene s, Crowd.Member g) { var b = InHand(g.P); if (b != null) s.Bats.Add(b); }
        private static GameObject InHand(Person p) { var h = Kit.Find(p.Go, "hand_r") ?? Kit.Find(p.Go, "forearm_r"); if (h == null) return null; var b = Things.Make("bat"); b.transform.SetParent(h, false); b.transform.localPosition = new Vector3(.02f, -.08f, 0); b.transform.localRotation = Quaternion.LookRotation(new Vector3(0, -.57f, -.82f)); return b; }

        // the net tells friends of the bat with two bits: 0 none, 1 on the shoulder, 2 raised, 3 struck. Only guards of a scene have one.
        internal static int BatOf(Person p) { if (_scene == null || _scene.Bats.Count == 0 || p.Pull == null) return 0; foreach (var g in _scene.G) if (g.P == p) return p.Pull == Shoulder ? 1 : p.Pull == Raised ? 2 : p.Pull == Struck ? 3 : 0; return 0; }
        internal static void ShowBat(Actors.Actor a, int how) { a.P.Pull = how == 1 ? Shoulder : how == 2 ? Raised : how == 3 ? Struck : null; if (how == 0) { if (a.Bat != null) UnityEngine.Object.Destroy(a.Bat); a.Bat = null; } else if (a.Bat == null) a.Bat = InHand(a.P); }

        // ---- those who look on, and the player in the way

        private static void Around(Scene s)
        {
            if (!s.Led && s.Bats.Count == 0 && s.T < 6) return; var at = s.C.P.T.position; Crowd.Heads(at + Vector3.up * 1.5f, 9, .6); float room = s.Bats.Count > 0 ? 2.6f : 1.3f;
            foreach (var g in Crowd.Everybody) if (g.JobNo == 0 && !g.Held && !g.P.Moving && !Crowd.Sits(g) && !InCast(g) && Far(g.P.T.position, at) < room) Crowd.Nudge(g, Back(g, s.C, .8f)); if ((s.Talk -= 1.3f) < 0 && UnityEngine.Random.value < .3f) Gossip(s, Lines4.Gossip);
        }
        private static void Gossip(Scene s, string[] l) { if (s.Talk > 0) return; Crowd.Member best = null; float d = 7; foreach (var g in Crowd.Everybody) if (g.JobNo == 0 && !g.Held && Here(g) && !InCast(g) && Far(g.P.T.position, s.C.P.T.position) < 8) { float q = Far(g.P.T.position, _mode.Place); if (q < d) { d = q; best = g; } } if (best == null) return; s.Talk = 7; Say(best, l); }
        private static void Standers(Scene s, float dt)
        {
            if (!s.Led || s.Warned || _mode.At != null) { s.Block = 0; return; } var c = s.C.P; var d = _mode.Place - c.T.position; d.y = 0; bool blocks = d.magnitude < 1.5f && Vector3.Dot(d.normalized, c.T.forward) > .4f; if (!blocks) { s.Block = Mathf.Max(0, s.Block - dt); return; } s.Block += dt;
            if (s.Block > .8f && !s.Asked) { s.Asked = true; Say(s.A, Lines4.Way, 1); } if (s.Block > 4) { s.Warned = true; Say(s.A, Lines4.Meddled, 2); if (_book.Saw(Me, Offence.Meddling)) { _why = Offence.Meddling; Judge(Manner.Plain); if (Barred) ShowOut(); } }
        }
    }

    /// <summary>One pair of the front doors can open: the hall is one solid model, so a dark opening and two leaves of the same look stand before it for that moment.</summary>
    internal static class FrontDoor
    {
        public const float X = 1.25f; public static bool Open; private static GameObject _go; private static Transform _l, _r; private static float _k; public static float How => _k;
        public static void Build()
        {
            Gone(); _go = new GameObject("front door"); var at = World.Points.exit.Pos; _go.transform.position = new Vector3(at.x + X, 0, at.z - 1); Material M(string c, float rough, float metal) { var m = new Material(Kit.Shader); m.SetColor("_BaseColor", Pal.Hex(c)); m.SetFloat("_Roughness", rough); m.SetFloat("_Metallic", metal); return m; }
            Material brass = M("#B98A3A", .35f, 1), glass = M("#141F4A", .3f, 0), night = M("#04060E", 1, 0);
            void Box(Transform t, Material m, float x, float y, float z, float w, float h, float d) { var g = GameObject.CreatePrimitive(PrimitiveType.Cube); UnityEngine.Object.Destroy(g.GetComponent<Collider>()); g.transform.SetParent(t, false); g.transform.localPosition = new Vector3(x, y, z); g.transform.localScale = new Vector3(w, h, d); var r = g.GetComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            Transform Leaf(int side)
            { // hung at its outer edge, x runs to the middle
                var t = new GameObject("leaf").transform; t.SetParent(_go.transform, false); t.localPosition = new Vector3(side * 1.11f, 0, .13f); float k = -side; Box(t, glass, k * .55f, 1.28f, .02f, 1.0f, 2.4f, .02f); foreach (float x in new[] { .06f, 1.05f }) Box(t, brass, k * x, 1.28f, .02f, .1f, 2.53f, .05f); foreach (float y in new[] { .07f, 2.5f }) Box(t, brass, k * .555f, y, .02f, 1.09f, .1f, .05f); Box(t, brass, k * .555f, .18f, .02f, .98f, .26f, .04f); Box(t, brass, k * .96f, 1.15f, .075f, .028f, .6f, .028f); return t;
            }
            Box(_go.transform, night, 0, 1.275f, .06f, 2.22f, 2.55f, .118f); _l = Leaf(-1); _r = Leaf(1); _go.SetActive(false); Open = false; _k = 0;
        }
        /// <summary>For a friend, who only gets the people: somebody walks out here.</summary>
        public static bool At(Vector3 p) => _go != null && p.z < _go.transform.position.z + 1.38f && Mathf.Abs(p.x - _go.transform.position.x) < .8f;
        public static void Gone() { if (_go != null) UnityEngine.Object.Destroy(_go); _go = null; }
        public static void Tick(float dt)
        {
            if (_go == null) return; float was = _k; _k = Mathf.MoveTowards(_k, Open ? 1 : 0, dt * (Open ? 1.3f : .9f)); if (_go.activeSelf != _k > 0) _go.SetActive(_k > 0); if (was == _k) return; float a = Mathf.SmoothStep(0, 1, _k) * 88; _l.localRotation = Quaternion.Euler(0, -a, 0); _r.localRotation = Quaternion.Euler(0, a, 0);
        }
    }

    public static partial class Crowd
    {
        /// <summary>People who walk arm in arm do not step aside for each other.</summary>
        internal static readonly HashSet<Person> Escort = new HashSet<Person>();
        internal static Vector3 DoorAt { get { if (Floors.Now > 1) return Floors.LiftAt(-1.3f); /* upstairs they are taken to the lift */ var d = Floor(World.Points.exit.Pos) + new Vector3(FrontDoor.X, 0, .6f); /* in front of the pair of doors that opens */ return World.Free(d) ? d : Floor(World.Spawn.Pos); } }
        /// <summary>The player sees the front door: nobody appears there.</summary>
        internal static bool AtTheDoor => Seen(DoorAt, 6);
        internal static Vector3 Outwards => -Vector3.forward;
        internal static Vector3 Spare() => Free(null);
        /// <summary>Gives up the place where he stands.</summary>
        internal static void GetFree(Member g) => Leave(g);
        internal static void TakeOut(Member g) { Leave(g); g.Held = false; _all.Remove(g); g.P.Remove(); }
        /// <summary>A new guest comes in by the door.</summary>
        internal static void Arrive() { if (_root == null) return; Guest(DoorAt).Wait = .5f; }
    }
}
