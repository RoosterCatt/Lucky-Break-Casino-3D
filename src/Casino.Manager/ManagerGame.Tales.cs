namespace Casino.Manager;

// The tales themselves, part 1. One method each: pick -1 shows the step (a card, or a quiet outcome), pick 0.. answers its card.
// Amounts come from Fit, chances are said in words in the hints, and what a tale needs later is in its Story.
public sealed partial class ManagerGame
{
    private string Turn(Story s, int pick) => s.Kind switch
    {
        DecisionKind.FloorFight => FloorFight(s, pick),
        DecisionKind.StaffRomance => StaffRomance(s, pick),
        DecisionKind.StaffFeud => StaffFeud(s, pick),
        DecisionKind.LuckyDealer => LuckyDealer(s, pick),
        DecisionKind.StolenPainting => StolenPainting(s, pick),
        DecisionKind.HealthCheck => HealthCheck(s, pick),
        DecisionKind.FilmStar => FilmStar(s, pick),
        DecisionKind.FilmShoot => FilmShoot(s, pick),
        DecisionKind.TourBus => TourBus(s, pick),
        DecisionKind.PressRumour => PressRumour(s, pick),
        DecisionKind.RivalBet => RivalBet(s, pick),
        DecisionKind.LostChild => LostChild(s, pick),
        DecisionKind.HotMachine => HotMachine(s, pick),
        DecisionKind.FakeBill => FakeBill(s, pick),
        DecisionKind.BankManager => BankManager(s, pick),
        DecisionKind.CardSystem => CardSystem(s, pick),
        DecisionKind.Birthday => Birthday(s, pick),
        DecisionKind.AnonymousLetter => AnonymousLetter(s, pick),
        DecisionKind.HouseCat => HouseCat(s, pick),
        DecisionKind.GhostRumour => GhostRumour(s, pick),
        DecisionKind.StrikeThreat => StrikeThreat(s, pick),
        DecisionKind.LotteryTicket => LotteryTicket(s, pick),
        DecisionKind.Magician => Magician(s, pick),
        DecisionKind.Nephew => Nephew(s, pick),
        DecisionKind.FlowerVan => FlowerVan(s, pick),
        DecisionKind.Goose => Goose(s, pick),
        DecisionKind.Poaching => Poaching(s, pick),
        DecisionKind.OldChip => OldChip(s, pick),
        _ => SilentMinute(s, pick),
    };

    /// <summary>Who and where. False when the right people are not in the house at the moment.</summary>
    private bool Cast(Story s)
    {
        switch (s.Kind)
        {
            case DecisionKind.FloorFight:
            {
                if (Player(g => g.Archetype is not (Archetype.Whale or Archetype.HighRoller) && NextTo(g) is not null) is not { } a) return false;
                TakeGuest(s, a);
                (s.GuestId2, s.Name2) = (NextTo(a)!.Id, NextTo(a)!.Name);
                s.Amount = Fit(50);
                return s.Name != s.Name2;
            }
            case DecisionKind.StaffRomance or DecisionKind.StaffFeud:
            {
                if (Worker(_ => true) is not { } a || Worker(m => m != a && m.Name != a.Name) is not { } b) return false;
                TakeStaff(s, a);
                (s.StaffId2, s.Name2) = (b.Id, b.Name);
                return true;
            }
            case DecisionKind.LuckyDealer:
                if (Place(p => p.DealerId != 0 && p.Today.Win < 0 && p.Kind != GameKind.Poker) is not { } hot) return false;
                TakeStaff(s, FindStaff(hot.DealerId)!);
                (s.PlotId, s.Amount) = (hot.Id, Fit(80));
                return true;
            case DecisionKind.HotMachine:
                if (Place(p => p.Kind == GameKind.Slot && p.Today.Win <= -150) is not { } slot) return false;
                (s.PlotId, s.Amount) = (slot.Id, Fit(90));
                return true;
            case DecisionKind.StolenPainting: s.Amount = Fit(120); return true;
            case DecisionKind.HealthCheck: s.Amount = Fit(220); return HasOnDuty(StaffRole.Bartender);
            case DecisionKind.FilmStar:
                (s.Name, s.Look) = (_rng.Pick(Stars), _rng.Next(1, int.MaxValue));
                if (Visit(s.Name, s.Look, Archetype.HighRoller, "Nobody will know me in these glasses.") is not { } star) return false;
                s.GuestId = star.Id;
                return true;
            case DecisionKind.FilmShoot:
                if (Place(p => Catalog.Game(p.Kind).Seats > 3) is not { } set) return false;
                (s.PlotId, s.Amount) = (set.Id, Fit(260));
                return true;
            case DecisionKind.TourBus: s.Number = 12; s.Amount = 24; return _s.Minute < 700 && _s.Guests.Count < 60;
            case DecisionKind.PressRumour: s.Amount = Fit(70); return true;
            case DecisionKind.RivalBet:
            {
                if (LastReport is not { Visitors: > 30 } r) return false;
                // Tomorrow against yesterday, with what the weekday does; she adds a little or takes a little away.
                double tomorrow = r.Visitors * Catalog.WeekdayFactor[_s.Day % 7] / Catalog.WeekdayFactor[(r.Day - 1) % 7];
                (s.Number, s.Amount) = ((int)(tomorrow * _rng.Range(0.95, 1.12)), Fit(250));
                return true;
            }
            case DecisionKind.LostChild:
                if (Player(g => g.Archetype is Archetype.Tourist or Archetype.Regular) is not { } parent) return false;
                TakeGuest(s, parent);
                return _s.Minute < 800;
            case DecisionKind.FakeBill: s.Amount = 50; return HasOnDuty(StaffRole.Clerk);
            case DecisionKind.BankManager:
                if (_s.Finance.Loan <= 0 || Visit("Mrs. Dunmore", 4711, Archetype.Regular, "Purely to understand the customer.") is not { } bank) return false;
                (s.GuestId, s.Name, s.Amount) = (bank.Id, bank.Name, Fit(90));
                return true;
            case DecisionKind.CardSystem: return _s.Guests.Count > 12;
            case DecisionKind.Birthday:
                if (Player(g => g.Archetype is Archetype.Regular or Archetype.Retiree) is not { } old) return false;
                TakeGuest(s, old);
                (s.Number, s.Amount) = (_rng.Next(70, 92), Fit(50));
                return true;
            case DecisionKind.AnonymousLetter:
                if (Worker(_ => true) is not { } writer) return false;
                TakeStaff(s, writer);
                s.Amount = Fit(60);
                return true;
            case DecisionKind.HouseCat:
                if (_s.Marks.Contains("cat") || Place(p => Catalog.Game(p.Kind).NeedsDealer) is not { } bed) return false;
                (s.PlotId, s.Amount) = (bed.Id, 30);
                return true;
            case DecisionKind.GhostRumour:
                if (Worker(m => m.Role is StaffRole.Cleaner or StaffRole.Bartender) is not { } witness || Place(_ => true) is not { } haunted) return false;
                TakeStaff(s, witness);
                s.PlotId = haunted.Id;
                return _s.Minute > 300;
            case DecisionKind.StrikeThreat:
                if (_s.Staff.Count < 5 || _s.Staff.Average(m => m.Mood) > 78) return false;
                if (Worker(m => m.Role == StaffRole.Dealer) is not { } speaker) return false;
                TakeStaff(s, speaker);
                s.Amount = Fit(300);
                return true;
            case DecisionKind.LotteryTicket:
                if (Worker(m => m.Role == StaffRole.Cleaner) is not { } cleaner || Place(p => Catalog.Game(p.Kind).NeedsDealer) is not { } spot) return false;
                TakeStaff(s, cleaner);
                (s.PlotId, s.Amount) = (spot.Id, Fit(400));
                return true;
            case DecisionKind.Magician: s.Amount = Fit(90); return _s.Guests.Count > 8;
            case DecisionKind.Nephew: s.Name = _rng.Pick(Nephews); s.Look = _rng.Next(1, int.MaxValue); return true;
            case DecisionKind.FlowerVan: s.Amount = Fit(50); return true;
            case DecisionKind.Goose: s.PlotId = Place(_ => true)?.Id; s.Amount = Fit(60); return s.PlotId is not null;
            case DecisionKind.Poaching:
            {
                StaffMember? best = null;
                foreach (var m in _s.Staff) if (best is null || m.Skill > best.Skill) best = m;
                if (best is null || _s.Staff.Count < 4) return false;
                TakeStaff(s, best);
                s.Amount = Math.Ceiling(best.Wage * 1.1m);
                return true;
            }
            case DecisionKind.OldChip:
                NewPerson(s);
                if (Visit(s.Name, s.Look, Archetype.Retiree, "It has hardly changed.") is not { } owner) return false;
                (s.GuestId, s.Amount) = (owner.Id, Fit(150));
                return true;
            default: return _s.Minute > 600 && _s.Guests.Count > 10 && Worker(m => m.Role == StaffRole.Bartender) is { } bar && TakeStaff(s, bar);
        }
    }

    private static readonly string[] Stars = ["Val Vance", "Dale Diamond", "Marlowe Finch"];
    private static readonly string[] Nephews = ["Kevin", "Norbert", "Little Walter"];

    private static bool TakeGuest(Story s, Guest g) { (s.GuestId, s.Name, s.Look, s.PlotId) = (g.Id, g.Name, g.Look, g.TargetPlotId); return true; }
    private static bool TakeStaff(Story s, StaffMember m) { (s.StaffId, s.Name, s.Look) = (m.Id, m.Name, m.Look); return true; }

    private Guest? NextTo(Guest g)
    {
        foreach (int id in Plot(g.TargetPlotId!)!.Seats) if (id != 0 && id != g.Id && FindGuest(id) is { State: GuestState.Playing } o) return o;
        return null;
    }

    /// <summary>Somebody new on the payroll who did not come from the list of candidates.</summary>
    private StaffMember Join(string name, int look, StaffRole role, int skill)
    {
        var m = new StaffMember { Id = _s.NextId++, Name = name, Look = look, Role = role, Skill = skill, Mood = 85 };
        m.Wage = Math.Ceiling(FairWage(m));
        m.State = role == StaffRole.Dealer ? StaffState.Idle : StaffState.Working;
        _s.Staff.Add(m);
        AssignDealers();
        return m;
    }

    private string FloorFight(Story s, int pick)
    {
        bool guard = HasOnDuty(StaffRole.Guard);
        switch (s.Step)
        {
            case 0 when pick < 0:
                Show(IncidentKind.Fight, IncidentPlace.Plot, 60, $"{s.Name} against {s.Name2}", s.PlotId, [s.GuestId, s.GuestId2]);
                return Card(s, "Jackets off", $"{s.Name} and {s.Name2} both say the same chips at {At(s.PlotId)} are theirs. One of them has just taken off a jacket.",
                    O("Send somebody over to end it", guard ? "Your guard is quick. A person with a sore pride may come back." : "You have no guard, so this gets loud. A sore pride may come back.", 1),
                    O($"Two steaks, two tables ({Money(s.Amount)})", "Peace for the price of a dinner. People have become friends over less."),
                    O("Hold the bets on who wins", "The room will love it and so will the family. The police would not.", 1, 2));
            case 0:
            {
                EndIncident(IncidentKind.Fight);
                Guest a = FindGuest(s.GuestId)!, b = FindGuest(s.GuestId2) ?? a;
                if (pick == 1)
                {
                    Spend(EntryKind.Comps, s.Amount);
                    Feel(a, MoodReason.Service, 10);
                    Feel(b, MoodReason.Service, 10);
                    if (s.Truth < 0.5) Days(s, 2, 2);
                    return "Medium rare, and nobody remembers whose chips they were.";
                }
                Out(a, "My jacket! Give me my jacket!");
                Out(b, "I had him. Everybody saw it.");
                if (pick == 2)
                {
                    MoodOfAll(MoodReason.Fun, 2);
                    if (s.Truth < 0.4) { Spend(EntryKind.FinesAndTrouble, s.Amount * 2); return $"It ends in a draw and a broken lamp. {Money(s.Amount * 2)} for the lamp."; }
                    Earn(s.Amount);
                    return $"Two swings, both miss, both sit down on the floor. The house keeps {Money(s.Amount)} of the bets.";
                }
                MoodOfAll(MoodReason.Trouble, guard ? -0.5 : -2);
                if (s.Truth < 0.45) { s.Amount = Fit(130); Days(s, 1, 2); }
                return guard ? "Two people, two arms, one door." : "The bartender, a chair and a wet towel do what they can.";
            }
            case 1 when pick < 0:
                Show(IncidentKind.Lawyer, IncidentPlace.Door, 60, "A lawyer with a folder");
                return Card(s, "A very small bandage", $"{s.Name} is back with a lawyer and a bandage on one finger. They want {Money(s.Amount)} for the pain.",
                    O($"Pay the {Money(s.Amount)}", "It is over, and quietly."),
                    UpgradeLevel(UpgradeKind.Cameras) > 0 ? O("Show the lawyer the tape", "Your cameras saw who took off the jacket. This is as good as won.")
                        : O("Talk about a tape", "There is no tape. One time in two the lawyer believes you, else it costs double."),
                    O("Ask the lawyer to play a round first", "One lawyer in two forgets why they came. The other half sends a bigger bill."));
            default:
                if (pick < 0) // two steaks later
                {
                    for (int i = 0; i < 3; i++) { if (i == 2) NewPerson(s); Visit(i == 1 ? s.Name2 : s.Name, s.Look + i, Archetype.PartyGroup, "Best place to meet people."); }
                    Tell(NewsKind.Guest, $"{s.Name2} is back, arm in arm with the enemy from the other day. They have started a bowling club.");
                    ChangeStars(0.02);
                    return "";
                }
                EndIncident(IncidentKind.Lawyer);
                bool won = pick == 1 && UpgradeLevel(UpgradeKind.Cameras) > 0 || pick > 0 && s.Truth < 0.22;
                if (won) return pick == 1 ? "The lawyer looks at the tape, then at the client, then for the exit." : "The lawyer doubles down on eleven and asks where one can hang a coat.";
                if (pick > 0) s.Amount = Math.Round(s.Amount * (pick == 1 ? 2 : 1.5m));
                Spend(EntryKind.FinesAndTrouble, s.Amount);
                return pick == 0 ? "Paid. The bandage comes off at the door." : $"It does not work. {Money(s.Amount)}, and a receipt in Latin.";
        }
    }

    private string StaffRomance(Story s, int pick)
    {
        StaffMember a = FindStaff(s.StaffId)!, b = FindStaff(s.StaffId2)!;
        switch (s.Step)
        {
            case 0 when pick < 0:
                Show(IncidentKind.Lovers, IncidentPlace.Bar, 60, $"{s.Name} and {s.Name2}", staff: [s.StaffId, s.StaffId2]);
                return Card(s, "The long break", $"{s.Name} and {s.Name2} take every break together and come back smiling. The coffee machine has not been used in days.",
                    O("Give them the same shift", "Two happy people. Everybody else will want it too."),
                    O("Different shifts, please", "Work gets done. So do long faces."),
                    O("You have seen nothing", "Love finds its own way, up or down."));
            case 0:
                Cheer(a, pick == 1 ? -14 : 12);
                Cheer(b, pick == 1 ? -14 : 12);
                if (pick == 0) foreach (var m in _s.Staff) if (m != a && m != b) Cheer(m, -2);
                s.Amount = Fit(130);
                if (pick != 1) Days(s, s.Truth < (pick == 0 ? 0.75 : 0.5) ? 1 : 3, 3);
                return pick switch { 0 => "The new plan hangs on the wall. Somebody has drawn a heart on it.", 1 => "They wave to each other at the change of shift.", _ => "You study the ceiling. It is a good ceiling." };
            case 1 when pick < 0:
                return Card(s, "A question for the boss", $"{s.Name} and {s.Name2} want to marry, here, tomorrow evening. The guests are invited if they keep the music down.",
                    O($"Pay for the cake ({Money(s.Amount)})", "The town loves a wedding, and so does your staff."),
                    O("Yes, but they pay for it", "Cheaper, and still a good evening."),
                    O("This is a casino, not a church", "No fuss, and two people who will remember it."));
            case 1:
                if (pick == 2) { Cheer(a, -20); Cheer(b, -20); return "They marry at the bus station. The photos are lovely."; }
                if (pick == 0) { Spend(EntryKind.Comps, s.Amount); CheerAll(6); }
                s.Choice = pick;
                Days(s, 2, 1);
                return "You have until tomorrow to find a tie.";
            case 2 when pick < 0:
                Show(IncidentKind.Wedding, IncidentPlace.Bar, 120, $"The wedding of {s.Name} and {s.Name2}", staff: [s.StaffId, s.StaffId2]);
                if (s.Truth > 0.2)
                {
                    MoodOfAll(MoodReason.Fun, 6);
                    Cheer(a, 25);
                    Cheer(b, 25);
                    Town(1.12, 2);
                    Tell(NewsKind.Staff, $"{s.Name} and {s.Name2} say yes. The bouquet is caught by a man who only wanted change for the slots.");
                    return "";
                }
                return Card(s, "Cold feet", $"The cake is here, the guests are here, {s.Name} is here. {s.Name2} is not.",
                    O("Go and look yourself", "You know every corner of this house. They usually hide where it is warm."),
                    O("Cut the cake anyway", "Good cake, thin comfort."),
                    O("Send everybody back to work", "Practical. Somebody has to be."));
            case 2:
                if (pick == 0)
                {
                    Cheer(a, 25);
                    Cheer(b, 25);
                    MoodOfAll(MoodReason.Fun, 4);
                    return $"{s.Name2} sits behind the laundry and practises the word \"yes\". Ten minutes later it is said.";
                }
                Cheer(a, pick == 1 ? -5 : -20);
                Cheer(b, -10);
                if (pick == 1) MoodOfAll(MoodReason.Fun, 2);
                return pick == 1 ? "Three layers of comfort. They agree to have dinner first and see." : "The flowers go on the craps table.";
            default:
                Cheer(a, -12);
                Cheer(b, -12);
                Tell(NewsKind.Staff, $"It is over between {s.Name} and {s.Name2}. One gets the breaks before midnight, the other the ones after.");
                return "";
        }
    }

    private string StaffFeud(Story s, int pick)
    {
        StaffMember a = FindStaff(s.StaffId)!, b = FindStaff(s.StaffId2)!;
        switch (s.Step)
        {
            case 0 when pick < 0:
                Show(IncidentKind.Quarrel, IncidentPlace.Bar, 60, $"{s.Name} and {s.Name2} do not speak", staff: [s.StaffId, s.StaffId2]);
                return Card(s, "Salt", $"{s.Name} says {s.Name2} put salt in the staff sugar. {s.Name2} says it improved the coffee.",
                    O("One hand of cards, loser makes the coffee", "It is settled tonight. The loser sulks a little."),
                    O("Both into your office", "One time in two they shake hands and mean it."),
                    O("Stay out of it", "It will not stay at salt."));
            case 0:
                if (pick == 0) { Cheer(s.Truth < 0.5 ? a : b, 12); Cheer(s.Truth < 0.5 ? b : a, -6); return $"{(s.Truth < 0.5 ? s.Name : s.Name2)} wins with a pair of threes and takes two sugars."; }
                if (pick == 1 && s.Truth < 0.5) { Cheer(a, 8); Cheer(b, 8); return "It was about a borrowed umbrella all along. It is given back."; }
                Cheer(a, -8);
                Cheer(b, -8);
                Days(s, 1, 2);
                return pick == 1 ? "They shake hands the way one squeezes a lemon." : "The sugar bowl now has a lock.";
            case 1 when pick < 0:
                return Card(s, "What time is it?", "Somebody has set every clock in the house one hour ahead. The guests are looking for their coats, and your two enemies look at the floor.",
                    O("Free drinks until the clocks are right ($60)", "Nobody leaves over an hour that does not exist."),
                    O("Hand both a ladder and a watch", "They fix it together, one clock at a time. Some guests will be gone by then."),
                    O("Leave the clocks alone", "Some guests go home early. Tomorrow is another day, or already today."));
            default:
                if (pick == 0) { Spend(EntryKind.Comps, 60); MoodOfAll(MoodReason.Service, 4); return "Never was an hour so popular."; }
                int gone = 0;
                for (int i = _s.Guests.Count - 1; i >= 0 && gone < 3; i--) if (_s.Guests[i].State == GuestState.Watching || _rng.Chance(0.1)) { Home(_s.Guests[i], "So late already?"); gone++; }
                if (pick == 1) { Cheer(a, 14); Cheer(b, 14); return "On the ninth clock somebody laughs. The sugar is just sugar again."; }
                Cheer(a, -6);
                Cheer(b, -6);
                return "For one evening your casino is the most modern in the country.";
        }
    }

    private string LuckyDealer(Story s, int pick)
    {
        var m = FindStaff(s.StaffId)!;
        bool guilty = s.Truth < 0.45;
        switch (s.Step)
        {
            case 0 when pick < 0:
                return Card(s, "A lucky table", $"The guests at {At(s.PlotId)} are ahead tonight, and {s.Name} deals there. It may be luck, or it may be {s.Name}.",
                    O($"Watch the table from above ({Money(s.Amount)})", "By tomorrow you will know."),
                    O("Have a friendly word", "If it is luck, you hurt a good dealer. If not, it stops."),
                    O("Luck is luck", "Most of the time that is the truth."));
            case 0:
                if (pick == 0) { Spend(EntryKind.FinesAndTrouble, s.Amount); Days(s, 1, 1); return "Two eyes in the ceiling, one notebook, a lot of coffee."; }
                if (pick == 1) { Cheer(m, guilty ? -5 : -18); return guilty ? $"{s.Name} goes white, then nods. The table is suddenly quite normal." : $"{s.Name} says nothing. Never late, never a mistake, and now this."; }
                if (guilty) Days(s, 2, 3);
                return "You buy yourself a drink and think about luck.";
            case 1 when pick < 0:
                return guilty
                    ? Card(s, "The notebook", $"Every hour {s.Name} pays one chip too many, always to the same friend. It is not greed, it is rent.",
                        O("Forgive it, once", "You keep a dealer who will never forget this. The family calls it soft.", -1),
                        O("Out, and the money back", "Clean and by the book. The others will hear of it."),
                        O("Tell the Boss's people", "They will have a talk. You will need a new dealer.", 3, 1))
                    : Card(s, "The notebook", $"One night of notes, and {s.Name} did not make a single mistake. There is only a drawing of you, asleep.",
                        O("Say sorry and pay a bonus ($50)", "Honest people like honest bosses."),
                        O("Frame the drawing", "It is quite good. The staff will laugh, with you or not."),
                        O("Say nothing", "Nobody needs to know. Somebody always does."));
            case 1:
                if (!guilty)
                {
                    if (pick == 0) { Spend(EntryKind.Wages, 50); Cheer(m, 20); return $"{s.Name} buys a round for the ceiling."; }
                    if (pick == 1) { CheerAll(4); return "It hangs next to the time clock. You do look peaceful."; }
                    Cheer(m, -8);
                    return "By evening the whole house knows.";
                }
                if (pick == 0) { Cheer(m, 30); m.Skill = Math.Min(5, m.Skill + 1); return $"{s.Name} deals like a surgeon from this day on."; }
                RemoveStaff(m);
                decimal back = Fit(140);
                Earn(back);
                if (pick == 1) { CheerAll(-3); return $"{Money(back)} comes back in an envelope, with a letter you do not read twice."; }
                CheerAll(-6);
                return $"{s.Name} has moved to the seaside, says a postcard in very neat handwriting. {Money(back)} lies next to it.";
            default:
                decimal lost = Fit(200);
                Spend(EntryKind.FinesAndTrouble, lost);
                RemoveStaff(m);
                Tell(NewsKind.Trouble, $"{s.Name} does not come to work, and neither does {Money(lost)} from the chip tray. Luck was not luck.");
                return "";
        }
    }

    private string StolenPainting(Story s, int pick)
    {
        switch (s.Step)
        {
            case 0 when pick < 0:
                Show(IncidentKind.EmptyWall, IncidentPlace.Bar, 3 * Catalog.DayMinutes, "A pale square where the clown was", lasting: true);
                return Card(s, "The clown is gone", "Somebody has stolen the big painting of the crying clown next to the bar. Three guests have already said how nice the wall looks.",
                    O("Ask around, quietly", "The street knows everything. It may cost a little later.", 1),
                    O("Call the police", "They take it seriously, and look at everything else while they are here.", 0, 1),
                    O("Enjoy the wall", "You never liked that clown."));
            case 0:
                if (pick == 2) { MoodOfAll(MoodReason.Comfort, 2); if (s.Truth < 0.6) Days(s, 2, 4); return "It really is a nice wall."; }
                Days(s, 1, 2);
                return pick == 0 ? "You mention it to a barber. By evening everybody knows." : "An officer draws the clown from your description. It is worse than the original.";
            case 1 when pick < 0:
                return Card(s, "Used clown, one owner", $"A voice on the phone offers you a crying clown, slightly used, for {Money(s.Amount)}. In the background somebody sneezes.",
                    O($"Pay the {Money(s.Amount)}", "You get it back. With clowns one never knows what is behind them."),
                    O("Send somebody who knows that sneeze", HasOnDuty(StaffRole.Guard) ? "Your guard has a good ear. Two times in three it works." : "Without a guard it is a shot in the dark: one time in three.", 1, 1),
                    O("Say you never owned a clown", "Then it is their clown now."));
            case 1:
                EndIncident(IncidentKind.EmptyWall);
                if (pick == 0) Spend(EntryKind.FinesAndTrouble, s.Amount);
                if (pick == 2) return "A long silence. \"But he looks so sad here\", says the voice.";
                if (pick == 1 && !_rng.Chance(HasOnDuty(StaffRole.Guard) ? 0.67 : 0.33)) return "Wrong sneeze. Somewhere an innocent man is very confused.";
                Days(s, 3, 1);
                return "The clown is back on the wall, and still crying.";
            case 2:
                Tell(NewsKind.Info, "The clown is back on its nail this morning, with a note: \"We could not sleep.\"");
                EndIncident(IncidentKind.EmptyWall);
                CheerAll(3);
                return "";
            default:
                bool old = s.Truth < 0.55;
                if (pick < 0)
                {
                    s.Amount = Fit(old ? 420 : 60);
                    return Card(s, "Behind the clown", old ? $"The frame came back loose, and there is a second picture under the clown, much older. A dealer in art offers {Money(s.Amount)} and speaks very softly."
                            : "The frame came back loose, and there is a second picture under the clown. It is another clown.",
                        old ? O("Sell it", $"{Money(s.Amount)} in cash, and a new clown for the wall.") : O("Hang up both", "Twice the sadness. The bar will feel it, some people like that."),
                        old ? O("Give it to the town museum", "Your name on a small brass plate. People notice such things.") : O("Sell the second one to the Golden Goose", $"Dolly Drake pays {Money(s.Amount)}. She thinks it is art.", 1),
                        O("Close the frame again", "Some things are not your business."));
                }
                if (pick == 2) return "The clown looks a little relieved.";
                if (pick == 1 && old) { ChangeStars(0.05); Town(1.06, 2); return "The mayor says a few words, all of them wrong."; }
                if (pick == 0 && !old) { MoodOfAll(MoodReason.Fun, 1.5); return "Guests start to bet on which one cries first."; }
                Earn(s.Amount);
                return $"{Money(s.Amount)}, and everybody thinks the other one was a fool.";
        }
    }

    private string HealthCheck(Story s, int pick)
    {
        bool bad = _s.Dirt > 40;
        switch (s.Step)
        {
            case 0 when pick < 0:
                Show(IncidentKind.Inspector, IncidentPlace.Bar, 60, "Mr. Pell from the health office");
                return Card(s, "Tweezers", "Mr. Pell from the health office stands at your bar and lifts a slice of lemon with tweezers. He has not blinked yet.",
                    O("Show him everything", bad ? "Your floor sticks to the shoes. This will cost something." : "The house is clean. He may even smile."),
                    O("Offer him a warm seat and a cold drink", "Two inspectors in three can be friendly. The third writes that down too.", 1, 2),
                    O("Close the bar for an hour", "Nothing to see, nothing to drink. The guests grumble."));
            case 0:
                EndIncident(IncidentKind.Inspector);
                if (pick == 2) { foreach (var g in _s.Guests) g.Thirst = Math.Min(100, g.Thirst + 15); MoodOfAll(MoodReason.Drinks, -2); return "He measures the closed door. It is a very straight door."; }
                bool fine = pick == 0 ? bad : s.Truth > 0.67;
                if (fine)
                {
                    if (pick == 1) s.Amount = Math.Round(s.Amount * 1.5m);
                    Spend(EntryKind.FinesAndTrouble, s.Amount);
                    ChangeStars(-0.03);
                    return $"He writes for a long time. {Money(s.Amount)}, and the lemon has to go.";
                }
                if (pick == 0) ChangeStars(0.04);
                Days(s, 1, 2);
                return pick == 0 ? "He puts the lemon back exactly where it was. From him this is a hug." : "He has one small glass and tells you about spoons.";
            case 1 when pick < 0:
                if (Visit("Mr. P.", 1961, Archetype.Tourist, "I am not here.") is { } pell) s.GuestId = pell.Id;
                return Card(s, "A flowered shirt", "Mr. Pell is back, in a flowered shirt, with his savings in a sock. He would like it very much if you had never seen him.",
                    O("Seen whom?", "A small kindness to a man with a stamp.", 1, -1),
                    O("Put his photo on the wall", "Good for the house. Not good for Mr. Pell.", 0, 1),
                    O("Send him home before he loses the sock", "He may even thank you, in writing."));
            default:
                var him = FindGuest(s.GuestId);
                if (pick == 0) { if (him is not null) Feel(him, MoodReason.Service, 25); return "He winks. It looks as if he had never tried it before."; }
                if (pick == 1) { Home(him, "My career!"); Town(1.05, 2); return "\"Even the health office plays here\", says the caption."; }
                Home(him, "You are a good person. A strict one.");
                ChangeStars(0.02);
                return "A week later there is a certificate in the post, and a sock.";
        }
    }

    private string FilmStar(Story s, int pick)
    {
        switch (s.Step)
        {
            case 0 when pick < 0:
                Show(IncidentKind.FilmStar, IncidentPlace.Door, 240, $"{s.Name}, the film star", guests: [s.GuestId]);
                return Card(s, "Dark glasses", $"{s.Name}, the film star, has just walked in and does not want to be seen. Everybody is busy not looking.",
                    O("A quiet corner and no questions", "Stars remember who left them alone."),
                    O("Call the newspaper", "Full house for two days. The star will not send a card."),
                    O("Treat them like anybody else", "Some love that, some have never been so insulted."));
            case 0:
            {
                var star = FindGuest(s.GuestId)!;
                if (pick == 1) { Home(star, "Who told them?"); Town(1.18, 2); if (s.Truth < 0.5) { s.Amount = Fit(160); Days(s, 1, 2); } return "Forty cameras, one hat in front of a face, a car that is already moving."; }
                bool happy = pick == 0 || s.Truth < 0.5;
                Feel(star, MoodReason.Service, happy ? 20 : -25);
                if (happy) { ChangeStars(0.02); Days(s, 2, 2); }
                return pick == 0 ? "The dark glasses come off for a moment. They have ordinary eyes." : happy ? "\"Minimum is ten\", says the dealer. The star is delighted." : "\"Do you know who I am?\" - \"Seat three?\"";
            }
            case 1 when pick < 0:
                return Card(s, "Behind the palm", $"Since the story about {s.Name} there is a photographer in every potted plant. One of them asks for a drink.",
                    O($"Water the plants, thoroughly ({Money(20)})", "Wet cameras are quiet cameras."),
                    O("Let them stay and pay for the pot", $"{Money(s.Amount)} a night for the best palm. Some guests feel watched, rightly."),
                    O("Ignore the palms", "They get bored in the end. So do the guests."));
            case 1:
                if (pick == 0) { Spend(EntryKind.Upkeep, 20); MoodOfAll(MoodReason.Fun, 3); return "The palms leave, dripping, with what dignity they have."; }
                MoodOfAll(MoodReason.Trouble, pick == 1 ? -2 : -1);
                if (pick == 1) Earn(s.Amount);
                return pick == 1 ? "The fern by the entrance is fully booked until Sunday." : "A palm sneezes. Nobody says a word.";
            default:
                Town(1.12, 3);
                Tell(NewsKind.Guest, $"{s.Name} says on television: \"There is one house where they leave you in peace.\" Now everybody wants to be left in peace here.");
                return "";
        }
    }

    private string FilmShoot(Story s, int pick)
    {
        switch (s.Step)
        {
            case 0 when pick < 0:
                return Card(s, "Silence, please", $"A film crew wants to shoot a casino robbery at {At(s.PlotId)} tonight. The robbers are actors, the sandwiches are real.",
                    O($"Yes, for {Money(s.Amount)}", "That game is closed for two hours, and the rest of the room stares."),
                    O("Yes, if you get a line in it", "Half the fee and a place in film history. It is a small line."),
                    O("No cameras in this house", "The family will be pleased. The director will cry.", 1));
            case 0:
                if (pick == 2) return "The director takes the sandwiches along.";
                Earn(pick == 0 ? s.Amount : Math.Round(s.Amount / 2));
                StopGame(s.PlotId!, "Film shoot", 120);
                Show(IncidentKind.FilmCrew, IncidentPlace.Plot, 180, "\"The Last Chip\", scene 14", s.PlotId);
                MoodOfAll(MoodReason.Fun, 3);
                s.Choice = pick;
                Soon(s, 1, 80);
                return pick == 0 ? "Somebody shouts \"action\" at your cleaner." : "Your line is: \"Hey!\" After nineteen tries it is perfect.";
            case 1 when pick < 0:
                s.Amount = Fit(260);
                return Card(s, "Take four", $"In the fourth take the robbers take a bag from the cage and run out of the front door. The director says there is no fourth take in the script.",
                    O("After them!", HasOnDuty(StaffRole.Guard) ? "Your guard is already running. Three times in four that is enough." : "Nobody here is paid to run. One time in three you are fast enough."),
                    O("Applaud, very loudly", "Half of all thieves cannot resist and come back to bow."),
                    O("Ask to see the script", "It takes a while. They have a good start."));
            case 1:
            {
                EndIncident(IncidentKind.FilmCrew);
                if (pick == 0 && _rng.Chance(HasOnDuty(StaffRole.Guard) ? 0.75 : 0.33) || pick == 1 && s.Truth < 0.5)
                {
                    Days(s, 2, 6);
                    return pick == 0 ? "Caught at the bus stop. One of them asks whether it was at least believable." : "They come back, bow, and find the door locked.";
                }
                Spend(EntryKind.FinesAndTrouble, s.Amount);
                Days(s, 2, 6);
                return $"{Money(s.Amount)} is gone. It was the best acting of the evening.";
            }
            default:
                Town(1.12, 3);
                Tell(NewsKind.Info, s.Choice == 1 ? "\"The Last Chip\" is in the cinemas. A critic writes that the man who says \"Hey!\" steals the film."
                    : "\"The Last Chip\" is in the cinemas, and people come to see the carpet from scene 14.");
                return "";
        }
    }

    private string TourBus(Story s, int pick)
    {
        switch (s.Step)
        {
            case 0 when pick < 0:
                Show(IncidentKind.TourBus, IncidentPlace.Outside, 240, "A tour bus with steam under the hood");
                return Card(s, "Steam", $"A tour bus has broken down in front of the house, with {s.Number} retirees and a guitar inside. The driver asks if you have chairs.",
                    O($"Everybody in, first drink free ({Money(s.Amount)})", "Slow players, good mood, long memories."),
                    O("Everybody in", "They will look at the prices, but they will sit."),
                    O("Lend them your technician", "The bus drives off. The guitar with it."));
            case 0:
                if (pick == 2) { EndIncident(IncidentKind.TourBus); ChangeStars(0.01); return "It was a loose hose. They sing you a verse to say thanks."; }
                if (pick == 0) Spend(EntryKind.Comps, s.Amount);
                for (int i = 0; i < s.Number; i++)
                {
                    NewPerson(s);
                    if (Visit(s.Name, s.Look, Archetype.Retiree, "Is this the museum?") is { } g) { g.Thirst = pick == 0 ? 5 : g.Thirst; if (pick == 0) Feel(g, MoodReason.Service, 12); }
                }
                Soon(s, 1, 200);
                return pick == 0 ? "They toast to the engine." : "One of them asks where the paintings are.";
            case 1 when pick < 0:
                s.Number = _rng.Next(78, 93);
                EndIncident(IncidentKind.TourBus);
                if (Visit(s.Name, s.Look, Archetype.Retiree, "Has the bus gone? Good.") is { } left) s.GuestId = left.Id;
                return Card(s, "One too few", $"The bus has left, but {s.Name}, {s.Number}, has not, and holds on to a slot machine with both hands. The driver has not noticed.",
                    O("A bed for the night and breakfast ($60)", "Not in the plan, but in the spirit."),
                    O("Phone the bus back", "Correct, and very unpopular with one person."),
                    O("Let the machine decide", "As long as there are coins, there is hope."));
            case 1:
            {
                var g = FindGuest(s.GuestId);
                if (pick == 0) { Spend(EntryKind.Comps, 60); if (g is not null) Feel(g, MoodReason.Service, 25); Days(s, 2, 3); return $"{s.Name} wants the eggs soft and the machine kept warm."; }
                if (pick == 1) { Home(g, "I was winning, you know."); return "The bus comes back with its lights off, like a parent."; }
                if (s.Truth < 0.5) Days(s, 2, 3);
                return "The machine has not decided yet.";
            }
            default:
                for (int i = 0; i < 8; i++) { if (i > 0) NewPerson(s); Visit(s.Name, s.Look, Archetype.Retiree, "They told us about the soft eggs."); }
                ChangeStars(0.02);
                Tell(NewsKind.Guest, "The bus club is back, on purpose this time. They have cancelled the museum.");
                return "";
        }
    }

    private string PressRumour(Story s, int pick)
    {
        switch (s.Step)
        {
            case 0 when pick < 0:
                Show(IncidentKind.Reporter, IncidentPlace.Door, 60, "Fay Winter of the Evening Lantern");
                return Card(s, "The man in the basement", "Fay Winter writes in the Evening Lantern that a man in your basement moves the reels by hand. You have no basement.",
                    O("Invite her to look for the basement", "Honest, and free. She is very thorough."),
                    O($"Sell tickets for the basement ({Money(s.Amount)} for signs)", "People love a secret. Some want to see it, though."),
                    O("Write an angry letter", "It will feel good and help nobody."));
            case 0:
                if (pick == 0) { Soon(s, 1, 150); return "She knocks on every wall. One of them knocks back."; }
                if (pick == 1)
                {
                    Spend(EntryKind.Marketing, s.Amount);
                    Town(1.12, 2);
                    MoodOfAll(MoodReason.Fun, 2);
                    Days(s, 1, 2);
                    return "The queue leads to a broom cupboard. People come out quite moved.";
                }
                Town(s.Truth < 0.5 ? 0.92 : 1.03, 1);
                return "She prints it, with your spelling.";
            case 1 when pick < 0:
                s.Amount = Fit(80);
                bool key = _s.Marks.Contains("key");
                return Card(s, "There is a basement", "Behind the broom cupboard Fay Winter has found a stair, a chair, an old hat and a locked safe. The coffee on the table is still warm.",
                    O(key ? "Try the old key" : $"Call a locksmith ({Money(s.Amount)})", key ? "You were given a key once that fits nothing. Until now." : "What is in it? In this house that is a fair question."),
                    O("Hand it to the Boss, unopened", "The family likes people who do not look.", 3),
                    O("Close the door again and offer her a drink", "She likes a drink. She likes a story more.", 0, 1));
            case 1:
            {
                if (pick == 1) return "Two men carry it out and thank you for not asking. You did not ask.";
                if (pick == 2) { ChangeStars(s.Truth < 0.5 ? 0.03 : -0.03); return s.Truth < 0.5 ? "She writes about the coffee. It gets four stars." : "The headline is \"What is down there?\" It is a fair question."; }
                if (!_s.Marks.Remove("key")) Spend(EntryKind.Repairs, s.Amount);
                if (s.Truth < 0.5) { decimal found = Fit(330); Earn(found); return $"{Money(found)} in old notes, and a list of names with one line through it. You burn the list."; }
                if (s.Truth < 0.8) { CheerAll(4); return "A sandwich from 1961, wrapped with great care. It is the best-kept secret in town."; }
                Days(s, 2, 1);
                return "It is empty, except for a slip of paper: \"Back tomorrow\".";
            }
            default:
                Join(Names.Staff(_rng), _rng.Next(1, int.MaxValue), StaffRole.Cleaner, 4);
                Tell(NewsKind.Staff, $"{_s.Staff[^1].Name} comes up the basement stair, hangs up an old hat and starts to sweep. \"I have been on the payroll since 1961\", says {_s.Staff[^1].Name}. It is true.");
                return "";
        }
    }

    private string RivalBet(Story s, int pick)
    {
        switch (s.Step)
        {
            case 0 when pick < 0:
                return Card(s, "Dolly Drake calls", $"Dolly Drake of the Golden Goose bets {Money(s.Amount)} that you will not get {s.Number} guests tomorrow. Last time you had {LastReport!.Visitors}.",
                    O("Take the bet", "You know your house. Flyers and an extra game are allowed.", 1),
                    O("Take it, double", "Twice the money, twice the feathers.", 2),
                    O("You do not bet", "\"Said the casino owner\", says Dolly Drake."));
            case 0:
                if (pick == 2) return "She clucks and hangs up.";
                if (pick == 1) s.Amount *= 2;
                s.Choice = _s.Day + 1;
                Days(s, 1, 2);
                return $"{Money(s.Amount)} on {s.Number} guests, tomorrow until closing. She has already chosen a frame for the cheque.";
            case 1 when pick < 0:
            {
                int came = 0;
                foreach (var r in _s.Reports) if (r.Day == s.Choice) came = r.Visitors;
                bool won = came >= s.Number;
                (s.Choice, s.Number) = (won ? 1 : 0, came);
                return won
                    ? Card(s, "A wheelbarrow", $"You had {came} guests, and Dolly Drake pays: {Money(s.Amount)}, in coins, in a wheelbarrow, through your front door. She waits for a receipt.",
                        O("Count every coin in front of her", "It takes an hour, and everybody watches.", 2),
                        O("Give her a drink and a chair", "One day you will need a rival with manners."),
                        O("Thank you, goodbye", "Money is money."))
                    : Card(s, "The hat", $"Only {came} guests came, and Dolly Drake wants her {Money(s.Amount)}. Or you wear a hat shaped like a goose until closing.",
                        O("Wear the hat", "Free, and warm. The family will hear of it.", -2),
                        O($"Pay the {Money(s.Amount)}", "Expensive, but your head stays yours."),
                        O("Wear it, and enjoy it", "Half the room laughs with you, the other half films.", -2));
            }
            default:
                if (s.Choice == 1)
                {
                    Earn(s.Amount);
                    if (pick == 0) { MoodOfAll(MoodReason.Fun, 3); return "One coin is missing. She finds it in her shoe."; }
                    if (pick == 1) { _s.RivalDays = 0; ChangeStars(0.02); return "She stays until two and tips better than your whales."; }
                    return "The wheelbarrow stays. It is yours too, she says.";
                }
                if (pick == 1) { Spend(EntryKind.FinesAndTrouble, s.Amount); return "She counts it, twice, humming."; }
                if (pick == 0) { MoodOfAll(MoodReason.Fun, 2); return "It has eyes that move. Children love it, but there are no children here."; }
                MoodOfAll(MoodReason.Fun, 4);
                Town(1.05, 2);
                return "By midnight three guests have asked where one can buy it.";
        }
    }
}