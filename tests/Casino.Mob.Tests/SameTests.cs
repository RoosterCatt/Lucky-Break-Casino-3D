namespace Casino.Mob.Tests;

/// <summary>Two players, many evenings, everything that happens is written into one number. The same file run on the shared library without our changes must say the same (see same.sh).</summary>
public class SameTests(Xunit.Abstractions.ITestOutputHelper say)
{
    [Fact]
    public void The_story_goes_as_before()
    {
        ulong sum = 14695981039346656037; long n = 0;
        for (int seed = 1; seed <= 25; seed++)
        {
            var r = new Random(seed); var g = GuestGame.New(new Casino.Core.SeededRng(seed)); g.GetType().GetProperty("Teamwork")?.SetValue(g, false); for (int p = 1; p < 3; p++) { g.AddPlayer(p, "P" + p, 20000); g.Go(p, Place.Floor); g.Move(p, p, 0); } g.AddObserver(EyeKind.Camera, "Camera", .9, 0, 2, 180); g.AddObserver(EyeKind.PitBoss, "Boss", .8, 1, 2, 180);
            for (int i = 0; i < 900; i++)
            {
                int p = r.Next(1, 3); var me = g.Player(p); if (me.Talk != null) { if (g.Answers(p).Count > 0) g.Answer(p, r.Next(g.Answers(p).Count)); }
                else if (me.Place == Place.Floor) { string t = r.Next(2) == 0 ? "bj1" : "bj2"; g.Sit(p, t, Game.Blackjack); int stake = r.Next(1, 40) * 25; g.Round(p, new RoundSeen { PlotId = t, Game = Game.Blackjack, Stake = stake, OpeningBet = stake, Returned = r.Next(100) < 55 ? stake * 2 : 0, Count = r.Next(-3, 6) }); if (r.Next(9) == 0) g.Do(p, (Deed)r.Next(6)); if (r.Next(60) == 0) g.Go(p, Place.CarPark); if (g.HuntFor(p) != null && r.Next(3) == 0) g.Caught(p); }
                else g.Go(p, Place.Floor);
                g.Tick(.7); 
            }
            foreach (var (k, v) in System.Text.Json.JsonSerializer.Deserialize<SortedDictionary<string, string>>(g.Save())!) { if (k.StartsWith(".Team")) continue; n++; foreach (char c in k + v) sum = (sum ^ c) * 1099511628211; }
        }
        say.WriteLine($">> {sum:x} over {n} facts");
    }
}
