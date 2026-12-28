using Casino.Core;
using Xunit.Abstractions;

namespace Casino.Mob.Tests;

internal enum Boss { Patient, Hard, Absent }

internal sealed class BossBot(FamilyGame g, StandInHouse house, int seed, Boss style)
{
    private readonly SeededRng _rng = new(seed);

    public void Day()
    {
        Cards();
        if (style != Boss.Absent) Shop();
        Assert.True(g.OpenNight().Ok);
        for (int i = 0; i < 36 && g.Ending == FamilyEnding.None; i++)
        {
            g.Tick(30); Cards();
            if (style != Boss.Absent) Floor();
        }
        house.Day(_rng.NextDouble() * 2 - 1);
        if (g.RaidWarning == g.Day && style == Boss.Patient) g.TidyUp(1);
        if (g.DaysToEnvelope == 0)
        {
            decimal want = style == Boss.Absent ? g.EnvelopeAsked : g.EnvelopeAsked * 1.02m;
            if (house.Cash > 1) g.FillEnvelope(1, Math.Min(Math.Floor(house.Cash), want));
        }
        if (style == Boss.Hard && house.Cash > 30000) g.Skim(1, 1500);
        g.CloseNight();
        Cards();
    }

    private void Shop()
    {
        int Count(SoldierRole r) => g.People.Count(p => p.Role == r);
        foreach (var c in g.Candidates.ToList())
            if (c.Skill >= 3 && c.TraitIndex != 6 && (c.Role == SoldierRole.Scout && Count(c.Role) < 2 || c.Role == SoldierRole.CameraOperator && Count(c.Role) < 1 || c.Role == SoldierRole.PitBoss && Count(c.Role) < 1
                || c.Role == SoldierRole.Guard && Count(c.Role) < 2 || c.Role == SoldierRole.Fixer && Count(c.Role) < 1)) g.Hire(1, c.Id);
        foreach (var gear in new[] { Gear.MoreCameras, Gear.FaceFiles, Gear.DoorPhotos, Gear.ShuffleMachines, Gear.MarkedChips, Gear.TableScale, Gear.TurningCameras, Gear.TimeLock, Gear.QuietLine })
            if (!g.Owns(gear) && house.Cash > FamilyGame.Of(gear).Price + 25000) { g.Buy(1, gear); break; }
        if (g.Day > 8) foreach (var v in style == Boss.Hard ? [Venture.BackRoomGame, Venture.Laundry, Venture.SecondFloor, Venture.StreetParking] : new[] { Venture.BackRoomGame, Venture.CharityBall, Venture.Politician })
            if (!g.Runs(v) && house.Cash > FamilyGame.Of(v).Price + 25000) g.Start(1, v);
        if (g.Heist is not null) foreach (var p in g.People.Where(p => p.Role == SoldierRole.Guard)) g.GuardVault(1, p.Id, true);
    }

    private void Floor()
    {
        foreach (var v in g.Visitors.Where(v => v.Here).ToList())
        {
            double e = g.Evidence(v.Id);
            if (style == Boss.Patient)
            {
                if (v.Proven || e >= 58) g.Do(1, v.Id, v.Proven || e > 75 ? Measure.BackRoom : Measure.Bar);
                else if (e >= 30 && _rng.NextDouble() < 0.4) g.Do(1, v.Id, v.Game == Game.Blackjack ? Measure.Drinks : Measure.Trap);
            }
            else if (e >= 22) g.Do(1, v.Id, _rng.NextDouble() < 0.12 ? Measure.Drive : Measure.BackRoom);
        }
        var hot = g.Visitors.Where(v => v.Here).OrderByDescending(v => g.Evidence(v.Id)).FirstOrDefault();
        if (hot is not null) foreach (var p in g.People.Where(p => p.Role == SoldierRole.Scout).Take(1)) g.Watch(1, p.Id, hot.Id);
    }

    private void Cards()
    {
        for (int i = 0; i < 10 && g.Card is { } c; i++)
        {
            if (c.Over) { g.CloseCard(1); continue; }
            var o = g.CardOptions;
            Assert.NotEmpty(o);
            Assert.True(g.AnswerCard(1, o[style == Boss.Absent ? 0 : _rng.Next(0, o.Count)].Index).Ok);
        }
    }
}

public class FamilyTests(ITestOutputHelper log)
{
    [Fact]
    public void Three_bosses_over_thirty_days()
    {
        const int runs = 60;
        var cash = new double[3]; var right = new double[3]; var wrong = new double[3]; var law = new double[3]; var dead = new int[3]; var losses = new double[3]; var respect = new double[3];
        foreach (var style in new[] { Boss.Patient, Boss.Hard, Boss.Absent })
        {
            int k = (int)style;
            var ends = new Dictionary<FamilyEnding, int>();
            double days = 0, drawer = 0, stars = 0;
            for (int s = 1; s <= runs; s++)
            {
                var house = new StandInHouse();
                var g = FamilyGame.New(new SeededRng(s), house);
                var bot = new BossBot(g, house, s * 31, style);
                while (g.Day <= 30 && g.Ending == FamilyEnding.None) bot.Day();
                ends[g.Ending] = ends.GetValueOrDefault(g.Ending) + 1;
                cash[k] += (double)house.Cash / runs; right[k] += (double)g.CaughtRight / runs; wrong[k] += (double)g.CaughtWrong / runs; law[k] += g.Law / runs; respect[k] += g.Respect / runs;
                losses[k] += (double)g.LossesToCheats / runs; days += g.Day / (double)runs; drawer += (double)g.Drawer / runs; stars += house.Stars / runs;
                if (g.Ending != FamilyEnding.None) dead[k]++;
            }
            log.WriteLine($"{style}: cash {cash[k]:0}, drawer {drawer:0}, stars {stars:0.0}, respect {respect[k]:0}, law {law[k]:0}, right {right[k]:0.0}, wrong {wrong[k]:0.0}, lost to cheats {losses[k]:0}, days {days:0.0}, ends {string.Join(", ", ends.Select(e => e.Key + " " + e.Value))}");
        }
        Assert.True(right[0] > wrong[0] * 3, "patience should mostly be right");
        Assert.True(wrong[1] > wrong[0], "haste should be wrong more often");
        Assert.True(law[1] > law[0]);
        Assert.True(cash[0] > cash[2]);
        Assert.True(dead[0] <= runs / 10);
    }

    [Fact]
    public void Every_card_can_be_finished_and_every_node_is_reached()
    {
        foreach (var card in FamilyTexts.Cards.Values)
        {
            var seen = new HashSet<string>();
            void Go(string id)
            {
                Assert.True(card.Nodes.ContainsKey(id), card.Id + ": " + id);
                if (!seen.Add(id)) return;
                var n = card.Nodes[id];
                Assert.NotEmpty(n.Texts);
                if (id == "open") Assert.Contains(n.Choices, c => c.Effects.TrueForAll(e => e.Verb != "cash")); // one way out for the poor
                foreach (var c in n.Choices) { Go(c.Next); Go(c.Fail); }
            }
            Go("open");
            Assert.Equal(card.Nodes.Count, seen.Count);
        }
        foreach (var (id, _, _) in FamilyTexts.Deck) Assert.True(FamilyTexts.Cards.ContainsKey(id), id);
    }

    [Fact]
    public void The_family_saves_in_the_middle_of_a_night_and_goes_on_the_same()
    {
        var h1 = new StandInHouse(); var g1 = FamilyGame.New(new SeededRng(8), h1);
        var bot = new BossBot(g1, h1, 5, Boss.Patient);
        for (int i = 0; i < 10; i++) bot.Day();
        g1.OpenNight(); g1.Tick(437);
        string save = g1.Save();
        var h2 = new StandInHouse { Cash = h1.Cash, Stars = h1.Stars, Mood = h1.Mood };
        var g2 = FamilyGame.Load(save, h2);
        Assert.Equal(save, g2.Save());
        g1.Tick(600); g1.CloseNight(); g2.Tick(600); g2.CloseNight();
        Assert.Equal(g1.Save(), g2.Save());
        Assert.Equal(h1.Cash, h2.Cash);
    }

    [Fact]
    public void An_open_card_survives_saving()
    {
        int cards = 0;
        for (int s = 1; s <= 20; s++)
        {
            var h1 = new StandInHouse(); var g1 = FamilyGame.New(new SeededRng(s), h1);
            for (int d = 0; d < 25 && g1.Card is null && g1.Ending == FamilyEnding.None; d++) { g1.OpenNight(); for (int i = 0; i < 90 && g1.Card is null; i++) g1.Tick(12); if (g1.Card is null) g1.CloseNight(); }
            if (g1.Card is not { Over: false }) continue;
            cards++;
            var h2 = new StandInHouse { Cash = h1.Cash, Stars = h1.Stars, Mood = h1.Mood };
            var g2 = FamilyGame.Load(g1.Save(), h2);
            int pick = g1.CardOptions[^1].Index;
            Assert.Equal(g1.AnswerCard(1, pick).Message, g2.AnswerCard(1, pick).Message);
            Assert.Equal(g1.Save(), g2.Save());
        }
        Assert.True(cards > 5);
    }

    [Fact]
    public void All_ways_out_can_be_taken()
    {
        foreach (var end in new[] { FamilyEnding.Sea, FamilyEnding.Honest, FamilyEnding.Chair, FamilyEnding.Desmond })
        {
            var h = new StandInHouse { Cash = 400000 };
            var g = FamilyGame.New(new SeededRng(3), h, fromChair: true);
            var text = g.Save();
            if (end == FamilyEnding.Sea) g.Skim(1, 60000);
            var flat = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(text)!;
            if (end is FamilyEnding.Chair or FamilyEnding.Desmond)
            {
                for (int i = 0; i < 8; i++) if (g.Candidates.Count > 0) g.Hire(1, g.Candidates[0].Id);
                flat = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(g.Save())!;
                flat[".Respect"] = "85"; flat[".Day"] = "22";
                int flags = int.Parse(flat[".Flags"]); flat[".Flags." + flags] = "desmondthree"; flat[".Flags"] = (flags + 1).ToString();
                foreach (string key in flat.Keys.Where(k => k.StartsWith(".People.") && k.EndsWith(".Loyalty")).ToList()) flat[key] = "80";
                g = FamilyGame.Load(System.Text.Json.JsonSerializer.Serialize(flat), h);
            }
            var r = g.Choose(1, end);
            Assert.True(r.Ok, end + ": " + r.Message);
            Assert.Equal(end, g.Ending);
            Assert.False(g.OpenNight().Ok);
        }
    }
}
