using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Lbc
{
    /// <summary>
    /// -watch "walk:40;blackjack-1:40;owner:45": the test robot plays in the real window at the speed of a person, so that somebody can look on. Started by tools\watch.ps1.
    /// Its pointer is drawn; the real mouse stays free. Space goes on to the next part, Escape ends it.
    /// </summary>
    public static class WatchTest
    {
        public static bool On; private static readonly System.Random R = new System.Random();
        private static string _title = "Getting ready", _doing = ""; private static int _rounds, _faults, _clicks, _part, _parts; private static decimal _staked, _back; private static float _ring = 9, _left; private static bool _skip, _end;
        private static readonly List<(string what, string result, bool good)> _done = new List<(string, string, bool)>();
        private static readonly string[] Never = { "Stand up", "Main menu", "Quit to Windows", "Quit", "Back", "On foot", "Walk", "View" };
        private static readonly float[][] Way = { new[] { 0f, -18 }, new[] { -9f, -17 }, new[] { -15.6f, -14 }, new[] { -15.6f, 6 }, new[] { -10f, 12 }, new[] { 0f, 12 }, new[] { 10f, 12 }, new[] { 14f, 4 }, new[] { 14f, -10 }, new[] { 8f, -17 }, new[] { 0f, -18 } };

        public static IEnumerator Run(string list)
        {
            On = Ui.Robot = true; Ui.RobotMouse = new Vector2(960, 700); Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            Application.logMessageReceived += (m, stack, type) => { if (type == LogType.Exception || type == LogType.Error) _faults++; };
            Session.RoundDone += (staked, back, extra) => { _rounds++; _staked += staked; _back += back; };
            string shots = GameRoot.Arg("-watchshots"); if (shots != null) { AudioListener.volume = 0; GameRoot.I.StartCoroutine(Pictures(shots)); }
            yield return new WaitForSecondsRealtime(2); GameRoot.Go("GuestMode"); Encounters.SetLevel(0); /* the surprises stay surprises */ yield return null;
            var parts = list.Split(';'); _parts = parts.Length;
            foreach (string p in parts)
            {
                var kv = p.Split(':'); float time = float.Parse(kv[1], System.Globalization.CultureInfo.InvariantCulture); _part++; _rounds = _clicks = 0; _staked = _back = 0; _skip = false; int faults = _faults;
                if (kv[0] == "walk") yield return Walk(time, faults); else if (kv[0] == "owner") yield return Owner(time, faults); else yield return Table(kv[0], time, faults);
                if (_end) break;
            }
            foreach (var d in _done) Debug.Log("WATCH " + d.what + ": " + d.result + (d.good ? "" : "  WRONG")); Debug.Log("WATCH finished, " + _faults + " faults");
            _title = "Finished"; _doing = ""; _part = 0; Ui.RobotMouse = new Vector2(-999, -999); for (float t = 0; t < (shots != null ? 6 : 30) && !_end; t += Time.unscaledDeltaTime) yield return null; Application.Quit();
        }

        private static IEnumerator Walk(float time, int faults)
        {
            _title = "Walking through the house"; var g = (GuestMode)GameRoot.Mode; Ui.RobotMouse = new Vector2(-999, -999); int at = 0, outside = 0, stuck = 0; float far = 0, still = 0; var last = g.Place;
            for (_left = time; _left > 0 && !_skip; _left -= Time.deltaTime)
            {
                var to = new Vector3(Way[at][0], 0, Way[at][1]) - g.Place; to.y = 0; if (to.magnitude < 1.4f) { at = (at + 1) % Way.Length; continue; }
                float turn = Mathf.DeltaAngle(g.Yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg); g.Turn(Mathf.Clamp(turn, -75 * Time.deltaTime, 75 * Time.deltaTime)); Ui.RobotHeld.Clear(); if (Mathf.Abs(turn) < 50) Ui.RobotHeld.Add(KeyCode.W);
                yield return null; float step = (g.Place - last).magnitude; last = g.Place; far += step; if (World.ZoneAt(last) == null) outside++; still = step < .002f && Mathf.Abs(turn) < 50 ? still + Time.deltaTime : 0; if (still > 1.5f) { stuck++; still = 0; at = (at + 1) % Way.Length; }
                _doing = $"{far:0} m walked, never outside the walls: {(outside == 0 ? "yes" : "NO")}";
            }
            Ui.RobotHeld.Clear(); bool good = outside == 0 && _faults == faults; _done.Add(("Walk", $"{far:0} m, {(stuck > 0 ? "had to turn round " + stuck + (stuck == 1 ? " time" : " times") : "way always free")}", good)); yield return null;
        }

        private static IEnumerator Table(string id, float time, int faults)
        {
            var s = GameRoot.Stations.FirstOrDefault(x => x.Plot.id == id); if (s == null) { _done.Add((id, "not there", false)); yield break; } if (!(GameRoot.Mode is GuestMode)) { GameRoot.Go("GuestMode"); yield return null; }
            var g = (GuestMode)GameRoot.Mode; if (Session.Balance < 5000) Session.Wallet.ApplyRound(0, 5000); _title = "Playing " + s.Title; g.StandUp(); g.SitAt(s); decimal start = Session.Balance, debt = Session.Wallet.Debt; float idle = 0; int seen = 0; int before = s.Rounds; _doing = "Sitting down"; yield return Rest(1.6f);
            for (_left = time; _left > 0 && !_skip;)
            {
                float t = Time.unscaledTime; yield return Click(.35f); if (!s.Seated) g.SitAt(s); float took = Time.unscaledTime - t; _left -= took; if (_rounds != seen) { seen = _rounds; idle = 0; } else idle += took;
                if (idle > 8 && !s.Busy) { idle = 0; s.AutoPlay(); } _doing = Played() + $", {_clicks} clicks";
            }
            _title = "Finishing the round"; for (float t = 0; t < 45 && (s.Busy || !s.CanLeave); t += Time.unscaledDeltaTime) { if (!s.Busy) s.AutoPlay(); yield return null; }
            decimal off = start - _staked + _back + Session.Wallet.Debt - debt - Session.Balance; bool ok = Math.Abs(off) < .000001m && _rounds > 0 && _faults == faults; _title = ok ? "Checked: the money adds up" : "WRONG"; _doing = Played(); _done.Add((s.Title, Played() + (Math.Abs(off) < .000001m ? ", money adds up" : ", money off by " + Session.Money(off)), ok)); yield return Rest(2.5f); g.StandUp();
        }

        private static IEnumerator Owner(float time, int faults)
        {
            _title = "Running the casino"; GameRoot.Go("OwnerMode"); GameRoot.Mode.Demo("busy"); yield return Rest(1.5f); for (_left = time; _left > 0 && !_skip;) { float t = Time.unscaledTime; yield return Click(.12f); _left -= Time.unscaledTime - t; _doing = _clicks + " clicks on buttons and tables"; if (!(GameRoot.Mode is OwnerMode)) GameRoot.Go("OwnerMode"); }
            _done.Add(("Owner mode", _clicks + " clicks", _faults == faults)); GameRoot.Go("GuestMode"); yield return null;
        }

        private static string Played() => $"{_rounds} {(_rounds == 1 ? "round" : "rounds")}, bet {Session.Money(_staked)}, got back {Session.Money(_back)}";
        /// <summary>The pointer goes somewhere the way a hand does, and clicks.</summary>
        private static IEnumerator Click(float free)
        {
            var ui = GameRoot.Ui; var seen = ui.Seen.Where(b => !Never.Contains(b.label) && !b.label.StartsWith("Fire")).ToList(); Vector2 from = Ui.RobotMouse, to; if (seen.Count == 0 || R.NextDouble() < free) to = new Vector2((float)(.25 + R.NextDouble() * .5) * ui.W, (float)(.3 + R.NextDouble() * .5) * ui.H); else to = seen[R.Next(seen.Count)].at;
            float time = Mathf.Lerp(.25f, .6f, (to - from).magnitude / 1400); for (float t = 0; t < time; t += Time.unscaledDeltaTime) { Ui.RobotMouse = Vector2.Lerp(from, to, Mathf.SmoothStep(0, 1, t / time)); yield return null; }
            Ui.RobotMouse = to; yield return Rest(.12f); Ui.RobotClick = true; _ring = 0; _clicks++; yield return null; Ui.RobotClick = false; yield return Rest(.35f + (float)R.NextDouble() * .4f);
        }
        private static IEnumerator Rest(float time) { for (float t = 0; t < time && !_skip; t += Time.unscaledDeltaTime) yield return null; }
        private static IEnumerator Pictures(string dir) { Directory.CreateDirectory(dir); for (int i = 0; ; i++) { yield return new WaitForSecondsRealtime(7); yield return new WaitForEndOfFrame(); var x = ScreenCapture.CaptureScreenshotAsTexture(); File.WriteAllBytes(Path.Combine(dir, "w" + i.ToString("00") + ".jpg"), x.EncodeToJPG(85)); UnityEngine.Object.Destroy(x); } }

        /// <summary>The pointer of the robot and the slip that tells what is tested; drawn over everything.</summary>
        public static void Draw(Ui ui)
        {
            if (!On) return; if (Input.GetKeyDown(KeyCode.Escape)) { _end = _skip = true; } if (Input.GetKeyDown(KeyCode.Space)) _skip = true; _ring += Time.unscaledDeltaTime;
            if (_title == "Finished") { Results(ui); return; }
            const float w = 470; float x = GameRoot.Mode is OwnerMode ? ui.W - w - 20 : 20, y = 100; ui.Round(x, y, w, 158, 12, new Color(.04f, .05f, .07f, .92f)); ui.Outline(x, y, w, 158, 12, Pal.Cyan); ui.Text("TEST ROBOT" + (_parts > 0 ? $"   part {_part} of {_parts}" : ""), x + 20, y + 12, 19, Pal.Cyan, 0, Face.Bold); ui.Text(_title, x + 20, y + 38, 28, Pal.Cream, 0, Face.Bold);
            ui.Text(_doing, x + 20, y + 74, 20, Pal.Cream); ui.Text(_faults == 0 ? "No faults" : _faults + " faults", x + 20, y + 100, 20, _faults == 0 ? Pal.Win : Pal.Lose, 0, Face.Bold); ui.Text("Space: next part    Esc: close", x + 20, y + 126, 18, Pal.Dim);
            var m = Ui.RobotMouse; if (m.x < 0) return; if (_ring < .4f) ui.Circle(m.x, m.y, 14 + _ring * 90, Pal.A(Pal.Cyan, .55f * (1 - _ring / .4f))); ui.Circle(m.x, m.y, 13, Color.black); ui.Circle(m.x, m.y, 10.5f, Pal.Cyan); ui.Circle(m.x, m.y, 4, Color.white);
        }
        private static void Results(Ui ui)
        {
            float w = 1000, h = 190 + _done.Count * 46, x = ui.W / 2 - w / 2, y = ui.H / 2 - h / 2; ui.Rect(0, 0, ui.W, ui.H, new Color(0, 0, 0, .55f)); ui.Round(x, y, w, h, 14, new Color(.04f, .05f, .07f, .96f)); ui.Outline(x, y, w, h, 14, Pal.Cyan); bool good = _faults == 0 && _done.All(d => d.good); ui.Center(good ? "Everything passed" : "Something went wrong", ui.W / 2, y + 48, 42, good ? Pal.Win : Pal.Lose);
            for (int i = 0; i < _done.Count; i++) { float l = y + 96 + i * 46; ui.Text(_done[i].what, x + 40, l, 24, Pal.Gold, 0, Face.Bold); ui.Text(_done[i].result, x + 270, l, 23, _done[i].good ? Pal.Cream : Pal.Lose); } ui.Center(_faults + " faults   -   this window closes by itself, or press Esc", ui.W / 2, y + h - 40, 20, Pal.Dim, Face.Text);
        }
    }
}
