#define FAMILY
using Casino.Core;
using Casino.Manager;
using System.Security.Cryptography;
using System.Text;

namespace Casino.Manager.Tests;

public class FamilyDoorTests
{
    private static FloorPlan Plan => FloorPlan.FromWorldJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "world.json")));
    private static string Hash(string s) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)));
    private static ManagerGame House(int seed)
    {
        var g = ManagerGame.New(Plan, new SeededRng(seed));
        foreach (string id in new[] { "blackjack-1", "roulette-1", "slot-1", "slot-2", "slot-3" }) Assert.True(g.BuyGame(id).Ok);
        for (int i = 0; i < 2; i++) if (g.Candidates.FirstOrDefault(c => c.Role == StaffRole.Dealer) is { } d) g.Hire(d.Id);
        return g;
    }
    private static void Morning(ManagerGame g)
    {
        if (g.Phase == GamePhase.Closed) g.StartNextDay();
        foreach (var id in new[] { "blackjack-2", "baccarat-1", "craps-1" }) if (!g.Plot(id)!.Owned && g.Finance.Cash > 25000) g.BuyGame(id);
        while (g.Staff.Count(m => m.Role == StaffRole.Dealer) < g.Plots.Count(p => p.Owned && p.Kind != GameKind.Slot) + 1 && g.Candidates.FirstOrDefault(c => c.Role == StaffRole.Dealer) is { } d) g.Hire(d.Id);
        foreach (var r in new[] { StaffRole.Bartender, StaffRole.Cleaner }) if (g.Staff.All(m => m.Role != r) && g.Candidates.FirstOrDefault(c => c.Role == r) is { } n) g.Hire(n.Id);
        g.OpenDoors();
    }

    /// <summary>The same nights with and without the new doors: the hashes are written to a file and compared by check.sh.</summary>
    [Fact]
    public void SameSeedSameHouse()
    {
        var all = new StringBuilder();
        for (int seed = 1; seed <= 6; seed++)
        {
            var g = House(seed);
            for (int day = 0; day < 8 && g.Phase != GamePhase.Lost; day++) { Morning(g); while (g.Phase == GamePhase.Open) { if (g.PendingDecision is not null) g.Decide(0); g.Tick(.5); } }
            all.AppendLine(Hash(g.Save()) + " " + g.Finance.Cash);
        }
        foreach (string f in Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "saves"))) all.AppendLine(Path.GetFileName(f) + " " + Hash(ManagerGame.Load(File.ReadAllText(f), Plan).Save()));
        if (Environment.GetEnvironmentVariable("LBC_HASHES") is { } to) File.WriteAllText(to, all.ToString());
    }
#if FAMILY
    [Fact]
    public void AHeldChairStaysFree()
    {
        var g = House(3); Morning(g); int seat = g.HoldSeat("blackjack-1", 77); Assert.True(seat >= 0); Assert.Equal(seat, g.HoldSeat("blackjack-1", 77));
        for (int i = 0; i < 1000; i++) { if (g.PendingDecision is not null) g.Decide(0); g.Tick(.5); Assert.Equal(-77, g.Plot("blackjack-1")!.Seats[seat]); Assert.DoesNotContain(g.Guests, q => q.TargetPlotId == "blackjack-1" && q.Seat == seat); }
        g = ManagerGame.Load(g.Save(), Plan); Assert.Equal(-77, g.Plot("blackjack-1")!.Seats[seat]); g.FreeSeat(77); Assert.Equal(0, g.Plot("blackjack-1")!.Seats[seat]);
        Assert.Equal(-1, g.HoldSeat("craps-2", 5)); // not owned
    }

    [Fact]
    public void ALimitForTonightEndsByItself()
    {
        var g = House(4); Morning(g); decimal usual = g.Plot("blackjack-1")!.MaxBet; Assert.True(g.LimitForTonight("blackjack-1", .25).Ok); Assert.True(g.LimitForTonight("blackjack-1", .25).Ok); decimal low = g.Plot("blackjack-1")!.MaxBet; Assert.Equal(Math.Max(g.Plot("blackjack-1")!.MinBet, Math.Floor(usual / 4)), low);
        g = ManagerGame.Load(g.Save(), Plan); Assert.Equal(low, g.Plot("blackjack-1")!.MaxBet);
        while (g.Phase == GamePhase.Open) { if (g.PendingDecision is not null) g.Decide(1); g.Tick(.5); }
        Assert.Equal(usual, g.Plot("blackjack-1")!.MaxBet); Assert.False(g.LimitForTonight("blackjack-1", .25).Ok);
    }

    [Fact]
    public void MoodOfOneTable()
    {
        var g = House(5); Morning(g); while (!g.Guests.Any(q => q.State == GuestState.Playing && q.TargetPlotId == "blackjack-1") || !g.Guests.Any(q => q.State == GuestState.Playing && q.TargetPlotId != "blackjack-1")) { if (g.PendingDecision is not null) g.Decide(0); g.Tick(.5); }
        var before = g.Guests.ToDictionary(q => q.Id, q => q.Mood); g.ChangeMood("blackjack-1", MoodReason.Trouble, -4);
        foreach (var q in g.Guests) if (q.State == GuestState.Playing && q.TargetPlotId == "blackjack-1") Assert.True(q.Mood < before[q.Id]); else Assert.Equal(before[q.Id], q.Mood);
    }

    /// <summary>House and family together through the adapter of the game, 14 nights: saved and loaded in the middle of a night, no chair is still held in the morning.</summary>
    [Fact]
    public void FamilyNightsSaveAndLoad()
    {
        for (int seed = 1; seed <= 6; seed++)
        {
            var g = House(seed); var h = new Lbc.FamilyHouse(g); var f = Casino.Mob.FamilyGame.New(new SeededRng(seed + 100), h); int nights = 0;
            for (int day = 0; day < 8 && g.Phase != GamePhase.Lost; day++)
            {
                Card(f); Morning(g);
                while (g.Phase == GamePhase.Open)
                {
                    if (g.PendingDecision is not null) g.Decide(0); double m = g.Minute; g.Tick(.5);
                    if (day == 5 && Math.Abs(g.Minute - 500) < .3) { string a = g.Save(), b = f.Save(); g = ManagerGame.Load(a, Plan); h = new Lbc.FamilyHouse(g); f = Casino.Mob.FamilyGame.Load(b, h); h.Seat(f); Assert.Equal(a, g.Save()); Assert.Equal(b, f.Save()); }
                    if (h.Follow(f, g.Minute - m) != null) nights++; Card(f);
                }
                Assert.All(g.Plots, p => Assert.All(p.Seats, s => Assert.True(s >= 0)));
            }
            if (f.Ending == 0) Assert.Equal(g.Reports.Count, nights);
        }
    }

    /// <summary>What the family does to a new small house in 14 days: somebody who does not look loses a good part, somebody who watches does not, and one visitor alone never sinks a house.</summary>
    [Fact]
    public void FamilyBalance()
    {
        const int houses = 48; var all = new FamilyTrial[3, houses]; var plan = Plan;
        Parallel.For(0, houses * 3, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i => { var t = new FamilyTrial(plan, i / 3 + 1, (Care)(i % 3), false); t.Run(14); all[i % 3, i / 3] = t; });
        double Mean(Care c) => Enumerable.Range(0, houses).Average(i => (double)all[(int)c, i].G.Finance.Cash); int Broke(Care c) => Enumerable.Range(0, houses).Count(i => all[(int)c, i].BrokeOn > 0);
        double without = Mean(Care.NoFamily), none = Mean(Care.None), watchful = Mean(Care.Watchful); string said = $"without {without:0}, nobody looks {none:0}, watchful {watchful:0}, below zero {Broke(Care.NoFamily)} {Broke(Care.None)} {Broke(Care.Watchful)}";
        if (Environment.GetEnvironmentVariable("LBC_HASHES") is { } to) File.WriteAllText(to + ".balance", said + "\n");
        Assert.True(none > without * .3 && none < without * .8, said); Assert.True(watchful > without * .85, said); Assert.True(Broke(Care.Watchful) <= Broke(Care.NoFamily) + 1, said);
        for (int c = 1; c < 3; c++) for (int i = 0; i < houses; i++) Assert.True(all[c, i].WorstVisitor < 3000, "one visitor won " + all[c, i].WorstVisitor);
    }
    private static void Card(Casino.Mob.FamilyGame f) { while (f.Card is { } c) if (c.Over) f.CloseCard(1); else f.AnswerCard(1, f.CardOptions[0].Index); }
#endif
}
