namespace Casino.Manager;

/// <summary>Every reason money can come in or go out. Nothing moves the cash without one of these.</summary>
public enum EntryKind
{
    GameWin, Rake, Drinks, MarkerRepaid, GoalReward, LoanTaken, GameSold,          // mostly in
    Wages, Upkeep, Rent, Marketing, Comps, Repairs, MarkerLent, LoanInterest,      // mostly out
    LoanRepaid, GameBought, HouseUpgrade, Training, Hiring, FinesAndTrouble,
    OtherIncome, // luck, bets, gifts, a film crew
    Family,      // for a library on top: the envelope and what belongs to it, in or out
    BillsOpen,   // a cost of the day that was not paid yet (in), and later its payment (out)
    Licence, LateFees, Vouchers, Goods, GoodsSold,
    Insurance, InsurancePaid // for very big wins
}

/// <summary>The money of one day: a total for every kind of entry.</summary>
public sealed partial class DayBook
{
    private decimal[] _amounts = new decimal[Kinds];
    private static readonly int Kinds = Enum.GetValues(typeof(EntryKind)).Length;

    /// <summary>Books from an older save have fewer kinds and are made longer.</summary>
    internal decimal[] Amounts { get => _amounts; set { Array.Resize(ref value, Kinds); _amounts = value!; } }

    /// <summary>What was booked under this kind; money out is negative.</summary>
    public decimal this[EntryKind kind] => Amounts[(int)kind];

    /// <summary>All entries together: how much the cash changed.</summary>
    public decimal CashChange => Amounts.Sum();

    /// <summary>Result of running the house: without loans, buying and selling games, upgrades and goal rewards.</summary>
    public decimal Profit
    {
        get
        {
            decimal sum = 0;
            for (int i = 0; i < Amounts.Length; i++) if (IsRunning((EntryKind)i)) sum += Amounts[i];
            return sum;
        }
    }

    /// <summary>True for entries that belong to running the house, false for investing, loans and rewards.</summary>
    public static bool IsRunning(EntryKind k) => k is not (EntryKind.LoanTaken or EntryKind.LoanRepaid or EntryKind.GameBought
        or EntryKind.GameSold or EntryKind.HouseUpgrade or EntryKind.GoalReward or EntryKind.BillsOpen or EntryKind.Goods or EntryKind.GoodsSold);
}

/// <summary>The books of the house.</summary>
public sealed class Finance
{
    public decimal StartCash { get; internal set; }
    public decimal Cash { get; internal set; }
    public decimal Loan { get; internal set; }
    /// <summary>The bank lends up to this in all; it grows with the stars.</summary>
    public decimal LoanLimit { get; internal set; }
    /// <summary>Interest a day, 0.004 = 0.4 %.</summary>
    public decimal LoanRate { get; internal set; } = 0.004m;
    /// <summary>What guests in the house and guests who left still owe.</summary>
    public decimal MarkersOut { get; internal set; }
    /// <summary>Costs that come at the end of this day if nothing changes: wages, upkeep, rent, interest.</summary>
    public decimal FixedCostsToday { get; internal set; }

    public DayBook Today { get; internal set; } = new();
    public DayBook Total { get; internal set; } = new();

    internal void Book(EntryKind kind, decimal amount)
    {
        Cash += amount;
        Today.Amounts[(int)kind] += amount;
        Total.Amounts[(int)kind] += amount;
    }
}

/// <summary>What the owner reads after closing.</summary>
public sealed partial class DayReport
{
    public int Day { get; internal set; }
    public string Weekday { get; internal set; } = "";
    public DayBook Money { get; internal set; } = new();
    public decimal Profit { get; internal set; }
    public decimal CashAfter { get; internal set; }
    public decimal LoanAfter { get; internal set; }
    public decimal Handle { get; internal set; }
    public decimal Drop { get; internal set; }
    public decimal Win { get; internal set; }
    public double Hold => Drop > 0 ? (double)(Win / Drop) : 0;
    public int Visitors { get; internal set; }
    public int TurnedAway { get; internal set; }
    public int PeakGuests { get; internal set; }
    public double AverageMood { get; internal set; }
    public double StarsBefore { get; internal set; }
    public double StarsAfter { get; internal set; }
    public string BestGame { get; internal set; } = "";
    public string WorstGame { get; internal set; } = "";
    /// <summary>What cost the most mood today, worst first, as short sentences with a way to fix it.</summary>
    public IReadOnlyList<string> Complaints { get; internal set; } = [];
    /// <summary>What guests liked most.</summary>
    public IReadOnlyList<string> Praise { get; internal set; } = [];
}
