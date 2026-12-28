namespace Casino.Mob.Tests;

public class DeskTests(Xunit.Abstractions.ITestOutputHelper say)
{
    /// <summary>A host and friends with wallets, and a line that loses everything while it is down.</summary>
    private sealed class World
    {
        public readonly PotDesk Desk = new(); public readonly Dictionary<int, PotHand> Hand = []; public readonly Dictionary<int, decimal> Wallet = [], Lying = []; public readonly HashSet<int> Down = []; public decimal Games, Start;
        public readonly Dictionary<int, Queue<string>> To = [], From = [];
        public void Come(int p, decimal money) { Wallet[p] = Wallet.GetValueOrDefault(p) + money; Start += money; Desk.Player(p, p == 1); Hand[p] = new PotHand(p, m => Wallet[p] += m); Lying[p] = 0; To[p] = new(); From[p] = new(); }
        public void Join(int p, decimal m) { if (Hand[p].Join("P" + p, m)) Wallet[p] -= m; }
        public void Beat(double dt = .1, Func<int, bool>? free = null)
        {
            foreach (int p in Hand.Keys.ToList())
            {
                var h = Hand[p]; Desk.Away(p, Down.Contains(p)); decimal had = h.Hand; h.Step(dt, Lying[p] == 0 && !Down.Contains(p) && (free?.Invoke(p) ?? true), Lying[p] == 0); while (h.Words.Count > 0) if (h.Words.Dequeue().StartsWith("They took")) Games -= had;
                if (h.Out(dt, Lying[p], Wallet[p]) is { } m && !Down.Contains(p)) { if (p == 1) Desk.Hear(p, m); else { From[p].Enqueue(m); if (From[p].Count > 1) Desk.Hear(p, From[p].Dequeue()); } } else if (From[p].Count > 0) Desk.Hear(p, From[p].Dequeue());
            }
            Desk.Tick(dt);
            foreach (int p in Hand.Keys.ToList()) { if (To[p].Count > 0) Hand[p].Hear(To[p].Dequeue()); if (Desk.Out(p, dt) is { } m && !Down.Contains(p)) { if (p == 1) Hand[p].Hear(m); else To[p].Enqueue(m); } }
        }
        public void Cut(int p) { Down.Add(p); To[p].Clear(); From[p].Clear(); }
        public void Back(int p) { Down.Remove(p); Hand[p].Again(); }
        public void Leave(int p) { Desk.Gone(p); Wallet[p] += Hand[p].Home; Hand.Remove(p); Down.Remove(p); }
        public decimal All => Wallet.Values.Sum() + Desk.Pot.Worth + Desk.Pot.Bets.Sum(b => b.Claims.Sum(c => c.Stake)) + Hand.Values.Sum(h => h.OnTheWay(Desk));
        public void Calm(int n = 40) { for (int i = 0; i < n; i++) Beat(.1, _ => false); }
        public void Play(int p, decimal stake, decimal back) { if (Hand[p].In) Assert.True(Hand[p].Round(stake, back)); else Wallet[p] += back - stake; Games += back - stake; }
        public void Same() => Assert.Equal(Start + Games, All);
    }

    [Fact]
    public void An_evening_with_two()
    {
        var w = new World(); w.Come(1, 5000); w.Come(2, 3000); w.Calm(); Assert.False(w.Hand[2].Page.On); Assert.False(w.Hand[2].Join("x", 5));
        w.Lying[2] = 10; w.Calm(); Assert.False(w.Desk.Switch(true, false).Ok); w.Lying[2] = 0; w.Calm(); Assert.True(w.Desk.Switch(true, false).Ok); w.Calm(); Assert.True(w.Hand[2].Page.On);
        w.Join(1, 1000); w.Join(2, 1000); for (int i = 0; i < 60; i++) w.Beat(); Assert.Equal(1000, w.Hand[1].Hand); Assert.Equal(1000, w.Hand[2].Hand); Assert.Equal(4000, w.Wallet[1]); w.Same();
        w.Play(2, 500, 0); w.Play(1, 100, 400); w.Calm(); w.Same(); Assert.Equal(1800, w.Hand[1].Page.Worth); Assert.Equal(900, w.Hand[2].Page.Of(2)!.Part); Assert.Equal(2000, w.Desk.OwnMoney(2));
        // all for one: the others put back what is too much, or keep theirs
        w.Hand[2].Carry(0); w.Hand[1].Carry(3); for (int i = 0; i < 80; i++) w.Beat(); w.Same(); Assert.Equal(90, w.Hand[2].Hand); Assert.Equal(1710, w.Hand[1].Hand);
        // caught: what is in the hand is gone, the rest stays
        w.Desk.Caught(1); for (int i = 0; i < 30; i++) w.Beat(.1, _ => false); Assert.Equal(0, w.Hand[1].Hand); Assert.Equal(90, w.Desk.Pot.Worth); w.Same();
        // off: refused while a bet lies, then everybody is paid
        w.Lying[2] = 5; w.Calm(5); Assert.False(w.Desk.Switch(false, false).Ok); w.Lying[2] = 0; w.Calm(5); Assert.True(w.Desk.Switch(false, false).Ok); for (int i = 0; i < 40; i++) w.Beat();
        Assert.False(w.Desk.On); Assert.False(w.Hand[1].In); Assert.False(w.Hand[2].In); Assert.Equal(2045, w.Wallet[2]); w.Same(); Assert.Equal(0, w.Desk.Pot.Worth); Assert.Null(w.Desk.OwnMoney(2));
    }

    [Fact]
    public void The_line_breaks_in_a_round_and_comes_back_or_not()
    {
        foreach (bool back in new[] { true, false })
        {
            var w = new World(); w.Come(1, 5000); w.Come(2, 3000); w.Calm(); w.Desk.Switch(true, false); w.Calm(); w.Join(1, 1000); w.Join(2, 1000); for (int i = 0; i < 60; i++) w.Beat();
            w.Lying[2] = 200; w.Calm(5); w.Cut(2); w.Calm(); w.Play(2, 200, 700); w.Lying[2] = 0; w.Calm(); w.Hand[1].Carry(3); for (int i = 0; i < 60; i++) w.Beat();
            if (back) { w.Back(2); for (int i = 0; i < 60; i++) w.Beat(); w.Same(); Assert.Equal(2500, w.Desk.Pot.Worth); } else { w.Leave(2); Assert.Equal(3500, w.Wallet[2]); for (int i = 0; i < 60; i++) w.Beat(); w.Same(); Assert.Equal(1000, w.Hand[1].Hand); Assert.Equal(1000, w.Desk.Rest(1)); }
            Assert.Equal(0, w.Desk.Wrong);
        }
    }

    /// <summary>The others carry nearly everything when a player is gone without leaving the pot: what they carry cannot be asked back, it stays with them. Leaving in order gives all of it. No cent is lost in both cases.</summary>
    [Fact]
    public void Gone_while_the_others_carry_it()
    {
        foreach (bool order in new[] { true, false })
        {
            var w = new World(); w.Come(1, 4000); w.Come(2, 5000); w.Calm(); w.Desk.Switch(true, false); w.Calm(); w.Join(1, 4000); w.Join(2, 5000); w.Hand[2].Carry(0); w.Hand[1].Carry(3); for (int i = 0; i < 80; i++) w.Beat();
            Assert.Equal(500, w.Hand[2].Hand); Assert.Equal(8500, w.Hand[1].Hand); Assert.Equal(500, w.Hand[2].Home); if (order) w.Hand[2].Leave(); for (int i = 0; i < 80; i++) w.Beat(); w.Leave(2); w.Same(); Assert.Equal(order ? 5000 : 500, w.Wallet[2]); Assert.Equal(order ? 4000 : 8500, w.Desk.Pot.Worth); Assert.Equal(0, w.Desk.Wrong);
        }
    }

    /// <summary>The host has what the friend did, but its answer never arrives: the friend goes home with the money that was put in or put back, and the pot must not keep it as well.</summary>
    [Fact]
    public void The_line_breaks_before_the_answer()
    {
        foreach (string what in new[] { "join", "join late", "give", "all lost" })
        {
            var w = new World(); w.Come(1, 5000); w.Come(2, 3000); w.Calm(); w.Desk.Switch(true, false); w.Calm(); w.Join(1, 1000); for (int i = 0; i < 30; i++) w.Beat();
            if (what != "join") { w.Join(2, 1000); for (int i = 0; i < 60; i++) w.Beat(); } if (what == "all lost") { w.Hand[1].Carry(0); w.Hand[2].Carry(3); for (int i = 0; i < 60; i++) w.Beat(); }
            if (what.StartsWith("join")) w.Join(2, 500); else if (what == "give") { w.Hand[2].Carry(0); w.Hand[2].Step(.1, true, true); } else w.Play(2, w.Hand[2].Hand, 0);
            w.Desk.Hear(2, w.Hand[2].Out(.1, 0, w.Wallet[2])!); w.Same(); w.Cut(2); w.Leave(2); for (int i = 0; i < 60; i++) w.Beat(); w.Same(); Assert.Equal(0, w.Desk.Wrong); Assert.Equal(w.Start + w.Games - w.Wallet.Values.Sum(), w.Desk.Rest(1));
        }
    }

    /// <summary>User, 2026-12-28: anyone can join, also with an empty wallet. That one plays with what is free, and owns nothing of it.</summary>
    [Fact]
    public void Somebody_without_money_plays_along()
    {
        foreach (bool line in new[] { true, false })
        {
            var w = new World(); w.Come(1, 1000); w.Come(2, 0); w.Calm(); w.Desk.Switch(true, false); w.Calm(); w.Join(1, 1000); w.Join(2, 0); Assert.True(w.Hand[2].In); Assert.False(w.Hand[2].Join("x", 0)); for (int i = 0; i < 60; i++) w.Beat();
            Assert.Equal(0, w.Hand[2].Hand); /* the first one carries it all */ w.Hand[1].Carry(0); for (int i = 0; i < 60; i++) w.Beat(); Assert.Equal(500, w.Hand[2].Hand); Assert.Equal(0, w.Hand[2].Page.Of(2)!.Part); w.Same();
            w.Play(2, 500, 1500); for (int i = 0; i < 60; i++) w.Beat(); w.Same(); Assert.Equal(2000, w.Hand[1].Page.Of(1)!.Part); Assert.Equal(0, w.Hand[2].Home);
            if (line) { w.Hand[2].Leave(); for (int i = 0; i < 60; i++) w.Beat(); Assert.False(w.Hand[2].In); } else { w.Cut(2); w.Leave(2); for (int i = 0; i < 60; i++) w.Beat(); }
            Assert.Equal(0, w.Wallet[2]); w.Same(); Assert.Equal(2000, w.Desk.Pot.PartOf(1)); Assert.Equal(0, w.Desk.Wrong); w.Desk.Switch(false, false); for (int i = 0; i < 60; i++) w.Beat(); Assert.Equal(2000, w.Wallet[1]); w.Same();
        }
    }

    /// <summary>The only one who owned the pot is gone for good, and a player without a share carries what is left: it stays there, and new money does not swallow it.</summary>
    [Fact]
    public void Money_without_an_owner_stays_with_those_who_are_there()
    {
        var w = new World(); w.Come(1, 100); w.Come(2, 1000); w.Calm(); w.Desk.Switch(true, false); w.Calm(); w.Join(2, 1000); w.Hand[2].Carry(0); w.Join(1, 0); w.Hand[1].Carry(3); for (int i = 0; i < 60; i++) w.Beat(); Assert.Equal(900, w.Hand[1].Hand);
        w.Cut(2); w.Leave(2); for (int i = 0; i < 60; i++) w.Beat(); w.Same(); Assert.Equal(w.Desk.Pot.Worth, w.Desk.Pot.PartOf(1)); Assert.Equal(900, w.Desk.Pot.Worth); w.Join(1, 100); for (int i = 0; i < 60; i++) w.Beat(); w.Desk.Switch(false, false); for (int i = 0; i < 60; i++) w.Beat(); Assert.Equal(1000, w.Wallet[1]); w.Same(); Assert.Equal(0, w.Desk.Wrong);
    }

    /// <summary>Anything in any order: rounds, joins, levels, leaving, being caught, the switch, lines that break for a while or for good, and the host's own end.</summary>
    [Fact]
    public void No_cent_appears_or_vanishes()
    {
        int cuts = 0, unclear = 0, untold = 0; decimal worst = 0; var off = new List<decimal>(); /* more than 0: money vanished */
        for (int seed = 0; seed < 1000; seed++)
        {
            var r = new Random(seed); var w = new World(); for (int p = 1; p < 5; p++) w.Come(p, 10000); w.Calm(); bool exact = true;
            for (int i = 0; i < 1500; i++)
            {
                int p = r.Next(1, 5); if (!w.Hand.TryGetValue(p, out var h)) { if (r.Next(50) == 0) { w.Come(p, 0); } else { w.Beat(); continue; } h = w.Hand[p]; }
                bool up = !w.Down.Contains(p);
                switch (r.Next(20))
                {
                    case 0: if (up && w.Lying[p] == 0) w.Join(p, Math.Min(w.Wallet[p], r.Next(3) == 0 ? 0 : r.Next(1, 200000) / 100m)); break;
                    case 1: h.Carry(r.Next(4)); break;
                    case 2: if (r.Next(4) == 0 && w.Lying[p] == 0) h.Leave(); break;
                    case 3: if (p == 1) w.Desk.Switch(r.Next(3) > 0, false); break;
                    case 4: if (r.Next(3) == 0) w.Desk.Caught(p); break;
                    case 5: if (p > 1 && up && r.Next(2) == 0) w.Cut(p); else if (!up && r.Next(3) > 0) w.Back(p); break;
                    case 6:
                        if (p == 1 || r.Next(4) > 0) break; cuts++; if (up) w.Cut(p); if (w.Lying[p] > 0) { w.Play(p, w.Lying[p], 0); w.Lying[p] = 0; }
                        w.Same(); bool unclear_ = h.Unclear(w.Desk), untold_ = h.Untold || w.Desk.Short(p); w.Leave(p); decimal diff = w.Start + w.Games - w.All; if (diff != 0) { Assert.True(unclear_ || untold_, $"seed {seed} step {i}: {diff} without a reason"); if (unclear_) unclear++; else untold++; if (unclear_) off.Add(diff); if (unclear_) worst = Math.Max(worst, Math.Abs(diff)); w.Games -= diff; } break;
                    default:
                        if (w.Lying[p] > 0) { decimal back = r.Next(5) < 2 ? w.Lying[p] * r.Next(1, 7) / 2 : 0; w.Play(p, w.Lying[p], Math.Floor(back * 100) / 100); w.Lying[p] = 0; }
                        else if (up) { decimal can = h.In ? h.Hand : w.Wallet[p]; if (can >= 1) w.Lying[p] = Math.Min(can, r.Next(1, 40000) / 100m); } break;
                }
                if (w.Desk.Wrong > 0) Assert.Fail($"seed {seed} step {i}: {w.Desk.WhatWrong}"); w.Beat(r.NextDouble() * .4); if (w.Start + w.Games != w.All) Assert.Fail($"seed {seed} step {i} player {p}: {w.All - w.Start - w.Games}");
            }
            foreach (int p in w.Hand.Keys.ToList()) { if (w.Lying[p] > 0) { w.Play(p, w.Lying[p], 0); w.Lying[p] = 0; } if (w.Down.Contains(p)) w.Back(p); }
            w.Calm(200); w.Same();
            w.Desk.Switch(false, false); for (int i = 0; i < 300; i++) w.Beat(.1); w.Same(); Assert.True(w.Desk.Pot.Worth == 0, $"seed {seed}: {w.Desk.Pot.Free} free, on {w.Desk.On} closing {w.Desk.Closing} bets {w.Desk.AnyBets} " + string.Join(" / ", w.Hand.Select(x => $"{x.Key}: {x.Value.In} {x.Value.Leaving} hand {x.Value.Hand} desk {w.Desk.Pot.HandOf(x.Key)} settled {x.Value.Settled} recalled {x.Value.Recalled}"))); Assert.Equal(0, w.Desk.Wrong); Assert.True(w.Desk.Pot.Balanced);
        }
        say.WriteLine($">> {cuts} times gone for good, {untold} times chips of others lost after the break, {unclear} not clear, worst {worst}; money vanished {off.Count(d => d > 0)} times, {off.Where(d => d > 0).DefaultIfEmpty().Average():0.00} on average, appeared {off.Count(d => d < 0)} times, {off.Where(d => d < 0).DefaultIfEmpty().Average():0.00}; middle {off.Select(Math.Abs).OrderBy(d => d).ElementAtOrDefault(off.Count / 2)}");
    }
}
