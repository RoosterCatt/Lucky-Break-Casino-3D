using System.Text.Json;
using Casino.Core;

namespace Casino.Mob.Tests;

public class TeamTests
{
    private static GuestGame Two(int seed = 1, double x = 2)
    {
        var g = House.Open(seed); House.Enter(g, 1); House.Enter(g, 2); g.Move(2, x, 0.6); g.Tick(1); return g;
    }
    private static Viewer[] Facing(GuestGame g, int from, int to) { var a = g.Player(from).Person; var b = g.Player(to).Person; return [new(to, Math.Atan2(a.X - b.X, a.Z - b.Z) * 180 / Math.PI, false)]; }
    private static double Tie(GuestGame g) => g.TiesOf(1).Select(t => t.Strength).DefaultIfEmpty(0).Max();
    private static RoundSeen Hand(decimal bet, double count, decimal back = -1) => new() { Game = Game.Blackjack, PlotId = "bj", Stake = bet, Returned = back < 0 ? bet : back, OpeningBet = bet, Count = count };

    [Fact]
    public void Signals_need_eyes_distance_and_the_same_code()
    {
        var g = Two(); g.Move(2, 0, 7);
        g.Signal(1, Signal.CountFour, false, out var s, [new(2, 180, false)]); Assert.Equal([2], s.Read); Assert.Contains(g.News, n => n.Player == 2 && n.Text.Contains("+4"));
        g.Signal(1, Signal.CountFour, false, out s, [new(2, 0, false)]); Assert.Empty(s.Read);      // looks away
        g.Signal(1, Signal.CountFour, false, out s, [new(2, 180, true)]); Assert.Empty(s.Read);     // somebody stands between
        g.Move(2, 0, 14);
        g.Signal(1, Signal.CountFour, false, out s, [new(2, 180, false)]); Assert.Empty(s.Read);    // too small
        double small = s.House;
        g.Signal(1, Signal.CountFour, true, out s, [new(2, 180, false)]); Assert.Equal([2], s.Read); Assert.True(s.House > 2 * small);
        Assert.False(g.NewCode(1).Ok); g.Go(1, Place.CarPark); Assert.True(g.NewCode(1).Ok); g.Go(1, Place.Floor);
        g.Signal(1, Signal.CountFour, true, out s, [new(2, 180, false)]); Assert.Empty(s.Read); Assert.Equal([2], s.Puzzled); Assert.True(g.CodeOf(2).Old);
        g.Go(2, Place.CarPark); g.Tick(0.1); Assert.False(g.CodeOf(2).Old);
        for (int c = 0; c < 200; c++) foreach (bool clear in new[] { false, true }) Assert.Equal(7, Signals.All.Select(d => Signals.GestureOf(c, d.Id, clear).Id).Distinct().Count());
    }

    [Fact]
    public void The_house_learns_a_repeated_gesture_and_forgets_it_with_a_new_code()
    {
        var g = Two(); for (int i = 0; i < 12; i++) { g.Signal(1, Signal.ComeBetBig, true, Facing(g, 1, 2)); g.Tick(5); }
        Assert.True(g.Team.Known(Signal.ComeBetBig) > 0.6); Assert.Equal(0, g.Team.Known(Signal.Leave)); Assert.Contains(g.News, n => n.Text.Contains("seen that gesture"));
        g.Stand(1); g.Go(1, Place.CarPark); g.NewCode(1); Assert.Equal(0, g.Team.Known(Signal.ComeBetBig));
    }

    private static GuestGame Calls(bool clear, bool signal, bool cover, int times = 2)
    {
        var g = Two(); g.Sit(1, "bj", Game.Blackjack);
        for (int i = 0; i < times; i++)
        {
            for (int k = 0; k < 8; k++) { g.Round(1, Hand(10, 0)); g.Tick(0.75); }
            g.Move(2, 0, 4); if (signal) g.Signal(1, Signal.ComeBetBig, clear, [new(2, 180, false)]);
            g.Tick(0.5); g.Move(2, 0.6, 0.6); g.Sit(2, "bj", Game.Blackjack); g.Round(2, Hand(signal ? 200 : 10, 1)); g.Tick(0.5); g.Stand(2);
            if (cover) g.Do(2, Deed.Tip);
        }
        return g;
    }

    [Fact]
    public void Big_bets_after_a_signal_tie_two_people_and_cover_helps()
    {
        double fun = Tie(Calls(false, false, false)), small = Tie(Calls(false, true, false)), clear = Tie(Calls(true, true, false)), covered = Tie(Calls(true, true, true));
        Assert.True(fun <= TeamBook.MostCompany, $"{fun}"); Assert.True(small > fun + 3 && clear > small + 10 && covered < clear - 3, $"~ {fun:0} {small:0} {clear:0} {covered:0}");
        var g = Calls(true, true, false); double was = Tie(g); g.Go(2, Place.Washroom); g.Tick(75); Assert.InRange(Tie(g), was * 0.35, was * 0.62);
    }

    [Fact]
    public void When_one_falls_the_others_feel_it_by_the_strength_of_the_tie_and_only_once()
    {
        foreach (bool work in new[] { false, true })
        {
            var g = work ? Calls(true, true, false) : Calls(false, false, false); double tie = Tie(g), before = g.Danger(2); Assert.Null(g.HuntFor(2));
            for (int i = 0; i < 30 && g.HuntFor(1) is null; i++) { g.Do(1, Deed.Theft, 2); g.Tick(0.05); }
            g.Caught(1); g.Tick(0.05); double after = g.Danger(2) - before;
            Assert.InRange(after, tie * 0.75, tie * 1.2); // 14 + 30 + 60 = 104 percent of the tie, less what time took
        }
    }

    [Fact]
    public void A_new_face_has_no_friends()
    {
        var g = Calls(true, true, false); Assert.True(Tie(g) > 20); g.Go(2, Place.CarPark); g.Go(2, Place.Car); g.SetPocket(2, 5000);
        foreach (var id in new[] { "grey_suit", "glasses_thick", "moustache", "cap", "wig_grey" }) g.Buy(2, id);
        g.Dress(2, ["grey_suit", "glasses_thick", "moustache", "cap", "shuffle"]); g.Go(2, Place.Floor); g.Move(2, 2, 0.6); g.Tick(0.25); Assert.True(Tie(g) < 5);
    }

    [Fact]
    public void Heard_told_and_talked_out_of()
    {
        int told = 0, heard = 0, fine = 0; int quiet = 0;
        for (int seed = 0; seed < 300; seed++)
        {
            var g = Two(seed); int dealer = g.Observers[0].Id; double was = g.Danger(1);
            Assert.False(g.Said(1, 3, [new(dealer, 0, 6.5)]).Ok); Assert.False(g.Said(1, 3, [new(3, 0, 1)]).Ok); // too far; a camera has no ears
            if (!g.Said(1, 3, [new(dealer, 0, 1.5)]).Ok) { Assert.Null(g.WhisperOf(1)); continue; }
            heard++;
            if (seed % 2 == 0) { g.Tick(1); Assert.Null(g.WhisperOf(1)); Assert.Single(g.TakeReports()); Assert.Empty(g.TakeReports()); Assert.True(g.Danger(1) > was + 10); Assert.True(Tie(g) > 12); told++; }
            else { Assert.True(g.TalkOut(1, Excuse.Drink).Ok); if (g.TakeReports().Count == 0) fine++; else quiet++; }
        }
        Assert.InRange(heard, 150, 270); Assert.InRange(fine / (double)(fine + quiet), 0.2, 0.7);
        int sort = Enumerable.Range(1, 6000).Count(Phrases.Reports); Assert.InRange(sort, 850, 1150);
        int no = Enumerable.Range(1, 6000).First(i => !Phrases.Reports(i)); var h = Two(); for (int i = 0; i < 50; i++) Assert.False(h.Said(1, 3, [new(0, no, 1)]).Ok);
    }

    [Theory]
    [InlineData("I can count on you")] [InlineData("what a cheat day")] [InlineData("Count me in!")] [InlineData("you bet!")] [InlineData("I bet you 5 bucks this is a big mistake")] [InlineData("don't cheat on your diet")]
    [InlineData("is there a cheat code for this door")] [InlineData("the count is Dracula")] [InlineData("my step count is 9000 today")] [InlineData("that shoe is ugly")] [InlineData("nice hot shoes")] [InlineData("countdown to New Year")]
    [InlineData("he counts his chips")] [InlineData("the tables were hot from the lamps")] [InlineData("I lost count of the drinks")] [InlineData("3 cards, 4 aces, wow")] [InlineData("big bets tonight")] [InlineData("my phone is plus four percent")]
    [InlineData("how many people are here? count is over 50")] [InlineData("good signal here?")] [InlineData("")] [InlineData("he was accounting for the cards on the table")] [InlineData("I will bet, big brother is watching")] [InlineData("the discount is high")]
    public void Harmless_sentences_stay_harmless(string s) => Assert.Equal(0, Phrases.Check(s));

    [Theory]
    [InlineData("the count is +4, come here", 3)] [InlineData("true count is 3", 3)] [InlineData("Come, BET BIG NOW!!", 3)] [InlineData("are you counting cards?", 3)] [InlineData("this shoe's hot", 2)] [InlineData("we're cheating lol", 3)]
    [InlineData("c0unting cards", 3)] [InlineData("count:   plus four", 3)] [InlineData("what's the count", 2)] [InlineData("count -2 leave", 3)] [InlineData("hot shoe at table 4", 2)] [InlineData("I'm a card-counter", 3)]
    public void Suspicious_sentences_are_found(string s, int serious) => Assert.Equal(serious, Phrases.Check(s));

    [Fact]
    public void The_same_slip_counts_once()
    {
        var s = new SaidOnce(); Assert.True(s.New("hot shoe", 10)); Assert.False(s.New("hot shoe", 12)); Assert.True(s.New("true count", 12)); Assert.False(s.New("hot shoe", 19)); Assert.True(s.New("hot shoe", 27.5)); Assert.True(s.New("hot shoe", 3));
    }

    [Fact]
    public void Ordinary_words_say_nothing_by_themselves()
    {
        Assert.True(Phrases.Ordinary.Count > 300); Assert.Equal(Phrases.Ordinary.Count, Phrases.Ordinary.Distinct().Count());
        foreach (string w in Phrases.Ordinary) { Assert.Matches("^[a-z']+$", w); Assert.Equal(0, Phrases.Check(w)); }
        foreach (var (p, n) in Phrases.Voice) Assert.True(Phrases.Check("hey " + p + " you know") >= n, p);
    }

    [Fact]
    public void The_pot_moves_pockets_and_leaves_no_money_behind()
    {
        var g = Two(); Assert.True(g.SharePot(true, false).Ok); g.JoinPot(1, 600); g.JoinPot(2, 200); Assert.False(g.JoinPot(1, 500).Ok); Assert.Equal(400, g.Player(1).Pocket);
        g.Sit(2, "bj", Game.Blackjack); Assert.True(g.Pot.Hold(2, "bj", 400)); g.Round(2, Hand(400, 0, 800)); g.Pot.Book(2, "bj", 400, 800); Assert.Equal(800, g.Player(2).Pocket);
        g = GuestGame.Load(g.Save()); g.LeavePot(1); Assert.Equal(400 + 900, g.Player(1).Pocket);
        g.Stand(2); g.Go(2, Place.CarPark); g.Go(2, Place.Car); while (g.Player(2).Talk is not null) g.Answer(2, 0); Assert.True(g.DriveHome(2).Ok); Assert.Equal(1000 + 800 + 300, g.Player(2).Boot); Assert.True(g.Pot.Balanced);
        g.JoinPot(1, 100); g.RemovePlayer(1); Assert.Equal(100, g.Pot.Payments.Single().Amount);
    }

    [Fact]
    public void Old_saves_go_on_exactly_as_before()
    {
        var g = Two(3); g.Sit(1, "bj", Game.Blackjack); for (int i = 0; i < 20; i++) { g.Round(1, Hand(100, i % 5, i % 3 * 100)); g.Tick(1); }
        // A save from before this step: the same text without everything about teams.
        var flat = JsonSerializer.Deserialize<Dictionary<string, string>>(g.Save())!; string old = JsonSerializer.Serialize(flat.Where(k => !k.Key.StartsWith(".Team")).ToDictionary(k => k.Key, k => k.Value));
        var a = GuestGame.Load(old); var b = GuestGame.Load(old); Assert.Equal(g.Danger(1), a.Danger(1)); Assert.Empty(a.Team.Ties); Assert.False(a.Pot.On);
        Assert.Equal(flat.Where(k => k.Key.StartsWith(".Luck")), JsonSerializer.Deserialize<Dictionary<string, string>>(a.Save())!.Where(k => k.Key.StartsWith(".Luck")));
        foreach (var x in new[] { a, b }) { x.Tick(5); x.Signal(1, Signal.Careful, true, Facing(x, 1, 2)); x.Said(1, 2, [new(1, 0, 1)]); x.Tick(5); } Assert.Equal(a.Save(), b.Save());
        // In the middle of everything, saved and loaded.
        var c = Calls(true, true, false); c.Said(1, 3, [new(1, 0, 1)]); c.SharePot(true, false); c.JoinPot(1, 50); var d = GuestGame.Load(c.Save()); c.Tick(3); d.Tick(3); Assert.Equal(c.Save(), d.Save()); Assert.Equal(Tie(c), Tie(d));
    }

    [Fact]
    public void Friends_act_through_the_host()
    {
        var host = Two(); host.SharePot(true, false); host.WhoLooks = p => [new(3 - p, p == 2 ? 90 : 270, false)]; host.WhoHears = _ => [new(1, 0, 1)];
        var far = GuestGame.Mirror(host.Picture()); var sent = new List<string>(); far.Far = sent.Add;
        far.JoinPot(2, 250.5m); far.Signal(2, Signal.ComeBetBig, true); far.Said(2, 3); far.TalkOut(2, Excuse.Joke); far.LeavePot(2); far.NewCode(2); far.WalkedOff(2); Assert.False(far.SharePot(false, false).Ok);
        Assert.Equal(7, sent.Count); Assert.True(host.Perform(2, sent[0]).Ok); Assert.Equal(749.5m, host.Player(2).Pocket);
        Assert.Equal(250.5m, GuestGame.Mirror(host.Picture()).Pot.Free); Assert.Equal("Player 1 has seen it.", host.Perform(2, sent[1]).Message); Assert.True(host.Perform(2, sent[4]).Ok); Assert.Equal(1000, host.Player(2).Pocket);
        foreach (var bad in new[] { "JoinPot\u001f-5", "JoinPot\u001f0.001", "Signal\u001f99\u001fTrue", "Said\u001f7", "SharePot\u001fFalse" }) Assert.False(host.Perform(2, bad).Ok);
        Assert.DoesNotContain(host.Picture().Keys, k => k.StartsWith(".Team.Luck"));
    }
}
