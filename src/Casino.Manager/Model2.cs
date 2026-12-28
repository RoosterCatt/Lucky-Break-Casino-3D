namespace Casino.Manager;

// What the second version of the owner mode adds to the things the app reads.

/// <summary>A thing from Goods that the house owns: on its way, in its crate, or standing somewhere. The id for commands is Key ("g12").</summary>
public sealed class PlacedGood
{
    public int Id { get; internal set; }
    public string Key => "g" + Id;
    /// <summary>The id in Goods.</summary>
    public string Good { get; internal set; } = "";
    public string Area { get; internal set; } = "";
    public double X { get; internal set; }
    public double Z { get; internal set; }
    public double Yaw { get; internal set; }
    public bool Stored { get; internal set; } = true;
    public double ReadyAt { get; internal set; }
}

public enum Wall { All, North, East, South, West }

/// <summary>What is on the walls, the floor and the ceiling of a room: ids in Goods, "" = as it was built.</summary>
public sealed class RoomLook
{
    public string Area { get; internal set; } = "";
    public string North { get; internal set; } = "";
    public string East { get; internal set; } = "";
    public string South { get; internal set; } = "";
    public string West { get; internal set; } = "";
    public string Floor { get; internal set; } = "";
    public string Ceiling { get; internal set; } = "";
    public string Neon { get; internal set; } = "";
}

/// <summary>How a room feels now. Style 30 is a bare room, 100 is perfect.</summary>
public sealed class RoomInfo
{
    public string Area { get; internal set; } = "";
    public string Name { get; internal set; } = "";
    public int Style { get; internal set; } = 30;
    public int Comfort { get; internal set; }
    /// <summary>The taste that rules here, and how much of the room follows it, 0..1.</summary>
    public Taste Taste { get; internal set; }
    public double Match { get; internal set; } = 1;
    /// <summary>What to do next, one short sentence.</summary>
    public string Hint { get; internal set; } = "";
    /// <summary>The level that opens the room for things of your own.</summary>
    public int Level { get; internal set; } = 1;

    // Per minute and guest in this room; Pull is a factor for the choice of a game, Waiting for the bad mood of waiting.
    internal double Mood, Rest, Pull = 1, Waiting = 1;
}

/// <summary>A thing on the floor as a turned rectangle. Id is a plot id or a goods key.</summary>
public readonly record struct Footprint(string Id, double X, double Z, double Yaw, double Width, double Depth)
{
    /// <summary>The four corners in metres, in order round the rectangle.</summary>
    public (double X, double Z)[] Corners()
    {
        double a = Yaw * Math.PI / 180, cx = Math.Cos(a) * Width / 2, cz = -Math.Sin(a) * Width / 2, dx = Math.Sin(a) * Depth / 2, dz = Math.Cos(a) * Depth / 2;
        return [(X - cx - dx, Z - cz - dz), (X + cx - dx, Z + cz - dz), (X + cx + dx, Z + cz + dz), (X - cx + dx, Z - cz + dz)];
    }

    public bool Overlaps(Footprint o)
    {
        var a = Corners();
        var b = o.Corners();
        return !Apart(a, b) && !Apart(b, a);

        // Two rectangles are apart when a line along a side of one of them lies between them.
        static bool Apart((double X, double Z)[] p, (double X, double Z)[] q)
        {
            for (int i = 0; i < 2; i++)
            {
                double nx = p[i + 1].Z - p[i].Z, nz = p[i].X - p[i + 1].X, length = Math.Sqrt(nx * nx + nz * nz);
                if (length < 1e-9) continue;
                double pLow = double.MaxValue, pHigh = double.MinValue, qLow = double.MaxValue, qHigh = double.MinValue;
                foreach (var c in p) { double t = (c.X * nx + c.Z * nz) / length; pLow = Math.Min(pLow, t); pHigh = Math.Max(pHigh, t); }
                foreach (var c in q) { double t = (c.X * nx + c.Z * nz) / length; qLow = Math.Min(qLow, t); qHigh = Math.Max(qHigh, t); }
                if (pHigh < qLow + 0.01 || qHigh < pLow + 0.01) return true;
            }
            return false;
        }
    }
}

/// <summary>The game answers this: with the thing there, can everybody still get to every seat, to the dealer's place, to the doors?
/// Returns "" when all is well, else about three words: "Blocks the door."</summary>
public interface IWays
{
    string Why(Footprint thing, IReadOnlyList<Footprint> others);
}

public enum BillKind { Wages, Power, Rent, Loan, Licence }

/// <summary>A bill grows every night until its date; then the next one begins.</summary>
public sealed class Bill
{
    public int Id { get; internal set; }
    public BillKind Kind { get; internal set; }
    public decimal Amount { get; internal set; }
    /// <summary>Late fees, part of Amount.</summary>
    public decimal Fee { get; internal set; }
    public int FirstDay { get; internal set; }
    /// <summary>To be paid before the doors close on this day.</summary>
    public int DueDay { get; internal set; }
    public string Name => Kind switch { BillKind.Wages => "Wages", BillKind.Power => "Power and upkeep", BillKind.Rent => "Rent", BillKind.Loan => "Bank interest", _ => "Licence" };
}

/// <summary>The apps of the phone, for messages and red numbers.</summary>
public enum PhoneApp { Shop, Bills, Staff, Marketing, Money, Guests, Debts, Goals, Messages }

public sealed class MessageOption
{
    public string Text { get; internal set; } = "";
    public string Hint { get; internal set; } = "";
    /// <summary>What it does: "borrow", "sell", "delay", "debt", "pay", "payall", "manage", "none".</summary>
    internal string Does { get; set; } = "none";
    internal string What { get; set; } = "";
    internal decimal Amount { get; set; }
}

/// <summary>A message in the phone. With options it waits for an answer, but never stops the game.</summary>
public sealed class PhoneMessage
{
    public int Id { get; internal set; }
    public int Day { get; internal set; }
    public double Minute { get; internal set; }
    public string Time => ManagerGame.ClockText(Minute);
    public PhoneApp App { get; internal set; }
    public string From { get; internal set; } = "";
    public string Title { get; internal set; } = "";
    public string Text { get; internal set; } = "";
    public IReadOnlyList<MessageOption> Options { get; internal set; } = [];
    public bool Read { get; internal set; }
    /// <summary>The option that was chosen, -1 while open.</summary>
    public int Answer { get; internal set; } = -1;
    /// <summary>What came of the answer, or why it is too late.</summary>
    public string Reply { get; internal set; } = "";
    public string AnsweredBy { get; internal set; } = "";
    /// <summary>The guest it is about, 0 for none.</summary>
    public int GuestId { get; internal set; }
    /// <summary>The debtor it is about, 0 for none.</summary>
    public int DebtorId { get; internal set; }
    public bool Open => Options.Count > 0 && Answer < 0 && Reply.Length == 0;
}

/// <summary>Somebody who is not let in any more.</summary>
public sealed class BlackListed
{
    public int Id { get; internal set; }
    public string Name { get; internal set; } = "";
    public int Look { get; internal set; }
    public int Day { get; internal set; }
    /// <summary>What they owed when they were put on the list.</summary>
    public decimal Owes { get; internal set; }
    public string By { get; internal set; } = "";
    internal int DebtorId { get; set; }
    internal bool Crook { get; set; }
}

/// <summary>What an owner did, for a list that all owners can read.</summary>
public sealed class OwnerAct
{
    public int Day { get; internal set; }
    public double Minute { get; internal set; }
    public string Who { get; internal set; } = "";
    public string What { get; internal set; } = "";
}

/// <summary>One line of a money list, in whole dollars. The lines of a list always add up to its result.</summary>
public sealed record MoneyLine(string Name, decimal Amount);

/// <summary>The numbers of one game for its card.</summary>
public sealed record GameNumbers(GameStats Today, GameStats SevenDays, GameStats All, double PromisedEdge);

public enum DebtAction { FriendlyWord, Plan, NoMoreCredit, LetGo, HoldNextWin, Security, Family }
/// <summary>What the debtor did.</summary>
public enum DebtResult { Paid, PaidPart, Promises, Cries, Lies, Angry, Leaves, Police, Agreed, Thanks, Gone }
/// <summary>Why somebody does not pay. Hidden; asking around gives a guess.</summary>
internal enum DebtorTruth { BadLuck, Forgetful, Gambler, NeverMeant }

/// <summary>One of the seven ways, for one debtor. Ok is false with a reason in Why.</summary>
public sealed record DebtChoice(DebtAction Action, string Text, string Hint, bool Ok, string Why);

/// <summary>The file of a guest who owes money: in the house (Guest.File, the amount is Guest.Debt) or outside (Debtors, Amount).</summary>
public sealed partial class Debtor
{
    public int Id { get; internal set; }
    public int Look { get; internal set; }
    /// <summary>The day the first money was lent.</summary>
    public int SinceDay { get; internal set; }
    public decimal Lent { get; internal set; }
    public decimal PaidBack { get; internal set; }
    /// <summary>How often this guest came back with the debt.</summary>
    public int Visits { get; internal set; }
    /// <summary>With a plan: this much on every visit, else 0.</summary>
    public decimal PlanPart { get; internal set; }
    public bool NoMoreCredit { get; internal set; }
    public bool HoldNextWin { get; internal set; }
    /// <summary>The family has it now.</summary>
    public bool WithFamily { get; internal set; }
    /// <summary>What people say about them, "" if nobody was asked.</summary>
    public string Heard { get; internal set; } = "";
    /// <summary>The last thing that happened, one short sentence.</summary>
    public string Last { get; internal set; } = "";
    public int LastTalkDay { get; internal set; }
    internal DebtorTruth Truth { get; set; }
    internal DebtorTruth Guess { get; set; }
    internal int[] Tried { get; set; } = new int[7];
    internal double GoodWill { get; set; }
    internal string Archetype { get; set; } = "";
}

/// <summary>One row of the Debts app.</summary>
public sealed record DebtRow(Debtor File, string Name, decimal Amount, int Days, int GuestId)
{
    public bool InTheHouse => GuestId != 0;
}

public sealed partial class DayBook
{
    /// <summary>The words for a kind of entry.</summary>
    public static string NameOf(EntryKind k) => k switch
    {
        EntryKind.GameWin => "Win from games", EntryKind.Rake => "Poker rake", EntryKind.Drinks => "Drinks", EntryKind.MarkerRepaid => "Guests paid back",
        EntryKind.GoalReward => "Goal rewards", EntryKind.LoanTaken => "Bank loan taken", EntryKind.GameSold => "Games sold", EntryKind.Wages => "Wages",
        EntryKind.Upkeep => "Power and upkeep", EntryKind.Rent => "Rent", EntryKind.Marketing => "Marketing", EntryKind.Comps => "Comps", EntryKind.Repairs => "Repairs",
        EntryKind.MarkerLent => "Lent to guests", EntryKind.LoanInterest => "Bank interest", EntryKind.LoanRepaid => "Bank loan paid back", EntryKind.GameBought => "Games bought",
        EntryKind.HouseUpgrade => "House upgrades", EntryKind.Training => "Training", EntryKind.Hiring => "Hiring", EntryKind.FinesAndTrouble => "Fines and trouble",
        EntryKind.OtherIncome => "Other income", EntryKind.Family => "The family", EntryKind.BillsOpen => "Bills still to pay", EntryKind.Licence => "Licence",
        EntryKind.LateFees => "Late fees", EntryKind.Insurance => "Insurance", EntryKind.InsurancePaid => "Paid by the insurance", EntryKind.Vouchers => "Vouchers", EntryKind.Goods => "Furniture and decoration", _ => "Decoration sold",
    };

    /// <summary>Running the house: these lines add up to the rounded Profit.</summary>
    public IReadOnlyList<MoneyLine> HouseLines => Lines(true, Profit);
    /// <summary>Buying, loans and rewards: these add up to the rounded cash change less the rounded profit.</summary>
    public IReadOnlyList<MoneyLine> OtherLines => Lines(false, Whole(CashChange) - Whole(Profit));

    internal static decimal Whole(decimal x) => Math.Round(x, MidpointRounding.AwayFromZero);

    private List<MoneyLine> Lines(bool running, decimal total)
    {
        var lines = new List<(EntryKind Kind, decimal Exact, decimal Shown)>();
        foreach (EntryKind k in Enum.GetValues(typeof(EntryKind))) if (IsRunning(k) == running && this[k] != 0) lines.Add((k, this[k], Whole(this[k])));
        // Cents are given to the lines that lost most by rounding, so the whole dollars still add up.
        decimal gap = Whole(total) - lines.Sum(l => l.Shown);
        while (gap != 0 && lines.Count > 0)
        {
            decimal step = Math.Sign(gap);
            int best = 0;
            for (int i = 1; i < lines.Count; i++) if ((lines[i].Exact - lines[i].Shown) * step > (lines[best].Exact - lines[best].Shown) * step) best = i;
            lines[best] = (lines[best].Kind, lines[best].Exact, lines[best].Shown + step);
            gap -= step;
        }
        return lines.Where(l => l.Shown != 0).Select(l => new MoneyLine(NameOf(l.Kind), l.Shown)).ToList();
    }

    internal void Add(DayBook o) { for (int i = 0; i < _amounts.Length; i++) _amounts[i] += o._amounts[i]; }
}

public sealed partial class DayReport
{
    /// <summary>Cash when this day's book began.</summary>
    public decimal CashBefore => CashAfter - Money.CashChange;
    /// <summary>The same in whole dollars, for the first line of the list: SafeBefore + HouseLines + OtherLines = the rounded CashAfter, always.</summary>
    public decimal SafeBefore => DayBook.Whole(CashAfter) - DayBook.Whole(Money.CashChange);
    /// <summary>The day in one sentence that leaves nothing out.</summary>
    public string Summary
    {
        get
        {
            decimal profit = DayBook.Whole(Profit), all = DayBook.Whole(Money.CashChange), bills = DayBook.Whole(Money[EntryKind.BillsOpen]), other = all - profit - bills;
            string text = $"The house {(profit >= 0 ? "earned" : "lost")} {ManagerGame.Money(Math.Abs(profit))}.";
            if (bills != 0) text += bills > 0 ? $" {ManagerGame.Money(bills)} of the costs is still to be paid." : $" You also paid {ManagerGame.Money(-bills)} of older bills.";
            if (other != 0) text += $" Buying, loans and rewards: {(other > 0 ? "+" : "")}{ManagerGame.Money(other)}.";
            return text + $" In the safe: {ManagerGame.Money(CashAfter)}.";
        }
    }
    public int LevelBefore { get; internal set; }
    public int LevelAfter { get; internal set; }
    public double PointsEarned { get; internal set; }
}

internal sealed partial class GameState
{
    public bool Second { get; set; }
    public double Points { get; set; }
    public double PointsAtOpening { get; set; }
    /// <summary>The highest level that was announced.</summary>
    public int LevelTold { get; set; } = 1;
    public int GoalsSeenLevel { get; set; } = 1;
    /// <summary>Per kind of game: the day the stars fell below what it asks for, 0 = fine.</summary>
    public int[] LowSince { get; set; } = new int[Catalog.Games.Count];
    public List<PlacedGood> Goods { get; set; } = [];
    public List<RoomLook> Looks { get; set; } = [];
    public string HighLimitRoom { get; set; } = "";
    public string HouseName { get; set; } = "";
    public string SecondName { get; set; } = "";
    public List<Bill> Bills { get; set; } = [];
    public bool AutoPay { get; set; } = true;
    public bool WinCover { get; set; }
    public int WinCoverDay { get; set; }
    public double WinRiskToday { get; set; }
    public double WinRiskMean { get; set; }
    public decimal WinCoverCost { get; set; }
    public decimal WinCoverPaid { get; set; }
    public bool StaffUnpaid { get; set; }
    public List<PhoneMessage> Messages { get; set; } = [];
    public List<OwnerAct> Acts { get; set; } = [];
    public List<BlackListed> BlackList { get; set; } = [];
    public List<RunningCampaign> PastCampaigns { get; set; } = [];
    /// <summary>Per kind: 0 = fresh, 1 = nobody listens any more.</summary>
    public double[] Wear { get; set; } = new double[Marketing.All.Count];
    public int ClubPoints { get; set; }
    /// <summary>0 to 1: how many regulars carry the card.</summary>
    public double ClubMembers { get; set; }
    public int LastMoneyTalk { get; set; }
    public int LastDelay { get; set; }
    /// <summary>How easy the town thinks it is not to pay you back.</summary>
    public double EasyName { get; set; }

    private void FillNewGaps(FloorPlan plan)
    {
        bool old = Messages is null; // a save from before the second version
        Goods ??= []; Looks ??= []; Bills ??= []; Messages ??= []; Acts ??= []; BlackList ??= []; PastCampaigns ??= [];
        HighLimitRoom ??= ""; HouseName ??= ""; SecondName ??= "";
        LowSince = Fit(LowSince, Catalog.Games.Count);
        Wear = Fit(Wear, Marketing.All.Count);
        foreach (var p in Plots)
        {
            p.Week ??= [];
            if (p.Area is null)
            {
                p.Area = plan.AreaAt(p.X, p.Z);
                foreach (var i in plan.Plots) if (i.Id == p.Id) p.Yaw = i.Yaw;
            }
        }
        foreach (var n in News) n.By ??= "";
        foreach (var c in Campaigns) { c.By ??= ""; if (c.EndsDay == 0) c.EndsDay = Day + c.DaysLeft - 1; if (c.Strength == 0) c.Strength = 1; }
        foreach (var d in Debtors) FillFile(d, d.Name, d.Honesty, 0);
        foreach (var g in Guests)
        {
            if (g.Debt > 0) FillFile(g.File ??= new Debtor(), g.Name, g.Honesty, g.Look);
        }
        if (old) Points = PointsThatFit();
        LevelTold = Math.Max(LevelTold, Levels.LevelAt(Points));

        static T[] Fit<T>(T[]? a, int n) { Array.Resize(ref a, n); return a; }
    }

    private void FillFile(Debtor d, string name, double honesty, int look)
    {
        d.Heard ??= ""; d.Last ??= ""; d.Archetype ??= "";
        d.Tried = d.Tried is null ? new int[7] : d.Tried;
        if (d.Id != 0) return;
        (d.Id, d.Name, d.Honesty, d.Look, d.SinceDay) = (NextId++, name, honesty, look, Math.Max(1, Day - d.DaysOwed));
        d.Truth = honesty > 0.7 ? DebtorTruth.BadLuck : honesty > 0.4 ? DebtorTruth.Gambler : DebtorTruth.NeverMeant;
    }

    /// <summary>An old house has no points yet. It gets what its days would have brought, and at least the level that opens everything it owns.</summary>
    private double PointsThatFit()
    {
        double points = 0;
        foreach (var r in Reports) points += r.Visitors * 1.6 + (r.Profit > 0 ? ManagerGame.PointsForProfitDay : 0);
        foreach (var g in Goals) if (g.Done) points += ManagerGame.PointsForGoal;
        int level = 1;
        foreach (var p in Plots) if (p.Owned) level = Math.Max(level, Math.Max(Levels.Of(p.Kind), p.Level > 1 ? Levels.OfGameStep(p.Level) : 1));
        for (int i = 0; i < Upgrades.Length; i++) if (Upgrades[i] > 0) level = Math.Max(level, Levels.Of((UpgradeKind)i, Upgrades[i]));
        return Math.Max(points, Levels.PointsFor(level));
    }
}
