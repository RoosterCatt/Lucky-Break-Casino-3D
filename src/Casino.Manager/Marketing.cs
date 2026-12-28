namespace Casino.Manager;

public enum VoucherKind { None, FreePlay, MatchPlay, Drink, Buffet, HalfRoom }

/// <summary>One way to bring people in. Price and Days are for one unit (a week, two days, one evening); up to MostUnits at once.
/// Pull is the share of more guests at full strength. A voucher costs VoucherCost only when a guest uses it.</summary>
public sealed record MarketingInfo(CampaignKind Kind, string Name, decimal Price, int Days, int MostUnits, int Level, double NeedsStars, double Pull,
    VoucherKind Voucher, decimal VoucherCost, string Unit, string Text)
{
    /// <summary>For one evening only.</summary>
    public bool OneNight => Days == 1;
}

public static class Marketing
{
    public static IReadOnlyList<MarketingInfo> All { get; } =
    [
        new(CampaignKind.Flyers, "Flyers", 400, 2, 4, 1, 1.0, 0.15, VoucherKind.None, 0, "2 days", "Cheap, and soon forgotten."),
        new(CampaignKind.FreeDrinks, "Free drinks night", 600, 1, 1, 3, 1.0, 0.15, VoucherKind.None, 0, "1 evening", "Every drink is on the house. Better mood, more drunks."),
        new(CampaignKind.Radio, "Radio", 1800, 4, 3, 4, 1.5, 0.25, VoucherKind.None, 0, "4 days", "The whole town hears it."),
        new(CampaignKind.SlotTournament, "Slot tournament", 1200, 1, 1, 6, 1.5, 0.25, VoucherKind.None, 0, "1 evening", "Free entry. Slot fans come in crowds. You need free machines."),
        new(CampaignKind.FreePlay, "Free play vouchers", 200, 7, 4, 8, 1.0, 0.14, VoucherKind.FreePlay, 10, "1 week", "$10 for the slots, for everybody with a voucher."),
        new(CampaignKind.DrinkVoucher, "Free drink vouchers", 120, 7, 4, 8, 1.0, 0.07, VoucherKind.Drink, 2, "1 week", "One drink on the house. Cheap for you."),
        new(CampaignKind.BirthdayLetter, "Birthday letters", 150, 7, 4, 9, 1.0, 0.04, VoucherKind.None, 0, "1 week", "Regulars feel remembered and come back."),
        new(CampaignKind.MatchPlay, "Match play vouchers", 200, 7, 4, 10, 1.5, 0.11, VoucherKind.MatchPlay, 0, "1 week", "The first win at a table pays double, up to $25 more."),
        new(CampaignKind.Billboard, "Billboard on the road", 1500, 7, 4, 12, 1.5, 0.12, VoucherKind.None, 0, "1 week", "Drivers see you. It works slowly and long."),
        new(CampaignKind.BuffetVoucher, "Free buffet vouchers", 250, 7, 4, 13, 1.5, 0.16, VoucherKind.Buffet, 12, "1 week", "Hungry people come. Many of them play after dinner."),
        new(CampaignKind.TownBus, "Bus from the next town", 900, 7, 4, 15, 1.5, 0.14, VoucherKind.None, 0, "1 week", "Tourists and retirees, every afternoon."),
        new(CampaignKind.ShowTickets, "Free show tickets", 700, 1, 1, 18, 2.0, 0.28, VoucherKind.None, 0, "1 evening", "A small show at the bar. Groups love it."),
        new(CampaignKind.HalfPriceRoom, "Half price rooms", 400, 7, 4, 19, 2.0, 0.09, VoucherKind.HalfRoom, 30, "1 week", "The hotel next door gives half off. These guests stay long and bring more money."),
        new(CampaignKind.WhaleInvitation, "Whale invitation", 3000, 1, 1, 22, 3.0, 0, VoucherKind.None, 0, "1 evening", "Two chances in three that a very rich guest comes. He can win big too."),
        new(CampaignKind.Television, "Television", 7000, 7, 2, 25, 2.5, 0.40, VoucherKind.None, 0, "1 week", "Everybody knows your name now."),
        new(CampaignKind.CarToWin, "A car to be won", 5000, 7, 2, 30, 2.5, 0.28, VoucherKind.None, 0, "1 week", "It stands in the foyer. One guest drives it home."),
        new(CampaignKind.GrandShow, "Grand show", 6000, 1, 1, 32, 3.0, 0.60, VoucherKind.None, 0, "1 evening", "Lights, music, a full house."),
        new(CampaignKind.FilmStarNight, "Evening with a film star", 9000, 1, 1, 34, 3.5, 0.55, VoucherKind.None, 0, "1 evening", "High rollers come to be seen."),
    ];

    public static MarketingInfo Of(CampaignKind kind) { foreach (var m in All) if (m.Kind == kind) return m; throw new ArgumentOutOfRangeException(nameof(kind)); }
}

/// <summary>What the marketing screen shows before the owner says yes. Ok is false with a reason in Why.</summary>
public sealed record CampaignOffer(MarketingInfo Info, int Units, int Size, decimal Price, int StartsDay, int EndsDay, string When, double Strength, int MoreGuests, decimal VoucherBudget, bool Ok, string Why);

/// <summary>A campaign that runs, waits for its first day, or is over (then it is in PastCampaigns).</summary>
public sealed partial class RunningCampaign
{
    public int Id { get; internal set; }
    public int StartsDay { get; internal set; }
    /// <summary>The last day it works.</summary>
    public int EndsDay { get; internal set; }
    /// <summary>1 few, 2 normal, 3 many vouchers.</summary>
    public int Size { get; internal set; } = 2;
    /// <summary>1 = fresh. Less when the town has seen it lately.</summary>
    public double Strength { get; internal set; } = 1;
    public decimal Paid { get; internal set; }

    /// <summary>Guests who came because of it and have gone home, what they left in the house (all they lost and drank, less what they won), and what their vouchers cost.</summary>
    public int Guests { get; internal set; }
    public decimal Left { get; internal set; }
    public int VouchersUsed { get; internal set; }
    public decimal VoucherCost { get; internal set; }
    /// <summary>What it brought after all its costs.</summary>
    public decimal Result => Left - Paid - VoucherCost;
    /// <summary>The owner who ordered it.</summary>
    public string By { get; internal set; } = "";
}
