using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace Casino.Net
{
    /// <summary>
    /// Keeps a list of names and values the same on two computers. The host makes the difference to the last one it sent, the friend adds it.
    /// Large differences travel in pieces. Nothing here knows what the names mean.
    /// </summary>
    public static class Mirror
    {
        public const int Piece = 12000, Most = 4 << 20;
        /// <summary>from null = everything. The numbers say between which two states the difference lies.</summary>
        public static byte[] Difference(Dictionary<string, string>? from, Dictionary<string, string> to, int fromNumber, int toNumber)
        {
            var m = new MemoryStream(); using (var z = new DeflateStream(m, CompressionLevel.Optimal, true)) using (var w = new BinaryWriter(z, Encoding.UTF8))
            {
                w.Write(from == null ? 0 : fromNumber); w.Write(toNumber); int n = 0; foreach (var k in to) if (from == null || !from.TryGetValue(k.Key, out var v) || v != k.Value) n++;
                w.Write(n); foreach (var k in to) if (from == null || !from.TryGetValue(k.Key, out var v) || v != k.Value) { w.Write(k.Key); w.Write(k.Value); }
                n = 0; if (from != null) foreach (var k in from.Keys) if (!to.ContainsKey(k)) n++; w.Write(n); if (n > 0) foreach (var k in from!.Keys) if (!to.ContainsKey(k)) w.Write(k);
            }
            return m.ToArray();
        }
        /// <summary>The new list, or null when the difference does not belong to the state we have (then ask for everything). Throws InvalidDataException when it is broken.</summary>
        public static Dictionary<string, string>? Add(Dictionary<string, string>? have, int number, byte[] difference, out int now)
        {
            try
            {
                var all = new MemoryStream(); using (var z = new DeflateStream(new MemoryStream(difference), CompressionMode.Decompress)) { var b = new byte[8192]; int n; while ((n = z.Read(b, 0, b.Length)) > 0) { if (all.Length + n > Most) throw new InvalidDataException("Too long"); all.Write(b, 0, n); } }
                all.Position = 0; var r = new BinaryReader(all, Encoding.UTF8); int from = r.ReadInt32(); now = r.ReadInt32(); if (from != 0 && (have == null || from != number)) return null;
                var d = from == 0 ? new Dictionary<string, string>() : new Dictionary<string, string>(have!); int k = r.ReadInt32(); for (int i = 0; i < k; i++) { string name = r.ReadString(); d[name] = r.ReadString(); } k = r.ReadInt32(); for (int i = 0; i < k; i++) d.Remove(r.ReadString()); return d;
            }
            catch (Exception e) when (e is IOException || e is FormatException || e is ArgumentException || e is OutOfMemoryException) { throw new InvalidDataException("Broken difference: " + e.Message); }
        }
        /// <summary>First byte: 1 = more follows, 0 = the last piece.</summary>
        public static IEnumerable<byte[]> Pieces(byte[] all) { for (int i = 0; i == 0 || i < all.Length; i += Piece) { int n = Math.Min(Piece, all.Length - i); var b = new byte[n + 1]; b[0] = (byte)(i + n < all.Length ? 1 : 0); Array.Copy(all, i, b, 1, n); yield return b; } }
    }

    /// <summary>
    /// Changes of a friend's wallet that the host decided. Each has a number and is sent again after a lost connection until the friend has said that it is booked;
    /// the friend books each number once.
    /// </summary>
    public sealed class Dues
    {
        /// <summary>Books a change of money that may be more than is there: what is missing (rest) is kept and taken from the next money. book - rest always equals change - before.</summary>
        public static (decimal book, decimal rest) Settle(decimal change, decimal missing, decimal balance) { decimal all = change - missing, book = System.Math.Max(all, -System.Math.Max(0, balance)); return (book, book - all); }

        private readonly List<(int number, decimal change, decimal boot)> _open = new List<(int, decimal, decimal)>(); private int _last;
        /// <summary>Sent, not yet confirmed: belongs to the balance already.</summary>
        public decimal Waiting { get { decimal m = 0; foreach (var o in _open) m += o.change; return m; } }
        public byte[] New(decimal change, decimal boot) { _open.Add((++_last, change, boot)); return Write(_open[_open.Count - 1]); }
        public void Confirmed(int number) { _open.RemoveAll(o => o.number <= number); }
        public IEnumerable<byte[]> Again() { foreach (var o in _open) yield return Write(o); }
        private static byte[] Write((int number, decimal change, decimal boot) o) { var m = new MemoryStream(); var w = new BinaryWriter(m); w.Write(o.number); w.Write(o.change); w.Write(o.boot); return m.ToArray(); }
        public static (int number, decimal change, decimal boot) Read(byte[] d) { var r = new BinaryReader(new MemoryStream(d)); return (r.ReadInt32(), r.ReadDecimal(), r.ReadDecimal()); }
    }
}
