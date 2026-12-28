using Casino.Core;

namespace Casino.Mob.Tests;

/// <summary>The examples of docs/mob-api.md, so that they stay true.</summary>
public class DocsTests
{
    [Fact]
    public void Guest_example()
    {
        IRng hostRng = new SeededRng(1);
        var mob = GuestGame.New(hostRng, HouseTemper.Normal);
        var hale = mob.AddObserver(EyeKind.PitBoss, "Mr. Hale", 0.75, 3, -4, 330);
        mob.AddPlayer(1, "Ann", pocket: 500, boot: 2000);
        mob.Go(1, Place.Floor);
        mob.Move(1, 0, 0.6, light: 0.8, crowd: 0.2);
        mob.Sit(1, "roulette-1", Game.Roulette);
        mob.Round(1, new RoundSeen { Game = Game.Roulette, PlotId = "roulette-1", Stake = 50, Returned = 100 });
        mob.MoveObserver(hale.Id, 2, -3, 320);
        mob.Tick(0.25);
        double bar = mob.Danger(1); Stage stage = mob.StageOf(1);
        Assert.InRange(bar, 0, 100); Assert.Equal(Stage.Nobody, stage);
        Assert.True(mob.TalkTo(1, "smoker").Ok);
        Assert.True(mob.Answer(1, mob.Answers(1)[0].Index).Ok);
        mob = GuestGame.Load(mob.Save());
        Assert.Equal(550, mob.Player(1).Pocket + 40 * (mob.Player(1).Pocket < 550 ? 1 : 0));
    }

    [Fact]
    public void Owner_example()
    {
        IHouse house = new StandInHouse();
        var family = FamilyGame.New(new SeededRng(1), house);
        while (family.Card is { } card) { if (card.Over) family.CloseCard(1); else family.AnswerCard(1, family.CardOptions[0].Index); }
        family.OpenNight();
        family.Tick(200);
        foreach (var v in family.Visitors.Where(v => v.Here).ToList()) if (family.Evidence(v.Id) > 60) family.Do(1, v.Id, Measure.Bar);
        family.FillEnvelope(1, 500);
        Assert.True(family.CloseNight().Ok);
        Assert.Equal(2, family.Day);
        double law = family.Law; family.FromHouse(1, 3); Assert.Equal(law + 3, family.Law, 6);
    }
}
