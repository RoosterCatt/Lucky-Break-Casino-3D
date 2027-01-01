using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using Casino.Mob;
using Casino.Net;
using UnityEngine;
using MobPlace = Casino.Mob.Place;

namespace Lbc
{
    /// <summary>The house listens, with recorded sentences instead of a microphone: $env:LBC_ARGS = '-words "folder with list.json and wav"', quick.ps1 -Net "host,words,300;join,words,300". Without the files of Vosk it checks the written chat alone.</summary>
    public static partial class NetTest
    {
        private sealed class WavMouth : Voice.IMouth
        {
            public static readonly Queue<short[]> Say = new Queue<short[]>(); private double _at = -1; private short[] _now; private int _i; public static bool Busy; public bool Alive => true; public void Close() { }
            public bool Next(short[] piece, out int lost)
            {
                lost = 0; double now = Voice.Clock(); if (_at < 0 || now - _at > 1) _at = now - .04; if (now < _at + .04) return false; _at += .04; Array.Clear(piece, 0, piece.Length); if (_now == null && Say.Count > 0) { _now = Say.Dequeue(); _i = 0; } Busy = _now != null || Say.Count > 0; if (_now == null) return true;
                int n = Math.Min(piece.Length, _now.Length - _i); Array.Copy(_now, _i, piece, 0, n); if ((_i += n) >= _now.Length) _now = null; return true;
            }
        }
        private static short[] Wav(string f) { var b = File.ReadAllBytes(f); int i = 12; while (i + 8 < b.Length && System.Text.Encoding.ASCII.GetString(b, i, 4) != "data") i += 8 + BitConverter.ToInt32(b, i + 4); int n = Math.Min(BitConverter.ToInt32(b, i + 4), b.Length - i - 8) / 2; var s = new short[n]; Buffer.BlockCopy(b, i + 8, s, 0, n * 2); return s; }
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)] private struct Mem { public uint Cb, Faults; public UIntPtr PeakSet, Set, A, B, C, D, Private, PeakPrivate; }
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] private static extern bool K32GetProcessMemoryInfo(IntPtr p, out Mem m, uint size); [System.Runtime.InteropServices.DllImport("kernel32.dll")] private static extern IntPtr GetCurrentProcess();
        private static double Mb() { K32GetProcessMemoryInfo(GetCurrentProcess(), out var m, (uint)System.Runtime.InteropServices.Marshal.SizeOf<Mem>()); return m.Private.ToUInt64() / 1048576.0; }
        private static float _wStop; private static IEnumerator WStops() { while (true) { _wStop = Mathf.Max(_wStop, Time.unscaledDeltaTime); yield return null; } } private static string WStop() { float s = _wStop; _wStop = 0; return $"longest stop of the picture {s * 1000:0} ms"; }

        private static List<string[]> _wList; private static string _wDir; private static int _wNext; private static double _wSaid;
        private static string WSync(string w) { string d = Path.Combine(GameRoot.Arg("-out"), "..", "sync"); Directory.CreateDirectory(d); return Path.Combine(d, GameRoot.Arg("-netport") + "_w_" + w); }
        private static IEnumerator WBoth(string w, float most = 60) { File.WriteAllText(WSync(w + "_" + _role), ""); string o = WSync(w + "_" + (_role == "host" ? "join" : "host")); double t = Now + most; while (Now < t && Friends.On && !File.Exists(o)) yield return Rest(.1f); if (!File.Exists(o)) Bad("the other one did not come to: " + w); }
        /// <summary>Host looks for a place with these ears; both read it from a file.</summary>
        private static IEnumerator WPlace(string w, Func<Vector3, List<Ear>, bool> good, Action<Vector3?> with)
        {
            string f = WSync("at_" + w); if (_role == "host") { string s = "none"; for (int i = 0; i < 20 && s == "none"; i++) { foreach (var p in WSpots()) if (good(p, GuestMob.Near(p + Vector3.up * 1.62f))) { s = Mathf.RoundToInt(p.x * 100) + " " + Mathf.RoundToInt(p.z * 100); break; } if (s == "none") yield return Rest(1); } File.WriteAllText(f + "x", s); File.Move(f + "x", f); }
            double t = Now + 60; while (Now < t && !File.Exists(f)) yield return Rest(.1f); var v = File.Exists(f) ? File.ReadAllText(f).Split(' ') : new[] { "none" }; if (v.Length < 2) { Note("no place found for: " + w); with(null); } else with(new Vector3(int.Parse(v[0]) / 100f, 0, int.Parse(v[1]) / 100f));
        }
        private static bool WDealer(Ear e) => e.Observer != 0 && GuestMob.Mob.Observers.Any(o => o.Id == e.Observer && o.Kind == EyeKind.Dealer);
        private static IEnumerable<Vector3> WSpots() { for (float x = -22; x <= 22; x += .7f) for (float z = -26; z <= 26; z += .7f) { var p = new Vector3(x, 0, z); if (VIn(p) && World.Free(p)) yield return p; } }
        /// <summary>Says one recorded sentence with the key held, as a player would.</summary>
        private static IEnumerator WSay(short[] s) { Ui.RobotHeld.Add(Keys.Of(Act.Speak).Now[0]); yield return Rest(.15f); WavMouth.Say.Enqueue(s); WavMouth.Busy = true; while (WavMouth.Busy && Friends.On) yield return null; Ui.RobotHeld.Clear(); _wSaid = Now; }
        private static short[] WBad() { while (true) { _wNext++; var x = _wList[_wNext % _wList.Count]; if (x[0] == "p" && x[2] == "3" && x[3] != x[1]) return Wav(Path.Combine(_wDir, "wav", "Zira-" + _wNext % _wList.Count + ".wav")); } }
        /// <summary>Talks about cheating until somebody has heard it (the rules let luck decide), by voice or in writing.</summary>
        private static IEnumerator WHeard(bool write, string what) { double from = 0; WStop(); for (int i = 0; i < 14 && !GuestMob.Whispered; i++) { if (write) { var l = Phrases.Voice.Where(p => p.Serious == 3).ToList(); FriendsUi.Say("hey, " + l[_wNext++ % l.Count].Phrase + "!"); _wSaid = Now; } else yield return WSay(WBad()); from = _wSaid; double t = Now + 2; while (Now < t && !GuestMob.Whispered) yield return null; } Check(GuestMob.Whispered, $"{what}: somebody has heard it, {Now - from:0.00} s after the last word, {GuestMob.WhisperLeft:0} s left"); Note(what + ", while speaking: " + WStop()); }
        private static IEnumerator WStand(Vector3? p, bool me) { if (me && p is Vector3 at) { Guest.Set(at, 0); yield return Rest(2); } else yield return Rest(2); }

        private static IEnumerator WordsAll(bool host, int port)
        {
            Application.targetFrameRate = 60; GuestMob.TestOn = true; _wDir = GameRoot.Arg("-words"); _wList = new List<string[]>(); foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(Path.Combine(_wDir, "list.json")), "\\[\"([^\"]*)\", \"([^\"]*)\", \"?([^\", ]*)\"?, \"([^\"]*)\"\\]")) _wList.Add(Enumerable.Range(1, 4).Select(i => m.Groups[i].Value).ToArray()); Note(_wList.Count + " sentences; the game lies in " + Application.dataPath);
            Voice.TestMouth = () => new WavMouth(); QueryPerformanceFrequency(out long per); _perSecond = per; Voice.Clock = VClock; Options.VoiceMode = 1; Options.VoiceWords = false; if (host) { string no = Friends.Open("Ruby", 5, "secret", port, IPAddress.Loopback); if (no != null) { Bad(no); yield break; } } else { yield return Rest(5); Friends.Join("127.0.0.1", port, "secret", "Vance", 2); }
            yield return Until(() => Friends.On && GameRoot.Mode is GuestMode && Friends.Me.Players.Count == 2 && GuestMob.On, 90, "two players and the mob"); if (!Friends.On || !GuestMob.On) { Bad("no house"); yield break; } Encounters.SetLevel(0); GuestMob.TestTold(); yield return Rest(6); yield return WBoth("in"); GameRoot.I.StartCoroutine(WStops()); _wNext = host ? 0 : 30;

            // loading: time, memory, pictures
            yield return Rest(.5f); WStop(); yield return Rest(5); double mb = Mb(); Note("before loading: " + WStop() + $", {mb:0} MB"); Check(!Words.Ready, "off: nothing is loaded"); Options.VoiceWords = true; yield return Until(() => Words.Ready || Words.Broken, 30, "the words are loaded or given up"); yield return Rest(1); bool can = Words.Ready; Note($"LOAD {(can ? "ready" : "broken")} in {Words.LoadMs:0} ms, {Mb() - mb:0} MB more, {WStop()}"); yield return WBoth("loaded"); if (GameRoot.Arg("-nowords") != null) Check(Words.Broken && Voice.MicOpen, "files missing: the voice goes on"); else Check(can, "ready");
            if (can && host)
            {
                Words.Deaf = true; int heard = 0, bad = 0, n = 0, no = 0; string missed = ""; double ms = Words.HearMs, sp = Words.Speech; bool done = false; var t = new System.Threading.Thread(() => { try { foreach (string who in new[] { "David", "Zira" }) for (int i = 0; i < _wList.Count; i++) { int f = Words.Found; var s = Wav(Path.Combine(_wDir, "wav", who + "-" + i + ".wav")); var piece = new short[640]; for (int k = 0; k + 640 <= s.Length; k += 640) { Array.Copy(s, k, piece, 0, 640); Words.Hear(piece, 640); } Words.Pause(); bool hit = Words.Found > f; if (_wList[i][0] == "p") { n++; if (hit) heard++; else missed += who + "-" + i + " " + _wList[i][3] + "; "; } else { no++; if (hit) bad++; } } } catch (Exception e) { missed = e.ToString(); } done = true; }); t.Start(); while (!done) yield return null;
                Note($"COUNT heard {heard} of {n}, false {bad} of {no}; missed: {missed}"); Note($"COUNT processor {(Words.HearMs - ms) / (Words.Speech - sp) / 10:0.0} % of one core while speaking, {Words.Speech - sp:0} s of speech, {WStop()}"); Check(heard >= 205, "as many as in words.md"); yield return Rest(1); Words.Deaf = false;
            }
            yield return WBoth("counted", 240);

            // places
            Vector3? staff = null, guest = null, none = null, wall = null; yield return WPlace("staff", (p, l) => l.Any(e => e.Distance < 3.2 && WDealer(e)) /* waitresses and guards walk away again */, v => staff = v); yield return WPlace("guest", (p, l) => l.Count > 0 && l.All(e => e.Guest != 0) && l[0].Distance < 1.8, v => guest = v); yield return WPlace("none", (p, l) => l.Count == 0 && !Crowd.Everybody.Any(g => g.P.Go != null && (g.P.T.position - p).sqrMagnitude < 64), v => none = v);
            yield return WPlace("wall", (p, l) => l.Count == 0 && GuestMob.Mob.Observers.Any(o => o.Kind == EyeKind.Dealer && new Vector2((float)o.X - p.x, (float)o.Z - p.z).magnitude < 3.5f), v => wall = v); Check(staff != null && none != null, "places to stand");
            bool mine(int k) => host == (k == 0);

            for (int who = can ? 1 : 2; who < 2; who++)
            {   // the friend speaks: nobody near, a wall between, setting off
                int a = GuestMob.SpokenNew; yield return WStand(none, mine(1)); if (mine(1)) { for (int i = 0; i < 4; i++) { yield return WSay(WBad()); yield return Rest(1.2f); Check(!GuestMob.Whispered, "nobody near, nobody heard it"); } Note($"through the mouth: {GuestMob.SpokenNew - a} of 4 found"); Check(GuestMob.SpokenNew - a >= 3, "the sentences go through the mouth"); } yield return WBoth("s1");
                if (wall != null) { yield return WStand(wall, mine(1)); if (mine(1)) for (int i = 0; i < 3; i++) { yield return WSay(WBad()); yield return Rest(1.2f); Check(!GuestMob.Whispered || GuestMob.Mob.WhisperOf(GuestMob.Me)?.Name != "The dealer", "a wall between, the dealer behind it heard nothing"); if (GuestMob.Whispered) { Note("somebody walked up: " + GuestMob.Mob.WhisperOf(GuestMob.Me)?.Name); break; } } if (mine(1)) yield return Until(() => GuestMob.Mob.WhisperOf(GuestMob.Me) == null, 30, "nobody listens any more"); } yield return WBoth("s2a"); yield return WGuards(mine(1)); yield return WBoth("s2");
                if (mine(1)) { Options.VoiceWords = false; yield return Rest(.5f); double before = Mb(); a = GuestMob.SpokenNew; yield return WStand(staff, true); for (int i = 0; i < 3; i++) yield return WSay(WBad()); yield return Rest(1); Check(GuestMob.SpokenNew == a && !GuestMob.Whispered && !Words.Ready, $"setting off: nobody listens, memory now {Mb():0} MB"); Options.VoiceWords = true; yield return Until(() => Words.Ready, 20, "on again"); } yield return WBoth("s3");
            }
            for (int who = 1; who >= 0; who--)
            {
                string w = who == 0 ? "host" : "friend"; bool me = mine(who);
                // staff: an excuse, by the button
                yield return WStand(staff, me); if (me) { yield return WHeard(!can, w + " near staff"); WStop(); yield return WFace(); yield return Picture("words_" + w + "_staff"); string l = GuestMob.LastReply; Check(Press("\"I count sheep"), "the button of an excuse"); yield return Click(); yield return Until(() => GuestMob.On && GuestMob.Mob.WhisperOf(GuestMob.Me) == null, 5, "the excuse is given"); yield return Rest(1); Note("answer: " + GuestMob.LastReply); } yield return WBoth("t1" + who);
                yield return WGuards(me); yield return WBoth("t1b" + who, 90);
                // a guest: walks off
                if (guest != null) { yield return WPlace("guest" + who, (p, l) => l.Count > 0 && l.All(e => e.Guest != 0) && l[0].Distance < 1.8, v => guest = v); yield return WStand(guest, me); if (me) { yield return WHeard(!can, w + " near a guest"); yield return WFace(); yield return Picture("words_" + w + "_guest"); if (none != null) Guest.Set((guest.Value - none.Value).magnitude > 12 ? none.Value : staff.Value, 0); yield return Until(() => GuestMob.Mob.WhisperOf(GuestMob.Me) == null, 5, "walked off"); } }
                yield return WBoth("t2" + who, 90); yield return WGuards(me); yield return WBoth("t3" + who, 90);
                // written, and nothing is done about it: told, a guard comes
                yield return WStand(staff, me); if (me) { double danger = GuestMob.Mob.Danger(GuestMob.Me); yield return WHeard(true, w + " in writing near staff"); int again = GuestMob.SpokenNew; FriendsUi.Say("counting cards"); FriendsUi.Say("counting cards!"); Check(GuestMob.SpokenNew <= again + 1, "the same phrase counts once"); yield return Until(() => GuestMob.Mob.WhisperOf(GuestMob.Me) == null, 30, "the time runs out"); yield return Rest(1); Note($"danger {danger:0.0} -> {GuestMob.Mob.Danger(GuestMob.Me):0.0}"); yield return Until(() => host ? Encounters.Holds : GuestMob.GuardWaits, 60, "a guard comes and asks"); yield return Rest(.5f); yield return Picture("words_" + w + "_guard"); danger = GuestMob.Mob.Danger(GuestMob.Me); for (int i = 0; i < 30 && WGuardHere(); i++) { WAnswer(); yield return Rest(1); } yield return Rest(1); Note($"after the guard: danger {danger:0.0} -> {GuestMob.Mob.Danger(GuestMob.Me):0.0}, place {GuestMob.Where}"); } yield return WBoth("t4" + who, 180);
            }
            yield return WGuards(host); if (host && GuestMob.Where == MobPlace.Floor) { var s = GameRoot.Stations.First(x => x.Plot.kind == "blackjack" && World.FloorOf(x.Plot.Pos.x) == 0); Guest.StandBefore(s); yield return Rest(.5f); Guest.SitAt(s, 0); yield return Rest(2); yield return WHeard(true, "on a chair at a table"); yield return WFace(); yield return Picture("words_seat"); Check(Press("\"You must be thirsty"), "the button on a chair"); yield return Click(); yield return Until(() => GuestMob.Mob.WhisperOf(GuestMob.Me) == null, 5, "a drink for the dealer"); Guest.StandUp(); } yield return WBoth("seat", 120);
            if (host) { Note($"at the host: heard {GuestMob.WhispersBegun}, told {GuestMob.WhispersTold}, forgotten {GuestMob.WhispersOver}, walked {GuestMob.WhispersWalked}"); Options.Show("Voice"); PauseMenu.Demo("settings"); yield return Rest(.7f); yield return Picture("words_settings"); PauseMenu.Demo(""); } Check(GuestMob.Errors == 0, "no errors of the mob"); Note("at the end: " + WStop() + $", {Mb():0} MB, real microphones {Voice.RealMics}"); Check(Voice.RealMics == 0, "no real microphone"); yield return WBoth("end"); yield return Rest(host ? 4 : 0); Friends.Stop(); yield return Rest(1); Check(!Words.Ready, "after leaving nothing is loaded");
        }
        private static IEnumerator WFace() { yield return Rest(1.3f); if (GuestMob.HeardAt is Vector3 h && Guest.At == null) { var d = h - Guest.Place; Guest.Set(Guest.Place, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg); } yield return Rest(.5f); Check(GuestMob.HeardAt != null, "it is known who has heard it"); }
        /// <summary>After a report: waits whether a guard comes, and says sorry.</summary>
        private static IEnumerator WGuards(bool me) { for (int i = 0, calm = 0; i < 90 && calm < 22; i++) { if (me && WGuardHere()) { WAnswer(); calm = 0; } else if (Friends.Host != null && Friends.Me.Players.Any(p => Lbc.Guards.FarBusy(p.Id))) calm = 0; /* still on his way to the friend */ else calm++; yield return Rest(1); } }
        private static bool WGuardHere() => Friends.Remote ? GuestMob.GuardWaits : Lbc.Guards.Now != "" || Encounters.Holds;
        private static void WAnswer() { if (Friends.Remote) { GuestMob.GuardSay(Manner.Sorry); return; } if (Encounters.Holds) Encounters.Act("reply", 0); }
    }
}
