using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using Casino.Net;
using UnityEngine;
using MobPlace = Casino.Mob.Place;

namespace Lbc
{
    /// <summary>Speaking together with made-up voices: quick.ps1 -Net "host,voice,60;join,voice,60;third,voice,60". Every mouth says a syllable at the same moments of the computer's own clock,
    /// which all copies share, so each ear can tell how late it hears. No microphone is opened and no loudspeaker gets a sound.</summary>
    public static partial class NetTest
    {
        /// <summary>A mouth from code: a deep tone with overtones, 250 ms at the beginning of every second, else nothing.</summary>
        private sealed class MadeMouth : Voice.IMouth
        {
            private readonly double _tone; private double _at = -1; public static bool Dead, Mute; public MadeMouth(double tone) { _tone = tone; } public bool Alive => !Dead; public void Close() { }
            public bool Next(short[] piece, out int lost)
            {
                lost = 0; double now = Voice.Clock(); if (_at < 0 || now - _at > 1) _at = Math.Floor(now / .04) * .04; if (now < _at + .04) return false; for (int i = 0; i < piece.Length; i++) { double t = _at + i / 16000.0, s = t - Math.Floor(t), v = 0; if (s < .25 && !Mute) for (int h = 1; h < 9; h++) v += Math.Sin(s * _tone * h * 2 * Math.PI) / h; piece[i] = (short)(v * 9000 * Math.Min(1, Math.Min(s, .25 - s) * 200)); } _at += .04; return true;
            }
        }
        private sealed class VEar { public double Sum, Sharp; public long N; public float Last; public double Quiet = -1; public readonly List<double> Late = new List<double>(); public float Jump, Top; }
        private static readonly Dictionary<int, VEar> _vEars = new Dictionary<int, VEar>();
        private static void VHear(int who, float[] s, int n, double at)
        {
            lock (_vEars)
            {
                if (!_vEars.TryGetValue(who, out var e)) _vEars[who] = e = new VEar(); double rate = AudioRate; for (int i = 0; i < n; i++) { float v = s[i], d = v - e.Last; e.Last = v; e.Sum += v * v; e.Sharp += d * d; e.N++; e.Jump = Math.Max(e.Jump, Math.Abs(d)); e.Top = Math.Max(e.Top, Math.Abs(v)); double t = at + i / rate; if (Math.Abs(v) > .0015f) { if (e.Quiet > 0 && t - e.Quiet > .3) { double l = t - Math.Floor(t); e.Late.Add(l); } e.Quiet = t; } }
            }
        }
        private static double AudioRate = 48000; private static void VClear() { lock (_vEars) _vEars.Clear(); } private static VEar VOf(int who) { lock (_vEars) return _vEars.TryGetValue(who, out var e) ? e : new VEar(); }
        /// <summary>Loudness of the friend's speech over 4 seconds, with a clean start.</summary>
        private static IEnumerator VListen(int who, string what, Action<double, VEar> with) { yield return Rest(1.5f); VClear(); double t = Now; yield return Rest(4); var e = VOf(who); double loud = Math.Sqrt(e.Sum / (4 * AudioRate)); Note($"{what}: player {who} at {loud:0.00000}, {Voice.EarOf(who)?.Far:0.0} m, wall {Voice.EarOf(who)?.Wall}, sign {Voice.Speaks(who)}, late {(e.Late.Count == 0 ? "-" : string.Join(" ", e.Late.Select(t2 => (t2 * 1000).ToString("0"))) + " ms")}"); with(loud, e); }
        private static bool VSame(Vector3 a, Vector3 b) => !Signs.Blocked(a + Vector3.up * 1.6f, b + Vector3.up * 1.6f);

        private static IEnumerator VoiceAll(bool host, int port)
        {
            bool third = _role == "third"; GuestMob.TestOn = true; Voice.TestMouth = () => new MadeMouth(host ? 120 : third ? 260 : 180); QueryPerformanceFrequency(out long per); _perSecond = per; Voice.Clock = VClock; Voice.Probe = VHear; int heardBy = 0, heardThread = 0, main = System.Threading.Thread.CurrentThread.ManagedThreadId; Voice.Heard += (s, n) => { heardBy++; if (System.Threading.Thread.CurrentThread.ManagedThreadId == main || n != 640) heardThread++; };
            Options.VoiceMode = 1; if (Options.VoiceMic != "") Bad("a microphone is chosen at the start"); if (host) { string no = Friends.Open("Ruby", 5, "secret", port, IPAddress.Loopback); if (no != null) { Bad(no); yield break; } yield return Until(() => Friends.On && GameRoot.Mode is GuestMode, 60, "in"); yield return Rest(1); if (Friends.Me.Players.Count == 1 && Voice.MicOpen) Bad("the microphone is open although nobody is here"); } else { yield return Rest(third ? 9 : 5); Friends.Join("127.0.0.1", port, "secret", third ? "Coco" : "Vance", third ? 7 : 2); }
            yield return Until(() => Friends.On && GameRoot.Mode is GuestMode && Friends.Me.Players.Count == 3, 90, "three players"); if (!Friends.On || Friends.Me.Players.Count != 3) yield break; _bjMe = Friends.Me.Id; GuestMob.TestTold(); Encounters.SetLevel(0); AudioRate = Voice.SoundCalls > 0 ? AudioSettings.outputSampleRate : 48000; yield return Rest(4); AudioRate = Voice.SoundCalls > 0 ? AudioSettings.outputSampleRate : 48000;
            int h0 = Friends.Me.Players.First(p => p.Host).Id, j0 = Friends.Me.Players.First(p => p.Name == "Vance").Id, c0 = Friends.Me.Players.First(p => p.Name == "Coco").Id; Note($"number {_bjMe}, the thread of the sound has asked {Voice.SoundCalls} times at {AudioRate} a second, microphones {Voice.RealMics} real {Voice.TestMics} made up"); Check(Voice.MicOpen, "my mouth is open with friends here"); { int n = -1; try { n = Microphone.devices.Length; } catch (Exception e) { Bad("the list of microphones: " + e.Message); } Note($"microphones in the list of this computer: {n} (only counted, none is opened)"); }

            // the line along which they stand: free of walls for 13 m
            Vector3 a = default, d = default; float best = 0; for (int x = -14; x <= 14; x += 1) for (int z = -12; z <= 12; z += 1) for (int k = 0; k < 8; k++) { var p = new Vector3(x, 0, z); var dir = Quaternion.Euler(0, k * 45, 0) * Vector3.forward; var q = p + dir * 13; if (!VIn(p) || !VIn(q) || !VSame(p, q)) continue; float s = 99 - Mathf.Abs(x) - Mathf.Abs(z); if (s > best) { best = s; a = p; d = dir; } } Check(best > 0, "a free line of 13 m"); yield return VAll("line");
            var g = Guest; float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; void Stand(float m) { g.Set(a + d * m, m > 0 ? yaw + 180 : yaw); } double near = 0, six = 0;

            // key up: nothing goes out. key down: it does
            Stand(host ? 0 : third ? 13 : 1.5f); yield return VAll("s0"); int sent = Voice.Sent; yield return Rest(1.5f); Check(Voice.Sent == sent && !Voice.Sending, "nothing goes out without the key"); yield return VAll("s0b"); Ui.RobotHeld.Add(Keys.Of(Act.Speak).Now[0]); yield return Rest(.5f); Check(Voice.Sending, "with the key my voice goes out"); Voice.ResetCost(); double costAt = Now;
            if (!third) { int o = host ? j0 : h0; yield return VListen(o, "near, 1.5 m", (l, e) => { near = l; Check(l > .02, "near is loud: " + l); Check(e.Late.Count >= 3, "syllables: " + e.Late.Count); if (e.Late.Count > 0) { Check(e.Late.Average() < .35, "heard after " + e.Late.Average()); Note($"DELAY from the mouth to the ear: average {e.Late.Average() * 1000:0} ms, least {e.Late.Min() * 1000:0}, most {e.Late.Max() * 1000:0}; the ear waits {Voice.EarOf(o).S.Target} ms of it"); } }); Check(Actors.Of(o) != null, "the friend stands there"); if (host) yield return Picture("voice_near"); }
            else yield return Rest(5.5f); if (third) { Check(VOf(h0).Sum < 1e-7, "13 m from the host: nothing " + VOf(h0).Sum); yield return Picture("voice_third"); } yield return VAll("near");
            if (!host && !third) Stand(6); yield return VAll("s6"); if (!third) yield return VListen(host ? j0 : h0, "6 m", (l, e) => { six = l; Check(l > near * .15 && l < near * .7, "6 m is quieter: " + l + " of " + near); }); yield return VAll("six");
            if (!host && !third) Stand(11); yield return VAll("s11"); if (!third) yield return VListen(host ? j0 : h0, "11 m", (l, e) => Check(l > 0 && l < near * .12, "11 m is faint: " + l)); yield return VAll("eleven");
            if (third) Stand(1.5f); if (!host && !third) Stand(12.6f); yield return VAll("s13"); if (!third) yield return VListen(host ? j0 : h0, "12.6 m", (l, e) => Check(l < 1e-5, "over 12 m is silence: " + l)); yield return VAll("far");

            // three together: everybody hears both others
            if (!host && !third) Stand(3); yield return VAll("s3"); foreach (int o in new[] { h0, j0, c0 }.Where(i => i != _bjMe)) { int who = o; yield return VListen(who, "three together", (l, e) => Check(l > .01, $"player {who} is heard: {l}")); } yield return VAll("three");
            { int f = Math.Max(1, Voice.Frames); double sec = Now - costAt; int lost = Voice.Ears.Sum(e => e.S.Lost), late = Voice.Ears.Sum(e => e.S.Late), played = Voice.Ears.Sum(e => e.S.Played), dry = Voice.Ears.Sum(e => e.S.Dry); Note($"COST voice: {Voice.Cost / f:0.000} ms a picture, worst {Voice.CostWorst:0.00} ms, {Voice.Garbage / sec / 1024:0.0} KB garbage a second, thread of the sound {Voice.SoundCost / sec:0.000} ms a second; {f} pictures in {sec:0} s; pieces sent {Voice.Sent}, refused {Voice.Refused}; heard {played}, missing {lost}, too late {late}, empty {dry} times"); if (Friends.Host != null) Note($"the host passed on {Friends.Host.VoicesSent}, threw away {Friends.Host.VoicesDropped} for slow lines and {Friends.Host.VoicesTooMany} as too many"); Check(lost + late < played * .02, "loss"); }

            // mute and volume
            if (host) { Voice.Mute("Vance", true); yield return VListen(j0, "muted", (l, e) => Check(l < 1e-5, "muted is silence: " + l)); yield return VListen(c0, "the other one", (l, e) => Check(l > .01, "the other one still speaks")); g.Demo("pause"); yield return Rest(.5f); yield return Picture("voice_people"); PauseMenu.Demo(""); Voice.Mute("Vance", false); double full = 0; yield return VListen(j0, "again", (l, e) => full = l); Voice.SetVolume("Vance", .5f); yield return VListen(j0, "half", (l, e) => Check(Math.Abs(l / full - .5) < .1, "half the volume: " + l / full)); Voice.SetVolume("Vance", 1); } yield return VAll("mute");

            // a wall: two places 3 to 5 m apart with something tall in between
            Vector3 w1 = default, w2 = default; bool wall = false; for (int x = -18; x <= 18 && !wall; x++) for (int z = -14; z <= 14 && !wall; z++) for (int k = 0; k < 4 && !wall; k++) { var p = new Vector3(x, 0, z); var q = p + Quaternion.Euler(0, k * 90, 0) * Vector3.forward * 4; if (VIn(p) && VIn(q) && FriendsUi.Hidden(p + Vector3.up * 1.6f, q + Vector3.up * 1.6f)) { wall = true; w1 = p; w2 = q; } } Check(wall, "a wall to stand behind"); double open = 0, openSharp = 0;
            if (!third) { Stand(host ? 0 : 4); yield return VAll("w0"); yield return VListen(host ? j0 : h0, "4 m, free", (l, e) => { open = l; openSharp = e.Sharp / Math.Max(1e-12, e.Sum); }); yield return VAll("w1"); g.Set(host ? w1 : w2, 0); yield return VAll("w2"); yield return VListen(host ? j0 : h0, "4 m, a wall", (l, e) => { Check(l > 0 && l < open * .5, $"behind a wall quieter: {l} of {open}"); Check(e.Sharp / Math.Max(1e-12, e.Sum) < openSharp * .7, $"and duller: {e.Sharp / Math.Max(1e-12, e.Sum)} of {openSharp}"); }); } else { Stand(13); yield return VAll("w0"); yield return VAll("w1"); yield return VAll("w2"); } yield return VAll("wall");

            // the car park: who is outside is not heard inside, two outside hear each other
            Stand(host ? 0 : third ? 3 : 1.5f); yield return VAll("c0"); if (host) { GuestMob.Do(m => m.Go(Friends.Me.Id, MobPlace.CarPark)); yield return Until(() => GuestMob.Where == MobPlace.CarPark, 6, "I am outside"); } yield return Rest(1); yield return VAll("c1"); if (!host) yield return VListen(h0, "the host is outside", (l, e) => Check(l < 1e-5, "outside is not heard inside: " + l)); else yield return VListen(j0, "I am outside", (l, e) => Check(l < 1e-5, "inside is not heard outside: " + l)); yield return VAll("c2");
            if (!host && !third) { GuestMob.Do(m => m.Go(Friends.Me.Id, MobPlace.CarPark)); yield return Until(() => GuestMob.Where == MobPlace.CarPark, 8, "I am outside too"); } yield return VAll("c3"); if (!third) { yield return VListen(host ? j0 : h0, "both outside", (l, e) => Check(l > .01, "two outside hear each other: " + l)); if (host) yield return Picture("voice_outside"); } yield return VAll("c4"); if (!third) { GuestMob.Do(m => m.Go(Friends.Me.Id, MobPlace.Floor)); yield return Until(() => GuestMob.Where == MobPlace.Floor, 8, "back inside"); } yield return VAll("c5");

            // another floor
            if (third) { Floors.Jump(2); yield return Rest(2); } yield return VAll("f0"); if (third) { yield return VListen(h0, "another floor", (l, e) => Check(l < 1e-5, "another floor is silence: " + l)); } else yield return VListen(c0, "a friend on floor 2", (l, e) => Check(l < 1e-5, "floor 2 is not heard here: " + l)); yield return VAll("f1");

            // the microphone is pulled out; it is switched off; the line breaks; always on
            MadeMouth.Dead = true; yield return Rest(1); Check(!Voice.MicOpen && !Voice.Sending, "pulled out: closed, nothing goes out"); yield return VAll("d0"); MadeMouth.Dead = false; yield return Until(() => Voice.MicOpen, 8, "it comes back by itself"); Ui.RobotHeld.Clear(); yield return Rest(.5f); Options.VoiceMode = 2; sent = Voice.Sent; yield return Rest(5); int some = Voice.Sent - sent; Check(some > 20 && some < 110, $"always on: {some} of 125 pieces went out"); MadeMouth.Mute = true; yield return Rest(1); sent = Voice.Sent; yield return Rest(2); Check(Voice.Sent == sent, "always on sends no silence"); MadeMouth.Mute = false;
            if (!host && !third) { Cable(); yield return Rest(1); yield return Until(() => Friends.Me.State == ClientState.In && Voice.MicOpen, 25, "line and mouth are back"); yield return Rest(2); } yield return VAll("e0"); if (!third) yield return VListen(host ? j0 : h0, "after the break", (l, e) => Check(l > .01, "heard again: " + l)); yield return VAll("e1"); if (host) { Options.Show("Voice"); PauseMenu.Demo("settings"); yield return Rest(.7f); yield return Picture("voice_settings"); PauseMenu.Demo(""); }
            Options.VoiceMode = 0; yield return Rest(.3f); Check(!Voice.MicOpen, "off: the microphone is closed"); Check(Voice.RealMics == 0, "no real microphone was opened"); Check(heardBy > 20 && heardThread == 0, $"the listener got {heardBy} pieces, {heardThread} on the wrong thread"); Options.VoiceMode = 1; yield return VAll("end"); yield return Rest(host ? 4 : 0); Friends.Stop(); Check(!Voice.MicOpen, "after leaving the microphone is closed"); Voice.Probe = null;
            // settings and keys of an older version
            string o2 = System.IO.Path.Combine(Session.Folder, "options.json"), k2 = System.IO.Path.Combine(Session.Folder, "keys.json"); yield return Rest(1); System.IO.File.WriteAllText(o2, "{\"effects\":0.5,\"words\":true,\"version\":2}"); Options.Load(); Check(Options.VoiceMode == 1 && Options.VoiceMic == "" && Mathf.Approximately(Options.VoiceFriends, .8f) && Mathf.Approximately(Sound.Effects, .5f), "old settings load, the voice has its standard");
            var old = new SaveFile("keys"); foreach (var x in Keys.All) if (x.Act != Act.Speak) old[x.Act.ToString()] = x.Now[0] + "," + x.Now[1]; old["LookBack"] = old["View"] = "V,None"; old["Voice"] = "None,None"; old.Write(k2); yield return Rest(1); Keys.Load(k2); Check(Keys.Of(Act.Speak).Now[0] == KeyCode.V && Keys.Of(Act.LookBack).Now[0] == KeyCode.C && Keys.Of(Act.View).Now[0] == KeyCode.W && !Keys.All.Any(Keys.Clashing), "old keys load, V speaks, the other two have their new keys"); old["LookBack"] = "V,None"; old["Speak"] = "F1,None"; old.Write(k2); yield return Rest(1); Keys.Load(k2); Check(Keys.Of(Act.LookBack).Now[0] == KeyCode.V && Keys.Of(Act.Speak).Now[0] == KeyCode.F1, "what a player chose stays");
        }
        /// <summary>All three copies wait for each other, by small files beside the pictures: many short steps would be too much chat.</summary>
        private static IEnumerator VAll(string word) { string dir = System.IO.Path.Combine(GameRoot.Arg("-out"), "..", "sync"); System.IO.Directory.CreateDirectory(dir); string mine = System.IO.Path.Combine(dir, GameRoot.Arg("-netport") + "_" + word + "_"); System.IO.File.WriteAllText(mine + _role, ""); double t = Now + 60; bool All() => System.IO.File.Exists(mine + "host") && System.IO.File.Exists(mine + "join") && System.IO.File.Exists(mine + "third"); while (Now < t && Friends.On && !All()) yield return Rest(.1f); if (!All()) Bad("not everybody came to: " + word); }
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] private static extern bool QueryPerformanceCounter(out long n); [System.Runtime.InteropServices.DllImport("kernel32.dll")] private static extern bool QueryPerformanceFrequency(out long n);
        /// <summary>Seconds since the computer was started, the same in every program. (Stopwatch in Unity counts from the start of its own program.)</summary>
        private static double VClock() { QueryPerformanceCounter(out long n); return n / _perSecond; } private static double _perSecond;
        private static bool VIn(Vector3 p) => World.Zones.Any(z => z.Area.Contains(new Vector2(p.x, p.z)));
    }
}
