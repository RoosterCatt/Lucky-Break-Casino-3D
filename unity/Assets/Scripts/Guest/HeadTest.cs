using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using UnityEngine;
using MobPlace = Casino.Mob.Place;

namespace Lbc
{
    /// <summary>The head turns first, then the body: tools\quick.ps1 -Robot "shell:head" (alone), -Net "host,head;join,head" (a friend sees it), -Net "heads,heads" (pictures of everybody with the head turned).</summary>
    public static class HeadTest
    {
        private static IEnumerator Wait(int frames) { for (int i = 0; i < frames; i++) yield return null; }
        private static IEnumerator Look(float x, float y, int frames) { Keys.RobotLook = new Vector2(x, y) / frames; yield return Wait(frames); Keys.RobotLook = Vector2.zero; }
        private static float Off(float a, float b) => Mathf.Abs(Mathf.DeltaAngle(a, b));
        /// <summary>Where the head of this person really points, in the room: degrees to the right, degrees up. Read from the bone.</summary>
        public static Vector2 Of(Person p) { var f = Kit.Find(p.Go, "head").forward; if (Vector3.Dot(f, p.T.forward) < 0 && Mathf.Abs(Vector3.Dot(f, p.T.forward)) > .1f) f = -f; return new Vector2(Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg, Mathf.Asin(f.y) * Mathf.Rad2Deg); }

        public static IEnumerator Walk(Action<bool, string> Is)
        {
            Keys.Reset(); GameRoot.Go("GuestMode"); yield return Wait(3); var g = (GuestMode)GameRoot.Mode; var cam = Stage.Cam.transform; var key = Keys.Of(Act.LookAround).Now[0]; var w = Keys.Of(Act.Forward).Now[0]; float worst = 0;
            // standing: the head alone, then the shoulders too; the picture follows the mouse in the same frame
            g.Put(World.Spawn.Pos, 0); yield return Wait(2); Keys.RobotLook = new Vector2(4, 0); for (int i = 1; i <= 10; i++) { yield return null; worst = Mathf.Max(worst, Off(cam.eulerAngles.y, i * 4)); } Keys.RobotLook = Vector2.zero; Is(worst < .01f, "the view is late by " + worst); yield return Wait(60); Debug.Log($"SOAK SHELL head: view 40, body {g.Body:0.0}, picture late by at most {worst:0.000}"); Is(Off(g.Yaw, 40) < .01f && Off(g.Body, 0) < .01f, $"40 degrees: view {g.Yaw}, body {g.Body}");
            yield return Look(50, 0, 10); float at = g.Body; yield return Wait(30); Debug.Log($"SOAK SHELL head: view 90, body {at:0.0} at once, {g.Body:0.0} after a second"); Is(Off(g.Yaw, 90) < .01f && Off(g.Body, 90) <= 15.1f, $"90 degrees: view {g.Yaw}, body {g.Body}");
            yield return Look(-170, 0, 1); Is(Off(g.Yaw, -80) < .01f && Mathf.Abs(g.Head.x) <= Neck.End + .01f, $"thrown round: view {g.Yaw}, head {g.Head.x}"); yield return Wait(30); Is(Off(g.Body, -80) <= 15.1f, "thrown round: body " + g.Body);
            // forward goes where the eyes look, and takes the body along
            g.Put(World.Spawn.Pos, 0); yield return Look(-50, 0, 5); var from = g.Me.Pos; Ui.RobotHeld.Add(w); yield return Wait(20); Ui.RobotHeld.Clear(); var d = g.Me.Pos - from; float way = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; Debug.Log($"SOAK SHELL head: view -50, walked {way:0.0}, body {g.Body:0.0}"); Is(d.magnitude > .5f && Off(way, -50) < 2 && Off(g.Body, -50) < .5f, $"walks to {way}, body {g.Body}, {d.magnitude} m"); yield return Wait(12);
            // the key: the way stays, the head turns, ends at the end of the neck and comes back
            g.Put(World.Spawn.Pos, 0); Ui.RobotHeld.Add(w); yield return Wait(10); from = g.Me.Pos; Ui.RobotHeld.Add(key); yield return Look(60, 0, 12); float seen = g.Yaw; yield return Look(50, 0, 6); d = g.Me.Pos - from; way = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; Debug.Log($"SOAK SHELL head: key held while walking: view {seen:0.0} then {g.Yaw:0.0}, walked {way:0.0}, {d.magnitude:0.00} m, body {g.Body:0.0}"); Is(Off(seen, 60) < .01f && Off(g.Yaw, Neck.End) < .01f && Off(way, 0) < 1 && Off(g.Body, 0) < 1, $"key held: view {seen}, {g.Yaw}, walks to {way}, body {g.Body}");
            from = g.Me.Pos; Ui.RobotHeld.Remove(key); yield return Wait(15); d = g.Me.Pos - from; way = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; Is(Off(g.Yaw, 0) < .1f && Off(way, 0) < 1, $"key let go: view {g.Yaw}, walks to {way}"); Ui.RobotHeld.Clear(); yield return Wait(12);
            // standing with the key: nothing jumps when it is let go
            g.Put(World.Spawn.Pos, 0); Ui.RobotHeld.Add(key); yield return Look(-45, 0, 6); Ui.RobotHeld.Clear(); yield return Wait(20); Is(Off(g.Yaw, -45) < .01f, "standing, key let go: view " + g.Yaw);
            // at a table: the head turns, the pointer presses nothing, and everything is as before afterwards
            if (Session.Balance < 5000) Session.Wallet.ApplyRound(0, 5000); foreach (string kind in new[] { "roulette", "slot" })
            {
                var s = GameRoot.Stations.First(x => x.Plot.kind == kind); g.StandUp(); g.SitAt(s); yield return Wait(40); Ui.RobotMouse = new Vector2(GameRoot.Ui.W / 2, GameRoot.Ui.H / 2); yield return Wait(20); var was = cam.rotation; float yaw = cam.eulerAngles.y; decimal had = Session.Balance; Is(g.Head.x == 0 && !g.Looks, kind + ": head turned before the key");
                Ui.RobotHeld.Add(key); yield return Look(70, -10, 10); float to = Mathf.DeltaAngle(yaw, cam.eulerAngles.y); Is(Mathf.Abs(to - 70) < 1 && GameRoot.Ui.Mouse.x < 0 && g.Looks, $"{kind}: turned by {to}, pointer {GameRoot.Ui.Mouse}"); for (int i = 0; i < 6; i++) { Ui.RobotClick = i % 2 == 0; Ui.RobotRight = i % 2 == 0; yield return null; } Ui.RobotClick = Ui.RobotRight = false; Is(!s.Busy && s.OnTable == 0 && Session.Balance == had && s.Seated, kind + ": a click went through");
                yield return Look(-300, 0, 10); float left = Mathf.DeltaAngle(yaw, cam.eulerAngles.y); Is(Mathf.Abs(left + Neck.End) < 1, kind + ": left end " + left); Ui.RobotHeld.Clear(); yield return Wait(40); float back = Quaternion.Angle(was, cam.rotation); Debug.Log($"SOAK SHELL head: at {kind}: right {to:0.0}, left {left:0.0}, back within {back:0.00}"); Is(back < .2f && !g.Looks && GameRoot.Ui.Mouse.x > 0, $"{kind}: after letting go {back} degrees off, pointer {GameRoot.Ui.Mouse}"); g.StandUp(); Is(Off(g.Body, g.Yaw) < .01f, kind + ": body after getting up");
            }
            // the car park: the same neck there, and the figure in the mirror agrees
            g.Demo("mob-walk-5.4_8.1_-160"); yield return Wait(30); if (GuestMob.HeadHere(out var v, out float b, out var fig)) { yield return Look(45, 0, 6); yield return Wait(40); GuestMob.HeadHere(out v, out b, out fig); var h = Of(fig); Debug.Log($"SOAK SHELL head: car park: view {v:0.0}, body {b:0.0}; in the mirror body {fig.T.eulerAngles.y:0.0}, head {h.x:0.0}"); Is(Off(v - b, 45) < .1f && Off(fig.T.eulerAngles.y, b) < 1 && Off(h.x, v) < 9, "the mirror does not agree"); } else Is(false, "no car park"); g.Demo("");
            Is(GuestMob.HeadHome(), "the way back to the hall"); yield return Wait(10); /* the next test begins there */
        }
    }

    public static partial class GuestMob
    {
        /// <summary>For the test: view, shoulders and the figure of the player in the car park.</summary>
        internal static bool HeadHome() { Do(m => m.Go(Me, MobPlace.Floor)); return Where == MobPlace.Floor; }
        internal static bool HeadHere(out float view, out float body, out Person figure) { view = _footYaw; body = _footNeck.Body(_footYaw); figure = null; foreach (var f in _figures) if (f.Set.Name == "carpark") figure = f.Now; return figure != null && Where == MobPlace.CarPark; }
    }

    public static partial class NetTest
    {
        private static readonly (float x, float y)[] Heads = { (0, 0), (40, 0), (-40, 0), (55, 20), (-55, -25), (0, 0), (-90, 0), (0, 0) };
        /// <summary>Two stand before each other. One turns the head as in the list, the other looks at the bone of the head and takes pictures; then the other way round.</summary>
        private static IEnumerator HeadPart(bool host, int port)
        {
            if (host) { string no = Friends.Open("Ruby", 5, "secret", port, IPAddress.Loopback); if (no != null) { Bad(no); yield break; } } else { yield return Rest(4); Friends.Join("127.0.0.1", port, "secret", "Vance", 0); }
            yield return Until(() => Friends.On && GameRoot.Mode is GuestMode && Friends.Me.Players.Count == 2 && Actors.All.Any(a => a.Player), 90, "two are here"); if (!Friends.On) yield break; var g = (GuestMode)GameRoot.Mode; float front = host ? 0 : 180; var spot = World.Spawn.Pos + new Vector3(0, 0, 5); void Stand() { g.PutAt(spot + new Vector3(0, 0, host ? -.65f : .65f), front); g.LookAt(g.Feet + Quaternion.Euler(0, front, 0) * Vector3.forward * 1.3f + Vector3.up * 1.6f); }
            Encounters.SetLevel(0); Stand(); double t0 = Math.Ceiling(Friends.Me.HostMs / 5000) * 5000 + 5000; IEnumerator At(double s) { while (Friends.On && Friends.Me.HostMs < t0 + s * 1000) yield return null; } var key = Keys.Of(Act.LookAround).Now[0]; var other = Actors.All.First(a => a.Player);
            foreach (bool hosts in new[] { false, true })
            {
                bool turns = hosts == host; double from = hosts ? 36 : 0; int n = 0; yield return At(from); Stand(); foreach (var (x, y) in Heads)
                {
                    yield return At(from + 2 + n * 3.5); double t = Friends.Me.HostMs, came = -1; if (turns) { Keys.RobotLook = new Vector2(Mathf.DeltaAngle(g.Yaw, front + x), g.Head.y - y); yield return null; Keys.RobotLook = Vector2.zero; Note($"turned to {x}, {y}: view {Mathf.DeltaAngle(front, g.Yaw):0}, body {Mathf.DeltaAngle(front, g.Body):0}"); }
                    else
                    {
                        float want = front + 180 + x; Vector2 h = default; while (Friends.Me.HostMs < t + 2500) { h = HeadTest.Of(other.P); bool there = Mathf.Abs(Mathf.DeltaAngle(h.x, want)) < 8 && Mathf.Abs(h.y - y) < 9; if (there && came < 0) came = Friends.Me.HostMs - t; if (!there) came = -1; yield return null; }
                        float body = Mathf.DeltaAngle(front + 180, other.P.T.eulerAngles.y); Note($"friend's head sent {x}, {y}: seen {Mathf.DeltaAngle(front + 180, h.x):0.0}, {h.y:0.0}, body {body:0.0}, there after {came:0} ms"); if (came < 0 || came > 1000) Bad($"the head of the friend at {x}, {y} came after {came:0} ms: {h}"); if (Mathf.Abs(x) < 60 && n < 6 && Mathf.Abs(body) > 3) Bad("the body turned too: " + body); yield return Picture($"head_{_role}_{n}");
                    }
                    n++;
                }
                // walking past with the key held: the body goes straight on, the head looks aside
                yield return At(from + 31); if (turns) { g.PutAt(spot + new Vector3(host ? -1.6f : 1.6f, 0, host ? .4f : .9f), host ? 90 : -90); Ui.RobotHeld.Add(Keys.Of(Act.Forward).Now[0]); Ui.RobotHeld.Add(Keys.Of(Act.Stroll).Now[0]); yield return null; Ui.RobotHeld.Add(key); Keys.RobotLook = new Vector2(host ? -8 : 8, 0); yield return Rest(.3f); Keys.RobotLook = Vector2.zero; yield return Rest(1.4f); Ui.RobotHeld.Clear(); }
                else { yield return Rest(1.3f); Note($"friend walks past: body {other.P.T.eulerAngles.y:0}, head {HeadTest.Of(other.P).x:0}"); yield return Picture($"head_{_role}_past"); }
            }
            yield return At(74); int f = Math.Max(1, Friends.Frames); Note($"cost: net {Friends.Cost / f:0.000} ms a frame, people {Actors.Cost / f:0.000} ms"); if (host) yield return Until(() => Friends.Me.Players.Count == 1, 40, "the friend is gone"); Friends.Stop();
        }
        /// <summary>Everybody a player can be, with the head at the ends of the neck.</summary>
        private static IEnumerator HeadRow()
        {
            GameRoot.Go("GuestMode"); for (int i = 0; i < 60; i++) yield return null; Encounters.SetLevel(0); var at = World.Spawn.Pos + new Vector3(0, 0, 6); var all = new List<Person>(); for (int i = 0; i < Person.Guests.Length; i++) { bool back = i >= 5; var p = Person.Make(Person.Guests[i], null, at, 180, 100 + i); p.Drive = at + new Vector3((i % 5 - 2) * .68f, 0, back ? 1.1f : 0); p.DriveYaw = 180; all.Add(p); }
            foreach (var (name, x, y, sits) in new[] { ("front", 0f, 0f, false), ("left40", -40f, 0f, false), ("right", 80f, 0f, false), ("left", -80f, 0f, false), ("up", 40f, 35f, false), ("down", -40f, -45f, false), ("seat", 80f, -20f, true) }) for (int row = 0; row < 2; row++)
            {
                for (int i = 0; i < all.Count; i++) { all[i].Go.SetActive(i / 5 == row); all[i].Gaze = new Vector2(x, y); all[i].Pose = sits ? Pose.Sit : Pose.Stand; } var g = (GuestMode)GameRoot.Mode; float z = at.z + (row == 0 ? 0 : 1.1f), eye = sits ? 1.15f : 1.6f; GameRoot.FreeCam = new[] { at.x, eye, z - 1.75f, 0, 1, 50f }; for (int k = 0; k < 40; k++) { foreach (var p in all) if (p.Go.activeSelf) p.Tick(1 / 30f); yield return null; } yield return Picture($"row{row}_{name}");
            }
            GameRoot.FreeCam = null; foreach (var p in all) p.Remove();
        }
    }
}
