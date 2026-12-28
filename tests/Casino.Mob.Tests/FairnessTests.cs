using Casino.Core;
using Xunit.Abstractions;

namespace Casino.Mob.Tests;

public class FairnessTests(ITestOutputHelper log)
{
    /// <summary>One evening of three hours: rounds a guest really plays, always the same modest bet, no other tricks. Returns the highest stage.</summary>
    private static (Stage Top, double Bar, decimal Net) HonestEvening(Game game, int seed, int rounds)
    {
        var g = House.Open(seed);
        House.Enter(g, 1, 100000);
        var t = new Tables(new SeededRng(seed * 7 + 1));
        g.Sit(1, "bj", game);
        Stage top = Stage.Nobody;
        double bar = 0;
        decimal net = 0;
        double dt = 180.0 / rounds;
        for (int i = 0; i < rounds; i++)
        {
            var r = t.Play(game, 10);
            r.PlotId = "bj";
            net += r.Returned - r.Stake;
            g.Round(1, r);
            if (i % 4 == 0) g.Tick(dt * 4);
            if (g.Player(1).Talk is not null) Answer(g);
            if (g.Player(1).InviteMinutes > 0) g.AnswerInvite(1, true);
            top = (Stage)Math.Max((int)top, (int)g.StageOf(1)); bar = Math.Max(bar, g.Danger(1));
            if (g.HuntFor(1) is not null) break;
        }
        return (top, bar, net);
    }

    internal static void Answer(GuestGame g) { while (g.Player(1).Talk is not null) g.Answer(1, g.Answers(1)[0].Index); }

    [Theory]
    [InlineData(Game.Roulette, 240)] [InlineData(Game.Blackjack, 240)] [InlineData(Game.Baccarat, 240)] [InlineData(Game.Craps, 180)]
    [InlineData(Game.MoneyWheel, 200)] [InlineData(Game.Slot, 900)] [InlineData(Game.Keno, 180)] [InlineData(Game.Pazaak, 60)]
    public void Honest_guests_with_normal_bets_are_left_alone(Game game, int rounds)
    {
        const int evenings = 300;
        var reached = new int[5];
        double bars = 0;
        for (int s = 0; s < evenings; s++)
        {
            var (top, bar, _) = HonestEvening(game, s + 1, rounds);
            for (int k = 0; k <= (int)top; k++) reached[k]++;
            bars += bar;
        }
        log.WriteLine($"{game}: noticed {reached[1] * 100.0 / evenings:0.0} %, watched {reached[2] * 100.0 / evenings:0.0} %, pressed {reached[3] * 100.0 / evenings:0.0} %, hunted {reached[4] * 100.0 / evenings:0.0} %, average highest bar {bars / evenings:0.0}");
        Assert.True(reached[2] <= evenings * 0.03, "watched too often");
        Assert.True(reached[3] <= evenings * 0.01, "pressed too often");
        Assert.Equal(0, reached[4]);
    }
}
