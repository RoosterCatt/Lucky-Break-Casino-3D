namespace Casino.Manager;

// The things the app reads. Everything here is changed only by the simulation; the app just looks.

public enum Difficulty { Easy, Normal, Hard }

/// <summary>Preparing: doors closed, morning. Open: guests may come. Closed: the day report is there. Lost: game over.</summary>
public enum GamePhase { Preparing, Open, Closed, Lost }

/// <summary>The one house rule of a game. What it means for each kind of game is in Catalog.Rules(kind).</summary>
public enum HouseRule { Normal, Friendly, Harsh }

public enum StaffRole { Dealer, Technician, Guard, Bartender, Clerk, Cleaner, PitBoss }
public enum StaffState { OffDuty, Working, Idle, Break }
public enum Archetype { Tourist, Regular, Retiree, HighRoller, PartyGroup, CardCounter, Cheat, Whale }
public enum GuestState { Entering, Walking, Playing, Queuing, AtBar, AtCage, Watching, Leaving, ThrownOut }
public enum TargetKind { Plot, Bar, Cage, Exit }
public enum CreditPolicy { Off, Careful, Normal, Generous }
public enum CampaignKind { Flyers, Radio, FreeDrinks, SlotTournament, WhaleInvitation,
    // Only in the second version, see Marketing.
    Billboard, Television, FilmStarNight, FreePlay, MatchPlay, DrinkVoucher, BuffetVoucher, HalfPriceRoom, ShowTickets, CarToWin, BirthdayLetter, TownBus, GrandShow }
public enum UpgradeKind { Bar, Cameras, Air, Music, Carpet, Neon }
public enum NewsKind { Info, Money, Guest, Staff, Trouble, Goal }

/// <summary>Why a guest's mood changed. The day report counts these, so the owner sees what to fix.</summary>
public enum MoodReason { Fun, Luck, Odds, Waiting, Dirt, Noise, Drinks, Service, Prices, Breakdowns, Comfort, Credit, Trouble }

public enum DecisionKind { CardCounter, ChipCheat, DrunkGuest, WhaleLimit, MachineBroken, Inspector, JackpotPhoto, StaffRaise, PowerCut, RivalAds, BigMarker,
    // The tales. Their number of steps differs; Decision.Step says which one it is. Append only: saves keep an entry for each by number.
    FloorFight, StaffRomance, StaffFeud, LuckyDealer, StolenPainting, HealthCheck, FilmStar, FilmShoot, TourBus, PressRumour, RivalBet, LostChild,
    HotMachine, FakeBill, BankManager, CardSystem, Birthday, AnonymousLetter, HouseCat, GhostRumour, StrikeThreat, LotteryTicket, Magician, Nephew,
    FlowerVan, Goose, Poaching, OldChip, SilentMinute }

/// <summary>Answer to a command: did it work, and one short sentence for the player.</summary>
public readonly record struct CommandResult(bool Ok, string Message)
{
    /// <summary>Only from Decide: what the family thinks of the answer, and how much it interests the police. Nothing in this library follows from them.</summary>
    public int Respect { get; init; }
    public int Law { get; init; }
    /// <summary>The id of what a command made or ordered ("blackjack-7", "g12"), else null.</summary>
    public string? Id { get; init; }
}

/// <summary>Counts for one game: over a day or since it was bought.</summary>
public sealed class GameStats
{
    /// <summary>All stakes together.</summary>
    public decimal Handle { get; internal set; }
    /// <summary>Money guests changed into chips or credits here.</summary>
    public decimal Drop { get; internal set; }
    /// <summary>What the house kept: stakes minus what was paid back. Can be negative.</summary>
    public decimal Win { get; internal set; }
    public int Rounds { get; internal set; }
    public int Visitors { get; internal set; }
    /// <summary>Minutes the game was ready to play while the doors were open.</summary>
    public double UptimeMinutes { get; internal set; }
    public double OpenMinutes { get; internal set; }

    /// <summary>Win as a share of the drop, 0..1.</summary>
    public double Hold => Drop > 0 ? (double)(Win / Drop) : 0;
    /// <summary>Win as a share of all stakes, 0..1: the edge as it really turned out.</summary>
    public double Edge => Handle > 0 ? (double)(Win / Handle) : 0;
    public double Uptime => OpenMinutes > 0 ? UptimeMinutes / OpenMinutes : 0;

    /// <summary>What the odds promise for these stakes: every stake times the edge of its game and rule.</summary>
    public decimal Promised { get; internal set; }
    /// <summary>Minutes of taken seats, and of all seats, while the game was ready.</summary>
    public double SeatMinutes { get; internal set; }
    public double AllSeatMinutes { get; internal set; }
    /// <summary>How full it was, 0..1.</summary>
    public double Full => AllSeatMinutes > 0 ? SeatMinutes / AllSeatMinutes : 0;

    internal void Add(GameStats o)
    {
        Handle += o.Handle; Drop += o.Drop; Win += o.Win; Rounds += o.Rounds; Visitors += o.Visitors; Promised += o.Promised;
        UptimeMinutes += o.UptimeMinutes; OpenMinutes += o.OpenMinutes; SeatMinutes += o.SeatMinutes; AllSeatMinutes += o.AllSeatMinutes;
    }
}

/// <summary>One plot: empty, or with a game on it.</summary>
public sealed class PlotState
{
    public string Id { get; internal set; } = "";
    public GameKind Kind { get; internal set; }
    public int Variant { get; internal set; }
    public double X { get; internal set; }
    public double Z { get; internal set; }
    /// <summary>Degrees, 0 = the player side faces +Z.</summary>
    public double Yaw { get; internal set; }
    /// <summary>The room it stands in, "" if it is in a crate.</summary>
    public string Area { get; internal set; } = "";
    /// <summary>Bought but not on the floor: on its way, or in its crate.</summary>
    public bool Stored { get; internal set; }
    /// <summary>When the crate arrives, in open minutes since the first opening. See ManagerGame.HasArrived.</summary>
    public double ReadyAt { get; internal set; }
    /// <summary>True for a game that was ordered and placed by hand, false for the fixed plots of the building.</summary>
    public bool Free { get; internal set; }

    public bool Owned { get; internal set; }
    public int Level { get; internal set; } = 1;
    /// <summary>0 (wreck) to 100 (new).</summary>
    public double Condition { get; internal set; } = 100;
    public bool Broken { get; internal set; }
    /// <summary>Minutes until the repair that is going on is done, 0 if none.</summary>
    public double RepairMinutes { get; internal set; }
    public decimal MinBet { get; internal set; }
    public decimal MaxBet { get; internal set; }
    public HouseRule Rule { get; internal set; }

    /// <summary>The dealer standing here now, 0 for none.</summary>
    public int DealerId { get; internal set; }
    /// <summary>Ready to play now: owned, not broken, a dealer if it needs one, doors open.</summary>
    public bool IsRunning { get; internal set; }
    /// <summary>Short reason when it is not running, "" when it is. Ready to show on a sign.</summary>
    public string ClosedReason { get; internal set; } = "";
    /// <summary>Guest id per seat, 0 for a free one. A guest on the way already holds the seat.</summary>
    public int[] Seats { get; internal set; } = [];
    public int QueueLength { get; internal set; }

    /// <summary>What the last round showed ("17 black", "Banker wins"), "" if there is nothing to say.</summary>
    public string LastResult { get; internal set; } = "";
    /// <summary>Goes up by one with every round, so the app can start an animation.</summary>
    public int RoundNumber { get; internal set; }
    /// <summary>Minutes until the next round is settled.</summary>
    public double RoundTimer { get; internal set; }

    public GameStats Today { get; internal set; } = new();
    public GameStats Yesterday { get; internal set; } = new();
    public GameStats Total { get; internal set; } = new();

    /// <summary>The six days before today, newest first.</summary>
    internal List<GameStats> Week { get; set; } = [];
    /// <summary>No power here because of an unpaid bill.</summary>
    internal bool Dark { get; set; }
    internal bool OwnRepair { get; set; }
    internal double DealerSpeed { get; set; } = 1;
    internal bool PrivateLimit { get; set; }
    internal decimal UsualMaxBet { get; set; }
    /// <summary>The text for the sign while the game is stopped by hand, else null.</summary>
    internal string? StoppedBecause { get; set; }
    internal double StopMinutes { get; set; }
}

public sealed class StaffMember
{
    public int Id { get; internal set; }
    public string Name { get; internal set; } = "";
    public StaffRole Role { get; internal set; }
    public decimal Wage { get; internal set; }
    /// <summary>1 to 5.</summary>
    public int Skill { get; internal set; }
    /// <summary>0 (worn out) to 100.</summary>
    public double Energy { get; internal set; } = 100;
    /// <summary>0 (about to quit) to 100.</summary>
    public double Mood { get; internal set; } = 70;
    public StaffState State { get; internal set; }
    /// <summary>The table the dealer stands at now, null if none.</summary>
    public string? PlotId { get; internal set; }
    /// <summary>The table the owner fixed for this dealer, null for automatic.</summary>
    public string? FixedPlotId { get; internal set; }
    /// <summary>A seed for the 3D figure.</summary>
    public int Look { get; internal set; }
    public int DaysHere { get; internal set; }

    internal bool TrainedToday { get; set; }
}

public sealed class Guest
{
    public int Id { get; internal set; }
    public string Name { get; internal set; } = "";
    /// <summary>What the guest seems to be. Counters and cheats look like regulars or tourists until found out.</summary>
    public Archetype ShownAs => Exposed ? Archetype : Archetype switch { Archetype.CardCounter => Archetype.Regular, Archetype.Cheat => Archetype.Tourist, var a => a };
    /// <summary>What the guest really is.</summary>
    public Archetype Archetype { get; internal set; }
    /// <summary>A seed for the 3D figure (clothes, hair, build).</summary>
    public int Look { get; internal set; }
    public decimal Purse { get; internal set; }
    /// <summary>The money the guest came with.</summary>
    public decimal StartPurse { get; internal set; }
    public double Mood { get; internal set; }
    public double Thirst { get; internal set; }
    public double Energy { get; internal set; }
    /// <summary>-1 (unlucky day) to 1 (on fire): follows the last results.</summary>
    public double LuckFeeling { get; internal set; }
    public GameKind Favourite { get; internal set; }
    /// <summary>What the guest owes on markers.</summary>
    public decimal Debt { get; internal set; }
    public GuestState State { get; internal set; }

    /// <summary>Where the guest is or wants to be.</summary>
    public TargetKind Target { get; internal set; }
    /// <summary>The plot, when Target is Plot.</summary>
    public string? TargetPlotId { get; internal set; }
    /// <summary>Seat at the plot, or -1 when queuing or watching.</summary>
    public int Seat { get; internal set; } = -1;
    /// <summary>True once the guest is at the target (reported by the app, or after the estimated walk).</summary>
    public bool Arrived { get; internal set; }

    /// <summary>What the guest thinks right now, one short sentence for a speech bubble.</summary>
    public string Thought { get; internal set; } = "";
    /// <summary>Won (+) or lost (-) in the house so far today.</summary>
    public decimal Net { get; internal set; }

    internal bool Exposed { get; set; }
    internal double WalkLeft { get; set; }
    internal double Wait { get; set; }
    internal double StayLeft { get; set; }
    internal double Honesty { get; set; }
    internal decimal BetWish { get; set; }
    internal decimal BuyIn { get; set; }
    internal decimal AtTable { get; set; }
    internal double PlayedHere { get; set; }
    internal int Drinks { get; set; }
    internal double FromX { get; set; }
    internal double FromZ { get; set; }
    internal bool AskedCredit { get; set; }
    internal bool GotComp { get; set; }
    internal bool WantsMarker { get; set; }
    internal decimal MarkerWish { get; set; }
    internal GameKind? Avoid { get; set; }

    /// <summary>The file of a guest who owes money (with Debt above 0), else null.</summary>
    public Debtor? File { get; internal set; }
    /// <summary>The campaign that brought this guest, 0 for none.</summary>
    public int CampaignId { get; internal set; }
    /// <summary>What the guest holds in the hand on the way to the cashier.</summary>
    public VoucherKind Voucher { get; internal set; }
    /// <summary>The clerk has taken the voucher; a match play chip is still to be used then.</summary>
    public bool VoucherTaken { get; internal set; }
    internal decimal Bets { get; set; }
    internal decimal BarBill { get; set; }
}

/// <summary>One answer on a decision card. The hint is honest about what is likely to happen.</summary>
public sealed class DecisionOption
{
    public DecisionOption() { }
    public DecisionOption(string text, string hint) => (Text, Hint) = (text, hint);
    public string Text { get; internal set; } = "";
    public string Hint { get; internal set; } = "";
    /// <summary>Respect of the family (+ or -) and interest of the police (+ or -) that come with this answer, about -3 to 3. For a library on top.</summary>
    public int Respect { get; internal set; }
    public int Law { get; internal set; }
}

public sealed class Decision
{
    public int Id { get; internal set; }
    public DecisionKind Kind { get; internal set; }
    /// <summary>0 for a first card, 1 and up for what follows from an earlier answer.</summary>
    public int Step { get; internal set; }
    internal Story? Story { get; set; }
    public string Title { get; internal set; } = "";
    public string Text { get; internal set; } = "";
    public IReadOnlyList<DecisionOption> Options { get; internal set; } = [];
    public string? PlotId { get; internal set; }
    public int GuestId { get; internal set; }
    public int StaffId { get; internal set; }
    public decimal Amount { get; internal set; }
    /// <summary>Open minutes left; then the last answer is taken for you.</summary>
    public double MinutesLeft { get; internal set; }
}

public sealed class NewsItem
{
    public int Day { get; internal set; }
    public double Minute { get; internal set; }
    public NewsKind Kind { get; internal set; }
    public string Text { get; internal set; } = "";
    public string Time => ManagerGame.ClockText(Minute);
    /// <summary>The owner who did it, "" if nobody was named.</summary>
    public string By { get; internal set; } = "";
}

public sealed class Goal
{
    public string Id { get; internal set; } = "";
    public string Title { get; internal set; } = "";
    /// <summary>How to get there: one line that teaches.</summary>
    public string Tip { get; internal set; } = "";
    public decimal Reward { get; internal set; }
    public double Progress { get; internal set; }
    public double Needed { get; internal set; } = 1;
    public bool Done { get; internal set; }
}

/// <summary>A marketing campaign that is running.</summary>
public sealed partial class RunningCampaign
{
    public CampaignKind Kind { get; internal set; }
    public int DaysLeft { get; internal set; }
}

/// <summary>A guest who left owing money.</summary>
public sealed partial class Debtor
{
    public string Name { get; internal set; } = "";
    public decimal Amount { get; internal set; }
    public int DaysOwed { get; internal set; }
    internal double Honesty { get; set; }
}
