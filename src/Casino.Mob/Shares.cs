namespace Casino.Mob;

/// <summary>A piece of the Lucky Break that is for sale, under another name.</summary>
public sealed record ShareLot(string Id, int Floor, int Percent, decimal Price, string Name);
public sealed record ShareContact(int Floor, string Id, string Name, string Text);

public sealed class Holding
{
    public string Lot { get; internal set; } = "";
    public int Player { get; internal set; }
    public decimal Paid { get; internal set; }
    public int Evening { get; internal set; }
}

/// <summary>What the friends own of the house together, and how much somebody upstairs wonders about it.</summary>
public sealed class ShareBook
{
    public List<Holding> Held { get; internal set; } = [];
    /// <summary>0..100, apart from the danger bar. From 50 the prices rise by a quarter, from 75 nobody sells until it is lower.</summary>
    public double Attention { get; internal set; }
    public int Percent { get { int n = 0; foreach (var h in Held) n += ShareList.Find(h.Lot)!.Percent; return n; } }
    public bool Has(string lot) => Held.Exists(h => h.Lot == lot);
}

public static class ShareList
{
    public const int Majority = 51;
    public static readonly IReadOnlyList<ShareContact> Contacts =
    [
        new(1, "agnes", "Agnes Thimble, lost property", "People leave umbrellas, teeth, and now and then a piece of a casino. After a year it belongs to whoever asks nicely."),
        new(2, "cosmo", "Cosmo, the pianist", "He is often paid in paper. He would rather be paid in money."),
        new(3, "finch", "Leopold Finch, curator", "Behind three of the pictures there is an envelope. He calls it the permanent collection."),
        new(4, "steward", "The Steward", "He looks after the members. Several have asked him to look after something quietly. He is very tired of it."),
        new(5, "wick", "Mr. Wick, accounts", "He has sat beside the vault for thirty years, and it has never once said good morning."),
        new(6, "sister", "The lady who comes on Mondays", "\"My brother gave me these instead of flowers,\" she says. \"Every year. I like flowers.\""),
    ];

    public static readonly IReadOnlyList<ShareLot> Lots =
    [
        new("a1", 1, 1, 2_000, "The Late Umbrella Trust"), new("a2", 1, 1, 2_000, "A. Nobody and Daughters"),
        new("b1", 2, 1, 5_000, "Left Hand Music"), new("b2", 2, 1, 5_000, "The Friends of the Third Pedal"), new("b3", 2, 1, 5_000, "Encore Laundry"),
        new("c1", 3, 2, 15_000, "Still Life with Lawyer"), new("c2", 3, 2, 15_000, "The Society for Frames"), new("c3", 3, 2, 15_000, "Untitled, Limited"),
        new("d1", 4, 2, 25_000, "The Armchair Fund"), new("d2", 4, 2, 25_000, "Brandy and Sons, no sons"), new("d3", 4, 2, 25_000, "The Quiet Room"), new("d4", 4, 2, 25_000, "A Gentleman Who Prefers Not To"),
        new("e1", 5, 4, 75_000, "Rounding Differences"), new("e2", 5, 4, 75_000, "Carried Forward"), new("e3", 5, 4, 75_000, "The Pension of Somebody Else"), new("e4", 5, 4, 75_000, "Sundry"),
        new("f1", 6, 5, 150_000, "Instead of Flowers, one"), new("f2", 6, 5, 150_000, "Instead of Flowers, two"), new("f3", 6, 5, 150_000, "Instead of Flowers, three"), new("f4", 6, 5, 150_000, "Instead of an Apology"),
    ];
    public static ShareLot? Find(string id) { foreach (var l in Lots) if (l.Id == id) return l; return null; }
    public static ShareContact ContactOf(int floor) => Contacts[floor - 1];
}

public sealed partial class GuestGame
{
    public ShareBook Shares => _s.Shares;

    /// <summary>Has anybody been introduced to the person who sells on this floor? Talking helps (<see cref="Met"/>); after a few visits word gets round by itself.</summary>
    public bool KnowsContact(int floor) => _s.Story.Met.Contains(ShareList.ContactOf(floor).Id) || (floor == 1 ? _s.Evening >= 4 : floor <= _s.Visits.Count && _s.Visits[floor - 1] >= 3);

    /// <summary>What a piece costs now.</summary>
    public decimal SharePrice(string lot) => ShareList.Find(lot) is { } l ? _s.Shares.Attention >= 50 ? l.Price * 1.25m : l.Price : 0;

    /// <summary>Why this piece cannot be bought now, "" if it can.</summary>
    public string ShareProblem(int player, string lot)
    {
        var p = Player(player);
        if (!_s.FloorsOn || ShareList.Find(lot) is not { } l) return "That is not for sale. Nor does it exist.";
        if (_s.Shares.Has(lot)) return "You have that one already, under a name you should try to remember.";
        if (l.Floor > Floors.Open) return $"Somebody in {FloorBook.All[l.Floor - 1].Name} would know about that.";
        if (!KnowsContact(l.Floor)) return "It is for sale. Nobody will tell you by whom.";
        if (p.Place != Place.Floor || Floors.FloorOf(player).Number != l.Floor) return $"{ShareList.ContactOf(l.Floor).Name}: only in person, and only in {FloorBook.All[l.Floor - 1].Name}.";
        if (StageOf(player) >= Stage.Watched) return "\"Not while they are looking at you, dear.\"";
        if (_s.Shares.Attention >= 75) return "Somebody upstairs has asked who all these people are. Let them find another hobby first.";
        if (_s.Shares.Held.Exists(h => h.Evening == _s.Evening && ShareList.Find(h.Lot)!.Floor == l.Floor)) return "One piece an evening. More would look like a plan.";
        return p.Boot < SharePrice(lot) ? $"{Tools.Money(SharePrice(lot))}, from the boot." : "";
    }

    /// <summary>Buys a piece for everybody, paid from this player's boot.</summary>
    public Reply BuyShare(int player, string lot)
    {
        if (Far is not null) return Away("BuyShare", lot);
        string no = ShareProblem(player, lot);
        if (no.Length > 0) return Reply.No(no);
        var l = ShareList.Find(lot)!; var p = Player(player); var b = _s.Shares; decimal price = SharePrice(lot); double was = b.Attention;
        p.Boot -= price;
        b.Held.Add(new Holding { Lot = lot, Player = player, Paid = price, Evening = _s.Evening });
        b.Attention = Math.Min(100, b.Attention + (8 + 2 * l.Percent) * (1 - 0.12 * _s.Story.SkillOf("Forger")));
        string text = $"{l.Percent} percent of the Lucky Break now belongs to \"{l.Name}\". That makes {b.Percent} percent.";
        Tell(0, Icon.Envelope, text, -price);
        if (was < 50 && b.Attention >= 50) Tell(0, Icon.Eye, "Upstairs somebody has written all the small owners on one sheet of paper. It is a long sheet. The prices go up.");
        if (was < 75 && b.Attention >= 75)
        {
            Tell(0, Icon.Eye, "\"Who are all these people?\" asks Mr. Sunday. Nobody knows. That is not an answer he collects.");
            foreach (var x in _s.Players) if (_s.Eye.File(x.Person.DossierId) is { } d) _s.Eye.Remember(d, Math.Max(d.Memory, Math.Min(55, d.Memory + 10)), "They are looking at everybody who has lately become quiet.");
            Report();
        }
        CheckLog(p);
        return Reply.Yes(text);
    }

    private void Calm(double by) => _s.Shares.Attention = Math.Max(0, _s.Shares.Attention - by);
}
