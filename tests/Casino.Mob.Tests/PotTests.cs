namespace Casino.Mob.Tests;

public class PotTests
{
    private static TeamBankroll Open() { var b = TeamBankroll.New(); Assert.True(b.Switch(true, false).Ok); return b; }
    private static decimal Take(TeamBankroll b, int player) { decimal m = 0; foreach (var p in b.Payments.Where(p => p.Player == player).ToList()) { m += p.Amount; Assert.True(b.Paid(p.Number)); Assert.False(b.Paid(p.Number)); } return m; }

    [Fact]
    public void The_switch_waits_for_open_bets_and_the_same_money_is_bet_once()
    {
        var b = TeamBankroll.New();
        Assert.False(b.Join(1, "Ann", 100).Ok); Assert.False(b.Switch(true, true).Ok); Assert.True(b.Switch(true, false).Ok);
        Assert.False(b.Join(1, "Ann", 0.001m).Ok); Assert.False(b.Join(1, "Ann", -5).Ok);
        Assert.True(b.Join(1, "Ann", 100).Ok); Assert.True(b.Join(2, "Bob", 50).Ok);
        Assert.True(b.Hold(1, "bj", 100)); Assert.False(b.Hold(2, "roulette", 51)); Assert.True(b.Hold(2, "roulette", 50)); Assert.False(b.Hold(3, "bj", 0.01m));
        Assert.False(b.Switch(false, false).Ok);
        Assert.Equal(200, b.Book(1, "bj", 100, 200)); Assert.Throws<InvalidOperationException>(() => b.Book(1, "bj", 100, 200));
        Assert.True(b.Hold(2, "roulette", -20)); Assert.Equal(220, b.Free); Assert.Equal(30, b.OnTables);
        b.Book(2, "roulette", 30, 0);
        Assert.True(b.Switch(false, false).Ok);
        Assert.Equal(146.67m, Take(b, 1)); Assert.Equal(73.33m, Take(b, 2)); Assert.True(b.Balanced); Assert.Equal(0, b.Worth);
    }

    [Fact]
    public void Who_leaves_gets_the_share_now_and_the_open_bets_later()
    {
        var b = Open(); b.Join(1, "Ann", 300); b.Join(2, "Bob", 100); b.Hold(1, "bj", 200);
        Assert.True(b.Leave(2).Ok); Assert.Equal(50, Take(b, 2)); Assert.False(b.Hold(2, "x", 1));
        // Ann doubles with money that is only hers: Bob keeps a quarter of the first 200, not of all.
        Assert.True(b.Hold(1, "bj", 100));
        b = TeamBankroll.Load(b.Save());
        b.Book(1, "bj", 300, 600); Assert.Equal(100, Take(b, 2)); Assert.Equal(550, b.Free); Assert.True(b.Balanced);
    }

    [Fact]
    public void Late_players_buy_at_the_value_of_that_moment()
    {
        var b = Open(); b.Join(1, "Ann", 100); b.Hold(1, "bj", 100); b.Book(1, "bj", 100, 400);
        b.Join(2, "Bob", 100); Assert.Equal(20, b.View().Lines[1].Percent);
        b.Hold(2, "bj", 500); b.Book(2, "bj", 500, 1000); b.ShareOut(); Assert.Equal(800, Take(b, 1)); Assert.Equal(200, Take(b, 2));
        // Lost pot: the old shares are worth nothing, new money is only the new one's.
        b.Join(1, "Ann", 10); b.Hold(1, "bj", 10); b.Book(1, "bj", 10, 0); b.Join(2, "Bob", 7); b.ShareOut(); Assert.Equal(0, Take(b, 1)); Assert.Equal(7, Take(b, 2));
    }

    [Fact]
    public void Leftover_cents_have_an_order()
    {
        var b = Open(); for (int i = 1; i <= 3; i++) b.Join(i, "P" + i, 1); b.Hold(1, "bj", 1); b.Book(1, "bj", 1, 0); b.ShareOut();
        Assert.Equal(0.67m, Take(b, 1)); Assert.Equal(0.67m, Take(b, 2)); Assert.Equal(0.66m, Take(b, 3));
    }

    /// <summary>Counts from outside: every wallet, and what the tables took and gave, without asking the pot whether it is right.</summary>
    [Fact]
    public void Sixty_thousand_random_steps_make_and_lose_no_cent()
    {
        for (int seed = 0; seed < 60; seed++)
        {
            var r = new Random(seed); var b = Open(); var wallet = new decimal[6]; Array.Fill(wallet, 1_000_000m); decimal table = 0; var open = new Dictionary<(int, string), decimal>();
            for (int i = 0; i < 1000; i++)
            {
                int p = r.Next(1, 6); string t = "t" + r.Next(2); decimal cents = r.Next(1, r.Next(2) == 0 ? 50 : 500_000) / 100m; decimal have = open.GetValueOrDefault((p, t));
                switch (r.Next(9))
                {
                    case 0: if (r.Next(3) == 0) cents = 0; if (wallet[p] >= cents && b.Join(p, "P", cents).Ok) wallet[p] -= cents; break;
                    case 1: if (r.Next(3) == 0) b.Leave(p); break;
                    case 2 or 3 or 4: { decimal free = b.Free; bool ok = b.Hold(p, t, cents); Assert.Equal(b.Has(p) && cents <= free, ok); if (ok) { Assert.True(cents <= free); open[(p, t)] = have + cents; } break; }
                    case 5: if (have > 0) { decimal back = Math.Min(have, cents); Assert.True(b.Hold(p, t, -back)); open[(p, t)] = have - back; } break;
                    case 6 or 7: if (have > 0) { decimal st = r.Next(2) == 0 ? have : Math.Min(have, cents), ret = r.Next(2) == 0 ? 0 : st * 2.5m; ret = b.Book(p, t, st, ret); table += ret - st; open[(p, t)] = have - st; } break;
                    default: if (r.Next(20) == 0) b.ShareOut(); else if (r.Next(10) == 0) b = TeamBankroll.Load(b.Save()); break;
                }
                for (int q = 1; q < 6; q++) wallet[q] += Take(b, q);
                Assert.True(b.Balanced && b.Free >= 0); Assert.Equal(open.Values.Sum(), b.OnTables);
                Assert.Equal(5_000_000m + table, wallet.Skip(1).Sum() + b.Free + b.OnTables);
            }
            foreach (var (k, v) in open) if (v > 0) { b.Book(k.Item1, k.Item2, v, v); }
            b.ShareOut(); for (int q = 1; q < 6; q++) wallet[q] += Take(b, q);
            Assert.Equal(5_000_000m + table, wallet.Skip(1).Sum()); Assert.Equal(0, b.Free);
        }
    }
}
