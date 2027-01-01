using System;
using System.Collections.Generic;
using System.Threading;
using Casino.Net;
using UnityEngine;
using MobPlace = Casino.Mob.Place;

namespace Lbc
{
    /// <summary>
    /// Speaking with friends in the same house: louder when near, gone at 12 m, dull behind a wall. Goes through the game's own connection, nothing is kept.
    /// The microphone is open only while a friend is here and my voice is not "Off". Tests never open it: see <see cref="Open"/>.
    /// </summary>
    public static class Voice
    {
        /// <summary>For the part that listens to words: my own 16 kHz samples and how many of them, on a helper thread, only while I speak. The array is used again afterwards.</summary>
        public static event Action<short[], int> Heard; /// <summary>On the same thread: nothing more has come for a moment, I have stopped speaking.</summary>
        public static event Action Paused;
        public const float Clear = 2, Gone = 12, TailHold = 3;

        // ---- begin and end

        private static NetClient _me; private static GameObject _go; private static AudioSource _out; private static float _slow, _wall;
        public static void Begin(NetClient me) { End(); _me = me; me.Voiced += Came; _slow = _wall = 0; _said = _bad = false; _retry = 0; _sentAt = -9; }
        public static void End() { CloseMic(); Words.Stop(); _me = null; _ears = new Ear[0]; if (_go != null) UnityEngine.Object.Destroy(_go); _go = null; _out = null; Level = 0; }

        // ---- my mouth

        internal interface IMouth { /// <summary>The next 40 ms, if they are there. lost = pieces skipped because the picture stood still too long.</summary>
            bool Next(short[] piece, out int lost); bool Alive { get; } void Close(); }
        private static IMouth _mic; private static string _micName; private static readonly short[][] _pcm = { new short[VoiceCodec.Samples], new short[VoiceCodec.Samples] }; private static int _which, _step, _number, _tail; private static bool _sending, _said, _bad; private static float _retry, _sentAt = -9; private static readonly byte[] _piece = new byte[VoiceCodec.Bytes]; private static readonly VoiceGate _gate = new VoiceGate();
        private static string[] _devices = new string[0]; private static float _devicesAt = -99;
        /// <summary>Loudness of my microphone, 0 to 1, for the bar on the page; and whether it is open.</summary>
        public static float Level { get; private set; } public static bool MicOpen => _mic != null; /// <summary>A piece of mine has just gone out.</summary>
        public static bool Sending => Time.unscaledTime - _sentAt < .16f; /// <summary>For tests: how often a microphone was opened, real ones and made-up ones, and pieces sent and refused by a busy line.</summary>
        public static int RealMics, TestMics, Sent, Refused; /// <summary>For tests: what the made-up mouth is, and how it is pulled out.</summary>
        internal static Func<IMouth> TestMouth;
        /// <summary>No real microphone in any test, and none while the robot plays for the user.</summary>
        private static bool Made => GameRoot.Testing || GameRoot.Arg("-watch") != null || GameRoot.Arg("-peek") != null;
        private static IMouth Open(string device) { if (Made) { TestMics++; return TestMouth?.Invoke(); } return new RealMouth(device); }
        /// <summary>The microphones of this computer; asked anew every few seconds while somebody looks.</summary>
        public static string[] Devices() { if (Made) return new[] { "Test microphone" }; if (Time.unscaledTime - _devicesAt > 3) { _devicesAt = Time.unscaledTime; try { _devices = Microphone.devices; } catch (Exception) { _devices = new string[0]; } } return _devices; }
        private static void CloseMic() { if (_mic != null) try { _mic.Close(); } catch (Exception) { } _mic = null; Level = 0; _sending = false; _tail = 0; }
        private static bool Company() { if (_me == null || _me.State != ClientState.In) return false; var l = _me.Players; for (int i = 0; i < l.Count; i++) if (l[i].Id != _me.Id && !l[i].Away) return true; return false; }

        private static void Mouth()
        {
            bool want = Options.VoiceMode != 0 && Company(); if (_mic != null && (!want || _micName != Options.VoiceMic)) { CloseMic(); _bad = false; _retry = 0; } if (!want) { _said = false; _retry = 0; return; }
            if (_mic == null)
            {
                if (Time.unscaledTime < _retry) return; _retry = Time.unscaledTime + 5; if (_bad && Devices().Length == 0) return; _micName = Options.VoiceMic; try { _mic = Open(_micName); } catch (Exception e) { Debug.LogWarning("Microphone: " + e.Message); _mic = null; } if (_mic == null || !_mic.Alive) { Failed("No microphone. You still hear your friends"); return; } _step = 0;
            }
            if (!_mic.Alive) { Failed("The microphone is gone. You still hear your friends"); return; }
            while (_mic.Next(_pcm[_which], out int lost))
            {
                _said = _bad = false; var now = _pcm[_which]; _number += 1 + lost; float loud = VoiceGate.Loudness(now); Level = Mathf.Max(loud, Level * .8f); bool talk, always = Options.VoiceMode == 2; if (always) talk = _gate.Step(loud); else if (Keys.Held(Act.Speak)) { talk = true; _tail = (int)TailHold; } else talk = _tail-- > 0;
                if (talk) { if (!_sending && always && lost == 0) Send(_pcm[1 - _which], _number - 1); /* the beginning of the word lies in the piece before */ Send(now, _number); } _sending = talk; _which = 1 - _which;
            }
        }
        private static void Failed(string why) { CloseMic(); _bad = true; _retry = Time.unscaledTime + 5; if (_said) return; _said = true; Hud.Toast(why, Pal.Gold); }
        private static void Send(short[] pcm, int number) { VoiceCodec.Pack(pcm, _piece, ref _step); if (_me.Speak(number, _piece)) { _sentAt = Time.unscaledTime; Sent++; } else Refused++; if (Heard != null) Hand(pcm); }

        private sealed class RealMouth : IMouth
        {
            private readonly string _name; private readonly AudioClip _clip; private readonly int _n, _len; private readonly float[] _raw; private int _at, _was = -1; private float _moved, _asked;
            public RealMouth(string name)
            {
                if (Made) throw new InvalidOperationException("No real microphone in a test"); RealMics++; var all = Microphone.devices; if (all.Length == 0) return; _name = Array.IndexOf(all, name) >= 0 ? name : null; Microphone.GetDeviceCaps(_name, out int low, out int high); int rate = high == 0 ? VoiceCodec.Rate : Mathf.Clamp(VoiceCodec.Rate, low, high); rate = rate / 25 * 25;
                _clip = Microphone.Start(_name, true, 2, rate); if (_clip == null) return; _n = _clip.frequency / 25; _len = _clip.samples; _raw = new float[_n]; _moved = _asked = Time.unscaledTime;
            }
            public bool Alive => _clip != null && Microphone.IsRecording(_name) && Time.unscaledTime - _moved < 3;
            public bool Next(short[] piece, out int lost)
            {
                lost = 0; int pos = Microphone.GetPosition(_name); float now = Time.unscaledTime; if (pos != _was) { _was = pos; _moved = now; } if (now - _asked > 1.5f) { _at = pos / _n * _n; _moved = now; } _asked = now; int have = (pos - _at + _len) % _len; if (have < _n) return false;
                if (have > _n * 6) { lost = have / _n - 3; _at = (_at + lost * _n) % _len; } _clip.GetData(_raw, _at); _at = (_at + _n) % _len;
                for (int i = 0; i < piece.Length; i++) { float x = (float)i * _n / piece.Length; int k = (int)x; float v = k + 1 < _n ? Mathf.Lerp(_raw[k], _raw[k + 1], x - k) : _raw[_n - 1]; piece[i] = (short)(Mathf.Clamp(v, -1, 1) * 32767); } return true;
            }
            public void Close() { Microphone.End(_name); if (_clip != null) UnityEngine.Object.Destroy(_clip); }
        }

        // ---- my own words for a listener

        private static readonly short[][] _ring = new short[16][]; private static int _put, _took; private static AutoResetEvent _there; private static void Hand(short[] pcm)
        {
            if (_there == null) { for (int i = 0; i < _ring.Length; i++) _ring[i] = new short[VoiceCodec.Samples]; _there = new AutoResetEvent(false); new Thread(Listen) { IsBackground = true, Name = "Voice listener", Priority = System.Threading.ThreadPriority.BelowNormal }.Start(); }
            if (_put - Volatile.Read(ref _took) >= _ring.Length) return; /* the listener is too slow: it misses a piece */ Buffer.BlockCopy(pcm, 0, _ring[_put % _ring.Length], 0, pcm.Length * 2); Volatile.Write(ref _put, _put + 1); _there.Set();
        }
        private static void Listen() { bool spoke = false; while (true) { if (!_there.WaitOne(spoke ? 360 : -1)) { spoke = false; try { Paused?.Invoke(); } catch (Exception e) { Debug.LogWarning("Voice listener: " + e.Message); } continue; } spoke = true; while (_took < Volatile.Read(ref _put)) { try { Heard?.Invoke(_ring[_took % _ring.Length], VoiceCodec.Samples); } catch (Exception e) { Debug.LogWarning("Voice listener: " + e.Message); } Volatile.Write(ref _took, _took + 1); } } }

        // ---- my ears

        /// <summary>One friend as I hear them. Left, Right and Open are wishes of the game's thread, the others belong to the thread of the sound.</summary>
        internal sealed class Ear { public int Who; public string Name; public readonly VoiceStream S = new VoiceStream(); public float At = -9; public bool Wall; public volatile float Left, Right, Open = 1; internal float L, R, O = 1, P1, P2; public float Far; }
        private static volatile Ear[] _ears = new Ear[0]; internal static Ear[] Ears => _ears; private static readonly Dictionary<string, float> _volume = new Dictionary<string, float>(); private static readonly HashSet<string> _mute = new HashSet<string>();
        internal static Ear EarOf(int who) { foreach (var e in _ears) if (e.Who == who) return e; return null; }
        /// <summary>By name and for the whole evening: whoever comes back has another number.</summary>
        public static bool Muted(string name) => _mute.Contains(name); public static void Mute(string name, bool on) { if (on) _mute.Add(name); else _mute.Remove(name); }
        public static float VolumeOf(string name) => _volume.TryGetValue(name, out float v) ? v : 1; public static void SetVolume(string name, float v) => _volume[name] = Mathf.Clamp(v, 0, 2);
        /// <summary>This friend speaks now and I can hear it.</summary>
        public static bool Speaks(int who) { var e = EarOf(who); return e != null && Time.unscaledTime - e.At < .25f && e.Left + e.Right > .004f; }
        private static void Came(int who, int number, byte[] data, int at)
        {
            var e = EarOf(who); if (e == null) { e = new Ear { Who = who, Name = Friends.NameOf(who) }; Place(e, true); var l = new Ear[_ears.Length + 1]; _ears.CopyTo(l, 0); l[l.Length - 1] = e; _ears = l; } if (Muted(e.Name)) return; if (Time.unscaledTime - e.At > .5f) Place(e, true); e.At = Time.unscaledTime; e.S.Push(number, data, at, VoiceCodec.Bytes, Time.realtimeSinceStartupAsDouble);
        }
        private static void Place(Ear e, bool look)
        {
            float v = Muted(e.Name) ? 0 : VolumeOf(e.Name) * Options.VoiceFriends; if (GuestMob.Where != MobPlace.Floor) { e.Far = 0; e.Open = 1; e.Left = e.Right = v * .6f; return; } // outside nobody has a place that the others know: as if two steps away
            var a = Actors.Of(e.Who); var f = _me.FigureOf(e.Who); if (a == null && f == null) { e.Left = e.Right = 0; return; } var cam = Stage.Cam.transform; var head = a != null && a.P.Go != null ? a.P.HeadAt : new Vector3(f.At.X, 1.6f, f.At.Z); var d = head - cam.position; float far = e.Far = d.magnitude;
            if (look) e.Wall = far < Gone && Signs.Blocked(cam.position, head); float k = Mathf.Clamp01((Gone - far) / (Gone - Clear)); v *= k * Mathf.Sqrt(k); if (e.Wall) v *= .35f; e.Open = e.Wall ? 0 : 1; float side = far < .05f ? 0 : Vector3.Dot(d / far, cam.right) * Mathf.Clamp01(far) * .8f; e.Left = v * Mathf.Sqrt((1 - side) / 2) * 1.2f; e.Right = v * Mathf.Sqrt((1 + side) / 2) * 1.2f;
        }

        // ---- who is where, for the host

        private static readonly int[] _room = new int[256]; /// <summary>The car park, the washroom and the kitchen are one room each; in a car of their own, at home or in the back room everybody is alone.</summary>
        internal static int RoomOf(int player) => _room[player & 255];
        private static void Rooms() { Array.Clear(_room, 0, 256); if (!GuestMob.On) return; var l = GuestMob.Mob.Players; for (int i = 0; i < l.Count; i++) { var p = l[i]; _room[p.Number & 255] = p.Place == MobPlace.Floor ? 0 : p.Place == MobPlace.CarPark || p.Place == MobPlace.Washroom || p.Place == MobPlace.Kitchen ? (int)p.Place : -1; } }

        // ---- every frame

        /// <summary>For tests: milliseconds and bytes of the game's thread, milliseconds of the thread of the sound, and how often that one asked.</summary>
        public static double Cost, CostWorst, SoundCost; public static long Garbage; public static int Frames, SoundCalls; private static readonly System.Diagnostics.Stopwatch _watch = new System.Diagnostics.Stopwatch();
        public static void ResetCost() { Cost = CostWorst = SoundCost = 0; Garbage = 0; Frames = 0; }
        public static void Tick(float dt)
        {
            if (_me == null) return; long mem = 0; if (GameRoot.Testing) { _watch.Restart(); mem = GC.GetTotalMemory(false); }
            bool look = (_wall -= dt) < 0; if (look) { _wall = .25f; if (Friends.Host != null) Rooms(); } if ((_slow -= dt) < 0) { _slow = 1; Tidy(); } Mouth(); Words.Tick(dt, Company()); foreach (var e in _ears) if (Time.unscaledTime - e.At < 1) Place(e, look);
            if (GameRoot.Testing) { long m = GC.GetTotalMemory(false) - mem; if (m > 0) Garbage += m; double ms = _watch.Elapsed.TotalMilliseconds; Cost += ms; CostWorst = Math.Max(CostWorst, ms); Frames++; Pull(); }
        }
        private static void Tidy()
        {
            _rate = AudioSettings.outputSampleRate; if (_go == null) { _go = new GameObject("Voices"); UnityEngine.Object.DontDestroyOnLoad(_go); _out = _go.AddComponent<AudioSource>(); _out.playOnAwake = false; _out.loop = true; _out.priority = 0; _out.clip = AudioClip.Create("quiet", 4800, 1, 48000, false); _go.AddComponent<VoiceOut>(); } if (!_out.isPlaying) _out.Play(); // another loudspeaker stops everything
            foreach (var e in _ears) { bool here = false; for (int i = 0; i < _me.Players.Count; i++) here |= _me.Players[i].Id == e.Who; if (here) continue; var l = new List<Ear>(_ears); l.Remove(e); _ears = l.ToArray(); return; }
        }

        // ---- the thread of the sound

        private static volatile int _rate = 48000; private static float[] _one = new float[4096]; /// <summary>For tests: what reached my ears of one friend (left and right together), and when its first sample was due.</summary>
        internal static Action<int, float[], int, double> Probe; internal static Func<double> Clock = () => System.Diagnostics.Stopwatch.GetTimestamp() / (double)System.Diagnostics.Stopwatch.Frequency;
        /// <summary>Adds all voices to the sound that goes to the loudspeakers.</summary>
        internal static void Mix(float[] to, int channels)
        {
            int n = to.Length / channels; if (_one.Length < n) _one = new float[n]; var one = _one; double at = Probe != null ? Clock() : 0;
            foreach (var e in _ears)
            {
                float l = e.L, r = e.R, o = e.O; if (!e.S.Read(one, n, _rate)) { e.L = e.Left; e.R = e.Right; e.O = e.Open; continue; } float dl = (e.Left - l) / n, dr = (e.Right - r) / n, dull = 1 - Mathf.Exp(-2 * Mathf.PI * 700 / _rate), p = e.P1, q = e.P2; o += Mathf.Clamp(e.Open - o, -.2f, .2f); float do_ = (o - e.O) / n; o = e.O;
                for (int i = 0; i < n; i++) { l += dl; r += dr; o += do_; float a = dull + (1 - dull) * o * o; p += (one[i] - p) * a; q += (p - q) * a; int k = i * channels; to[k] += q * l; if (channels > 1) to[k + 1] += q * r; if (Probe != null) one[i] = q * (l + r); }
                e.L = l; e.R = r; e.O = o; e.P1 = p; e.P2 = q; Probe?.Invoke(e.Who, one, n, at);
            }
            if (_ears.Length > 0) for (int i = 0; i < to.Length; i++) to[i] = Mathf.Clamp(to[i], -1, 1);
        }
        // tests: the sound goes into a buffer of its own that no loudspeaker ever gets
        private static float[] _nowhere = new float[0]; private static double _pulled; private static float[] _pullTo;
        internal static void Callback(float[] data, int channels) { SoundCalls++; if (!GameRoot.Testing) { if (_ears.Length > 0) Mix(data, channels); return; } double t = Clock(); if (_nowhere.Length != data.Length) _nowhere = new float[data.Length]; Array.Clear(_nowhere, 0, _nowhere.Length); Mix(_nowhere, channels); SoundCost += (Clock() - t) * 1000; }
        /// <summary>A test without any sound card: the ears are asked by the clock.</summary>
        private static void Pull() { double t = Clock(); if (SoundCalls > 0) return; if (_pulled == 0 || t - _pulled > 1) _pulled = t; _pullTo ??= new float[960]; while (t - _pulled > .01) { _pulled += .01; Array.Clear(_pullTo, 0, 960); int was = _rate; _rate = 48000; Mix(_pullTo, 2); _rate = was; } SoundCost += (Clock() - t) * 1000; }

        // ---- on the screen

        /// <summary>A small loudspeaker with waves, its middle at x, y.</summary>
        internal static void Sign(Ui ui, float x, float y, float k, Color c)
        {
            ui.Rect(x - 13 * k, y - 4 * k, 6 * k, 8 * k, c); ui.Rect(x - 8 * k, y - 7 * k, 5 * k, 14 * k, c); for (int i = 0; i < 3; i++) { float h = (8 + i * 6) * k * (.7f + .3f * Mathf.Sin(Time.unscaledTime * 11 - i * 1.3f)); ui.Round(x + (1 + i * 6) * k, y - h / 2, 3.2f * k, h, 1.6f * k, c); }
        }
        internal static void Draw(Ui ui)
        {
            if (_me == null || !Sending) return; const string s = "You are speaking"; float w = Ui.Width(s, 24, Face.Bold) + 78, x = ui.W / 2 - w / 2, y = 18; ui.Round(x, y, w, 44, 14, new Color(.05f, .16f, .07f, .92f)); ui.Outline(x, y, w, 44, 14, Pal.Win); Sign(ui, x + 32, y + 22, 1.1f, Pal.Win); ui.Text(s, x + 58, y + 9, 24, Pal.Cream, 0, Face.Bold);
        }
        /// <summary>The page "Voice" of the settings.</summary>
        internal static void Page(Ui ui, float x, float y, float w)
        {
            int m = Options.Choice(ui, x, y - 30, w, "My voice, for friends near me in the same house", Options.VoiceMode, "Off", "Hold a key (" + (Keys.Name(Act.Speak) == "" ? "none" : Keys.Name(Act.Speak)) + ")", "Always on"); if (m != Options.VoiceMode) Options.VoiceMode = m;
            var all = Devices(); int now = Array.IndexOf(all, Options.VoiceMic); string name = all.Length == 0 ? "No microphone found" : now < 0 ? "The one Windows uses" : all[now]; if (!Keys.Windows && all.Length > 0 && now < 0) name = "The standard one"; ui.Text("Microphone", x, y + 62, 22, Pal.Dim); if (ui.Button(x, y + 92, 54, 46, "<", all.Length > 0)) now = now < 0 ? all.Length - 1 : now - 1; ui.Center(name, x + w / 2, y + 115, 24, Pal.Cream, Face.Bold, w - 140); if (ui.Button(x + w - 54, y + 92, 54, 46, ">", all.Length > 0)) now = now + 1 >= all.Length ? -1 : now + 1; if (all.Length > 0) Options.VoiceMic = now < 0 ? "" : all[now];
            ui.Text("How loud I am", x, y + 160, 22, Pal.Dim); ui.Text(MicOpen ? Sending ? "goes to your friends" : "the microphone is open" : Options.VoiceMode == 0 ? "off" : "opens when a friend is in the house", x + w, y + 160, 20, Sending ? Pal.Win : Pal.Dim, 1); ui.Bar(x, y + 192, w, 16, Mathf.Clamp01(Mathf.Sqrt(Level) * 1.6f), Sending ? Pal.Win : Pal.Gold);
            Options.VoiceFriends = ui.Slider(x, y + 270, w, Options.VoiceFriends, "Voices of friends", Mathf.RoundToInt(Options.VoiceFriends * 100) + " %"); ui.Paragraph("You hear a friend up to 12 m away. Nothing is recorded.", x, y + 312, w, 21, Pal.Dim);
            int l = Options.Choice(ui, x, y + 344, w, "The house listens to my words", Options.VoiceWords ? 0 : 1, "On", "Off"); Options.VoiceWords = l == 0; ui.Paragraph(l == 1 ? "Off: only what you write in the chat counts, not what you say." : Words.Broken ? "The files for this are missing: only what you write in the chat counts." : "Talk of counting or cheating can be reported. Your words stay on this computer.", x, y + 420, w, 21, l == 1 || Words.Broken ? Pal.Gold : Pal.Dim);
        }
        /// <summary>Volume and mute of one friend, on the list in the pause menu. right = the right edge.</summary>
        internal static void Row(Ui ui, string name, float right, float y)
        {
            bool mute = Muted(name); float v = VolumeOf(name); if (ui.Button(right - 84, y, 84, 40, mute ? "Muted" : "Mute", true, Act.None, mute)) Mute(name, !mute); if (ui.Button(right - 216, y, 36, 40, "-", !mute && v > .01f)) SetVolume(name, v - .25f); ui.Center(Mathf.RoundToInt(v * 100) + "%", right - 153, y + 20, 20, mute ? Pal.Dim : Pal.Cream); if (ui.Button(right - 126, y, 36, 40, "+", !mute && v < 1.99f)) SetVolume(name, v + .25f);
        }
    }

    /// <summary>Hands the sound of the "Voices" object to Voice, on the thread of the sound.</summary>
    internal sealed class VoiceOut : MonoBehaviour { private void OnAudioFilterRead(float[] data, int channels) => Voice.Callback(data, channels); }
}
