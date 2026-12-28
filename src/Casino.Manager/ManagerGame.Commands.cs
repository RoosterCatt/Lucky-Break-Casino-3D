namespace Casino.Manager;

public sealed partial class ManagerGame
{
    private static CommandResult Yes(string message) => new(true, message);
    private static CommandResult No(string message) => new(false, message);
    private static readonly CommandResult NoPlot = No("There is no such plot.");
    private static readonly CommandResult NoGame = No("There is no game on this plot.");
    private static readonly CommandResult NoStaff = No("This person does not work here.");

    private bool Pay(EntryKind kind, decimal price)
    {
        if (_s.Finance.Cash < price) return false;
        _s.Finance.Book(kind, -price);
        return true;
    }
    private CommandResult TooPoor(decimal price) => No($"You need {Money(Math.Ceiling(price - _s.Finance.Cash))} more.");

    // ---- Day ----

    public CommandResult OpenDoors(string? who = null) => Act(who, () => OpenDoorsNow());

    private CommandResult OpenDoorsNow()
    {
        if (_s.Phase != GamePhase.Preparing) return No(_s.Phase == GamePhase.Closed ? "Start the next day first." : "The doors are already open.");
        if (!_s.Plots.Exists(p => p.Owned)) return No("Buy a game first. An empty hall earns nothing.");
        if (!_s.Plots.Exists(p => p is { Owned: true, Stored: false })) return No("Your games are still in their crates. Place one first.");
        _s.Phase = GamePhase.Open;
        _s.StarsAtOpening = _s.Stars;
        _s.PointsAtOpening = _s.Points;
        _s.NextArrival = 2;
        StaffStartWork();
        RefreshNumbers();
        Tell(NewsKind.Info, $"{Weekday}, 10:00. The doors are open.");
        LookAtMoney();
        return Yes("The doors are open.");
    }

    public CommandResult StartNextDay(string? who = null) => Act(who, () => StartNextDayNow());

    private CommandResult StartNextDayNow()
    {
        if (_s.Phase != GamePhase.Closed) return No("The day is not over yet.");
        _s.Day++;
        _s.Phase = GamePhase.Preparing;
        _s.Minute = _s.MinutePart = 0;
        _s.Visitors = _s.TurnedAway = _s.Peak = _s.MoodCount = 0;
        _s.MoodSum = 0;
        Array.Clear(_s.Moods, 0, _s.Moods.Length);
        _s.RivalDays = Math.Max(0, _s.RivalDays - 1);
        _s.QuietMinutes = 120;
        _s.TalkDays = Math.Max(0, _s.TalkDays - 1);
        _s.CardsToday = 0;
        double wanted = _rng.NextDouble();
        _s.CardsWanted = wanted < 0.35 ? 1 : wanted < 0.8 ? 2 : 3;
        CampaignsOfTheMorning();
        _s.EasyName *= 0.9;
        foreach (var p in _s.Plots) { if (p.Owned) { p.Week.Insert(0, p.Today); if (p.Week.Count > 6) p.Week.RemoveAt(6); } p.Yesterday = p.Today; p.Today = new GameStats(); p.LastResult = ""; }
        NewCandidates();
        RefreshNumbers();
        WinCoverInTheMorning();
        LookAtBills();
        LookAtMoney();
        return Yes($"{Weekday}, day {_s.Day}.");
    }

    // ---- Games ----

    public CommandResult BuyGame(string plotId, string? who = null) => Act(who, () => BuyGameNow(plotId));

    private CommandResult BuyGameNow(string plotId)
    {
        if (Plot(plotId) is not { } p) return NoPlot;
        var info = Catalog.Game(p.Kind);
        if (p.Owned) return No("There is a game here already.");
        if (CanBuyGame(p.Kind) is { Ok: false } no) return no;
        if (_s.Goods.Count > 0 || _s.Plots.Exists(x => x.Free) || _s.Second)
            if (Fits(FootprintOf(plotId, p.X, p.Z, p.Yaw)!.Value, true, false) is { Ok: false } full) return full;
        _s.Finance.Book(EntryKind.GameBought, -info.Price);
        MakeNew(p);
        CountRooms();
        AssignDealers();
        UpdateGoals();
        RefreshNumbers();
        Tell(NewsKind.Money, $"{NameOf(p)} is new on the floor.");
        return Yes((info.NeedsDealer ? "Bought. It needs a dealer to run." : "Bought. It runs by itself.") + TonightNote());
    }

    /// <summary>What the game would bring if sold now: half the price of the game and its levels, less for wear.</summary>
    public decimal SellPrice(PlotState p) => p.Owned ? Math.Round(Catalog.Game(p.Kind).Price * (0.5m + 0.25m * (p.Level - 1)) * (0.5m + (decimal)p.Condition / 200m)) : 0;

    public CommandResult SellGame(string plotId, string? who = null) => Act(who, () => SellGameNow(plotId));

    private CommandResult SellGameNow(string plotId)
    {
        if (Plot(plotId) is not { } p) return NoPlot;
        if (!p.Owned) return NoGame;
        decimal price = SellPrice(p);
        _s.Finance.Book(EntryKind.GameSold, price);
        ClearTable(p);
        p.Owned = false;
        EmptyPlace(p);
        foreach (var m in _s.Staff) if (m.FixedPlotId == p.Id) m.FixedPlotId = null;
        AssignDealers();
        RefreshNumbers();
        PlaceChanged?.Invoke(plotId);
        return Yes($"Sold for {Money(price)}.");
    }

    public decimal UpgradePrice(PlotState p) => Math.Round(Catalog.Game(p.Kind).Price * 0.5m * p.Level);

    /// <summary>One level up: faster rounds, more appeal, higher limits possible, a bit more upkeep. Also as good as new.</summary>
    public CommandResult UpgradeGame(string plotId, string? who = null) => Act(who, () => UpgradeGameNow(plotId));

    private CommandResult UpgradeGameNow(string plotId)
    {
        if (Plot(plotId) is not { } p) return NoPlot;
        if (!p.Owned) return NoGame;
        if (CanUpgradeGame(p) is { Ok: false } no) return no;
        _s.Finance.Book(EntryKind.GameBought, -UpgradePrice(p));
        p.Level++;
        p.Condition = 100;
        p.Broken = false;
        p.RepairMinutes = 0;
        RefreshNumbers();
        return Yes($"{NameOf(p)} is now level {p.Level}." + TonightNote());
    }

    /// <summary>What an outside repair costs now. Your own technician works for parts only, about half of that.</summary>
    public decimal RepairPrice(PlotState p) => Math.Round(50 + Catalog.Game(p.Kind).Price * (decimal)(100 - p.Condition) / 100m * 0.10m);

    /// <summary>Calls a repair firm: done at once while the doors are closed, else in 20 minutes.</summary>
    public CommandResult RepairGame(string plotId, string? who = null) => Act(who, () => RepairGameNow(plotId));

    private CommandResult RepairGameNow(string plotId)
    {
        if (Plot(plotId) is not { } p) return NoPlot;
        if (!p.Owned) return NoGame;
        if (p.Condition > 95 && !p.Broken) return No("It is in good shape.");
        if (p.RepairMinutes > 0) return No("Somebody is working on it.");
        decimal price = RepairPrice(p);
        if (!Pay(EntryKind.Repairs, price)) return TooPoor(price);
        if (_s.Phase == GamePhase.Open) p.RepairMinutes = 20;
        else FinishRepair(p);
        RefreshNumbers();
        return Yes($"Repair for {Money(price)}.");
    }

    public CommandResult SetLimits(string plotId, decimal min, decimal max, string? who = null) => Act(who, () => SetLimitsNow(plotId, min, max));

    /// <summary>"$1, $2, $5 ... $500": short enough for one line.</summary>
    private string BetList(PlotState p)
    {
        var bets = BetsOf(p);
        string All(IEnumerable<decimal> list) => string.Join(", ", list.Select(b => "$" + b.ToString("0.##", Plain)));
        return bets.Count <= 7 ? All(bets) : $"{All(bets.Take(4))} ... {All(bets.Skip(bets.Count - 2))}";
    }

    private CommandResult SetLimitsNow(string plotId, decimal min, decimal max)
    {
        if (Plot(plotId) is not { } p) return NoPlot;
        if (!p.Owned) return NoGame;
        var info = Catalog.Game(p.Kind);
        decimal highest = Math.Max(HighestLimit(p), p.MaxBet);
        if (min < 1 || max < min) return No("The minimum must be at least $1 and not above the maximum.");
        if (min != Math.Floor(min) || max != Math.Floor(max)) return No("Whole dollars, please.");
        if (max > highest) return No(!_s.Second ? $"The maximum for this game is {Money(highest)}. A higher level allows more." : Level < Levels.HighLimitRoom ? $"{Money(highest)} is the most here. Level {Levels.HighLimitRoom} opens a high limit room." : $"{Money(highest)} is the most in this room.");
        if (p.Kind == GameKind.Slot && RoundEngine.SlotStake(p.Variant, min, min, max) == 0)
            return No($"This machine has these bets: {BetList(p)}. Choose limits round them.");
        (p.MinBet, p.MaxBet) = (min, max);
        p.PrivateLimit = false;
        return Yes($"Bets from {Money(min)} to {Money(max)}.");
    }

    public CommandResult SetHouseRule(string plotId, HouseRule rule, string? who = null) => Act(who, () => SetHouseRuleNow(plotId, rule));

    private CommandResult SetHouseRuleNow(string plotId, HouseRule rule)
    {
        if (Plot(plotId) is not { } p) return NoPlot;
        if (!p.Owned) return NoGame;
        foreach (var r in Catalog.Rules(p.Kind))
            if (r.Rule == rule) { p.Rule = rule; return Yes(r.Name + "."); }
        return No("This game has no such rule.");
    }

    /// <summary>Another slot machine at the same place: the owner chooses which one stands where. Level, wear and numbers stay with the place.</summary>
    public CommandResult SetMachine(string plotId, int variant, string? who = null) => Act(who, () => SetMachineNow(plotId, variant));

    private CommandResult SetMachineNow(string plotId, int variant)
    {
        if (Plot(plotId) is not { } p) return NoPlot;
        if (!p.Owned) return NoGame;
        if (p.Kind != GameKind.Slot || variant < 0 || variant >= RoundEngine.SlotKinds) return No("There is no such machine.");
        if (p.Variant % RoundEngine.SlotKinds == variant) return No("That one stands here already.");
        if (Array.Exists(p.Seats, x => x != 0)) return No("Somebody is playing on it. Wait until they get up.");
        p.Variant = variant;
        if (RoundEngine.SlotStake(variant, p.MinBet, p.MinBet, p.MaxBet) == 0) // the old limits fit none of its bets
        {
            decimal low = 1;
            foreach (decimal b in RoundEngine.BetsOf(variant)) if (b >= 1) { low = Math.Ceiling(b); break; }
            (p.MinBet, p.MaxBet) = (1, Math.Max(p.MaxBet, low));
        }
        RefreshNumbers();
        PlaceChanged?.Invoke(p.Id);
        return Yes($"{NameOf(p)} stands here now.");
    }

    // ---- Staff ----

    public CommandResult Hire(int candidateId, string? who = null) => Act(who, () => HireNow(candidateId));

    private CommandResult HireNow(int candidateId)
    {
        var m = _s.Candidates.Find(c => c.Id == candidateId);
        if (m is null) return No("This person is no longer looking for a job.");
        if (!Pay(EntryKind.Hiring, 50)) return TooPoor(50);
        _s.Candidates.Remove(m);
        _s.Staff.Add(m);
        m.State = _s.Phase == GamePhase.Open ? StaffState.Idle : StaffState.OffDuty;
        AssignDealers();
        UpdateGoals();
        RefreshNumbers();
        Tell(NewsKind.Staff, $"{m.Name} starts as {Catalog.StaffFor(m.Role).Name.ToLowerInvariant()}.");
        return Yes($"{m.Name} is on the team.");
    }

    public CommandResult Fire(int staffId, string? who = null) => Act(who, () => FireNow(staffId));

    private CommandResult FireNow(int staffId)
    {
        if (FindStaff(staffId) is not { } m) return NoStaff;
        _s.Finance.Book(EntryKind.Wages, -m.Wage); // one day's pay to say goodbye
        RemoveStaff(m);
        foreach (var other in _s.Staff) other.Mood = Math.Max(0, other.Mood - 4);
        Tell(NewsKind.Staff, $"You let {m.Name} go. The others talk about it.");
        return Yes($"{m.Name} is gone.");
    }

    public decimal TrainingPrice(StaffMember m) => 300 * m.Skill;

    public CommandResult Train(int staffId, string? who = null) => Act(who, () => TrainNow(staffId));

    private CommandResult TrainNow(int staffId)
    {
        if (FindStaff(staffId) is not { } m) return NoStaff;
        if (m.Skill >= 5) return No($"{m.Name} knows it all.");
        if (m.TrainedToday) return No("One course a day is enough.");
        decimal price = TrainingPrice(m);
        if (!Pay(EntryKind.Training, price)) return TooPoor(price);
        m.TrainedToday = true;
        m.Skill++;
        m.Mood = Math.Min(100, m.Mood + 8);
        return Yes($"{m.Name} now has skill {m.Skill}.");
    }

    /// <summary>10 % more pay.</summary>
    public CommandResult Raise(int staffId, string? who = null) => Act(who, () => RaiseNow(staffId));

    private CommandResult RaiseNow(int staffId)
    {
        if (FindStaff(staffId) is not { } m) return NoStaff;
        m.Wage = Math.Ceiling(m.Wage * 1.1m);
        m.Mood = Math.Min(100, m.Mood + 15);
        RefreshNumbers();
        return Yes($"{m.Name} gets {Money(m.Wage)} a day.");
    }

    /// <summary>Fixes a dealer to a table. With null the dealer goes where the house needs one.</summary>
    public CommandResult AssignDealer(int staffId, string? plotId, string? who = null) => Act(who, () => AssignDealerNow(staffId, plotId));

    private CommandResult AssignDealerNow(int staffId, string? plotId)
    {
        if (FindStaff(staffId) is not { } m) return NoStaff;
        if (m.Role != StaffRole.Dealer) return No($"{m.Name} is not a dealer.");
        if (plotId is not null)
        {
            if (Plot(plotId) is not { } p) return NoPlot;
            if (!p.Owned) return NoGame;
            if (!Catalog.Game(p.Kind).NeedsDealer) return No("This game runs without a dealer.");
            foreach (var other in _s.Staff) if (other.FixedPlotId == plotId) other.FixedPlotId = null;
        }
        m.FixedPlotId = plotId;
        AssignDealers();
        RefreshNumbers();
        return Yes(plotId is null ? $"{m.Name} goes where help is needed." : $"{m.Name} works at {NameOf(Plot(plotId)!)}.");
    }

    // ---- House and money ----

    public CommandResult StartCampaign(CampaignKind kind, string? who = null) => StartCampaign(kind, 1, 2, who);

    public decimal NextUpgradePrice(UpgradeKind kind) => Catalog.Upgrade(kind).Price * (UpgradeLevel(kind) + 1);

    public CommandResult BuyUpgrade(UpgradeKind kind, string? who = null) => Act(who, () => BuyUpgradeNow(kind));

    private CommandResult BuyUpgradeNow(UpgradeKind kind)
    {
        if (CanBuyUpgrade(kind) is { Ok: false } no) return no;
        int level = UpgradeLevel(kind);
        _s.Finance.Book(EntryKind.HouseUpgrade, -NextUpgradePrice(kind));
        _s.Upgrades[(int)kind]++;
        RefreshNumbers();
        Tell(NewsKind.Info, $"{Catalog.Upgrade(kind).Name}, level {level + 1}: guests will notice.");
        return Yes(Catalog.Upgrade(kind).Text + TonightNote());
    }

    /// <summary>Who gets markers, and what they cost the guest: 0 to 0.25.</summary>
    public CommandResult SetCreditPolicy(CreditPolicy policy, decimal interest, string? who = null) => Act(who, () => SetCreditPolicyNow(policy, interest));

    private CommandResult SetCreditPolicyNow(CreditPolicy policy, decimal interest)
    {
        if (interest is < 0 or > 0.25m) return No("Interest goes from 0 to 25 %.");
        _s.Credit = policy;
        _s.MarkerInterest = interest;
        return Yes(policy == CreditPolicy.Off ? "No markers." : $"Markers: {policy.ToString().ToLowerInvariant()}, {interest * 100:0.#} % interest.");
    }

    public CommandResult Borrow(decimal amount, string? who = null) => Act(who, () => BorrowNow(amount));

    private CommandResult BorrowNow(decimal amount)
    {
        var f = _s.Finance;
        if (amount <= 0) return No("How much?");
        if (BankSaysNo) return No("Pay the late bank interest first.");
        if (f.Loan + amount > f.LoanLimit) return No($"The bank lends up to {Money(f.LoanLimit)} in all. More stars, more credit.");
        f.Loan += amount;
        f.Book(EntryKind.LoanTaken, amount);
        RefreshNumbers();
        return Yes($"The bank pays out {Money(amount)}.");
    }

    /// <summary>Pays back up to this much of the loan.</summary>
    public CommandResult Repay(decimal amount, string? who = null) => Act(who, () => RepayNow(amount));

    private CommandResult RepayNow(decimal amount)
    {
        var f = _s.Finance;
        amount = Math.Min(amount, f.Loan);
        if (amount <= 0) return No(f.Loan == 0 ? "You owe the bank nothing." : "How much?");
        if (!Pay(EntryKind.LoanRepaid, amount)) return TooPoor(amount);
        f.Loan -= amount;
        UpdateGoals();
        RefreshNumbers();
        return Yes(f.Loan == 0 ? "The loan is paid off!" : $"You still owe {Money(f.Loan)}.");
    }
}
