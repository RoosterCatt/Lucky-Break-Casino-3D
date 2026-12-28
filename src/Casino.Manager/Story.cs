namespace Casino.Manager;

/// <summary>A tale that goes on: plain data, so it can be saved and sent. What each step says and does is in ManagerGame.Tales*.cs.</summary>
internal sealed class Story
{
    public DecisionKind Kind { get; set; }
    /// <summary>0 for the first card, then the number of the step that comes next.</summary>
    public int Step { get; set; }
    /// <summary>When the next step is due, in open minutes since the first opening.</summary>
    public double Due { get; set; }
    /// <summary>The answer that led here.</summary>
    public int Choice { get; set; }
    /// <summary>0 to 1, drawn at the start: the hidden truth of this tale (guilty or not, and so on).</summary>
    public double Truth { get; set; }
    public string Name { get; set; } = "";
    public int Look { get; set; }
    public string Name2 { get; set; } = "";
    public int GuestId { get; set; }
    public int GuestId2 { get; set; }
    public int StaffId { get; set; }
    public int StaffId2 { get; set; }
    public string? PlotId { get; set; }
    public decimal Amount { get; set; }
    public int Number { get; set; }
}

/// <summary>What a visible incident is. The game picks a figure, a prop or a scene for each.</summary>
public enum IncidentKind
{
    Fight, Lovers, Wedding, Quarrel, EmptyWall, Inspector, FilmStar, FilmCrew, TourBus, Reporter, LostChild, HotMachine, Birthday, Cat, Kittens,
    Ghost, Strike, Magician, Nephew, FlowerVan, Goose, VipGuest, Roses, FoundTicket, NameMixUp, Silence, Lawyer
}

public enum IncidentPlace { Plot, Bar, Cage, Door, Outside }

/// <summary>Something the floor can show while it lasts. The id never changes and is never used again.</summary>
public sealed class Incident
{
    public int Id { get; internal set; }
    public IncidentKind Kind { get; internal set; }
    public IncidentPlace Place { get; internal set; }
    /// <summary>The plot, when Place is Plot.</summary>
    public string? PlotId { get; internal set; }
    /// <summary>The spot in metres, for every place.</summary>
    public double X { get; internal set; }
    public double Z { get; internal set; }
    /// <summary>Guests in the house who take part; may be empty.</summary>
    public IReadOnlyList<int> GuestIds { get; internal set; } = [];
    public IReadOnlyList<int> StaffIds { get; internal set; } = [];
    /// <summary>One short line for a label: "A grey cat called Zero".</summary>
    public string Text { get; internal set; } = "";
    /// <summary>Open minutes left. A lasting incident goes on after closing, the others end with the day.</summary>
    public double MinutesLeft { get; internal set; }
    public bool Lasting { get; internal set; }
}

/// <summary>A card that was answered: by the player, by a named owner, by the clock, or by the staff "as last time".</summary>
public sealed class CardAnswer
{
    /// <summary>The id of the card; 0 when the staff did as last time without asking.</summary>
    public int CardId { get; internal set; }
    public DecisionKind Kind { get; internal set; }
    public int Step { get; internal set; }
    public int Option { get; internal set; }
    /// <summary>Who decided, "" if nobody was named.</summary>
    public string By { get; internal set; } = "";
    public string Message { get; internal set; } = "";
    /// <summary>Money booked at once by this answer.</summary>
    public decimal Money { get; internal set; }
    public int Respect { get; internal set; }
    public int Law { get; internal set; }
}

/// <summary>A cost or an income that comes every night, set by somebody outside this library (see SetDailyExtra).</summary>
public sealed class DailyExtra
{
    public string Id { get; internal set; } = "";
    public string Name { get; internal set; } = "";
    /// <summary>Negative is a cost.</summary>
    public decimal Amount { get; internal set; }
}