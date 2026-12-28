using Casino.Core;

namespace Casino.Mob;

public sealed partial class FamilyGame
{
    // ---- What to do about somebody ----

    /// <summary>What a measure costs and what one can expect, for the buttons.</summary>
    public static (string Name, string Hint) Of(Measure m) => m switch
    {
        Measure.Drinks => ("Send drinks", "$40. Slows down clever people. Everybody else is pleased."),
        Measure.ChangeDealer => ("Change the dealer", "Free. Tells you whether it was the guest or the dealer."),
        Measure.ShuffleEarly => ("Shuffle early", "$60 in lost hands. Spoils counting. Nobody has to say anything."),
        Measure.LowerLimit => ("Lower the limit", "The table gets a smaller sign, and a slightly worse mood."),
        Measure.Comp => ("Treat as an honoured guest", "$150. Honest people talk about it for weeks. The others order the lobster."),
        Measure.Trap => ("Set a trap", "$200. Marked chips and a patient person. Proof within the hour, if there is something to prove."),
        Measure.Bar => ("Show the door", "The face goes into the black book. If you are wrong, the whole town will hear."),
        Measure.BackRoom => ("Ask to the back room", "Money back, respect up, and the law hears a door. If you are wrong: flowers, a lot of them."),
        Measure.Police => ("Call the police", "Clean, and good for your name with the law. The family thinks that one does not ring there."),
        Measure.Recruit => ("Offer a job", "The best scouts used to be somebody else's problem."),
        _ => ("A drive", "Mr. Sunday nods. Everybody else in the house stops humming for a week. There is no way back from it."),
    };

    /// <summary>Does something about a visitor. Being right matters more than being quick: get evidence first.</summary>
    public Reply Do(int player, int visitor, Measure m)
    {
        if (Closed() is { } no) return no;
        if (!_s.Open) return Reply.No("The house is closed. So is the matter, for tonight.");
        if (Find(visitor) is not { Here: true } v) return Reply.No("Not in the house.");
        if (m == Measure.Drive && _s.Light) return Reply.No("Not in this house.");
        double evidence = Evidence(visitor);
        bool guilty = v.Guilty;
        decimal cost = m switch { Measure.Drinks => 40, Measure.ShuffleEarly => 60, Measure.Comp => 150, Measure.Trap => 200, _ => 0 };
        if (cost > _house.Cash) return Reply.No("Not today.");
        if (cost > 0) _house.Book(-cost, Of(m).Name);
        switch (m)
        {
            case Measure.Drinks:
                v.Slowed = Math.Max(0.3, v.Slowed - 0.3);
                if (v.Kind is VisitorKind.Counter or VisitorKind.Crew && _rng.Chance(0.4)) { v.Clues.Add(new Clue { Day = _s.Day, Minute = _s.Minute, By = "A waitress", Text = "The plant beside this table is drunk.", Weight = 14 }); return Reply.Yes("The drink is accepted, admired, and an hour later the plant leans to the left."); }
                return Reply.Yes("\"For me?\" Somebody drinks it. You cannot tell much from that. People drink.");
            case Measure.ChangeDealer:
                if (v.Kind == VisitorKind.BentDealer) { v.Stopped = true; v.Clues.Add(new Clue { Day = _s.Day, Minute = _s.Minute, By = "The pit", Text = "New dealer, and the luck is over, as if somebody had pulled the plug.", Weight = 30 }); return Reply.Yes("The new dealer smiles. The guest does not smile back. That is new."); }
                return Reply.Yes("A new pair of hands. The luck stays as it was.");
            case Measure.ShuffleEarly:
                if (v.Kind is VisitorKind.Counter or VisitorKind.Crew) { v.Slowed = Math.Max(0, v.Slowed - 0.6); if (v.Slowed < 0.2 && _rng.Chance(0.6)) { v.Leaves = Math.Min(v.Leaves, _s.Minute + 20); return Reply.Yes("A fresh shoe. Then another one. Somebody looks at the clock that we do not have."); } }
                return Reply.Yes("The dealer shuffles. It sounds like rain on a small roof.");
            case Measure.LowerLimit:
                v.Limited = true; _house.LimitTable(v.PlotId, 0.25); _house.MoveMood(v.PlotId, -4);
                return Reply.Yes("A smaller sign. Everybody at the table reads it, and everybody thinks that it is about somebody else.");
            case Measure.Comp:
                if (!guilty) { _house.MoveStars(0.04); v.Clues.Add(new Clue { Day = _s.Day, Minute = _s.Minute, By = "The host", Text = "Cried a little. Rang somebody up to tell them about the lobster.", Weight = -10 }); return Reply.Yes("\"Nobody has ever...\" You have a friend for life, and next week that friend brings eleven more."); }
                v.Clues.Add(new Clue { Day = _s.Day, Minute = _s.Minute, By = "The host", Text = "Took the best table without surprise. Sat with the back to the wall.", Weight = 10 });
                return Reply.Yes("Orders the lobster, and looks where the doors are.");
            case Measure.Trap: v.Trapped = true; return Finish(v, evidence);
            case Measure.Bar:
                if (!guilty) return Wrong(v, 0.08, 1, "\"But I only ever won once,\" says {0}, and stands on the step for a while. Somebody from the Post stands there, too.");
                _s.Caught++;
                Throw(v); v.BackOn = _s.Day + _rng.Next(2, 7);
                AddRespect(1);
                if (evidence < 40) _house.MoveStars(-0.03);
                return Reply.Yes($"{v.Name} goes, politely, as a professional. \"Until next time,\" that means, in another nose. It was a {Visitor.KindName(v.Kind)}. {Picture(v)}");
            case Measure.BackRoom:
                if (!guilty) { AddLaw(6); if (!_s.SeenCards.Contains("flowers")) _s.SeenCards.Add("flowers"); return Wrong(v, 0.15, 4, "{0} sells curtains. {0} has always sold curtains. There is a photo of the shop. Mr. Pym apologises for eleven minutes without repeating himself."); }
                _s.Caught++;
                decimal back = Math.Round(Math.Max(0, v.Total) * 0.7m);
                if (back > 0) _house.Book(back, "Found again");
                Throw(v); v.BackOn = _rng.Chance(0.25) ? _s.Day + _rng.Next(5, 12) : 0;
                AddRespect(1.5); AddLaw(3);
                foreach (var p in _s.People) if (p.Nerve < 30) p.Loyalty = Math.Max(0, p.Loyalty - 3);
                if (v.Kind == VisitorKind.BentDealer) Tell(Icon.Talk, "A dealer has handed in the apron. It was folded very neatly.");
                return Reply.Yes($"Forty minutes, two coffees. It was a {Visitor.KindName(v.Kind)}. {(back > 0 ? $"{Tools.Money(back)} come back on a small tray." : "There was nothing left to give back.")} {Picture(v)}");
            case Measure.Police:
                AddRespect(-4);
                if (!guilty) { AddLaw(3); return Wrong(v, 0.10, 2, "The police talk to {0} for ten minutes, and then to you for an hour."); }
                _s.Caught++;
                Throw(v); v.BackOn = 0;
                AddLaw(evidence >= 55 ? -7 : 3);
                return Reply.Yes(evidence >= 55 ? "They come in by the front door, take their hats off, and say thank you. It feels strange, for everybody." : "\"And the proof?\" asks the inspector. You show him a feeling. He writes down the feeling.");
            case Measure.Recruit:
                if (!guilty) return Reply.No($"\"A job? Here?\" {v.Name} laughs so much that the table laughs along. An honest person, by the look of it. Or a very good one.");
                if (v.Kind == VisitorKind.Spy || !_rng.Chance(0.2 + _s.Respect / 200 + (v.Proven ? 0.15 : 0))) { if (v.Kind != VisitorKind.Spy) v.Leaves = Math.Min(v.Leaves, _s.Minute + 10); return Reply.No("\"I think that you confuse me with somebody.\" The chips go into the pocket, a little too calmly."); }
                Throw(v);
                var s = NewSoldier(SoldierRole.Scout);
                s.Name = v.Name; s.Skill = 5; s.Look = v.Look; s.Loyalty = 40; s.Greed = 70;
                _s.People.Add(s); _s.Caught++;
                return Reply.Yes($"\"What do you pay?\" That is a yes. {v.Name} sits on the other side of the glass now and sees everything. Really everything. Keep that in mind.");
            default:
                Throw(v); v.BackOn = 0;
                AllLoyalty(-6);
                foreach (var p in _s.People) if (p.Nerve < 35) p.Loyalty = Math.Max(0, p.Loyalty - 12);
                if (!guilty) { AddLaw(35); AddRespect(-10); _house.MoveStars(-0.3); _s.Wronged++; Later("journalist", 1); return Reply.No($"Otis comes back at six and does not take off his coat. \"There was a photo of a shop,\" he says. \"Curtains.\" He does not bake for two weeks."); }
                AddLaw(22); AddRespect(8); _s.Caught++;
                return Reply.Yes("The car comes back at six. Otis has sand on his shoes, and he has turned the whales off. Nobody asks. That is how you can tell that everybody knows.");
        }
    }

    private Reply Finish(Visitor v, double evidence)
    {
        if (v.Guilty && v.Kind is VisitorKind.PastPoster or VisitorKind.ChipForger or VisitorKind.BentDealer && _rng.Chance(0.55)) { AddProof(v, "The trap", "It closed at ten past. Very quietly. The hand was still in it, so to speak."); return Reply.Yes("The trap has closed."); }
        return Reply.Yes("The trap is set. It looks exactly like a table.");
    }

    private Reply Wrong(Visitor v, double stars, int loyalty, string text)
    {
        _s.Wronged++;
        Throw(v); v.BackOn = 0;
        _house.MoveStars(-stars); _house.MoveMood("", -3);
        AllLoyalty(-loyalty); AddRespect(-2);
        return Reply.No(text.Replace("{0}", v.Name));
    }

    /// <summary>The other houses pay for a face that they do not know yet.</summary>
    private string Picture(Visitor v)
    {
        var pay = Reward(v);
        _house.Book(pay, "Pictures sold");
        return $"The other houses in town pay {Tools.Money(pay)} for the picture.";
    }

    /// <summary>Out of the house, and into the black book.</summary>
    private void Throw(Visitor v)
    {
        if (_s.Eye.File(v.Person.DossierId) is { } d) { d.Barred = true; d.Caught++; d.Memory = Math.Max(d.Memory, 45); foreach (var k in d.Sketches) k.Quality = Owns(Gear.FaceFiles) ? 0.85 : 0.4; }
        if (v.Guilty) _s.Soft = Math.Max(0, _s.Soft - 1);
        v.Gone = true;
        Leave(v);
    }

    /// <summary>Respect and law that come from outside, for instance from the owner mode's own cards (their points are about -3 to 3).</summary>
    public void FromHouse(double respect, double law) { if (_s.Ending == FamilyEnding.None) { AddRespect(respect); AddLaw(law); } }

    // ---- Cards ----

    private void Show(string id)
    {
        _s.SeenCards.Add(id);
        _s.Card = new CardState { Id = id, Price = Price };
        Enter("open");
    }

    private void Later(string id, int days) { _s.Waiting.Add(id); _s.WaitingDay.Add(_s.Day + days); }

    private void NextWaiting()
    {
        if (_s.Card is not null) return;
        for (int i = 0; i < _s.Waiting.Count; i++)
            if (_s.WaitingDay[i] <= _s.Day) { string id = _s.Waiting[i]; _s.Waiting.RemoveAt(i); _s.WaitingDay.RemoveAt(i); Show(id); return; }
    }

    private void DrawCard()
    {
        var can = new List<string>();
        foreach (var (id, from, flag) in FamilyTexts.Deck) if (_s.Day >= from && !_s.SeenCards.Contains(id) && !_s.Waiting.Contains(id) && (flag.Length == 0 || _s.Flags.Contains(flag))) can.Add(id);
        if (can.Count > 0) Show(_rng.Pick(can));
    }

    private void Enter(string node)
    {
        var c = _s.Card!;
        var n = FamilyTexts.Cards[c.Id].Nodes[node];
        c.NodeId = node;
        c.Text = _rng.Pick(n.Texts);
        Apply(n.Effects);
        c.Over = n.Choices.Count == 0;
        if (c.Over) Tell(Icon.Note, c.Text);
    }

    public IReadOnlyList<TalkOption> CardOptions
    {
        get
        {
            var list = new List<TalkOption>();
            if (_s.Card is not { Over: false } c) return list;
            var choices = FamilyTexts.Cards[c.Id].Nodes[c.NodeId].Choices;
            for (int i = 0; i < choices.Count; i++)
            {
                decimal cost = 0;
                foreach (var fx in choices[i].Effects) if (fx.Verb == "cash" && fx.Value < 0) cost = -Sum(fx);
                if (cost > Math.Max(0, _house.Cash)) continue;
                string hint = choices[i].Chance >= 100 ? "" : CardChance(choices[i]) > 0.6 ? "may work" : "could go either way";
                if (cost > 0) hint = Tools.Money(cost) + (hint.Length > 0 ? ", " + hint : "");
                list.Add(new TalkOption(i, choices[i].Tone, choices[i].Text, hint));
            }
            return list;
        }
    }

    /// <summary>The sum on a card as this house pays it: a new small house pays little.</summary>
    private decimal Sum(Fx fx) => Math.Sign(fx.Value) * Tools.Say(Math.Max(20, Math.Abs(fx.Value) * _s.Card!.Price));

    private double CardChance(TalkChoice c) => c.Chance >= 100 ? 1 : Tools.Clamp((c.Chance + (_s.Respect - 50) * 0.2 + 4 * Best(SoldierRole.Fixer)) / 100, 0.05, 0.95);

    public Reply AnswerCard(int player, int option)
    {
        if (_s.Card is not { Over: false } c) return Reply.No("Nobody is asking.");
        bool open = false;
        foreach (var o in CardOptions) if (o.Index == option) open = true;
        if (!open) return Reply.No("That is not on the table.");
        var choice = FamilyTexts.Cards[c.Id].Nodes[c.NodeId].Choices[option];
        bool works = _rng.Chance(CardChance(choice));
        // Money is always spent; good wishes only come true when it works.
        foreach (var fx in choice.Effects) if (works || fx.Verb == "cash") Apply(fx);
        Enter(works ? choice.Next : choice.Fail);
        return Reply.Yes(_s.Card!.Text);
    }

    public void CloseCard(int player) { if (_s.Card is { Over: true }) _s.Card = null; }

    private void Apply(List<Fx> effects) { foreach (var fx in effects) Apply(fx); }

    private void Apply(Fx fx)
    {
        switch (fx.Verb)
        {
            case "cash": _house.Book(Sum(fx), "Family matters"); break;
            case "hidden": _s.Drawer += (decimal)fx.Value; break;
            case "respect": AddRespect(fx.Value); break;
            case "law": AddLaw(fx.Value); break;
            case "rival": AddRival(fx.Value); break;
            case "stars": _house.MoveStars(fx.Value); break;
            case "loyalty": AllLoyalty(fx.Value); break;
            case "anger": _s.Anger += fx.Value; break;
            case "flag":
                _s.Flags.Add(fx.Word);
                if (fx.Word == "ratout") _s.People.RemoveAll(p => p.Rat == 1);
                break;
            case "later":
                break;
            case "person":
                var s = NewSoldier((SoldierRole)Enum.Parse(typeof(SoldierRole), fx.Word));
                if (s.Role == SoldierRole.Nephew) { s.Name = "Desmond"; s.Skill = 1; s.Loyalty = 75; s.Rat = 0; }
                _s.People.Add(s);
                break;
        }
        if (fx.Verb.StartsWith("later:", StringComparison.Ordinal)) Later(fx.Verb.Substring(6), (int)fx.Value);
    }

    // ---- Morning after ----

    /// <summary>Closes the night: wages, ventures, police, the Marina, the vault, and every seventh day the envelope.</summary>
    public Reply CloseNight()
    {
        if (!_s.Open) return Reply.No("It is closed.");
        foreach (var v in new List<Visitor>(_s.Visitors)) Leave(v);
        _s.Open = false;
        decimal wages = 0, upkeep = 0, ventures = 0;
        foreach (var p in _s.People) wages += _s.Day <= 7 ? Math.Round(p.Wage / 2) : p.Wage; // in the first week Mr. Sunday pays half
        for (int i = 0; i < _s.Gear.Length; i++) if (_s.Gear[i]) upkeep += Of((Gear)i).Upkeep;
        for (int i = 0; i < _s.Ventures.Length; i++)
        {
            if (!_s.Ventures[i]) continue;
            var d = Of((Venture)i);
            if (d.Income > 0 && _s.Tidy) continue;
            ventures += Math.Round(d.Income * (decimal)_rng.Range(0.7, 1.3));
            AddLaw(d.Law); AddRival(d.Rival);
        }
        _house.Book(-wages, "Friends of the house"); _house.Book(-upkeep, "Security"); if (ventures != 0) _house.Book(ventures, "Other business");
        AddLaw(-1.1 - 0.25 * Best(SoldierRole.Fixer));
        AddRival(-0.4);
        AddRespect((45 - _s.Respect) * 0.05);
        StaffRoom();
        Vault();
        Marina();
        Police();
        if (_s.Day % 7 == 0 && _s.Ending == FamilyEnding.None) Sunday();
        _s.Eye.NextEvening();
        _s.Tidy = false;
        _s.Day++; _s.Minute = 0;
        if (_s.Ending != FamilyEnding.None) return Reply.No(_s.EndText);
        NewCandidates();
        NextWaiting();
        if (_s.Card is null && _rng.Chance(0.45)) DrawCard();
        return Reply.Yes($"Wages {Tools.Money(wages)}, security {Tools.Money(upkeep)}{(ventures != 0 ? $", other business {Tools.Money(ventures)}" : "")}.");
    }

    private void StaffRoom()
    {
        for (int i = _s.People.Count - 1; i >= 0; i--)
        {
            var p = _s.People[i];
            p.Loyalty = Tools.Clamp(p.Loyalty + (55 - p.Greed) * 0.012 + (_s.Respect - 45) * 0.01, 0, 100);
            if (p.Rat == 1) AddLaw(1.3);
            if (p.Rat == 2) AddRival(0.6);
            // Somebody unhappy and greedy finds a listener.
            if (p.Rat == 0 && p.Loyalty < 25 && _rng.Chance(0.05)) p.Rat = _rng.Next(1, 3);
            if (p.Loyalty < 12 && _rng.Chance(0.25)) { _s.People.RemoveAt(i); Tell(Icon.Door, $"{p.Name} has not come. The locker is empty, except for a hanger, which is yours."); }
        }
    }

    private void Vault()
    {
        if (_s.Heist is null)
        {
            if (_s.Day > 9 && _rng.Chance((0.02 + (_s.Flags.Contains("spied") ? 0.03 : 0) + _s.Rival / 2500) * Scale)) _s.Heist = new HeistPlan { Day = _s.Day + _rng.Next(3, 6), Strength = _rng.Range(0.6, 1.1) };
            return;
        }
        var h = _s.Heist;
        double ears = 0.35 + 0.07 * (Best(SoldierRole.Scout) + Best(SoldierRole.PitBoss)) + (Owns(Gear.MoreCameras) ? 0.1 : 0);
        if (_s.Day < h.Day && _rng.Chance(ears))
        {
            string hint = _rng.Fresh(HeistHints, _s.UsedLines).Replace("{0}", (h.Day - _s.Day).ToString(System.Globalization.CultureInfo.InvariantCulture));
            h.Hints.Add(hint); Tell(Icon.Eye, hint);
        }
        if (_s.Day < h.Day) return;
        double guard = Owns(Gear.TimeLock) ? 0.45 : 0.05;
        foreach (var p in _s.People) if (p.AtVault) guard += 0.12 + 0.08 * p.Skill;
        _s.Heist = null; _s.Flags.Remove("spied");
        if (_rng.Chance(Tools.Clamp(guard / h.Strength, 0.05, 0.96)))
        {
            AddRespect(8); AllLoyalty(4);
            Tell(Icon.Star, "Five people with a drill and a birthday cake find your people sitting in front of the vault. There is a moment when anything could happen. Then somebody cuts the cake.");
        }
        else
        {
            decimal loss = Tools.Say((double)Math.Max(0, _house.Cash) * 0.15 * Scale);
            _house.Book(-loss, "The vault");
            AddRespect(-8);
            Tell(Icon.Fire, $"The vault is open, clean and {Tools.Money(loss)} lighter. On the floor there is a slice of birthday cake on a napkin, for you.", -loss);
        }
        foreach (var p in _s.People) p.AtVault = false;
    }

    private static readonly string[] HeistHints =
    [
        "Somebody has ordered a birthday cake for the count room. Nobody in the count room has a birthday. It is for in {0} days.", "The flower van was here twice today, with the same flowers.",
        "A guest asked how thick our walls are. \"For the acoustics.\"", "In the café opposite, five people have been drawing on one napkin since noon. It has corners.",
        "Somebody has rung to ask when the vault is lonely. \"I mean open.\" \"I mean, hello.\"", "The cellar next door has been rented by a choir. It never sings. It drills.",
    ];

    private void Marina()
    {
        if (_s.Rival < 40 || !_rng.Chance(_s.Rival / 500 * Scale)) return;
        int guards = 0;
        foreach (var p in _s.People) if (p.Role == SoldierRole.Guard) guards++;
        if (_rng.Chance(0.18 * guards)) { Tell(Icon.Fist, "Three people from the Marina wanted to let two hundred frogs into the foyer. Your guards were quicker. The frogs are fine."); AddRival(-6); return; }
        decimal cost = Tools.Say((600 + 25 * _s.Rival) * Price);
        _house.Book(-cost, "The Marina"); _house.MoveMood("", -6);
        Tell(Icon.Fire, _rng.Fresh(new[] { "Two hundred frogs in the foyer. Guests tip them. The cleaning costs {0}.", "Somebody has swapped all the signs. For one hour, the ladies' room was the cashier. {0}.", "All the neon letters are there, in a different order. It now says \"Bucky Lerak\". {0}.", "The Marina has sent forty taxis, all ordered by you. {0}." }, _s.UsedLines).Replace("{0}", Tools.Money(cost)), -cost);
        AddRival(-10);
    }

    private void Police()
    {
        if (_s.RaidDay == 0)
        {
            if (_s.Law > 50 && _rng.Chance((_s.Law - 50) / 130))
            {
                _s.RaidDay = _s.Day + 1;
                _s.RaidKnown = Owns(Gear.QuietLine) || _s.Flags.Contains("agent") || _rng.Chance(0.12 * Best(SoldierRole.Fixer));
                if (_s.RaidKnown) Tell(Icon.Badge, "The telephone rings once, and then not again. They have ordered a van with twenty seats, for tomorrow.");
            }
            return;
        }
        if (_s.Day < _s.RaidDay) return;
        _s.RaidDay = 0; _s.RaidKnown = false;
        double dirt = 0;
        for (int i = 0; i < _s.Ventures.Length; i++) if (_s.Ventures[i] && Of((Venture)i).Law > 0.2) dirt += 1;
        dirt += _s.Drawer > 5000 ? 1.5 : _s.Drawer > 0 ? 0.5 : 0;
        if (_s.Tidy) dirt *= 0.15;
        if (Runs(Venture.Politician)) dirt *= 0.6;
        if (dirt < 0.5)
        {
            _s.Law = Math.Max(0, _s.Law - 30); AddRespect(4);
            Tell(Icon.Badge, "Twenty policemen find a bookcase, forty clean tablecloths and a plate of biscuits. The inspector takes one. He says that he will be back. He says it with his mouth full.");
            return;
        }
        decimal fine = Tools.Say((2500 + 2200 * dirt) * Price);
        _house.Book(-fine, "Fines"); _house.MoveStars(-0.12);
        bool drawer = _s.Drawer > 0;
        _s.Drawer = Math.Round(_s.Drawer * 0.4m);
        for (int i = 0; i < _s.Ventures.Length; i++) if (_s.Ventures[i] && Of((Venture)i).Law > 0.2 && _rng.Chance(0.5)) { _s.Ventures[i] = false; Tell(Icon.Badge, $"{Of((Venture)i).Name}: closed, with a ribbon. The ribbon is quite nice."); }
        Tell(Icon.Badge, $"Twenty policemen, one of them with a crowbar and a real feeling for bookcases. {Tools.Money(fine)}{(drawer ? ", and they found that the drawer sticks" : "")}.", -fine);
        bool worst = _s.Law >= 92 && dirt >= 2, warned = _s.Flags.Contains("lastwarning");
        if (worst && warned) End(FamilyEnding.Prison);
        if (worst && !warned) { _s.Flags.Add("lastwarning"); Tell(Icon.Badge, "The inspector gives you a toothbrush, still in its packet. \"For next time,\" he says. \"We do not lend them.\""); }
        _s.Law = Math.Max(20, _s.Law - 28);
    }

    /// <summary>The seventh day.</summary>
    private void Sunday()
    {
        double part = _s.Asked == 0 ? 1 : (double)(_s.Envelope / _s.Asked);
        // Somebody reads the books. The more was rounded, the longer they read.
        double found = Math.Min(0.75, (double)_s.Skimmed / Math.Max(4000, (double)_s.Asked * 5)) * (Best(SoldierRole.Accountant) > 0 ? 0.55 : 1) * (_s.Flags.Contains("fennsafe") ? 0.7 : 1);
        if (_s.Skimmed > 0 && _rng.Chance(found))
        {
            _s.Anger += 1; AddRespect(-22);
            Tell(Icon.Envelope, $"\"Rounding,\" reads Mr. Sunday out loud. \"{Tools.Money(_s.Skimmed)}. That is a very round sum.\" He leaves the page open on your desk.");
        }
        _s.Skimmed = Math.Round(_s.Skimmed * 0.4m);
        if (part >= 1.25) { AddRespect(7); _s.Anger = Math.Max(0, _s.Anger - 0.5); _s.GoodWeeks++; Tell(Icon.Envelope, _rng.Fresh(ThickLines, _s.UsedLines)); }
        else if (part >= 1) { AddRespect(4); _s.Anger = Math.Max(0, _s.Anger - 0.25); _s.GoodWeeks++; Tell(Icon.Envelope, _rng.Fresh(RightLines, _s.UsedLines)); }
        else if (part >= 0.7) { AddRespect(-7); _s.Anger += 0.35; _s.GoodWeeks = 0; Tell(Icon.Envelope, _rng.Fresh(ThinLines, _s.UsedLines)); }
        else { AddRespect(-18); _s.Anger += _s.Light ? 0.6 : 1; _s.GoodWeeks = 0; Tell(Icon.Envelope, _s.Anger >= 2 ? "He does not open it. He holds it against the light, and then he looks at you for just as long, against the same light. \"Once more,\" says Mr. Sunday. \"I count to three. I have never needed the four.\"" : "Otis comes instead of the telephone call. He sits down, he is sorry, and he breaks a lamp. It was the ugly one. \"The next one will not be,\" he says."); }
        _s.Envelope = 0;
        // 2.5 % of a day's bets, in steps over the first four weeks, and in any case a little more than last time.
        _s.Asked = Tools.Say(Math.Max((double)_s.Asked * (_s.Light ? 1.03 : 1.06), 0.025 * (double)_house.DayBets * Math.Min(1, 0.25 + 0.25 * _s.Day / 7) * Scale));
        if (_s.Anger >= 3) End(_s.Light ? FamilyEnding.Honest : FamilyEnding.SixFeetUnder);
        else if (_house.Cash < -10000) End(_s.Light ? FamilyEnding.Honest : FamilyEnding.SixFeetUnder);
    }

    private static readonly string[] ThickLines = ["The envelope does not fit through the letter box. You hear him laugh, once, like a door.", "\"This is too much,\" says Mr. Sunday. He says it like somebody trying on a coat.", "He weighs it in his hand and asks how your mother is."];
    private static readonly string[] RightLines = ["He counts it. He nods. The nod is about two millimetres.", "\"Correct,\" says Mr. Sunday. From him that is a song.", "No call. No call is good. You sit by the telephone for a while anyway."];
    private static readonly string[] ThinLines = ["\"It is slim,\" says Mr. Sunday. \"Is it ill?\"", "He puts the envelope on the table. It does not make a sound. He lets you hear that.", "Mr. Pym comes back with his tie straight. That is a bad sign. The tie has never been so straight."];

    // ---- Endings ----

    /// <summary>What you could do now to get out, or up. Each one says what it still needs, "" when it is open.</summary>
    public IReadOnlyList<(FamilyEnding Ending, string Name, string Missing)> WaysOut
    {
        get
        {
            var list = new List<(FamilyEnding, string, string)>();
            string Need(bool ok, string text) => ok ? "" : text;
            double loyal = 0;
            foreach (var p in _s.People) loyal += p.Loyalty / Math.Max(1, _s.People.Count);
            list.Add((FamilyEnding.Chair, "Take the chair", _s.Day < 21 ? "Three weeks at least. Nobody follows a tourist." : _s.Respect < 80 ? "Respect 80. They have to stand up when you come in." : loyal < 55 || _s.People.Count < 5 ? "Five people at least, who like you more than they fear him." : ""));
            list.Add((FamilyEnding.Sea, "Retire to the sea", Need(_s.Drawer >= 50000 && _s.Law < 60, "$50,000 in the drawer, and a law that has not learnt your face (below 60).")));
            list.Add((FamilyEnding.Honest, "Go honest", _house.Cash < 80000 ? "$80,000 to buy the house from him. He takes cash. He also takes the lamp." : _s.Law > 15 ? "The law below 15. They have to believe it." : Array.Exists(_s.Ventures, v => v) && (Runs(Venture.BackRoomGame) || Runs(Venture.SecondFloor) || Runs(Venture.Laundry)) ? "No bookcases that open." : ""));
            if (_s.Flags.Contains("desmondthree")) list.Add((FamilyEnding.Desmond, "Ask Desmond", Need(_s.Respect >= 65, "Respect 65. His uncle has to hear it from somebody who counts.")));
            return list;
        }
    }

    public Reply Choose(int player, FamilyEnding ending)
    {
        if (Closed() is { } no) return no;
        foreach (var w in WaysOut)
            if (w.Ending == ending)
            {
                if (w.Missing.Length > 0) return Reply.No(w.Missing);
                if (ending == FamilyEnding.Honest) _house.Book(-80000, "The house");
                End(ending);
                return Reply.Yes(_s.EndText);
            }
        return Reply.No("There is no such door.");
    }

    private void End(FamilyEnding e)
    {
        if (_s.Ending != FamilyEnding.None) return;
        _s.Ending = e; _s.Open = false; _s.Card = null;
        _s.EndText = e switch
        {
            FamilyEnding.Chair => "You go upstairs, all of you. Nobody raises a voice. Mr. Sunday looks at the faces, one after the other, and then at the wooden horse, if there is one, and he stands up. \"My knee,\" he says, \"has been telling me for weeks.\" At the door he turns round. \"It is not a comfortable chair,\" he says. \"I had it made like that.\"",
            FamilyEnding.Sea => "The drawer does not stick any more. It is empty. On the ferry somebody asks what you used to do. \"Rounding,\" you say. In the evenings you play cards with the harbour master, for matches. You lose, now and then, on purpose. It is the most honest thing that you have ever done.",
            FamilyEnding.Honest => "The new sign says exactly the same as the old one. It is the light behind it that is different. In the back room there are now yoga lessons. The chair with the history is a problem, for a while, and then somebody finds that it is just right for changing light bulbs.",
            FamilyEnding.Prison => "It is a small room with a good routine. After two weeks somebody asks whether you could perhaps organise the card evening. After six there is a limit, a dress code, and a gentleman at the door. On Thursdays Mr. Pym comes, with soup. He apologises for the room.",
            FamilyEnding.SixFeetUnder => "Forty minutes, if the bridge is open. You know the way, you have sent others along it. Otis has put in the tape with the whales. \"You were a good boss,\" he says. \"You asked about the bread.\" The town looks like something that somebody dropped. Then the headlights go out, one after the other.",
            _ => "Desmond moves in with a plant, a lamp and his mother's telephone number. He asks everybody what they do. It takes him a week. Nobody had ever asked. By the autumn the house earns more than it ever did, nobody can say how, and the chair has been given a cushion. \"I always thought, the kitchen,\" says Mr. Sunday, on a bench, with an ice cream, which he holds very carefully with both hands.",
        };
        Tell(Icon.Star, _s.EndText);
    }
}
