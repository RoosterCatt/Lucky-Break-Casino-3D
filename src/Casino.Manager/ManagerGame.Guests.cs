namespace Casino.Manager;

public sealed partial class ManagerGame
{
    private static ArchetypeInfo Info(Guest g) => Catalog.Guests[(int)g.Archetype];

    // ---- Coming in ----

    /// <summary>Guests per opening day we expect now. The parts are multiplied, so each one can be felt.</summary>
    private double GuestsPerDay()
    {
        double appeal = 0;
        foreach (var p in _s.Plots) if (p.IsRunning) appeal += Catalog.Game(p.Kind).Appeal * (1 + 0.15 * (p.Level - 1));
        double campaigns = CampaignPull();
        return BaseGuestsPerDay * (0.4 + 0.6 * _s.Stars) * Math.Min(1.7, 0.35 + appeal / 9)
            * Catalog.WeekdayFactor[(_s.Day - 1) % 7] * (1 + campaigns) * (1 + 0.07 * UpgradeLevel(UpgradeKind.Neon))
            * (1 - 0.6 * _s.OddsTalk) * (_s.RivalDays > 0 ? 0.8 : 1) * (_s.TalkDays > 0 ? _s.TalkFactor : 1) * (_s.Difficulty switch { Difficulty.Easy => 1.1, Difficulty.Hard => 0.9, _ => 1 });
    }

    private const double BaseGuestsPerDay = 77;

    private void LetGuestsIn(double dt)
    {
        if (_s.Minute > Catalog.DayMinutes - 40) return; // nobody comes for the last minutes
        _s.NextArrival -= dt;
        while (_s.NextArrival <= 0)
        {
            double perMinute = GuestsPerDay() * Catalog.HourFactor[Math.Min(17, (int)(_s.Minute / 60))] / Catalog.DayMinutes;
            _s.NextArrival += -Math.Log(1 - _rng.NextDouble()) / Math.Max(0.01, perMinute);
            if (_s.BlackoutMinutes > 0) continue;
            var kind = PickArchetype();
            int group = kind == Archetype.PartyGroup ? _rng.Next(2, 5) : 1;
            for (int i = 0; i < group; i++) AddGuest(kind);
            if (kind == Archetype.PartyGroup && _rng.Chance(0.08)) Tell(NewsKind.Guest, $"A birthday party of {group} walks in, singing.");
        }
    }

    private Archetype PickArchetype()
    {
        if (_s.WhaleComing && _s.Minute > 300 && _rng.Chance(0.06)) { _s.WhaleComing = false; return Archetype.Whale; }
        if (_s.Stars >= 4.5 && _rng.Chance(0.003)) return Archetype.Whale;
        double total = 0;
        foreach (var a in Catalog.Guests) total += Weight(a);
        double r = _rng.NextDouble() * total;
        foreach (var a in Catalog.Guests) if ((r -= Weight(a)) < 0) return a.Kind;
        return Archetype.Tourist;

        double Weight(ArchetypeInfo a)
        {
            double w = a.Weight + a.StarWeight * (_s.Stars - 1);
            // The first days are gentle: nobody comes to cheat a house that has just opened.
            if (_s.Day <= 3 && a.Kind is (Archetype.Cheat or Archetype.CardCounter)) return 0;
            // High rollers hear about it when there is a table that takes their bets.
            if (_s.Second) w *= CampaignTaste(a.Kind) * (a.Kind is Archetype.Cheat or Archetype.CardCounter ? WordOfTheBlackList : 1);
            if (a.Kind == Archetype.HighRoller) return BiggestTableLimit() >= 200 ? w : w * 0.3;
            return CampaignRuns(CampaignKind.SlotTournament) && a.Kind is Archetype.Retiree ? w * 1.8 : w;
        }
    }

    private decimal BiggestTableLimit()
    {
        decimal biggest = 0;
        foreach (var p in _s.Plots) if (p.IsRunning && Catalog.Game(p.Kind).NeedsDealer && p.MaxBet > biggest) biggest = p.MaxBet;
        return biggest;
    }

    private Guest? AddGuest(Archetype kind, string? name = null, int look = 0)
    {
        if (_s.Guests.Count >= Catalog.MaxGuests) { _s.TurnedAway++; return null; }
        var a = Catalog.Guests[(int)kind];
        // Most purses are near the low end, a few are fat.
        double r = _rng.NextDouble();
        decimal purse = Math.Round((decimal)(a.PurseLow + (a.PurseHigh - a.PurseLow) * r * r) / 5m) * 5m;
        if (kind is not (Archetype.HighRoller or Archetype.Whale)) purse = Math.Round(purse * (decimal)(0.75 + 0.2 * _s.Stars)); // better houses draw fuller purses
        var g = new Guest
        {
            Id = _s.NextId++, Name = Names.Guest(_rng), Archetype = kind, Look = _rng.Next(0, int.MaxValue), Purse = purse, StartPurse = purse,
            Mood = _rng.Range(55, 70), Thirst = _rng.Range(5, 45), Energy = _rng.Range(65, 100),
            Honesty = Math.Clamp(a.Honesty + _rng.Range(-0.2, 0.12), 0, 1),
            BetWish = Math.Max(1, purse * (decimal)_rng.Range(a.BetLow, a.BetHigh)),
            Favourite = PickLiked(a), State = GuestState.Entering, FromX = _plan.Entrance.X, FromZ = _plan.Entrance.Z,
        };
        // Somebody who owes you comes back.
        if (name is not null) (g.Name, g.Look) = (name, look);
        else if (MayComeBack() is { Count: > 0 } back && kind is not Archetype.Whale && _rng.Chance(0.02 * back.Count))
        {
            var d = _rng.Pick(back);
            _s.Debtors.Remove(d);
            (g.Name, g.Debt, g.Honesty, g.AskedCredit) = (d.Name, d.Amount, d.Honesty, true);
            DebtorIsBack(g, d);
        }
        CameByCampaign(g);
        _s.Guests.Add(g);
        _s.Visitors++;
        if (kind == Archetype.Whale) { _s.WhaleSeen = true; Tell(NewsKind.Guest, $"A long car stops outside. {g.Name} walks in with {Money(purse)}."); }
        else if (kind == Archetype.HighRoller && _rng.Chance(0.12)) Tell(NewsKind.Guest, $"{g.Name}, a high roller, looks for a table with room for big bets.");
        if (!TakesVoucherToTheCage(g)) ChooseNext(g);
        g.State = GuestState.Entering;
        GuestChanged?.Invoke(g);
        return g;
    }

    private GameKind PickLiked(ArchetypeInfo a)
    {
        double r = _rng.NextDouble() * a.Likes.Sum(l => l.Weight);
        foreach (var l in a.Likes) if ((r -= l.Weight) < 0) return l.Kind;
        return a.Likes[0].Kind;
    }

    // ---- What a guest does next ----

    private readonly List<(PlotState Plot, double Weight)> _options = new(40);

    private void ChooseNext(Guest g)
    {
        if (g.Energy <= 5 || g.Mood < 12) { Leave(g, g.Mood < 12 ? "I have had enough." : "Time for bed."); return; }
        if (g.Thirst > 62 && g.File is not { NoMoreCredit: true } && (HasOnDuty(StaffRole.Bartender) || g.Thirst > 75 && _rng.Chance(0.3)))
        {
            Go(g, GuestState.Walking, TargetKind.Bar, null, -1, "I need a drink.");
            return;
        }

        var a = Info(g);
        _options.Clear();
        double total = 0;
        bool tooExpensive = false, full = false;
        PlotState? queueAt = null;
        foreach (var p in _s.Plots)
        {
            if (!p.IsRunning) continue;
            double like = 0.15; // anything is better than standing around
            foreach (var l in a.Likes) if (l.Kind == p.Kind) like = l.Weight;
            if (p.Kind == g.Favourite) like *= 1.6;
            if (a.Kind == Archetype.CardCounter && p.Kind != GameKind.Blackjack) continue;
            if (p.Kind == g.Avoid) like *= 0.3;
            if (a.Kind is Archetype.HighRoller or Archetype.Whale or Archetype.Regular && BestGuestsStayAway(p.Kind)) continue;
            double limits = LimitFit(g, p);
            if (limits <= 0) { tooExpensive |= like > 0.5; continue; }
            int seat = FreeSeat(p);
            if (seat < 0)
            {
                if (like > 1) { full = true; if (p.QueueLength < 3 && (queueAt is null || _rng.Chance(0.5))) queueAt = p; }
                continue;
            }
            var info = Catalog.Game(p.Kind);
            double rule = p.Rule switch { HouseRule.Friendly => 1 + 0.25 * a.OddsSense, HouseRule.Harsh => 1 / (1 + 0.35 * a.OddsSense), _ => 1 };
            double weight = like * info.Appeal * (1 + 0.15 * (p.Level - 1)) * (0.4 + p.Condition / 166) * limits * rule;
            // People sit down where people sit, except at the machines.
            if (info.Seats > 1) weight *= 1 + 0.25 * (info.Seats - CountFree(p));
            weight *= RoomOf(p.Area).Pull;
            _options.Add((p, weight));
            total += weight;
        }

        if (_options.Count > 0)
        {
            double r = _rng.NextDouble() * total;
            var pick = _options[^1].Plot;
            foreach (var (plot, weight) in _options) if ((r -= weight) < 0) { pick = plot; break; }
            int seat = FreeSeat(pick);
            pick.Seats[seat] = g.Id;
            Go(g, GuestState.Walking, TargetKind.Plot, pick.Id, seat, pick.Kind == g.Favourite ? "My favourite game!" : "Let's try this one.");
        }
        else if (full && queueAt is not null) Go(g, GuestState.Walking, TargetKind.Plot, queueAt.Id, -1, "I'll wait for a seat.");
        else if (tooExpensive)
        {
            Feel(g, MoodReason.Prices, -12);
            Leave(g, "The minimum bets are too high for me.");
        }
        else if (g.Wait > Info(g).Patience * 1.5 || _s.BlackoutMinutes > 0) Leave(g, "There is no seat for me here.");
        else
        {
            // Look around: stand near some game for a while.
            foreach (var p in _s.Plots) if (p is { Owned: true, Stored: false } && _rng.Chance(0.4)) { Go(g, GuestState.Walking, TargetKind.Plot, p.Id, -1, "Everything is taken. I'll look around."); return; }
            Go(g, GuestState.Walking, TargetKind.Bar, null, -1, "Nothing free. I'll have a look at the bar.");
        }
    }

    /// <summary>How well the limits fit the guest's wish: 0 = cannot or will not play here, 1 = fine.</summary>
    private static double LimitFit(Guest g, PlotState p)
    {
        if (g.Purse < p.MinBet) return 0;
        double wish = (double)WishAt(g, p.Kind);
        if (p.Kind == GameKind.Slot)
            return RoundEngine.SlotStake(p.Variant, Math.Max(p.MinBet, 0.01m), p.MinBet, Math.Min(p.MaxBet, g.Purse)) == 0 ? 0 : (double)p.MinBet > wish * 5 ? 0 : 1;
        if ((double)p.MinBet > wish * 3.5) return 0;
        if ((double)p.MinBet > wish) return 0.6;
        return (double)p.MaxBet < wish * 0.5 ? 0.35 : 1;
    }

    /// <summary>Fast games get smaller bets: nobody puts a table bet into a machine three times a minute.</summary>
    private static decimal WishAt(Guest g, GameKind kind) => kind switch
    {
        GameKind.Slot => g.BetWish * 0.35m,
        GameKind.Scoundrel or GameKind.Pazaak => g.BetWish * 2.5m,
        GameKind.MoneyWheel or GameKind.Keno or GameKind.Bingo => g.BetWish * 0.6m,
        _ => g.BetWish,
    };

    private static int FreeSeat(PlotState p) => Array.IndexOf(p.Seats, 0);
    private static int CountFree(PlotState p) { int n = 0; foreach (int s in p.Seats) if (s == 0) n++; return n; }

    private void Go(Guest g, GuestState state, TargetKind target, string? plotId, int seat, string thought)
    {
        (g.State, g.Target, g.TargetPlotId, g.Seat, g.Thought, g.Arrived, g.PlayedHere) = (state, target, plotId, seat, thought, false, 0);
        var to = PlaceOf(target, plotId);
        g.WalkLeft = new Spot(g.FromX, g.FromZ).DistanceTo(to) / WalkSpeed;
        (g.FromX, g.FromZ) = (to.X, to.Z);
        GuestChanged?.Invoke(g);
    }

    private Spot PlaceOf(TargetKind target, string? plotId) => target switch
    {
        TargetKind.Bar => _plan.Bar,
        TargetKind.Cage => _plan.Cage,
        TargetKind.Plot when plotId is not null && Plot(plotId) is { } p => new Spot(p.X, p.Z),
        _ => _plan.Entrance,
    };

    /// <summary>The app says the figure of this guest has reached its target. Without it the guest arrives after an estimated walk.</summary>
    public void Arrived(int guestId)
    {
        if (_s.Phase == GamePhase.Open && FindGuest(guestId) is { Arrived: false } g) Arrive(g);
    }

    private void Arrive(Guest g)
    {
        g.Arrived = true;
        g.WalkLeft = 0;
        switch (g.Target)
        {
            case TargetKind.Exit: SayGoodbye(g); return;
            case TargetKind.Bar: g.State = GuestState.AtBar; break;
            case TargetKind.Cage: g.State = GuestState.AtCage; break;
            default:
                var p = Plot(g.TargetPlotId!)!;
                if (g.Seat >= 0) SitDown(g, p);
                else if (p.IsRunning && FreeSeat(p) < 0) { g.State = GuestState.Queuing; p.QueueLength++; }
                else g.State = GuestState.Watching;
                break;
        }
        GuestChanged?.Invoke(g);
    }

    private void SitDown(Guest g, PlotState p)
    {
        g.State = GuestState.Playing;
        g.Wait = 0;
        g.PlayedHere = 0;
        g.AtTable = 0;
        p.Today.Visitors++;
        p.Total.Visitors++;
        BuyChips(g, p);
    }

    /// <summary>The drop: a guest changes about 20 bets into chips, and again when they are gone.</summary>
    private static void BuyChips(Guest g, PlotState p)
    {
        decimal chips = Math.Min(g.Purse, Math.Max(p.MinBet, Math.Min(p.MaxBet, WishAt(g, p.Kind))) * 20);
        g.BuyIn += chips;
        p.Today.Drop += chips;
        p.Total.Drop += chips;
    }

    private void StandUp(Guest g)
    {
        if (g.TargetPlotId is null || Plot(g.TargetPlotId) is not { } p) return;
        if (g.Seat >= 0 && p.Seats[g.Seat] == g.Id) p.Seats[g.Seat] = 0;
        if (g.State == GuestState.Queuing) { p.QueueLength--; g.State = GuestState.Watching; } // out of the line, once
        g.Seat = -1;
        g.BuyIn = 0;
        g.AtTable = 0;
    }

    private void ClearTable(PlotState p)
    {
        foreach (var g in _s.Guests)
            if (g.TargetPlotId == p.Id && g.State != GuestState.Leaving && g.State != GuestState.ThrownOut)
            {
                StandUp(g);
                Go(g, GuestState.Walking, TargetKind.Bar, null, -1, "They closed my game.");
            }
    }

    private void UpdateGuest(Guest g, double dt)
    {
        g.Thirst = Math.Min(100, g.Thirst + (g.Archetype == Archetype.PartyGroup ? 0.7 : 0.38) * dt);
        // Happy guests stay longer, fresh air helps.
        g.Energy -= dt * 80 / Info(g).StayMinutes * (1.35 - g.Mood / 150) * (1 - 0.08 * UpgradeLevel(UpgradeKind.Air));
        if (!g.Arrived)
        {
            g.WalkLeft -= dt;
            if (g.WalkLeft <= 0) Arrive(g);
            return;
        }
        double patience = Info(g).Patience;
        switch (g.State)
        {
            case GuestState.Playing:
                g.PlayedHere += dt;
                break;
            case GuestState.Queuing:
            {
                g.Wait += dt;
                var p = Plot(g.TargetPlotId!)!;
                int seat = p.IsRunning ? FreeSeat(p) : -1;
                if (seat >= 0 && IsFirstInLine(g))
                {
                    p.QueueLength--;
                    p.Seats[seat] = g.Id;
                    g.Seat = seat;
                    g.Thought = "Finally, a seat.";
                    SitDown(g, p);
                    GuestChanged?.Invoke(g);
                }
                else if (!p.IsRunning || g.Wait > patience) { StandUp(g); ChooseNext(g); }
                break;
            }
            case GuestState.Watching:
                g.Wait += dt;
                g.PlayedHere += dt;
                if (g.PlayedHere > 4) ChooseNext(g);
                break;
            case GuestState.AtBar:
                g.Wait += dt;
                if (g.Wait > patience * 1.5)
                {
                    Feel(g, HasOnDuty(StaffRole.Bartender) ? MoodReason.Service : MoodReason.Drinks, -8);
                    g.Thirst = Math.Min(g.Thirst, 55); // drinks from the tap and goes on
                    g.Wait = 0;
                    ChooseNext(g);
                }
                break;
            case GuestState.AtCage:
                g.Wait += dt;
                if (g.Wait > patience * 2 && !g.WantsMarker && g.Voucher != VoucherKind.None && !g.VoucherTaken) { Feel(g, MoodReason.Service, -6); g.Wait = 0; ChooseNext(g); g.Thought = "Nobody took my voucher."; }
                else if (g.Wait > patience * 2) { Feel(g, MoodReason.Service, -10); g.WantsMarker = false; Leave(g, "Nobody at the cashier!"); }
                break;
        }
    }

    private bool IsFirstInLine(Guest g)
    {
        foreach (var o in _s.Guests)
            if (o != g && o.State == GuestState.Queuing && o.TargetPlotId == g.TargetPlotId && o.Wait > g.Wait) return false;
        return true;
    }

    /// <summary>Slow things, once a minute: moods from the surroundings.</summary>
    private void UpdateGuestsMinute()
    {
        int crowd = _s.Guests.Count, music = UpgradeLevel(UpgradeKind.Music), carpet = UpgradeLevel(UpgradeKind.Carpet);
        double dirt = Math.Max(0, _s.Dirt * (1 - 0.12 * carpet) - 35) / 65 * 0.12;
        double noise = Math.Max(0, crowd - 65 - 5 * music) / 25.0 * 0.06, buzz = crowd is > 20 and < 70 ? 0.012 : 0;
        double comfort = 0.010 * (music + carpet + UpgradeLevel(UpgradeKind.Air) - 1);
        for (int i = _s.Guests.Count - 1; i >= 0; i--)
        {
            var g = _s.Guests[i];
            if (g.State is GuestState.Leaving or GuestState.ThrownOut) continue;
            var a = Info(g);
            if (dirt > 0) Feel(g, MoodReason.Dirt, -dirt);
            if (noise > 0) Feel(g, MoodReason.Noise, -noise); else if (buzz > 0) Feel(g, MoodReason.Noise, buzz);
            Feel(g, MoodReason.Comfort, comfort);
            var room = RoomOf(AreaOf(g));
            if (room.Mood != 0) Feel(g, MoodReason.Comfort, room.Mood);
            if (room.Rest > 0) g.Energy = Math.Min(100, g.Energy + room.Rest);
            if (g.Thirst > 80) { Feel(g, MoodReason.Drinks, -0.12); g.Thought = "I am so thirsty."; }
            if (g.State is GuestState.Queuing or GuestState.Watching || g.State is GuestState.AtBar or GuestState.AtCage && g.Wait > 4)
                Feel(g, g.State is GuestState.AtBar or GuestState.AtCage ? MoodReason.Service : MoodReason.Waiting, -0.35 * room.Waiting);
            if (g.State != GuestState.Playing) continue;
            var p = Plot(g.TargetPlotId!)!;
            if (!p.IsRunning)
            {
                Feel(g, MoodReason.Breakdowns, -3);
                StandUp(g);
                ChooseNext(g);
                continue;
            }
            Feel(g, MoodReason.Fun, 0.10 * (0.7 + 0.3 * Catalog.Game(p.Kind).Appeal) * (p.Kind == g.Favourite ? 1.3 : 1) * (1 + 0.1 * (p.Level - 1)));
            if (p.Rule == HouseRule.Friendly) Feel(g, MoodReason.Odds, 0.05 * a.OddsSense);
            if (p.Rule == HouseRule.Harsh) { Feel(g, MoodReason.Odds, -0.16 * a.OddsSense); if (a.OddsSense > 1 && _rng.Chance(0.01)) g.Thought = "These odds are a joke."; }
            if (p.Condition < 40) Feel(g, MoodReason.Breakdowns, -0.05);
            // After a while people want something else.
            if (g.PlayedHere > 20 && _rng.Chance(a.Kind == Archetype.CardCounter ? 0.002 : 0.02) || g.Thirst > 72 || g.Energy <= 5)
            {
                StandUp(g);
                ChooseNext(g);
            }
        }
    }

    internal void Feel(Guest g, MoodReason why, double change)
    {
        double before = g.Mood;
        g.Mood = Math.Clamp(before + change, 0, 100);
        _s.Moods[(int)why] += g.Mood - before;
    }

    // ---- The games ----

    private readonly List<Guest> _players = new(8);

    private void UpdatePlot(PlotState p, double dt)
    {
        p.Today.OpenMinutes += dt;
        p.Total.OpenMinutes += dt;
        if (p.RepairMinutes > 0 && (p.RepairMinutes -= dt) <= 0) { FinishRepair(p); RefreshRunning(p); }
        if (p.StopMinutes > 0 && (p.StopMinutes -= dt) <= 0) { (p.StoppedBecause, p.StopMinutes) = (null, 0); RefreshRunning(p); }
        if (!p.IsRunning) return;
        p.Today.UptimeMinutes += dt;
        p.Total.UptimeMinutes += dt;
        p.Today.AllSeatMinutes += dt * p.Seats.Length;
        p.Total.AllSeatMinutes += dt * p.Seats.Length;

        _players.Clear();
        foreach (int id in p.Seats) if (id != 0 && FindGuest(id) is { State: GuestState.Playing, Arrived: true } g) _players.Add(g);
        p.Today.SeatMinutes += dt * _players.Count;
        p.Total.SeatMinutes += dt * _players.Count;
        if (_players.Count == 0) { p.RoundTimer = RoundTime(p) * 0.5; return; }
        p.RoundTimer -= dt;
        if (p.RoundTimer > 0) return;
        p.RoundTimer += RoundTime(p);
        if (p.RoundTimer < 0) p.RoundTimer = 0;
        if (p.Kind == GameKind.Poker) PlayPokerHand(p); else PlayRound(p);
        p.Condition = Math.Max(0, p.Condition - Catalog.Game(p.Kind).WearPerRound * _rng.Range(0.6, 1.4));
        if (p.Condition < 40 && _rng.Chance((40 - p.Condition) / 40 * 0.12 * Catalog.Game(p.Kind).WearPerRound / 0.03)) BreakDown(p);
    }

    private double RoundTime(PlotState p) => Catalog.Game(p.Kind).RoundMinutes * (1 - 0.12 * (p.Level - 1)) / p.DealerSpeed * _rng.Range(0.9, 1.1);

    /// <summary>The bet for this round: the wish, a bit more on a good run, inside the limits and the purse. 0 if the purse is too thin.</summary>
    private decimal NextBet(Guest g, PlotState p)
    {
        decimal wish = WishAt(g, p.Kind) * (decimal)(_rng.Range(0.8, 1.2) * (1 + 0.6 * Math.Max(0, g.LuckFeeling)));
        decimal max = Math.Min(p.MaxBet, g.Purse);
        if (max < p.MinBet) return 0;
        if (p.Kind == GameKind.Slot) return RoundEngine.SlotStake(p.Variant, wish, p.MinBet, max);
        decimal step = wish switch { < 20 => 1, < 200 => 5, < 1000 => 25, _ => 100 };
        return Math.Clamp(Math.Floor(wish / step) * step, p.MinBet, Math.Floor(max));
    }

    private void PlayRound(PlotState p)
    {
        p.LastResult = _rounds.Begin(p.Kind, p.Rule);
        bool played = false;
        foreach (var g in _players)
        {
            decimal bet = NextBet(g, p);
            if (bet <= 0) { RanDry(g); continue; }
            var r = _rounds.Bet(p.Kind, p.Rule, p.Variant, bet, g.Purse, p.MaxBet, g.Archetype == Archetype.CardCounter);
            decimal back = r.Returned;
            // A cheat slips extra chips onto a winning bet now and then.
            if (g.Archetype == Archetype.Cheat && p.Kind != GameKind.Slot && back > r.Stake && _rng.Chance(0.3)) back += r.Stake;
            Settle(g, p, r.Stake, back);
            played = true;
        }
        if (played) CountRound(p);
    }

    /// <summary>Poker is played between the guests: one of them takes the pot, the house takes the rake.</summary>
    private void PlayPokerHand(PlotState p)
    {
        for (int i = _players.Count - 1; i >= 0; i--)
            if (_players[i].Purse < p.MinBet * 2) { RanDry(_players[i]); _players.RemoveAt(i); }
        if (_players.Count < 2) { foreach (var g in _players) { g.Thought = "I need somebody to play with."; Feel(g, MoodReason.Waiting, -0.5); } return; }
        // Everybody pays the minimum; those who stay in pay up to four times their wish.
        Span<decimal> stakes = stackalloc decimal[_players.Count];
        decimal pot = 0;
        int winner = _rng.Next(0, _players.Count);
        for (int i = 0; i < _players.Count; i++)
        {
            var g = _players[i];
            decimal stake = i == winner || _rng.Chance(0.4) ? NextBet(g, p) * _rng.Next(1, 4) : p.MinBet;
            pot += stakes[i] = Math.Floor(Math.Clamp(stake, p.MinBet, g.Purse));
        }
        decimal rake = RoundEngine.RakeFor(pot);
        p.LastResult = $"{_players[winner].Name} wins {Money(pot - rake)}";
        for (int i = 0; i < stakes.Length; i++) Settle(_players[i], p, stakes[i], i == winner ? pot - rake : 0, EntryKind.Rake);
        CountRound(p);
    }

    private void CountRound(PlotState p) { p.RoundNumber++; p.Today.Rounds++; p.Total.Rounds++; AddPoints(PointsPerPlayMinute * Catalog.Game(p.Kind).RoundMinutes); }

    private void Settle(Guest g, PlotState p, decimal stake, decimal returned, EntryKind kind = EntryKind.GameWin)
    {
        decimal net = returned - stake;
        g.Purse += net;
        g.Net += net;
        g.AtTable += net;
        if (g.AtTable <= -g.BuyIn && g.Purse > 0) BuyChips(g, p);
        p.Today.Handle += stake; p.Total.Handle += stake;
        p.Today.Win -= net; p.Total.Win -= net;
        _s.Finance.Book(kind, -net);
        if (kind == EntryKind.GameWin) WinCoverPays(g, p, stake, net);
        g.Bets += stake;
        decimal promised = kind == EntryKind.Rake ? -net : stake * (decimal)Catalog.Rule(p.Kind, p.Rule).Edge;
        p.Today.Promised += promised; p.Total.Promised += promised;
        if (net > 0) MatchPlayPays(g, p, stake);

        double size = (double)(net / Math.Max(1, g.StartPurse));
        Feel(g, MoodReason.Luck, Math.Clamp(size * (size > 0 ? 28 : 22), -6, 12));
        g.LuckFeeling = Math.Clamp(g.LuckFeeling * 0.9 + (net > 0 ? 0.12 : net < 0 ? -0.08 : 0), -1, 1);
        if (net >= g.StartPurse * 0.5m && net >= 100) BigWin(g, p, net);
        else if (net > 0 && g.LuckFeeling > 0.6) g.Thought = "I'm on a roll!";
        else if (g.LuckFeeling < -0.6) g.Thought = "Nothing works today.";
        RoundPlayed?.Invoke(p.Id, g.Id, stake, returned);
        if (net > 0 && g.File is { HoldNextWin: true }) HoldTheWin(g, net);

        double ahead = (double)(g.Net / Math.Max(1, g.StartPurse));
        if (ahead > 1.5 && g.Archetype is not Archetype.CardCounter && _rng.Chance(0.05))
        {
            StandUp(g);
            CashOutAndLeave(g, "I stop while I am ahead.");
        }
        else if (ahead < -0.25 && g.Archetype is (Archetype.HighRoller or Archetype.Whale) && !g.AskedCredit && _rng.Chance(0.02))
        {
            // Big players ask early: they want to win it back with bigger bets.
            StandUp(g);
            if (!TryBorrow(g, 0.7)) ChooseNext(g);
        }
        else if (ahead < -0.6 && _rng.Chance(0.02)) { StandUp(g); CashOutAndLeave(g, "That is enough for today."); }
    }

    private void BigWin(Guest g, PlotState p, decimal net)
    {
        g.Thought = "Yes! Look at that!";
        if (net < 500 && !_rng.Chance(0.2) || p.Kind == GameKind.Poker && !_rng.Chance(0.2)) return;
        Tell(NewsKind.Guest, $"{g.Name} wins {Money(net)} at {NameOf(p)}. People cheer.");
        foreach (var o in _s.Guests) if (o != g) Feel(o, MoodReason.Fun, 0.6);
        if (p.Kind == GameKind.Slot && net >= 1000) Comes(DecisionKind.JackpotPhoto, plot: p, guest: g, amount: net);
    }

    /// <summary>The purse is empty, or too thin for this game.</summary>
    private void RanDry(Guest g)
    {
        StandUp(g);
        if (g.Purse >= g.StartPurse * 0.25m && g.Purse >= 5) { ChooseNext(g); return; } // still enough for a cheaper game
        if (!TryBorrow(g, g.Archetype is Archetype.HighRoller or Archetype.Whale or Archetype.Cheat ? 0.6 : 0.3)) Leave(g, "My money is gone.");
    }

    /// <summary>Sends the guest to the cage for a marker, if the house gives any and the guest dares to ask (once a visit).</summary>
    private bool TryBorrow(Guest g, double chance)
    {
        if (_s.Credit == CreditPolicy.Off || g.AskedCredit || g.Mood <= 28 || g.Archetype == Archetype.CardCounter
            || !HasOnDuty(StaffRole.Clerk) || !_rng.Chance(chance)) return false;
        g.AskedCredit = g.WantsMarker = true;
        g.MarkerWish = Math.Max(50, Math.Round(g.StartPurse * (decimal)_rng.Range(0.4, 1.5) / 50) * 50);
        g.Wait = 0;
        Go(g, GuestState.Walking, TargetKind.Cage, null, -1, "Maybe they lend me something.");
        return true;
    }

    // ---- Bar and cage ----

    private void ServeAtBarAndCage(double dt)
    {
        if (LongestWaiting(GuestState.AtBar) is { } thirsty)
        {
            _s.BarWork += dt * ServiceSpeed(StaffRole.Bartender) * (1 + 0.25 * UpgradeLevel(UpgradeKind.Bar)) / 1.6;
            if (_s.BarWork >= 1) { _s.BarWork = 0; ServeDrink(thirsty); }
        }
        if (LongestWaiting(GuestState.AtCage) is { } waiting)
        {
            _s.CageWork += dt * ServiceSpeed(StaffRole.Clerk) / 2.5;
            if (_s.CageWork >= 1) { _s.CageWork = 0; ServeAtCage(waiting); }
        }
    }

    private Guest? LongestWaiting(GuestState state)
    {
        Guest? first = null;
        foreach (var g in _s.Guests) if (g.State == state && g.Arrived && (first is null || g.Wait > first.Wait)) first = g;
        return first;
    }

    private void ServeDrink(Guest g)
    {
        int bar = UpgradeLevel(UpgradeKind.Bar);
        bool free = CampaignRuns(CampaignKind.FreeDrinks) || UseDrinkVoucher(g);
        decimal price = free ? 0 : 7 + 2 * bar;
        if (g.Purse >= price)
        {
            g.Purse -= price;
            _s.Finance.Book(EntryKind.Drinks, price - 2); // the bottle costs you $2
            g.BarBill += price - 2;
            g.Thirst = 5;
            g.Drinks++;
            Feel(g, MoodReason.Drinks, 4 + 1.5 * bar + (free ? 3 : 0));
            g.Thought = free ? "Free drinks, I love this place." : "That was good.";
        }
        else g.Thirst = 50;
        g.Wait = 0;
        ChooseNext(g);
        if (g.Drinks >= 2 && _rng.Chance(g.Archetype == Archetype.PartyGroup ? 0.10 * g.Drinks : 0.03 * g.Drinks)) Comes(DecisionKind.DrunkGuest, guest: g);
    }

    private void ServeAtCage(Guest g)
    {
        g.Wait = 0;
        if (!g.WantsMarker && TakeVoucher(g)) return;
        if (!g.WantsMarker) { Leave(g, "Money in my pocket. Good night!"); return; }
        g.WantsMarker = false;
        double skill = 0, clerks = 0;
        foreach (var m in _s.Staff) if (m is { Role: StaffRole.Clerk, State: StaffState.Working }) { skill += m.Skill; clerks++; }
        // The clerk guesses how honest the guest is; a skilled one guesses well.
        double guess = g.Honesty + _rng.Range(-1, 1) * (0.35 - 0.06 * (clerks > 0 ? skill / clerks : 1));
        var (needed, share) = _s.Credit switch { CreditPolicy.Careful => (0.85, 0.5m), CreditPolicy.Normal => (0.65, 1m), _ => (0.2, 2m) };
        decimal amount = Math.Min(g.MarkerWish, Math.Round(g.StartPurse * share / 50) * 50);
        if (guess < needed || amount < 50)
        {
            Feel(g, MoodReason.Credit, -8);
            Leave(g, "They do not trust me.");
        }
        else if (amount < 1000 || !Comes(DecisionKind.BigMarker, guest: g, amount: amount)) Lend(g, Math.Min(amount, 5000));
        else if (_s.Decision?.GuestId == g.Id) { g.State = GuestState.Watching; g.PlayedHere = -90; g.Thought = "The boss decides about my marker."; GuestChanged?.Invoke(g); }
    }

    private void Lend(Guest g, decimal amount)
    {
        _s.Finance.Book(EntryKind.MarkerLent, -amount);
        g.Purse += amount;
        g.Debt += Math.Round(amount * (1 + _s.MarkerInterest), 2);
        g.File ??= NewFile(g);
        g.File.Lent += amount;
        g.Energy = Math.Max(g.Energy, 30);
        Feel(g, MoodReason.Credit, 6 - 30 * (double)_s.MarkerInterest);
        g.Thought = "Back in the game!";
        ChooseNext(g);
    }

    // ---- Going home ----

    private void CashOutAndLeave(Guest g, string thought)
    {
        // A big winner wants to change his chips first.
        if (g.Net < 300 || !HasOnDuty(StaffRole.Clerk)) { if (g.Net >= 300) Feel(g, MoodReason.Service, -10); Leave(g, thought); return; }
        g.Wait = 0;
        Go(g, GuestState.Walking, TargetKind.Cage, null, -1, "I want to cash out.");
    }

    private void Leave(Guest g, string thought)
    {
        StandUp(g);
        Go(g, GuestState.Leaving, TargetKind.Exit, null, -1, thought);
    }

    private void ThrowOut(Guest g, string thought)
    {
        StandUp(g);
        Go(g, GuestState.ThrownOut, TargetKind.Exit, null, -1, thought);
    }

    /// <summary>Out of the door: pays markers, tells friends, is gone.</summary>
    private void SayGoodbye(Guest g)
    {
        StandUp(g);
        if (g.Debt > 0)
        {
            if (_rng.Chance(PaysAtTheDoor(g)) && g.Purse > 0)
            {
                decimal pay = Math.Min(g.Purse, g.Debt);
                g.Purse -= pay;
                g.Debt -= pay;
                _s.Finance.Book(EntryKind.MarkerRepaid, pay);
            }
            if (g.Debt > 0) _s.Debtors.Add(CloseFile(g));
        }
        EndOfVisit(g);
        if (g.State != GuestState.ThrownOut)
        {
            _s.MoodSum += g.Mood;
            _s.MoodCount++;
            TellFriends(g.Mood, g.Archetype is Archetype.HighRoller or Archetype.Whale ? 4 : 1);
        }
        _s.Guests.Remove(g);
        GuestGone?.Invoke(g.Id);
    }

    /// <summary>Every guest moves the stars a little towards what the house deserves: 60 % the guest's mood, 40 % the house itself.</summary>
    private void TellFriends(double mood, double weight)
    {
        double happy = Math.Clamp((mood - 25) / 60, 0, 1);
        double deserved = 1 + 4 * (0.6 * happy + 0.4 * HouseQuality()) - 1.5 * _s.OddsTalk;
        _s.Stars = Math.Clamp(_s.Stars + (deserved - _s.Stars) * 0.0006 * weight, 1, 5);
    }

    /// <summary>Word gets around, slowly: every night the talk of the town moves 12 % towards what the house offers now.
    /// 1 = a harsh rule at every game, -0.5 = a friendly one everywhere. Full harsh talk costs a star and a half and 60 % of the guests.</summary>
    private void SpreadTheWord()
    {
        double games = 0, talk = 0;
        foreach (var p in _s.Plots)
            if (p.Owned) { games++; talk += p.Rule switch { HouseRule.Harsh => 1, HouseRule.Friendly => -0.5, _ => 0 }; }
        if (games > 0) _s.OddsTalk += (talk / games - _s.OddsTalk) * 0.12;
    }

    /// <summary>0 to 1: how much house there is. Different games that run, how many, their levels, and upgrades.</summary>
    internal double HouseQuality()
    {
        int kinds = 0, games = 0, levels = 0, seen = 0;
        foreach (var p in _s.Plots)
        {
            if (!p.IsRunning) continue;
            games++;
            levels += p.Level - 1;
            if ((seen & 1 << (int)p.Kind) == 0) { seen |= 1 << (int)p.Kind; kinds++; }
        }
        int upgrades = 0;
        foreach (int u in _s.Upgrades) upgrades += u;
        return RoomQuality() + 0.35 * Math.Min(1, kinds / 9.0) + 0.25 * Math.Min(1, games / 24.0) + 0.3 * Math.Min(1, upgrades / 14.0) + 0.1 * Math.Min(1, levels / 15.0);
    }
}
