using Casino.Core;

namespace Casino.Manager.Tests;

/// <summary>The owner chooses which slot machine stands where.</summary>
public class MachineTests
{
    private static (ManagerGame, PlotState) WithSlot()
    {
        var g = Second.House(cash: 50000); var p = g.Plots.First(x => x.Kind == GameKind.Slot && !x.Owned); Assert.True(g.BuyGame(p.Id).Ok); return (g, g.Plot(p.Id)!);
    }

    [Fact]
    public void Every_machine_can_stand_on_every_place_and_has_a_bet()
    {
        var (g, p) = WithSlot();
        for (int v = 0; v < RoundEngine.SlotKinds; v++)
        {
            if (p.Variant % RoundEngine.SlotKinds == v) { Assert.False(g.SetMachine(p.Id, v).Ok); continue; }
            decimal cash = g.Finance.Cash; int level = p.Level; string told = ""; void Heard(string id) => told = id; g.PlaceChanged += Heard; Assert.True(g.SetMachine(p.Id, v).Ok); g.PlaceChanged -= Heard;
            Assert.Equal((v, cash, level, p.Id), (p.Variant, g.Finance.Cash, p.Level, told)); Assert.True(RoundEngine.SlotStake(v, p.MinBet, p.MinBet, p.MaxBet) > 0);
            Assert.Equal(v, Second.Reload(g).Plot(p.Id)!.Variant);
        }
    }

    [Fact]
    public void Only_slots_that_you_own_and_only_when_nobody_plays()
    {
        var (g, p) = WithSlot(); int other = (p.Variant + 1) % RoundEngine.SlotKinds; Assert.False(g.SetMachine(p.Id, RoundEngine.SlotKinds).Ok); Assert.False(g.SetMachine(p.Id, -1).Ok);
        Assert.False(g.SetMachine(g.Plots.First(x => x.Kind == GameKind.Slot && !x.Owned).Id, 0).Ok); Assert.False(g.SetMachine(g.Plots.First(x => x.Kind == GameKind.Roulette).Id, 0).Ok);
        p.Seats[0] = 7; Assert.False(g.SetMachine(p.Id, other).Ok); p.Seats[0] = 0; Assert.True(g.SetMachine(p.Id, other).Ok);
    }
}
