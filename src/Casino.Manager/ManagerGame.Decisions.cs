namespace Casino.Manager;

public sealed partial class ManagerGame
{
    /// <summary>Puts a card on the table. False when there is one already, or the last was a moment ago.</summary>
    internal bool Ask(DecisionKind kind, PlotState? plot = null, Guest? guest = null, StaffMember? staff = null, decimal amount = 0)
    {
        if (_s.Decision is not null || _s.QuietMinutes > 100 || _s.Phase != GamePhase.Open) return false;
        if (kind > DecisionKind.BigMarker) return Begin(kind);
        bool guard = HasOnDuty(StaffRole.Guard);
        string who = guest?.Name ?? staff?.Name ?? "", where = plot is null ? "" : NameOf(plot);
        var (title, text, options) = kind switch
        {
            DecisionKind.CardCounter => ("Card counter?", $"{who} at {where} bets small, then suddenly big. The dealer thinks this guest counts cards.", new DecisionOption[]
            {
                new("Ask the guest to leave", "The big bets stop. A few guests will not like it."),
                new("Only small bets from now on", "The guest will soon go. Nobody notices."),
                new("Let it be", "The guest has a small edge over you as long as the big bets go on."),
            }),
            DecisionKind.ChipCheat => ("Chips that move", $"{who} at {where} adds chips to the bet after the result is known.", new DecisionOption[]
            {
                new("Throw the guest out and ask for the money", guard ? "A guard is here: you get back what was won." : "Without a guard you get nothing back."),
                new("Give a quiet warning", "No noise. Two in three stop and go."),
                new("Look away", "The cheating goes on. No trouble tonight."),
            }),
            DecisionKind.DrunkGuest => ("One drink too many", $"{who} has had {guest!.Drinks} drinks and sings to the slot machines.", new DecisionOption[]
            {
                new("Pay for a taxi ($40)", "Everybody is happy, and the guest will remember it."),
                new("Have the guest taken outside", guard ? "The guard does it quickly." : "Without a guard this gets loud."),
                new("Leave the guest alone", "Bigger bets, but the others get annoyed."),
            }),
            DecisionKind.WhaleLimit => ("A private limit", $"{who} wants to bet up to {Money(amount)} a round at {where}, today only.", new DecisionOption[]
            {
                new("Agree", $"The odds are on your side, but one bad hour can cost {Money(amount * 10)}. A good one brings as much."),
                new("Half of it", $"Up to {Money(amount / 2)}. Half the risk, and the guest is fine with it."),
                new("No, the sign is the sign", "No risk. The guest is not amused and may leave."),
            }),
            DecisionKind.MachineBroken => ("Out of order", $"{where} has stopped.", new DecisionOption[]
            {
                new($"Express repair ({Money(amount)})", "Runs again in 5 minutes, as good as new."),
                new("Wait", HasOnDuty(StaffRole.Technician) ? "Your technician comes when there is time." : "You have no technician: it stays closed until you order a repair."),
            }),
            DecisionKind.Inspector => ("The inspector", "A person in a grey coat asks to see the games and the floor.", new DecisionOption[]
            {
                new("Show everything", HouseLooksBad ? "The floor is dirty or games are worn: expect a fine." : "The house is in good shape. This will look good in the paper."),
                new("Close the worst corner first ($250)", "Hides the worst: half the fine, or half the praise."),
            }),
            DecisionKind.JackpotPhoto => ("Picture with the winner", $"{who} just won {Money(amount)} and wants a photo with you and a big paper cheque.", new DecisionOption[]
            {
                new("Smile, and pay for champagne ($150)", "The picture goes around town, as good as flyers for two days."),
                new("A quick photo", "Costs nothing. The guest is happy."),
                new("No photos in here", "The guest is a little hurt."),
            }),
            DecisionKind.StaffRaise => ("More pay, please", $"{who} works hard and asks for {Money(amount)} a day instead of {Money(staff!.Wage)}.", new DecisionOption[]
            {
                new("Agree", "A happy worker is faster and stays."),
                new($"One-time bonus ({Money(staff.Wage)})", "Helps for a while. The question will come back."),
                new("Not now", "The mood drops. Very unhappy people quit."),
            }),
            DecisionKind.PowerCut => ("Lights out", "The power is gone in the whole street.", new DecisionOption[]
            {
                new("Rent a generator ($600)", "Light again in 5 minutes."),
                new("Candles and free drinks ($4 a guest)", "The games stop for 30 minutes, but people will talk about it kindly."),
                new("Wait", "The games stop for 30 minutes. Many guests get annoyed."),
            }),
            DecisionKind.RivalAds => ("The other casino", "The Golden Goose down the road offers free buffets and has posters everywhere.", new DecisionOption[]
            {
                new("Answer with your own ads ($900)", "You keep your guests."),
                new("Tell a joke about geese", "One time in two the town laughs with you. If not, 20 % fewer guests for two days."),
                new("Ignore it", "About 20 % fewer guests for two days."),
            }),
            _ => ("A big marker", $"{who} wants to borrow {Money(amount)}. {ClerkOpinion(guest!)}", new DecisionOption[]
            {
                new("Lend it", $"It comes back with {Percent(_s.MarkerInterest)} on top, if it comes back."),
                new("Lend half", "Half the risk. The guest is content."),
                new("No", "The guest leaves unhappy."),
            }),
        };
        _s.LastAsked[(int)kind] = _s.Day;
        _s.CardsToday++;
        _s.Decision = new Decision
        {
            Id = _s.NextId++, Kind = kind, Title = title, Text = text, Options = options, PlotId = plot?.Id,
            GuestId = guest?.Id ?? 0, StaffId = staff?.Id ?? 0, Amount = amount, MinutesLeft = 60,
        };
        return true;
    }

    private static string ClerkOpinion(Guest g) => g.Honesty switch
    {
        > 0.85 => "The clerk says: this one pays.",
        > 0.6 => "The clerk is not sure.",
        _ => "The clerk frowns and shakes a finger.",
    };

    private bool HouseLooksBad => _s.Dirt > 45 || WornGames() > 1;

    private void UpdateDecisions()
    {
        if (_s.QuietMinutes > 0) _s.QuietMinutes--;
        if (_s.Decision is { } d)
        {
            if (--d.MinutesLeft <= 0) Decide(d.Options.Count - 1);
            return;
        }
        // What follows from an earlier answer comes first, and keeps its place among the cards of the day.
        UpdateStories();
        if (_s.Decision is not null || _s.QuietMinutes > 0 || _s.Minute > Catalog.DayMinutes - 90 || !_rng.Chance(0.009)) return;
        double r = _rng.NextDouble();
        if (r < 0.30) { AskForRaise(); return; } // with a full day, or lately, they get the answer of last time
        if (r < 0.45) AskForPrivateLimit();
        if (_s.Decision is not null) return;
        int coming = 0;
        foreach (var s in _s.Stories) if (s.Due < _s.Day * Catalog.DayMinutes) coming++;
        if (_s.CardsToday + coming >= _s.CardsWanted) return;
        if (r < 0.37) { if (_s.Day > 3) Comes(DecisionKind.Inspector); }
        else if (r < 0.44) { if (_s.Day > 2) Comes(DecisionKind.PowerCut); }
        else if (r < 0.51) { if (_s.Day > 4) Comes(DecisionKind.RivalAds); }
        if (_s.Decision is null) StartTale();
    }

    /// <summary>Asks, unless the same card came in the last eight days or the day is full. Then the staff does what you
    /// decided last time (everyday matters only), or nothing happens. True if it was dealt with one way or the other.</summary>
    private bool Comes(DecisionKind kind, PlotState? plot = null, Guest? guest = null, StaffMember? staff = null, decimal amount = 0)
    {
        if (!AskedLately(kind) && _s.CardsToday < 4) return Ask(kind, plot, guest, staff, amount);
        int option = _s.LastAnswer[(int)kind] - 1;
        if (option < 0 || _s.Decision is { } open && open.Kind == kind) return false;
        if (TooDear(PriceOfAnswer(kind, option, amount, staff))) return false; // the staff does not spend what is not there
        decimal cash = _s.Finance.Cash;
        string result;
        switch (kind)
        {
            case DecisionKind.CardCounter: result = DecideCounter(guest!, option); break;
            case DecisionKind.ChipCheat: result = DecideCheat(guest!, option); break;
            case DecisionKind.DrunkGuest: result = DecideDrunk(guest!, option); break;
            case DecisionKind.MachineBroken: result = DecideRepair(plot!, option, amount); break;
            case DecisionKind.StaffRaise: result = DecideRaise(staff!, option, amount); _s.QuietMinutes = 45; break;
            case DecisionKind.BigMarker: result = DecideMarker(guest!, option == 0 && guest!.Honesty <= 0.6 ? 2 : option, Math.Min(amount, 5000)); break;
            default: return false;
        }
        // Doing nothing again is not worth a line.
        if (option == 0 || option == 1 && kind != DecisionKind.MachineBroken || kind == DecisionKind.StaffRaise) Tell(NewsKind.Info, $"As last time: {result}");
        CardAnswered?.Invoke(new CardAnswer { Kind = kind, Option = option, By = "Staff", Message = result, Money = _s.Finance.Cash - cash });
        return true;
    }

    /// <summary>The worst paid person asks, if the pay is below what others would give.</summary>
    private void AskForRaise()
    {
        StaffMember? worst = null;
        foreach (var m in _s.Staff) if (m.DaysHere >= 2 && (worst is null || m.Wage / FairWage(m) < worst.Wage / FairWage(worst))) worst = m;
        if (worst is not null && worst.Wage < FairWage(worst) * 1.05m) Comes(DecisionKind.StaffRaise, staff: worst, amount: Math.Ceiling(worst.Wage * 1.12m));
    }

    private void AskForPrivateLimit()
    {
        foreach (var g in _s.Guests)
        {
            if (g.State != GuestState.Playing || g.Archetype is not (Archetype.HighRoller or Archetype.Whale)) continue;
            var p = Plot(g.TargetPlotId!)!;
            if (p.Kind is GameKind.Poker or GameKind.Slot || g.BetWish <= p.MaxBet) continue;
            Comes(DecisionKind.WhaleLimit, p, g, amount: Math.Clamp(Math.Round(g.BetWish * 1.5m / 100) * 100, p.MaxBet * 2, Math.Max(4000, p.MaxBet * 2)));
            return;
        }
    }

    /// <summary>Answers the card with the option of this number, 0 for the first. The message says what happened.
    /// With several owners, <paramref name="who"/> is the one who decided; the news names them.</summary>
    public CommandResult Decide(int option, string? who = null)
    {
        if (_s.Decision is not { } d) return No("There is nothing to decide.");
        if (option < 0 || option >= d.Options.Count) return No("There is no such answer.");
        var guest = FindGuest(d.GuestId);
        var staff = FindStaff(d.StaffId);
        var plot = d.PlotId is null ? null : Plot(d.PlotId);
        if (d.Story is null && PriceOfAnswer(d.Kind, option, d.Amount, staff) is var price && TooDear(price)) return TooPoor(price); // the card stays open
        _s.Decision = null;
        _s.QuietMinutes = 45;
        // Somebody may have left while you were thinking.
        if (d.GuestId != 0 && guest is (null or { State: GuestState.Leaving }) || d.StaffId != 0 && staff is null) return Yes("Too late, the person is already gone.");
        _s.LastAnswer[(int)d.Kind] = option + 1;
        decimal cash = _s.Finance.Cash;
        string result = d.Story is { } story ? Turn(story, option) : d.Kind switch
        {
            DecisionKind.CardCounter => DecideCounter(guest!, option),
            DecisionKind.ChipCheat => DecideCheat(guest!, option),
            DecisionKind.DrunkGuest => DecideDrunk(guest!, option),
            DecisionKind.WhaleLimit => DecideLimit(guest!, plot!, option, d.Amount),
            DecisionKind.MachineBroken => DecideRepair(plot!, option, d.Amount),
            DecisionKind.Inspector => DecideInspector(option),
            DecisionKind.JackpotPhoto => DecidePhoto(guest!, option),
            DecisionKind.StaffRaise => DecideRaise(staff!, option, d.Amount),
            DecisionKind.PowerCut => DecidePowerCut(option),
            DecisionKind.RivalAds => DecideRival(option),
            _ => DecideMarker(guest!, option, d.Amount),
        };
        result = OneDot(result);
        Tell(NewsKind.Info, string.IsNullOrEmpty(who) ? result : $"{who} decides: {result}");
        var (respect, law) = (d.Options[option].Respect, d.Options[option].Law);
        _s.Respect += respect;
        _s.Law += law;
        RefreshNumbers();
        CardAnswered?.Invoke(new CardAnswer
        {
            CardId = d.Id, Kind = d.Kind, Step = d.Step, Option = option, By = who ?? "", Message = result, Money = _s.Finance.Cash - cash, Respect = respect, Law = law,
        });
        return Yes(result) with { Respect = respect, Law = law };
    }

    /// <summary>What an answer costs at once. The last answer of a card is never in this list: it is what happens when nobody answers.</summary>
    private static decimal PriceOfAnswer(DecisionKind kind, int option, decimal amount, StaffMember? staff) => (kind, option) switch
    {
        (DecisionKind.MachineBroken, 0) => amount,
        (DecisionKind.DrunkGuest, 0) => 40,
        (DecisionKind.JackpotPhoto, 0) => 150,
        (DecisionKind.StaffRaise, 1) => staff?.Wage ?? 0,
        (DecisionKind.PowerCut, 0) => 600,
        (DecisionKind.RivalAds, 0) => 900,
        _ => 0,
    };

    private bool TooDear(decimal price) => _s.Second && price > 0 && price > _s.Finance.Cash;

    private string DecideCounter(Guest g, int option)
    {
        g.Exposed = true;
        if (option == 0) { ThrowOut(g, "Being good is not a crime!"); MoodOfAll(MoodReason.Trouble, -1.5); return $"{g.Name} leaves. Some heads turn."; }
        if (option == 1) { Leave(g, "Small bets only? No fun."); return $"{g.Name} plays two small hands and goes."; }
        return $"{g.Name} plays on.";
    }

    private string DecideCheat(Guest g, int option)
    {
        if (option == 0)
        {
            g.Exposed = true;
            decimal back = HasOnDuty(StaffRole.Guard) ? Math.Clamp(g.Net, 0, g.Purse) : 0;
            g.Purse -= back;
            g.Net -= back;
            _s.Finance.Book(EntryKind.GameWin, back);
            ThrowOut(g, "You will hear from me!");
            MoodOfAll(MoodReason.Trouble, 1);
            return back > 0 ? $"{g.Name} gives back {Money(back)} and is out." : $"{g.Name} is out.";
        }
        if (option == 1 && _rng.Chance(0.67)) { Leave(g, "Me? Never. I was going anyway."); return $"{g.Name} suddenly has to go."; }
        if (option == 1) return $"{g.Name} nods, and smiles a bit too much.";
        g.Exposed = true;
        return "You look at the ceiling for a while.";
    }

    private string DecideDrunk(Guest g, int option)
    {
        if (option == 0)
        {
            _s.Finance.Book(EntryKind.Comps, -40);
            Feel(g, MoodReason.Service, 15);
            Leave(g, "You are my best friend!");
            return "A taxi, a wave, a song from the window.";
        }
        if (option == 1)
        {
            ThrowOut(g, "I can walk alone!");
            if (HasOnDuty(StaffRole.Guard)) return "Done in a minute.";
            MoodOfAll(MoodReason.Trouble, -3);
            return "It takes three people and a lot of shouting.";
        }
        g.BetWish *= 1.5m;
        g.Drinks = 0;
        MoodOfAll(MoodReason.Trouble, -2);
        return "The song has many verses.";
    }

    private string DecideLimit(Guest g, PlotState p, int option, decimal amount)
    {
        if (option == 2)
        {
            Feel(g, MoodReason.Service, -15);
            if (_rng.Chance(0.5)) Leave(g, "Then I play elsewhere.");
            return $"{g.Name} raises an eyebrow.";
        }
        if (!p.PrivateLimit) p.UsualMaxBet = p.MaxBet;
        p.PrivateLimit = true;
        p.MaxBet = option == 0 ? amount : Math.Floor(amount / 2);
        Feel(g, MoodReason.Service, option == 0 ? 15 : 6);
        return $"{NameOf(p)} takes up to {Money(p.MaxBet)} until closing.";
    }

    private string DecideRepair(PlotState p, int option, decimal price)
    {
        if (option != 0 || !p.Broken) return "A sign says: out of order.";
        _s.Finance.Book(EntryKind.Repairs, -price);
        p.RepairMinutes = 5;
        p.OwnRepair = false;
        return "The mechanic is already running.";
    }

    private string DecideInspector(int option)
    {
        if (option == 1) _s.Finance.Book(EntryKind.FinesAndTrouble, -250);
        if (!HouseLooksBad) { ChangeStars(option == 1 ? 0.03 : 0.06); return "\"A proper house\", says the report."; }
        decimal fine = Math.Round((500 + 300 * (decimal)_s.Stars) / (option == 1 ? 2 : 1));
        _s.Finance.Book(EntryKind.FinesAndTrouble, -fine);
        ChangeStars(option == 1 ? -0.04 : -0.08);
        return $"A fine of {Money(fine)}. Clean up and repair.";
    }

    private string DecidePhoto(Guest g, int option)
    {
        if (option == 2) { Feel(g, MoodReason.Service, -10); return $"{g.Name} shrugs."; }
        Feel(g, MoodReason.Service, option == 0 ? 15 : 8);
        if (option == 1) return "Click.";
        _s.Finance.Book(EntryKind.Marketing, -150);
        if (!CampaignRuns(CampaignKind.Flyers)) _s.Campaigns.Add(new RunningCampaign { Kind = CampaignKind.Flyers, DaysLeft = 2, StartsDay = _s.Day, EndsDay = _s.Day + 1 });
        return "The picture hangs in every shop.";
    }

    private string DecideRaise(StaffMember m, int option, decimal wage)
    {
        if (option == 0) { m.Wage = wage; m.Mood = Math.Min(100, m.Mood + 20); return $"{m.Name} beams."; }
        if (option == 1) { _s.Finance.Book(EntryKind.Wages, -m.Wage); m.Mood = Math.Min(100, m.Mood + 12); return $"{m.Name} says thanks."; }
        m.Mood = Math.Max(0, m.Mood - 18);
        return $"{m.Name} goes back to work without a word.";
    }

    private string DecidePowerCut(int option)
    {
        if (option == 0)
        {
            _s.Finance.Book(EntryKind.FinesAndTrouble, -600);
            _s.BlackoutMinutes = 5;
            return "The generator coughs and starts.";
        }
        _s.BlackoutMinutes = 30;
        if (option == 1) _s.Finance.Book(EntryKind.Comps, -4 * _s.Guests.Count);
        MoodOfAll(option == 1 ? MoodReason.Service : MoodReason.Trouble, option == 1 ? 6 : -8);
        foreach (var g in _s.Guests)
        {
            if (option == 1) g.Thirst = 10;
            if (g.State is not (GuestState.Playing or GuestState.Queuing)) continue;
            StandUp(g);
            Go(g, GuestState.Walking, TargetKind.Bar, null, -1, option == 1 ? "Candles! How lovely." : "I can't see a thing.");
        }
        return option == 1 ? "Candles on every table. It is almost romantic." : "It is dark.";
    }

    private string DecideRival(int option)
    {
        if (option == 0) { _s.Finance.Book(EntryKind.Marketing, -900); return "Your posters are bigger."; }
        if (option == 1 && _rng.Chance(0.5)) { ChangeStars(0.03); return "The whole town quacks. Free advertising!"; }
        _s.RivalDays = 2;
        return option == 1 ? "Nobody laughs. The buffet is full." : "The buffet draws people away.";
    }

    private string DecideMarker(Guest g, int option, decimal amount)
    {
        if (option == 2) { Feel(g, MoodReason.Credit, -12); Leave(g, "They do not trust me."); return $"{g.Name} walks out."; }
        if (option == 1) amount = Math.Round(amount / 2);
        Lend(g, amount);
        return $"{Money(amount)} over the counter.";
    }

    private static string Percent(decimal share) => (share * 100).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " %";
}
