using Xunit;

namespace Casino.Mob.Tests;

/// <summary>From the first playtest: saying no to a free drink is harmless, and nobody is called a dealer where there is none.</summary>
public class GuestfixTests
{
    /// <summary>Two friends who look alike are in the house together: nobody takes one for the other, so each keeps the own bar. (Found 2026-12-28: they shared one file, and the lift shut for both.)</summary>
    [Fact]
    public void A_friend_who_is_here_too_is_never_taken_for_the_other()
    {
        int mixed = 0;
        for (int seed = 1; seed <= 40; seed++)
        {
            var g = House.Open(seed); House.Enter(g, 1); House.Enter(g, 2); g.Move(2, 1, 0.6);
            g.Tick(1); for (int i = 0; i < 80 && g.Danger(2) < 55; i++) { g.Do(2, Deed.Theft, .5); g.Tick(.05); }
            for (int i = 0; i < 40; i++) g.Tick(.25);
            if (g.Player(1).Person.DossierId == g.Player(2).Person.DossierId) mixed++;
        }
        Assert.Equal(0, mixed);
    }

    [Fact]
    public void RefusingADrinkChangesNothing()
    {
        for (int seed = 0; seed < 30; seed++)
        {
            var g = House.Open(seed); var p = House.Enter(g); g.Do(1, Deed.Noise, 2);
            var before = g.Save(); var r = g.AnswerDrink(1, false);
            Assert.True(r.Ok); Assert.NotEqual("", r.Message); Assert.DoesNotContain("chips", r.Message); Assert.Equal(before, g.Save());
        }
    }

    [Fact]
    public void TheDungeonHasNoDealer()
    {
        bool named = false;
        for (int seed = 0; seed < 30; seed++)
        {
            var g = GuestGame.New(new Casino.Core.SeededRng(seed), HouseTemper.Normal, false); House.Enter(g); g.Sit(1, "dungeon-1", Game.Scoundrel);
            g.Round(1, new RoundSeen { Game = Game.Scoundrel, PlotId = "dungeon-1", Stake = 100, Returned = 3000 });
            string text = g.Save(); Assert.DoesNotContain("The dealer", text); named |= text.Contains("The skulls");
        }
        Assert.True(named);
    }
}
