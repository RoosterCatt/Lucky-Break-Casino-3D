namespace Casino.Mob;

/// <summary>One line of the page "Your team": somebody, how closely the house ties them to you, and in words.</summary>
public sealed record TieView(int Player, string Name, double Strength, string Text);
/// <summary>One line of the page "The code".</summary>
/// <param name="Known">0..1: how well the house knows it by now.</param>
public sealed record CodeLine(Signal Id, string Wheel, string Small, string Clear, double Known);
/// <param name="Old">Somebody has made a new code, and this player was not there.</param>
public sealed record CodeView(int Code, bool Old, List<CodeLine> Lines, string Text);

/// <summary>Playing as a team: shared money, signals, what the house thinks connects the players, and what it hears.</summary>
public sealed partial class GuestGame
{
    /// <summary>Signals, what connects the players, and what the house hears: only when the app has wired them. Off, none of it changes anything. The shared money has nothing to do with it.</summary>
    public bool Teamwork { get; set; } = TeamworkAtStart;
    public static bool TeamworkAtStart = false;
    private static readonly Reply NotYet = Reply.No("");
    private TeamBook? _team; private TeamBankroll? _pot;
    public TeamBook Team => _team ??= new TeamBook(TeamOf(_s));
    /// <summary>The shared money. Reading is for everybody; <see cref="TeamBankroll.Hold"/> and <see cref="TeamBankroll.Book"/> are for the host's tables.</summary>
    public TeamBankroll Pot => _pot ??= new TeamBankroll(TeamOf(_s).Pot);

    /// <summary>Set by the host's app: which friends could see this player now (where they look, what stands between), and who could hear.</summary>
    public Func<int, IReadOnlyList<Viewer>>? WhoLooks { get; set; }
    public Func<int, IReadOnlyList<Ear>>? WhoHears { get; set; }

    /// <summary>Saves from before the teams have none. Its luck is made from the game's own without using that up, so an old evening goes on exactly as it would have.</summary>
    private static TeamState TeamOf(GuestState s)
    {
        var t = s.Team ??= new TeamState();
        if (t.Luck is null || t.Luck.Length != 4)
        {
            t.Luck = s.Luck.Length == 4 ? (ulong[])s.Luck.Clone() : [1, 2, 3, 4];
            t.Luck[1] ^= 0x9E3779B97F4A7C15UL; t.Luck[3] += 0xD1B54A32D192ED03UL; t.Luck[0] |= 1;
            var r = new MobRng(t.Luck); for (int i = 0; i < 12; i++) r.NextDouble();
        }
        return t;
    }

    private TeamPlayer Mate(int player)
    {
        var all = TeamOf(_s).Players;
        if (all.Find(x => x.Player == player) is { } m) return m;
        all.Add(m = new TeamPlayer { Player = player, Code = _s.Team.Code });
        return m;
    }

    // ---- Shared money ----

    /// <summary>Only the host's page calls this.</summary>
    public Reply SharePot(bool on, bool betsOpen)
    {
        if (Far is not null) return Reply.No("Only whoever invited you can change that.");
        var r = Pot.Switch(on, betsOpen); Collect();
        if (r.Ok && r.Message.Length > 0) Tell(0, Icon.Money, r.Message);
        return r;
    }

    /// <summary>From the pocket into the pot, any amount, at any time.</summary>
    public Reply JoinPot(int player, decimal amount)
    {
        if (Far is not null) return Away("JoinPot", amount);
        var p = Player(player);
        if (amount > p.Pocket) return Reply.No("You do not have that on you.");
        var r = Pot.Join(player, p.Name, amount);
        if (r.Ok) { p.Pocket -= amount; Tell(player, Icon.Money, r.Message, -amount); }
        return r;
    }

    public Reply LeavePot(int player)
    {
        if (Far is not null) return Away("LeavePot");
        Player(player);
        var r = Pot.Leave(player); Collect();
        return r;
    }

    /// <summary>Hands out what is waiting for players who are here; happens by itself in every <see cref="Tick"/>. For somebody who has gone, the app reads
    /// <see cref="TeamBankroll.Payments"/>, sends the money, and confirms with <see cref="TeamBankroll.Paid"/>.</summary>
    public void Collect()
    {
        if (Far is not null || Pot.Payments.Count == 0) return;
        foreach (var x in new List<PotPayment>(Pot.Payments))
        {
            if (_s.Players.Find(p => p.Number == x.Player) is not { } p || !Pot.Paid(x.Number)) continue;
            if (p.Gone) p.Boot += x.Amount; else p.Pocket += x.Amount;
            Tell(p.Number, Icon.Money, x.Text, x.Amount);
        }
    }

    private bool FromPot(int player) => TeamOf(_s).Pot.On && Pot.Has(player) || TeamOf(_s).Pot.Bets.Exists(b => b.Player == player);

    // ---- Signals ----

    /// <summary>A gesture for the friends. Clear: seen from far, by everybody. Small: near and safe. Without a list <see cref="WhoLooks"/> is asked.</summary>
    public Reply Signal(int player, Signal what, bool clear, IReadOnlyList<Viewer>? friends = null) => Signal(player, what, clear, out _, friends);
    public Reply Signal(int player, Signal what, bool clear, out SignalSent sent, IReadOnlyList<Viewer>? friends = null)
    {
        sent = new SignalSent { What = what };
        if (!Teamwork) return NotYet; if (Far is not null) return Away("Signal", what, clear);
        var p = Player(player); var m = Mate(player);
        if (p.Talk is not null || p.Gone) return Reply.No("Not now. Somebody is looking at your hands.");
        sent.Gesture = Signals.GestureOf(m.Code, what, clear);
        var files = new List<int>();
        foreach (var v in friends ?? WhoLooks?.Invoke(player) ?? [])
        {
            if (v.Player == player || _s.Players.Find(x => x.Number == v.Player) is not { } f || f.Place != p.Place) continue;
            if (!Signals.Sees(f.Person.X, f.Person.Z, v.Yaw, p.Person.X, p.Person.Z, clear, v.Blocked)) continue;
            if (Mate(v.Player).Code != m.Code) { sent.Puzzled.Add(v.Player); Tell(v.Player, Icon.Eye, $"{p.Name} {sent.Gesture.Text}. That is not in your code."); continue; }
            sent.Read.Add(v.Player);
            if (f.Person.DossierId != 0) files.Add(f.Person.DossierId);
            Tell(v.Player, Icon.Eye, $"{p.Name} {sent.Gesture.Text}: {Signals.Of(what).Read}");
        }
        if (_s.Temper != HouseTemper.Quiet && p.Place == Place.Floor)
        {
            sent.House = Team.Shown(_s.Eye, p.Person, what, clear, files, _s.Eyes, m.Code, out var by); sent.By = by;
            Report();
        }
        return Reply.Yes(sent.Read.Count == 0 ? "Nobody of yours has seen it." : sent.Read.Count == 1 ? $"{Player(sent.Read[0]).Name} has seen it." : $"{sent.Read.Count} friends have seen it.");
    }

    /// <summary>A new code, made in the car park. Friends who are outside learn it at once, the others when they next come out.</summary>
    public Reply NewCode(int player)
    {
        if (!Teamwork) return NotYet; if (Far is not null) return Away("NewCode");
        if (Player(player).Place is not (Place.CarPark or Place.Car)) return Reply.No("Not in here. In the car park nobody asks why you scratch your ear.");
        Team.NewCode(); Mate(player);
        LearnCode();
        return Reply.Yes("A new code. The old one means nothing now.");
    }

    private void LearnCode()
    {
        foreach (var p in _s.Players)
            if (p.Place is Place.CarPark or Place.Car or Place.Home && Mate(p.Number) is { } m && m.Code != Team.Code)
            { m.Code = Team.Code; Tell(p.Number, Icon.Note, "There is a new code. You learn it between two cars."); }
    }

    public CodeView CodeOf(int player)
    {
        int code = TeamOf(_s).Players.Find(x => x.Player == player)?.Code ?? Team.Code; bool old = code != Team.Code;
        var lines = new List<CodeLine>(); double worst = 0;
        foreach (var d in Signals.All)
        {
            double known = old ? 1 : Team.Known(d.Id); worst = Math.Max(worst, known);
            lines.Add(new(d.Id, d.Wheel, Signals.GestureOf(code, d.Id, false).Text, Signals.GestureOf(code, d.Id, true).Text, known));
        }
        return new(code, old, lines, old ? "Your friends have a new code. Go to the car park to learn it." : worst >= 0.6 ? "They know some of this by now. Time for a new code." : worst >= 0.3 ? "Somebody has begun to look at your hands." : "Nobody has noticed anything.");
    }

    // ---- What the house thinks ----

    public List<TieView> TiesOf(int player)
    {
        var l = new List<TieView>(); int file = Player(player).Person.DossierId;
        foreach (var p in _s.Players)
            if (p.Number != player && p.Person.DossierId != 0 && Team.Between(file, p.Person.DossierId) is { } t) l.Add(new(p.Number, p.Name, t.Strength, TeamBook.Say(t.Strength)));
        return l;
    }

    /// <summary>Two friends speak at a table or in the hall, and somebody can see it. The app calls it once for a talk, not for every word.</summary>
    public void TalkedTogether(int a, int b)
    {
        if (!Teamwork || Far is not null || _s.Temper == HouseTemper.Quiet) return;
        Team.Talked(_s.Eye, Player(a).Person, Player(b).Person, 0);
    }

    private static bool Inside(MobPlayer p) => p.Place is Place.Floor or Place.Washroom or Place.Kitchen;
    private List<TeamFace> Faces()
    {
        var l = new List<TeamFace>();
        foreach (var p in _s.Players) l.Add(new TeamFace { Who = p.Person, Table = p.PlotId, Sat = p.SatMinutes, Inside = p.Place == Place.Floor });
        return l;
    }

    private void TeamBet(MobPlayer p, RoundSeen r, double seen, double skill)
    {
        if (!Teamwork || _s.Players.Count < 2) return;
        var faces = Faces();
        Team.Bet(_s.Eye, faces[_s.Players.IndexOf(p)], r, seen, skill, faces);
    }

    private void TeamFalls(MobPlayer p, int how)
    {
        if (!Teamwork || _s.Temper == HouseTemper.Quiet) return;
        if (Team.Falls(_s.Eye, p.Person.DossierId, how).Count > 0) Report();
    }

    private void TeamStep(double dt)
    {
        Collect(); if (!Teamwork) return;
        LearnCode();
        if (_s.Temper == HouseTemper.Quiet) return;
        double now = TeamOf(_s).Clock;
        foreach (var p in _s.Players)
        {
            var m = Mate(p.Number); int file = p.Person.DossierId;
            if (m.File != file) { if (m.File != 0 && file != 0 && _s.Eye.File(m.File) is null) Team.Same(m.File, file); m.File = file; }
            bool inside = Inside(p);
            if (inside != m.Inside)
            {
                m.Inside = inside;
                if (inside) { m.Came = now; m.Greeted = false; }
                else { m.Went = now; foreach (var q in _s.Players) if (q != p && !Inside(q) && now - Mate(q.Number).Went <= 1) Team.AtTheDoor(_s.Eye, p.Person, q.Person, true); }
            }
            // Only after two minutes the house has a file for a new face.
            if (inside && !m.Greeted && now - m.Came >= 2)
            {
                m.Greeted = true;
                foreach (var q in _s.Players) { double c = Mate(q.Number).Came; if (q != p && Inside(q) && m.Came - c <= 1 && (c < m.Came || c == m.Came && q.Number < p.Number)) Team.AtTheDoor(_s.Eye, p.Person, q.Person, false); }
            }
        }
        if ((_s.Team.Rest += dt) < 0.05) return;
        dt = _s.Team.Rest; _s.Team.Rest = 0;
        if (_s.Players.Count > 1) Team.Tick(_s.Eye, Faces(), _s.Eyes, dt); else _s.Team.Clock += dt;
        for (int i = _s.Team.Whispers.Count - 1; i >= 0; i--)
        {
            var w = _s.Team.Whispers[i];
            if (_s.Players.Count < 2) w.Left -= dt;
            if (w.Left <= 0) { _s.Team.Whispers.RemoveAt(i); Told(w, 1); }
        }
        Report();
    }

    // ---- What the house hears ----

    /// <summary>What somebody has heard and not told yet: show the name and the time left. Null: nothing.</summary>
    public Whisper? WhisperOf(int player) => TeamOf(_s).Whispers.Find(w => w.Player == player);

    /// <summary>
    /// A suspicious phrase was said or written here (see <see cref="Phrases"/>). Only a few guests tell anybody, every employee may. True in Ok: somebody has
    /// heard it, and there is a <see cref="WhisperOf"/> to answer. Without a list <see cref="WhoHears"/> is asked.
    /// </summary>
    public Reply Said(int player, int serious, IReadOnlyList<Ear>? ears = null)
    {
        if (!Teamwork) return NotYet; if (Far is not null) return Away("Said", serious);
        var p = Player(player); serious = Math.Max(1, Math.Min(3, serious));
        if (_s.Temper == HouseTemper.Quiet || p.Place is not (Place.Floor or Place.Washroom or Place.Kitchen)) return Reply.No("");
        var t = Team; var old = WhisperOf(player);
        foreach (var e in ears ?? WhoHears?.Invoke(player) ?? [])
        {
            var o = e.Observer != 0 ? _s.Eyes.Find(x => x.Id == e.Observer) : null;
            if (e.Observer != 0 && (o is null || o.Off || o.BribedBy != 0 || o.Kind is EyeKind.Camera or EyeKind.Machine or EyeKind.Player)) continue;
            double reach = o is null ? Phrases.GuestReach : Phrases.StaffReach;
            if (e.Distance > reach || o is null && !Phrases.Reports(e.Guest)) continue;
            // Near is clearer than far; a good ear is better than a tired one.
            double chance = (0.15 + 0.2 * serious) * (1 - 0.5 * e.Distance / reach) * (o is null ? 1 : 0.6 + 0.6 * o.Skill);
            if (!t.Luck.Chance(chance)) continue;
            if (old is not null) { old.Serious = Math.Max(old.Serious, serious); return Reply.Yes(old.Text); }
            string name = o?.Name ?? "A guest";
            var w = new Whisper { Player = player, Observer = e.Observer, Guest = e.Guest, Name = name, Serious = serious, Left = 0.4,
                Text = serious == 3 ? $"{name} has heard every word." : serious == 2 ? $"{name} has stopped talking and looks at you." : $"{name} turns a head." };
            foreach (var q in _s.Players) if (q != p && q.Place == p.Place && Tools.Distance(q.Person.X, q.Person.Z, p.Person.X, p.Person.Z) <= 3) w.With.Add(q.Number);
            _s.Team.Whispers.Add(w); Tell(player, Icon.Talk, w.Text);
            return Reply.Yes(w.Text);
        }
        return Reply.No("");
    }

    public static string ExcuseText(Excuse e) => e switch
    {
        Excuse.Joke => "\"I count sheep. I am up to four.\"", Excuse.Story => "\"We are writing a film about it. You would be in it.\"",
        Excuse.Drink => "\"You must be thirsty. This one is on me.\"", _ => "Say nothing, and smile.",
    };
    /// <summary>What a drink costs on this player's floor.</summary>
    public decimal DrinkPrice(int player) => 20 * (decimal)Math.Max(1, Player(player).Person.Strict);
    public double ExcuseChance(int player, Excuse e) => WhisperOf(player) is not { } w ? 0 :
        Tools.Clamp((e switch { Excuse.Joke => 0.68, Excuse.Story => 0.62, Excuse.Drink => 0.8, _ => 0.4 }) - 0.13 * (w.Serious - 1) - Danger(player) / 250 - (w.Observer != 0 ? 0.1 : 0) - (TeamOf(_s).Clock - Mate(player).Excused < 20 ? 0.2 : 0), 0.05, 0.9);

    /// <summary>One try to talk your way out.</summary>
    public Reply TalkOut(int player, Excuse how)
    {
        if (Far is not null) return Away("TalkOut", how);
        if (WhisperOf(player) is not { } w) return Reply.No("Nobody has asked.");
        var p = Player(player);
        if (how == Excuse.Drink && p.Pocket < DrinkPrice(player)) return Reply.No("You cannot buy a drink with a smile.");
        double chance = ExcuseChance(player, how);
        if (how == Excuse.Drink) Pay(p, DrinkPrice(player), "{0} for a drink that is not yours.", Icon.Glass);
        Mate(player).Excused = TeamOf(_s).Clock; _s.Team.Whispers.Remove(w); p.TalkedRecently = 0;
        if (Team.Luck.Chance(chance)) return Reply.Yes(w.Guest != 0 ? "The guest laughs and has forgotten it before the next card." : $"{w.Name} nods and decides to have heard something else.");
        Told(w, 1.2);
        return Reply.Yes($"{w.Name} nods, very slowly, and walks off to talk to somebody.");
    }

    /// <summary>The player is more than ten metres away before the time is up. A guest may forget it; the staff knows your face.</summary>
    public Reply WalkedOff(int player)
    {
        if (Far is not null) return Away("WalkedOff");
        if (WhisperOf(player) is not { } w) return Reply.No("");
        _s.Team.Whispers.Remove(w);
        if (Team.Luck.Chance(w.Guest != 0 ? 0.7 : 0.3)) return Reply.Yes("You are gone, and so is the thought.");
        Told(w, 0.8);
        return Reply.Yes("You are gone. The story about you is not.");
    }

    private void Told(Whisper w, double strength)
    {
        if (_s.Players.Find(x => x.Number == w.Player) is not { } p) return;
        var file = _s.Eye.File(p.Person.DossierId) ?? _s.Eye.Open(p.Person, _rng);
        _s.Eye.Adjust(file, (1 + 4 * w.Serious) * strength * _s.Eye.Temper, w.Serious >= 3 ? "Somebody has told them what you said about the cards." : "Somebody did not like what you were talking about.", Icon.Talk);
        foreach (int q in w.With) if (_s.Players.Find(x => x.Number == q) is { } f) Team.Talked(_s.Eye, p.Person, f.Person, w.Serious);
        _s.Team.Reports.Add(new TalkReport { Number = ++_s.Team.LastReport, Player = w.Player, Serious = w.Serious, By = w.Name });
        Report();
    }

    /// <summary>What was reported since the last call. For each: <c>if (guards.Saw(r.Player, Offence.Report)) send a guard</c>.</summary>
    public List<TalkReport> TakeReports() { var l = TeamOf(_s).Reports; _s.Team.Reports = []; return l; }

    // ---- Coming and going ----

    private void TeamLeaves(int player) { Pot.Leave(player); var t = TeamOf(_s); t.Whispers.RemoveAll(w => w.Player == player); t.Players.RemoveAll(m => m.Player == player); }
    private void TeamHome(int player) { Pot.Leave(player); Collect(); }
    private void TeamEvening() { Pot.ShareOut(); Collect(); Team.NextEvening(); foreach (var m in _s.Team.Players) { m.File = 0; m.Inside = false; } }
}
