using Casino.Core;

namespace Casino.Manager.Tests;

public enum Owner
{
    /// <summary>Reads the reports, keeps a reserve, hires, repairs, decorates, answers messages, talks to debtors.</summary>
    Attentive,
    /// <summary>Spends what there is, on what looks nice, hires late, never repairs, answers without reading.</summary>
    Careless,
    /// <summary>Buys six games and five people on the first day, then only opens the doors.</summary>
    Nothing,
}

/// <summary>A made-up owner of a house of the second version. It uses only what a player can see and do.</summary>
internal sealed class Trial
{
    public readonly ManagerGame G;
    private readonly Owner _kind;
    private readonly SeededRng _whim;
    public decimal Lowest = decimal.MaxValue;
    public int ShortDays, OfferedWaysOut, NoPurchasePossible;
    public readonly List<(int Level, double Stars, decimal Cash, decimal Loan, decimal Profit, int Visitors)> Days = [];
    /// <summary>Cash less the loan and less what the owner began with: did the house make money, with everything that was bought counted as spent?</summary>
    public decimal Worth => G.Finance.Cash - G.BillsTotal - G.Finance.Loan - (G.Finance.StartCash - 50_000);
    /// <summary>The same with games and goods at the price they would bring.</summary>
    public decimal WorthWithThings => Worth + G.Plots.Sum(G.SellPrice) + G.OwnGoods.Sum(x => G.PriceIfSold(x.Key));
    public decimal ProfitSum => G.Reports.Sum(r => r.Profit);

    public Trial(Owner kind, int seed, Difficulty difficulty = Difficulty.Normal)
    {
        _kind = kind;
        _whim = new SeededRng(seed * 31 + 7);
        G = ManagerGame.New(Strategies.Plan, new SeededRng(seed), difficulty, secondVersion: true);
    }

    public Trial Run(int days)
    {
        for (int day = 1; day <= days; day++)
        {
            Morning();
            if (!G.OpenDoors().Ok) break;
            while (G.Phase == GamePhase.Open) { G.Tick(0.5); Evening(); }
            // From the report: the owner may have answered the bank already.
            Lowest = Math.Min(Lowest, G.LastReport!.CashAfter);
            if (G.ShortOfMoney || G.LastReport.CashAfter < 500) { ShortDays++; if (G.Messages.Any(m => m.App == PhoneApp.Money && m.Day >= G.Day - 1 && m.Options.Count >= 2)) OfferedWaysOut++; }
            Days.Add((G.Level, G.Reputation, G.Finance.Cash, G.Finance.Loan, G.LastReport!.Profit, G.LastReport.Visitors));
            if (G.Phase == GamePhase.Lost) break;
            if (day < days) G.StartNextDay();
        }
        return this;
    }

    private bool HireBest(StaffRole role)
    {
        var best = G.Candidates.Where(c => c.Role == role).OrderByDescending(c => c.Skill * 30 - (double)c.Wage).FirstOrDefault();
        return best is not null && G.Hire(best.Id).Ok;
    }
    private void Need(StaffRole role, int count) { while (G.Staff.Count(m => m.Role == role) < count && HireBest(role)) { } }
    private int Tables => G.Plots.Count(p => p.Owned && Catalog.Game(p.Kind).NeedsDealer);

    private void Morning()
    {
        if (_kind != Owner.Careless && G.Day == 1) { Strategies.Setup(G); return; }
        if (_kind == Owner.Careless) CarelessMorning();
        if (_kind == Owner.Attentive) AttentiveMorning();
    }

    // ---- Attentive ----

    private static readonly GameKind[] Order = [GameKind.MoneyWheel, GameKind.Craps, GameKind.Keno, GameKind.Poker, GameKind.Blackjack, GameKind.Bingo, GameKind.Roulette, GameKind.Ultimate, GameKind.Baccarat, GameKind.Pazaak, GameKind.Scoundrel];

    private void AttentiveMorning()
    {
        Answers();
        int crowd = G.LastReport!.PeakGuests, owned = G.Plots.Count(p => p.Owned);
        Need(StaffRole.Dealer, Tables + (Tables + 2) / 4);
        Need(StaffRole.Bartender, 1 + crowd / 45);
        Need(StaffRole.Cleaner, 1 + crowd / 45);
        Need(StaffRole.Technician, 1 + owned / 22);
        if (G.Day > 3) { Need(StaffRole.Guard, 1); Need(StaffRole.Clerk, 1); }
        if (G.Day > 9) Need(StaffRole.PitBoss, 1);
        if (G.Day == 5) G.SetCreditPolicy(CreditPolicy.Careful, 0.05m);
        foreach (var m in G.Staff.ToList()) if (m.Mood < 45) G.Raise(m.Id);
        foreach (var d in G.Debts) { G.AskAround(d.File.Id); G.DealWithDebtor(d.File.Id, d.File.Tried[0] == 0 ? DebtAction.FriendlyWord : DebtAction.Plan); }

        decimal Free() => G.Finance.Cash - 7000 - G.Finance.FixedCostsToday * 2 - G.BillsTotal;
        // One new kind of game first, then machines, then the house, then a nicer room.
        foreach (var kind in Order)
            if (!G.Plots.Any(p => p.Owned && p.Kind == kind) && Catalog.Game(kind).Price < Free() && G.CanBuyGame(kind).Ok)
                if (G.Plots.FirstOrDefault(p => !p.Owned && p.Kind == kind) is { } p && G.BuyGame(p.Id).Ok && Catalog.Game(kind).NeedsDealer) HireBest(StaffRole.Dealer);
        for (int i = 0; i < 2 && Free() > 3500 && G.Plots.Count(p => p.Owned && p.Kind == GameKind.Slot) < 5 + G.Day / 2; i++)
            if (G.Plots.FirstOrDefault(p => !p.Owned && p.Kind == GameKind.Slot) is { } slot) G.BuyGame(slot.Id);
        foreach (UpgradeKind u in Enum.GetValues<UpgradeKind>()) if (G.NextUpgradePrice(u) < Free()) G.BuyUpgrade(u);
        foreach (string area in new[] { "pit", "slots" })
            foreach (string good in new[] { "wall-damask", "floor-red", "neon-gold", "ceiling-stucco" })
                if (Goods.Find(good) is { } info && !(G.LookOf(area) is { } l && (l.North == good || l.Floor == good || l.Neon == good || l.Ceiling == good)) && G.PaintPrice(area, good) < Free() / 2) G.Paint(area, good);
        if (Free() > 1500 && G.OwnGoods.Count < 14 && Goods.All.LastOrDefault(x => !x.IsSurface && x.Taste is Taste.Classic or Taste.Plain && !x.IsSurface && x.Price < 500 && G.CanOrderGood(x.Id).Ok) is { } thing && G.OrderGood(thing.Id) is { Ok: true, Id: { } id }) PutSomewhere(id);
        if (G.Level >= 9) foreach (var p in G.Plots) if (p.Owned && p.Level == 1 && p.Kind is GameKind.Roulette or GameKind.Blackjack && G.UpgradePrice(p) < Free()) { G.UpgradeGame(p.Id); break; }

        if (G.Day % 7 is 4 or 5 && G.Finance.Cash > 4000)
        {
            var best = Marketing.All.Select(m => G.Offer(m.Kind)).Where(o => o.Ok && o.Price < 2000).OrderByDescending(o => o.MoreGuests * 12 - o.Price - o.VoucherBudget).FirstOrDefault();
            if (best is { } o && o.MoreGuests * 12 > o.Price + o.VoucherBudget) G.StartCampaign(o.Info.Kind, 1);
        }
        if (G.Level >= Levels.ClubCard) G.SetClubCard(2);
        if (Free() > 0 && G.Finance.Loan > 0) G.Repay(Math.Floor(Free() * 0.25m));
    }

    private void PutSomewhere(string id)
    {
        for (int i = 0; i < 60; i++) if (G.Place(id, -12 + _whim.NextDouble() * 24, -11 + _whim.NextDouble() * 30, 0).Ok) return;
    }

    // ---- Careless ----

    private void CarelessMorning()
    {
        if (G.Day == 1)
        {
            foreach (string id in new[] { "roulette-1", "blackjack-1", "slot-1", "slot-2", "slot-3" }) G.BuyGame(id);
            foreach (var role in new[] { StaffRole.Dealer, StaffRole.Dealer, StaffRole.Bartender }) HireBest(role);
        }
        else Answers();
        if (G.Day % 3 == 0) Need(StaffRole.Dealer, Tables);
        if (G.Day % 4 == 0) Need(StaffRole.Cleaner, 1);
        BuyAnything(1500);
    }

    /// <summary>Whatever the shop has, until the safe is nearly empty.</summary>
    private void BuyAnything(decimal keep)
    {
        for (int i = 0; i < 6 && G.Finance.Cash > keep + 500; i++)
        {
            switch (_whim.Next(0, 4))
            {
                case 0: if (G.Plots.Where(p => !p.Owned && Catalog.Game(p.Kind).Price < G.Finance.Cash - keep).Skip(_whim.Next(0, 6)).FirstOrDefault() is { } p) G.BuyGame(p.Id); break;
                case 1: var u = (UpgradeKind)_whim.Next(0, 6); if (G.NextUpgradePrice(u) < G.Finance.Cash - keep) G.BuyUpgrade(u); break;
                case 2: var good = Goods.All[_whim.Next(0, Goods.All.Count)]; if (good.IsSurface) { if (G.PaintPrice("slots", good.Id) < G.Finance.Cash - keep) G.Paint("slots", good.Id); } else if (good.Price < G.Finance.Cash - keep && G.OrderGood(good.Id) is { Ok: true, Id: { } id }) PutSomewhere(id); break;
                default: var m = Marketing.All[_whim.Next(0, Marketing.All.Count)]; if (m.Price < G.Finance.Cash - keep) G.StartCampaign(m.Kind, 1, 3); break;
            }
        }
    }

    // ---- All ----

    private void Answers()
    {
        foreach (var m in G.Messages.ToList())
        {
            if (!m.Open) continue;
            if (m.App is PhoneApp.Money or PhoneApp.Bills) { if (!G.AnswerMessage(m.Id, 0).Ok) G.AnswerMessage(m.Id, m.Options.Count - 1); }
            else G.AnswerMessage(m.Id, _kind == Owner.Attentive ? 0 : m.Options.Count - 1);
        }
    }

    private int _steps;

    private void Evening()
    {
        if (G.PendingDecision is { } d)
            if (!G.Decide(_kind == Owner.Attentive ? d.Kind switch { DecisionKind.WhaleLimit => 1, DecisionKind.BigMarker => d.Text.Contains("pays") ? 0 : 2, DecisionKind.CardCounter => 1, _ => 0 }
                : _kind == Owner.Careless ? _whim.Next(0, d.Options.Count) : d.Options.Count - 1).Ok) G.Decide(d.Options.Count - 1);
        if (++_steps % 60 != 0 || _kind == Owner.Nothing) return;
        if (_kind == Owner.Careless) { if (G.Finance.Cash > 4000) BuyAnything(1000); return; }
        Answers();
        foreach (var p in G.Plots) if (p.Owned && (p.Broken || p.Condition < 30) && p.RepairMinutes <= 0) G.RepairGame(p.Id);
    }
}
