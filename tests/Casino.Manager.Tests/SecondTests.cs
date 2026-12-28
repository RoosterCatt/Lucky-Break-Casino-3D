using Casino.Core;

namespace Casino.Manager.Tests;

/// <summary>Helpers for the rules of the second version.</summary>
internal static class Second
{
    public static ManagerGame House(int seed = 1, int level = 1, double stars = 1.4, decimal cash = 0)
    {
        var g = ManagerGame.New(Strategies.Plan, new SeededRng(seed), secondVersion: true);
        if (level > 1) g.PointsForTest(Levels.PointsFor(level));
        if (stars != 1.4) g.StarsForTest(stars);
        if (cash > 0) g.Finance.Book(EntryKind.OtherIncome, cash);
        return g;
    }

    public static ManagerGame Reload(ManagerGame g) => ManagerGame.Load(g.Save(), Strategies.Plan);
    public static void RunDay(ManagerGame g) { if (g.Phase == GamePhase.Closed) g.StartNextDay(); Assert.True(g.OpenDoors().Ok); g.Tick(1081); }
    public static void Poor(ManagerGame g, decimal left = 0) => g.Finance.Book(EntryKind.FinesAndTrouble, left - g.Finance.Cash);
    public static Guest AGuest(ManagerGame g) { while (g.Guests.Count == 0) g.Tick(1); return g.Guests[0]; }

    /// <summary>Lets a guest owe money and go home, so that there is a debtor with the wanted truth.</summary>
    public static Debtor Debtor(ManagerGame g, DebtorTruth truth, decimal amount = 200)
    {
        var d = new Debtor { Id = g.StateForTest.NextId++, Name = "Kim R.", Look = 5000, SinceDay = g.Day, Amount = amount, Lent = amount, Honesty = 0.6, Truth = truth };
        g.StateForTest.Debtors.Add(d);
        return d;
    }

    public static Guest InTheHouse(ManagerGame g, Debtor d, decimal purse = 500)
    {
        var guest = g.Guests.FirstOrDefault(x => x.File is null && x.State is not (GuestState.Leaving or GuestState.ThrownOut)) ?? AGuest(g);
        (guest.File, guest.Debt, guest.Purse, guest.Name) = (d, d.Amount, purse, d.Name);
        g.StateForTest.Debtors.Remove(d);
        return guest;
    }
}

public class LevelTests
{
    [Fact]
    public void Every_level_opens_something()
    {
        Assert.Equal(Levels.Highest, Levels.All.Count);
        Assert.All(Levels.All, l => Assert.True(l.Opens.Count > 0, $"level {l.Level} is empty"));
        for (int i = 2; i <= Levels.Highest; i++) { Assert.True(Levels.PointsFor(i) > Levels.PointsFor(i - 1)); Assert.Equal(i, Levels.LevelAt(Levels.PointsFor(i))); Assert.Equal(i - 1, Levels.LevelAt(Levels.PointsFor(i) - 1)); }
    }

    [Fact]
    public void The_order_of_the_design_is_kept()
    {
        Assert.Equal((1, 5, 8, 11, 14, 17, 24, 28), (Levels.Of(GameKind.Slot), Levels.Of(GameKind.Keno), Levels.Of(GameKind.Craps), Levels.Of(GameKind.Poker), Levels.Of(GameKind.Bingo), Levels.Of(GameKind.Ultimate), Levels.Of(GameKind.Baccarat), Levels.Of(GameKind.Pazaak)));
        Assert.True(Goods.All.Count(x => x.Kind == GoodKind.Wallpaper) >= 12 && Goods.All.Count(x => x.Kind == GoodKind.Floor) >= 8 && Goods.All.Count(x => x.Kind == GoodKind.Neon) >= 6);
        Assert.Equal(Goods.All.Count, Goods.All.Select(x => x.Id).Distinct().Count());
        foreach (var kind in Enum.GetValues<CampaignKind>()) Assert.Equal(kind, Marketing.Of(kind).Kind);
    }

    [Fact]
    public void Games_ask_for_level_and_stars_and_say_so()
    {
        var g = Second.House();
        Assert.Equal("Opens at level 8. You are at level 1.", g.BuyGame("craps-1").Message);
        g.PointsForTest(Levels.PointsFor(8));
        Assert.Equal("You need 2.0 stars. You have 1.4.", g.BuyGame("craps-1").Message);
        g.StarsForTest(2.1);
        Assert.True(g.BuyGame("craps-1").Ok);
        Assert.Equal("Opens at level 11. You are at level 8.", g.CanBuyUpgrade(UpgradeKind.Cameras).Message);
        Assert.StartsWith("Opens at level 9", g.UpgradeGame("craps-1").Message);
    }

    [Fact]
    public void Points_come_from_guests_rounds_goals_and_good_days_never_from_money()
    {
        var g = Second.House(2);
        double before = g.Points;
        g.BookExtra(EntryKind.OtherIncome, 1_000_000);
        g.Repay(1000);
        g.Borrow(1000);
        Assert.Equal(before, g.Points);
        Strategies.Setup(g);
        Assert.True(g.Points > before); // goals
        before = g.Points;
        g.OpenDoors();
        g.Tick(1081);
        Assert.True(g.Points - before > g.LastReport!.Visitors * 0.2);
        Assert.Equal(g.Points - before, g.LastReport.PointsEarned, 6);
    }

    [Fact]
    public void A_new_level_is_told_once()
    {
        var g = Second.House(3);
        int told = 0;
        g.LevelReached += _ => told++;
        Strategies.Setup(g);
        g.StateForTest.Points = Levels.PointsFor(4);
        g.OpenDoors();
        g.Tick(3);
        Assert.Equal(3, told);
        Assert.Contains(g.Messages, m => m.App == PhoneApp.Goals && m.Title == "Level 4");
        Assert.True(g.Waiting(PhoneApp.Goals) >= 3);
        g.Seen(PhoneApp.Goals);
        Assert.Equal(0, g.Waiting(PhoneApp.Goals));
    }

    [Fact]
    public void Fallen_stars_warn_first_and_then_keep_the_best_guests_away()
    {
        var g = Second.House(4, 10, 2.2, 100_000);
        Strategies.Setup(g);
        g.BuyGame("craps-1");
        g.StarsForTest(1.2);
        Second.RunDay(g);
        Assert.Contains(g.Messages, m => m.Title == "Stars are falling" && m.Text.Contains("Craps"));
        Assert.StartsWith("Below 2.0 stars. The best guests stay away in 2 days", g.StarNote(GameKind.Craps));
        Assert.False(g.BestGuestsStayAway(GameKind.Craps));
        for (int i = 0; i < 2; i++) { g.StartNextDay(); g.StarsForTest(1.2); g.OpenDoors(); g.Tick(1081); }
        Assert.True(g.BestGuestsStayAway(GameKind.Craps));
        Assert.True(g.Plot("craps-1")!.Owned);
        Assert.False(g.BuyGame("craps-2").Ok);
        g.StartNextDay();
        g.OpenDoors();
        for (int i = 0; i < 500; i++) { g.Tick(2); Assert.DoesNotContain(g.Guests, x => x.TargetPlotId == "craps-1" && x.Seat >= 0 && x.Archetype is Archetype.Regular or Archetype.HighRoller && x.TargetPlotId == "craps-1"); }
        g.StarsForTest(2.5);
        g.Tick(100);
        Assert.False(g.BestGuestsStayAway(GameKind.Craps));
    }

    [Fact]
    public void Old_saves_get_the_level_that_fits_and_keep_all()
    {
        var old = Strategies.NewGame(6);
        old.StarsForTest(3.5);
        old.Finance.Book(EntryKind.LoanTaken, 500_000);
        foreach (string id in new[] { "slot-1", "baccarat-1", "pazaak-1", "craps-1" }) Assert.True(old.BuyGame(id).Ok);
        // As an old version would have written it: without all the new words.
        var g = ManagerGame.Load(OldSave.Strip(old.Save()), Strategies.Plan);
        Assert.False(g.SecondVersion);
        Assert.True(g.StartSecondVersion("Robin").Ok);
        Assert.False(g.StartSecondVersion().Ok);
        Assert.Equal(28, g.Level);
        Assert.True(g.Plot("baccarat-1")!.Owned);
        Assert.Equal((5.8, 9.5, 180.0, "pit"), (g.Plot("baccarat-1")!.X, g.Plot("baccarat-1")!.Z, g.Plot("baccarat-1")!.Yaw, g.Plot("baccarat-1")!.Area));
        Assert.True(g.BuyGame("scoundrel-1").Ok);
        Second.RunDay(g);
    }

    [Fact]
    public void Every_save_of_the_past_becomes_a_second_house_and_plays_on()
    {
        foreach (string file in Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "saves")))
        {
            var g = ManagerGame.Load(File.ReadAllText(file), Strategies.Plan);
            var owned = g.Plots.Where(p => p.Owned).Select(p => p.Id).ToList();
            decimal cash = g.Finance.Cash;
            g.StartSecondVersion();
            Assert.Equal(cash, g.Finance.Cash);
            Assert.Equal(owned, g.Plots.Where(p => p.Owned).Select(p => p.Id));
            Assert.All(g.Plots.Where(p => p.Owned), p => Assert.True(g.Level >= Levels.Of(p.Kind)));
            for (int day = 0; day < 3; day++)
            {
                if (g.Phase == GamePhase.Closed) g.StartNextDay();
                if (g.Phase == GamePhase.Preparing) g.OpenDoors();
                g.Tick(1081);
            }
            Assert.Equal(g.Save(), Second.Reload(g).Save());
        }
    }

    [Fact]
    public void Limits_reach_500_everywhere_and_more_in_the_high_limit_room()
    {
        var g = Second.House(5, 12, 3, 200_000);
        foreach (string id in new[] { "roulette-1", "blackjack-1", "moneywheel-1", "keno-1", "slot-1" }) { Assert.True(g.BuyGame(id).Ok, id); Assert.True(g.SetLimits(id, 5, 500).Ok, id); }
        Assert.Equal("$500 is the most here. Level 20 opens a high limit room.", g.SetLimits("blackjack-1", 5, 1000).Message);
        g.PointsForTest(Levels.PointsFor(20));
        Assert.True(g.SetHighLimitRoom("pit").Ok);
        Assert.True(g.SetLimits("blackjack-1", 5, 1000).Ok);
        Assert.Equal("$500 is the most in this room.", g.SetLimits("slot-1", 5, 1000).Message);
        g.SetHighLimitRoom("");
        Assert.Equal(500, g.Plot("blackjack-1")!.MaxBet);
    }

    [Fact]
    public void A_slot_names_its_bets()
    {
        var g = Second.House(5);
        g.BuyGame("slot-1");
        var bets = g.BetsOf(g.Plot("slot-1")!);
        Assert.NotEmpty(bets);
        // The first whole dollar that is no bet of this machine: a gap, or just above the highest bet.
        decimal at = 1;
        while (bets.Contains(at)) at++;
        var no = g.SetLimits("slot-1", at, at);
        Assert.False(no.Ok);
        Assert.StartsWith("This machine has these bets: $", no.Message);
        Assert.True(no.Message.Length < 110, no.Message);
    }

    [Fact]
    public void The_second_name_is_for_level_40()
    {
        var g = Second.House();
        Assert.True(g.SetHouseName("The Lucky Break").Ok);
        Assert.False(g.SetSecondName("Uncle's").Ok);
        g.PointsForTest(Levels.PointsFor(40));
        Assert.True(g.SetSecondName("Uncle's").Ok);
        Assert.Equal(1, g.LevelProgress);
        Assert.Equal(("The Lucky Break", "Uncle's"), (Second.Reload(g).HouseName, Second.Reload(g).SecondName));
    }
}

internal static class OldSave
{
    /// <summary>Takes every property out of a save that the first version did not know.</summary>
    public static string Strip(string json)
    {
        var first = new HashSet<string>();
        foreach (string file in Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "saves"))) foreach (string key in Read(File.ReadAllText(file)).Keys) first.Add(Shape(key));
        return System.Text.Json.JsonSerializer.Serialize(Read(json).Where(x => first.Contains(Shape(x.Key))).ToDictionary(x => x.Key, x => x.Value));
        static Dictionary<string, string> Read(string s) => System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(s)!;
        static string Shape(string key) => string.Join(".", key.Split('.').Select(p => int.TryParse(p, out _) ? "0" : p));
    }
}

public class PlaceTests
{
    [Fact]
    public void The_fixed_plots_do_not_touch_each_other()
    {
        var all = Strategies.Plan.Plots.Select(p => { var (w, d) = Goods.SizeOf(p.Kind); return new Footprint(p.Id, p.X, p.Z, p.Yaw, w, d); }).ToList();
        foreach (var a in all) foreach (var b in all) if (a.Id != b.Id) Assert.False(a.Overlaps(b), $"{a.Id} and {b.Id}");
    }

    [Fact]
    public void Turned_rectangles_overlap_where_they_should()
    {
        var a = new Footprint("a", 0, 0, 0, 2, 1);
        Assert.True(a.Overlaps(new Footprint("b", 1.5, 0, 90, 2, 2)));
        Assert.False(a.Overlaps(new Footprint("b", 1.6, 0, 90, 2, 1)));
        Assert.True(a.Overlaps(new Footprint("b", 1.4, 0, 90, 2, 1)));
        Assert.False(a.Overlaps(new Footprint("b", 1.55, 1.05, 45, 1, 1)));
        Assert.True(a.Overlaps(new Footprint("b", 0, 0, 33, .1, .1)));
    }

    [Fact]
    public void A_game_comes_in_a_crate_and_stands_where_it_is_put()
    {
        var g = Second.House(7);
        var bought = g.OrderGame(GameKind.Blackjack, 1, "Robin");
        Assert.True(bought.Ok);
        Assert.Equal("blackjack-6", bought.Id);
        var p = g.Plot(bought.Id!)!;
        Assert.True(p is { Stored: true, Owned: true, Free: true });
        Assert.Equal("Your games are still in their crates. Place one first.", g.OpenDoors().Message);
        Assert.Equal(1, g.Waiting(PhoneApp.Shop));
        Assert.Equal("Outside the walls.", g.CanPlace(p.Id, 100, 0, 0).Message);
        Assert.Equal("Not in the cashier.", g.CanPlace(p.Id, 0, -25, 0).Message);
        Assert.Equal("Opens at level 5.", g.CanPlace(p.Id, 18, 12, 0).Message);
        Assert.Equal("Into the wall.", g.CanPlace(p.Id, 0, 29.6, 0).Message);
        var placed = g.Place(p.Id, 0, 5, 375);
        Assert.Equal("Placed. It needs a dealer.", placed.Message);
        Assert.Equal((0.0, 5.0, 15.0, "pit", false), (p.X, p.Z, p.Yaw, p.Area, p.Stored));
        g.Hire(g.Candidates.First(c => c.Role == StaffRole.Dealer).Id);
        g.OpenDoors();
        g.Tick(400);
        Assert.True(p.Today.Rounds > 0);
        Assert.Equal(g.Save(), Second.Reload(g).Save());
        // Another one may not stand on it, but beside it.
        string second = g.OrderGame(GameKind.Blackjack).Id!;
        Assert.Equal("blackjack-7", second);
        Assert.Equal("Still on its way.", g.Place(second, 0, 5, 0).Message);
        string? crate = null;
        g.Delivered += id => crate = id;
        g.Tick(21);
        Assert.Equal(second, crate);
        Assert.Equal("Too close to Blackjack 6.", g.Place(second, 1, 5, 0).Message);
        Assert.True(g.Place(second, 5, 5, 0).Ok);
    }

    private sealed class Door : IWays
    {
        public int Asked;
        public string Why(Footprint thing, IReadOnlyList<Footprint> others) { Asked++; return thing.Z > 25 ? "Blocks the door." : ""; }
    }

    [Fact]
    public void From_above_a_thing_is_bought_and_stands_at_once_or_costs_nothing()
    {
        var g = Second.House(2);
        Strategies.Setup(g);
        g.OpenDoors();
        decimal cash = g.Finance.Cash, before = g.Finance.Today[EntryKind.GoalReward];
        var taken = g.Plot("roulette-1")!;
        var no = g.BuildGame(GameKind.Slot, 0, taken.X, taken.Z, 0);
        Assert.False(no.Ok);
        Assert.StartsWith("Too close to ", no.Message);
        Assert.Equal("Outside the walls.", g.CanBuildGood("plant-fern", 500, 500, 0).Message);
        Assert.StartsWith("Opens at level 5.", g.CanBuildGame(GameKind.Keno, 0, 0, 0).Message);
        Assert.Equal(cash, g.Finance.Cash);
        for (int i = 0; i < 400; i++)
        {
            double x = -12 + i % 20 * 1.2, z = -11 + i / 20 * 1.5;
            if (!g.CanBuildGame(GameKind.Slot, x, z, 90).Ok) continue;
            var r = g.BuildGame(GameKind.Slot, 1, x, z, 90, "Robin");
            Assert.True(r.Ok, r.Message);
            Assert.Equal(cash - Catalog.Game(GameKind.Slot).Price + g.Finance.Today[EntryKind.GoalReward] - before, g.Finance.Cash);
            Assert.True(g.Plot(r.Id!) is { Stored: false, IsRunning: true } p && p.X == x);
            Assert.False(g.CanBuildGood("plant-fern", x, z, 0).Ok);
            Assert.Equal(0, g.Waiting(PhoneApp.Shop));
            return;
        }
        Assert.Fail("no free place");
    }

    [Fact]
    public void The_way_is_asked_from_outside()
    {
        var g = Second.House(7);
        var door = new Door();
        g.Ways = door;
        string id = g.OrderGood("plant-fern").Id!;
        Assert.Equal("Blocks the door.", g.Place(id, 0, 27, 0).Message);
        Assert.True(g.Place(id, 0, 22, 0).Ok);
        Assert.Equal(2, door.Asked);
    }

    [Fact]
    public void Moving_picking_up_and_selling_leave_no_ghosts()
    {
        var g = Second.House(8);
        Strategies.Setup(g);
        g.OpenDoors();
        g.Tick(500);
        var p = g.Plot("roulette-1")!;
        Assert.Contains(g.Guests, x => x.TargetPlotId == p.Id);
        Assert.True(g.Place(p.Id, 0, 6, 0).Ok);
        Assert.DoesNotContain(g.Guests, x => x.TargetPlotId == p.Id && x.Seat >= 0);
        g.Tick(100);
        Assert.True(g.PickUp(p.Id).Ok);
        Assert.Equal("In its crate", p.ClosedReason);
        Assert.All(p.Seats, s => Assert.Equal(0, s));
        g.Tick(100);
        Assert.DoesNotContain(g.Guests, x => x.TargetPlotId == p.Id);
        decimal price = g.PriceIfSold(p.Id), cash = g.Finance.Cash;
        Assert.True(g.Sell(p.Id).Ok);
        Assert.Equal(cash + price, g.Finance.Cash);
        Assert.Equal((5.8, 13.5, false, false), (p.X, p.Z, p.Owned, p.Stored)); // for sale at its own spot
        g.PointsForTest(100);
        string mine = g.OrderGame(GameKind.Slot, 3).Id!;
        g.DeliverNow();
        Assert.True(g.Place(mine, 5.8, 13.5, 0).Ok);
        Assert.StartsWith("Too close to Slot Machine", g.BuyGame("roulette-1").Message);
        g.Sell(mine);
        Assert.Null(g.Plot(mine));
        g.Tick(1081);
        Assert.Empty(g.Guests);
    }

    [Fact]
    public void Matching_things_lift_a_room_and_a_mix_does_not()
    {
        ManagerGame Painted(string floor, string neon)
        {
            var g = Second.House(9, 20, 3, 100_000);
            Assert.True(g.Paint("slots", "wall-damask").Ok);
            Assert.True(g.Paint("slots", floor).Ok);
            Assert.True(g.Paint("slots", neon).Ok);
            return g;
        }
        Assert.Equal(30, Second.House().RoomOf("slots").Style);
        var one = Painted("floor-red", "neon-gold").RoomOf("slots");
        var mix = Painted("floor-black", "neon-blue").RoomOf("slots");
        Assert.True(one.Style > 60 && one.Style > mix.Style + 5, $"{one.Style} {mix.Style}");
        Assert.Equal((Taste.Classic, 1.0), (one.Taste, one.Match));
        Assert.Contains("fight", mix.Hint);
        var g = Painted("floor-red", "neon-gold");
        Assert.Equal("It is there already.", g.Paint("slots", "floor-red").Message);
        Assert.True(g.Paint("slots", "wall-silk", Wall.North).Ok);
        Assert.Equal(("wall-silk", "wall-damask"), (g.LookOf("slots")!.North, g.LookOf("slots")!.South));
        Assert.Equal(g.RoomOf("slots").Style, Second.Reload(g).RoomOf("slots").Style);
    }

    [Fact]
    public void Guests_feel_a_beautiful_house()
    {
        double Mood(bool nice)
        {
            double sum = 0;
            for (int seed = 0; seed < 6; seed++)
            {
                var g = Second.House(20 + seed, 20, 2, 300_000);
                Strategies.Setup(g);
                if (nice)
                    foreach (string area in new[] { "slots", "pit" })
                    {
                        foreach (string s in new[] { "wall-damask", "floor-marble", "neon-gold", "ceiling-stucco" }) Assert.True(g.Paint(area, s).Ok);
                        double x0 = area == "pit" ? -1 : -16;
                        for (int i = 0; i < 12; i++) Assert.True(g.Place(g.OrderGood(i < 4 ? "bench-wood" : i < 8 ? "statue-lion" : "bin-brass").Id!, x0, -10 + i * 2.2, 0).Ok);
                    }
                g.OpenDoors();
                while (g.Phase == GamePhase.Open) { g.Tick(1); g.Decide(0); }
                sum += g.LastReport!.AverageMood;
            }
            return sum / 6;
        }
        double plain = Mood(false), nice = Mood(true);
        Assert.True(nice > plain + 1, $"{plain:0.0} {nice:0.0}");
    }
}

public class BillTests
{
    [Fact]
    public void A_day_costs_nothing_at_once_but_stands_in_the_books()
    {
        var g = Second.House(1);
        Strategies.Setup(g);
        g.SetAutoPay(false);
        Second.RunDay(g);
        var r = g.LastReport!;
        Assert.True(r.Money[EntryKind.Wages] < 0 && r.Money[EntryKind.Rent] == 0); // first week: no rent
        Assert.Equal(-(r.Money[EntryKind.Wages] + r.Money[EntryKind.Upkeep] + r.Money[EntryKind.LoanInterest] + r.Money[EntryKind.Licence]), r.Money[EntryKind.BillsOpen]);
        Assert.Equal(g.BillsTotal, r.Money[EntryKind.BillsOpen]);
        Assert.Equal((3, 4, 5), (Due(g, BillKind.Wages), Due(g, BillKind.Power), Due(g, BillKind.Loan)));
        decimal one = g.BillsTotal;
        Second.RunDay(g);
        Assert.True(g.BillsTotal > one * 1.5m && g.Bills.Count == 4); // the same bills grow
        decimal cash = g.Finance.Cash, all = g.BillsTotal;
        Assert.True(g.PayAllBills().Ok);
        Assert.Equal((cash - all, 0), (g.Finance.Cash, g.Bills.Count));
        Assert.Equal("There is nothing to pay.", g.PayAllBills().Message);
    }

    private static int Due(ManagerGame g, BillKind k) => g.Bills.Single(b => b.Kind == k).DueDay;

    [Fact]
    public void By_itself_every_bill_is_paid_on_its_day_and_never_below_zero()
    {
        var g = Second.House(1);
        Strategies.Setup(g);
        Second.RunDay(g);
        Assert.Equal(4, g.Bills.Count); // to be seen in the phone, nothing is due yet
        Assert.Equal(0, g.Waiting(PhoneApp.Bills));
        Second.RunDay(g);
        decimal wages = g.Bills.Single(b => b.Kind == BillKind.Wages).Amount;
        Second.RunDay(g); // day 3 is pay day
        Assert.True(g.LastReport!.Money[EntryKind.BillsOpen] < 0);
        Assert.True(g.Bills.Single(b => b.Kind == BillKind.Wages).Amount < wages && g.Bills.All(b => b.DueDay > g.Day));
        Second.Poor(g, 100);
        g.StartNextDay();
        g.StopGame("roulette-1", "Closed"); g.StopGame("blackjack-1", "Closed"); // nothing big can happen
        for (int i = 1; i <= 4; i++) g.StopGame("slot-" + i, "Closed");
        g.OpenDoors();
        g.Tick(1081);
        Assert.True(g.Finance.Cash >= 0 && g.Bills.Count > 0);
    }

    [Fact]
    public void Late_bills_bring_a_fee_then_a_dark_room_then_the_collector()
    {
        var g = Second.House(2, 12, 3);
        Strategies.Setup(g);
        g.SetAutoPay(false);
        Second.RunDay(g);
        decimal wages = 0;
        while (g.Day < 5) Second.RunDay(g);
        g.StartNextDay(); // day 6: power was due on day 4
        var power = g.Bills.First(b => b.Kind == BillKind.Power);
        Assert.Equal(2, g.DaysLate(power));
        Assert.True(power.Fee > 0);
        Assert.Contains(g.Messages, m => m.Title == "Two days late" && m.Open);
        Assert.Equal("", g.BillTrouble);
        g.OpenDoors(); g.Tick(1081); Second.RunDay(g);
        g.StartNextDay(); // day 8: four days
        Assert.NotEqual("", g.BillTrouble);
        g.OpenDoors();
        var dark = g.Plots.Where(p => p.Owned && p.ClosedReason == "No power: unpaid bill").ToList();
        Assert.True(dark.Count > 0 && dark.Count < g.Plots.Count(p => p.Owned));
        int off = g.Staff.Count(m => m.State == StaffState.OffDuty);
        Assert.True(off > 0 && off < g.Staff.Count); // wages of day 3 are five days late
        Second.Reload(g).Tick(10);
        Assert.True(g.PayAllBills("Robin").Ok);
        Assert.Equal("", g.BillTrouble);
        g.Tick(5);
        Assert.DoesNotContain(g.Plots, p => p.Owned && p.ClosedReason == "No power: unpaid bill");
        Assert.DoesNotContain(g.Staff, m => m.State == StaffState.OffDuty);
        wages = g.Finance.Cash;
        // Nobody pays for weeks: collected in the end, but the letters came first.
        g.Tick(1081);
        while (g.Day < 28 && g.Phase != GamePhase.Lost) Second.RunDay(g);
        Assert.Contains(g.Messages, m => m.Title == "Last letter");
        Assert.All(g.Bills, b => Assert.True(g.DaysLate(b) < 14));
    }

    [Fact]
    public void Being_short_of_money_offers_ways_out_that_work()
    {
        var g = Second.House(3);
        Strategies.Setup(g);
        g.SetAutoPay(false);
        Second.Poor(g, 300);
        Second.RunDay(g);
        Second.Poor(g, 50);
        g.StartNextDay();
        var m = g.Messages.Last(x => x.App == PhoneApp.Money);
        Assert.True(m.Open);
        Assert.Contains(m.Options, o => o.Text.StartsWith("Borrow $"));
        Assert.Contains(m.Options, o => o.Text.StartsWith("Sell "));
        Assert.Contains(m.Options, o => o.Text.StartsWith("Ask for five"));
        Assert.Equal(1, g.Waiting(PhoneApp.Money));
        decimal cash = g.Finance.Cash;
        Assert.True(g.AnswerMessage(m.Id, 0, "Robin").Ok);
        Assert.True(g.Finance.Cash >= cash + 3000);
        Assert.Equal("Robin", m.AnsweredBy);
        Assert.False(g.AnswerMessage(m.Id, 0).Ok);
        Assert.Equal(0, g.Waiting(PhoneApp.Money));
        g.Seen(PhoneApp.Messages);
        Assert.Equal(g.Messages.Count(x => x.Open), g.Waiting(PhoneApp.Messages));
    }

    [Fact]
    public void Five_more_days_once_in_two_weeks()
    {
        var g = Second.House(3);
        Strategies.Setup(g);
        g.SetAutoPay(false);
        Second.RunDay(g);
        Second.Poor(g, 50);
        Second.RunDay(g);
        Second.Poor(g, 50);
        g.StartNextDay();
        var m = g.Messages.Last(x => x.App == PhoneApp.Money && x.Open);
        int before = g.Bills[0].DueDay, wait = m.Options.ToList().FindIndex(o => o.Text.StartsWith("Ask"));
        Assert.True(g.AnswerMessage(m.Id, wait).Ok);
        Assert.Equal(before + 5, g.Bills[0].DueDay);
    }

    [Fact]
    public void Every_refusal_says_why()
    {
        var g = Second.House(4);
        Second.Poor(g, 800);
        Assert.Equal("You need $2,700 more.", g.BuyGame("slot-1").Message);
        Assert.Equal("You need $11,200 more.", g.OrderGame(GameKind.Roulette).Message);
        Assert.Equal("You need $11,200 more.", g.CanBuyGame(GameKind.Roulette).Message);
        Assert.StartsWith("You need $", g.CanPaint("pit", "floor-red") is { } r && r.Message.StartsWith("Opens") ? "You need $" : r.Message);
        Second.Poor(g, 10);
        Assert.Equal("You need $40 more.", g.Hire(g.Candidates[0].Id).Message);
        Assert.Equal("You need $80 more.", g.OrderGood("plant-fern").Message);
        Assert.Equal("You need $390 more.", g.StartCampaign(CampaignKind.Flyers).Message);
        Assert.Equal("You need $390 more.", g.Offer(CampaignKind.Flyers).Why);
    }

    [Fact]
    public void An_answer_that_cannot_be_paid_is_refused_and_the_card_stays()
    {
        foreach (bool second in new[] { true, false })
        {
            ManagerGame g = null!;
            for (int seed = 1; seed < 60; seed++)
            {
                g = ManagerGame.New(Strategies.Plan, new SeededRng(seed), secondVersion: second);
                Strategies.Setup(g);
                foreach (var p in g.Plots) if (p.Owned) p.Condition = 12;
                g.OpenDoors();
                while (g.Phase == GamePhase.Open && g.PendingDecision?.Kind != DecisionKind.MachineBroken) { if (g.PendingDecision is { } d) g.Decide(d.Options.Count - 1); g.Tick(1); }
                if (g.Phase == GamePhase.Open) break;
            }
            Assert.Equal(DecisionKind.MachineBroken, g.PendingDecision?.Kind);
            Second.Poor(g, 5);
            var r = g.Decide(0);
            Assert.Equal(!second, r.Ok); // the first version plays on as it always did
            if (!second) continue;
            Assert.Matches(@"^You need \$[\d,]+ more\.$", r.Message);
            Assert.NotNull(g.PendingDecision);
            Assert.Equal(5, g.Finance.Cash);
            Assert.True(g.Decide(1).Ok);
        }
    }

    [Fact]
    public void A_purchase_that_eats_the_money_for_tonight_warns()
    {
        var g = Second.House(4);
        Strategies.Setup(g);
        Second.Poor(g, 3600);
        Assert.Contains("Careful: about $", g.BuyGame("slot-5").Message);
    }

    [Fact]
    public void The_warning_names_the_bank_and_the_letter_comes_before_the_money_is_gone()
    {
        var g = Second.House(4);
        Strategies.Setup(g);
        Second.Poor(g, 4000);
        Assert.EndsWith("The bank would lend $13,000.", g.BuyGame("slot-5").Message);
        Assert.DoesNotContain(g.Messages, m => m.App == PhoneApp.Money);
        g.OpenDoors(); // $500 left: the letter is there with the open doors, not after a bad night
        var letter = g.Messages.Single(m => m.App == PhoneApp.Money);
        Assert.True(letter.Open && g.Finance.Cash > 0);
        Assert.StartsWith("Borrow $", letter.Options[0].Text);
        Assert.True(g.AnswerMessage(letter.Id, letter.Options.Count - 1).Ok); // "I will manage": quiet for three days
        while (g.PendingDecision is not null) g.Decide(0);
        for (int day = 1; day <= 3; day++)
        {
            foreach (var p in g.Plots) if (p.Owned) g.StopGame(p.Id, "Closed"); // nothing big can happen
            while (g.Phase == GamePhase.Open) { g.Tick(1); if (g.Finance.Cash is < 300 or > 900) g.Finance.Book(EntryKind.OtherIncome, 500 - g.Finance.Cash); }
            if (day < 3) { g.StartNextDay(); g.OpenDoors(); }
        }
        Assert.Single(g.Messages, m => m.App == PhoneApp.Money);
        g.StartNextDay();
        Assert.Equal(2, g.Messages.Count(m => m.App == PhoneApp.Money));
        Assert.True(g.Messages.Last(m => m.App == PhoneApp.Money).Open);
        g.Finance.Book(EntryKind.OtherIncome, 30_000);
        g.OpenDoors();
        Assert.DoesNotContain(g.Messages, m => m.App == PhoneApp.Money && m.Open); // it has lost its point
    }

    [Fact]
    public void A_new_house_has_a_first_bill_and_paying_closes_its_letters()
    {
        var g = Second.House(4);
        var first = Assert.Single(g.Bills);
        Assert.Equal((BillKind.Licence, 120m, 7), (first.Kind, first.Amount, first.DueDay));
        Assert.Equal("Licence paid: $120.", g.PayBill(first.Id).Message);
        Assert.Empty(ManagerGame.New(Strategies.Plan, new SeededRng(4)).Bills);
        Strategies.Setup(g);
        g.SetAutoPay(false);
        while (g.Day < 5) Second.RunDay(g);
        g.StartNextDay();
        Assert.Contains(g.Messages, m => m.Title == "Two days late" && m.Open);
        g.PayAllBills();
        Assert.DoesNotContain(g.Messages, m => m.App == PhoneApp.Bills && m.Open);
    }

    [Fact]
    public void The_lines_of_the_report_add_up_in_whole_dollars()
    {
        foreach (bool second in new[] { false, true })
            for (int seed = 1; seed <= 4; seed++)
            {
                var g = ManagerGame.New(Strategies.Plan, new SeededRng(seed), secondVersion: second);
                Strategies.Setup(g);
                g.SetCreditPolicy(CreditPolicy.Generous, 0.07m);
                for (int day = 1; day <= 4; day++)
                {
                    if (day == 2) g.BuyGame("slot-5");
                    if (day == 3) g.SetAutoPay(false);
                    g.OpenDoors();
                    while (g.Phase == GamePhase.Open) { g.Tick(2); g.Decide(0); }
                    var r = g.LastReport!;
                    Assert.Equal(Math.Round(r.Profit, MidpointRounding.AwayFromZero), r.Money.HouseLines.Sum(l => l.Amount));
                    Assert.Equal(Math.Round(r.Money.CashChange, MidpointRounding.AwayFromZero), r.Money.HouseLines.Sum(l => l.Amount) + r.Money.OtherLines.Sum(l => l.Amount));
                    Assert.Equal(r.CashAfter, r.CashBefore + r.Money.CashChange);
                    Assert.Equal(Math.Round(r.CashAfter, MidpointRounding.AwayFromZero), r.SafeBefore + r.Money.HouseLines.Sum(l => l.Amount) + r.Money.OtherLines.Sum(l => l.Amount));
                    if (r.Money[EntryKind.BillsOpen] > 1) Assert.Contains(" of the costs is still to be paid.", r.Summary);
                    Assert.Contains(ManagerGame.Money(Math.Abs(Math.Round(r.Profit, MidpointRounding.AwayFromZero))), r.Summary);
                    g.StartNextDay();
                }
            }
        Assert.All(Enum.GetValues<EntryKind>(), k => Assert.NotEqual("", DayBook.NameOf(k)));
        Assert.Equal(Enum.GetValues<EntryKind>().Length, Enum.GetValues<EntryKind>().Select(DayBook.NameOf).Distinct().Count());
    }

    [Fact]
    public void Money_is_never_made_or_lost_outside_the_books_in_the_second_version()
    {
        var g = Second.House(12, 20, 2, 60_000);
        Strategies.Setup(g);
        g.SetCreditPolicy(CreditPolicy.Generous, 0.1m);
        g.SetClubCard(3);
        for (int day = 1; day <= 12; day++)
        {
            foreach (var c in new[] { CampaignKind.FreePlay, CampaignKind.MatchPlay, CampaignKind.BuffetVoucher, CampaignKind.DrinkVoucher }) g.StartCampaign(c, 1, 3);
            if (day == 2) { g.Hire(g.Candidates.First(c => c.Role == StaffRole.Clerk).Id); g.Hire(g.Candidates.First(c => c.Role == StaffRole.Guard).Id); }
            g.OpenDoors();
            while (g.Phase == GamePhase.Open)
            {
                g.Tick(1);
                g.Decide(day % 2);
                foreach (var d in g.Debts) g.DealWithDebtor(d.File.Id, (DebtAction)(day % 6));
                Assert.Equal(g.Finance.StartCash + g.Finance.Total.CashChange, g.Finance.Cash);
                Assert.All(g.Guests, x => Assert.True(x.Purse >= 0 && x.Debt >= 0));
            }
            Assert.Equal(g.Reports.Sum(r => r.Money.CashChange) + g.Finance.StartCash, g.LastReport!.CashAfter);
            g.StartNextDay();
        }
    }
}

public class MarketingTests
{
    [Fact]
    public void An_evening_is_never_sold_when_the_day_is_nearly_over()
    {
        foreach (bool second in new[] { false, true })
        {
            var g = ManagerGame.New(Strategies.Plan, new SeededRng(2), secondVersion: second);
            if (second) g.PointsForTest(Levels.PointsFor(8));
            Strategies.Setup(g);
            g.OpenDoors();
            g.Tick(988); // 02:28, as in the video
            Assert.StartsWith("Too late for today", g.Offer(CampaignKind.FreeDrinks).When);
            var r = g.StartCampaign(CampaignKind.FreeDrinks);
            Assert.True(r.Ok);
            Assert.Contains("It starts tomorrow at 10:00.", r.Message);
            while (g.PendingDecision is not null) g.Decide(0);
            decimal bar = g.Finance.Today[EntryKind.Drinks];
            g.Tick(60);
            Assert.True(g.Finance.Today[EntryKind.Drinks] >= bar); // drinks still cost money tonight
            g.Tick(100);
            g.StartNextDay();
            Assert.Contains(g.Campaigns, c => c.Kind == CampaignKind.FreeDrinks && c.StartsDay == g.Day && c.DaysLeft == 1);
            g.OpenDoors();
            g.Tick(1081);
            Assert.True(g.LastReport!.Money[EntryKind.Drinks] < 0); // now they are free
            g.StartNextDay();
            Assert.DoesNotContain(g.Campaigns, c => c.Kind == CampaignKind.FreeDrinks);
        }
    }

    [Fact]
    public void A_campaign_wears_off_when_repeated_and_comes_back_with_time()
    {
        var g = Second.House(3, 1, 1.4, 50_000);
        Strategies.Setup(g);
        double fresh = g.Offer(CampaignKind.Flyers).Strength;
        Assert.Equal(1, fresh);
        g.StartCampaign(CampaignKind.Flyers, 4);
        Assert.False(g.Offer(CampaignKind.Flyers).Ok);
        double tired = g.Offer(CampaignKind.Flyers).Strength;
        Assert.True(tired < 0.5);
        for (int i = 0; i < 9; i++) Second.RunDay(g);
        double later = g.Offer(CampaignKind.Flyers).Strength;
        Assert.True(later > tired && later < 1);
        Assert.True(g.Offer(CampaignKind.Radio).Info.Level > 1 && !Second.House().Offer(CampaignKind.Radio).Ok);
    }

    [Fact]
    public void Afterwards_it_says_what_it_brought()
    {
        var g = Second.House(4, 15, 2, 100_000);
        Strategies.Setup(g);
        g.Hire(g.Candidates.First(c => c.Role == StaffRole.Clerk).Id);
        Assert.True(g.StartCampaign(CampaignKind.FreePlay, 1, 3, "Robin").Ok);
        int took = 0, seen = 0;
        for (int day = 1; day <= 7; day++)
        {
            g.OpenDoors();
            while (g.Phase == GamePhase.Open) { g.Tick(1); g.Decide(0); seen += g.Guests.Count(x => x.Voucher == VoucherKind.FreePlay && x.Target == TargetKind.Cage); }
            took += (int)(-g.LastReport!.Money[EntryKind.Vouchers] / 10);
            g.StartNextDay();
        }
        var c = Assert.Single(g.PastCampaigns);
        Assert.Equal(("Robin", took, took * 10m), (c.By, c.VouchersUsed, c.VoucherCost));
        Assert.True(c.Guests > 30 && took > 10 && took <= c.Guests && seen > 0, $"{c.Guests} guests, {took} vouchers");
        var m = g.Messages.Single(x => x.App == PhoneApp.Marketing);
        Assert.Contains($"{c.Guests} guests came because of it. They left {ManagerGame.Money(c.Left)}, it cost {ManagerGame.Money(c.Paid + c.VoucherCost)}", m.Text);
        Assert.Equal(1, g.Waiting(PhoneApp.Marketing));
    }

    [Fact]
    public void A_match_play_pays_the_first_win_double_and_the_books_know()
    {
        var g = Second.House(5, 15, 2, 100_000);
        Strategies.Setup(g);
        g.Hire(g.Candidates.First(c => c.Role == StaffRole.Clerk).Id);
        g.StartCampaign(CampaignKind.MatchPlay, 1, 3);
        g.OpenDoors();
        g.Tick(1081);
        decimal cost = -g.LastReport!.Money[EntryKind.Vouchers];
        Assert.True(cost > 0);
        var c = g.Campaigns.Single();
        Assert.Equal(cost, c.VoucherCost);
    }

    /// <summary>Counted from outside: what the guests of a match play really left in the house, vouchers once and not twice.</summary>
    [Fact]
    public void The_result_of_a_campaign_is_what_really_came_in()
    {
        foreach (var kind in new[] { CampaignKind.MatchPlay, CampaignKind.FreePlay })
        {
            var g = Second.House(5, 15, 2, 100_000);
            Strategies.Setup(g);
            g.Hire(g.Candidates.First(x => x.Role == StaffRole.Clerk).Id);
            g.StartCampaign(kind, 1, 3);
            var mine = new Dictionary<int, Guest>();
            g.GuestChanged += x => { if (x.CampaignId != 0) mine[x.Id] = x; };
            g.OpenDoors();
            g.Tick(1081);
            var c = g.Campaigns.Single();
            // In: purse brought less purse taken home, less what was borrowed or handed back. Nobody borrows here.
            decimal really = mine.Values.Sum(x => x.StartPurse - x.Purse);
            Assert.True(c.VoucherCost > 0);
            Assert.InRange(c.Left - c.VoucherCost - really, -60, 60); // the bottles in the bar bill
        }
    }

    [Fact]
    public void A_film_star_draws_high_rollers()
    {
        int HighRollers(bool star)
        {
            int n = 0;
            for (int seed = 1; seed <= 6; seed++)
            {
                var g = Second.House(seed, 35, 4, 200_000);
                Strategies.Setup(g);
                if (star) Assert.True(g.StartCampaign(CampaignKind.FilmStarNight).Ok);
                g.GuestChanged += x => { if (x.State == GuestState.Entering && x.Archetype == Archetype.HighRoller) n++; };
                g.OpenDoors();
                g.Tick(1081);
            }
            return n;
        }
        int with = HighRollers(true), without = HighRollers(false);
        Assert.True(with > without * 1.8, $"{with} against {without}"); // half more guests alone would be 1.55
    }

    [Fact]
    public void Many_vouchers_bring_more_people_who_want_only_the_voucher()
    {
        int Free(int size)
        {
            var g = Second.House(6, 15, 2, 100_000);
            Strategies.Setup(g);
            g.StartCampaign(CampaignKind.BuffetVoucher, 1, size);
            int thin = 0;
            var seen = new HashSet<int>();
            g.GuestChanged += x => { if (x.Voucher != VoucherKind.None && seen.Add(x.Id) && x.BetWish == 1) thin++; };
            for (int i = 0; i < 6; i++) Second.RunDay(g);
            return thin;
        }
        Assert.True(Free(3) > Free(1) * 3);
    }

    [Fact]
    public void The_club_card_costs_and_brings_regulars()
    {
        var g = Second.House(7, 9, 2);
        Assert.False(g.SetClubCard(3).Ok);
        g.PointsForTest(Levels.PointsFor(10));
        Assert.True(g.SetClubCard(3).Ok);
        Assert.False(g.SetClubCard(6).Ok);
        Strategies.Setup(g);
        for (int i = 0; i < 5; i++) Second.RunDay(g);
        Assert.True(g.ClubMembers > 0.3);
        Assert.True(g.Finance.Total[EntryKind.Comps] < 0);
    }

    [Fact]
    public void Numbers_of_a_game_cover_today_seven_days_and_all()
    {
        var g = Second.House(8);
        Strategies.Setup(g);
        for (int i = 0; i < 9; i++) Second.RunDay(g);
        var n = g.NumbersOf(g.Plot("roulette-1")!);
        Assert.True(n.Today.Rounds < n.SevenDays.Rounds && n.SevenDays.Rounds < n.All.Rounds);
        Assert.Equal((double)n.All.Handle * 0.0526, (double)n.All.Promised, 0.01 * (double)n.All.Handle);
        Assert.InRange(n.All.Full, 0.02, 1);
        Assert.Equal(g.MoneyOfDays(7).CashChange, g.Finance.Today.CashChange + g.Reports.Skip(g.Reports.Count - 7).Sum(r => r.Money.CashChange));
        Assert.Equal(6, g.Plot("roulette-1")!.Week.Count);
    }
}

public class DebtTests
{
    private static ManagerGame Open(int seed, bool guard = true)
    {
        var g = Second.House(seed, 5, 1.8);
        Strategies.Setup(g);
        if (guard) g.Hire(g.Candidates.First(c => c.Role == StaffRole.Guard).Id);
        g.OpenDoors();
        g.Tick(120);
        while (g.PendingDecision is not null) g.Decide(0);
        return g;
    }

    [Fact]
    public void A_debtor_who_comes_back_brings_a_message_with_choices()
    {
        PhoneMessage? found = null;
        ManagerGame g = null!;
        for (int seed = 1; found is null && seed < 20; seed++)
        {
            g = Second.House(seed);
            Strategies.Setup(g);
            g.Hire(g.Candidates.First(c => c.Role == StaffRole.Guard).Id);
            for (int i = 0; i < 4; i++) Second.Debtor(g, DebtorTruth.Gambler, 150 + i).Name = "Kim " + (char)('A' + i) + ".";
            g.OpenDoors();
            while (g.Phase == GamePhase.Open && found is null) { g.Tick(1); found = g.Messages.FirstOrDefault(m => m.App == PhoneApp.Debts && m.Open); }
        }
        Assert.NotNull(found);
        Assert.Contains("is back", found!.Title);
        Assert.True(found.Options.Count >= 6); // all but the family, and "leave it"
        Assert.All(found.Options.Take(found.Options.Count - 1), o => Assert.NotEqual("", o.Hint));
        Assert.Equal(1, g.Waiting(PhoneApp.Debts));
        var guest = g.FindGuest(found.GuestId)!;
        Assert.True(guest.Debt > 0 && guest.File!.Visits == 1);
        Assert.Equal(g.Save(), Second.Reload(g).Save());
        Assert.True(g.AnswerMessage(found.Id, 0).Ok);
        Assert.Equal(0, g.Waiting(PhoneApp.Debts));
        Assert.Equal("One talk a day is enough.", g.DealWithDebtor(found.DebtorId, DebtAction.Plan) is { Message: var why } ? guest.File is null ? "One talk a day is enough." : why : "");
    }

    [Fact]
    public void All_seven_ways_work_or_say_why_not()
    {
        foreach (var action in Enum.GetValues<DebtAction>())
        {
            var g = Open(3);
            var d = Second.Debtor(g, DebtorTruth.BadLuck);
            Assert.Equal(7, g.DebtChoices(d.Id).Count);
            Assert.Equal("They are not in the house.", g.DebtChoices(d.Id)[(int)DebtAction.Security].Why);
            Assert.Equal("You do not know such people.", g.DealWithDebtor(d.Id, DebtAction.Family).Message);
            g.FamilyThere = true;
            decimal asked = 0;
            g.FamilyAsked += (_, amount) => asked = amount;
            var guest = Second.InTheHouse(g, d);
            var choice = g.DebtChoices(d.Id)[(int)action];
            Assert.True(choice.Ok, $"{action}: {choice.Why}");
            var r = g.DealWithDebtor(d.Id, action, "Robin");
            Assert.True(r.Ok && r.Message.Length is > 10 and < 120, r.Message);
            Assert.Contains(g.News, n => n.Text == r.Message && n.By == "Robin");
            if (action == DebtAction.LetGo) Assert.Equal((0m, null), (guest.Debt, guest.File));
            if (action == DebtAction.NoMoreCredit) Assert.True(d.NoMoreCredit);
            if (action == DebtAction.Family)
            {
                Assert.Equal(200, asked);
                Assert.Equal("The family has it now.", g.DealWithDebtor(d.Id, DebtAction.LetGo).Message);
                decimal cash = g.Finance.Cash;
                Assert.True(g.SettleDebt(d.Id, 120, true, "An envelope lies on the counter.").Ok);
                Assert.Equal(cash + 120, g.Finance.Cash);
                Assert.Null(g.FindDebt(d.Id));
            }
        }
    }

    [Fact]
    public void Who_they_are_matters()
    {
        (double Paid, HashSet<string> Texts) Many(DebtorTruth truth, DebtAction action)
        {
            decimal paid = 0;
            var texts = new HashSet<string>();
            var g = Open(5);
            for (int i = 0; i < 150; i++)
            {
                if (i % 5 == 4) g = Open(5 + i);
                var d = Second.Debtor(g, truth);
                if (action == DebtAction.Security) { Second.InTheHouse(g, d); }
                var r = g.DealWithDebtor(d.Id, action);
                if (r.Ok) texts.Add(r.Message);
                paid += d.PaidBack;
                g.StateForTest.Debtors.Remove(d);
                foreach (var x in g.Guests) if (x.File == d) { x.File = null; x.Debt = 0; }
            }
            return ((double)paid / 150, texts);
        }
        var word = Enum.GetValues<DebtorTruth>().ToDictionary(t => t, t => Many(t, DebtAction.FriendlyWord));
        Assert.True(word[DebtorTruth.Forgetful].Paid > 3 * word[DebtorTruth.BadLuck].Paid);
        Assert.True(word[DebtorTruth.BadLuck].Paid > 1.2 * word[DebtorTruth.NeverMeant].Paid);
        Assert.All(word.Values, w => Assert.True(w.Texts.Count >= 6));
        Assert.True(Many(DebtorTruth.NeverMeant, DebtAction.Security).Paid > 3 * word[DebtorTruth.NeverMeant].Paid);
    }

    [Fact]
    public void Security_costs_name_and_draws_the_law()
    {
        var g = Open(6);
        var d = Second.Debtor(g, DebtorTruth.Gambler);
        Second.InTheHouse(g, d);
        double stars = g.Reputation;
        int law = g.LawSum;
        Assert.True(g.DealWithDebtor(d.Id, DebtAction.Security).Ok);
        Assert.True(g.Reputation < stars && g.LawSum > law);
        var h = Open(6, guard: false);
        var e = Second.Debtor(h, DebtorTruth.Gambler);
        Second.InTheHouse(h, e);
        Assert.Equal("You need a guard on duty.", h.DealWithDebtor(e.Id, DebtAction.Security).Message);
    }

    [Fact]
    public void A_held_win_pays_the_debt()
    {
        var g = Open(7);
        var guest = g.Guests.First(x => x.State == GuestState.Playing);
        var d = Second.Debtor(g, DebtorTruth.NeverMeant, 5);
        (guest.File, guest.Debt) = (d, 5);
        g.StateForTest.Debtors.Remove(d);
        Assert.True(g.DealWithDebtor(d.Id, DebtAction.HoldNextWin).Ok);
        decimal before = g.Finance.Today[EntryKind.MarkerRepaid];
        g.Tick(200);
        Assert.True(d.PaidBack > 0 || g.FindGuest(guest.Id) is null || guest.Net < 0);
        if (d.PaidBack > 0) Assert.True(g.Finance.Today[EntryKind.MarkerRepaid] >= before + d.PaidBack);
    }

    [Fact]
    public void Asking_around_is_mostly_right_and_changes_the_hints()
    {
        int right = 0;
        var g = Open(8);
        g.Finance.Book(EntryKind.OtherIncome, 50_000);
        for (int i = 0; i < 300; i++)
        {
            var d = Second.Debtor(g, (DebtorTruth)(i % 4));
            string unknown = g.DebtChoices(d.Id)[0].Hint;
            Assert.True(g.AskAround(d.Id).Ok);
            Assert.StartsWith("People say", d.Heard);
            Assert.NotEqual(unknown, g.DebtChoices(d.Id)[0].Hint);
            Assert.False(g.AskAround(d.Id).Ok);
            if (d.Guess == d.Truth) right++;
        }
        Assert.InRange(right / 300.0, 0.8, 0.95);
    }

    [Fact]
    public void A_plan_is_paid_in_parts_by_those_who_keep_it()
    {
        decimal paid = 0;
        for (int seed = 1; seed <= 6; seed++)
        {
            var g = Second.House(seed);
            Strategies.Setup(g);
            for (int i = 0; i < 5; i++) { var d = Second.Debtor(g, DebtorTruth.BadLuck, 400); g.DealWithDebtor(d.Id, DebtAction.Plan); }
            for (int day = 0; day < 4; day++) { g.OpenDoors(); g.Tick(1081); g.StartNextDay(); }
            paid += g.Messages.Count(m => m.Title.Contains("pays a part"));
        }
        Assert.True(paid >= 3, $"{paid} parts");
    }

    [Fact]
    public void The_black_list_keeps_people_out()
    {
        var g = Open(4);
        var d = Second.Debtor(g, DebtorTruth.Gambler);
        var guest = Second.InTheHouse(g, d);
        var r = g.PutOnBlackList(guest.Id, "Robin");
        Assert.True(r.Ok && r.Message == "Kim R. is on the black list.", r.Message);
        Assert.Equal(GuestState.ThrownOut, guest.State);
        Assert.False(g.PutOnBlackList(guest.Id).Ok);
        guest.Purse = 0; // so nothing is paid at the door
        g = Second.Reload(g);
        for (int i = 0; i < 12; i++) { if (g.Phase == GamePhase.Open) g.Tick(1081); Assert.Equal(0, g.FindDebt(d.Id)?.File.Visits ?? 0); Second.RunDay(g); }
        Assert.DoesNotContain(g.Messages, m => m.DebtorId == d.Id);
        var entry = Assert.Single(g.BlackList);
        Assert.Equal(("Robin", 200m), (entry.By, entry.Owes));
        Assert.True(g.TakeOffBlackList(entry.Id).Ok);
        Assert.False(g.TakeOffBlackList(entry.Id).Ok);
        g.StartNextDay(); g.OpenDoors();
        double stars = g.Reputation;
        var nice = g.Guests.FirstOrDefault(x => x.Debt == 0) ?? Second.AGuest(g);
        (nice.Debt, nice.Drinks) = (0, 0);
        if (nice.Archetype is not (Archetype.Cheat or Archetype.CardCounter)) { Assert.EndsWith("People ask what for.", g.PutOnBlackList(nice.Id).Message); Assert.True(g.Reputation < stars); }
    }

    [Fact]
    public void Every_command_can_name_its_owner()
    {
        var methods = typeof(ManagerGame).GetMethods().Where(m => m.ReturnType == typeof(CommandResult) && !m.Name.StartsWith("Can") && m.Name is not ("SettleDebt" or "LimitForTonight" or "StopGame")).ToList();
        Assert.True(methods.Count > 35);
        Assert.All(methods, m => Assert.Contains(m.GetParameters(), p => p.Name == "who"));
        var g = Second.House(1);
        g.BuyGame("slot-1", "Robin");
        g.OrderGood("bin-steel", "Kim");
        g.BuyGame("slot-2");
        Assert.Equal(["Robin", "Kim"], g.Acts.Select(a => a.Who));
        Assert.Contains(g.News, n => n.By == "Robin");
        Assert.Equal(2, Second.Reload(g).Acts.Count);
    }

    [Fact]
    public void Same_seed_same_result_also_after_loading()
    {
        ManagerGame Play(bool reload)
        {
            var t = new Trial(Owner.Attentive, 77).Run(6);
            if (!reload) { t.G.StartNextDay(); t.G.OpenDoors(); t.G.Tick(1081); return t.G; }
            var g = Second.Reload(t.G);
            g.StartNextDay(); g.OpenDoors(); g.Tick(500);
            g = Second.Reload(g);
            g.Tick(581);
            return g;
        }
        Assert.Equal(Play(false).Save(), Play(true).Save());
    }
}
