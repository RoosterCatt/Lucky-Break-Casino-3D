using Casino.Core;
using Xunit.Abstractions;

namespace Casino.Mob.Tests;

internal enum Way { Careful, Greedy, Reckless }

/// <summary>Three people who count cards, with different ideas about how long luck should last.</summary>
internal sealed class Bot(GuestGame g, int seed, Way way)
{
    private readonly SeededRng _rng = new(seed);
    private readonly Tables _cards = new(new SeededRng(seed + 99));
    public Stage Top; public int Caught, Escaped, Hunts, Faces; public double FirstWatched = -1;
    private static readonly string[][] Looks = [["grey_suit", "glasses_wire", "briefcase"], ["cardigan", "shopping", "shuffle", "wig_grey"], ["tweed", "glasses_thick", "moustache"], ["overalls", "tool_box", "cap"]];

    public void Evening()
    {
        var p = g.Player(1);
        Talk();
        decimal bank = Math.Min(p.Boot, 1500);
        if (bank > 0) g.FromBoot(1, bank);
        if (way == Way.Careful) NewLook(p);
        g.Go(1, Place.Floor);
        double minutes = 0;
        while (minutes < 180 && !p.Gone && p.Pocket >= 25)
        {
            minutes += 6;
            if (p.PlotId.Length == 0 && p.Place == Place.Floor) { g.Move(1, 0, 0.6); g.Sit(1, "bj", Game.Blackjack, _cards.TrueCount); }
            for (int i = 0; i < 8 && p.Talk is null && p.Pocket >= 10 && g.HuntFor(1) is null; i++)
            {
                g.Round(1, _cards.Hand(c => Math.Clamp(Bet(c), 10, Math.Max(10, Math.Min(300, p.Pocket))), true, out _));
                g.Tick(0.75);
            }
            Top = (Stage)Math.Max((int)Top, (int)g.StageOf(1));
            if (FirstWatched < 0 && g.StageOf(1) >= Stage.Watched) FirstWatched = minutes;
            Talk();
            if (p.InviteMinutes > 0) { g.AnswerInvite(1, way != Way.Reckless); Talk(); }
            if (way == Way.Reckless) { if (_rng.NextDouble() < 0.08) g.Do(1, Deed.Fight); if (_rng.NextDouble() < 0.1) g.Do(1, Deed.Questions); if (_rng.NextDouble() < 0.1) g.Do(1, Deed.Drink); }
            if (way == Way.Careful && g.StageOf(1) >= Stage.Noticed) g.Do(1, _rng.NextDouble() < 0.5 ? Deed.Tip : Deed.SmallTalk);
            if (way == Way.Careful && (g.StageOf(1) >= Stage.Watched || p.Pocket > 3000)) { Change(p); minutes += 10; }
            if (g.HuntFor(1) is not null) Run(p);
        }
        Leave(p);
    }

    private decimal Bet(double count) => way switch
    {
        Way.Careful => count >= 2 ? 50 : count >= 1 ? 35 : 25,
        Way.Greedy => count >= 3 ? 300 : count >= 2 ? 200 : count >= 1 ? 75 : 20,
        _ => (decimal)(count >= 1 ? 300 : _rng.NextDouble() < 0.2 ? 250 : 50),
    };

    private void NewLook(MobPlayer p)
    {
        if (p.Place != Place.Car) return;
        var look = Looks[Faces++ % Looks.Length];
        foreach (string id in look) if (!p.Wardrobe.Contains(id) && Disguises.Item(id).Price > 0 && p.Pocket + p.Boot > 1200) g.Buy(1, id);
        var wear = look.Where(id => p.Wardrobe.Contains(id) || Disguises.Item(id) is { Price: 0, Part: Part.Walk }).ToList();
        if (!wear.Exists(id => Disguises.Item(id).Part == Part.Clothes)) wear.Add("own_clothes");
        Assert.True(g.Dress(1, wear).Ok);
    }

    private void Change(MobPlayer p)
    {
        g.Stand(1);
        if (!g.Go(1, Place.CarPark).Ok) return;
        g.Go(1, Place.Car); Talk();
        if (p.Gone) return;
        if (p.Pocket > 1500) g.ToBoot(1, p.Pocket - 1500);
        NewLook(p);
        g.Tick(8); Talk();
        g.Go(1, Place.Floor); g.Move(1, 0, 0.6);
    }

    private void Run(MobPlayer p)
    {
        Hunts++;
        string best = Exits.All.Where(e => g.ExitProblem(1, e.Id) == "").OrderByDescending(e => g.ExitChance(1, e.Id)).First().Id;
        if (way == Way.Reckless) best = "main_door";
        g.TryExit(1, best);
        if (p.Talk is not null) { Caught++; Talk(); }
        for (int i = 0; i < 40 && g.HuntFor(1) is { } h; i++)
        {
            foreach (int id in h.Pursuers.ToList()) { var o = g.Observers.First(x => x.Id == id); g.MoveObserver(id, o.X + (o.Goal.X - o.X) * 0.5, o.Z + (o.Goal.Z - o.Z) * 0.5, 0); }
            g.Tick(0.25);
            if (p.Talk is not null) { Caught++; Talk(); }
        }
        if (p.Place is Place.Kitchen) g.TryExit(1, "side_door");
        Talk();
        if (p.Place == Place.CarPark) Escaped++;
    }

    /// <summary>Gives the answer that sounds best; the reckless one says the first thing that comes to mind.</summary>
    public void Talk()
    {
        var p = g.Player(1);
        for (int i = 0; i < 200 && p.Talk is not null; i++)
        {
            var a = g.Answers(1);
            var pick = way == Way.Reckless ? a[_rng.Next(0, a.Count)] : a.Where(x => x.Tone != Tone.Pay).DefaultIfEmpty(a[0]).OrderBy(x => Rank(x.Hint)).First();
            Assert.True(g.Answer(1, pick.Index).Ok);
        }
        Assert.Null(p.Talk);
    }

    private static int Rank(string hint) => hint switch { "" => 0, "sounds good" => 1, "may work" => 2, "could go either way" => 3, "a long shot" => 4, _ => 5 };

    private void Leave(MobPlayer p)
    {
        if (p.Gone) return;
        g.Stand(1);
        if (g.HuntFor(1) is not null) Run(p);
        if (p.Gone) return;
        if (p.Place != Place.CarPark) g.Go(1, Place.CarPark);
        for (int i = 0; i < 20 && p.Place is not (Place.CarPark or Place.Car) && !p.Gone; i++) { g.TryExit(1, "main_door"); Talk(); g.Tick(1); Talk(); }
        if (p.Gone) return;
        g.Go(1, Place.Car); Talk();
        if (!p.Gone) Assert.True(g.DriveHome(1).Ok);
    }
}

public class EveningTests(ITestOutputHelper log)
{
    [Fact]
    public void Careful_greedy_and_reckless_live_different_lives()
    {
        var graves = new double[3]; var watched = new double[3]; var hunted = new double[3];
        foreach (var way in new[] { Way.Careful, Way.Greedy, Way.Reckless })
        {
            const int lives = 60, evenings = 8;
            int watchedN = 0, pressedN = 0, huntedN = 0, caught = 0, escaped = 0, grave = 0; decimal boot = 0; double first = 0; int firsts = 0;
            for (int s = 0; s < lives; s++)
            {
                var g = House.Open(s + 1);
                g.AddPlayer(1, "Bot", 0, 5000);
                g.Go(1, Place.Car);
                for (int e = 0; e < evenings; e++)
                {
                    var bot = new Bot(g, s * 100 + e, way);
                    bot.Evening();
                    if (bot.Top >= Stage.Watched) watchedN++; if (bot.Top >= Stage.Pressed) pressedN++; if (bot.Hunts > 0) huntedN++;
                    if (bot.FirstWatched >= 0) { first += bot.FirstWatched; firsts++; }
                    caught += bot.Caught; escaped += bot.Escaped;
                    Assert.True(g.NextEvening().Ok);
                }
                grave += g.Graves.Count; boot += g.Player(1).Boot;
            }
            double n = lives * evenings;
            log.WriteLine($"{way}: per evening watched {watchedN / n:P0}, pressed {pressedN / n:P0}, hunted {huntedN / n:P0}, caught {caught / n:0.00}, got away {escaped / n:0.00}, graves {grave / n:0.000}; first watched after {(firsts > 0 ? first / firsts : 0):0} min; boot after {evenings} evenings {boot / lives:0}");
            graves[(int)way] = grave / n; watched[(int)way] = watchedN / n; hunted[(int)way] = huntedN / n;
        }
        Assert.True(watched[0] < 0.1 && watched[1] > 0.6 && watched[2] > 0.3);
        Assert.True(hunted[0] < 0.03 && hunted[1] is > 0.2 and < 0.8 && hunted[2] > 0.1);
        Assert.True(graves[0] == 0 && graves[1] is > 0 and < 0.06 && graves[2] is > 0 and < 0.1);
    }
}
