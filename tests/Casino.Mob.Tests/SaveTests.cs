using Casino.Core;
using Xunit.Abstractions;

namespace Casino.Mob.Tests;

public class SaveTests(ITestOutputHelper log)
{
    /// <summary>A mixed evening for several players; every random choice comes from <paramref name="r"/>.</summary>
    private static void Step(GuestGame g, SeededRng r)
    {
        foreach (var p in g.Players.ToList())
        {
            int n = p.Number;
            if (p.Gone) continue;
            if (p.Talk is not null) { var a = g.Answers(n); g.Answer(n, a[r.Next(0, a.Count)].Index); continue; }
            if (g.HuntFor(n) is not null && r.NextDouble() < 0.3)
            {
                var open = Exits.All.Where(e => g.ExitProblem(n, e.Id) == "").ToList();
                if (open.Count > 0) { g.TryExit(n, open[r.Next(0, open.Count)].Id); continue; }
            }
            if (p.Place != Place.Floor) { g.Go(n, Place.Car); g.Dress(n, [p.Wardrobe[0]]); g.Go(n, Place.Floor); }
            g.Move(n, r.NextDouble() * 4 - 2, 0.6 + r.NextDouble());
            decimal stake = r.Next(1, 40) * 10;
            g.Round(n, new RoundSeen { Game = Game.Roulette, PlotId = "r", Stake = stake, Returned = r.NextDouble() < 0.62 ? stake * 2 : 0 });
            if (r.NextDouble() < 0.2) g.Do(n, (Deed)r.Next(0, Enum.GetValues<Deed>().Length));
        }
        g.Tick(0.7);
    }

    private static GuestGame Three(int seed) { var g = House.Open(seed); for (int i = 1; i <= 3; i++) House.Enter(g, i, 5000, 2000); return g; }

    [Fact]
    public void Saved_at_any_moment_it_goes_on_exactly_the_same()
    {
        int talks = 0, hunts = 0, graves = 0;
        for (int seed = 1; seed <= 40; seed++)
        {
            var a = Three(seed); var ra = new SeededRng(seed);
            int cut = 40 + seed * 5;
            for (int i = 0; i < cut; i++) Step(a, ra);
            // A third in the middle of a hunt, a third in the middle of a talk, the rest wherever they are.
            for (int i = 0; i < 400 && (seed % 3 == 0 && a.Hunts.Count == 0 || seed % 3 == 1 && a.Players.All(p => p.Talk is null)); i++)
            {
                if (a.Players.All(p => p.Gone)) { a = Three(seed + 1000 + i); }
                Step(a, ra);
            }
            talks += a.Players.Count(p => p.Talk is not null); hunts += a.Hunts.Count; graves += a.Graves.Count;
            string save = a.Save();
            var b = GuestGame.Load(save);
            Assert.Equal(save, b.Save());
            var r1 = new SeededRng(seed + 99); var r2 = new SeededRng(seed + 99);
            for (int i = 0; i < 80; i++) { Step(a, r1); Step(b, r2); }
            Assert.Equal(a.Save(), b.Save());
        }
        log.WriteLine($"saves: cut in {talks} talks, {hunts} hunts, {graves} graves");
        Assert.True(talks > 8 && hunts > 8);
    }

    [Fact]
    public void The_same_seed_gives_the_same_evening_and_another_seed_another()
    {
        string Run(int seed) { var g = Three(seed); var r = new SeededRng(4); for (int i = 0; i < 150; i++) Step(g, r); return g.Save(); }
        Assert.Equal(Run(7), Run(7));
        Assert.NotEqual(Run(7), Run(8));
    }

    /// <summary>The promise to the player: the bar is what the messages say. Nothing moves in secret.</summary>
    [Fact]
    public void Every_move_of_the_bar_is_told()
    {
        double worst = 0; int told = 0;
        for (int seed = 1; seed <= 30; seed++)
        {
            var g = House.Open(seed); House.Enter(g, 1, 5000);
            var r = new SeededRng(seed);
            double sum = 0; int last = 0, file = g.Player(1).Person.DossierId;
            for (int i = 0; i < 90; i++)
            {
                Step(g, r);
                var p = g.Player(1);
                if (file == 0) file = p.Person.DossierId;
                if (p.Person.DossierId != file || p.Talk is not null || p.Gone) break;
                foreach (var n in g.News.Where(n => n.Number > last)) { sum += n.Delta; if (n.Delta != 0) { told++; Assert.NotEqual("", n.Text); } }
                last = g.News.Count == 0 ? last : g.News[^1].Number;
                if (Math.Abs(sum - g.Danger(1)) > worst + 4) log.WriteLine($"  gap seed {seed} step {i}: told {sum:0.0} is {g.Danger(1):0.0}: " + string.Join(" / ", g.News.TakeLast(5).Select(n => n.Player + " " + n.Delta.ToString("0.0") + " " + n.Text)));
                worst = Math.Max(worst, Math.Abs(sum - g.Danger(1)));
            }
        }
        log.WriteLine($"bar: {told} told changes, never more than {worst:0.0} points untold");
        Assert.True(told > 200);
        Assert.True(worst < 6);
    }

    [Fact]
    public void One_players_deeds_do_not_heat_another()
    {
        var g = House.Open(5); House.Enter(g, 1); House.Enter(g, 2);
        for (int i = 0; i < 6; i++) { g.Do(1, Deed.Fight); g.Tick(0.2); }
        Assert.True(g.Danger(1) > 30);
        Assert.True(g.Danger(2) < 10);
    }

    [Fact]
    public void A_quiet_house_buries_nobody()
    {
        for (int seed = 1; seed <= 25; seed++)
        {
            var g = House.Open(seed, HouseTemper.Quiet); House.Enter(g, 1, 5000);
            var r = new SeededRng(seed);
            for (int i = 0; i < 250; i++) Step(g, r);
            Assert.Empty(g.Graves);
        }
    }

    [Fact]
    public void Every_exit_can_be_opened_and_says_why_when_not()
    {
        Assert.Equal(Exits.All.Count, Exits.All.Select(e => e.Id).Distinct().Count());
        var g = House.Open(3); House.Enter(g, 1, 5000);
        int open = Exits.All.Count(e => g.ExitProblem(1, e.Id) == "");
        Assert.True(open >= 2);
        foreach (var e in Exits.All) if (g.ExitProblem(1, e.Id) == "") Assert.InRange(g.ExitChance(1, e.Id), 0.02, 1);
        log.WriteLine($"exits: {Exits.All.Count}, open to a stranger {open}");
    }
}

public class CatTests(ITestOutputHelper log)
{
    private static CatAndMouse Match(int seed, int runners = 2)
    {
        var m = CatAndMouse.New(new SeededRng(seed), 10);
        m.Join(1, "Cat", Side.Mob);
        for (int i = 0; i < runners; i++) m.Join(2 + i, "Mouse " + i, Side.Runners);
        for (int i = 0; i < 4; i++) m.AddObserver(EyeKind.Camera, "Camera " + i, 0.7, i < 2 ? -12 : 12, i % 2 == 0 ? -12 : 12, i switch { 0 => 45, 1 => 135, 2 => 315, _ => 225 });
        m.AddObserver(EyeKind.PitBoss, "Hale", 0.7, 0, -6, 0);
        m.AddObserver(EyeKind.Scout, "Bell", 0.7, 4, 4, 200);
        Assert.True(m.Start().Ok);
        return m;
    }

    /// <summary>Simple mice (win, pick up, carry out at a personal greed) and a cat that taps the hottest face after a while.</summary>
    private static void Half(CatAndMouse m, SeededRng r, double nerve)
    {
        int half = m.Half;
        foreach (var p in m.Players.Where(p => p.Side == Side.Runners)) m.Dress(p.Number, r.NextDouble() < 0.5 ? ["grey_suit", "glasses_wire"] : ["cardigan", "wig_grey"]);
        for (int i = 0; i < 400 && m.Half == half && m.Phase is MatchPhase.Dressing or MatchPhase.Running; i++)
        {
            m.Tick(0.1);
            if (m.Phase != MatchPhase.Running) continue;
            foreach (var p in m.Players.Where(p => p.Side == Side.Runners && !p.Out).ToList())
            {
                if (i % 10 == 0) m.Move(p.Number, r.NextDouble() * 24 - 12, r.NextDouble() * 24 - 12);
                if (r.NextDouble() < 0.06) m.PickUp(p.Number);
                if (r.NextDouble() < 0.1) m.Round(p.Number, new RoundSeen { Game = Game.Roulette, PlotId = "r", Stake = 100, Returned = r.NextDouble() < 0.48 ? 200 : 0 });
                if (p.Carried >= 500 && r.NextDouble() < 0.15) m.CarryOut(p.Number);
                if (m.Phase != MatchPhase.Running) return;
            }
            foreach (var c in m.Players.Where(p => p.Side == Side.Mob).ToList())
            {
                var v = m.ViewFor(c.Number);
                if (v.Faces.Count > 0 && v.Faces[0].Danger > nerve && r.NextDouble() < 0.2) m.Accuse(c.Number, v.Faces[0].Face);
                if (m.Phase != MatchPhase.Running) return;
            }
        }
    }

    [Fact]
    public void Both_sides_win_often_enough()
    {
        int n = 200, goal = 0, found = 0, wrong = 0; decimal out_ = 0;
        for (int s = 1; s <= n; s++)
        {
            var m = Match(s); var r = new SeededRng(s);
            decimal before = m.Goal;
            Half(m, r, 15);
            Assert.Equal(MatchPhase.BetweenHalves, m.Phase);
            var v = m.ViewFor(1);
            out_ += v.ScoreA; if (v.ScoreA >= m.Goal) goal++;
            found += m.Players.Count(p => p.Out); wrong += m.Player(1).Accusations;
            Assert.True(m.ChangeSides([2]).Ok);
            Half(m, r, 15);
            Assert.Equal(MatchPhase.Over, m.Phase);
        }
        log.WriteLine($"cat and mouse, {n} matches: goal reached {goal * 100 / n} %, found {found / 2.0 / n:P0} of mice, wrong taps {(double)wrong / n:0.0}, out {out_ / n:0}");
        Assert.InRange(goal * 100 / n, 15, 85);
    }

    [Fact]
    public void The_view_never_gives_a_player_away()
    {
        for (int s = 1; s <= 30; s++)
        {
            var m = Match(s); m.Tick(3);
            for (int i = 0; i < 20; i++) m.Tick(0.1);
            var cat = m.ViewFor(1); var mouse = m.ViewFor(2);
            Assert.All(cat.Own, p => Assert.Equal(Side.Mob, p.Side));
            Assert.All(mouse.Own, p => Assert.Equal(Side.Runners, p.Side));
            Assert.Empty(mouse.Faces);
            Assert.All(cat.Faces, f => Assert.InRange(f.Face, 100, 999));
        }
    }

    [Fact]
    public void A_match_saves_in_the_middle()
    {
        var a = Match(4); a.Tick(4);
        var b = CatAndMouse.Load(a.Save());
        Half(a, new SeededRng(1), 15); Half(b, new SeededRng(1), 15);
        Assert.Equal(a.Save(), b.Save());
    }

    [Fact]
    public void Three_wrong_shoulders_and_the_cat_only_watches()
    {
        var m = Match(6); m.Tick(2);
        for (int i = 0; i < 3; i++) { Assert.False(m.AccuseFigure(1, 0).Ok); m.Tick(1); }
        decimal goal = m.Goal;
        Assert.False(m.AccuseFigure(1, 2).Ok);
        Assert.False(m.Player(2).Out);
        Assert.Equal(goal, m.Goal);
    }
}
