using Casino.Core;
using Casino.Mob;
using Xunit;

namespace Casino.Mob.Tests;

/// <summary>What the app relies on when it wires the signals.</summary>
public class SignalPlaceTests
{
    private static GuestGame Two()
    {
        var g = GuestGame.New(new SeededRng(3)); g.Teamwork = true;
        for (int p = 1; p < 3; p++) { g.AddPlayer(p, "P" + p, 5000); g.Go(p, Place.Floor); }
        return g;
    }

    /// <summary>The app puts everybody where the figure is while it is asked who looks: the rules must measure after that.</summary>
    [Fact]
    public void PlacesSetWhileAskedCount()
    {
        var g = Two(); g.Move(1, 0, 0); g.Move(2, 0, 50);
        g.WhoLooks = _ => { g.Move(2, 0, 5); return [new Viewer(2, 180, false)]; };
        g.Signal(1, Signal.CountTwo, false, out var sent);
        Assert.Equal([2], sent.Read);
    }

    [Fact]
    public void NobodyInTheCarParkSeesTheHall()
    {
        var g = Two(); g.Move(1, 0, 0); g.Move(2, 0, 4); g.Go(2, Place.CarPark);
        g.Signal(1, Signal.CountTwo, true, out var sent, [new Viewer(2, 180, false)]);
        Assert.Empty(sent.Read); Assert.Empty(sent.Puzzled);
    }

    [Fact]
    public void SwitchedOffNothingIsSent()
    {
        var g = Two(); g.Teamwork = false; int news = g.News.Count;
        Assert.False(g.Signal(1, Signal.CountTwo, true, [new Viewer(2, 180, false)]).Ok);
        Assert.Equal(news, g.News.Count);
    }

    /// <summary>The figure gets a number from 1 to 18: every gesture of every code must be one of the eighteen, small ones among the small.</summary>
    [Fact]
    public void EveryCodeUsesTheEighteenGestures()
    {
        for (int code = 0; code < 200; code++) foreach (bool clear in new[] { false, true })
        {
            var ids = Signals.All.Select(s => Signals.GestureOf(code, s.Id, clear).Id).ToList();
            Assert.Equal(ids.Count, ids.Distinct().Count());
            Assert.All(ids, id => Assert.Contains((clear ? Signals.Clear : Signals.Small), x => x.Id == id));
        }
    }
}
