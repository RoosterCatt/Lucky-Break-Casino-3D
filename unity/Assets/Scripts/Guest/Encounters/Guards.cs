using System;
using System.Collections.Generic;
using System.Linq;
using Casino.Mob;
using UnityEngine;
using Mine = Casino.Mob.Security;
using MobPlace = Casino.Mob.Place;

namespace Lbc
{
    /// <summary>
    /// The guards and the player: who was pushed off a machine is angry and may report it, a guard comes over and talks, warnings count up and are forgotten.
    /// Casino.Mob.Security decides (also in a quiet house); the talk itself is an encounter (Lines4.cs); this class walks the people. Other guests who are caught: Cheats.cs.
    /// In a game with friends it runs for the host; a friend's own computer has no crowd of its own.
    /// </summary>
    public static partial class Guards
    {
        private enum Way { Angry, Decides, Walks, Tells, Done }
        private sealed class Gripe { public Crowd.Member G, Guard; public Way At; public float T, Again; public AfterKick What; public int Id; }
        private sealed class Visit { public Crowd.Member G; public Offence Why; public float T, Again, Near; public bool Called, Talks, Fled; public float Speed; }
        private static Mine _book; private static SaveSlot _slot; private static GuestMode _mode; private static bool _hooked, _outside; private static readonly List<Gripe> _gripes = new List<Gripe>(); private static Visit _visit; private static Offence _why; private static float _beat, _sign, _fade; private static string _signText; private static int _signFor = -1; private static readonly HashSet<string> _used = new HashSet<string>(); private static bool _told, _owed;
        /// <summary>For tests: what happened so far, and whether cheats are caught by themselves.</summary>
        internal static int Wanted, Quarrels, Reactions, Reports, Talks, Shown; internal static bool Auto; internal static string LastTold;
        public static bool On => _book != null; private static int Me => Mayhem.Local; internal static Slate Mine_ => _book.Of(Me); internal static string Now => _visit == null ? "" : _visit.Why + (_visit.Talks ? " talks" : " comes");
        public static bool Barred => On && Mine_.Barred > 0;
        internal static bool InCast(Crowd.Member g) { if (_visit?.G == g) return true; foreach (var x in _gripes) if (x.G == g || x.Guard == g) return true; return InScene(g); }

        public static void Enter(GuestMode mode)
        {
            _mode = mode; FrontDoor.Build(); Crowd.SearchReady(); if (!_hooked) { _hooked = true; Saves.Saving += s => { if (On && s == _slot) s.State["security"] = _book.Save(); }; Saves.Loaded += s => { if (On && s == _slot && GameRoot.Mode is GuestMode) Enter(_mode); }; Mayhem.Done += (p, s, n) => { if (p == Me && !GuestMob.On) OnTable(); /* with the mob: GuestMob asks */ }; Mine.New(Session.Rng).Save(); }
            Drop(); _slot = Session.Slot; _book = null; if (Friends.Remote) return; Auto = !GameRoot.Testing;
            try { if (_slot != null && _slot.State.TryGetValue("security", out var s) && s.Length > 0) _book = Mine.Load(s); } catch (Exception e) { Debug.LogWarning("The guards begin a new book: " + e.Message); }
            _book ??= Mine.New(Session.Rng); _outside = Barred && !GuestMob.On; _signFor = -1; _fade = 0; _cheatT = UnityEngine.Random.Range(200f, 420f);
        }
        public static void Exit() { FrontDoor.Gone(); if (On && _slot != null) _slot.State["security"] = _book.Save(); Drop(); _book = null; _outside = false; }
        private static void Drop() { FarStop(); EndScene(); foreach (var g in _gripes) Close(g); _gripes.Clear(); EndVisit(); _owed = _owedWords = false; }
        private static string Pick(string[] l) { var f = l.Where(x => !_used.Contains(x)).ToArray(); if (f.Length == 0) { foreach (var x in l) _used.Remove(x); f = l; } var t = f[UnityEngine.Random.Range(0, f.Length)]; _used.Add(t); return t; }
        private static float Far(Vector3 a, Vector3 b) { a.y = b.y = 0; return (a - b).magnitude; }
        // tests measure the time this thread really worked; by the clock on the wall other programs count, too
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] private static extern IntPtr GetCurrentThread(); [System.Runtime.InteropServices.DllImport("kernel32.dll")] private static extern bool QueryThreadCycleTime(IntPtr thread, out ulong cycles);
        private static double _perMs; private static ulong Cycles() { ulong c = (ulong)System.Diagnostics.Stopwatch.GetTimestamp(); if (Keys.Windows) QueryThreadCycleTime(GetCurrentThread(), out c); return c; }
        private static double Speed() { double best = 0; for (int i = 0; i < 6; i++) { var w = System.Diagnostics.Stopwatch.StartNew(); ulong c = Cycles(); while (w.Elapsed.TotalMilliseconds < 8) { } best = Math.Max(best, (Cycles() - c) / w.Elapsed.TotalMilliseconds); } return best; }
        internal static double Ms { get { if (!GameRoot.Testing) return 0; if (_perMs == 0) _perMs = Speed(); return Cycles() / _perMs; } }  private static readonly Dictionary<string, (double most, int n)> _laps = new Dictionary<string, (double, int)>();
        /// <summary>For the cost line of the tests: the longest time each kind of work took.</summary>
        private static void Lap(string what, double from) { if (!GameRoot.Testing) return; double t = Ms - from; _laps.TryGetValue(what, out var l); _laps[what] = (Math.Max(l.most, t), l.n + 1); }
        private static bool Send(Crowd.Member g, Vector3 to, Action then) { double t = Ms; g.Slow = true; bool ok = Crowd.Send(g, to, then); Lap("way", t); return ok; }
        private static bool Here(Crowd.Member g) => g?.P.Go != null; private static bool Floor => !_outside && (!GuestMob.On || GuestMob.Where == MobPlace.Floor);
        private static Crowd.Member Guard(Vector3 at, float reach = 70) { Crowd.Member best = null; foreach (var g in Crowd.Everybody) if (Crowd.JobOf(g) == "guard" && !g.Held && (!g.P.Moving || g.P.Walking) && Here(g) && !InCast(g)) { float d = Far(g.P.T.position, at); if (d < reach) { reach = d; best = g; } } return best; }
        private static void Turn(Person p, Vector3 at) { var d = at - p.T.position; d.y = 0; if (d.sqrMagnitude > .01f && p.Pose != Pose.Sit && !p.Moving) p.Face(Quaternion.LookRotation(d).eulerAngles.y); p.LookAt(at + Vector3.up * 1.6f, 3); }

        // ---- pushed off a machine

        /// <summary>The player took somebody's chair. Angry at once, every time; what comes next is decided a moment later.</summary>
        internal static void Kicked(Crowd.Member g)
        {
            if (!On || !Here(g)) return; Reactions++; if (g.Held) { g.P.Gesture(4); Encounters.Shout(g.P, Pick(Lines4.Angry), 2, 3); return; } /* busy with another encounter */ Crowd.Keep(g); var p = g.P; if (p.Arms != Arms.Glass) p.Arms = Arms.Hang; Turn(p, _mode.Place); p.Gesture(new[] { 1, 4, 5, 7 }[UnityEngine.Random.Range(0, 4)]);
            var what = _book.Kicked(Me); if (what == AfterKick.Reports && (Encounters.Level == 0 || _visit != null || _gripes.Any(x => x.What == AfterKick.Reports))) what = AfterKick.Grumbles;
            Encounters.Shout(p, Pick(what == AfterKick.Reports ? Lines4.Angry.Concat(Lines4.Threat).ToArray() : Lines4.Angry), 2, 3.4f); _gripes.Add(new Gripe { G = g, What = what, Id = Encounters.IdOf(p) });
        }
        /// <summary>A friend took the chair: angry, too. The movement is seen by everybody, the words only at the host.</summary>
        internal static void Sulks(Crowd.Member g) { if (On && Here(g) && !g.Held) { g.P.Gesture(4); Encounters.Shout(g.P, Pick(Lines4.Angry), 2, 3, true); FarKicked(g); } }
        private static void Close(Gripe x) { x.At = Way.Done; if (Here(x.G) && !Encounters.InPlay(x.G.P)) { if (x.G.P.Arms == Arms.Hip) x.G.P.Arms = Arms.Hang; Crowd.Release(x.G, true); } if (Here(x.Guard)) Crowd.Release(x.Guard, false); }
        private static void Gripes(float dt)
        {
            for (int i = _gripes.Count - 1; i >= 0; i--)
            {
                var x = _gripes[i]; if (!Here(x.G)) { Close(x); _gripes.RemoveAt(i); continue; } var p = x.G.P; if (Encounters.InPlay(p)) { x.T += x.At == Way.Decides ? dt : 0; continue; } x.T += dt; x.Again -= dt;
                switch (x.At)
                {
                    case Way.Angry: if (x.T > .9f && x.T - dt <= .9f) p.Gesture(4); if (x.T < 2.2f) break; x.T = 0; x.At = Way.Decides; if (x.What == AfterKick.Scene) { Wanted++; if (Encounters.Quarrel(x.G)) Quarrels++; else x.What = AfterKick.Grumbles; } break;
                    case Way.Decides: if (x.What != AfterKick.Reports) { if (x.T > 1.4f) x.At = Way.Done; break; } x.Guard = Guard(p.T.position); if (x.Guard == null) { p.Arms = Arms.Hip; if (x.T > 100) x.At = Way.Done; break; } /* all guards are busy: waits for one */ if (p.Arms == Arms.Hip) p.Arms = Arms.Hang; Crowd.Keep(x.Guard); p.Speed = 1.5f; x.At = Way.Walks; x.T = 0; x.Again = 0; break;
                    case Way.Walks:
                        if (!Here(x.Guard) || x.T > 75) { x.At = Way.Done; break; }
                        if (Far(p.T.position, x.Guard.P.T.position) < 1.75f) { p.Stop(); x.G.Then = null; x.At = Way.Tells; x.T = 0; Turn(p, x.Guard.P.T.position); Turn(x.Guard.P, p.T.position); Encounters.Shout(p, Pick(Lines4.Report), 2, 3.6f, true); p.Gesture(1); break; }
                        if (x.Again <= 0 && !p.Moving) { x.Again = 1; var d = p.T.position - x.Guard.P.T.position; Send(x.G, Crowd.Beside(x.Guard.P.T.position, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 1.15f, x.G) ?? x.Guard.P.T.position, null); } break;
                    case Way.Tells:
                        if (x.T > 1.6f && x.T - dt <= 1.6f) { p.Gesture(7); Turn(p, _mode.Place); x.Guard.P.LookAt(_mode.Place + Vector3.up * 1.6f, 3); } // points at the player
                        if (x.T < 4) break; Encounters.Shout(x.Guard.P, Pick(Lines4.Heard), 0, 2.2f, true); var guard = x.Guard; x.Guard = null; Reports++; x.At = Way.Done; Crowd.Release(guard, false); if (_book.Saw(Me, Offence.Report) && !Come(Offence.Report, guard)) _owed = true; break;
                }
                if (x.At == Way.Done) { p.Speed = 1.15f; Close(x); _gripes.RemoveAt(i); }
            }
        }
        internal static bool Angry(int who) { foreach (var x in _gripes) if (x.Id == who && x.At < Way.Tells) return true; return false; }
        /// <summary>Talking to the angry person before the guard knows: a way to make up for it. True: that talk begins.</summary>
        internal static bool MakeUp(int who) { if (!On) return false; foreach (var x in _gripes) if (x.Id == who && x.At < Way.Tells && Encounters.Tell("guard.sorry", who)) { x.G.P.Stop(); x.G.Then = null; return true; } return false; }

        // ---- a guard has seen something

        private static bool Sees(Crowd.Member g, Vector3 at, float reach) { if (!Here(g) || g.P.Unseen && g.P.Pose == Pose.Sit) return false; var d = at - g.P.T.position; d.y = 0; float m = d.magnitude; return m < 3 || m < reach && Vector3.Dot(d, g.P.T.forward) > 0; }
        private static bool Watched(Vector3 at) { foreach (var g in Crowd.Everybody) if (g.JobNo != 0) { string job = Crowd.JobOf(g); if (job == "guard" && Sees(g, at, 15) || job == "boss" && Sees(g, at, 7)) return true; } return false; }
        /// <summary>Something that cannot be overlooked, or that a guard saw.</summary>
        internal static void Saw(Offence what, float amount = 1) { if (On && Floor && _book.Saw(Me, what, amount)) Come(what, null); }
        /// <summary>The player jumped on a table. True: a guard comes for it, so the noise itself does not count as well.</summary>
        internal static bool OnTable() { if (!On) return false; bool busy = _visit != null; Saw(Offence.Table); return !busy && _visit != null; }
        internal static void Bumped() { if (On && Watched(_mode.Place)) Saw(Offence.Bumping); }
        /// <summary>Somebody has told what I said. A guard comes as soon as one is free.</summary>
        internal static void Talked() { if (On && _book.Saw(Me, Offence.Report) && !Come(Offence.Report, null, true)) _owed = _owedWords = true; }
        private static bool _words, _owedWords;
        private static bool Come(Offence why, Crowd.Member guard, bool words = false)
        {
            if (_visit != null || !Floor || GuestMob.Hunted || Barred) return false; guard = guard != null && Here(guard) && !guard.Held && !InCast(guard) ? guard : Guard(_mode.Place); if (guard == null) return false; Crowd.Keep(guard); _visit = new Visit { G = guard, Why = why, Speed = guard.P.Speed }; guard.P.Speed = 1.75f; _why = why; _words = words; _told = false; return true;
        }
        private static void EndVisit() { var v = _visit; _visit = null; if (v != null && Here(v.G)) { v.G.P.Speed = v.Speed; if (v.G.P.Arms == Arms.Hip) v.G.P.Arms = Arms.Front; Crowd.Release(v.G, false); } }
        private static void Visiting(float dt)
        {
            var v = _visit; if (v == null) return; if (!Here(v.G) || !Floor || GuestMob.Hunted) { bool slips = v.Called && !v.Fled && !v.Talks && GuestMob.On && GuestMob.Where is MobPlace.CarPark or MobPlace.Washroom; EndVisit(); if (slips) { Hud.Toast("You left a guard standing", Pal.Lose); Judge(Manner.Plain); if (Barred) ShowOut(); } return; } v.T += dt; v.Again -= dt; var p = v.G.P; var me = _mode.Place; float far = Far(p.T.position, me);
            if (v.Talks) { if (Encounters.InPlay(p)) return; if (!_told) Told("left"); v = _visit; EndVisit(); if (Barred) ShowOut(); return; }
            if (Mayhem.Carried) v.Called = false; /* the house itself moved the player away from him */ if (!v.Called && far < 8) { v.Called = true; Encounters.Shout(p, Pick(v.Why == Offence.Running ? Lines4.Stop : Lines4.Call), 1, 2.2f); p.Gesture(8); }
            if (v.Called && !v.Fled && far > 13 && _mode.At == null) { v.Fled = true; v.Why = _why = Offence.WalkedOff; Hud.Toast("You left a guard standing", Pal.Lose); Judge(Manner.Plain); if (Barred) { EndVisit(); ShowOut(); return; } }
            if (v.T > (v.Fled ? 25 : 90)) { if (!v.Fled) Judge(Manner.Plain); EndVisit(); if (Barred) ShowOut(); return; }
            bool round = _mode.At != null && (_mode.At.Busy || !_mode.At.CanLeave); if (far < 2.1f)
            {
                if (p.Walking) { p.Stop(); v.G.Then = null; } Turn(p, me); if (p.Arms != Arms.Hip && !p.Moving) p.Arms = Arms.Hip; if (round || Encounters.Holds || Encounters.Running) { v.T = Mathf.Min(v.T, 40); return; } // the round first, and whoever else is talking
                if (v.Fled) { EndVisit(); return; } v.Talks = Encounters.Tell("guard.talk", Encounters.IdOf(p)); if (v.Talks) Talks++; return;
            }
            if (v.Again <= 0 && !p.Moving || v.Again < -2) { v.Again = far > 9 ? 1.6f : .8f; var d = p.T.position - me; var to = _mode.At != null ? Crowd.Beside(me, _mode.At.Root.eulerAngles.y + 120, 1.5f, v.G) : Crowd.Beside(me, _mode.Yaw, 1.25f, v.G); Send(v.G, to ?? me, null); }
        }
        /// <summary>From the talk: how it ended. sorry, plain, cheeky, left, none (he looks the other way), calm (the angry guest is), fight (warned inside a quarrel).</summary>
        internal static void Told(string how)
        {
            if (!On) return; LastTold = how; switch (how)
            {
                case "calm": foreach (var x in _gripes) if (Encounters.InPlay(x.G.P)) { x.What = AfterKick.Grumbles; x.At = Way.Decides; x.T = 0; } return;
                case "fight": _why = Offence.Fight; Judge(Manner.Plain, false); return; case "helped": _found = 1; return; case "misled": _found = -1; return; case "shrug": _found = 2; return;
                case "none": _told = true; return; case "left": _told = true; _why = Offence.WalkedOff; Judge(Manner.Cheeky); return; default: _told = true; Judge(how == "sorry" ? Manner.Sorry : how == "cheeky" ? Manner.Cheeky : Manner.Plain); return;
            }
        }
        /// <summary>One warning more. A fight has moved the bar already, so it only counts.</summary>
        private static void Judge(Manner how, bool bar = true)
        {
            var v = _book.Warn(Me, how); if (bar) GuestMob.Warned(v.Points, v.Number, v.Out); _signFor = -1; _sign = 3; Hud.Toast(v.Out ? "That was the last warning" : v.Number == 1 ? "Your first warning" : v.Number == 2 ? "Your second warning" : "Your third warning. The next one is the door", Pal.Lose, 5); Sound.Play("button_back", null, .5f); if (v.Out && !bar) ShowOut();
        }
        internal static bool Asks(string what) => what[0] == 'n' ? Mine_.Warnings == what[1] - '1' : what == "taken" ? Mine_.Warnings < 2 && UnityEngine.Random.value < .5f : what == "words" ? _why == Offence.Report && _words : _why.ToString().ToLowerInvariant() == what;

        // ---- shown out: the car park, or in a quiet house a page of our own

        private static void ShowOut()
        {
            Shown++; double from = Ms; if (_mode.At != null) { if (!_mode.At.CanLeave) { _later = true; return; } _mode.StandUp(); } Lap("out: stand up", from); from = Ms; _later = false; Encounters.Hush(); EndVisit(); _fade = 1; Lap("out: talk ends", from); from = Ms; Sound.Play("door", null, .8f); Lap("out: sound", from); from = Ms; if (GuestMob.On && GuestMob.Enter(MobPlace.CarPark)) { Lap("out: car park", from); return; } _outside = true; if (!GameRoot.Testing) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; } Hud.Quiet();
        }
        private static bool _later; private static string Clock(double minutes) { int s = Mathf.CeilToInt((float)minutes * 60); return s / 60 + ":" + (s % 60).ToString("00"); }
        /// <summary>The door stays shut for a while. True: not yet.</summary>
        internal static bool Shut() { if (!Barred) return false; Hud.Toast("The guard at the door shakes his head. " + Clock(Mine_.Barred) + " to go.", Pal.Gold, 3); return true; }
        /// <summary>The page outside of a quiet house. True: nothing else is drawn.</summary>
        internal static bool Outside(Ui ui, float dt)
        {
            if (!_outside || !On) return false; _book.Tick(Me, dt / 60, false); if (Floors.Now > 1) Floors.Slip(); float w = ui.W, h = ui.H; ui.Rect(0, 0, w, h, Pal.Hex("#0B0E18")); ui.Rect(0, h * .62f, w, h * .38f, Pal.Hex("#14141A")); ui.Circle(w * .84f, 170, 46, Pal.Hex("#E9E2C8")); ui.Circle(w * .84f + 18, 158, 42, Pal.Hex("#0B0E18"));
            ui.Center("In front of the door", w / 2, 110, 54, Pal.Gold, Face.Serif); Label(); ui.Center(Barred ? _signText : "The guard steps aside.", w / 2, 170, 26, Pal.Cream); if (ui.Button(w / 2 - 300, h - 230, 290, 90, "Go in", !Barred)) { _outside = false; Floors.SlipNow(); _mode.Put(World.Spawn.Pos, 0); if (!GameRoot.Testing) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; } Sound.Play("door", null, .6f); }
            if (ui.Button(w / 2 + 10, h - 230, 290, 90, "Leave", true, Act.Menu) && PauseMenu.MayGo()) { Session.Save(); GameRoot.Go("MenuMode"); } return true;
        }

        // ---- every frame

        private static double _ms, _most; private static string _mostWas = ""; private static int _n, _slow, _gc;
        internal static string Cost() { string s = $"SOAK COST guards {_ms / Mathf.Max(1, _n):0.0000} ms a frame, worst {_most:0.0} ms ({_mostWas}), {_n} frames, {_slow} above 2 ms; longest pieces: " + string.Join(", ", _laps.Select(l => $"{l.Key} {l.Value.most:0.0} (x{l.Value.n})")); _laps.Clear(); _slow = 0; _ms = _most = 0; _n = 0; return s; }
        public static void Tick(Ui ui, float dt)
        {
            if (!On || dt <= 0) return; double from = Ms; try { Step(dt); } catch (Exception e) { Debug.LogError("FAILED guards: " + e); Drop(); }
            if (_fade > 0) { _fade -= dt * .8f; ui.Rect(0, 0, ui.W, ui.H, new Color(0, 0, 0, Mathf.Clamp01(_fade))); } if (!GuestMob.On) Sign(ui, 26, Session.Debt > 0 ? 134 : 100); if (!GameRoot.Testing) return; double t = Ms - from; _ms += t; _n++; if (t > 2) _slow++; int gc = GC.CollectionCount(0); if (t > _most) { _most = t; _mostWas = (gc != _gc ? "memory cleaned up, " : "") + (_scene != null ? "scene " + _scene.Kind : "") + " " + Now + " angry " + _gripes.Count; } _gc = gc;
        }
        private static void Step(float dt)
        {
            if (PauseMenu.IsOpen || GuardTest.Hold) return; FrontDoor.Tick(dt); double from = Ms; Crowd.Search(1200); Lap("search", from); _book.Tick(Me, dt / 60, Floor); if (_later && _mode.At == null | _mode.At?.CanLeave == true) ShowOut(); if (_gripes.Count > 0) Gripes(dt); Visiting(dt); if (!Floor) { if (_scene != null) EndScene(); return; } Scenes(dt);
            if ((_beat -= dt) > 0) return; _beat = .2f; if (_owed && (Barred || Come(Offence.Report, null, _owedWords))) _owed = _owedWords = false; /* a report is not forgotten because every guard had his hands full */ if (_mode.At == null && _mode.Me.Sprinting > .5f && _visit == null && Watched(_mode.Place)) Saw(Offence.Running, .2f);
        }
        /// <summary>The mob has the screen (the car park, a talk): people walk on and the time for the door goes by.</summary>
        internal static void Wait(float dt) { if (!On || dt <= 0) return; try { Step(dt); } catch (Exception e) { Debug.LogError("FAILED guards: " + e); Drop(); } }
        private static void Label() { var s = Mine_; int key = s.Barred > 0 ? 100000 + Mathf.CeilToInt((float)s.Barred * 60) : s.Warnings * 1000 + Mathf.CeilToInt((float)s.Left * 60); if (key == _signFor) return; _signFor = key; _signText = s.Barred > 0 ? "They let you in again in " + Clock(s.Barred) : "Warning " + s.Warnings + ", forgotten in " + Clock(s.Left); }
        /// <summary>The small sign under the danger bar; gives its height. The text is made once a second.</summary>
        internal static float Sign(Ui ui, float x, float y)
        {
            if (!On || _outside || Mine_.Warnings == 0 && Mine_.Barred <= 0) return 0; Label(); _sign = Mathf.Max(0, _sign - Time.deltaTime); int n = Mathf.Max(1, Mine_.Warnings); var c = Mine_.Barred > 0 || n >= 3 ? Pal.Lose : n == 2 ? Pal.Hex("#F08A3C") : Pal.Gold; ui.Round(x, y, 300, 34, 10, Pal.Glass); if (_sign % .6f > .3f) ui.Outline(x, y, 300, 34, 10, c);
            for (int i = 0; i < 3; i++) ui.Circle(x + 18 + i * 14, y + 17, 4.5f, i < Mine_.Warnings ? c : new Color(.3f, .27f, .24f)); ui.Text(_signText, x + 58, y + 5, 19, Pal.Cream); return 42;
        }
    }
}
