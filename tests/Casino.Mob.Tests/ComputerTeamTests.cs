using Casino.Core;

namespace Casino.Mob.Tests;

/// <summary>The same rules without GuestGame, as the owner's side would use them: faces, eyes and a TeamBook.</summary>
public class ComputerTeamTests(Xunit.Abstractions.ITestOutputHelper output)
{
    [Fact]
    public void The_owners_eyes_find_a_clumsy_computer_team()
    {
        double Run(TeamStyle style, int seed)
        {
            var rng = new SeededRng(seed); var eye = new HouseEye(); var book = TeamBook.New(rng); var ai = new ComputerTeam(style, 10, 500, rng); var cards = new Tables(new SeededRng(seed + 5));
            var eyes = new List<Observer> { Observer.Make(EyeKind.Dealer, "Ann", 0.6, 0, -1, 0), Observer.Make(EyeKind.Camera, "Camera 4", 0.7, -5, -5, 45), Observer.Make(EyeKind.PitBoss, "Mr. Hale", 0.75, 3, -4, 330) };
            Suspect Make(int key, double x) { var s = new Suspect { Key = key, X = x, Z = 0.6 }; s.Look.Body = Body.From(rng); s.Look.Items.Add(new Worn { Id = "own_clothes" }); return s; }
            Suspect a = Make(1, 0), b = Make(2, 1); double sat = 0; bool here = false; double top = 0;
            for (int i = 0; i < 160; i++)
            {
                foreach (var s in new[] { a, b }) eye.Watch(s, eyes, 0.75, rng);
                TeamFace fa = new() { Who = a, Table = "t", Sat = i }, fb = new() { Who = b, Table = here ? "t" : "", Sat = sat }; TeamFace[] all = [fa, fb];
                void Play(TeamFace f, Func<double, decimal> bet) { var r = cards.Hand(bet, true, out _); if (eye.File(f.Who.DossierId) is { } d) { eye.Round(d, r, 0.6, 0.6, "Ann"); book.Bet(eye, f, r, 0.6, 0.6, all); } }
                Play(fa, _ => ai.SpotterBet); if (here) { Play(fb, ai.BigBet); sat += 0.75; }
                if (ai.Spot(cards.TrueCount, here) is { } sig) { book.Shown(eye, a, sig, ai.Clear, [b.DossierId], eyes, 0, out _); here = sig == Signal.ComeBetBig; sat = 0; }
                eye.Tick(0.75); book.Tick(eye, all, eyes, 0.75); top = Math.Max(top, book.Between(a.DossierId, b.DossierId)?.Strength ?? 0);
            }
            var again = TeamBook.Load(book.Save()); Assert.Equal(book.Save(), again.Save());
            return top;
        }
        double careful = Enumerable.Range(1, 30).Average(s => Run(TeamStyle.Careful, s)), clumsy = Enumerable.Range(1, 30).Average(s => Run(TeamStyle.Clumsy, s));
        Assert.True(clumsy > 40 && careful < clumsy - 8, $"~ {careful:0} {clumsy:0}");
    }

    [Fact]
    public void A_night_goes_by_and_the_pot_is_shared_out()
    {
        var g = House.Open(5); House.Enter(g, 1); House.Enter(g, 2); g.SharePot(true, false); g.JoinPot(1, 300); g.JoinPot(2, 700); g.Tick(3);
        for (int i = 0; i < 6; i++) { g.Signal(1, Signal.ComeBetBig, true, [new(2, 0, false)]); g.Tick(1); } double known = g.Team.Known(Signal.ComeBetBig); Assert.True(known > 0);
        double tie = g.TiesOf(1)[0].Strength; Assert.True(tie > 0); // came through the door together
        foreach (int i in new[] { 1, 2 }) { g.Go(i, Place.CarPark); g.Go(i, Place.Car); while (g.Player(i).Talk is not null) g.Answer(i, 0); Assert.True(g.DriveHome(i).Ok); }
        Assert.True(g.NextEvening().Ok); Assert.True(g.Pot.Balanced); Assert.Equal(0, g.Pot.Worth); Assert.True(g.Team.Known(Signal.ComeBetBig) < known);
        Assert.All(g.Players, p => Assert.InRange(p.Boot + p.Pocket, 1500, 2100)); Assert.All(g.Team.Ties, t => Assert.True(t.Strength < tie));
        GuestGame.Load(g.Save()).Tick(1);
    }

    [Fact]
    public void A_small_step_costs_little()
    {
        var g = House.Open(1); for (int i = 0; i < 40; i++) g.AddObserver(EyeKind.Camera, "C" + i, 0.7, i % 8 - 4, 5, 180);
        for (int i = 1; i <= 8; i++) { House.Enter(g, i); g.Move(i, i - 4, 0.6); } g.Tick(3); var w = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 6000; i++) g.Tick(1 / 3600.0); output.WriteLine($"~ 8 players, 49 eyes: {w.Elapsed.TotalMilliseconds / 6000:0.0000} ms a picture");
    }
}
