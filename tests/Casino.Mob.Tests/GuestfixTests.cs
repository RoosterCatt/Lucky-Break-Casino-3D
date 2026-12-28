using Xunit;

namespace Casino.Mob.Tests;

/// <summary>From the first playtest: saying no to a free drink is harmless, and nobody is called a dealer where there is none.</summary>
public class GuestfixTests
{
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
