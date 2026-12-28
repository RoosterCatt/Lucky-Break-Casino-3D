using Casino.Core;
using Xunit;

namespace Casino.Mob.Tests;

/// <summary>Warnings of the guards: they count up, cost more each time, and are forgotten.</summary>
public class SecurityTests
{
    private static Security Open(int seed = 5) => Security.New(new SeededRng(seed));

    [Fact]
    public void EachWarningCostsMoreAndTheFourthIsTheDoor()
    {
        var s = Open(); var all = new[] { s.Warn(1), s.Warn(1), s.Warn(1), s.Warn(1) };
        Assert.Equal(new[] { 3.0, 7, 13, 20 }, all.Select(v => v.Points)); Assert.Equal(new[] { 1, 2, 3, 4 }, all.Select(v => v.Number)); Assert.Equal(new[] { false, false, false, true }, all.Select(v => v.Out));
        Assert.Equal(Security.Outside, s.Of(1).Barred); Assert.Equal(0, s.Of(1).Warnings);
        s.Tick(1, 5, true); Assert.Equal(Security.Outside, s.Of(1).Barred); s.Tick(1, Security.Outside, false); Assert.Equal(0, s.Of(1).Barred);
        Assert.Equal(1, s.Warn(1).Number);
    }

    [Fact]
    public void AGoodAnswerTakesAThirdOffAndACheekyOneAddsAThird()
    {
        foreach (int before in new[] { 0, 1, 2, 3 })
        {
            double P(Manner t) { var s = Open(); for (int i = 0; i < before; i++) s.Warn(1); double worth = s.Worth(1, t); Assert.Equal(worth, s.Warn(1, t).Points); return worth; }
            Assert.Equal(P(Manner.Plain) * 2 / 3, P(Manner.Sorry), 9); Assert.Equal(P(Manner.Plain) * 4 / 3, P(Manner.Cheeky), 9);
        }
    }

    [Fact]
    public void WarningsAreForgottenTenMinutesAfterTheLastOneAndOnlyInside()
    {
        var s = Open(); s.Warn(1); s.Tick(1, 9.9, true); Assert.Equal(1, s.Of(1).Warnings);
        s.Warn(1); s.Tick(1, 9.9, true); Assert.Equal(2, s.Of(1).Warnings); s.Tick(1, 60, false); Assert.Equal(2, s.Of(1).Warnings); Assert.Equal(0.1, s.Of(1).Left, 6);
        s.Tick(1, 0.2, true); Assert.Equal(0, s.Of(1).Warnings); Assert.Equal(3, s.Warn(1).Points);
    }

    [Fact]
    public void AGuardComesOnlyWhenEnoughWasSeen()
    {
        var s = Open(); Assert.True(s.Saw(1, Offence.Report)); Assert.False(s.Saw(1, Offence.Bumping)); Assert.False(s.Saw(1, Offence.Bumping)); Assert.True(s.Saw(1, Offence.Bumping));
        Assert.False(s.Saw(1, Offence.Running, 2)); s.Tick(1, 3, true); Assert.False(s.Saw(1, Offence.Running, 2)); Assert.True(s.Saw(1, Offence.Running, 0.6));
        Assert.False(s.Saw(1, Offence.Running, 2)); s.Warn(1); Assert.False(s.Saw(1, Offence.Running, 2)); // settled with the talk, not punished twice
    }

    [Fact]
    public void SavedAndLoadedItGoesOnTheSame()
    {
        var a = Open(); a.Warn(1); a.Warn(2, Manner.Cheeky); a.Warn(2); a.Saw(1, Offence.Bumping); a.Kicked(1); a.Tick(1, 2.5, true);
        var b = Security.Load(a.Save()); Assert.Equal(a.Save(), b.Save()); Assert.Equal(1, b.Of(1).Warnings); Assert.Equal(7.5, b.Of(1).Left); Assert.Equal(2, b.Of(2).Warnings);
        for (int i = 0; i < 40; i++) { Assert.Equal(a.Kicked(1), b.Kicked(1)); Assert.Equal(a.Saw(1, Offence.Bumping), b.Saw(1, Offence.Bumping)); }
        Assert.Equal(a.Save(), b.Save());
    }

    [Fact]
    public void TwoPlayersDoNotTouchEachOther()
    {
        List<AfterKick> Alone() { var s = Open(9); return Enumerable.Range(0, 30).Select(_ => s.Kicked(1)).ToList(); }
        List<AfterKick> WithAnother() { var s = Open(9); return Enumerable.Range(0, 30).Select(i => { s.Kicked(2); s.Warn(2); s.Tick(2, 1, true); return s.Kicked(1); }).ToList(); }
        Assert.Equal(Alone(), Alone()); Assert.Equal(Alone(), WithAnother());
        var x = Open(); x.Warn(1); x.Warn(1); Assert.Equal(0, x.Of(2).Warnings); Assert.Equal(3, x.Warn(2).Points); Assert.Equal(13, x.Warn(1).Points);
    }

    [Fact]
    public void AllThreeThingsHappenAfterAKickAndReportsGrow()
    {
        var first = new List<AfterKick>(); var fifth = new List<AfterKick>();
        for (int seed = 0; seed < 400; seed++) { var s = Open(seed); first.Add(s.Kicked(1)); for (int i = 0; i < 3; i++) s.Kicked(1); fifth.Add(s.Kicked(1)); }
        foreach (AfterKick k in Enum.GetValues<AfterKick>()) Assert.InRange(first.Count(x => x == k), 60, 260);
        Assert.True(fifth.Count(x => x == AfterKick.Reports) > first.Count(x => x == AfterKick.Reports) + 60);
    }

    [Fact]
    public void TheBarMovesByThePointsAndSaysWhy()
    {
        var g = House.Open(3); House.Enter(g); double was = g.Danger(1); var s = Open(); double sum = 0;
        for (int i = 0; i < 4; i++) { var v = s.Warn(1); g.Warned(1, v.Points, v.Number); Assert.Equal(sum += v.Points, g.Danger(1) - was, 6); Assert.Contains(g.News, n => n.Icon == Icon.Badge && n.Text.Contains(v.Out ? "the door" : "warning " + v.Number)); }
        var back = GuestGame.Load(g.Save()); Assert.Equal(g.Danger(1), back.Danger(1), 9);
    }

    [Fact]
    public void AQuietHouseHasTheTalksButNoBar()
    {
        var g = House.Open(3); House.Enter(g); g.SetTemper(HouseTemper.Quiet); double was = g.Danger(1); var s = Open(); bool shown = false;
        for (int i = 0; i < 4; i++) { var v = s.Warn(1); g.Warned(1, v.Points, v.Number); shown = v.Out; }
        Assert.True(shown); Assert.Equal(was, g.Danger(1));
    }

    [Fact]
    public void AnOldSaveOfTheMobIsNotChangedByLoading()
    {
        var g = House.Open(4); House.Enter(g); g.Do(1, Deed.Noise); string old = g.Save(); Assert.Equal(old, GuestGame.Load(old).Save());
        foreach (string none in new[] { "{}", "" }) Assert.ThrowsAny<Exception>(() => Security.Load(none)); // the app begins a new book then
    }
}
