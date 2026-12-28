using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Casino.Core;
using Casino.Manager;
using Casino.Mob;
using UnityEngine;

namespace Lbc
{
    /// <summary>Running the house for the Boss: the rules are FamilyGame (Casino.Mob), this is its life inside owner mode: begin, tick, save, switch off.
    /// All commands go through <see cref="Order"/> with the number of the owner who gives them; several owners on one family are possible later.</summary>
    public sealed partial class OwnerMode
    {
        /// <summary>In test runs the family is off, so that the checks of the owner mode see the owner mode; FamilyTest switches it on.</summary>
        public static bool FamilyInTests;
        private const int Boss = 1; private FamilyGame _fam; private FamilyHouse _under; private bool _invite, _justSaved; private string _morning = ""; private int _version, _savedVersion = -1, _heard; private string _famText; private Task<string> _writer; private static bool _keysReady;
        private readonly HashSet<int> _open = new HashSet<int>(); // visitors whose file the owner has opened himself
        private readonly List<(string text, Color c, float at)> _told = new List<(string, Color, float)>();
        private bool FamilyCard => _fam?.Card != null && _g.PendingDecision == null && _g.Phase != GamePhase.Closed && _g.Phase != GamePhase.Lost;
        private bool FamilyOver => _fam != null && _fam.Ending != FamilyEnding.None && _g.Phase != GamePhase.Closed && _g.Phase != GamePhase.Lost;
        private bool FamilyStops => _invite || FamilyCard || FamilyOver || _writer != null || _justSaved;

        // ---- begin and end

        private void FamilyBegin()
        {
            FamilyEnd(); if (GameRoot.Testing && !FamilyInTests) return; if (!_keysReady) { _keysReady = true; Keys.Ready(Act.Cameras, Act.Security); } var s = Saves.House; if (s == null || s.Mob == "quiet") return;
            if (s.State.TryGetValue("family", out string text) && text != "") FamilyLoad(text); else if (_g.Day == 1 && _g.Phase == GamePhase.Preparing) FamilyNew(s.Mob == "light"); else _invite = true;
        }
        private void FamilyLoad(string text)
        {
            var under = new FamilyHouse(_g); try { FamilyUse(FamilyGame.Load(text, under), under); under.Seat(_fam); _famText = text; _savedVersion = _version; }
            catch (Exception e) { Debug.LogException(e); _fam = null; SaveFile.Notes.Add("The family of \"" + Saves.House.Name + "\" can not be read. Nothing was changed; the house runs without it."); }
        }
        private void FamilyNew(bool light) { var under = new FamilyHouse(_g); FamilyUse(FamilyGame.New(GameRoot.Testing ? new SeededRng(11) : (IRng)new SecureRng(), under, light), under); }
        private void FamilyUse(FamilyGame f, FamilyHouse under) { _fam = f; _under = under; _version++; _heard = f.News.Count > 0 ? f.News[f.News.Count - 1].Number : 0; _g.CardAnswered += FromCard; }
        private void FromCard(CardAnswer a) { if (_fam == null) return; Still(); _fam.FromHouse(a.Respect, a.Law); _version++; }
        private void FamilyEnd() { Still(); _writer = null; if (_g != null) _g.CardAnswered -= FromCard; CameraOff(); foreach (var m in _men.Values) m.P.Remove(); _men.Clear(); _fam = null; _under = null; _invite = _justSaved = false; _morning = ""; _desk = Desk.None; _who = _man = 0; _open.Clear(); _told.Clear(); _said = ""; _sending = 0; _famText = null; _savedVersion = -1; }
        /// <summary>Full, light or off for this house, at any time. Off keeps the family in the save as it is.</summary>
        private void FamilySwitch(string to)
        {
            var s = Saves.House; string text = _fam != null ? FamilyText() : s.State.TryGetValue("family", out var t) ? t : ""; s.Mob = to; if (_fam != null) { if (to == "quiet") _under.Clear(_fam); s.State["family"] = text; }
            if (to != "quiet" && text != "") { var d = FamilyLight(text, to == "light"); s.State["family"] = d; } if (to == "quiet") FamilyEnd(); else { FamilyEnd(); if (s.State.TryGetValue("family", out t) && t != "") FamilyLoad(t); else FamilyNew(to == "light"); _desk = Desk.Office; } Save();
        }
        /// <summary>"The mob" on the page Settings: in owner mode it shows and changes the house that is being played.</summary>
        internal static int MobHere(int usual) { int i = GameRoot.Mode is OwnerMode && Saves.House != null ? Array.IndexOf(Options.Mobs, Saves.House.Mob) : usual; return i < 0 ? 0 : i; }
        internal static void MobChange(string to) { if (GameRoot.Mode is OwnerMode o && o._g != null && Saves.House != null && Saves.House.Mob != to && (!GameRoot.Testing || FamilyInTests)) { o.FamilySwitch(to); o._desk = Desk.None; } }
        /// <summary>The save is a flat list of names and texts; light is one of them.</summary>
        private static string FamilyLight(string text, bool light) { var d = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(text); string key = d.Keys.FirstOrDefault(k => k.TrimStart('.') == "Light"); if (key == null) return text; d[key] = light ? "True" : "False"; return System.Text.Json.JsonSerializer.Serialize(d); }

        // ---- every frame

        /// <summary>First thing in a frame. The text for the automatic save is written by a helper thread while the game holds its breath for a frame or two.</summary>
        private void FamilyFrame(float dt)
        {
            _justSaved = false; if (_fam == null) return; FamilyClock.Frame(); FamilyClock.Begin();
            if (_writer != null) { if (_writer.IsCompleted) { _famText = _writer.Result; _savedVersion = _version; _writer = null; _justSaved = true; _saveT = 1000; } } else if (_saveT > 149 && _savedVersion != _version) { var f = _fam; _writer = Task.Run(() => f.Save()); }
            for (int i = 0; i < _fam.News.Count; i++) { var n = _fam.News[i]; if (n.Number <= _heard) continue; _heard = n.Number; if (n.Icon == Icon.Note || n.Text.StartsWith("You, about ")) continue; bool big = n.Icon == Icon.Star || n.Icon == Icon.Fire || n.Icon == Icon.Badge || n.Icon == Icon.Envelope || n.Icon == Icon.Face; _told.Add((n.Text, big ? Pal.Gold : Pal.Cream, 0)); if (big) Sound.Play("blip", null, .5f); } while (_told.Count > 2) _told.RemoveAt(0);
            if (!Quiet) for (int i = _told.Count - 1; i >= 0; i--) { var t = _told[i]; t.at += dt; if (t.at > 10) _told.RemoveAt(i); else _told[i] = t; } FamilyClock.End("news");
        }
        private void FamilyTick(double minutes)
        {
            if (_fam == null) return; FamilyClock.Begin(); bool moves = _g.Phase == GamePhase.Open ? minutes > 0 || !_fam.IsOpen : _fam.IsOpen; if (moves) { Still(); string r = _under.Follow(_fam, minutes); _version++; if (r != null) { _morning = r; _who = 0; } } FamilyClock.End("rules");
        }
        /// <summary>Waits for the writing thread; nothing may change while it reads.</summary>
        private void Still() { if (_writer == null) return; _writer.Wait(); _famText = _writer.Result; _savedVersion = _version; _writer = null; }
        private string FamilyText() { Still(); if (_savedVersion != _version) { _famText = _fam.Save(); _savedVersion = _version; } return _famText; }
        private void FamilyKeep(SaveSlot s) { if (_fam != null) s.State["family"] = FamilyText(); }

        /// <summary>One command of an owner. Shows what the family says to it.</summary>
        private bool Order(Func<int, Reply> what, bool quiet = false) { if (_fam == null) return false; Still(); var r = what(Boss); _version++; _dirty = true; if (!quiet) { Sound.Play(r.Ok ? "register" : "button_back", null, .5f); if (!string.IsNullOrEmpty(r.Message)) Say(r.Message, r.Ok ? Pal.Gold : Pal.Lose); } return r.Ok; }

        private static readonly string[] Words = { "< Camera", "Camera >", "+", "-", "Follow", "Back", "x", "Look by camera", "Honoured guest", "Sure?", "Office", "People", "Security", "Business", "Files", "Ways out", "Family", "Cameras", "Full", "Light", "Off", "Put in $100", "Put in $500", "Put in $2,000", "Fill up", "Take $500", "Take $2,000", "Put $500 back", "Put all back", "Raise", "Let go", "Send to", "Vault", "Hire", "Looking for work", "Camera" };
        /// <summary>Behind the loading picture: Mono translates every function at its first call, which would stop the picture later.</summary>
        public static System.Collections.IEnumerator FamilyWarm()
        {
            const BindingFlags all = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly; var w = System.Diagnostics.Stopwatch.StartNew(); double busy = 0, sum = 0; int n = 0; var types = typeof(FamilyGame).Assembly.GetTypes().Where(t => t.Name != "CatAndMouse").Concat(new[] { typeof(FamilyHouse), typeof(FamilyClock), typeof(OwnerMode), typeof(PlaceWays), typeof(PlaceModels), typeof(PlaceLamps) }).Concat(typeof(ManagerGame).Assembly.GetTypes().Where(t => t.Assembly != typeof(FamilyGame).Assembly)).Concat(typeof(OwnerMode).GetNestedTypes(all)).ToList();
            foreach (var t in types) { if (t.ContainsGenericParameters || t.IsInterface) continue; w.Restart(); try { foreach (var m in t.GetMethods(all)) if (!m.IsAbstract && !m.ContainsGenericParameters && m.GetMethodBody() != null) { m.MethodHandle.GetFunctionPointer(); n++; } System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(t.TypeHandle); } catch (Exception e) { Debug.LogWarning("Family, not made ready: " + t.Name + ", " + e.Message); } sum += w.Elapsed.TotalMilliseconds; if ((busy += w.Elapsed.TotalMilliseconds) > 20) { busy = 0; yield return null; } }
            foreach (Face f in Enum.GetValues(typeof(Face))) { if ((int)f < 4) { Long("a", 20, f); Unit(f); } yield return null; } Fonts.Get(Face.Text).TryAddCharacters("\u00E9\u2026"); Fonts.Get(Face.Serif).TryAddCharacters("\u00E9\u2026"); foreach (var g0 in Gears) { FamilyGame.Of(g0); }
            /* the lines of the screen, and the words on them: made now, not when the camera view opens */ var ui = GameRoot.Ui; for (int n2 = 60; n2 <= 300; n2 += 60) { ui.Begin(1920, 1080, false); for (int i = 0; i < n2; i++) ui.Rect(0, 0, 1, 1, Color.clear); ui.Begin(1920, 1080, false); for (int i = 0; i < n2; i++) ui.Text(" ", 0, 0, 20); ui.End(); yield return null; }
            foreach (var m in Measures) { var o = FamilyGame.Of(m); Ui.Width(o.Name, 20, Face.Bold); Long(o.Hint, 17); } foreach (string t in Words) Ui.Width(t, 20, Face.Bold); yield return null;
            w.Restart(); var house = new StandInHouse(); var g = FamilyGame.New(new SeededRng(3), house); while (g.Card != null) if (g.Card.Over) g.CloseCard(1); else g.AnswerCard(1, g.CardOptions[0].Index); g.OpenNight(); for (int i = 0; i < 40; i++) g.Tick(10); foreach (var v in g.Visitors.ToList()) { g.Evidence(v.Id); g.Do(1, v.Id, Measure.Drinks); } string text = g.Save(); yield return null; g = FamilyGame.Load(text, house); g.CloseNight(); var ways = g.WaysOut.Count; if (GameRoot.Testing) Debug.Log($"SOAK COST family: {n} functions made ready while loading, {sum:0} ms, one night {w.Elapsed.TotalMilliseconds:0} ms");
        }
    }

    /// <summary>What the family costs, part by part. Only in test runs.</summary>
    internal static class FamilyClock
    {
        private sealed class Part { public double Sum, Worst; public int N, Over; } private static readonly Dictionary<string, Part> _parts = new Dictionary<string, Part>(); private static readonly System.Diagnostics.Stopwatch _w = new System.Diagnostics.Stopwatch(); private static double _frame, _own, _sum, _worst, _cpu, _perMs; private static int _frames, _over, _overOwn, _gc; private static string _in = "", _peaks = "";
        // the time on the clock and the work of this thread: when they differ, another program had the processor
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] private static extern bool QueryThreadCycleTime(IntPtr thread, out ulong cycles); [System.Runtime.InteropServices.DllImport("kernel32.dll")] private static extern IntPtr GetCurrentThread();
        private static double Cpu() { ulong c = (ulong)System.Diagnostics.Stopwatch.GetTimestamp(); if (Keys.Windows) QueryThreadCycleTime(GetCurrentThread(), out c); return c / _perMs; }
        private static void Calibrate() { _perMs = 1; double best = 1; for (int k = 0; k < 5; k++) { var w = System.Diagnostics.Stopwatch.StartNew(); double c = Cpu(); while (w.Elapsed.TotalMilliseconds < 5) { } best = Math.Max(best, (Cpu() - c) / w.Elapsed.TotalMilliseconds); } _perMs = best; }
        public static void Begin() { if (!GameRoot.Testing) return; if (_perMs == 0) Calibrate(); _gc = GC.CollectionCount(0); _cpu = Cpu(); _w.Restart(); }
        public static void End(string what) { if (!GameRoot.Testing) return; double ms = _w.Elapsed.TotalMilliseconds, own = Cpu() - _cpu; if (!_parts.TryGetValue(what, out var p)) _parts[what] = p = new Part(); p.N++; p.Sum += ms; if (ms > p.Worst) p.Worst = ms; if (ms > 3) p.Over++; _frame += ms; _own += own; if (ms > .7) _in += $" {what} {ms:0.0} (own {own:0.0}){(GC.CollectionCount(0) > _gc ? " with memory clean-up" : "")}"; }
        public static void Frame() { if (!GameRoot.Testing) return; _frames++; _sum += _frame; if (_frame > _worst) _worst = _frame; if (_own > 3) _overOwn++; if (_frame > 3) { _over++; if (_peaks.Length < 1200) _peaks += $" [{_frames}:{_in}]"; } _frame = _own = 0; _in = ""; }
        public static void Reset() { _parts.Clear(); _frames = _over = _overOwn = 0; _sum = _worst = _frame = _own = 0; _peaks = ""; }
        public static string Report() => $"{_frames} pictures, mean {_sum / Math.Max(1, _frames):0.000} ms, worst {_worst:0.0}, above 3 ms {_over} ({_overOwn} by own work); " + string.Join(", ", _parts.OrderByDescending(p => p.Value.Sum).Select(p => $"{p.Key} {p.Value.Sum / Math.Max(1, _frames):0.000}/{p.Value.Worst:0.0}")) + (_peaks != "" ? "; peaks" + _peaks : "");
    }
}
