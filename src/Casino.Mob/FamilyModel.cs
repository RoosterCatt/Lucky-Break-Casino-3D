namespace Casino.Mob;

/// <summary>
/// What the mob needs from the house below it. The app writes a small adapter to Casino.Manager; tests and trial runs use
/// <see cref="StandInHouse"/>. Money only ever moves through <see cref="Book"/>.
/// </summary>
public interface IHouse
{
    decimal Cash { get; }
    /// <summary>Stars, 1 to 5.</summary>
    double Stars { get; }
    /// <summary>Running profit of the last finished day, before the mob's own entries.</summary>
    decimal LastProfit { get; }
    /// <summary>All bets of the last finished day; how big the house is.</summary>
    decimal DayBets { get; }
    /// <summary>Tables that are open now.</summary>
    IReadOnlyList<HouseTable> Tables { get; }
    /// <summary>Money in (+) or out (-) with a reason for the day book.</summary>
    void Book(decimal amount, string reason);
    void MoveStars(double by);
    /// <summary>Mood of everybody at a table, or of the whole house when the plot is "".</summary>
    void MoveMood(string plotId, double by);
    /// <summary>1 = the owner's own limit, 0.25 = a quarter of it, until the end of the night.</summary>
    void LimitTable(string plotId, double factor);
    /// <summary>Show this person at this table (a figure made from the look), or take the figure away again.</summary>
    void ShowVisitor(Visitor v);
    void HideVisitor(Visitor v);
}

public sealed class HouseTable
{
    public string PlotId { get; set; } = "";
    public Game Game { get; set; }
    public decimal MaxBet { get; set; } = 100;
}

/// <summary>A simple house for tests and for trying the family out: a daily profit that follows stars and mood.</summary>
public sealed class StandInHouse : IHouse
{
    public decimal Cash { get; set; } = 60000;
    public double Stars { get; set; } = 2.5;
    public decimal LastProfit { get; set; }
    public decimal DayBets => 20000 * (decimal)Stars;
    public double Mood { get; set; }
    public decimal MobMoney { get; set; }
    public List<HouseTable> List { get; set; } = [new() { PlotId = "blackjack-1", Game = Game.Blackjack }, new() { PlotId = "blackjack-2", Game = Game.Blackjack }, new() { PlotId = "roulette-1", Game = Game.Roulette }, new() { PlotId = "baccarat-1", Game = Game.Baccarat, MaxBet = 200 }, new() { PlotId = "craps-1", Game = Game.Craps }];
    public IReadOnlyList<HouseTable> Tables => List;
    public void Book(decimal amount, string reason) { Cash += amount; MobMoney += amount; }
    public void MoveStars(double by) => Stars = Tools.Clamp(Stars + by, 1, 5);
    public void MoveMood(string plotId, double by) => Mood = Tools.Clamp(Mood + by * (plotId.Length == 0 ? 1 : 0.2), -30, 30);
    public void LimitTable(string plotId, double factor) { }
    public void ShowVisitor(Visitor v) { }
    public void HideVisitor(Visitor v) { }
    /// <summary>One day of ordinary business.</summary>
    public void Day(double luck) { LastProfit = Math.Round((decimal)((900 + 1100 * Stars) * (1 + Mood / 100) + 900 * luck)); Cash += LastProfit; Mood *= 0.7; Stars = Tools.Clamp(Stars + 0.02 * Math.Sign(3 - Stars), 1, 5); }
}

public enum VisitorKind { Counter, Crew, PastPoster, ChipForger, BentDealer, Spy, Lucky }
public enum SoldierRole { Guard, Scout, CameraOperator, PitBoss, Cleaner, Fixer, Forger, Accountant, Nephew }

/// <summary>Steps of the security system, in the order of the catalogue.</summary>
public enum Gear { MoreCameras, TurningCameras, FaceFiles, ShuffleMachines, MarkedChips, TableScale, DoorPhotos, CameraRoom, TimeLock, QuietLine }

public enum Venture { BackRoomGame, SecondFloor, Politician, StreetParking, Laundry, CharityBall }

/// <summary>What can be done about somebody.</summary>
public enum Measure { Drinks, ChangeDealer, ShuffleEarly, LowerLimit, Comp, Trap, Bar, BackRoom, Police, Recruit, Drive }

public sealed class Soldier
{
    public int Id { get; internal set; }
    public string Name { get; internal set; } = "";
    public SoldierRole Role { get; internal set; }
    /// <summary>1..5</summary>
    public int Skill { get; internal set; }
    public decimal Wage { get; internal set; }
    public double Loyalty { get; internal set; } = 50;
    public double Nerve { get; internal set; } = 50;
    public int TraitIndex { get; internal set; }
    public string Trait => FamilyTexts.Traits[TraitIndex].Name;
    public string TraitText => FamilyTexts.Traits[TraitIndex].Text;
    /// <summary>The visitor this one watches, 0 for the whole floor.</summary>
    public int Watches { get; internal set; }
    /// <summary>Stands at the vault tonight instead of on the floor.</summary>
    public bool AtVault { get; internal set; }
    public int Look { get; internal set; }
    internal double Greed { get; set; } = 40;
    /// <summary>0 honest, 1 talks to the police, 2 to the Marina.</summary>
    internal int Rat { get; set; }
}

/// <summary>A guest whom the family looks at. The app shows a normal guest; what he is stays secret until it is proven.</summary>
public sealed class Visitor
{
    public int Id { get; internal set; }
    public string Name { get; internal set; } = "";
    public int Look { get; internal set; }
    /// <summary>Appearance and file: the same model as for a player.</summary>
    public Suspect Person { get; internal set; } = new();
    public string PlotId { get; internal set; } = "";
    public Game Game { get; internal set; }
    public bool Here { get; internal set; }
    /// <summary>Won (+) from the house tonight and in all.</summary>
    public decimal Tonight { get; internal set; }
    public decimal Total { get; internal set; }
    public List<Clue> Clues { get; internal set; } = [];
    public bool Proven { get; internal set; }
    /// <summary>What it says when proven, "" before.</summary>
    public string ProvenAs => Proven ? KindName(Kind) : "";
    internal VisitorKind Kind { get; set; }
    internal Body Real { get; set; } = new();
    internal double Skill { get; set; }
    internal double BaseBet { get; set; }
    /// <summary>With so much won tonight, or one and a half times as much lost, this guest has had enough.</summary>
    internal double Enough { get; set; }
    internal double Leaves { get; set; }
    internal double Slowed { get; set; } = 1;
    internal bool Limited { get; set; }
    internal bool Stopped { get; set; }
    internal bool Trapped { get; set; }
    internal int BackOn { get; set; }
    internal bool Gone { get; set; }
    internal double Count { get; set; }
    internal string Partner { get; set; } = "";
    internal bool Guilty => Kind != VisitorKind.Lucky;

    public static string KindName(VisitorKind k) => k switch
    {
        VisitorKind.Counter => "card counter", VisitorKind.Crew => "one of a crew with signals", VisitorKind.PastPoster => "past poster", VisitorKind.ChipForger => "chip forger",
        VisitorKind.BentDealer => "friend of a bent dealer", VisitorKind.Spy => "spy of the Marina", _ => "lucky guest",
    };
}

public sealed class Clue
{
    public double Minute { get; internal set; }
    public int Day { get; internal set; }
    public string By { get; internal set; } = "";
    public string Text { get; internal set; } = "";
    internal double Weight { get; set; }
}

/// <summary>A card on the owner's desk: the same talks as downstairs, with other people.</summary>
public sealed class CardState
{
    public string Id { get; internal set; } = "";
    public string NodeId { get; internal set; } = "open";
    public string Title => FamilyTexts.Cards[Id].Speaker;
    public string Text { get; internal set; } = "";
    /// <summary>The answer has been given and Text says what came of it; close with <see cref="FamilyGame.CloseCard"/>.</summary>
    public bool Over { get; internal set; }
    /// <summary>What sums on this card are multiplied with; the same from the question to the answer.</summary>
    internal double Price { get; set; } = 1;
}

public sealed class HeistPlan
{
    public int Day { get; internal set; }
    /// <summary>What has reached you about it.</summary>
    public List<string> Hints { get; internal set; } = [];
    internal double Strength { get; set; }
}

public enum FamilyEnding { None, Chair, Sea, Honest, Prison, SixFeetUnder, Desmond }

internal sealed class FamilyState
{
    public ulong[] Luck { get; set; } = [];
    public bool Light { get; set; }
    public int Day { get; set; } = 1;
    public double Minute { get; set; }
    public bool Open { get; set; }
    public double Respect { get; set; } = 45;
    public double Law { get; set; } = 10;
    public double Rival { get; set; } = 25;
    public double Anger { get; set; }
    public decimal Drawer { get; set; }
    public decimal Skimmed { get; set; }
    public decimal Envelope { get; set; }
    public decimal Asked { get; set; } = 600;
    public int GoodWeeks { get; set; }
    public List<Soldier> People { get; set; } = [];
    public List<Soldier> Candidates { get; set; } = [];
    public bool[] Gear { get; set; } = new bool[10];
    public bool[] Ventures { get; set; } = new bool[6];
    public List<Visitor> Visitors { get; set; } = [];
    public HouseEye Eye { get; set; } = new();
    public CardState? Card { get; set; }
    public List<string> Waiting { get; set; } = [];
    public List<int> WaitingDay { get; set; } = [];
    public List<string> SeenCards { get; set; } = [];
    public List<string> Flags { get; set; } = [];
    public HeistPlan? Heist { get; set; }
    public int RaidDay { get; set; }
    public bool RaidKnown { get; set; }
    public bool Tidy { get; set; }
    public List<MobNews> News { get; set; } = [];
    public List<string> UsedLines { get; set; } = [];
    public int LastId { get; set; }
    public double NextStep { get; set; } = 10;
    public double NextLook { get; set; }
    public FamilyEnding Ending { get; set; }
    public string EndText { get; set; } = "";
    public string DeadlineText { get; set; } = "";
    public decimal Losses { get; set; }
    public int Caught { get; set; }
    public int Wronged { get; set; }
    /// <summary>How easy the house is said to be, 0..15.</summary>
    public double Soft { get; set; }
}
