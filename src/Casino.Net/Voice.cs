using System;
using System.Collections.Generic;

namespace Casino.Net
{
    /// <summary>
    /// Speech: 16000 samples a second, one channel, in pieces of 40 ms. A piece is packed to four bits a sample (IMA ADPCM) and can be read without the ones
    /// before it: first value (2 bytes), step (1 byte), then 639 differences.
    /// </summary>
    public static class VoiceCodec
    {
        public const int Rate = 16000, Samples = 640, Bytes = 3 + Samples / 2; public const double Seconds = Samples / (double)Rate;
        private static readonly int[] Steps = { 7, 8, 9, 10, 11, 12, 13, 14, 16, 17, 19, 21, 23, 25, 28, 31, 34, 37, 41, 45, 50, 55, 60, 66, 73, 80, 88, 97, 107, 118, 130, 143, 157, 173, 190, 209, 230, 253, 279, 307, 337, 371, 408, 449, 494, 544, 598, 658, 724, 796, 876, 963, 1060, 1166, 1282, 1411, 1552, 1707, 1878, 2066, 2272, 2499, 2749, 3024, 3327, 3660, 4026, 4428, 4871, 5358, 5894, 6484, 7132, 7845, 8630, 9493, 10442, 11487, 12635, 13899, 15289, 16818, 18500, 20350, 22385, 24623, 27086, 29794, 32767 };
        private static readonly int[] Moves = { -1, -1, -1, -1, 2, 4, 6, 8 };

        /// <summary>Packs 640 samples. step: kept by the caller from piece to piece, 0 at the start.</summary>
        public static void Pack(short[] pcm, byte[] into, ref int step)
        {
            int v = pcm[0], i = Math.Max(0, Math.Min(88, step)); into[0] = (byte)v; into[1] = (byte)(v >> 8); into[2] = (byte)i; Array.Clear(into, 3, Samples / 2);
            for (int k = 1; k < Samples; k++)
            {
                int s = Steps[i], d = pcm[k] - v, c = 0; if (d < 0) { c = 8; d = -d; } if (d >= s) { c |= 4; d -= s; } if (d >= s >> 1) { c |= 2; d -= s >> 1; } if (d >= s >> 2) c |= 1;
                v = Next(v, c, s); i = Math.Max(0, Math.Min(88, i + Moves[c & 7])); into[3 + (k - 1) / 2] |= (byte)(k % 2 == 1 ? c : c << 4);
            }
            step = i;
        }
        /// <summary>Unpacks one piece. Any bytes give some sound, never an error; false = not a piece at all.</summary>
        public static bool Unpack(byte[] from, int at, int count, short[] pcm)
        {
            if (count != Bytes || at < 0 || from.Length - at < count || from[at + 2] > 88) return false; int v = (short)(from[at] | from[at + 1] << 8), i = from[at + 2]; pcm[0] = (short)v;
            for (int k = 1; k < Samples; k++) { int c = from[at + 3 + (k - 1) / 2]; c = k % 2 == 1 ? c & 15 : c >> 4; v = Next(v, c, Steps[i]); i = Math.Max(0, Math.Min(88, i + Moves[c & 7])); pcm[k] = (short)v; }
            return true;
        }
        private static int Next(int v, int c, int s) { int d = s >> 3; if ((c & 4) != 0) d += s; if ((c & 2) != 0) d += s >> 1; if ((c & 1) != 0) d += s >> 2; return Math.Max(-32768, Math.Min(32767, (c & 8) != 0 ? v - d : v + d)); }
    }

    /// <summary>How much speech is still on its way over one line. The buffers of the system hide how slow a line is, so the other side counts what came and says so with every ping.</summary>
    internal sealed class VoiceLine
    {
        /// <summary>More bytes waiting than this, or a piece confirmed so much later (in seconds) than this line can do it: no speech until the line is free again. While somebody speaks a ping goes out ten times a second.</summary>
        public const int MostWaiting = 8192; public const double MostLate = .25;
        private readonly Queue<double> _on = new Queue<double>(); private uint _seen; private double _best = .5, _room = 20; // pieces that may be on the way: fewer as soon as they begin to queue, more while they do not
        public void Forget() { _on.Clear(); _seen = 0; _best = .5; _room = 20; }
        public void Sent(double now) => _on.Enqueue(now);
        /// <summary>False = more was confirmed than was sent.</summary>
        public bool Seen(uint n, double now) { uint k = unchecked(n - _seen); if (k > _on.Count) { _on.Clear(); _seen = n; return false; } if (k > 0) { double at = 0; for (; k > 0; k--) at = _on.Dequeue(); _best = Math.Min(_best + .0002, now - at); _room = now - at > _best + .12 ? Math.Max(4, _room * .7) : Math.Min(100, _room + 2); _seen = n; } return true; }
        public bool Free(Link l, double now) => l.Waiting <= MostWaiting && _on.Count < _room && (_on.Count == 0 || now - _on.Peek() < _best + MostLate);
    }

    /// <summary>"Always on": opens when somebody speaks, closes a moment after the last word, learns how loud the room is.</summary>
    public sealed class VoiceGate
    {
        public const int Tail = 10; private float _room = .004f; private int _left; public bool Open => _left > 0;
        /// <summary>One piece of 40 ms with this loudness (0 to 1, the root of the mean square). True = send it.</summary>
        public bool Step(float loud) { bool speech = loud > Math.Max(.008f, _room * 3); _room = loud < _room ? _room + (loud - _room) * .2f : Math.Min(.05f, _room * 1.004f + .00001f); if (speech) _left = Tail; else if (_left > 0) _left--; return _left > 0; }
        public static float Loudness(short[] pcm) { double s = 0; for (int i = 0; i < pcm.Length; i++) s += (double)pcm[i] * pcm[i]; return (float)(Math.Sqrt(s / pcm.Length) / 32768); }
    }

    /// <summary>
    /// The speech of one player on the way to the ear. Pieces come in uneven steps (<see cref="Push"/>, the game's thread) and go out evenly (<see cref="Read"/>, the
    /// thread of the sound). It waits 80 to 200 ms, as much as the line needs; what is missing fades to silence.
    /// </summary>
    public sealed class VoiceStream
    {
        public const int Least = 80, Most = 200; private const int N = VoiceCodec.Samples, Slots = 64, PerMs = VoiceCodec.Rate / 1000, FadeIn = 80, FadeOut = 320, Over = 160 * PerMs;
        private readonly object _lock = new object(); private readonly short[][] _s = new short[Slots][]; private readonly int[] _have = new int[Slots];
        private bool _on; private int _newest, _at, _i, _wait, _dry, _low = int.MaxValue, _count, _echo; private float _in; private double _base, _jitter, _frac = 1, _speed = 1, _second; private float _a, _b, _c, _d; private short[] _last;
        /// <summary>Pieces played, missing in the middle, and too late to be played.</summary>
        public int Played { get; private set; } public int Lost { get; private set; } public int Late { get; private set; } public int Dry { get; private set; } /// <summary>Left out to catch up after a stop of the picture or the line.</summary>
        public int Skipped { get; private set; }
        /// <summary>What it waits now, in milliseconds.</summary>
        public int Target => (int)Math.Max(Least, Math.Min(Most, _jitter + 20));
        public bool Active { get { lock (_lock) return _on || _echo > 0 || _a != 0 || _b != 0 || _c != 0 || _d != 0; } }
        public VoiceStream() { for (int i = 0; i < Slots; i++) _s[i] = new short[N]; _last = _s[0]; }

        /// <summary>A piece has come. now = seconds of any steady clock.</summary>
        public void Push(int number, byte[] data, int at, int count, double now)
        {
            lock (_lock)
            {
                if (_on && Math.Abs((int)(short)(number - _newest)) > Slots - 14) _on = false; // the speaker began anew
                if (!_on) { _on = true; _newest = _at = number & 0xFFFF; _i = _dry = _count = 0; _in = 0; _wait = Target * PerMs; _low = int.MaxValue; _second = 0; _speed = 1; _base = double.MaxValue; for (int i = 0; i < Slots; i++) _have[i] = int.MinValue; }
                int n = _newest + (short)(number - _newest); double t = now * 1000 - n * VoiceCodec.Seconds * 1000;
                if (_count++ > 1) { _base = Math.Min(_base + .02, t); _jitter = Math.Max(t - _base, _jitter - .4); } // not the first two: the beginning of a word is sent after it was heard
                if (n < _at || n >= _at + Slots) { Late++; return; } int k = n & Slots - 1; if (!VoiceCodec.Unpack(data, at, count, _s[k])) return; _have[k] = n; if (n > _newest) _newest = n;
            }
        }
        /// <summary>The next n samples at this rate. False = silence, nothing was written.</summary>
        public bool Read(float[] into, int n, double rate)
        {
            lock (_lock)
            {
                if (!_on && _echo == 0 && _a == 0 && _b == 0 && _c == 0 && _d == 0) return false;
                if (_on && _wait <= 0) { _low = Math.Min(_low, ((_newest + 1 - _at) * N - _i) / PerMs); if ((_second += n / rate) > 1) { _second = 0; double spare = Target - _jitter; _speed = _low > spare + 25 ? 1.03 : _low < spare - 15 ? .97 : 1; _low = int.MaxValue; } } // more in hand than needed: a little faster, less: a little slower
                double step = VoiceCodec.Rate / rate * _speed;
                for (int i = 0; i < n; i++)
                {
                    while (_frac >= 1) { _frac -= 1; _a = _b; _b = _c; _c = _d; _d = Next(); } float f = (float)_frac; _frac += step;
                    into[i] = _b + .5f * f * (_c - _a + f * (2 * _a - 5 * _b + 4 * _c - _d + f * (3 * (_b - _c) + _d - _a)));
                }
                return true;
            }
        }
        private float Next()
        {
            float e = _echo > 0 ? _last[N - 1 - (FadeOut - _echo)] * (_echo-- / (float)FadeOut) / 32768f : 0; if (!_on) return e; if (_wait > 0) { _wait--; return e; }
            if (_i == 0 && (_newest - _at) * 40 > Target + 120) { int to = _newest - Target / 40; Skipped += to - _at; _at = to; if (_in > 0) { _in = 0; _echo = FadeOut; } } // far too much in hand: what was said during the stop is let go, or everything would be late from now on
            int k = _at & Slots - 1; if (_have[k] == _at) { _dry = 0; _in = Math.Min(1, _in + 1f / FadeIn); float x = _s[k][_i] / 32768f * _in; if (++_i == N) { _i = 0; _last = _s[k]; _at++; Played++; } return e + x; }
            if (_in > 0 && _i == 0) { _in = 0; _echo = FadeOut; e = _last[N - 1] / 32768f; _echo--; } // the last piece runs backwards and fades
            if (_newest > _at) { if (++_i == N) { _i = 0; _at++; Lost++; } } else if (_dry++ == 0) Dry++; else if (_dry > Over) _on = false; return e;
        }
    }
}
