using System;
using System.Collections.Generic;

namespace Casino.Net
{
    /// <summary>Where a figure is: metres on the floor, degrees, a pose and a small number the game is free to use.</summary>
    public struct Stance { public float X, Z, Yaw; public byte Pose; public ushort State; /// <summary>Height of the feet over the floor, 0 to 2.55 m (jumping, on a table).</summary>
        public float Y; /// <summary>The head of a player against the shoulders, degrees to the right and up, at most 90. Without Looks nobody turns it: the figure looks about by itself.</summary>
        public float Head, Nod; public bool Looks; }

    /// <summary>The same in 10 bytes: centimetres and 1/256 turns. X has three bytes, because every floor stands 150 m further west and two bytes end at 327 m. Players have two more for the head, in degrees.</summary>
    internal struct Small : IEquatable<Small>
    {
        public int X; public short Z; public byte Yaw, Pose, Y; public ushort State; public sbyte Head; /* Nod: 0 = nobody turns the head, else 91 more than the angle */ public byte Nod;
        public static Small Of(in Stance s) { float y = s.Yaw % 360; if (y < 0) y += 360; return new Small { X = float.IsNaN(s.X) ? 0 : (int)Math.Max(-Pack.MostFar, Math.Min(Pack.MostFar, Math.Round(s.X * 100))), Z = Cm(s.Z), Yaw = float.IsNaN(y) ? (byte)0 : (byte)((int)Math.Round(y * 256 / 360) & 255), Pose = s.Pose, State = s.State, Y = float.IsNaN(s.Y) ? (byte)0 : (byte)Math.Max(0, Math.Min(255, Math.Round(s.Y * 100))), Head = s.Looks ? Deg(s.Head) : (sbyte)0, Nod = s.Looks ? (byte)(Deg(s.Nod) + 91) : (byte)0 }; }
        private static sbyte Deg(float a) => float.IsNaN(a) ? (sbyte)0 : (sbyte)Math.Max(-90, Math.Min(90, Math.Round(a)));
        private static short Cm(float m) => float.IsNaN(m) ? (short)0 : (short)Math.Max(-32767, Math.Min(32767, Math.Round(m * 100)));
        public Stance Full => new Stance { X = X / 100f, Z = Z / 100f, Yaw = Yaw * 360f / 256, Pose = Pose, State = State, Y = Y / 100f, Head = Nod == 0 ? 0 : Head, Nod = Nod == 0 ? 0 : Nod - 91, Looks = Nod != 0 };
        public bool Equals(Small o) => X == o.X && Z == o.Z && Yaw == o.Yaw && Pose == o.Pose && State == o.State && Y == o.Y && Head == o.Head && Nod == o.Nod;
        public void Io(Pack p) { Where(p); Turn(p, true); How(p); }
        public void Where(Pack p) { X = p.Far(X); Z = (short)p.Int(Z, -32767, 32767); Y = (byte)p.Int(Y, 0, 255); }
        public void Turn(Pack p, bool player) { Yaw = (byte)p.Int(Yaw, 0, 255); if (!player) return; Head = (sbyte)p.Int(Head, -90, 90); Nod = (byte)p.Int(Nod, 0, 181); }
        public void How(Pack p) { Pose = (byte)p.Int(Pose, 0, 255); State = (ushort)p.Int(State, 0, 65535); }
    }

    /// <summary>Everybody who moves, as the host knows them: players and crowd.</summary>
    internal sealed class Figures
    {
        public const int PlayerBase = 0xFF00;
        public struct Fig { public int Id; public Small At; public int Look; public string Name; }
        public Fig[] All = new Fig[64]; public int Used; private readonly Dictionary<int, int> _slot = new Dictionary<int, int>(); private readonly Stack<int> _free = new Stack<int>();
        public int Count => _slot.Count;
        public void Set(int id, in Small at) { if (_slot.TryGetValue(id, out int s)) All[s].At = at; }
        public void Add(int id, int look, string name, in Small at)
        {
            if (!_slot.TryGetValue(id, out int s)) { s = _free.Count > 0 ? _free.Pop() : Used++; if (s >= All.Length) Array.Resize(ref All, All.Length * 2); _slot[id] = s; }
            All[s] = new Fig { Id = id, At = at, Look = look, Name = name };
        }
        public void Remove(int id) { if (_slot.Remove(id, out int s)) { All[s] = default; _free.Push(s); } }
        public bool Get(int id, out Fig f) { if (_slot.TryGetValue(id, out int s)) { f = All[s]; return true; } f = default; return false; }
    }

    /// <summary>What one client was told last. The next frame holds only what is different from it.</summary>
    internal sealed class Told
    {
        private struct Was { public int Id; public Small At; public int Look; public string Name; }
        private Was[] _was = new Was[0]; /// <summary>When this client was last compared, so that it knows how long a figure stood still.</summary>
        private uint _last; private const int MostInFrame = 250;
        public void Forget() { Array.Clear(_was, 0, _was.Length); _last = 0; }
        /// <summary>Returns false when there is nothing new. crowd = false leaves the crowd out (the host's own player has it already).</summary>
        public bool Frame(Pack p, Figures f, uint time, int self, bool crowd)
        {
            if (_was.Length < f.Used) Array.Resize(ref _was, f.All.Length); p.Write(); uint t = time; p.UInt(ref t); p.UInt(ref _last); int countAt = p.Pos, n = 0; p.Int(0, 0, 255);
            for (int i = 0; i < f.Used && n < MostInFrame; i++)
            {
                ref var now = ref f.All[i]; ref var was = ref _was[i]; bool there = now.Id != 0 && now.Id != self && (crowd || now.Id >= Figures.PlayerBase);
                if (was.Id != 0 && (!there || was.Id != now.Id)) { p.Int(was.Id, 0, 65535); p.Int(16, 0, 31); was = default; n++; }
                if (!there || n >= MostInFrame) continue;
                bool fresh = was.Id == 0; int flags = (fresh || now.At.X != was.At.X || now.At.Z != was.At.Z || now.At.Y != was.At.Y ? 1 : 0) | (fresh || now.At.Yaw != was.At.Yaw || now.At.Head != was.At.Head || now.At.Nod != was.At.Nod ? 2 : 0) | (fresh || now.At.Pose != was.At.Pose || now.At.State != was.At.State ? 4 : 0) | (fresh || now.Look != was.Look || now.Name != was.Name ? 8 : 0);
                if (flags == 0) continue;
                p.Int(now.Id, 0, 65535); p.Int(flags, 0, 31); if ((flags & 1) != 0) now.At.Where(p); if ((flags & 2) != 0) now.At.Turn(p, now.Id >= Figures.PlayerBase); if ((flags & 4) != 0) now.At.How(p);
                if ((flags & 8) != 0) { p.Int(now.Look, int.MinValue, int.MaxValue); string s = now.Name; p.Str(ref s, NetRules.NameLength); }
                was.Id = now.Id; was.At = now.At; was.Look = now.Look; was.Name = now.Name; n++;
            }
            _last = time; p.Data[countAt] = (byte)n; return n > 0; // also without news: then everybody stood still until now
        }
    }

    /// <summary>Somebody else in the room as this player sees them, smoothed. Read it after Pump.</summary>
    public sealed class RemoteFigure
    {
        /// <summary>The number of the crowd figure, or of the player when <see cref="IsPlayer"/>.</summary>
        public int Id { get; internal set; }
        public bool IsPlayer { get; internal set; }
        public int Look { get; internal set; }
        public string Name { get; internal set; } = "";
        /// <summary>Where to draw it now, about 150 ms behind.</summary>
        public Stance At { get; private set; }

        internal Small Last; private const int N = 16; private readonly uint[] _t = new uint[N]; private readonly Small[] _s = new Small[N]; private int _n;
        internal void Add(uint time, uint before, in Small s)
        {
            // It was not in the frames since its last change, so it stood still until the frame before this one.
            if (_n > 0 && before > _t[_n - 1] && before < time) Push(before, _s[_n - 1]);
            Push(time, s); Last = s;
        }
        private void Push(uint t, in Small s) { if (_n == N) { Array.Copy(_t, 1, _t, 0, N - 1); Array.Copy(_s, 1, _s, 0, N - 1); _n--; } _t[_n] = t; _s[_n++] = s; }
        internal void Step(double hostMs)
        {
            if (_n == 0) return; int k = _n - 1; while (k > 0 && _t[k] > hostMs) k--;
            var a = _s[k]; if (k == _n - 1 || _t[k] > hostMs) { At = a.Full; return; }
            var b = _s[k + 1]; float f = (float)((hostMs - _t[k]) / Math.Max(1.0, _t[k + 1] - _t[k])); var A = a.Full; var B = b.Full;
            float dx = B.X - A.X, dz = B.Z - A.Z; if (dx * dx + dz * dz > 16) f = f < 1 ? 0 : 1; // further than four metres is a jump, not a walk
            float turn = B.Yaw - A.Yaw; if (turn > 180) turn -= 360; if (turn < -180) turn += 360; float yaw = A.Yaw + turn * f; if (yaw < 0) yaw += 360; if (yaw >= 360) yaw -= 360;
            bool looks = A.Looks && B.Looks; At = new Stance { X = A.X + dx * f, Z = A.Z + dz * f, Yaw = yaw, Pose = A.Pose, State = A.State, Y = A.Y + (B.Y - A.Y) * f, Looks = A.Looks, Head = looks ? A.Head + (B.Head - A.Head) * f : A.Head, Nod = looks ? A.Nod + (B.Nod - A.Nod) * f : A.Nod };
        }
    }
}
