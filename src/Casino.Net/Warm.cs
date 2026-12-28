using System;
using System.Collections.Generic;
using Casino.Core.Craps;

namespace Casino.Net
{
    /// <summary>
    /// Unity translates every method the moment it is needed for the first time, which stops the picture for some milliseconds.
    /// This plays one round at every table that several can use in a house of its own, without a network and with made-up time.
    /// Call it on another thread while the player still reads the menu; it touches nothing of the real game.
    /// </summary>
    public static class Warm
    {
        public static void Play()
        {
            double now = 1; using var h = new NetHost(); var tables = new SharedTable[] { new SharedRoulette("a"), new SharedMoneyWheel("b"), new SharedBaccarat("c"), new SharedCraps("d"), new SharedKeno("e"), new SharedBingo("f") }; foreach (var t in tables) h.AddTable(t);
            var all = new List<NetClient>(); for (int i = 0; i < 2; i++) all.Add(h.LocalClient(new JoinInfo { Name = "W" + i, Balance = 1000 })); void Go(Func<bool> done) { for (int i = 0; i < 4000 && !done(); i++) { now += .05; foreach (var c in all) c.Pump(now); h.Pump(now); } }
            Go(() => all.TrueForAll(c => c.State == ClientState.In)); h.AddFigure(1, 0, "", new Stance { X = 1 }); h.MoveFigure(1, new Stance { X = 2 }); all[0].Chat("a"); all[0].Claim("a"); all[0].ReportMoney(1); all[0].Move(new Stance { X = 1 }); int k = 0;
            foreach (var t in tables)
            {
                string id = t.Id; k++; for (int i = 0; i < 2; i++) all[i].Sit(id, i); Go(() => all.TrueForAll(c => c.StateOf(id) is { } s && c.MySeat(s) != null)); int round = t.Round; bool craps = t is SharedCraps, keno = t is SharedKeno; int a = craps ? (int)CrapsBetType.PassLine : 0;
                for (int i = 0; i < 2; i++) { all[i].Bet(id, a, 0, 5, keno ? new[] { 1, 2, 3 } : null); all[i].Bet(id, a, 0, 10, keno ? new[] { 1, 2, 3 } : null); all[i].ReadyUp(id); } Go(() => t.Round > round && t.Phase <= TablePhase.Betting); foreach (var c in all) { c.GetUp(id); c.Watch(id, false); }
            }
            Played = k; h.RemoveFigure(1); Go(() => now > 0); foreach (var c in all) c.Dispose();
        }
        /// <summary>Tables played, for tests.</summary>
        public static int Played { get; private set; }
    }
}
