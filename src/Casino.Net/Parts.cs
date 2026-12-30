using System;
using System.Collections.Generic;

namespace Casino.Net
{
    /// <summary>
    /// A text that is longer than one free message (<see cref="NetRules.FreeBytes"/>) travels in parts: every part begins with its number and how many there are.
    /// Messages come in the order in which they were sent, so a part out of turn means that the text is broken; the sender says it again later.
    /// </summary>
    public sealed class Parts
    {
        public const int Many = 16;
        private readonly Dictionary<int, List<byte[]>> _have = new Dictionary<int, List<byte[]>>();

        public static List<byte[]> Split(byte[] data, int size)
        {
            size = Math.Min(size, NetRules.FreeBytes - 2); int of = Math.Max(1, (data.Length + size - 1) / size); if (of > Many) throw new ArgumentException("Too long");
            var all = new List<byte[]>(of);
            for (int i = 0; i < of; i++) { int from = i * size, n = Math.Min(size, data.Length - from); var part = new byte[n + 2]; part[0] = (byte)i; part[1] = (byte)of; Array.Copy(data, from, part, 2, n); all.Add(part); }
            return all;
        }
        /// <summary>The whole text when the last part of it is here, before that null. What strangers send is never trusted.</summary>
        public byte[]? Take(int player, byte[] part)
        {
            if (part.Length < 2 || part[1] == 0 || part[1] > Many || part[0] >= part[1]) { _have.Remove(player); return null; }
            if (part[0] == 0) _have[player] = new List<byte[]>(part[1]); if (!_have.TryGetValue(player, out var l)) return null;
            if (l.Count != part[0] || l.Count > 0 && l[0][1] != part[1]) { _have.Remove(player); return null; }
            l.Add(part); if (l.Count < part[1]) return null;
            _have.Remove(player); int n = 0; foreach (var p in l) n += p.Length - 2; var all = new byte[n]; n = 0; foreach (var p in l) { Array.Copy(p, 2, all, n, p.Length - 2); n += p.Length - 2; }
            return all;
        }
        public void Forget(int player) => _have.Remove(player);
    }
}
