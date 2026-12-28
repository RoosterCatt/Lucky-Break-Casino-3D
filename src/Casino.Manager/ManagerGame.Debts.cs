namespace Casino.Manager;

// Guests who owe money: who they are, seven ways to deal with them, and what comes of it.
public sealed partial class ManagerGame
{
    private const int DebtorStaysDays = 30;

    /// <summary>Somebody was asked to pay: the file, what the owner did, what the debtor did, and the sentence for it.</summary>
    public event Action<Debtor, DebtAction, DebtResult, string>? DebtorAnswered;
    /// <summary>The owner gives a debt to the family: file and amount. The library on top answers later with SettleDebt.</summary>
    public event Action<Debtor, decimal>? FamilyAsked;
    /// <summary>Set by the app when the family is in the house. Without it the seventh way is closed.</summary>
    public bool FamilyThere { get; set; }

    /// <summary>Everybody who owes money, those in the house first, then the biggest.</summary>
    public IReadOnlyList<DebtRow> Debts
    {
        get
        {
            var rows = new List<DebtRow>();
            foreach (var g in _s.Guests) if (g.File is { } f && g.Debt > 0) rows.Add(new DebtRow(f, g.Name, g.Debt, _s.Day - f.SinceDay, g.Id));
            foreach (var d in _s.Debtors) rows.Add(new DebtRow(d, d.Name, d.Amount, _s.Day - d.SinceDay, 0));
            return rows.OrderByDescending(r => r.InTheHouse).ThenByDescending(r => r.Amount).ToList();
        }
    }

    public DebtRow? FindDebt(int debtorId)
    {
        foreach (var g in _s.Guests) if (g.File is { } f && f.Id == debtorId && g.Debt > 0) return new DebtRow(f, g.Name, g.Debt, _s.Day - f.SinceDay, g.Id);
        foreach (var d in _s.Debtors) if (d.Id == debtorId) return new DebtRow(d, d.Name, d.Amount, _s.Day - d.SinceDay, 0);
        return null;
    }

    private Debtor NewFile(Guest g)
    {
        // The more often you let people off, the more think they can try.
        g.Honesty = Math.Max(0, g.Honesty - 0.05 * _s.EasyName);
        double die = g.Look % 9967 / 9967.0;
        var truth = g.Honesty > 0.7 ? die < 0.5 ? DebtorTruth.BadLuck : die < 0.85 ? DebtorTruth.Forgetful : die < 0.96 ? DebtorTruth.Gambler : DebtorTruth.NeverMeant
            : g.Honesty > 0.4 ? die < 0.3 ? DebtorTruth.BadLuck : die < 0.5 ? DebtorTruth.Forgetful : die < 0.85 ? DebtorTruth.Gambler : DebtorTruth.NeverMeant
            : die < 0.3 ? DebtorTruth.Gambler : DebtorTruth.NeverMeant;
        return new Debtor { Id = _s.NextId++, Name = g.Name, Look = g.Look, Honesty = g.Honesty, SinceDay = _s.Day, Truth = truth, Archetype = g.ShownAs.ToString() };
    }

    private Debtor CloseFile(Guest g)
    {
        var d = g.File ??= NewFile(g);
        (d.Amount, d.Honesty, d.DaysOwed, d.HoldNextWin) = (g.Debt, g.Honesty, 0, false);
        return d;
    }

    /// <summary>How likely a guest pays at the door, as far as the money goes.</summary>
    private double PaysAtTheDoor(Guest g)
    {
        if (!_s.Second || g.File is not { Visits: > 0 } f) return g.Honesty;
        if (f.PlanPart > 0) return 0; // the part of today is paid
        double p = f.Truth switch { DebtorTruth.BadLuck => 0.45, DebtorTruth.Forgetful => 0.85, DebtorTruth.Gambler => 0.35, _ => 0.05 };
        return Math.Clamp(p + f.GoodWill + (f.NoMoreCredit ? 0.12 : 0), 0, 0.95);
    }

    /// <summary>A debtor who stays away sends money now and then.</summary>
    private double PaysByPost(Debtor d) => (d.WithFamily ? 0 : d.Truth switch { DebtorTruth.BadLuck => 0.06, DebtorTruth.Forgetful => 0.14, DebtorTruth.Gambler => 0.03, _ => 0 }) * (1 + 2 * d.GoodWill);

    /// <summary>Somebody who owes money walks in: the clerk writes, with the ways that are open.</summary>
    private void DebtorIsBack(Guest g, Debtor d)
    {
        g.File = d;
        d.Visits++;
        if (d.Look == 0) d.Look = g.Look; // from an old save
        else g.Look = d.Look;
        Tell(NewsKind.Guest, $"{g.Name} is back and still owes you {Money(g.Debt)}.");
        if (d.PlanPart > 0)
        {
            bool keeps = (g.Look + d.Visits * 7919) % 100 < d.Truth switch { DebtorTruth.BadLuck => 85, DebtorTruth.Forgetful => 90, DebtorTruth.Gambler => 55, _ => 15 };
            decimal part = Math.Min(d.PlanPart, Math.Min(g.Purse, g.Debt));
            if (keeps && part > 0)
            {
                PayFrom(g, part);
                d.Last = $"Paid {Money(part)}, as agreed.";
                Write(PhoneApp.Debts, "The clerk", $"{g.Name} pays a part", $"{g.Name} came to me first and paid {Money(part)}. {(g.Debt > 0 ? $"{Money(g.Debt)} is left." : "That was the last part.")}", null, g.Id, d.Id);
                return;
            }
            d.PlanPart = 0;
            d.Last = "Broke the plan.";
        }
        var options = new List<MessageOption>();
        foreach (var c in DebtChoices(d.Id, g)) if (c.Ok) options.Add(new() { Text = c.Text, Hint = c.Hint, Does = "debt", Amount = (int)c.Action });
        options.Add(new() { Text = "Leave it for now", Hint = "Maybe the money comes by itself." });
        string known = d.Heard.Length > 0 ? " " + d.Heard : d.Visits > 1 ? $" That is visit number {d.Visits}." : "";
        Write(PhoneApp.Debts, "The clerk", $"{g.Name} is back", $"{g.Name} owes you {Money(g.Debt)} since day {d.SinceDay} and has just walked in.{(d.Last.Length > 0 ? $" Last time: {d.Last}" : "")}{known}", options, g.Id, d.Id);
    }

    // ---- The seven ways ----

    /// <summary>The seven ways for this debtor, with honest hints. Closed ones say why.</summary>
    public IReadOnlyList<DebtChoice> DebtChoices(int debtorId) => DebtChoices(debtorId, null);

    private IReadOnlyList<DebtChoice> DebtChoices(int debtorId, Guest? guest)
    {
        Debtor? d = guest?.File;
        decimal debt = guest?.Debt ?? 0;
        if (d is null)
        {
            if (FindDebt(debtorId) is not { } row) return [];
            (d, debt, guest) = (row.File, row.Amount, FindGuest(row.GuestId));
        }
        bool here = guest is not null, spoke = d.LastTalkDay == _s.Day;
        string busy = d.WithFamily ? "The family has it now." : spoke ? "One talk a day is enough." : "";
        return
        [
            Of(DebtAction.FriendlyWord, "A friendly word", d.Tried[0] >= 2 ? "They have heard it before. It works less each time." : Known(d,
                "Costs nothing. Forgetful people pay, others promise.", "Will probably pay a little, or cry.", "Will probably just pay.", "Will promise. Promises are cheap.", "Will smile and promise. Do not believe it."), ""),
            Of(DebtAction.Plan, $"A plan: {Money(PartOf(debt))} each visit", d.PlanPart > 0 ? "There is a plan already." : Known(d,
                "Slow, and kind. Most people keep it, some never meant to.", "They will keep it.", "They will keep it.", "They keep it half of the time.", "They will agree, and forget it."), d.PlanPart > 0 ? "There is a plan already." : ""),
            Of(DebtAction.NoMoreCredit, "No more credit, no more drinks", "They feel it, and some pay to have it back. Nobody else minds.", d.NoMoreCredit ? "That is so already." : ""),
            new(DebtAction.LetGo, $"Let it go ({Money(debt)})", "The money is lost. People speak well of you. Too often, and others try it too.", !d.WithFamily, d.WithFamily ? "The family has it now." : ""),
            Of(DebtAction.HoldNextWin, "Hold back the next win", "Works only if they win tonight. They will not like it.", !here ? "They are not in the house." : d.HoldNextWin ? "That is so already." : ""),
            Of(DebtAction.Security, "Send somebody from security", Known(d,
                "Often brings money at once. It costs your good name, and may bring the police.", "They have little. You get a part, and tears.", "Brings the money, and loses a good guest.",
                "Brings what they have. They may not come back.", "They have the money. This may work, or they run, or call the police."), !here ? "They are not in the house." : !HasOnDuty(StaffRole.Guard) ? "You need a guard on duty." : ""),
            Of(DebtAction.Family, "Ask the family", "They know how to talk to people. Nobody can say what it costs in the end.", !FamilyThere ? "You do not know such people." : ""),
        ];

        DebtChoice Of(DebtAction a, string text, string hint, string closed) { if (closed.Length == 0) closed = busy; return new(a, text, hint, closed.Length == 0, closed); }
    }

    private static string Known(Debtor d, string unknown, string badLuck, string forgetful, string gambler, string never) => d.Heard.Length == 0 ? unknown
        : d.Guess switch { DebtorTruth.BadLuck => badLuck, DebtorTruth.Forgetful => forgetful, DebtorTruth.Gambler => gambler, _ => never };

    private static decimal PartOf(decimal debt) => Math.Min(debt, Math.Max(20, Math.Ceiling(debt / 4 / 10) * 10));

    public decimal AskAroundPrice => 40;

    /// <summary>Buys a few drinks for people who may know something. What they say is right about five times in six.</summary>
    public CommandResult AskAround(int debtorId, string? who = null) => Act(who, () =>
    {
        if (FindDebt(debtorId) is not { File: var d } row) return No("Nobody owes you under this name.");
        if (d.Heard.Length > 0) return No(d.Heard);
        if (!Pay(EntryKind.Comps, AskAroundPrice)) return TooPoor(AskAroundPrice);
        d.Guess = _rng.Chance(0.84) ? d.Truth : (DebtorTruth)_rng.Next(0, 4);
        d.Heard = _rng.Pick(d.Guess switch
        {
            DebtorTruth.BadLuck => new[] { "People say: lost the job this spring.", "People say: a sick child, and a lot of doctors.", "People say: honest, but the shop is closed." },
            DebtorTruth.Forgetful => ["People say: has money, forgets everything.", "People say: pays, if somebody asks.", "People say: never read a bill in life." ],
            DebtorTruth.Gambler => ["People say: plays in three other houses too.", "People say: always one win away from paying.", "People say: borrows here to pay there."],
            _ => ["People say: did the same in the next town.", "People say: new car, old debts.", "People say: laughs about you at the bar."],
        });
        return Yes($"{row.Name}. {d.Heard}");
    });

    /// <summary>One of the seven ways. In the house it happens face to face, else by phone.</summary>
    public CommandResult DealWithDebtor(int debtorId, DebtAction action, string? who = null) => Act(who, () =>
    {
        if (FindDebt(debtorId) is not { } row) return No("Nobody owes you under this name.");
        var choice = DebtChoices(debtorId)[(int)action];
        if (!choice.Ok) return No(choice.Why);
        var d = row.File;
        var g = FindGuest(row.GuestId);
        if (g is { State: GuestState.Leaving or GuestState.ThrownOut } && action is not (DebtAction.LetGo or DebtAction.Family)) return No("Already on the way out.");
        double again = Math.Pow(0.6, d.Tried[(int)action]);
        d.Tried[(int)action]++;
        d.LastTalkDay = _s.Day;
        var (result, paid) = action switch
        {
            DebtAction.FriendlyWord => FriendlyWord(d, g, row.Amount, again),
            DebtAction.Plan => MakePlan(d, row.Amount),
            DebtAction.NoMoreCredit => StopCredit(d, g),
            DebtAction.LetGo => LetGo(d, g, row.Amount),
            DebtAction.HoldNextWin => (DebtResult.Agreed, 0m),
            DebtAction.Security => SendSecurity(d, g!, row.Amount, again),
            _ => GiveToFamily(d, row.Amount),
        };
        if (action == DebtAction.HoldNextWin) { d.HoldNextWin = true; if (g is not null) Feel(g, MoodReason.Credit, -8); }
        string text = Sentence(d, row.Name, action, result, paid);
        d.Last = text;
        if (g is not null) { g.Thought = Saying(result); GuestChanged?.Invoke(g); }
        Tell(NewsKind.Money, text);
        DebtorAnswered?.Invoke(d, action, result, text);
        // A message about it needs no second answer.
        foreach (var m in _s.Messages) if (m.DebtorId == d.Id && m.Open) m.Reply = text;
        RefreshNumbers();
        return Yes(text);
    });

    /// <summary>How much this person can really pay now: from the purse in the house, else from home.</summary>
    private static decimal Means(Debtor d, Guest? g, decimal debt)
    {
        decimal share = d.Truth switch { DebtorTruth.BadLuck => 0.3m, DebtorTruth.Gambler => 0.45m, _ => 1m };
        decimal most = g is null ? debt * share : Math.Min(debt * share, g.Purse * 0.8m);
        return most >= debt ? debt : Math.Floor(most / 5) * 5;
    }

    private (DebtResult, decimal) FriendlyWord(Debtor d, Guest? g, decimal debt, double again)
    {
        double pays = d.Truth switch { DebtorTruth.BadLuck => 0.35, DebtorTruth.Forgetful => 0.8, DebtorTruth.Gambler => 0.25, _ => 0.06 } * again * (g is null ? 0.8 : 1);
        decimal can = Means(d, g, debt);
        if (can > 0 && _rng.Chance(pays)) return (Take(d, g, can), can);
        d.GoodWill = Math.Min(0.3, d.GoodWill + (d.Truth == DebtorTruth.NeverMeant ? 0 : 0.08));
        double r = _rng.NextDouble();
        return (d.Truth switch
        {
            DebtorTruth.BadLuck => r < 0.45 ? DebtResult.Cries : DebtResult.Promises,
            DebtorTruth.Forgetful => DebtResult.Promises,
            DebtorTruth.Gambler => r < 0.7 ? DebtResult.Promises : DebtResult.Angry,
            _ => r < 0.7 ? DebtResult.Lies : DebtResult.Angry,
        }, 0);
    }

    private (DebtResult, decimal) MakePlan(Debtor d, decimal debt)
    {
        double agrees = d.Truth switch { DebtorTruth.BadLuck => 0.95, DebtorTruth.Forgetful => 0.9, DebtorTruth.Gambler => 0.8, _ => 0.6 };
        if (!_rng.Chance(agrees)) return (d.Truth == DebtorTruth.NeverMeant ? DebtResult.Lies : DebtResult.Angry, 0);
        d.PlanPart = PartOf(debt);
        d.GoodWill = Math.Min(0.3, d.GoodWill + 0.05);
        return (DebtResult.Agreed, 0);
    }

    private (DebtResult, decimal) StopCredit(Debtor d, Guest? g)
    {
        d.NoMoreCredit = true;
        if (g is not null) Feel(g, MoodReason.Credit, -10);
        return (_rng.Chance(d.Truth is DebtorTruth.Gambler or DebtorTruth.NeverMeant ? 0.5 : 0.2) ? DebtResult.Angry : DebtResult.Agreed, 0);
    }

    private (DebtResult, decimal) LetGo(Debtor d, Guest? g, decimal debt)
    {
        ChangeStars(0.005 + 0.004 * Math.Min(5, (double)debt / 100));
        _s.EasyName += 0.4 + 0.1 * Math.Min(6, (double)debt / 100);
        if (g is not null) { Feel(g, MoodReason.Credit, 25); g.AskedCredit = true; }
        Close(d, g);
        return (DebtResult.Thanks, 0);
    }

    private (DebtResult, decimal) SendSecurity(Debtor d, Guest g, decimal debt, double again)
    {
        ChangeStars(-0.015);
        _s.Law += 1;
        foreach (var o in _s.Guests) if (o != g) Feel(o, MoodReason.Trouble, -1);
        Feel(g, MoodReason.Trouble, -25);
        double r = _rng.NextDouble(), police = 0.05 + 0.05 * d.Tried[(int)DebtAction.Security] + (d.Truth == DebtorTruth.NeverMeant ? 0.05 : 0);
        if (r < police)
        {
            decimal fine = Math.Round((200 + debt / 4) / 10) * 10;
            _s.Finance.Book(EntryKind.FinesAndTrouble, -fine);
            _s.Law += 2;
            ChangeStars(-0.02);
            return (DebtResult.Police, -fine);
        }
        double pays = d.Truth switch { DebtorTruth.BadLuck => 0.6, DebtorTruth.Forgetful => 0.92, DebtorTruth.Gambler => 0.65, _ => 0.6 } * again;
        decimal can = Means(d, g, debt);
        if (can > 0 && _rng.Chance(pays))
        {
            var paid = Take(d, g, can);
            if (_rng.Chance(0.4)) ThrowOut(g, "I will not come back."); else Leave(g, "I need some air.");
            return (paid, can);
        }
        if (d.Truth == DebtorTruth.BadLuck) return (DebtResult.Cries, 0);
        if (!_rng.Chance(0.5)) return (d.Truth == DebtorTruth.NeverMeant ? DebtResult.Lies : DebtResult.Angry, 0);
        Close(d, g);
        ThrowOut(g, "You will never see me again.");
        return (DebtResult.Leaves, 0);
    }

    private (DebtResult, decimal) GiveToFamily(Debtor d, decimal debt)
    {
        d.WithFamily = true;
        FamilyAsked?.Invoke(d, debt);
        return (DebtResult.Agreed, 0);
    }

    /// <summary>The answer of the library on top: how much came back, and whether the matter is closed. The text goes into the news.</summary>
    public CommandResult SettleDebt(int debtorId, decimal paid, bool closed, string text = "")
    {
        if (FindDebt(debtorId) is not { } row) return No("Nobody owes you under this name.");
        paid = Math.Clamp(paid, 0, row.Amount);
        var g = FindGuest(row.GuestId);
        if (paid > 0)
        {
            _s.Finance.Book(EntryKind.MarkerRepaid, paid);
            row.File.PaidBack += paid;
            if (g is not null) g.Debt -= paid; else row.File.Amount -= paid;
        }
        row.File.WithFamily = false;
        if (closed || row.Amount - paid <= 0) Close(row.File, g);
        if (text.Length > 0) { row.File.Last = text; Tell(NewsKind.Money, text); }
        RefreshNumbers();
        return Yes(text);
    }

    private void Close(Debtor d, Guest? g)
    {
        if (g is not null) { g.Debt = 0; g.File = null; }
        _s.Debtors.Remove(d);
    }

    private DebtResult Take(Debtor d, Guest? g, decimal amount)
    {
        if (g is not null) return PayFrom(g, amount) ? DebtResult.Paid : DebtResult.PaidPart;
        _s.Finance.Book(EntryKind.MarkerRepaid, amount);
        d.PaidBack += amount;
        d.Amount -= amount;
        if (d.Amount > 0) return DebtResult.PaidPart;
        _s.Debtors.Remove(d);
        return DebtResult.Paid;
    }

    /// <summary>A guest in the house pays from the purse. True when that was all.</summary>
    private bool PayFrom(Guest g, decimal amount)
    {
        g.Purse -= amount;
        g.Debt -= amount;
        if (g.File is { } f) f.PaidBack += amount;
        _s.Finance.Book(EntryKind.MarkerRepaid, amount);
        if (g.Debt > 0) return false;
        g.File = null;
        return true;
    }

    /// <summary>The next win goes to the house, up to the debt.</summary>
    private void HoldTheWin(Guest g, decimal net)
    {
        decimal amount = Math.Min(net, Math.Min(g.Debt, g.Purse));
        if (amount <= 0) return;
        var f = g.File!;
        f.HoldNextWin = false;
        bool all = PayFrom(g, amount);
        Feel(g, MoodReason.Credit, -12);
        g.Thought = "That was my win!";
        f.Last = $"{g.Name} won, and {Money(amount)} went to you.{(all ? " The debt is paid." : "")}";
        Tell(NewsKind.Money, f.Last);
        DebtorAnswered?.Invoke(f, DebtAction.HoldNextWin, all ? DebtResult.Paid : DebtResult.PaidPart, f.Last);
    }

    // ---- The black list ----

    /// <summary>People who are not let in any more, oldest first.</summary>
    public IReadOnlyList<BlackListed> BlackList => _s.BlackList;

    /// <summary>The guest has to go and does not come back; what they owe comes by post or not at all. Crooks hear of it and stay away.
    /// Doing this to people who did nothing costs a little of your good name.</summary>
    public CommandResult PutOnBlackList(int guestId, string? who = null) => Act(who, () =>
    {
        if (FindGuest(guestId) is not { } g) return No("This guest is not here any more.");
        if (_s.BlackList.Exists(b => b.Look == g.Look && b.Name == g.Name)) return No("That is so already.");
        bool crook = g.Archetype is Archetype.Cheat or Archetype.CardCounter;
        _s.BlackList.Add(new BlackListed { Id = _s.NextId++, Name = g.Name, Look = g.Look, Day = _s.Day, Owes = g.Debt, By = _by, DebtorId = g.File?.Id ?? 0, Crook = crook });
        if (_s.BlackList.Count > 100) _s.BlackList.RemoveAt(0);
        if (g.State is not (GuestState.Leaving or GuestState.ThrownOut)) ThrowOut(g, "You will miss me!");
        bool reason = crook || g.Debt > 0 || g.Drinks >= 4;
        if (!reason) { ChangeStars(-0.01); MoodOfAll(MoodReason.Trouble, -1); }
        RefreshNumbers();
        return Yes($"{g.Name} is on the black list.{(reason ? "" : " People ask what for.")}");
    });

    public CommandResult TakeOffBlackList(int id, string? who = null) => Act(who, () =>
    {
        if (_s.BlackList.Find(b => b.Id == id) is not { } b) return No("Nobody on the list has this name.");
        _s.BlackList.Remove(b);
        return Yes($"{b.Name} may come in again.");
    });

    private List<Debtor> MayComeBack() => _s.BlackList.Count == 0 ? _s.Debtors : _s.Debtors.FindAll(d => !_s.BlackList.Exists(b => b.DebtorId == d.Id));

    /// <summary>Every crook on the list makes the others think twice, down to 40 %.</summary>
    private double WordOfTheBlackList { get { int n = 0; foreach (var b in _s.BlackList) if (b.Crook) n++; return Math.Max(0.4, Math.Pow(0.88, n)); } }

    // ---- Words ----

    private string Sentence(Debtor d, string name, DebtAction action, DebtResult result, decimal paid)
    {
        string money = Money(Math.Abs(paid));
        string[] lines = (action, result) switch
        {
            (_, DebtResult.Paid) => [$"{name} counts out {money}. All paid.", $"{name} goes red and pays all of it: {money}.", $"\"Of course, I am sorry.\" {name} pays {money}."],
            (_, DebtResult.PaidPart) => [$"{name} empties the pockets: {money}. More another day.", $"{name} gives you {money} and looks at the floor.", $"{money} now, says {name}, the rest later."],
            (_, DebtResult.Promises) => [$"{name} promises to pay next time.", $"\"On Friday, for sure\", says {name}.", $"{name} shakes your hand and promises it.", $"{name} writes the sum on a hand. \"Soon.\""],
            (_, DebtResult.Lies) => [$"{name} promises to pay next time, with a very wide smile.", $"\"The bank made a mistake\", says {name}. \"Tomorrow!\"", $"{name} says the money is on its way.", $"\"On Friday, for sure\", says {name}."],
            (_, DebtResult.Cries) => [$"{name} starts to cry. There is nothing in the purse.", $"{name} cannot speak for a while. Then: \"I do not have it.\"", $"{name} shows you a photo of the family and weeps."],
            (_, DebtResult.Angry) => [$"{name} gets loud. Heads turn.", $"\"Is that how you treat a guest?\" shouts {name}.", $"{name} bangs on the counter and says no."],
            (_, DebtResult.Leaves) => [$"{name} runs, and will not come back. The money is gone.", $"{name} was faster than your guard. That was the last visit."],
            (_, DebtResult.Police) => [$"{name} calls the police. A fine of {money}.", $"Two officers want to know why {name} has a torn sleeve. {money}."],
            (DebtAction.Plan, _) => [$"{name} agrees: {Money(d.PlanPart)} on every visit.", $"A handshake. {name} pays {Money(d.PlanPart)} each time."],
            (DebtAction.NoMoreCredit, _) => [$"{name} nods. No more credit, no more drinks.", $"The bar knows, the cashier knows. {name} knows too."],
            (DebtAction.HoldNextWin, _) => [$"The next win of {name} goes to you first.", $"The dealers have the name: {name}."],
            (DebtAction.LetGo, _) => [$"{name} cannot believe it, and tells everybody.", $"\"I will never forget this\", says {name}.", $"{name} hugs you in the middle of the floor."],
            _ => [$"\"We will talk to {name}.\"", $"Somebody writes down a name: {name}."],
        };
        int i = _rng.Next(0, lines.Length);
        return OneDot(lines[i] == d.Last ? lines[(i + 1) % lines.Length] : lines[i]);
    }

    private static string Saying(DebtResult r) => r switch
    {
        DebtResult.Paid => "Now we are even.", DebtResult.PaidPart => "That is all I have today.", DebtResult.Promises or DebtResult.Lies => "Next time, I promise.",
        DebtResult.Cries => "Please, give me time.", DebtResult.Angry => "Leave me alone!", DebtResult.Leaves => "I am out of here.", DebtResult.Police => "I have called the police!",
        DebtResult.Thanks => "What a kind house!", _ => "All right, all right.",
    };
}
