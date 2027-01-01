using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Casino.Net
{
    /// <summary>
    /// Writes or reads plain data. One method per class describes both directions: <c>p.Int(ref Seat, 0, 7)</c> writes the
    /// field or reads it. Reading never throws: anything out of range or too short sets <see cref="Bad"/> and gives zeros.
    /// Writing something out of range throws, because that is a mistake of our own.
    /// </summary>
    public sealed class Pack
    {
        private static readonly UTF8Encoding Utf = new UTF8Encoding(false, true);
        public const decimal MostMoney = 1_000_000_000_000m;

        public byte[] Data; public int Pos, End;
        public bool Writing { get; private set; }
        public bool Bad { get; private set; }
        public Pack(int room = 256) { Data = new byte[room]; }

        public Pack Write() { Writing = true; Bad = false; Pos = End = 0; return this; }
        /// <summary>Reads from somebody's buffer without copying; only valid until that buffer changes.</summary>
        public Pack Read(byte[] data, int at, int count) { Writing = false; Bad = false; Data = data; Pos = at; End = at + count; return this; }
        /// <summary>True when everything was read, nothing left over and nothing wrong.</summary>
        public bool Clean => !Bad && Pos == End;
        public void Fail() { if (Writing) throw new ArgumentException("Value out of range"); Bad = true; Pos = End; }
        public byte[] ToArray() { var a = new byte[Pos]; Buffer.BlockCopy(Data, 0, a, 0, Pos); return a; }

        private bool Room(int n)
        {
            if (Writing) { if (Pos + n > Data.Length) Array.Resize(ref Data, Math.Max(Data.Length * 2, Pos + n)); return true; }
            if (Bad || n < 0 || End - Pos < n) { Bad = true; Pos = End; return false; }
            return true;
        }

        public void Raw(ref ulong v, int bytes)
        {
            if (!Room(bytes)) { v = 0; return; }
            if (Writing) for (int i = 0; i < bytes; i++) Data[Pos++] = (byte)(v >> (8 * i));
            else { v = 0; for (int i = 0; i < bytes; i++) v |= (ulong)Data[Pos++] << (8 * i); }
        }
        /// <summary>A whole number between min and max, in as few whole bytes as the range needs.</summary>
        public void Int(ref int v, int min, int max)
        {
            uint span = (uint)((long)max - min); int bytes = span <= 0xFF ? 1 : span <= 0xFFFF ? 2 : 4;
            if (Writing && (v < min || v > max)) Fail();
            ulong u = Writing ? (ulong)((long)v - min) : 0; Raw(ref u, bytes);
            if (Writing) return;
            if (u > span) { Fail(); u = 0; }
            v = (int)((long)u + min);
        }
        public int Int(int v, int min, int max) { Int(ref v, min, max); return v; }
        /// <summary>The furthest a figure can stand from the middle of the hall, in centimetres (20 km).</summary>
        public const int MostFar = 2_000_000;
        /// <summary>A whole number up to <see cref="MostFar"/> on both sides, in three bytes.</summary>
        public int Far(int v) { if (Writing && (v < -MostFar || v > MostFar)) Fail(); ulong u = Writing ? (ulong)(v + MostFar) : 0; Raw(ref u, 3); if (Writing) return v; if (u > 2 * MostFar) { Fail(); return 0; } return (int)u - MostFar; }
        public void Bool(ref bool v) { int i = v ? 1 : 0; Int(ref i, 0, 1); v = i == 1; }
        public void UInt(ref uint v) { ulong u = v; Raw(ref u, 4); v = (uint)u; }
        public void Enum<T>(ref T v, int max) where T : struct, Enum
        {
            int i = Writing ? Convert.ToInt32(v, CultureInfo.InvariantCulture) : 0; Int(ref i, 0, max); if (!Writing) v = (T)System.Enum.ToObject(typeof(T), i);
        }
        /// <summary>Money in whole cents. Fractions of a cent are cut off.</summary>
        public void Money(ref decimal v, bool negative = false)
        {
            if (Writing) { if (v > MostMoney || v < (negative ? -MostMoney : 0)) Fail(); ulong u = (ulong)(long)decimal.Truncate(v * 100); Raw(ref u, 8); return; }
            ulong r = 0; Raw(ref r, 8); decimal m = (long)r / 100m; if (m > MostMoney || m < (negative ? -MostMoney : 0)) { Fail(); m = 0; } v = m;
        }
        /// <summary>Money to the last digit: some slots pay thirds of a cent, and both sides must have the same balance.</summary>
        public void Exact(ref decimal v, bool negative = false)
        {
            if (Writing) { if (v > MostMoney || v < (negative ? -MostMoney : 0)) Fail(); var b = decimal.GetBits(v); foreach (int i in b) { ulong u = (uint)i; Raw(ref u, 4); } return; }
            ulong lo = 0, mid = 0, hi = 0, f = 0; Raw(ref lo, 4); Raw(ref mid, 4); Raw(ref hi, 4); Raw(ref f, 4); int scale = (int)(f >> 16 & 0xFF); if ((f & 0x7F00FFFF) != 0 || scale > 28) { Fail(); v = 0; return; }
            v = new decimal((int)(uint)lo, (int)(uint)mid, (int)(uint)hi, f >> 31 != 0, (byte)scale); if (v > MostMoney || v < (negative ? -MostMoney : 0)) { Fail(); v = 0; }
        }
        public void Str(ref string v, int maxChars)
        {
            int max = maxChars * 3;
            if (Writing) { v ??= ""; if (v.Length > maxChars) Fail(); int n = Utf.GetByteCount(v); Int(ref n, 0, max); Room(n); Pos += Utf.GetBytes(v, 0, v.Length, Data, Pos); return; }
            int c = 0; Int(ref c, 0, max); if (!Room(c)) { v = ""; return; }
            try { v = Utf.GetString(Data, Pos, c); Pos += c; if (v.Length > maxChars) { Fail(); v = ""; } } catch (ArgumentException) { Fail(); v = ""; }
        }
        public void Bytes(ref byte[] v, int max)
        {
            int n = Writing ? (v ??= Array.Empty<byte>()).Length : 0; Int(ref n, 0, max);
            if (!Room(n)) { v = Array.Empty<byte>(); return; }
            if (Writing) Buffer.BlockCopy(v, 0, Data, Pos, n); else { v = new byte[n]; Buffer.BlockCopy(Data, Pos, v, 0, n); }
            Pos += n;
        }
        /// <summary>Writes a part of somebody's bytes as they are.</summary>
        public void Copy(byte[] from, int at, int n) { if (!Writing) throw new InvalidOperationException(); Room(n); Buffer.BlockCopy(from, at, Data, Pos, n); Pos += n; }
        public delegate void Item<T>(Pack p, ref T item);
        public void List<T>(ref List<T> list, int max, Item<T> item)
        {
            list ??= new List<T>(); int n = list.Count; Int(ref n, 0, max);
            if (Writing) { for (int i = 0; i < n; i++) { var x = list[i]; item(this, ref x); } return; }
            list.Clear(); for (int i = 0; i < n && !Bad; i++) { T x = default!; item(this, ref x); list.Add(x); }
        }
        public void Ints(ref List<int> list, int max, int low, int high)
        {
            list ??= new List<int>(); int n = list.Count; Int(ref n, 0, max);
            if (Writing) { for (int i = 0; i < n; i++) Int(list[i], low, high); return; }
            list.Clear(); for (int i = 0; i < n && !Bad; i++) list.Add(Int(0, low, high));
        }
        public void New<T>(ref T v, Item<T> item) where T : class, new() { if (!Writing) v = new T(); item(this, ref v); }
    }

    public static class Text
    {
        /// <summary>One line of plain text: no control characters, no invisible direction marks, no broken characters, not too long.</summary>
        public static string Clean(string? s, int max)
        {
            if (string.IsNullOrEmpty(s)) return ""; var b = new StringBuilder(Math.Min(s.Length, max));
            for (int i = 0; i < s.Length && b.Length < max; i++)
            {
                char c = s[i];
                if (char.IsHighSurrogate(c)) { if (i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]) && b.Length + 2 <= max) { b.Append(c).Append(s[++i]); } continue; }
                if (char.IsLowSurrogate(c)) continue;
                var k = CharUnicodeInfo.GetUnicodeCategory(c);
                if (k == UnicodeCategory.Control || k == UnicodeCategory.Format || k == UnicodeCategory.LineSeparator || k == UnicodeCategory.ParagraphSeparator || k == UnicodeCategory.PrivateUse || k == UnicodeCategory.OtherNotAssigned) { if (c == '\n' || c == '\t') b.Append(' '); continue; }
                b.Append(c);
            }
            return b.ToString().Trim();
        }
    }
}
