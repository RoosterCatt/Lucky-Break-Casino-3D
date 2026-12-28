using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;

namespace Lbc
{
    /// <summary>What the mob costs, part by part. Only in test runs; in the game every call returns at once.</summary>
    internal static class MobClock
    {
        /// <summary>In test runs, and while a measuring run in the real window asks for it.</summary>
        internal static bool Watch; private static bool On => GameRoot.Testing || Watch;
        private sealed class Part { public double Sum, Worst, Cpu; public int N, Over; }
        private static readonly Dictionary<string, Part> _parts = new Dictionary<string, Part>(); private static readonly List<(double ms, string text)> _peaks = new List<(double, string)>(); private static long _at; private static double _cpu, _frame, _frameCpu, _sum, _worst, _perMs; private static int _frames, _over, _overCpu, _gc, _number; private static bool _in; private static string _parted = "";
        [DllImport("kernel32.dll")] private static extern bool QueryThreadCycleTime(IntPtr thread, out ulong cycles); [DllImport("kernel32.dll")] private static extern IntPtr GetCurrentThread();
        private static double Cpu() { ulong c = (ulong)System.Diagnostics.Stopwatch.GetTimestamp(); if (Keys.Windows) QueryThreadCycleTime(GetCurrentThread(), out c); return c / _perMs; }
        private static void Calibrate() { _perMs = 1; double best = 1; for (int k = 0; k < 5; k++) { var w = Stopwatch.StartNew(); double c = Cpu(); while (w.Elapsed.TotalMilliseconds < 5) { } best = Math.Max(best, (Cpu() - c) / w.Elapsed.TotalMilliseconds); } _perMs = best; }
        /// <summary>A new picture begins: the last one is counted.</summary>
        public static void Frame() { if (!On) return; Close(); if (_perMs == 0) Calibrate(); _frames++; _number++; _in = true; Take(); }
        private static void Close() { if (_frames > 0) { _sum += _frame; _worst = Math.Max(_worst, _frame); if (_frameCpu > 3) _overCpu++; if (_frame > 3) { _over++; _peaks.Add((_frame, $"{_frame:0.0} ms (own work {_frameCpu:0.0}) at {_number}:{_parted}")); if (_peaks.Count > 400) { _peaks.Sort((a, b) => b.ms.CompareTo(a.ms)); _peaks.RemoveRange(200, _peaks.Count - 200); } } } _frame = _frameCpu = 0; _parted = ""; }
        private static void Take() { _at = Stopwatch.GetTimestamp(); _cpu = Cpu(); _gc = GC.CollectionCount(0); }
        /// <summary>Everything since the last call was this.</summary>
        public static void Lap(string what)
        {
            if (!On || _perMs == 0) return; double ms = (Stopwatch.GetTimestamp() - _at) * 1000.0 / Stopwatch.Frequency, cpu = Cpu() - _cpu; int gc = GC.CollectionCount(0) - _gc; if (!_parts.TryGetValue(what, out var p)) _parts[what] = p = new Part(); p.N++; p.Sum += ms; if (ms > p.Worst) { p.Worst = ms; p.Cpu = cpu; } if (ms > 3) p.Over++; _frame += ms; _frameCpu += cpu; if (ms > .5) _parted += $" {what} {ms:0.0}{(gc > 0 ? " with memory clean-up" : "")}"; Take();
        }
        public static void Lap(Casino.Mob.OrderKind k) { if (On) Lap("order " + k); }
        /// <summary>The mob is called from outside its own turn (a round is over, a save).</summary>
        public static void Enter() { if (!On || _perMs == 0) return; if (_in) Lap("rest"); else Take(); }
        public static void Leave() => _in = false;
        public static string Report()
        {
            Close(); _peaks.Sort((a, b) => b.ms.CompareTo(a.ms)); string s = $"SOAK COST mob {_sum / Math.Max(1, _frames):0.000} ms a frame, worst {_worst:0.0} ms, {_over} of {_frames} above 3 ms ({_overCpu} by own work)\nSOAK COST mob parts: " + string.Join("; ", _parts.OrderByDescending(p => p.Value.Worst).Select(p => $"{p.Key} {p.Value.Sum / Math.Max(1, _frames):0.000}, worst {p.Value.Worst:0.0} (own {p.Value.Cpu:0.0}), {p.Value.N} times, {p.Value.Over} above 3")) + "\nSOAK COST mob peaks: " + string.Join(" | ", _peaks.Take(16).Select(p => p.text));
            _parts.Clear(); _peaks.Clear(); _sum = _worst = _frame = _frameCpu = 0; _frames = _over = _overCpu = 0; return s;
        }
    }
}
