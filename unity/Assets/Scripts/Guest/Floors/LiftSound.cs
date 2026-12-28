using System;
using UnityEngine;

namespace Lbc
{
    /// <summary>Bell, doors and motor of the lift, worked out in code.</summary>
    internal static class LiftSound
    {
        private const int Rate = 22050; private static bool _on;
        public static void Make()
        {
            if (Sound.Clip("lift_bell") != null) return; var r = new System.Random(5); float Sin(float t, float f) => Mathf.Sin(t * f * Mathf.PI * 2);
            // two soft strokes of a small bell: the partials of a bar, the high ones die first
            Put("lift_bell", 2.2f, t => { float s = 0; foreach (var (at, f) in new[] { (0f, 784f), (.38f, 622f) }) if (t >= at) { float q = t - at; s += Mathf.Min(1, q * 400) * (Sin(q, f) * Mathf.Exp(-q * 2.6f) + .35f * Sin(q, f * 2.76f) * Mathf.Exp(-q * 6) + .15f * Sin(q, f * 5.4f) * Mathf.Exp(-q * 12)); } return s * .4f; });
            // rollers: dark noise that swells and stops with a soft knock
            float low = 0, low2 = 0; Put("lift_door", 1.25f, t => { low += (float)(r.NextDouble() * 2 - 1 - low) * .10f; low2 += (low - low2) * .22f; float k = Mathf.Clamp01(t / 1.05f), knock = t > 1.02f ? Mathf.Exp(-(t - 1.02f) * 42) * Sin(t - 1.02f, 92) * .5f : 0; return low2 * 2.2f * Mathf.Sin(k * Mathf.PI) * (1 + .25f * Sin(t, 17)) + knock; });
            // hum of the motor, whole periods in four seconds so that it can go round
            float air = 0; Put("lift_motor", 4, t => { air += (float)(r.NextDouble() * 2 - 1 - air) * .03f; return .20f * Sin(t, 50) + .12f * Sin(t, 100) + .05f * Sin(t, 150.25f) * (1 + .4f * Sin(t, .5f)) + .03f * Sin(t, 300) + air * .6f; });
        }
        private static void Put(string name, float seconds, Func<float, float> wave) { var d = new float[(int)(seconds * Rate)]; for (int i = 0; i < d.Length; i++) d[i] = Mathf.Clamp(wave(i / (float)Rate), -1, 1); var c = AudioClip.Create(name, d.Length, 1, Rate, false); c.SetData(d, 0); Sound.Known(name, c); }
        public static void Stop() { if (_on) Sound.Cut("lift_motor"); _on = false; }
        /// <summary>Every frame: runs while the cabin moves and dies away after it.</summary>
        public static void Motor(bool runs) { if (runs) _on = true; if (_on) Sound.Loop("lift_motor", runs ? .45f : 0); }
    }
}
