using System;
using System.Collections.Generic;
using System.Linq;
using Casino.Core;
using Casino.Core.Slots;

namespace Lbc.Games
{
    /// <summary>
    /// The rules of the slot machine with the big wheel on top: three reels, one line, and a wheel symbol on the third
    /// reel that starts the wheel once in 30 games. Every prize is a multiple of the bet, so the return is the same for every
    /// bet: 94.0 percent (worked out exactly by artifacts/pt2/wheel/check). No Unity in here.
    /// It takes the place of the 2D game's last machine; that one still keeps the jackpot (see <see cref="Bank"/>).
    /// </summary>
    public static class FortuneRules
    {
        public const string Id = "fortune-reels", Name = "Golden Wheel", BankId = "wheel-of-fortune", TopTier = "Grand"; public const int Stops = 60;
        /// <summary>The machine of the 2D game whose growing jackpot is paid here.</summary>
        public static SlotMachine Bank => SlotCatalog.All.First(m => m.Id == BankId);

        // ---- reels: how many of the 60 places each symbol has

        private static readonly (string id, string name, int a, int b, int c)[] Strip =
        {
            ("wild", "Wild diamond", 2, 2, 2), ("seven", "Red seven", 4, 4, 4), ("bar3", "Three bars", 6, 6, 6), ("bar2", "Two bars", 8, 8, 8),
            ("bar1", "One bar", 10, 10, 10), ("cherry", "Cherry", 6, 8, 6), ("lemon", "Lemon", 24, 22, 22), ("turn", "Wheel", 0, 0, 2)
        };
        private static readonly (string id, int n, int pays)[] Table =
        {
            ("wild", 3, 500), ("seven", 3, 80), ("bar3", 3, 25), ("bar2", 3, 10), ("bar1", 3, 5), ("cherry", 3, 10), ("cherry", 2, 3), ("cherry", 1, 1), ("lemon", 3, 2)
        };
        private static SlotMachine _machine; public static SlotMachine Machine => _machine ??= Make();

        private static SlotMachine Make()
        {
            var symbols = Strip.Select(s => new SlotSymbol(s.id, s.name, "") { IsWild = s.id == "wild" }).ToList(); Reel Of(Func<(string id, string name, int a, int b, int c), int> n) => new Reel(Spread(Strip.Select((s, i) => (symbols[i], n(s))).ToList()));
            // the class has "required" parts, which Unity's older compiler refuses in "new SlotMachine { ... }": set by name instead
            var m = Activator.CreateInstance<SlotMachine>(); void Set(string part, object v) => typeof(SlotMachine).GetProperty(part).SetValue(m, v);
            Set("Id", Id); Set("Name", Name); Set("Theme", "Spin the big wheel"); Set("Blurb", "Three reels, one line and a big wheel."); Set("Reels", new[] { Of(s => s.a), Of(s => s.b), Of(s => s.c) }); Set("RowCount", 1); Set("Paylines", new[] { new[] { 0, 0, 0 } });
            Set("PayTable", Table.Select(t => new PayRule(t.id, t.n, t.pays)).ToArray()); Set("Symbols", symbols); Set("Denominations", new[] { 1m, 2m, 5m, 10m, 20m }); Set("MaxBetLevel", 5); m.Validate(); return m;
        }
        /// <summary>Lays the symbols round the reel so that equal ones stand far apart.</summary>
        private static List<SlotSymbol> Spread(List<(SlotSymbol s, int n)> of)
        {
            int all = of.Sum(o => o.n); var places = new List<(double at, SlotSymbol s)>(); for (int i = 0; i < of.Count; i++) for (int k = 0; k < of[i].n; k++) places.Add(((k + .5) / of[i].n + i * .0137, of[i].s)); if (all != Stops) throw new InvalidOperationException("reel has " + all + " places"); return places.OrderBy(p => p.at).Select(p => p.s).ToList();
        }

        // ---- the wheel

        public enum Kind { Money, Again, Jackpot }
        /// <summary>One of the 24 equal pieces of the wheel, clockwise from the top. Times = prize as a multiple of the bet; Weight = how often it comes, as in real machines not the same for all.</summary>
        public readonly struct Piece { public readonly Kind Kind; public readonly int Times, Weight; public Piece(Kind kind, int times, int weight) { Kind = kind; Times = times; Weight = weight; } }
        private static Piece M(int times) => new Piece(Kind.Money, times, times switch { 5 => 70, 6 => 65, 8 => 60, 10 => 50, 12 => 45, 15 => 50, 20 => 45, 25 => 35, 30 => 28, 50 => 16, _ => 7 });
        public const int AgainFactor = 2;
        public static readonly IReadOnlyList<Piece> Wheel = new[]
        {
            new Piece(Kind.Jackpot, 0, 0), M(5), M(20), M(8), M(5), M(50), M(6), M(10), new Piece(Kind.Again, 0, 40), M(5), M(25), M(8),
            M(100), M(6), M(10), M(15), M(5), M(30), M(8), M(12), M(6), M(15), M(10), M(20)
        };
        /// <summary>Chance of the jackpot in one turn of the wheel, for each dollar of the bet: at its lowest it gives back 1 percent of all bets, whatever the bet.</summary>
        public static double JackpotChance(decimal bet) => .01 * 30 * (double)bet / 25000;

        /// <summary>One start of the wheel: the piece it stops on, and after "again" the second one. Times = the prize as a multiple of the bet.</summary>
        public sealed class Turn { public int First, Second = -1, Times; public bool Jackpot; public int Last => Second >= 0 ? Second : First; }

        /// <summary>Does the wheel symbol stand on the line?</summary>
        public static bool Starts(SpinResult r) => r.Grid[0][2].Id == "turn";
        public static Turn Spin(IRng rng, decimal bet)
        {
            if (rng.NextDouble() < JackpotChance(bet)) return new Turn { First = Index(Kind.Jackpot), Jackpot = true }; int a = Pick(rng, true); if (Wheel[a].Kind != Kind.Again) return new Turn { First = a, Times = Wheel[a].Times }; int b = Pick(rng, false); return new Turn { First = a, Second = b, Times = Wheel[b].Times * AgainFactor };
        }
        private static int Index(Kind k) { for (int i = 0; i < Wheel.Count; i++) if (Wheel[i].Kind == k) return i; return -1; }
        private static int Pick(IRng rng, bool again)
        {
            int Weight(Piece p) => p.Kind == Kind.Again && !again ? 0 : p.Weight; int left = rng.Next(0, Wheel.Sum(Weight)); for (int i = 0; ; i++) if ((left -= Weight(Wheel[i])) < 0) return i;
        }
        /// <summary>The top and usual wheel prizes for the pay glass.</summary>
        public static (int low, int high) Range => (Wheel.Where(p => p.Kind == Kind.Money).Min(p => p.Times), Wheel.Where(p => p.Kind == Kind.Money).Max(p => p.Times));
    }
}
