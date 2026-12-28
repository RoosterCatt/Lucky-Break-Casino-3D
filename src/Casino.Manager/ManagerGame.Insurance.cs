namespace Casino.Manager;

// Insurance against a very big win. The guest always gets everything; the insurance gives the house what a win is above $10,000.
public sealed partial class ManagerGame
{
    /// <summary>The house carries every win up to here itself.</summary>
    public const decimal WinCoverFrom = 10_000;
    /// <summary>The company wants a fifth more than it will have to pay in the long run.</summary>
    private const double WinCoverMargin = 1.2;
    private const decimal WinCoverLeast = 5;

    /// <summary>Bets above this are not insured.</summary>
    public const decimal WinCoverBet = 500;

    /// <summary>The rare results that can bring more than $10,000 on a bet of up to $500: what they pay to one, and how often they come.
    /// Keno and bingo pay most. Measured with a million rounds of each game and checked in InsuranceTests; keno is worked out.</summary>
    private static readonly Dictionary<GameKind, (decimal Pays, double Chance)[]> BigResults = new()
    {
        [GameKind.Keno] = KenoResults(),
        [GameKind.Bingo] = [(99, 0.0020)],
        [GameKind.Roulette] = [(35, 0.1 / 38)],
        [GameKind.MoneyWheel] = [(40, 0.03 / 54)],
        [GameKind.Scoundrel] = [(30, 0.0010)],
    };

    /// <summary>Guests mark 3 to 7 numbers, each as often as the others; 20 of 80 are drawn.</summary>
    private static (decimal, double)[] KenoResults()
    {
        var list = new List<(decimal, double)>();
        for (int spots = 3; spots < 8; spots++)
            for (int hits = 1; hits <= spots; hits++)
            {
                var drawn = Enumerable.Range(1, hits).Concat(Enumerable.Range(41, 20 - hits)).ToHashSet();
                decimal pays = Casino.Core.Keno.Keno.Returned(Enumerable.Range(1, spots), drawn, 1) - 1;
                if (pays > WinCoverFrom / WinCoverBet) list.Add((pays, Choose(spots, hits) * Choose(80 - spots, 20 - hits) / Choose(80, 20) / 5));
            }
        return list.ToArray();

        static double Choose(int n, int k) { double c = 1; for (int i = 1; i <= k; i++) c = c * (n - k + i) / i; return c; }
    }

    /// <summary>What the insurance pays for a bet like this in the long run.</summary>
    internal static double WinRisk(GameKind kind, decimal stake)
    {
        if (stake > WinCoverBet || !BigResults.TryGetValue(kind, out var results)) return 0;
        double sum = 0;
        foreach (var (pays, chance) in results) if (stake * pays > WinCoverFrom) sum += (double)(stake * pays - WinCoverFrom) * chance;
        return sum;
    }

    /// <summary>Bought: it is paid every morning until it is cancelled.</summary>
    public bool WinCover => _s.WinCover;
    /// <summary>Today is paid for: a big win counts now.</summary>
    public bool WinCoverToday => _s.WinCoverDay == _s.Day;
    /// <summary>What the insurance has cost and paid since the house was opened.</summary>
    public decimal WinCoverCost => _s.WinCoverCost;
    public decimal WinCoverPaid => _s.WinCoverPaid;

    /// <summary>What a day costs now. It follows the bets that were really made in the last days.</summary>
    public decimal WinCoverPrice => Math.Max(WinCoverLeast, (decimal)Math.Ceiling(Math.Max(_s.WinRiskMean, _s.WinRiskToday / 2) * WinCoverMargin));

    public CommandResult SetWinCover(bool on, string? who = null) => Act(who, () =>
    {
        if (!_s.Second) return No("Your house has no phone for this yet.");
        if (on == _s.WinCover) return No(on ? "You have this insurance." : "You do not have this insurance.");
        if (!on) { _s.WinCover = false; return Yes(WinCoverToday ? "Cancelled. Today is still covered." : "Cancelled."); }
        decimal price = WinCoverPrice;
        if (!WinCoverToday && !PayWinCover(price)) return TooPoor(price);
        _s.WinCover = true;
        return Yes($"Insured. Of a very big win you pay the first {Money(WinCoverFrom)}.");
    });

    private bool PayWinCover(decimal price)
    {
        if (!Pay(EntryKind.Insurance, price)) return false;
        _s.WinCoverDay = _s.Day;
        _s.WinCoverCost += price;
        return true;
    }

    private void WinCoverInTheMorning()
    {
        if (!_s.Second) return;
        _s.WinRiskMean = _s.WinRiskMean == 0 ? _s.WinRiskToday : 0.6 * _s.WinRiskMean + 0.4 * _s.WinRiskToday;
        _s.WinRiskToday = 0;
        if (!_s.WinCover || PayWinCover(WinCoverPrice)) return;
        _s.WinCover = false;
        Write(PhoneApp.Bills, "Insurance", "Your insurance has ended", "There was no money in the safe for today. From now on you pay very big wins alone.");
    }

    private void WinCoverPays(Guest g, PlotState p, decimal stake, decimal net)
    {
        if (!_s.Second) return;
        _s.WinRiskToday += WinRisk(p.Kind, stake);
        if (net <= WinCoverFrom || stake > WinCoverBet || !WinCoverToday) return;
        decimal part = net - WinCoverFrom;
        _s.Finance.Book(EntryKind.InsurancePaid, part);
        _s.WinCoverPaid += part;
        Write(PhoneApp.Bills, "Insurance", "A very big win", $"{g.Name} won {Money(net)} at {Catalog.Game(p.Kind).Name}. We pay you {Money(part)} of it.");
    }
}
