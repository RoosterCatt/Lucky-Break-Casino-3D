namespace Casino.Mob;

public enum Place { Floor, Washroom, Kitchen, CarPark, Car, BackRoom, Road, Home }

/// <summary>How much of a gangster film it is. Quiet: the mob is switched off.</summary>
public enum HouseTemper { Quiet, Light, Normal, Strict }

/// <summary>What the house wants done. The app shows it; how somebody gets there is the app's business.</summary>
public enum OrderKind
{
    TakeNote, FreeDrink, TurnCamera, SitDownNear, ShuffleEarly, LowerLimit, Invite, GuardDoor, StopSmiling,
    Approach, Search, StandDown, Caught, LightsOut, LightsOn, Recognised, LimitBack,
    /// <summary>Upstairs and too hot: a guard brings the player down to the hall.</summary>
    BringDown,
}

public sealed class HouseOrder
{
    public int Number { get; internal set; }
    public double Minute { get; internal set; }
    public OrderKind Kind { get; internal set; }
    /// <summary>The player it is about, 0 for everybody.</summary>
    public int Player { get; internal set; }
    /// <summary>The observer who does it, 0 if it does not matter who.</summary>
    public int ObserverId { get; internal set; }
    public string PlotId { get; internal set; } = "";
    public string ExitId { get; internal set; } = "";
    /// <summary>LowerLimit: what is left of the usual limit, 0..1.</summary>
    public double Factor { get; internal set; }
    public string Text { get; internal set; } = "";
}

public enum GoalKind { Work, WatchPerson, SitNear, Approach, GuardDoor, Search }

/// <summary>A plain wish for a member of the staff: the app finds the way.</summary>
public sealed class Goal
{
    public GoalKind Kind { get; internal set; }
    public int Player { get; internal set; }
    public string ExitId { get; internal set; } = "";
    public Place Place { get; internal set; }
    public double X { get; internal set; }
    public double Z { get; internal set; }
}

public enum HuntPhase { Approaching, Searching }

public sealed class Hunt
{
    public int Player { get; internal set; }
    public HuntPhase Phase { get; internal set; }
    public List<int> Pursuers { get; internal set; } = [];
    public double Minutes { get; internal set; }
    public double UnseenMinutes { get; internal set; }
    /// <summary>Where they saw the player last.</summary>
    public double LastX { get; internal set; }
    public double LastZ { get; internal set; }
}

public enum FavourKind { ReachPlace, LoseMoney, StayNear, SitAt, DoDeed, Wear, SeenByCameras }

/// <summary>A job for the mob.</summary>
public sealed class Favour
{
    public string Id { get; internal set; } = "";
    public FavourKind Kind { get; internal set; }
    public string Title { get; internal set; } = "";
    public string Text { get; internal set; } = "";
    public double Progress { get; internal set; }
    public double Needed { get; internal set; }
    /// <summary>The evening by whose end it must be done.</summary>
    public int DueEvening { get; internal set; }
    public Game Game { get; internal set; }
    public Place Place { get; internal set; }
    public Deed Deed { get; internal set; }
    public string ItemId { get; internal set; } = "";
    public int ObserverId { get; internal set; }
    internal List<int> Seen { get; set; } = [];
}

/// <summary>What stays of a face that did not come back.</summary>
public sealed class Headstone
{
    public int Player { get; internal set; }
    public string Name { get; internal set; } = "";
    public string Face { get; internal set; } = "";
    public int Evening { get; internal set; }
    public int Evenings { get; internal set; }
    public decimal BestWin { get; internal set; }
    public decimal MoneyBuried { get; internal set; }
    public string LastWords { get; internal set; } = "";
    public string Epitaph { get; internal set; } = "";
}

public sealed class MobPlayer
{
    public int Number { get; internal set; }
    public string Name { get; internal set; } = "";
    /// <summary>Position, looks and the file the house keeps.</summary>
    public Suspect Person { get; internal set; } = new();
    public Place Place { get; internal set; } = Place.CarPark;
    /// <summary>Money on you: chips and notes. It is lost when you are.</summary>
    public decimal Pocket { get; internal set; }
    /// <summary>Money in the car boot: safe.</summary>
    public decimal Boot { get; internal set; }
    /// <summary>Everything in the wardrobe in the car, worn or not.</summary>
    public List<string> Wardrobe { get; internal set; } = [];
    /// <summary>One set of clothes that is carried in a bag and can be put on in the washroom.</summary>
    public List<string> Spare { get; internal set; } = [];
    /// <summary>0 (sober) to 100: free drinks. Slows down, loosens beards and tongues.</summary>
    public double Tipsy { get; internal set; }
    public TalkState? Talk { get; internal set; }
    /// <summary>Minutes left to answer the manager's invitation, 0 when there is none.</summary>
    public double InviteMinutes { get; internal set; }
    public Favour? Favour { get; internal set; }
    /// <summary>True once "not in this house again tonight" has been said, or the evening is over for this player.</summary>
    public bool Gone { get; internal set; }

    // the career of this face
    public int Evenings { get; internal set; }
    public decimal BestWin { get; internal set; }
    public int TimesCaught { get; internal set; }
    public int Escapes { get; internal set; }

    internal string PlotId { get; set; } = "";
    internal Game PlotGame { get; set; }
    internal double SatMinutes { get; set; }
    internal decimal WonHere { get; set; }
    internal double BigWinAgo { get; set; } = 999;
    internal Stage Answered { get; set; }
    internal double NextDrink { get; set; }
    internal double NextEncounter { get; set; } = 6;
    internal double TalkedRecently { get; set; } = 999;
    internal List<string> Facts { get; set; } = [];
    internal decimal StartMoney { get; set; }
    internal decimal Winnings { get; set; }
    internal bool LimitCut { get; set; }
    internal double LoseRest { get; set; }
    internal double StillHere { get; set; }
    internal bool ScoutNear { get; set; }
    public bool Knows(string fact) => Facts.Contains(fact);
}

/// <summary>A way out of the house in a hurry.</summary>
/// <param name="Base">Chance when nobody expects it, 0..1.</param>
/// <param name="Outside">True: ends in the car park. False: they lose you, but you are still inside.</param>
/// <param name="Needs">"" or what is needed: "fact:x", "item:x", "crew:x", "money:n", "crowd".</param>
/// <param name="Helps">What makes it better, in the same words; adds 0.2.</param>
public sealed record ExitDef(string Id, string Name, double Base, bool Outside, string Needs, string Helps, string Works, string Fails);

internal sealed class ExitState
{
    public string Id { get; set; } = "";
    public int Uses { get; set; }
    public double GuardedMinutes { get; set; }
}

public static class Exits
{
    public static readonly IReadOnlyList<ExitDef> All =
    [
        new("main_door", "The main door", 0.70, true, "", "", "Through the front, with your head up. The doorman holds the door. He will be asked about that.", "The doorman has very suddenly become a wall."),
        new("side_door", "The side door", 0.62, true, "", "fact:friend_of_pym", "Out past the bins. Even the cat looks the other way.", "The side door opens inwards, and somebody comes in through it."),
        new("kitchen", "The kitchen", 0.66, true, "", "item:waiter_jacket,fact:kitchen_gap,fact:desmond_kitchen", "Past the soup, past the cook, past a lobster that gets away in the other direction. Out.", "The cook has a ladle and an opinion."),
        new("laundry", "The laundry chute", 0.78, true, "", "fact:gossip", "Two floors in one second. You land in tablecloths and smell of lavender for a week.", "Halfway down, there is a bend. There is also another person in the bend."),
        new("crowd", "The crowd", 0.60, false, "crowd", "fact:neville_saved", "Forty people laugh at something. You laugh, too, and are forty-one people.", "The crowd opens like a curtain, with you on the stage."),
        new("lights", "The fuse box", 0.80, false, "crew:Insider,item:tool_box", "", "Dark. Somebody screams for fun. When the light comes back, you are not where you were.", "You pull the switch. The fish tank goes out. Only the fish tank."),
        new("distraction", "A loud distraction", 0.72, true, "crew:Distraction,money:100", "crew:Distraction", "A tray of glasses, a proposal, and a fainting fit, all at once. Nobody sees a door close.", "The glasses fall. Everybody looks. At you."),
        new("driver", "The friend with the car", 0.88, true, "crew:Driver", "", "A car door is open, and so is the car. You are lying on somebody's shopping, but you are out.", "The friend with the car is behind a lorry that is behind another lorry."),
        new("coats", "The cloakroom", 0.58, false, "", "money:20", "You hang between two furs and breathe through a sleeve. The good suits walk past. One of them strokes the fur.", "\"Number forty-two?\" says the cloakroom lady, and takes you off the hook."),
        new("band", "The double bass case", 0.74, true, "money:150", "", "The band goes home at one. The bass is heavier than usual, and it says sorry on the stairs.", "The bass player opens the case to put in the bass. You both apologise."),
        new("conga", "The conga line", 0.66, true, "crowd", "item:holiday_shirt", "You put your hands on a stranger's shoulders. The line goes through the lobby, out of the door, and round the fountain. Music is a wonderful thing.", "The conga line turns round. Now you are leading it, straight towards the good suits."),
        new("flowers", "The flower van", 0.70, true, "", "item:overalls", "You carry a wreath out of the back door. It says \"With deepest sympathy\". You feel that it is not for you.", "The wreath has a name on the ribbon. It is yours. They were early."),
    ];
    public static ExitDef? Find(string id) { foreach (var e in All) if (e.Id == id) return e; return null; }
}
