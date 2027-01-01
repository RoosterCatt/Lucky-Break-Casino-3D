using Casino.Core;

namespace Casino.Mob;

// SPOILERS. The little jobs somebody does who owes the house a favour.
internal static class Favours
{
    internal sealed record Def(string Id, FavourKind Kind, double Needed, string Title, string Text, string Done);

    public static readonly Def[] All =
    [
        new("bag", FavourKind.ReachPlace, 1, "Carry a bag", "Otis has a bag. The bag has to be in the car park tonight. The bag is nobody's business, least of all the bearer's.", "The bag has arrived. Nobody says thank you. That is how you know that it was important."),
        new("lose", FavourKind.LoseMoney, 200, "Lose on purpose", "Somebody from out of town is watching the {game} tonight and would like to see the house win. Lose {need} there. Sigh now and then.", "You lost beautifully. Mr. Pym says the sigh at the end was too much, but he had tears in his eyes."),
        new("colleague", FavourKind.StayNear, 6, "Watch a colleague", "{who} has bought a boat on a dealer's pay. Stay near {who} for a few minutes and keep your eyes open. You do not have to understand what you see.", "You tell them what you saw. They nod at all the wrong places."),
        new("seat", FavourKind.SitAt, 12, "Keep a seat warm", "A gentleman wants one particular chair at the {game}, later. Sit in it until then. If anybody asks: you love this chair.", "The gentleman comes, looks at the chair, and says that it is too warm."),
        new("cheer", FavourKind.DoDeed, 4, "Be a happy guest", "The gaming commission sends somebody tonight, who will want to see happy people. We are short of those. Talk to people. Pleasantly. Four times will do.", "The commission wrote \"pleasant atmosphere\". Mr. Pym has had it framed."),
        new("tips", FavourKind.DoDeed, 3, "Tip the staff", "The staff are talking about a strike. Tip three times, as if you did that everywhere. Out of your own pocket, naturally. It is a favour, not a purchase.", "There is no strike. A dealer hums. The house calls it leadership."),
        new("singer", FavourKind.Wear, 12, "Be somebody else", "A certain singer cannot come tonight. The posters are up. You have about the right hat size. Wear the gold jacket on the floor for a while and do not, under any circumstances, sing.", "Three people have your autograph. It says \"Best wishes\", which can be anybody."),
        new("cameras", FavourKind.SeenByCameras, 3, "Test the cameras", "We have new cameras and need a face that we know. Walk past three different ones. Look natural. The last one looked natural, and we needed two weeks to find him.", "\"Excellent pictures,\" they tell you. You are not sure that this was good news."),
        new("drinks", FavourKind.DoDeed, 3, "Drink for the house", "The new barman is somebody's nephew. Order three drinks and finish them. Do not say what you taste. Write it down.", "Your report has one word on it. The barman now works in the garden."),
    ];

    public static Favour Make(IRng rng, MobPlayer p, IReadOnlyList<Observer> eyes, int evening, string? id = null)
    {
        Def d;
        do d = rng.Pick(All); while (p.Knows("favour:" + d.Id) && CountDone(p) < All.Length && id is null);
        if (id is not null) d = Array.Find(All, x => x.Id == id)!;
        var game = rng.Pick(new[] { Game.Blackjack, Game.Roulette, Game.Baccarat });
        Observer? who = null;
        foreach (var o in eyes) if (o.Kind is EyeKind.Dealer or EyeKind.PitBoss && (who is null || rng.Chance(0.3))) who = o;
        if (d.Kind == FavourKind.StayNear && who is null) d = All[0];
        double need = d.Kind == FavourKind.LoseMoney ? (double)Tools.Say(Tools.Clamp((double)p.Pocket * 0.15, 50, 1500)) : d.Needed;
        return new Favour
        {
            Id = d.Id, Kind = d.Kind, Title = d.Title, Needed = need, DueEvening = evening + 1, Game = game, Place = Place.CarPark,
            Deed = d.Id switch { "cheer" => Deed.SmallTalk, "tips" => Deed.Tip, _ => Deed.Drink }, ItemId = d.Id == "singer" ? "gold_jacket" : "", ObserverId = who?.Id ?? 0,
            Text = d.Text.Replace("{game}", GameName(game)).Replace("{need}", Tools.Money((decimal)need)).Replace("{who}", who?.Name ?? "Somebody"),
        };
    }

    private static int CountDone(MobPlayer p) { int n = 0; foreach (var d in All) if (p.Knows("favour:" + d.Id)) n++; return n; }

    public static string DoneText(string id) => Array.Find(All, d => d.Id == id)!.Done;

    public static string GameName(Game g) => g switch
    {
        Game.Blackjack => "blackjack table", Game.Roulette => "roulette", Game.Baccarat => "baccarat table", Game.Craps => "craps table", Game.MoneyWheel => "money wheel", Game.Slot => "slots",
        Game.Poker => "poker table", Game.Ultimate => "hold'em table", Game.Race => "horse race", Game.ThreeCard => "three card table", Game.SicBo => "sic bo table", Game.PaiGow => "pai gow table", Game.War => "war table", Game.Faro => "faro table", _ => g.ToString().ToLowerInvariant() + " table",
    };
}
