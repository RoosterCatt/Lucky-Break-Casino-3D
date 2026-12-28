namespace Casino.Mob;

public sealed partial class GuestGame
{
    /// <summary>Within this distance, in metres, a pursuer has you.</summary>
    public const double ArmLength = 1.3;

    private void StartHunt(MobPlayer p)
    {
        if (HuntFor(p.Number) is not null) return;
        var h = new Hunt { Player = p.Number, LastX = p.Person.X, LastZ = p.Person.Z };
        for (int i = 0; i < 2; i++)
        {
            int guard = Nearest(p, EyeKind.Guard);
            if (guard == 0) break;
            h.Pursuers.Add(guard);
            Aim(guard, GoalKind.Approach, p);
        }
        _s.Hunts.Add(h);
        p.InviteMinutes = 0;
        Order(OrderKind.Approach, p.Number, h.Pursuers.Count > 0 ? h.Pursuers[0] : 0, _rng.Fresh(Lines.Hunted, _s.UsedLines));
        Guard("main_door", 25, p.Number, true);
        TeamFalls(p, 2);
        StoryFact(p, "hunted", 1);
    }

    private void StepHunt(Hunt h, double dt)
    {
        var p = Player(h.Player);
        double was = h.Minutes;
        h.Minutes += dt;
        if (p.Talk is not null || p.Gone) return;
        // The net closes door by door, so waiting is not a plan.
        if (was < 1.5 && h.Minutes >= 1.5) Guard("side_door", 20, p.Number, false);
        if (was < 3 && h.Minutes >= 3) Guard("kitchen", 20, p.Number, false);
        if (was < 5 && h.Minutes >= 5) Guard("flowers", 15, p.Number, false);

        double seen = p.Place == Place.Floor && !p.Person.Hidden ? Sight.Together(_s.Eyes, p.Person.X, p.Person.Z, p.Person.Light, p.Person.Crowd, out _) : 0;
        // A new face walks past them.
        bool wanted = (_s.Eye.File(p.Person.DossierId)?.Danger ?? 0) >= HouseEye.Borders[(int)Stage.Pressed];
        if (seen >= HouseEye.SeenEnough && wanted)
        {
            h.UnseenMinutes = 0;
            h.LastX = p.Person.X; h.LastZ = p.Person.Z;
            if (h.Phase == HuntPhase.Searching) { h.Phase = HuntPhase.Approaching; foreach (int id in h.Pursuers) Aim(id, GoalKind.Approach, p); Order(OrderKind.Approach, p.Number, First(h), "There. They have seen you."); }
            foreach (int id in h.Pursuers)
                foreach (var o in _s.Eyes)
                {
                    if (o.Id != id) continue;
                    o.Goal.X = h.LastX; o.Goal.Z = h.LastZ;
                    if (Tools.Distance(o.X, o.Z, h.LastX, h.LastZ) <= ArmLength) { Catch(p); return; }
                }
            return;
        }
        h.UnseenMinutes += dt;
        if (h.Phase == HuntPhase.Approaching && h.UnseenMinutes >= 0.6)
        {
            h.Phase = HuntPhase.Searching;
            foreach (int id in h.Pursuers) Aim(id, GoalKind.Search, p);
            // One of them always thinks of the washroom.
            if (h.Pursuers.Count > 1) foreach (var o in _s.Eyes) if (o.Id == h.Pursuers[1]) o.Goal.Place = Place.Washroom;
            Order(OrderKind.Search, p.Number, First(h), _rng.Fresh(Lines.Searching, _s.UsedLines));
        }
        // Hiding in the washroom without changing works for a while. Not for ever.
        if (p.Place is Place.Washroom or Place.Kitchen && wanted && h.UnseenMinutes > 2 && _rng.Chance(dt * 0.22)) { Catch(p); return; }
        if (h.UnseenMinutes >= 3.5) { p.Escapes++; EndHunt(p.Number, _rng.Fresh(Lines.Lost, _s.UsedLines)); StoryFact(p, "escaped", 1); }
    }

    private static int First(Hunt h) => h.Pursuers.Count > 0 ? h.Pursuers[0] : 0;

    private void EndHunt(int player, string? text)
    {
        for (int i = _s.Hunts.Count - 1; i >= 0; i--)
        {
            var h = _s.Hunts[i];
            if (h.Player != player) continue;
            foreach (var o in _s.Eyes) if (h.Pursuers.Contains(o.Id) || o.Goal.Player == player) o.Goal = new Goal();
            _s.Hunts.RemoveAt(i);
            if (text is null) continue;
            if (_s.Eye.File(Player(player).Person.DossierId) is { } d && d.Stage >= Stage.Pressed) { _s.Eye.Adjust(d, 74 - d.Danger, "They have lost you, not forgotten you."); HouseEye.Settle(d, 25); Player(player).Answered = d.Stage; Report(); }
            Order(OrderKind.StandDown, player, 0, text);
        }
    }

    // ---- Ways out ----

    /// <summary>What an exit needs and is missing, "" when it can be tried.</summary>
    public string ExitProblem(int player, string exitId)
    {
        var p = Player(player);
        var e = Exits.Find(exitId);
        if (e is null) return "There is no such way.";
        if (p.Talk is not null || p.Place is not (Place.Floor or Place.Washroom or Place.Kitchen)) return "Not from here.";
        if (e.Needs.Length == 0) return "";
        foreach (string need in e.Needs.Split(',')) if (Meets(p, need)) return "";
        return e.Id switch
        {
            "crowd" or "conga" => "There are not enough people here.",
            "lights" => "You need somebody who knows the fuse box, or a tool box and a straight face.",
            "distraction" => "Somebody has to make the noise. Bring one, or pay a waiter $100.",
            "driver" => "You do not know anybody with a car. Yet.",
            _ => "That costs " + Tools.Money(Cost(e)) + ".",
        };
    }

    private static decimal Cost(ExitDef e) { foreach (string n in (e.Needs + "," + e.Helps).Split(',')) if (n.StartsWith("money:", StringComparison.Ordinal)) return decimal.Parse(n.Substring(6), System.Globalization.CultureInfo.InvariantCulture); return 0; }

    private bool Meets(MobPlayer p, string need)
    {
        if (need.Length == 0) return false;
        if (need == "crowd") return p.Person.Crowd >= 0.4;
        int at = need.IndexOf(':');
        string kind = need.Substring(0, at), word = need.Substring(at + 1);
        return kind switch
        {
            "fact" => p.Knows(word), "money" => p.Pocket >= decimal.Parse(word, System.Globalization.CultureInfo.InvariantCulture),
            "crew" => _s.Story.HasRole(word), "item" => p.Spare.Contains(word) || p.Person.Look.At(Disguises.Item(word).Part)?.Id == word, _ => false,
        };
    }

    /// <summary>0..1: how good this way out looks now. The app may show it in words with <see cref="Odds100"/>.</summary>
    public double ExitChance(int player, string exitId)
    {
        var p = Player(player);
        var e = Exits.Find(exitId)!;
        ExitState state = null!;
        foreach (var x in _s.Exits) if (x.Id == exitId) state = x;
        double c = e.Base * Math.Pow(0.72, state.Uses);
        foreach (string help in e.Helps.Split(',')) if (Meets(p, help)) { c += 0.2; break; }
        if (state.GuardedMinutes > 0) c -= 0.38;
        double danger = Danger(player);
        c += danger < 40 ? 0.3 : danger < 60 ? 0.15 : 0; // nobody holds up a guest whom nobody is looking for
        if (HuntFor(player) is { } h) c += h.Phase == HuntPhase.Searching ? 0.1 : -0.05;
        c -= p.Tipsy / 400;
        return Tools.Clamp(c, 0.05, 0.97);
    }

    public static string Odds100(double chance) => chance > 0.85 ? "easy" : chance > 0.65 ? "likely" : chance > 0.45 ? "even" : chance > 0.25 ? "risky" : "a prayer";

    /// <summary>The player stands at the exit and goes for it.</summary>
    public Reply TryExit(int player, string exitId)
    {
        if (Far is not null) return Away("TryExit", exitId);
        string problem = ExitProblem(player, exitId);
        if (problem.Length > 0) return Reply.No(problem);
        var p = Player(player);
        var e = Exits.Find(exitId)!;
        double chance = ExitChance(player, exitId);
        decimal cost = Cost(e);
        if (cost > 0 && p.Pocket >= cost && !(e.Id == "distraction" && _s.Story.HasRole("Distraction"))) Pay(p, cost, "{0}, for help and for bad eyesight.");
        foreach (var x in _s.Exits) if (x.Id == exitId) x.Uses++;
        LeaveSeat(p);
        if (_s.Temper == HouseTemper.Quiet) chance = 1;
        bool works = _rng.Chance(chance);
        if (exitId == "lights" && works) { _s.DarkMinutes = 2; Order(OrderKind.LightsOut, 0, 0, ""); }
        if (works)
        {
            bool hunted = HuntFor(player) is not null;
            if (e.Outside)
            {
                if (hunted) { p.Escapes++; EndHunt(player, ""); StoryFact(p, "escaped", 1); }
                p.Place = Place.CarPark; p.Person.Hidden = true;
                Weather(p);
                StoryMoney(p);
                FavourStep(p, FavourKind.ReachPlace, 1);
                StoryFact(p, "exit:" + exitId, 1);
            }
            else if (HuntFor(player) is { } h) { h.UnseenMinutes = Math.Max(h.UnseenMinutes, 1.5); h.Phase = HuntPhase.Searching; foreach (int id in h.Pursuers) Aim(id, GoalKind.Search, p); }
            if (exitId == "laundry") Tell(player, Icon.Door, "Somebody sorts the napkins and does not look up. \"Tuesday it was two of you,\" she says.");
            return new Reply(true, e.Works);
        }
        if (HuntFor(player) is not null || Danger(player) >= HouseEye.Borders[(int)Stage.Pressed]) { Catch(p, e.Fails); return Reply.No(e.Fails); }
        Do(player, Deed.Noise, 1.5);
        return Reply.No(e.Fails);
    }

    // ---- Caught ----

    /// <summary>The hand on the shoulder. The app may call this too, when its own figures touch.</summary>
    public void Caught(int player) { if (Far is not null) return; var p = Player(player); if (HuntFor(player) is not null && p.Talk is null) Catch(p); }

    private void Catch(MobPlayer p, string? how = null)
    {
        var file = _s.Eye.File(p.Person.DossierId) ?? _s.Eye.Open(p.Person, _rng);
        if (p.Knows("commodore") && p.Person.Look.At(Part.Beard) is not null)
        {
            // SPOILER: the other beard keeps his word, once.
            p.Facts.Remove("commodore");
            EndHunt(p.Number, "Two good suits walk past you and take the wrong beard by the elbow. \"I am the other one,\" he says, loudly, and winks. It will take them a week.");
            _s.Eye.Adjust(file, Math.Min(0, 30 - file.Danger), "They have the beard they wanted.");
            Report();
            return;
        }
        EndHunt(p.Number, null);
        LeaveSeat(p);
        file.Caught++; p.TimesCaught++;
        TeamFalls(p, 3);
        file.Sketches[^1].Quality = Math.Max(file.Sketches[^1].Quality, 0.75);
        p.Place = Place.BackRoom; p.Person.Hidden = true; p.InviteMinutes = 0;
        Order(OrderKind.Caught, p.Number, 0, how is null ? _rng.Fresh(Lines.Caught, _s.UsedLines) : "");
        string who = p.TimesCaught switch
        {
            1 => _rng.Pick(new[] { "desmond", "otis", "pym" }),
            2 => _rng.Pick(new[] { "pym", "lavender", "otis" }),
            _ => file.Caught >= 3 || _rng.Chance(0.4) ? "sunday" : _rng.Pick(new[] { "lavender", "pym", "otis", "desmond" }),
        };
        // The story asks for its last answer, and one of the answers only the quiet one knows: now he comes himself, every other time.
        if (_s.Story is { On: true, Finished: false } q && q.Chapter >= StoryBook.Chapters.Count && !p.Knows("otis_bakery")) who = "otis";
        // Nobody wants to hear the same person twice in a row.
        if (p.Knows("last:" + who)) who = who == "lavender" ? "pym" : "lavender";
        p.Facts.RemoveAll(f => f.StartsWith("last:", StringComparison.Ordinal));
        p.Facts.Add("last:" + who);
        Begin(p, who);
        var t = p.Talk!;
        t.Patience = 70 - 10 * Math.Min(3, file.Caught - 1) - (p.Knows("second_chance") ? 10 : 0) - (p.Knows("broke_word") ? 15 : 0);
        t.Doubt = 8 + 4 * Math.Min(3, p.TimesCaught);
        t.Belief = 40 + (p.Knows("friend_of_pym") && who == "pym" ? 15 : 0) + (p.Knows("monday_likes") && who == "sunday" ? 15 : 0) + (p.Knows("otis_let_go") && who == "otis" ? 15 : 0) + (p.Knows("lavender_owes") && who == "lavender" ? 25 : 0);
        if (p.Knows("receipt")) { p.Facts.Remove("receipt"); t.Belief += 15; Tell(p.Number, Icon.Note, "You show the receipt. \"For nothing in particular.\" They read it twice."); }
        p.Facts.Remove("second_chance");
    }

    // ---- Talks ----

    /// <summary>Starts a talk by name, for people the app has standing somewhere: "smoker" in the car park, "monday" at the slots.</summary>
    public Reply TalkTo(int player, string script)
    {
        if (Far is not null) return Away("TalkTo", script);
        var p = Player(player);
        if (p.Talk is not null) return Reply.No("One conversation at a time.");
        if (!TalkBook.All.ContainsKey(script)) return Reply.No("Nobody of that name.");
        if (p.Knows($"talked:{script}:{_s.Evening}")) return Reply.No("You have talked enough for one evening.");
        p.Facts.Add($"talked:{script}:{_s.Evening}");
        Begin(p, script);
        return Reply.Yes();
    }

    private void MaybeStart(MobPlayer p, string script, double chance)
    {
        if (p.Talk is not null || p.Gone || HuntFor(p.Number) is not null || p.Knows("met:" + script) && script != "scoutprice" || p.Knows("met:" + script + _s.Evening)) return;
        if (!_rng.Chance(chance)) return;
        p.Facts.Add("met:" + script); p.Facts.Add("met:" + script + _s.Evening);
        Begin(p, script);
    }

    private void MaybeInCar(MobPlayer p)
    {
        if (_s.Temper == HouseTemper.Quiet) return;
        if (p.Knows("owes_passenger") && !p.Knows("drove_passenger") && _s.Evening > 2) MaybeStart(p, "window", 0.5);
        else if (_s.Evening >= 2 && _s.Eye.File(p.Person.DossierId) is { InBlackBook: true })
        {
            bool asked = Chapter?.Id == "page" && _s.Story.Way == 2 && !p.Knows("page_torn");
            if (asked) p.Facts.Remove("met:passenger");
            MaybeStart(p, "passenger", asked ? 1 : 0.5);
        }
    }

    private void Begin(MobPlayer p, string script)
    {
        p.Talk = new TalkState { ScriptId = script };
        Enter(p, "open");
    }

    /// <summary>The answers the player can give now.</summary>
    public IReadOnlyList<TalkOption> Answers(int player)
    {
        var p = Player(player);
        var list = new List<TalkOption>();
        if (p.Talk is not { } t) return list;
        for (int i = 0; i < t.Node.Choices.Count; i++)
        {
            var c = t.Node.Choices[i];
            if (!Allowed(p, c)) continue;
            list.Add(new TalkOption(i, c.Tone, Fill(p, c.Text), c.Chance >= 100 ? "" : TalkHint(Chance(t, c))));
        }
        return list;
    }

    private static string TalkHint(double c) => c > 0.8 ? "sounds good" : c > 0.6 ? "may work" : c > 0.4 ? "could go either way" : c > 0.2 ? "a long shot" : "you must be joking";

    /// <summary>In the back room everybody has heard everything before, and more so every time you come.</summary>
    private static double Chance(TalkState t, TalkChoice c)
    {
        if (c.Chance >= 100) return 1;
        TalkBook.All[t.ScriptId].Likes.TryGetValue(c.Tone, out int likes);
        return Tools.Clamp((c.Chance - t.Doubt + likes + (t.Belief - 45) * 0.45 + (t.Patience < 25 ? -8 : 0)) / 100, 0.03, 0.97);
    }

    private bool Allowed(MobPlayer p, TalkChoice c)
    {
        foreach (var n in c.Needs)
            if (n.Verb == "if money" ? p.Pocket < (decimal)n.Value : n.Verb == "if fact" && !p.Knows(n.Word)) return false;
        return true;
    }

    /// <summary>Gives an answer. The index comes from <see cref="Answers"/>.</summary>
    public Reply Answer(int player, int index)
    {
        if (Far is not null) return Away("Answer", index);
        var p = Player(player);
        if (p.Talk is not { } t) return Reply.No("Nobody is talking to you.");
        if (index < 0 || index >= t.Node.Choices.Count || !Allowed(p, t.Node.Choices[index])) return Reply.No("You think it, but you do not say it.");
        var c = t.Node.Choices[index];
        bool works = _rng.Chance(Chance(t, c));
        Apply(p, t, c.Effects);
        string next = works ? c.Next : c.Fail;
        var end = TalkBook.EndOf(next);
        if (end == TalkEnd.None && t.Patience <= 0 && next != "enough" && t.Node.Id != "enough" && TalkBook.All[t.ScriptId].Nodes.ContainsKey("enough") && !Final(t.ScriptId, next)) next = "enough";
        if (end == TalkEnd.None) Enter(p, next); else Finish(p, end);
        return Reply.Yes();
    }

    /// <summary>Nodes that only lead out: being fed up does not take back what was agreed.</summary>
    private static bool Final(string script, string node)
    {
        foreach (var c in TalkBook.All[script].Nodes[node].Choices) if (TalkBook.EndOf(c.Next) == TalkEnd.None) return false;
        return true;
    }

    private void Enter(MobPlayer p, string node)
    {
        var t = p.Talk!;
        t.NodeId = node;
        Apply(p, t, t.Node.Effects);
        t.Text = Fill(p, _rng.Pick(t.Node.Texts));
    }

    private void Apply(MobPlayer p, TalkState t, List<Fx> effects)
    {
        foreach (var fx in effects)
            switch (fx.Verb)
            {
                case "belief": t.Belief = Tools.Clamp(t.Belief + fx.Value, 0, 100); break;
                case "patience": t.Patience = Tools.Clamp(t.Patience + fx.Value, 0, 100); break;
                case "pay": Pay(p, fx.Percent ? p.Pocket * (decimal)fx.Value / 100 : (decimal)fx.Value, "{0} changes hands."); break;
                case "heat": if (_s.Eye.File(p.Person.DossierId) is { } d) { _s.Eye.Adjust(d, fx.Value, fx.Value < 0 ? "That talk did you good." : "That talk did you no good."); Report(); } break;
                case "fact": Learn(p, fx.Word); break;
                case "photo":
                    if (_s.Eye.File(p.Person.DossierId) is { } f) { foreach (var k in f.Sketches) k.Quality = 0.95; f.Best = Math.Max(f.Best, 40); _s.Eye.Act(f, Deed.Photo, 1, ""); Report(); }
                    break;
                case "words": Learn(p, "words:" + (int)fx.Value); break;
            }
    }

    private void Learn(MobPlayer p, string fact)
    {
        if (!p.Facts.Contains(fact)) p.Facts.Add(fact);
        if (fact == "page_torn" && _s.Eye.File(p.Person.DossierId) is { } d) { d.Barred = false; d.Caught = 0; d.Best = 0; _s.Eye.Remember(d, 0, "Page nineteen is missing. So is what was on it."); d.Tricks.Clear(); foreach (var k in d.Sketches) k.Quality = 0.1; }
        // SPOILER: the camera over the bar that only looks at the plant.
        if (fact == "dead_camera") foreach (var o in _s.Eyes) if (o.Kind == EyeKind.Camera && !o.Off) { o.Off = true; Tell(p.Number, Icon.Camera, $"{o.Name}: looks at the plant. You could dance there."); break; }
        StoryFact(p, "fact:" + fact, 1);
    }

    private string Fill(MobPlayer p, string text)
    {
        if (text.IndexOf('{') < 0) return text;
        var d = _s.Eye.File(p.Person.DossierId);
        return text.Replace("{alias}", (d?.Alias ?? "stranger").ToLowerInvariant()).Replace("{money}", Tools.Money(p.Pocket)).Replace("{half}", Tools.Money(p.Pocket / 2))
            .Replace("{most}", Tools.Money(p.Pocket * 0.6m)).Replace("{won}", p.Winnings > 0 ? Tools.Money(p.Winnings) : "less than you had")
            .Replace("{odds}", d is null || d.Books.Surprise < 1 ? "not worth a pencil" : HouseEye.Chance(d.Books.Surprise)).Replace("{small}", "$300").Replace("{name}", p.Name);
    }

    private void Finish(MobPlayer p, TalkEnd end)
    {
        string script = p.Talk!.ScriptId;
        p.Talk = null;
        p.NextEncounter = Math.Max(p.NextEncounter, 6);
        var d = _s.Eye.File(p.Person.DossierId);
        void Cool(double to) { if (d is not null && d.Danger > to) { _s.Eye.Adjust(d, to - d.Danger, "They have said what they wanted to say."); Report(); } }
        void Outside(string text) { p.Place = Place.CarPark; p.Answered = Stage.Nobody; Tell(p.Number, Icon.Door, text); StoryMoney(p); }
        switch (end)
        {
            case TalkEnd.Over: return;
            case TalkEnd.Free: Cool(25); Outside("The door closes behind you, on the right side. The air smells of petrol and of luck."); break;
            case TalkEnd.Paid: Cool(18); Outside("You are lighter, and outside. Both are worth something."); break;
            case TalkEnd.Marked:
                Cool(30);
                if (d is not null) { d.Barred = true; _s.Eye.Remember(d, Math.Max(d.Memory, 45), "This face is not welcome any more."); d.Sketches[^1].Quality = 0.85; }
                Outside("Your face is in the book now. It is a good likeness. You will need another one.");
                break;
            case TalkEnd.Favour:
                Cool(20);
                TakeFavour(p);
                Outside($"You owe the house a favour. {p.Favour!.Text}");
                break;
            case TalkEnd.SecondChance: Cool(30); Learn(p, "second_chance"); Outside("A second chance. They keep a list of those, and it is short."); break;
            case TalkEnd.Fled:
                p.Escapes++;
                StoryFact(p, "escaped", 1);
                if (d is not null) { d.Barred = true; _s.Eye.Remember(d, Math.Max(d.Memory, 40), "This face is not welcome any more."); }
                if (script == "drive")
                {
                    if (d is not null) _s.Eye.Adjust(d, 40 - d.Danger, "On paper, you are under the sand.");
                    Pay(p, p.Pocket / 2, "{0} fell out in the sand.");
                    p.Boot += p.Pocket; p.Pocket = 0;
                    p.Gone = true; p.Place = Place.Home;
                    Tell(p.Number, Icon.Star, "You walk home under more stars than you ever wanted. On paper you do not exist any more. It is a surprisingly light feeling.");
                }
                else
                {
                    p.Place = Place.Kitchen; p.Person.Hidden = true;
                    if (d is not null) _s.Eye.Adjust(d, Math.Max(0, 85 - d.Danger), "You left before the end of the conversation.", Icon.Door);
                    p.Answered = Stage.Hunted;
                    StartHunt(p);
                    if (HuntFor(p.Number) is { } h) { h.Phase = HuntPhase.Searching; h.UnseenMinutes = 0.6; }
                }
                Report();
                break;
            case TalkEnd.Drive: p.Place = Place.Road; Begin(p, "drive"); p.Talk!.Belief = p.Knows("otis_bakery") || p.Knows("otis_let_go") ? 65 : 45; break;
            case TalkEnd.Buried: Bury(p, d); break;
        }
    }

    // ---- Six feet under ----

    private void Bury(MobPlayer p, Dossier? d)
    {
        int words = 7;
        foreach (string f in p.Facts) if (f.StartsWith("words:", StringComparison.Ordinal)) words = f[f.Length - 1] - '0';
        bool masked = p.Person.Look.Items.Count >= 4;
        var pool = p.BestWin >= 5000 && _rng.Chance(0.6) ? Lines.RichEpitaphs : masked && _rng.Chance(0.6) ? Lines.MaskEpitaphs : p.Evenings <= 1 ? Lines.ShortEpitaphs : p.Evenings >= 8 && _rng.Chance(0.6) ? Lines.LongEpitaphs : Lines.Epitaphs;
        string epitaph = _rng.Fresh(pool, _s.UsedLines);
        if (epitaph.Contains("beard") && p.Person.Look.At(Part.Beard) is null) epitaph = "One more hand.";
        var stone = new Headstone
        {
            Player = p.Number, Name = p.Name, Face = d?.Alias ?? "Somebody", Evening = _s.Evening, Evenings = p.Evenings, BestWin = p.BestWin, MoneyBuried = p.Pocket,
            LastWords = Lines.LastWords[words], Epitaph = epitaph.Replace("{0}", Tools.Money(p.BestWin)).Replace("{1}", p.Evenings.ToString(System.Globalization.CultureInfo.InvariantCulture)),
        };
        _s.Graves.Add(stone);
        Tell(p.Number, Icon.Shovel, $"Six feet under: \"{stone.Face}\". {Tools.Money(p.Pocket)} went along.", -p.Pocket);
        if (d is not null) _s.Eye.Files.Remove(d);
        foreach (var w in p.Person.Look.Items) if (w.Id != "own_clothes") p.Wardrobe.Remove(w.Id);
        p.Pocket = 0;
        if (_s.OneLife)
        {
            Tell(p.Number, Icon.Shovel, $"One life. They found the car as well, and {Tools.Money(p.Boot)} under the blanket.", -p.Boot);
            p.Boot = 0; p.Wardrobe = ["own_clothes", "glasses_wire"];
        }
        // The next one: another body, an empty file, the same car. Nobody asks how the car got home.
        p.Person.Look = new Appearance { Body = Body.From(_rng) };
        p.Person.Look.Items.Add(new Worn { Id = "own_clothes" });
        p.Person.DossierId = 0;
        p.Spare.Clear(); p.Favour = null; p.Evenings = 0; p.BestWin = 0; p.TimesCaught = 0; p.Winnings = 0;
        p.Facts.RemoveAll(f => f.StartsWith("words:", StringComparison.Ordinal) || f.StartsWith("last:", StringComparison.Ordinal) || f is "second_chance" or "broke_word" or "friend_of_pym" or "receipt");
        p.Gone = true; p.Place = Place.Home;
        StoryFact(p, "buried", 1);
    }

    // ---- Favours ----

    private void TakeFavour(MobPlayer p, string? id = null)
    {
        var f = p.Favour = Favours.Make(_rng, p, _s.Eyes, _s.Evening, id);
        if (f.ItemId.Length > 0 && !p.Wardrobe.Contains(f.ItemId)) p.Wardrobe.Add(f.ItemId);
    }

    private void FavourStep(MobPlayer p, FavourKind kind, double by)
    {
        if (p.Favour is not { } f || f.Kind != kind) return;
        if (f.Id == "bag" && !p.Knows("bag:" + f.DueEvening)) return; // first take the bag from Otis
        f.Progress += by;
        if (f.Progress >= f.Needed) FinishFavour(p, f);
    }

    /// <summary>For the favour "bag": Otis stands somewhere in the house with it; talking to him starts here.</summary>
    public Reply TakeBag(int player)
    {
        if (Far is not null) return Away("TakeBag");
        var p = Player(player);
        if (p.Favour is not { Id: "bag" } f || p.Knows("bag:" + f.DueEvening)) return Reply.No("Otis has no bag for you.");
        if (p.Talk is not null || p.Place != Place.Floor) return Reply.No("Not now.");
        p.Facts.Add("bag:" + f.DueEvening);
        Begin(p, "bag");
        return Reply.Yes();
    }

    private void FavourDeed(MobPlayer p, Deed deed) { if (p.Favour is { Kind: FavourKind.DoDeed } f && f.Deed == deed) FavourStep(p, FavourKind.DoDeed, 1); }

    private void FavourLoss(MobPlayer p, Game game, double lost)
    {
        if (p.Favour is not { Kind: FavourKind.LoseMoney } f || f.Game != game) return;
        f.Progress = Math.Max(0, f.Progress + lost);
        if (f.Progress >= f.Needed) FinishFavour(p, f);
    }

    private void FavourEyes(MobPlayer p, double dt)
    {
        if (p.Favour is not { } f) return;
        if (f.Kind == FavourKind.StayNear) { foreach (var o in _s.Eyes) if (o.Id == f.ObserverId && Tools.Distance(o.X, o.Z, p.Person.X, p.Person.Z) < 4.5) { FavourStep(p, f.Kind, dt); return; } }
        if (f.Kind == FavourKind.SeenByCameras)
            foreach (var o in _s.Eyes)
                if (o.Kind == EyeKind.Camera && !f.Seen.Contains(o.Id) && Sight.Clarity(o, p.Person.X, p.Person.Z, p.Person.Light, p.Person.Crowd) > 0.25)
                {
                    f.Seen.Add(o.Id);
                    Tell(p.Number, Icon.Camera, $"{o.Name} has you. Very natural.");
                    FavourStep(p, f.Kind, 1);
                    return;
                }
    }

    private void FinishFavour(MobPlayer p, Favour f)
    {
        p.Favour = null;
        p.Facts.Add("favour:" + f.Id);
        Tell(p.Number, Icon.Envelope, Favours.DoneText(f.Id));
        if (_s.Eye.File(p.Person.DossierId) is { } d) { _s.Eye.Act(d, Deed.FavourDone, 1, ""); d.Barred = false; Report(); }
        StoryFact(p, "favour", 1);
    }

    private void BreakFavour(MobPlayer p, Favour f)
    {
        p.Favour = null;
        Learn(p, "broke_word");
        Tell(p.Number, Icon.Envelope, $"\"{f.Title}\" was not done. Nobody mentions it. That is worse.");
        if (_s.Eye.File(p.Person.DossierId) is { } d) { d.Barred = true; _s.Eye.Remember(d, Math.Max(d.Memory, 45), "This face is not welcome any more."); }
    }
}
