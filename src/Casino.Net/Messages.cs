using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Threading.Tasks;

namespace Casino.Net
{
    public static class NetRules
    {
        public const int Protocol = 9, DefaultPort = 27315, MostPlayers = 8;
        public const int NameLength = 20, ChatLength = 200, PasswordLength = 64, LookBytes = 32, PlaceLength = 32, FreeBytes = 1024;
        /// <summary>Longest message a client may send.</summary>
        public const int ClientContent = 1400;
        public const double Timeout = 10, VoiceReach = 14, JoinTime = 10, ReturnTime = 60, MoveEvery = .1, Smoothing = .15;
    }

    /// <summary>Everything that travels. The number is the type byte.</summary>
    internal enum Msg : byte
    {
        // client to host
        Hello = 1, Join = 2, Ping = 3, Move = 4, Chat = 5, Wish = 6, Claim = 7, Table = 8, OwnMoney = 9, Owner = 10, Leave = 11, Voice = 12,
        // host to client
        Challenge = 64, Refused = 65, Welcome = 66, Pong = 67, Players = 68, Frame = 69, Chatted = 70, Told = 71, Places = 72, State = 73, Seats = 74, Settled = 75, Denied = 76, Kicked = 77, OwnerAnswer = 78, OwnerPart = 79, OwnerChange = 80, Voiced = 81
    }

    public enum Refusal { None, WrongVersion, WrongPassword, Full, Banned, TooMany, BadName, NotAGame, Kicked, Unreachable, Lost, Left, HostLeft }

    public sealed class PlayerInfo
    {
        public int Id; public string Name = ""; public byte[] Look = Array.Empty<byte>(); public bool Away, Owner, Host;
        internal static void Io(Pack p, ref PlayerInfo i) { p.New(ref i, Body); }
        private static void Body(Pack p, ref PlayerInfo i) { p.Int(ref i.Id, 1, 255); p.Str(ref i.Name, NetRules.NameLength); p.Bytes(ref i.Look, NetRules.LookBytes); p.Bool(ref i.Away); p.Bool(ref i.Owner); p.Bool(ref i.Host); }
    }

    /// <summary>A round that is over: what one player staked and got back. Numbers go up by one for each player.</summary>
    public sealed class Settlement
    {
        public int Number; public string Table = ""; public int Round; public decimal Staked, Returned;
        public decimal Net => Returned - Staked;
        internal void Io(Pack p) { p.Int(ref Number, 1, int.MaxValue); p.Str(ref Table, NetRules.PlaceLength); p.Int(ref Round, 0, int.MaxValue); p.Money(ref Staked); p.Money(ref Returned); }
    }

    /// <summary>What a player wants at a shared table. The numbers mean something different at each game, see the Tables folder.</summary>
    public sealed class TableAct
    {
        public int Table; public TableOp Op; public int Step, A, B; public decimal Amount; public List<int> List = new List<int>();
        internal void Io(Pack p) { p.Int(ref Table, 0, 255); p.Enum(ref Op, (int)TableOp.Deck); p.Int(ref Step, 0, int.MaxValue); p.Int(ref A, 0, 65535); p.Int(ref B, 0, 65535); p.Money(ref Amount); p.Ints(ref List, 16, 0, 255); }
    }
    public enum TableOp { Watch, Unwatch, Sit, Leave, Bet, Clear, Ready, Act, Deck }

    internal static class Secret
    {
        public static byte[] Random(int n) { var b = new byte[n]; RandomNumberGenerator.Fill(b); return b; }
        /// <summary>Slow on purpose: makes guessing a password from a recorded joining expensive.</summary>
#pragma warning disable SYSLIB0060 // the newer way does not exist in Unity
        public static byte[] Key(string password, byte[] salt) { using var d = new Rfc2898DeriveBytes(password, salt, 20000, HashAlgorithmName.SHA256); return d.GetBytes(32); }
#pragma warning restore SYSLIB0060
        /// <summary>The same beside the game: it takes about a second in Unity.</summary>
        public static Task<byte[]> KeyBeside(string password, byte[] salt) => Task.Run(() => Key(password, salt));
        public static byte[] Proof(byte[] key, byte[] hostNonce, byte[] clientNonce)
        {
            var all = new byte[hostNonce.Length + clientNonce.Length]; hostNonce.CopyTo(all, 0); clientNonce.CopyTo(all, hostNonce.Length); using var h = new HMACSHA256(key); return h.ComputeHash(all);
        }
        public static bool Same(byte[] a, byte[] b) => CryptographicOperations.FixedTimeEquals(a, b);
    }
}
