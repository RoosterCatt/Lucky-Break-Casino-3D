using System;
using System.Collections.Generic;
using System.Reflection;
using Casino.Core.Economy;
using UnityEngine;

namespace Lbc
{
    /// <summary>
    /// The one way money moves outside the games: gifts, tips, thefts, fines, bets between people. It does not count as a round (no interest, not won or lost).
    /// While the player sits at a table, losses wait until a round has just ended or the player gets up, because chips may lie on the felt.
    /// </summary>
    public static class Purse
    {
        private static readonly MethodInfo Set = typeof(Wallet).GetProperty("Balance").GetSetMethod(true); private static decimal _wait; private static string _why;
        /// <summary>Everything booked since the start, for the check of the tests.</summary>
        public static decimal Total { get; private set; } public static int Count { get; private set; }
        /// <summary>What the player can count on now.</summary>
        public static decimal Balance => Session.Balance + _wait;
        public static void Move(decimal amount, string why, bool seated) { if (amount < 0 && seated) { _wait += amount; _why = why; } else Book(amount, why); }
        /// <summary>A round is over or the player got up: losses that waited are booked.</summary>
        public static void Settle() { if (_wait == 0) return; decimal a = _wait; _wait = 0; Book(a, _why); }
        /// <summary>Money that comes home to a wallet which may not be the one that is playing.</summary>
        internal static void Give(Wallet w, decimal amount) { Set.Invoke(w, new object[] { w.Balance + amount }); if (Session.Player?.Wallet == w) { Total += amount; Count++; Tell(amount, "home"); } }
        private static void Book(decimal amount, string why) { if (Session.Player == null) return; decimal a = Math.Max(amount, -Session.Balance); if (a == 0) return; Set.Invoke(Session.Wallet, new object[] { Session.Balance + a }); Total += a; Count++; Tell(a, why); Session.Save(); }
        private static void Tell(decimal a, string why) { if (GameRoot.Testing) Debug.Log($"PURSE {a} by {why}, now {Session.Balance}"); }
    }
}
