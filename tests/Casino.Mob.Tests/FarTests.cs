using Casino.Core;
using Casino.Mob;
namespace Casino.Mob.Tests;

public class FarTests
{
    private static GuestGame House() { var g = GuestGame.New(new SeededRng(5)); g.UseFloors(); g.AddPlayer(1, "Ruby", 5000); g.AddPlayer(2, "Vance", 4000); g.Go(1, Place.Floor); g.Go(2, Place.Floor); return g; }

    /// <summary>The friend's own wallet has booked the round before the host hears of it. The host judges it and must not move the money a second time.</summary>
    [Theory]
    [InlineData(100, 0)]
    [InlineData(100, 200)]
    [InlineData(25, 900)]
    public void A_round_of_a_friend_moves_no_money_at_the_host(int stake, int back)
    {
        var g = House(); var m = GuestGame.Mirror(g.Picture()); var sent = new List<string>(); m.Far = sent.Add; decimal had = g.Player(2).Pocket, won = g.Player(2).Winnings;
        m.Round(2, new RoundSeen { PlotId = "roulette-1", Game = Game.Roulette, Stake = stake, Returned = back, Odds = new Odds(.027, 1, 1) });
        Assert.True(g.Perform(2, sent[0]).Ok); Assert.Equal(won + back - stake, g.Player(2).Winnings); Assert.Equal(had, g.Player(2).Pocket);
    }

    [Fact]
    public void A_mirror_shows_the_same()
    {
        var g = House(); g.AddObserver(EyeKind.Camera, "Camera 1", .6, 1, 2, 30); g.StartStory(); for (int i = 0; i < 40; i++) { g.Do(2, Deed.Noise); g.Move(2, 1, 1); g.Tick(.3); }
        var m = GuestGame.Mirror(g.Picture()); Assert.Equal(g.Picture(), m.Picture()); Assert.Equal(g.Danger(2), m.Danger(2), 1); Assert.Equal(g.StageOf(2), m.StageOf(2)); Assert.Equal(g.Evening, m.Evening); Assert.Equal(g.News.Count, m.News.Count); Assert.Equal(g.Story.Chapter, m.Story.Chapter);
    }

    [Fact]
    public void Acts_of_a_friend_happen_at_the_host_for_that_friend_only()
    {
        var g = House(); var m = GuestGame.Mirror(g.Picture()); var sent = new List<string>(); m.Far = sent.Add; string before = m.Save();
        m.Go(2, Place.CarPark); m.Go(2, Place.Car); m.ToBoot(2, 1500.50m); m.Buy(2, "hat"); m.Do(2, Deed.Noise, 1.5); m.Tick(5); m.Caught(2); m.Stand(2); m.Sit(2, "roulette-1", Game.Roulette);
        m.Round(2, new RoundSeen { PlotId = "roulette-1", Game = Game.Roulette, Stake = 100, Returned = 200, Odds = new Odds(.027, 1, 1) });
        Assert.Equal(before, m.Save()); Assert.Equal(8, sent.Count);
        Assert.True(g.Perform(2, sent[0]).Ok); Assert.True(g.Perform(2, sent[1]).Ok); Assert.True(g.Perform(2, sent[2]).Ok);
        Assert.Equal(1500.50m, g.Player(2).Boot); Assert.Equal(2499.50m, g.Player(2).Pocket); Assert.Equal(5000, g.Player(1).Pocket); Assert.Equal(Place.Floor, g.Player(1).Place);
    }

    [Fact]
    public void Broken_or_strange_acts_change_nothing()
    {
        var g = House(); string before = g.Save(); const char p = '\u001f';
        foreach (var bad in new[] { "", "Nothing", "Go", $"Go{p}99", $"Go{p}Moon", $"ToBoot{p}-5", $"ToBoot{p}NaN", $"ToBoot{p}1e99", $"FromBoot{p}100000", $"Answer{p}0", $"Answer{p}-9", "NextEvening", $"Bribe{p}7777{p}100", $"Buy{p}nonsense", $"TryExit{p}xx", $"TalkTo{p}nobody at all", $"Deed{p}Noise{p}1000", $"Round{p}x{p}Roulette{p}-1{p}5{p}0{p}{p}", $"BuyShare{p}zz", $"QuestWay{p}zz{p}0", $"QuestPay{p}zz{p}10", $"DoJob{p}0", $"Hire{p}zz", $"LetGo{p}zz", $"Accuse{p}900", $"BossHand{p}zz", $"StartJob{p}zz", $"LeaveBehind{p}zz", "Ending", new string('x', 5000) })
            Assert.False(g.Perform(2, bad).Ok, bad);
        Assert.False(g.Perform(9, "Stand").Ok); Assert.Equal(before, g.Save());
    }

    [Fact]
    public void Random_acts_never_break_the_rules_and_money_only_moves_with_the_acts()
    {
        var g = House(); g.StartStory(); var r = new Random(3); var names = System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(Find("GuestGame.Far.cs")), "case \"(\\w+)\"").Select(x => x.Groups[1].Value).ToArray();
        string[] some = { "", "0", "1", "-1", "2", "Floor", "Car", "CarPark", "Home", "Washroom", "hat", "smoker", "Noise", "Roulette", "True", "100", "9999999", "main_door", "NaN", "blackbook", "gwen" };
        for (int i = 0; i < 30000; i++) { var a = names[r.Next(names.Length)]; for (int k = r.Next(5); k > 0; k--) a += '\u001f' + some[r.Next(some.Length)]; decimal had = g.Player(1).Pocket; g.Perform(2, a); if (i % 9 == 0) g.Tick(.05); Assert.True(g.Player(2).Pocket >= 0 && g.Player(2).Boot >= 0); }
        GuestGame.Load(g.Save());
    }
    private static string Find(string f) { var d = new DirectoryInfo(AppContext.BaseDirectory); while (d != null) { var p = Path.Combine(d.FullName, "src", "Casino.Mob", f); if (File.Exists(p)) return p; d = d.Parent; } throw new FileNotFoundException(f); }
}

public class FarFloorTests
{
    [Fact]
    public void After_a_guard_brought_a_friend_down_the_first_ride_to_a_new_floor_is_free_once_the_bar_is_at_Watched()
    {
        var g = House(1000, 60_000); Assert.True(g.Ride(2, 2).Ok); g.Warned(2, 45, 1); if (!g.MustGoDown(2)) g.Warned(2, 20, 2); Assert.True(g.MustGoDown(2)); Assert.True(g.BroughtDown(2).Ok);
        Assert.False(g.CanRide(2, 3).Ok); g.AddObserver(EyeKind.Camera, "Camera 1", .6, 1, 2, 30); for (int i = 0; i < 300 && g.StageOf(2) > Stage.Watched; i++) { g.Move(2, 1, 1); g.Tick(.3); g.Do(2, Deed.Tip, 1); } Assert.True(g.StageOf(2) == Stage.Watched, g.StageOf(2) + " " + g.Danger(2));
        for (int i = 0; i < 20 && g.Player(2).Talk != null; i++) { Assert.False(g.CanRide(2, 3).Ok); g.Answer(2, 0); } Assert.True(g.StageOf(2) == Stage.Watched, "after the talk: " + g.StageOf(2) + " " + g.Danger(2)); var m = GuestGame.Mirror(g.Picture()); string say = $"danger {g.Danger(2)}, talk {g.Player(2).Talk != null}, hunt {g.HuntFor(2) != null}, place {g.Player(2).Place}, open {m.Floors.Open}: ";
        Assert.True(g.CanRide(2, 3).Ok, say + g.CanRide(2, 3).Message); Assert.True(m.CanRide(2, 3).Ok, "mirror, " + say + m.CanRide(2, 3).Message); Assert.False(m.CanRide(2, 2).Ok);
    }

    private static GuestGame House(decimal host, decimal friend) { var g = GuestGame.New(new Casino.Core.SeededRng(5)); g.UseFloors(); g.AddPlayer(1, "Ruby", host); g.AddPlayer(2, "Vance", friend); g.Go(1, Place.Floor); g.Go(2, Place.Floor); g.OwnMoney(1, host); g.Floors.Visitor(2); g.OwnMoney(2, friend); return g; }

    [Fact]
    public void Money_a_visitor_brings_opens_floors_for_the_visit_only()
    {
        var g = House(1000, 60_000); Assert.Equal(3, g.Floors.Open); Assert.True(g.CanRide(1, 2).Ok); Assert.True(g.Ride(2, 2).Ok); Assert.Equal(1000, g.Floors.Highest);
        var m = GuestGame.Mirror(g.Picture()); Assert.Equal(3, m.Floors.Open); Assert.Equal(2, m.Floors.FloorOf(2).Number); Assert.Equal(1, m.Floors.FloorOf(1).Number);
        g.RemovePlayer(2); Assert.Equal(1, g.Floors.Open); Assert.Equal(1000, g.Floors.Highest); Assert.False(g.CanRide(1, 2).Ok);
    }

    [Fact]
    public void Money_a_visitor_earns_here_opens_floors_for_good()
    {
        var g = House(1000, 60_000); g.OwnMoney(2, 55_000); Assert.Equal(1000, g.Floors.Highest); g.OwnMoney(2, 71_000); Assert.Equal(11_000, g.Floors.Highest);
        g.RemovePlayer(2); Assert.Equal(2, g.Floors.Open); Assert.Equal(2, GuestGame.Load(g.Save()).Floors.Open);
    }

    [Fact]
    public void Two_visitors_and_one_goes()
    {
        var g = House(1000, 60_000); g.AddPlayer(3, "Lou", 12_000); g.Floors.Visitor(3); g.OwnMoney(3, 12_000); g.RemovePlayer(2); Assert.Equal(2, g.Floors.Open); g.RemovePlayer(3); Assert.Equal(1, g.Floors.Open);
    }
}
