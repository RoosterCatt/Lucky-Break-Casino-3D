using Casino.Core;

namespace Casino.Mob.Tests;

/// <summary>A stubborn person who plays the acts: does what the log asks, sleeps, tries again. Wins 72 of 100 rounds like the bot of the campaign, with a fifth of the highest bet of the floor.</summary>
internal sealed class ActsBot
{
    public GuestGame G; public int Evenings; public readonly int[] ReachedOn = new int[7]; public int Down; public int Hunts; public string Trail = "";
    private readonly IRng _rng; private readonly int _way; private readonly bool _saves; private readonly double _luck;

    public ActsBot(int seed, int way, bool saves = false, double luck = 0.72, GuestGame? game = null)
    {
        _rng = new SeededRng(seed * 7 + 5); _way = way; _saves = saves; _luck = luck;
        G = game ?? House.Open(seed);
        if (game is null) { G.AddPlayer(1, "Bot", 500, 0); G.Go(1, Place.Car); G.UseFloors(); G.StartStory(); }
        ReachedOn[1] = 1;
    }

    private MobPlayer P => G.Player(1);
    private void Money() => G.OwnMoney(1, P.Pocket + P.Boot);
    private void Talk() { for (int i = 0; i < 200 && P.Talk is not null; i++) { var a = G.Answers(1); G.Answer(1, a.OrderBy(x => x.Hint is "" or "sounds good" ? 0 : x.Hint == "may work" ? 1 : 2).ThenBy(x => x.Tone is Tone.Pay ? 1 : 0).First().Index); } }
    public IEnumerable<string> Wants() => G.Log.Where(e => e.Way >= 0).SelectMany(e => e.Def.Quest.Ways[e.Way].Steps.Where(s => G.Progress(e.Id, s) < s.Needed).Select(s => s.Key)).ToList();

    /// <summary>Plays until the condition or an open ending; false when it takes too long.</summary>
    public bool Until(Func<GuestGame, bool> done, int most)
    {
        while (Evenings < most) { if (done(G)) return true; Evening(); }
        return done(G);
    }

    public string Where() => $"evening {Evenings}, act {G.Act?.Number}, highest {G.Floors.Highest:0}, boot {P.Boot:0}, shares {G.Shares.Percent} attention {G.Shares.Attention:0}, danger {G.Danger(1):0} | "
        + string.Join(" | ", G.Log.Select(e => e.Id + "/" + e.Way + ": " + (e.Way < 0 ? "" : string.Join(", ", e.Def.Quest.Ways[e.Way].Steps.Select(s => s.Key + " " + G.Progress(e.Id, s) + "/" + s.Needed))))) + " || " + string.Join(" / ", G.News.TakeLast(5).Select(n => n.Text));

    private void Quests()
    {
        foreach (var e in G.Log) if (e.Way < 0) G.ChooseWay(1, e.Id, _way % e.Def.Quest.Ways.Length);
        foreach (var e in G.Log) { decimal due = G.DueFor(e.Id); if (due > 0 && P.Boot > 300) G.PayStory(1, e.Id, Math.Min(P.Boot - 300, due)); }
        var want = Wants();
        if (G.Story.Crew.Count < 4) foreach (string id in new[] { "gwen", "hodge", "coco", "lena" }) if (G.Story.Crew.All(m => m.Id != id) && P.Boot > 1500 && (want.Any(k => k.StartsWith("job:")) || want.Contains("crew:Forger") && id == "hodge")) { G.Hire(1, id); break; }
        foreach (string key in want)
        {
            if (P.Gone) return;
            if (key.StartsWith("job:") && G.StartJob(1, key[4..]).Ok)
                while (G.Story.Job is { } job)
                {
                    if (_saves) G = GuestGame.Load(G.Save());
                    if (job.Blown) { G.LeaveBehind(1, G.Story.Crew.FirstOrDefault(m => m.HeldUntil == 0)?.Id ?? ""); Talk(); }
                    else G.DoJob(1, Enumerable.Range(0, job.Def.Phases[job.Phase].Options.Length).OrderByDescending(G.JobChance).First());
                }
            else if (key == "accuse")
            {
                for (int i = 0; i < 6; i++)
                {
                    bool fits = G.Story.Clues.All(clue => { for (int k = 0; k < 4; k++) for (int v = 0; v < 2; v++) if (StoryBook.Clues[k][v] == clue) return GuestGame.Trait(i, k) == v; return false; });
                    if (fits && !G.Story.WrongNames.Contains(i)) { G.Accuse(1, i); break; }
                }
            }
            else if (key == "favour" && P.Favour is null) G.AskForFavour(1, "cheer");
            else if (key == "boss" && G.SitAtBossTable(1).Ok) while (G.Story.Table is { } t) G.PlayBossHand(1, t.HeRaised ? t.Tell.Contains("ear") ? "raise" : Ok(t) ? "call" : "fold" : Ok(t) ? "raise" : "call");
            else if (key == "fact:page_torn") { G.TalkTo(1, "passenger"); while (P.Talk is not null) { var a = G.Answers(1); G.Answer(1, a[_rng.Next(0, a.Count)].Index); } }
            else if (key.StartsWith("wear:") && !P.Wardrobe.Contains(key[5..])) G.Buy(1, key[5..]);
            Talk();
        }
    }
    private static bool Ok(BossTable t) => t.Yours.GroupBy(c => c / 4).Any(x => x.Count() > 1);

    private void Evening()
    {
        Evenings++;
        if (_saves) G = GuestGame.Load(G.Save());
        Talk(); Money();
        if (!P.Gone) Quests();
        if (!P.Gone && P.Place == Place.Car)
        {
            var want = Wants().ToList();
            string? wear = want.FirstOrDefault(k => k.StartsWith("wear:"))?[5..];
            if (want.Contains("facetrip"))
            {
                string[][] looks = [["grey_suit", "glasses_wire"], ["cardigan", "wig_grey", "glasses_thick", "shuffle"], ["tweed", "moustache", "flat_cap", "wig_curls"], ["overalls", "cap", "shaved", "tool_box"]];
                var look = looks[Evenings % 4]; foreach (string item in look) G.Buy(1, item); if (look.All(P.Wardrobe.Contains)) G.Dress(1, look);
            }
            else if (wear is not null && P.Wardrobe.Contains(wear)) G.Dress(1, [wear]);
            else
            {
                foreach (string item in new[] { "grey_suit", "cardigan", "tweed", "overalls" }) if (!P.Wardrobe.Contains(item) && P.Boot > 1000) { G.Buy(1, item); break; }
                string id = P.Wardrobe[_rng.Next(0, P.Wardrobe.Count)]; G.Dress(1, [Disguises.Item(id).Part == Part.Clothes && id is not ("gold_jacket" or "waiter_jacket") ? id : "own_clothes"]);
            }
            // whom to visit and where to play
            int up = Math.Min(G.Built, G.Floors.Open), floor = up; var lot = ShareList.Lots.Where(l => l.Floor <= up && !G.Shares.Has(l.Id)).OrderByDescending(l => l.Floor).FirstOrDefault(l => want.Contains("shares") && P.Boot > G.SharePrice(l.Id) * 1.3m);
            bool clean = want.Contains("cleanhome") && Evenings % 3 == 0;
            decimal chips = Math.Min(P.Boot, Math.Max(400, FloorBook.All[up - 1].MaxBet * (lot is null ? 1 : 0.5m)));
            if (P.Pocket < chips && P.Boot > 0) G.FromBoot(1, Math.Min(P.Boot, chips - P.Pocket));
            G.Go(1, Place.Floor); G.Move(1, 0, 0.6);
            if (G.Floors.FloorOf(1).Number != 1) throw new InvalidOperationException("starts upstairs");
            if (want.Contains("met:verity") || want.Contains("met:cosmo")) floor = Math.Min(up, 2);
            if (lot is not null) floor = lot.Floor;
            if (floor > 1 && G.Ride(1, floor).Ok)
            {
                if (ReachedOn[floor] == 0) ReachedOn[floor] = Evenings;
                if (floor == 2) { G.Met(1, "verity"); G.Met(1, "cosmo"); } else G.Met(1, ShareList.ContactOf(floor).Id);
            }
            if (lot is not null) G.BuyShare(1, lot.Id);
            var f = G.Floors.FloorOf(1);
            string? game = want.FirstOrDefault(k => k.StartsWith("rounds:") && k != "rounds:up")?[7..]; var kind = game is null ? Game.Roulette : Enum.Parse<Game>(game);
            G.Sit(1, "t", kind);
            for (int i = 0; i < (clean ? 3 : 12) && P.Talk is null && P.Place == Place.Floor && !G.MustGoDown(1); i++)
            {
                decimal bet = Math.Min(f.MaxBet / 5, Math.Floor(P.Pocket)); if (bet < 1) break;
                G.Round(1, new RoundSeen { Game = kind, PlotId = "t", Stake = bet, Returned = _rng.NextDouble() < _luck ? bet * 2 : 0 }); G.Tick(1);
            }
            for (int i = 0; i < 4; i++) { Talk(); G.Do(1, Deed.SmallTalk); if (want.Contains("deed:Tip")) G.Do(1, Deed.Tip); if (want.Contains("deed:Drink")) G.Do(1, Deed.Drink); G.Tick(1); }
            G.Tick(clean ? 20 : 5); G.Stand(1); Talk(); Money();
            if (G.MustGoDown(1)) { Down++; G.BroughtDown(1); }
            if (G.HuntFor(1) is not null) Hunts++;
            if (P.Place == Place.Floor && G.HuntFor(1) is null && want.Contains("kitchen")) G.Go(1, Place.Kitchen);
            if (P.Place == Place.Floor && G.HuntFor(1) is null && G.Danger(1) < 12) G.Go(1, want.Contains("backdoor") ? Place.Floor : Place.CarPark);
            for (int i = 0; i < 25 && P.Place is not (Place.CarPark or Place.Home); i++) { if (P.Talk is null) G.TryExit(1, Exits.All.Where(x => x.Id != "main_door" && x.Outside && G.ExitProblem(1, x.Id) == "").OrderByDescending(x => G.ExitChance(1, x.Id)).First().Id); Talk(); G.Tick(1); Talk(); }
            if (!P.Gone) { G.Go(1, Place.Car); Talk(); }
        }
        if (!P.Gone) { /* a talk in the car may end outside it: back in */ if (P.Place == Place.CarPark) { G.Go(1, Place.Car); Talk(); } Assert.True(G.DriveHome(1).Ok, P.Place.ToString()); }
        Money(); Assert.True(G.NextEvening().Ok);
        for (int f = 2; f <= G.Story.Reached; f++) if (ReachedOn[f] == 0) ReachedOn[f] = Evenings;
    }
}
