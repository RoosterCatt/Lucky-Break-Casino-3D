using System;
using System.Collections.Concurrent;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Casino.Mob;
using UnityEngine;
using ThreadPriority = System.Threading.ThreadPriority;

namespace Lbc
{
    /// <summary>
    /// The house listens: my own voice is turned into words on this computer (Vosk, see tools\words.ps1), and the words go through Phrases.Check. Only how serious it was goes to the host;
    /// words and sound are never kept, sent or logged. Without the files the voice works as before and only the written chat is checked.
    /// </summary>
    public static class Words
    {
        private const string Lib = "libvosk"; private static readonly string[] Libs = { "libwinpthread-1.dll", "libgcc_s_seh-1.dll", "libstdc++-6.dll", "libvosk.dll" }, Model = { "am/final.mdl", "graph/HCLr.fst", "graph/Gr.fst", "ivector/final.ie", "conf/model.conf", "conf/mfcc.conf" };
        [DllImport(Lib)] private static extern void vosk_set_log_level(int level); [DllImport(Lib)] private static extern IntPtr vosk_model_new(byte[] path); [DllImport(Lib)] private static extern void vosk_model_free(IntPtr model);
        [DllImport(Lib)] private static extern IntPtr vosk_recognizer_new_grm(IntPtr model, float rate, byte[] grammar); [DllImport(Lib)] private static extern void vosk_recognizer_free(IntPtr r);
        [DllImport(Lib)] private static extern int vosk_recognizer_accept_waveform_s(IntPtr r, short[] pcm, int length); [DllImport(Lib)] private static extern IntPtr vosk_recognizer_result(IntPtr r); [DllImport(Lib)] private static extern IntPtr vosk_recognizer_final_result(IntPtr r);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern IntPtr LoadLibraryExW(string path, IntPtr file, uint how);

        private enum Is { Off, Loading, Ready, Broken } private static volatile Is _is; private static volatile bool _want; private static IntPtr _model, _rec; private static readonly object _lock = new object(); private static readonly ConcurrentQueue<(int serious, string phrase)> _found = new ConcurrentQueue<(int, string)>(); private static float _idle;
        private static readonly short[] _rest = new short[8000]; private static bool _fed;
        public static bool Ready => _is == Is.Ready; public static bool Broken => _is == Is.Broken; /// <summary>For tests: milliseconds of loading and of listening, seconds of speech, and how much was understood.</summary>
        public static double LoadMs, HearMs, Speech; public static int Found, Results; /// <summary>For tests: understood, but nothing comes of it.</summary>
        internal static bool Deaf;

        /// <summary>Every picture while I am in a house with friends.</summary>
        internal static void Tick(float dt, bool company)
        {
            bool want = company && Options.VoiceMode != 0 && Options.VoiceWords && GuestMob.On; if (want) { _idle = 0; if (!_want) { _want = true; if (_is == Is.Off) Start(); } } else if (_want && (!Options.VoiceWords || Options.VoiceMode == 0 || (_idle += dt) > 15)) Stop();
            while (_found.TryDequeue(out var f)) if (want && !Deaf) GuestMob.Spoken(f.serious, f.phrase);
        }
        internal static void Stop() { _want = false; _idle = 0; if (_is == Is.Ready) Aside(() => Free(false)); }
        private static void Aside(ThreadStart what) => new Thread(what) { IsBackground = true, Name = "Words", Priority = ThreadPriority.BelowNormal }.Start();
        private static void Start() { _is = Is.Loading; string libs = Path.Combine(Application.dataPath, "Plugins", "x86_64"), model = Path.Combine(Application.streamingAssetsPath, "words"); bool windows = Keys.Windows; Aside(() => Load(libs, model, windows)); }

        private static void Load(string libs, string model, bool windows)
        {
            var w = System.Diagnostics.Stopwatch.StartNew(); lock (_lock)
            {
                try
                {
                    foreach (string f in Model) if (!File.Exists(Path.Combine(model, f)) || new FileInfo(Path.Combine(model, f)).Length == 0) throw new FileNotFoundException("no " + f);
                    // one after the other by their whole name: then it does not matter where the game lies
                    if (windows) foreach (string f in Libs) { string p = Path.GetFullPath(Path.Combine(libs, f)); if (!File.Exists(p)) throw new FileNotFoundException("no " + f); if (LoadLibraryExW(p, IntPtr.Zero, 8) == IntPtr.Zero) throw new DllNotFoundException(f + ", error " + Marshal.GetLastWin32Error()); }
                    vosk_set_log_level(-1); _model = Open(model, windows); if (_model == IntPtr.Zero) throw new InvalidDataException("the model cannot be read"); _rec = vosk_recognizer_new_grm(_model, Casino.Net.VoiceCodec.Rate, Grammar()); if (_rec == IntPtr.Zero) throw new InvalidDataException("the list of words cannot be read");
                    _fed = false; LoadMs = w.Elapsed.TotalMilliseconds; Voice.Heard += Hear; Voice.Paused += Pause; _is = Is.Ready;
                }
                catch (Exception e) { Debug.LogWarning("The house does not listen to words, only to the written chat: " + e.Message); Free(true); return; }
            }
            if (!_want) Free(false); // left the house in the meantime
        }
        /// <summary>The library reads names of files in the old alphabet of Windows. A folder with other letters is named from inside instead.</summary>
        private static IntPtr Open(string model, bool windows)
        {
            bool plain = true; foreach (char c in model) plain &= c < 128; if (!windows || plain) return vosk_model_new(Z(model)); string was = Directory.GetCurrentDirectory(); try { Directory.SetCurrentDirectory(model); return vosk_model_new(Z(".")); } finally { Directory.SetCurrentDirectory(was); }
        }
        private static void Free(bool broken)
        {
            Voice.Heard -= Hear; Voice.Paused -= Pause; lock (_lock) { if (!broken && _is != Is.Ready) return; if (_rec != IntPtr.Zero) vosk_recognizer_free(_rec); _rec = IntPtr.Zero; if (_model != IntPtr.Zero) vosk_model_free(_model); _model = IntPtr.Zero; _is = broken ? Is.Broken : Is.Off; } if (!broken && _want) { _want = false; /* wanted again in the meantime: the next picture begins anew */ }
        }
        private static byte[] Z(string s) => Encoding.UTF8.GetBytes(s + "\0");
        private static byte[] Grammar() { var b = new StringBuilder("["); foreach (var (p, _) in Phrases.Voice) b.Append('"').Append(p).Append("\","); b.Append("\"what's the count\","); foreach (string w in Phrases.Ordinary) b.Append('"').Append(w).Append("\","); return Z(b.Append("\"[unk]\"]").ToString()); }

        // ---- on the listener's thread

        internal static void Hear(short[] pcm, int n)
        {
            lock (_lock) { if (_rec == IntPtr.Zero || !_want || !Options.VoiceWords) return; double t = Voice.Clock(); _fed = true; Speech += n / (double)Casino.Net.VoiceCodec.Rate; if (vosk_recognizer_accept_waveform_s(_rec, pcm, n) == 1) Read(vosk_recognizer_result(_rec)); HearMs += (Voice.Clock() - t) * 1000; }
        }
        /// <summary>I have stopped speaking: half a second of silence, then what was not finished yet.</summary>
        internal static void Pause() { lock (_lock) { if (_rec == IntPtr.Zero || !_fed) return; double t = Voice.Clock(); _fed = false; if (vosk_recognizer_accept_waveform_s(_rec, _rest, _rest.Length) == 1) Read(vosk_recognizer_result(_rec)); Read(vosk_recognizer_final_result(_rec)); HearMs += (Voice.Clock() - t) * 1000; } }
        private static void Read(IntPtr json)
        {
            if (json == IntPtr.Zero) return; int n = 0; while (Marshal.ReadByte(json, n) != 0) n++; if (n == 0) return; var b = new byte[n]; Marshal.Copy(json, b, 0, n); string s = Encoding.UTF8.GetString(b); int i = s.IndexOf("\"text\"", StringComparison.Ordinal); if (i < 0 || (i = s.IndexOf('"', i + 6)) < 0) return; int e = s.IndexOf('"', i + 1); if (e <= i + 1) return;
            Results++; int serious = Phrases.Check(s.Substring(i + 1, e - i - 1), out string phrase); if (serious == 0) return; Found++; _found.Enqueue((serious, phrase));
        }
    }
}
