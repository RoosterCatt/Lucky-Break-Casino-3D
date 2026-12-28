using System.Runtime.CompilerServices;

namespace Casino.Mob.Tests;

public class HandTests
{
    /// <summary>The tests of signals, ties and whispers need them switched on; the game has them off.</summary>
    [ModuleInitializer] internal static void On() => GuestGame.TeamworkAtStart = true;

    [Fact]
    public void Without_teamwork_the_rest_of_the_library_changes_nothing()
    {
        string Evening(bool friendsBetTogether, bool old)
        {
            var g = GuestGame.New(new Casino.Core.SeededRng(5)); g.Teamwork = false;
            for (int i = 1; i < 3; i++) { g.AddPlayer(i, "P" + i, 5000); g.Go(i, Place.Floor); g.Move(i, i, 0); } g.AddObserver(EyeKind.Camera, "Camera", .9, 0, 2, 180);
            for (int i = 0; i < 200; i++) { g.Sit(1, "bj", Game.Blackjack); g.Round(1, new RoundSeen { PlotId = "bj", Game = Game.Blackjack, Stake = 100, OpeningBet = 100, Returned = i % 2 * 200 }); g.Do(2, Deed.Tip); if (!old) { Assert.False(g.Signal(2, Signal.Leave, true).Ok); Assert.False(g.Said(1, 3, [new Ear(0, 1, 1)]).Ok); Assert.False(g.NewCode(1).Ok); foreach (string act in new[] { "Signal\u001fLeave\u001f1", "NewCode", "Said\u001f3", "TalkOut\u001f0", "WalkedOff", "JoinPot\u001f50", "LeavePot" }) Assert.False(g.Perform(2, act).Ok); g.TalkedTogether(1, 2); } g.Tick(.3); }
            Assert.Empty(g.TiesOf(1)); Assert.Empty(g.TakeReports()); return g.Save();
        }
        Assert.Equal(Evening(true, true), Evening(true, false));
    }

    [Fact]
    public void Caught_loses_the_hand_and_the_rest_stays()
    {
        var b = TeamBankroll.New(); b.Switch(true, false); b.Join(1, "Ann", 600); b.Join(2, "Bob", 400); Assert.True(b.Hold(1, "hand", 700)); Assert.True(b.Hold(2, "hand", 100));
        b.Play(1, 200, 500); Assert.Equal(1000, b.HandOf(1)); b.Play(2, 50, 0); Assert.Equal(1250, b.Worth); Assert.Equal(750, b.PartOf(1)); Assert.Equal(-250, b.AtOnce()[1]); Assert.Equal(200, b.AtOnce()[2]); Assert.Equal(0, b.AtOnce(200)[2]);
        b.Book(1, "hand", 1000, 0); Assert.Equal(250, b.Worth); Assert.Equal(150, b.PartOf(1)); Assert.True(b.Balanced); Assert.Throws<InvalidOperationException>(() => b.Play(1, 1, 0));
    }

    /// <summary>Everything the app does with hands, in any order; the sum is counted from outside.</summary>
    [Fact]
    public void Hands_make_and_lose_no_cent()
    {
        for (int seed = 0; seed < 80; seed++)
        {
            var r = new Random(seed); var b = TeamBankroll.New(); b.Switch(true, false); var wallet = new decimal[5]; Array.Fill(wallet, 100_000m); decimal games = 0;
            for (int i = 0; i < 700; i++)
            {
                int p = r.Next(1, 5); decimal x = r.Next(1, 90_000) / 100m, h = b.HandOf(p);
                switch (r.Next(9))
                {
                    case 0: if (r.Next(3) == 0) x = 0; if (b.Join(p, "P", x).Ok) wallet[p] -= x; break;
                    case 1 or 2: b.Hold(p, "hand", Math.Min(x, b.Free)); break;
                    case 3: if (h > 0) b.Hold(p, "hand", -Math.Min(h, x)); break;
                    case 4 or 5 or 6: if (h > 0) { decimal s = Math.Min(h, x), back = r.Next(3) == 0 ? decimal.Truncate(s * 2.5m * 100) / 100 : 0; b.Play(p, s, back); games += back - s; } break;
                    case 7: if (r.Next(4) == 0 && b.Has(p)) { if (h > 0) b.Hold(p, "hand", -h); b.Leave(p); } else if (r.Next(6) == 0 && h > 0) { b.Book(p, "hand", h, 0); games -= h; } break;
                    default:
                        if (r.Next(4) != 0 || !b.Has(p)) break;
                        decimal t = b.AtOnce()[p]; Assert.True(b.AtOnce().Values.Where(v => v > 0).Sum() <= b.Free); Assert.Equal(b.Worth, b.Copy().Worth); Assert.Equal(0, b.Gone(p, t)); wallet[p] += h + t; break;
                }
                foreach (var y in b.Payments.ToList()) { wallet[y.Player] += y.Amount; b.Paid(y.Number); } wallet[0] += b.Rest();
                Assert.True(b.Balanced, $"seed {seed}, step {i}"); Assert.Equal(500_000m + games, wallet.Sum() + b.Free + b.OnTables);
            }
        }
    }
}

public class FarRoundTests
{
    /// <summary>The own wallet of a friend has booked the round already: at the host it must not move the pocket once more.</summary>
    [Fact]
    public void A_round_of_a_friend_moves_no_money_at_the_host()
    {
        var g = GuestGame.New(new Casino.Core.SeededRng(3)); for (int p = 1; p < 3; p++) { g.AddPlayer(p, "P" + p, 1000); g.Go(p, Place.Floor); } string sent = ""; var far = GuestGame.Load(g.Save()); far.Far = a => sent = a;
        far.Sit(2, "r1", Game.Roulette); g.Perform(2, sent); far.Round(2, new RoundSeen { PlotId = "r1", Game = Game.Roulette, Stake = 25, OpeningBet = 25, Returned = 0 }); Assert.True(g.Perform(2, sent).Ok); Assert.Equal(1000, g.Player(2).Pocket); Assert.Equal(-25, g.Player(2).WonHere);
    }

    [Fact]
    public void The_pot_opens_a_floor_as_long_as_it_is_there()
    {
        var f = FloorBook.New(); f.Own(1, 6000); Assert.Equal(1, f.Open); f.Pot = 11000; Assert.Equal(2, f.Open); Assert.Equal(6000, f.Highest); Assert.Equal(1, FloorBook.Load(f.Save()).Open); f.Pot = 0; Assert.Equal(1, f.Open);
    }
}
