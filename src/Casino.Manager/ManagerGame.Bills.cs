namespace Casino.Manager;

// Bills with dates, a warning before money runs out, and a way out when it did.
public sealed partial class ManagerGame
{
    private const decimal OpeningLicence = 120;
    private const int FeeAfterDays = 2, TroubleAfterDays = 4, CollectedAfterDays = 14;

    /// <summary>Unpaid bills, the most urgent first. Empty in the first version: there everything is paid at closing.</summary>
    public IReadOnlyList<Bill> Bills => _s.Bills;
    public decimal BillsTotal => _s.Bills.Sum(b => b.Amount);
    /// <summary>0 while there is time, else how many days too late.</summary>
    public int DaysLate(Bill b) => Math.Max(0, _s.Day - b.DueDay);
    /// <summary>What must be paid within this many days, today included.</summary>
    public decimal DueWithin(int days) => _s.Bills.Where(b => b.DueDay < _s.Day + days).Sum(b => b.Amount);
    /// <summary>True: every bill is paid by itself at closing on its last day, as long as there is money.</summary>
    public bool AutoPay => _s.AutoPay;
    /// <summary>"" or what an unpaid bill does to the house now.</summary>
    public string BillTrouble
    {
        get
        {
            foreach (var p in _s.Plots) if (p.Dark) return "Part of the house has no power until the bills are paid.";
            return _s.StaffUnpaid ? "Half of the staff stay at home until wages are paid." : "";
        }
    }

    public CommandResult SetAutoPay(bool on, string? who = null) => Act(who, () => { _s.AutoPay = on; return Yes(on ? "Bills are paid by themselves on their day." : "You pay the bills yourself."); });

    public CommandResult PayBill(int id, string? who = null) => Act(who, () =>
    {
        if (_s.Bills.Find(b => b.Id == id) is not { } bill) return No("This bill is paid.");
        if (_s.Finance.Cash < bill.Amount) return TooPoor(bill.Amount);
        Settle(bill);
        AfterPaying();
        return Yes($"{bill.Name} paid: {Money(bill.Amount)}.");
    });

    /// <summary>Pays as many bills as there is money for, the most urgent first.</summary>
    public CommandResult PayAllBills(string? who = null) => Act(who, () =>
    {
        if (_s.Bills.Count == 0) return No("There is nothing to pay.");
        decimal before = BillsTotal;
        PayWhatWeCan();
        AfterPaying();
        decimal paid = before - BillsTotal;
        if (paid == 0) return TooPoor(_s.Bills.Min(b => b.Amount));
        return Yes(_s.Bills.Count == 0 ? $"All paid: {Money(paid)}." : $"Paid {Money(paid)}. {Money(BillsTotal)} is still open.");
    });

    private void Settle(Bill bill)
    {
        _s.Finance.Book(EntryKind.BillsOpen, -bill.Amount);
        _s.Bills.Remove(bill);
        Over("pay", "It is paid.", bill.Id.ToString(Plain));
    }

    private void PayWhatWeCan(bool onlyDue = false)
    {
        for (int i = 0; i < _s.Bills.Count;)
            if (_s.Bills[i].Amount <= _s.Finance.Cash && (!onlyDue || _s.Bills[i].DueDay <= _s.Day)) Settle(_s.Bills[i]); else i++;
    }

    private void AfterPaying()
    {
        bool dark = _s.Bills.Exists(b => b.Kind is BillKind.Power or BillKind.Rent or BillKind.Licence && DaysLate(b) >= TroubleAfterDays);
        if (!dark) { foreach (var p in _s.Plots) p.Dark = false; Over("payall", "The lights are on again."); }
        if (_s.StaffUnpaid && !_s.Bills.Exists(b => b.Kind == BillKind.Wages && DaysLate(b) >= TroubleAfterDays))
        {
            _s.StaffUnpaid = false;
            if (_s.Phase == GamePhase.Open) foreach (var m in _s.Staff) if (m.State == StaffState.OffDuty) m.State = m.Role == StaffRole.Dealer ? StaffState.Idle : StaffState.Working;
            Tell(NewsKind.Staff, "Wages are paid. Everybody is back.");
        }
        AssignDealers();
        RefreshNumbers();
    }

    /// <summary>At closing: what the day cost. Paid at once in the first version, in the second it goes on the bills.</summary>
    private void CostsOfTheDay()
    {
        Charge(BillKind.Wages, EntryKind.Wages, _s.Staff.Where(m => m.State != StaffState.OffDuty || !_s.StaffUnpaid).Sum(m => m.Wage));
        Charge(BillKind.Power, EntryKind.Upkeep, UpkeepToday());
        Charge(BillKind.Rent, EntryKind.Rent, RentToday());
        Charge(BillKind.Loan, EntryKind.LoanInterest, InterestToday());
        if (_s.Second && _s.Day % 7 == 0 && _s.Day > GentleDays) Charge(BillKind.Licence, EntryKind.Licence, LicenceForTheWeek());
        if (_s.Second && _s.AutoPay) PayWhatWeCan(onlyDue: true);
    }

    /// <summary>Each Sunday from day 14 on: $20 for a game with a dealer, $5 for a machine, for one week.</summary>
    private decimal LicenceForTheWeek() => _s.Plots.Where(p => p is { Owned: true, Stored: false }).Sum(p => Catalog.Game(p.Kind).NeedsDealer ? 20m : 5m);

    private void Charge(BillKind kind, EntryKind entry, decimal amount)
    {
        _s.Finance.Book(entry, -amount);
        if (!_s.Second || amount == 0) return;
        _s.Finance.Book(EntryKind.BillsOpen, amount);
        var bill = _s.Bills.Find(b => b.Kind == kind && b.DueDay > _s.Day);
        if (bill is null)
        {
            // Wages and power every third day, rent on Sundays, the bank on Fridays, the licence a week later.
            var (every, on) = kind switch { BillKind.Wages => (3, 0), BillKind.Power => (3, 1), BillKind.Loan => (7, 5), _ => (7, 0) };
            int due = _s.Day + 1;
            while (due % every != on) due++;
            _s.Bills.Add(bill = new Bill { Id = _s.NextId++, Kind = kind, FirstDay = _s.Day, DueDay = due });
            _s.Bills.Sort((a, b) => a.DueDay != b.DueDay ? a.DueDay - b.DueDay : a.Id - b.Id);
        }
        bill.Amount += amount;
    }

    /// <summary>In the morning: late fees, a dark room, staff who stay at home, and after two weeks the bill is collected.</summary>
    private void LookAtBills()
    {
        if (!_s.Second) return;
        bool dark = false, unpaid = false;
        for (int i = _s.Bills.Count - 1; i >= 0; i--)
        {
            var b = _s.Bills[i];
            int late = DaysLate(b);
            if (late == FeeAfterDays)
            {
                decimal fee = Math.Ceiling(b.Amount * 0.05m);
                _s.Finance.Book(EntryKind.LateFees, -fee);
                _s.Finance.Book(EntryKind.BillsOpen, fee);
                (b.Fee, b.Amount) = (b.Fee + fee, b.Amount + fee);
                Write(PhoneApp.Bills, b.Name, "Two days late", $"{b.Name}: {Money(b.Amount)} with a fee of {Money(fee)}. In two days {(b.Kind == BillKind.Wages ? "half of the staff stay at home" : b.Kind == BillKind.Loan ? "the bank lends no more" : "a room goes dark")}.", BillOptions(b));
            }
            else if (late == 10) Write(PhoneApp.Bills, b.Name, "Last letter", $"{b.Name}: {Money(b.Amount)}. In four days it is collected, even if the safe is empty.", BillOptions(b));
            if (late >= CollectedAfterDays)
            {
                Settle(b);
                Tell(NewsKind.Trouble, $"{b.Name}: {Money(b.Amount)} was collected at the door.");
                continue;
            }
            if (late < TroubleAfterDays) continue;
            if (b.Kind == BillKind.Wages) unpaid = true; else if (b.Kind != BillKind.Loan) dark = true;
        }
        if (dark && !_s.Plots.Exists(p => p.Dark)) TurnOffARoom();
        if (unpaid && !_s.StaffUnpaid)
        {
            _s.StaffUnpaid = true;
            foreach (var m in _s.Staff) m.Mood = Math.Max(0, m.Mood - 10);
            Write(PhoneApp.Staff, "Your staff", "No pay, no work", "Half of us stay at home until the wages are paid.", _s.Bills.Find(b => b.Kind == BillKind.Wages) is { } w ? BillOptions(w) : null);
        }
        AfterPaying();
    }

    private MessageOption[] BillOptions(Bill b) => [new() { Text = $"Pay {Money(b.Amount)}", Hint = "Then all is well again.", Does = "pay", What = b.Id.ToString(Plain) }, new() { Text = "Later", Hint = "The bill stays open." }];

    /// <summary>The room with the fewest games, never all of them: with one room only, every second game.</summary>
    private void TurnOffARoom()
    {
        var games = _s.Plots.Where(p => p is { Owned: true, Stored: false }).ToList();
        var rooms = games.GroupBy(p => p.Area).OrderBy(r => r.Count()).ToList();
        if (rooms.Count > 1) foreach (var p in rooms[0]) p.Dark = true;
        else for (int i = 1; i < games.Count; i += 2) games[i].Dark = true;
        string where = rooms.Count > 1 ? _plan.Area(rooms[0].Key)?.Name ?? "One room" : "Half of the hall";
        Write(PhoneApp.Bills, "Power company", "Lights off", $"{where} has no power until the late bills are paid.",
            [new() { Text = "Pay what I can", Hint = $"All open bills: {Money(BillsTotal)}.", Does = "payall" }, new() { Text = "Later", Hint = "It stays dark there." }]);
        Tell(NewsKind.Trouble, $"{where} is dark: unpaid bills.");
    }

    /// <summary>Called when people start work. Without pay every second one stays away.</summary>
    private void SomeStayHome()
    {
        if (!_s.StaffUnpaid) return;
        for (int i = 1; i < _s.Staff.Count; i += 2) _s.Staff[i].State = StaffState.OffDuty;
    }

    // ---- Before the money runs out, and after ----

    /// <summary>What must be there at closing tonight: the bills of today. In the first version all costs of the day.</summary>
    public decimal NeededTonight => _s.Second ? DueWithin(1) - _s.DailyExtras.Sum(x => x.Amount) : _s.Finance.FixedCostsToday;
    /// <summary>What the next three days ask for: the bills until then and what today adds to them.</summary>
    public decimal NeededSoon => DueWithin(3) + _s.Finance.FixedCostsToday;

    /// <summary>A warning to hang on a purchase, or "".</summary>
    private string TonightNote()
    {
        var f = _s.Finance;
        if (!_s.Second || f.Cash >= NeededSoon) return "";
        string bank = f.LoanLimit - f.Loan >= 500 && !BankSaysNo ? $" The bank would lend {Money(f.LoanLimit - f.Loan)}." : "";
        return $" Careful: {(f.Cash < NeededTonight ? $"tonight {Money(NeededTonight)} is due" : $"about {Money(NeededSoon)} is due within three days")}, you have {Money(f.Cash)}.{bank}";
    }

    /// <summary>True when the money does not reach for the next days, or one unlucky evening could eat it.</summary>
    public bool ShortOfMoney => _s.Finance.Cash < (_s.Second ? Math.Max(1500, NeededSoon) : 500);

    private CommandResult WillManage() { _s.LastMoneyTalk = _s.Day + 2; return Yes("Good luck. The bank is still there."); }

    /// <summary>At any hour, once a day at most, and not for three days after "I will manage" unless the safe is empty: a message that names the way out.</summary>
    private void LookAtMoney()
    {
        if (!_s.Second || _s.Phase == GamePhase.Lost) return;
        if (!ShortOfMoney) { if (_s.Finance.Cash > 2 * NeededSoon) Over("manage", "You have money again."); return; }
        if (_s.LastMoneyTalk == _s.Day || _s.LastMoneyTalk > _s.Day && _s.Finance.Cash >= 0) return;
        _s.LastMoneyTalk = _s.Day;
        Over("manage", "There is a newer letter.");
        var f = _s.Finance;
        decimal due = NeededSoon, room = f.LoanLimit - f.Loan;
        var options = new List<MessageOption>();
        decimal borrow = Math.Min(room, Math.Ceiling(Math.Max(3000, due - f.Cash + 2 * f.FixedCostsToday) / 1000) * 1000);
        if (borrow >= 500 && !BankSaysNo) options.Add(new() { Text = $"Borrow {Money(borrow)}", Hint = $"{(f.LoanRate * 100).ToString("0.0", Plain)} % a day. Pay it back when things go well.", Does = "borrow", Amount = borrow });
        PlotState? worst = null;
        foreach (var p in _s.Plots) if (p.Owned && _s.Plots.Count(x => x.Owned) > 2 && (worst is null || NumbersOf(p).SevenDays.Win < NumbersOf(worst).SevenDays.Win)) worst = p;
        if (worst is not null) options.Add(new() { Text = $"Sell {NameOf(worst)} for {Money(SellPrice(worst))}", Hint = "It brought the least in the last days.", Does = "sell", What = worst.Id });
        if (_s.Bills.Count > 0 && (_s.LastDelay == 0 || _s.Day - _s.LastDelay >= 14)) options.Add(new() { Text = "Ask for five more days", Hint = "They agree, once in two weeks.", Does = "delay" });
        options.Add(new() { Text = "I will manage", Hint = "Fair odds, fewer costs, a good weekend.", Does = "manage" });
        string text = due > 0 ? $"You have {Money(f.Cash)}. The next days cost about {Money(due)}." : $"You have {Money(f.Cash)}. That is thin.";
        Write(PhoneApp.Money, "Your bank", "Short of money", text + " There are ways out:", options);
        Tell(NewsKind.Trouble, "Money is short. The bank wrote to you.");
    }

    private bool BankSaysNo => _s.Bills.Exists(b => b.Kind == BillKind.Loan && DaysLate(b) >= TroubleAfterDays);

    private CommandResult DelayBills()
    {
        if (_s.LastDelay != 0 && _s.Day - _s.LastDelay < 14) return No("They waited already.");
        _s.LastDelay = _s.Day;
        foreach (var b in _s.Bills) b.DueDay = Math.Max(b.DueDay, _s.Day) + 5;
        AfterPaying();
        return Yes("Everybody waits five more days.");
    }
}
