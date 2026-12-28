namespace Casino.Manager;

// Campaigns with vouchers, the club card, and what came of them.
public sealed partial class ManagerGame
{
    private const int LatestOneNight = 300, LatestLong = 600; // minutes after opening: 15:00 and 20:00
    private static readonly double[] SizePull = [0.45, 1, 1.5], SizeFreeloaders = [0.10, 0.20, 0.38];

    /// <summary>Campaigns that are over, oldest first, with their results.</summary>
    public IReadOnlyList<RunningCampaign> PastCampaigns => _s.PastCampaigns;
    /// <summary>1 = nobody has seen it lately, 0 = everybody is tired of it.</summary>
    public double Freshness(CampaignKind kind) => _s.Second ? 1 - _s.Wear[Slot(kind)] : 1;

    private static int Slot(CampaignKind kind) { for (int i = 0; i < Marketing.All.Count; i++) if (Marketing.All[i].Kind == kind) return i; return 0; }

    /// <summary>When it would start: today, or with the next opening when the day is too far gone.</summary>
    private int StartDay(MarketingInfo m) => _s.Phase == GamePhase.Closed || _s.Phase == GamePhase.Open && _s.Minute > (m.OneNight ? LatestOneNight : LatestLong) ? _s.Day + 1 : _s.Day;

    /// <summary>What the marketing screen shows for a choice: price, dates, how fresh it is, and about how many more guests. Size is 1 to 3 and counts for vouchers only.</summary>
    public CampaignOffer Offer(CampaignKind kind, int units = 1, int size = 2)
    {
        var m = Marketing.Of(kind);
        units = Math.Clamp(units, 1, m.MostUnits);
        size = m.Voucher == VoucherKind.None ? 2 : Math.Clamp(size, 1, 3);
        decimal price = m.Price * units * (size == 1 ? 0.5m : size == 3 ? 2m : 1m);
        int start = StartDay(m), end = start + m.Days * units - 1;
        // The longer it hangs there, the less people look.
        double strength = Freshness(kind) * (1 - 0.06 * (units - 1));
        double perDay = _s.Reports.Count > 0 ? _s.Reports.Skip(Math.Max(0, _s.Reports.Count - 3)).Average(r => r.Visitors) : GuestsWithoutCampaigns();
        double pull = m.Pull * strength * SizePull[size - 1];
        int more = (int)Math.Round(perDay * pull * m.Days * units);
        decimal vouchers = m.Voucher == VoucherKind.MatchPlay ? more * 5 : more * m.VoucherCost;
        string why = _s.Phase == GamePhase.Lost ? "The house is closed."
            : _s.Campaigns.Exists(c => c.Kind == kind) ? "That is running already."
            : Locked(_s.Second ? m.Level : 1, m.NeedsStars) is { Length: > 0 } locked ? locked
            : _s.Finance.Cash < price ? TooPoor(price).Message : "";
        string when = start == _s.Day ? "Starts today." : _s.Phase == GamePhase.Closed ? "Starts tomorrow." : "Too late for today. It starts tomorrow at 10:00.";
        return new CampaignOffer(m, units, size, price, start, end, when, strength, more, vouchers, why.Length == 0, why);
    }

    /// <summary>Orders a campaign for some units (weeks, evenings) and, for vouchers, a size from 1 (few) to 3 (many).</summary>
    public CommandResult StartCampaign(CampaignKind kind, int units, int size = 2, string? who = null) => Act(who, () =>
    {
        if (_s.Phase == GamePhase.Closed && !_s.Second) return No("Start the next day first.");
        if (!_s.Second && (int)kind >= Catalog.Campaigns.Count) return No("Not yet.");
        var o = Offer(kind, units, size);
        if (!o.Ok) return No(o.Why);
        _s.Finance.Book(EntryKind.Marketing, -o.Price);
        var c = new RunningCampaign
        {
            Id = _s.NextId++, Kind = kind, StartsDay = o.StartsDay, EndsDay = o.EndsDay, DaysLeft = o.EndsDay - Math.Max(_s.Day, o.StartsDay) + 1,
            Size = o.Size, Strength = o.Strength, Paid = o.Price, By = _by,
        };
        if (kind == CampaignKind.WhaleInvitation) { c.Lucky = _rng.Chance(0.67); if (c.StartsDay == _s.Day) _s.WhaleComing = c.Lucky; }
        _s.Campaigns.Add(c);
        if (_s.Second) { int i = Slot(kind); _s.Wear[i] += (1 - _s.Wear[i]) * (o.Info.OneNight ? 0.3 : Math.Min(0.7, 0.22 * o.Units)); }
        RefreshNumbers();
        Tell(NewsKind.Money, $"{o.Info.Name}: ordered for {Money(o.Price)}.");
        return Yes((_s.Second ? $"{o.Info.Name}: {o.When}" : c.StartsDay > _s.Day ? "Too late for today. It starts tomorrow at 10:00." : Catalog.Campaign(kind).Text) + TonightNote());
    });

    private IEnumerable<(RunningCampaign Campaign, double Pull)> Pulls()
    {
        foreach (var c in _s.Campaigns)
            if (c.StartsDay <= _s.Day) yield return (c, Marketing.Of(c.Kind).Pull * c.Strength * SizePull[c.Size - 1]);
    }

    private double CampaignPull()
    {
        double sum = 0;
        foreach (var c in _s.Campaigns) if (c.StartsDay <= _s.Day) sum += Marketing.Of(c.Kind).Pull * c.Strength * SizePull[c.Size - 1];
        return sum + ClubPull * _s.ClubMembers;
    }

    private double GuestsWithoutCampaigns() { double all = GuestsPerDay(); return all > 0 ? all / (1 + CampaignPull()) : BaseGuestsPerDay; }

    /// <summary>Who feels spoken to.</summary>
    private double CampaignTaste(Archetype who)
    {
        double taste = who == Archetype.Regular ? 1 + 0.5 * ClubPull / 0.12 * _s.ClubMembers : 1;
        foreach (var c in _s.Campaigns)
        {
            if (c.StartsDay > _s.Day) continue;
            double more = (c.Kind, who) switch
            {
                (CampaignKind.BirthdayLetter or CampaignKind.MatchPlay, Archetype.Regular) => 0.2,
                (CampaignKind.TownBus or CampaignKind.FreePlay, Archetype.Tourist or Archetype.Retiree) => 0.3,
                (CampaignKind.ShowTickets or CampaignKind.GrandShow, Archetype.PartyGroup) => 0.8,
                (CampaignKind.FilmStarNight, Archetype.HighRoller) => 1.5,
                (CampaignKind.Television or CampaignKind.Billboard, Archetype.Tourist) => 0.2,
                _ => 0,
            };
            taste *= 1 + more * c.Strength;
        }
        return taste;
    }

    // ---- Guests with vouchers ----

    private RunningCampaign? CampaignOf(Guest g)
    {
        if (g.CampaignId != 0) foreach (var c in _s.Campaigns) if (c.Id == g.CampaignId) return c;
        return null;
    }

    /// <summary>Would this guest have come without the campaigns? The look of the guest is the die, so no luck is used up and old houses play on unchanged.</summary>
    private void CameByCampaign(Guest g)
    {
        if (g.File is not null || _s.Campaigns.Count == 0) return;
        double die = g.Look / (double)int.MaxValue * (1 + CampaignPull());
        int voucherKinds = 0;
        RunningCampaign? mine = null;
        foreach (var (c, pull) in Pulls())
        {
            if (Marketing.Of(c.Kind).Voucher != VoucherKind.None) voucherKinds++;
            if (mine is null && (die -= pull) < 0) mine = c;
        }
        if (mine is null || mine.Id == 0) return;
        g.CampaignId = mine.Id;
        if (Marketing.Of(mine.Kind).Voucher is var v && v == VoucherKind.None) return;
        g.Voucher = v;
        // Some come for the voucher alone: more of them when there are many vouchers about, or always the same ones.
        double second = g.Look % 9973 / 9973.0;
        if (second < SizeFreeloaders[mine.Size - 1] + 0.12 * (voucherKinds - 1) + 0.3 * (1 - mine.Strength))
        {
            g.Purse = g.StartPurse = Math.Min(g.Purse, 20 + g.Look % 5 * 5);
            (g.BetWish, g.Energy) = (1, Math.Min(g.Energy, 45));
        }
        else if (v == VoucherKind.HalfRoom) { g.Purse = g.StartPurse = Math.Round(g.Purse * 1.4m); g.Energy = 100; }
    }

    private bool TakesVoucherToTheCage(Guest g)
    {
        if (g.Voucher is VoucherKind.None or VoucherKind.Drink || g.VoucherTaken) return false;
        if (!HasOnDuty(StaffRole.Clerk)) { Feel(g, MoodReason.Service, -4); return false; } // nobody to take it
        g.Wait = 0;
        Go(g, GuestState.Walking, TargetKind.Cage, null, -1, "I have a voucher!");
        return true;
    }

    /// <summary>The clerk takes the voucher. False when there is none to take.</summary>
    private bool TakeVoucher(Guest g)
    {
        if (g.Voucher is VoucherKind.None or VoucherKind.Drink || g.VoucherTaken) return false;
        g.VoucherTaken = true;
        decimal cost = CampaignOf(g) is { } c ? Marketing.Of(c.Kind).VoucherCost : 0;
        switch (g.Voucher)
        {
            case VoucherKind.FreePlay: g.Purse += cost; g.Favourite = GameKind.Slot; break;
            case VoucherKind.Buffet: (g.Energy, g.Thirst) = (Math.Min(100, g.Energy + 25), 15); break;
            case VoucherKind.HalfRoom: g.Energy = 100; break;
        }
        VoucherCosts(g, cost);
        Feel(g, MoodReason.Service, 4);
        ChooseNext(g);
        g.Thought = g.Voucher switch { VoucherKind.FreePlay => "Ten dollars for the slots!", VoucherKind.MatchPlay => "My first win pays double.", VoucherKind.Buffet => "What a buffet!", _ => "Half price, not bad." };
        return true;
    }

    private void VoucherCosts(Guest g, decimal cost)
    {
        if (cost > 0) _s.Finance.Book(EntryKind.Vouchers, -cost);
        if (CampaignOf(g) is { } c) { c.VouchersUsed++; c.VoucherCost += cost; }
    }

    private bool UseDrinkVoucher(Guest g)
    {
        if (g.Voucher != VoucherKind.Drink || g.VoucherTaken) return false;
        g.VoucherTaken = true;
        if (CampaignOf(g) is { } c) { c.VouchersUsed++; c.VoucherCost += 2; } // the bottle is booked with the drink
        return true;
    }

    /// <summary>The first win at a table pays the stake once more, at most $25.</summary>
    private void MatchPlayPays(Guest g, PlotState p, decimal stake)
    {
        if (g.Voucher != VoucherKind.MatchPlay || !g.VoucherTaken || p.Kind is GameKind.Slot or GameKind.Poker || !Catalog.Game(p.Kind).NeedsDealer) return;
        decimal extra = Math.Min(25, stake);
        g.Purse += extra;
        g.Net += extra;
        VoucherCosts(g, extra);
        if (CampaignOf(g) is { } c) c.Left += extra; // it is a cost of the vouchers already, not a loss at the table as well
        g.Voucher = VoucherKind.None;
        g.Thought = "Double pay, thank you!";
    }

    /// <summary>A guest goes home: points for the house, the club card, tips, and the account of the campaign.</summary>
    private void EndOfVisit(Guest g)
    {
        TooLate(g.Id);
        if (g.State != GuestState.ThrownOut) AddPoints(g.Mood >= 65 ? 1.6 : g.Mood >= 40 ? 0.8 : 0.2);
        if (_tips > 0 && g.Net > 20) { decimal tip = Math.Round(Math.Min(25, g.Net * 0.03m) * (decimal)_tips, 2); if (tip > 0) _s.Finance.Book(EntryKind.OtherIncome, tip); }
        if (_s.ClubPoints > 0 && g.Archetype == Archetype.Regular && g.Bets > 0)
        {
            decimal gift = Math.Round(Math.Min(150, g.Bets * 0.0015m * _s.ClubPoints) * (decimal)(0.3 + 0.7 * _s.ClubMembers), 2);
            if (gift > 0) _s.Finance.Book(EntryKind.Comps, -gift);
        }
        if (CampaignOf(g) is { } c) { c.Guests++; c.Left += g.BarBill - g.Net; }
    }

    // ---- The club card ----

    /// <summary>Points a regular gets for each $100 of bets: 0 (no card) to 5. One point is worth 15 cents.</summary>
    public int ClubPoints => _s.ClubPoints;
    /// <summary>How many of the regulars carry the card, 0..1. Grows over two weeks.</summary>
    public double ClubMembers => _s.ClubMembers;
    private double ClubPull => 0.12 * (1 - Math.Pow(0.6, _s.ClubPoints));

    public CommandResult SetClubCard(int points, string? who = null) => Act(who, () =>
    {
        if (Locked(Levels.ClubCard, 0) is { Length: > 0 } why && points > 0) return No(why);
        if (points is < 0 or > 5) return No("0 to 5 points.");
        _s.ClubPoints = points;
        return Yes(points == 0 ? "No club card." : $"Club card: {points} {(points == 1 ? "point" : "points")} for each $100 of bets.");
    });

    // ---- From day to day ----

    private void CampaignsOfTheMorning()
    {
        for (int i = 0; i < _s.Wear.Length; i++) _s.Wear[i] *= 0.95;
        _s.ClubMembers += ((_s.ClubPoints > 0 ? 1 : 0) - _s.ClubMembers) * 0.12;
        for (int i = 0; i < _s.Campaigns.Count; i++)
        {
            var c = _s.Campaigns[i];
            c.DaysLeft = c.EndsDay - Math.Max(_s.Day, c.StartsDay) + 1;
            if (c.StartsDay == _s.Day && c.Kind == CampaignKind.WhaleInvitation) _s.WhaleComing = c.Lucky;
            if (c.EndsDay >= _s.Day) continue;
            _s.Campaigns.RemoveAt(i--);
            if (c.Id == 0) continue;
            _s.PastCampaigns.Add(c);
            if (_s.PastCampaigns.Count > 40) _s.PastCampaigns.RemoveAt(0);
            string name = Marketing.Of(c.Kind).Name, end = "";
            if (c.Kind == CampaignKind.CarToWin) end = $" {Names.Guest(_rng)} drives the car home.";
            string cost = Money(c.Paid + c.VoucherCost);
            Write(PhoneApp.Marketing, "Marketing", $"{name} is over",
                $"{c.Guests} guests came because of it. They left {Money(c.Left)}, it cost {cost}{(c.VouchersUsed > 0 ? $" with {c.VouchersUsed} vouchers" : "")}. {(c.Result >= 0 ? "It paid off." : c.Guests < 5 ? "Hardly anybody noticed." : "It did not pay for itself.")}{end}");
        }
    }
}

public sealed partial class RunningCampaign
{
    internal bool Lucky { get; set; }
}
