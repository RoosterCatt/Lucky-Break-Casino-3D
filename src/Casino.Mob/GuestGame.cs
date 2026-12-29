using Casino.Core;

namespace Casino.Mob;

internal sealed class GuestState
{
    public ulong[] Luck { get; set; } = [];
    public HouseTemper Temper { get; set; } = HouseTemper.Normal;
    public bool OneLife { get; set; }
    public int Evening { get; set; } = 1;
    public double Minute { get; set; }
    public bool Raining { get; set; }
    public double DarkMinutes { get; set; }
    public HouseEye Eye { get; set; } = new();
    public List<Observer> Eyes { get; set; } = [];
    public List<MobPlayer> Players { get; set; } = [];
    public List<Hunt> Hunts { get; set; } = [];
    public List<ExitState> Exits { get; set; } = [];
    public List<HouseOrder> Orders { get; set; } = [];
    public List<MobNews> News { get; set; } = [];
    public List<Headstone> Graves { get; set; } = [];
    public List<string> UsedLines { get; set; } = [];
    public int LastNumber { get; set; }
    public int LastObserver { get; set; }
    public StoryState Story { get; set; } = new();
    public bool FloorsOn { get; set; }
    public FloorState Floors { get; set; } = new();
    public ShareBook Shares { get; set; } = new();
    public TeamState Team { get; set; } = new();
    /// <summary>Rides to each floor.</summary>
    public List<int> Visits { get; set; } = [];
}

/// <summary>
/// Playing against the mob, for one player or several. The app reports what happens (positions, rounds, deeds), calls <see cref="Tick"/>
/// with minutes, and shows the bar, the orders and the talks. Every command says which player acts. Use it from one thread.
/// </summary>
public sealed partial class GuestGame
{
    private readonly GuestState _s;
    private readonly MobRng _rng;

    private GuestGame(GuestState s) { _s = s; _rng = new MobRng(s.Luck); }

    public static GuestGame New(IRng seed, HouseTemper temper = HouseTemper.Normal, bool oneLife = false)
    {
        var g = new GuestGame(new GuestState { Luck = new MobRng(seed).State, OneLife = oneLife });
        g.SetTemper(temper);
        g._s.Raining = g._rng.Chance(0.25);
        foreach (var e in Exits.All) g._s.Exits.Add(new ExitState { Id = e.Id });
        return g;
    }

    public static GuestGame Load(string json)
    {
        var s = SaveText.Read<GuestState>(json);
        // Saves from before the floors have none of these.
        s.Floors ??= new(); s.Shares ??= new(); s.Visits ??= []; s.Story.Quests ??= []; s.Story.Met ??= [];
        return new(s);
    }
    /// <summary>Everything, at any moment, also in the middle of a talk or a hunt. A loaded game goes on with the same luck.</summary>
    public string Save() => SaveText.Write(_s);

    // ---- What the app reads ----

    public HouseTemper Temper => _s.Temper;
    public bool OneLife => _s.OneLife;
    public int Evening => _s.Evening;
    public double Minute => _s.Minute;
    /// <summary>Rain outside: bad for hair dye between the car and the door.</summary>
    public bool Raining => _s.Raining;
    public bool Dark => _s.DarkMinutes > 0;
    public HouseEye Eye => _s.Eye;
    public IReadOnlyList<Observer> Observers => _s.Eyes;
    public IReadOnlyList<MobPlayer> Players => _s.Players;
    public IReadOnlyList<Hunt> Hunts => _s.Hunts;
    public IReadOnlyList<Headstone> Graves => _s.Graves;
    /// <summary>The last 200, oldest first; ask for new ones by number.</summary>
    public IReadOnlyList<HouseOrder> Orders => _s.Orders;
    public IReadOnlyList<MobNews> News => _s.News;

    public MobPlayer Player(int number)
    {
        foreach (var p in _s.Players) if (p.Number == number) return p;
        throw new ArgumentException("There is no player " + number);
    }
    /// <summary>0 to 100 for this player's face.</summary>
    public double Danger(int player) => _s.Eye.File(Player(player).Person.DossierId)?.Danger ?? 0;
    public Stage StageOf(int player) => _s.Eye.File(Player(player).Person.DossierId)?.Stage ?? Stage.Nobody;
    public Hunt? HuntFor(int player) { foreach (var h in _s.Hunts) if (h.Player == player) return h; return null; }
    /// <summary>How clearly the house sees this player now: for the small eye beside the bar.</summary>
    public double Seen(int player) => Player(player).Person.Seen;

    public static string StageName(Stage s) => s switch
    {
        Stage.Nobody => "Nobody", Stage.Noticed => "Noticed", Stage.Watched => "Watched", Stage.Pressed => "Pressed", _ => "Hunted",
    };

    // ---- Setting up ----

    public Reply SetTemper(HouseTemper temper)
    {
        if (Far is not null) return Reply.Yes();
        _s.Temper = temper;
        _s.Eye.Temper = temper switch { HouseTemper.Light => 0.7, HouseTemper.Strict => 1.25, _ => 1 };
        if (temper == HouseTemper.Quiet) { _s.Hunts.Clear(); foreach (var o in _s.Eyes) o.Goal = new Goal(); }
        return Reply.Yes(temper == HouseTemper.Quiet ? "The mob has the night off." : "");
    }

    /// <summary>A win of this size hurts the house (default $6,000): set it to about 60 times the usual table maximum.</summary>
    public void SetPainfulWin(decimal amount) => _s.Eye.PainfulWin = Math.Max(100, (double)amount);

    public MobPlayer AddPlayer(int number, string name, decimal pocket, decimal boot = 0)
    {
        var p = new MobPlayer { Number = number, Name = name, Pocket = pocket, Boot = boot, Wardrobe = ["own_clothes", "glasses_wire"], Evenings = 1 };
        p.Person.Key = number;
        p.Person.Look.Body = Body.From(_rng);
        p.Person.Look.Items.Add(new Worn { Id = "own_clothes" });
        p.Person.Hidden = true;
        p.StartMoney = pocket;
        _s.Players.Add(p);
        Adopt();
        return p;
    }

    public void RemovePlayer(int number)
    {
        TeamLeaves(number);
        _s.Players.RemoveAll(p => p.Number == number);
        EndHunt(number, null);
        if (_s.FloorsOn) Floors.Forget(number);
        Adopt();
    }

    /// <summary>What a player who has left was in the middle of goes to somebody else; the chair at the table is only free again.</summary>
    private void Adopt()
    {
        if (_s.Players.Count == 0) return;
        if (_s.Story.Job is { } job && !_s.Players.Exists(p => p.Number == job.Player)) job.Player = _s.Players[0].Number;
        if (_s.Story.Table is { } t && !_s.Players.Exists(p => p.Number == t.Player)) _s.Story.Table = null;
    }

    public Observer AddObserver(EyeKind kind, string name, double skill, double x, double z, double yaw, string? plotId = null)
    {
        var o = Observer.Make(kind, name, skill, x, z, yaw);
        o.Id = ++_s.LastObserver; o.PlotId = plotId;
        _s.Eyes.Add(o);
        return o;
    }

    public void RemoveObserver(int id) => _s.Eyes.RemoveAll(o => o.Id == id);

    public void MoveObserver(int id, double x, double z, double yaw, double attention = -1)
    {
        foreach (var o in _s.Eyes) if (o.Id == id) { o.X = x; o.Z = z; o.Yaw = yaw; if (attention >= 0) o.Attention = attention; }
    }

    // ---- The player moves ----

    /// <summary>Where the player is, every frame or a few times a second. <paramref name="hidden"/>: something stands between.</summary>
    public void Move(int player, double x, double z, double light = 0.8, double crowd = 0, bool hidden = false)
    {
        var s = Player(player).Person;
        s.X = x; s.Z = z; s.Light = Dark ? Math.Min(light, 0.12) : light; s.Crowd = crowd;
        s.Hidden = hidden || Player(player).Place != Place.Floor;
    }

    /// <summary>Through a door. The house sees nothing in the washroom and in the car.</summary>
    public Reply Go(int player, Place place)
    {
        if (Far is not null) return Away("Go", place);
        var p = Player(player);
        if (p.Talk is not null) return Reply.No("Somebody is talking to you.");
        if (p.Gone && place != Place.Home) return Reply.No("Not tonight.");
        var from = p.Place;
        if (from == place) return Reply.Yes();
        bool outside = place is Place.CarPark or Place.Car or Place.Home;
        if (outside && from is Place.Floor or Place.Washroom && place != Place.Washroom && HuntFor(player) is not null) return Reply.No("Not that easily. Pick a way out.");
        if (place == Place.Kitchen) Do(player, Deed.StaffDoor);
        p.Place = place;
        p.Person.Hidden = place != Place.Floor;
        if (place == Place.CarPark || from == Place.CarPark && place == Place.Floor) Weather(p);
        if (place == Place.CarPark) FavourStep(p, FavourKind.ReachPlace, 1);
        if (outside && from == Place.Floor) LeaveSeat(p);
        if (outside) Ground(p);
        if (place == Place.Car) MaybeInCar(p);
        if (place == Place.CarPark) StoryMoney(p);
        return Reply.Yes();
    }

    private void Weather(MobPlayer p)
    {
        if (!_s.Raining) return;
        foreach (var w in p.Person.Look.Items) if ((w.Item.Weak & Weak.Rain) != 0) WearDown(p, w, 45);
    }

    // ---- Money ----

    /// <summary>The app's balance is the truth for the pocket; call this when it changed without a round reported here.</summary>
    /// <summary>The name the others see, when it is another one than in the save.</summary>
    public void Rename(int player, string name) { if (name.Length > 0) Player(player).Name = name; }
    public void SetPocket(int player, decimal amount) => Player(player).Pocket = Math.Max(0, amount);

    public Reply ToBoot(int player, decimal amount)
    {
        if (Far is not null) return Away("ToBoot", amount);
        var p = Player(player);
        if (p.Place != Place.Car) return Reply.No("The boot is on the car. You are not.");
        if (amount <= 0 || amount > p.Pocket) return Reply.No("You do not have that on you.");
        p.Pocket -= amount; p.Boot += amount;
        Tell(p.Number, Icon.Car, $"{Tools.Money(amount)} in the boot, under the blanket. Safe.", -amount);
        StoryMoney(p);
        return Reply.Yes();
    }

    public Reply FromBoot(int player, decimal amount)
    {
        if (Far is not null) return Away("FromBoot", amount);
        var p = Player(player);
        if (p.Place != Place.Car) return Reply.No("The boot is on the car. You are not.");
        if (amount <= 0 || amount > p.Boot) return Reply.No("There is not that much in the boot.");
        p.Boot -= amount; p.Pocket += amount; p.StartMoney += amount;
        Tell(p.Number, Icon.Car, $"{Tools.Money(amount)} from the boot. It was safer there.", amount);
        return Reply.Yes();
    }

    private void Pay(MobPlayer p, decimal amount, string text, Icon icon = Icon.Money)
    {
        amount = Math.Min(p.Pocket, Math.Max(0, Math.Round(amount)));
        if (amount == 0) return;
        p.Pocket -= amount;
        Tell(p.Number, icon, text.Replace("{0}", Tools.Money(amount)), -amount);
    }

    private void Give(MobPlayer p, decimal amount, string text)
    {
        p.Pocket += Math.Round(amount);
        Tell(p.Number, Icon.Money, text.Replace("{0}", Tools.Money(amount)), Math.Round(amount));
    }

    // ---- Playing ----

    /// <summary>The player takes a seat. <paramref name="count"/>: the true count of the shoe at this moment, if it has one.</summary>
    public void Sit(int player, string plotId, Game game, double? count = null)
    {
        if (Far is not null) { Away("Sit", plotId, game, (object?)count ?? ""); return; }
        var p = Player(player);
        p.PlotId = plotId; p.PlotGame = game; p.SatMinutes = 0; p.WonHere = 0;
        if (count >= 2) Do(player, Deed.HotSeat, Math.Min(2, count.Value / 2.5));
    }

    /// <summary>The player gets up.</summary>
    public void Stand(int player) { if (Far is not null) Away("Stand"); else LeaveSeat(Player(player)); }

    private void LeaveSeat(MobPlayer p)
    {
        if (p.PlotId.Length == 0) return;
        if (p.BigWinAgo < 2 && p.WonHere > 0) Do(p.Number, Deed.HitAndRun);
        if (p.LimitCut) { p.LimitCut = false; Order(OrderKind.LimitBack, p.Number, 0, "", p.PlotId, 1); }
        p.PlotId = "";
    }

    /// <summary>A round is over. The pocket follows it, so do not call <see cref="SetPocket"/> for the same round.</summary>
    public void Round(int player, RoundSeen r)
    {
        if (Far is not null) { Away("Round", r.PlotId, r.Game, r.Stake, r.Returned, r.OpeningBet, (object?)r.Count ?? "", (object?)r.Odds?.Edge ?? "", (object?)r.Odds?.Spread ?? "", (object?)r.Odds?.Top ?? ""); return; }
        var p = Player(player);
        decimal net = r.Returned - r.Stake;
        if (!FromPot(player)) p.Pocket = Math.Max(0, p.Pocket + net);
        p.WonHere += net; p.Winnings += net;
        p.BestWin = Math.Max(p.BestWin, p.Winnings);
        double usual = _s.Eye.File(p.Person.DossierId)?.UsualBet ?? 0;
        if (net >= 100 && (double)net >= Math.Max(4 * (usual > 0 ? usual : (double)r.Stake), _s.Eye.PainfulWin * p.Person.Scale / 40)) p.BigWinAgo = 0;
        if (r.Stake > 0) LogRound(p, r.Game.ToString(), net > 0);
        if (r.Stake > r.Returned) FavourLoss(p, r.Game, (double)(r.Stake - r.Returned));
        else if (r.Returned > r.Stake) FavourLoss(p, r.Game, -(double)(r.Returned - r.Stake));
        if (_s.Temper == HouseTemper.Quiet) return;

        var eyes = EyesAt(p, r, net);
        double seen = Sight.Together(eyes, p.Person.X, p.Person.Z, p.Person.Light, 0, out var best);
        if (best is null) return;
        double skill = 0;
        foreach (var o in eyes) if (o.BribedBy == 0 && Sight.Clarity(o, p.Person.X, p.Person.Z, p.Person.Light, 0) > 0.15) skill = Math.Max(skill, o.Skill * (o.Kind == EyeKind.Camera ? 0.9 : 1));
        var file = _s.Eye.File(p.Person.DossierId) ?? _s.Eye.Open(p.Person, _rng);
        _s.Eye.Round(file, r, Math.Max(seen, SeatedAt(p, r) ? 0.35 : 0), skill, best.Name);
        TeamBet(p, r, Math.Max(seen, SeatedAt(p, r) ? 0.35 : 0), skill);
        Report();
    }

    private static bool SeatedAt(MobPlayer p, RoundSeen r) => p.PlotId == r.PlotId && r.PlotId.Length > 0;

    /// <summary>Eyes for a round: everybody who can see, the dealer of the table in any case, and the bell of a machine that pays big.</summary>
    private List<Observer> EyesAt(MobPlayer p, RoundSeen r, decimal net)
    {
        var eyes = new List<Observer>(_s.Eyes);
        bool machine = r.Game is Game.Slot or Game.Keno;
        if (machine && net >= 200 && net >= r.Stake * 40)
            eyes.Add(new Observer { Kind = EyeKind.Machine, Name = "The machine", Skill = 0.3, Attention = 1, X = p.Person.X, Z = p.Person.Z, Range = 3, Cone = 360 });
        else if (!machine && SeatedAt(p, r))
        {
            bool dealer = false;
            foreach (var o in eyes) if (o.PlotId == r.PlotId && o.Kind == EyeKind.Dealer) dealer = true;
            if (!dealer) eyes.Add(new Observer { Kind = EyeKind.Dealer, Name = r.Game == Game.Scoundrel ? "The skulls" : "The dealer", Skill = 0.4, Attention = 0.8, X = p.Person.X, Z = p.Person.Z, Range = 3, Cone = 360 });
        }
        return eyes;
    }

    /// <summary>The player did something the house may care about. Strength 1 is normal, 2 is a lot. Good deeds count even in the dark.</summary>
    public void Do(int player, Deed deed, double strength = 1)
    {
        if (Far is not null) { Away("Deed", deed, strength); return; }
        var p = Player(player);
        if (deed is Deed.SmallTalk or Deed.GoodStory or Deed.Questions) p.TalkedRecently = 0;
        if (deed == Deed.Drink) { p.Tipsy = Math.Min(100, p.Tipsy + 18); FavourDeed(p, deed); }
        else FavourDeed(p, deed);
        if (deed == Deed.Fight) foreach (var w in new List<Worn>(p.Person.Look.Items)) if ((w.Item.Weak & Weak.Scuffle) != 0) WearDown(p, w, _rng.Range(15, 60));
        StoryFact(p, "deed:" + deed, 1);
        if (_s.Temper == HouseTemper.Quiet) return;
        bool good = Deeds.Of(deed).Size < 0;
        double seen = p.Person.Hidden && !good ? 0 : Sight.Together(_s.Eyes, p.Person.X, p.Person.Z, p.Person.Light, p.Person.Crowd, out _);
        Sight.Together(_s.Eyes, p.Person.X, p.Person.Z, p.Person.Light, p.Person.Crowd, out var by);
        // Upstairs they look more closely at the small things.
        seen = good ? Math.Max(seen, 0.5) : Math.Min(1, seen * p.Person.Strict);
        if (seen < HouseEye.SeenEnough) return;
        var file = _s.Eye.File(p.Person.DossierId) ?? _s.Eye.Open(p.Person, _rng);
        _s.Eye.Act(file, deed, seen, by?.Name ?? "", strength);
        if (good && Teamwork) Team.Cover(file.Id, 2);
        Report();
        if (deed is Deed.Tip or Deed.SmallTalk && file.Stage >= Stage.Watched) MaybeStart(p, "napkin", 0.35);
    }

    /// <summary>A guard gave a warning: the bar moves by these points (less in the light house, more upstairs), whoever else looked. Nothing in a quiet house.</summary>
    public void Warned(int player, double points, int number, bool shownOut = false)
    {
        if (Far is not null) return;
        if (_s.Temper == HouseTemper.Quiet || points <= 0) return;
        var p = Player(player);
        _s.Eye.Warned(_s.Eye.File(p.Person.DossierId) ?? _s.Eye.Open(p.Person, _rng), points, number, shownOut);
        Report();
    }

    /// <summary>Money in a folded newspaper. The answer depends on the person, the sum and how hot you are.</summary>
    public Reply Bribe(int player, int observerId, decimal amount)
    {
        if (Far is not null) return Away("Bribe", observerId, amount);
        var p = Player(player);
        if (amount < 20 || amount > p.Pocket) return Reply.No("That is not an envelope, that is a gesture.");
        Observer? o = null;
        foreach (var x in _s.Eyes) if (x.Id == observerId) o = x;
        if (o is null || o.Kind is EyeKind.Camera or EyeKind.Machine) return Reply.No("You cannot bribe a lamp.");
        double wish = 150 + 500 * o.Skill + 12 * Danger(player);
        double yes = Tools.Clamp(0.15 + 0.6 * ((double)amount / wish - 0.4), 0.03, 0.92);
        if (_rng.Chance(yes))
        {
            Pay(p, amount, "{0} in a folded newspaper. " + o.Name + " reads the sports page.", Icon.Envelope);
            o.BribedBy = player;
            Do(player, Deed.BribeTaken, Tools.Clamp((double)amount / wish, 0.4, 1.5));
            return Reply.Yes($"{o.Name} has seen nothing, and will go on seeing it.");
        }
        Do(player, Deed.BribeRefused);
        return Reply.No($"{o.Name} gives it back with two fingers. \"You dropped this.\"");
    }

    // ---- Clothes ----

    /// <summary>Buys from the wardrobe list. Shady things need the man in the car park.</summary>
    public Reply Buy(int player, string itemId)
    {
        if (Far is not null) return Away("Buy", itemId);
        var p = Player(player);
        if (!Disguises.Exists(itemId)) return Reply.No("Nobody has heard of that.");
        var item = Disguises.Item(itemId);
        if (p.Wardrobe.Contains(itemId)) return Reply.No("You have one of those.");
        if (p.Place is not (Place.Car or Place.CarPark)) return Reply.No("The man who sells these does not come inside.");
        if (p.Pocket + p.Boot < item.Price) return Reply.No("He looks at your money, and puts it back into your hand.");
        decimal fromPocket = Math.Min(p.Pocket, item.Price);
        p.Pocket -= fromPocket; p.Boot -= item.Price - fromPocket;
        p.Wardrobe.Add(itemId);
        Tell(p.Number, Icon.Face, $"{item.Name}: {item.Pitch}", -item.Price);
        return Reply.Yes(item.Pitch);
    }

    /// <summary>A bag for the washroom: up to three pieces from the wardrobe. Only at the car.</summary>
    public Reply Pack(int player, IReadOnlyList<string> items)
    {
        if (Far is not null) return Away("Pack", items);
        var p = Player(player);
        if (p.Place != Place.Car) return Reply.No("The wardrobe is in the car.");
        if (items.Count > 3) return Reply.No("Three things. It is a bag, not a suitcase.");
        foreach (string id in items) if (!p.Wardrobe.Contains(id)) return Reply.No("You do not own that.");
        p.Spare = new List<string>(items);
        return Reply.Yes("Packed.");
    }

    /// <summary>
    /// Changes what is worn. In the car everything in the wardrobe, in the washroom what is in the bag (and taking off is always
    /// possible), anywhere else only hats, glasses and a different walk, and the whole room may be looking.
    /// </summary>
    public Reply Dress(int player, IReadOnlyList<string> items)
    {
        if (Far is not null) return Away("Dress", items);
        var p = Player(player);
        var look = p.Person.Look;
        var parts = new List<Part>();
        foreach (string id in items)
        {
            if (!Disguises.Exists(id)) return Reply.No("Nobody has heard of that.");
            var part = Disguises.Item(id).Part;
            if (parts.Contains(part)) return Reply.No("One of each. You have one head.");
            parts.Add(part);
            bool wearing = false;
            foreach (var w in look.Items) if (w.Id == id) wearing = true;
            if (wearing) continue;
            bool act = Disguises.Item(id).Price == 0 && part is Part.Walk or Part.Accent;
            if (!act && !(p.Place == Place.Car && p.Wardrobe.Contains(id)) && !(p.Place != Place.Car && p.Spare.Contains(id))) return Reply.No("You do not have that with you.");
            if (p.Place is not (Place.Car or Place.Washroom) && part is not (Part.Hat or Part.Glasses or Part.Walk or Part.Accent)) return Reply.No("Not here. There is a washroom.");
        }
        if (!parts.Contains(Part.Clothes)) return Reply.No("It is not that sort of place. Wear something.");
        foreach (var w in look.Items)
            if (p.Place != Place.Car && !Has(items, w.Id) && !p.Spare.Contains(w.Id) && w.Item.Part is not (Part.Walk or Part.Accent)) p.Spare.Add(w.Id);
        var next = new List<Worn>();
        foreach (string id in items)
        {
            double wear = 0;
            foreach (var w in look.Items) if (w.Id == id) wear = p.Place is Place.Car or Place.Washroom ? w.Wear * 0.3 : w.Wear;
            next.Add(new Worn { Id = id, Wear = wear });
            p.Spare.Remove(id);
        }
        look.Items = next;
        double seen = p.Place != Place.Floor || p.Person.Hidden ? 0 : Sight.Together(_s.Eyes, p.Person.X, p.Person.Z, p.Person.Light, p.Person.Crowd, out _);
        bool fresh = _s.Eye.Changed(p.Person, seen, "", _rng);
        if (fresh) { p.Answered = Stage.Nobody; p.ScoutNear = false; }
        Report();
        string line = Disguises.Remark(look) ?? Disguises.CostumeLine(look) ?? (fresh ? "The mirror does not know you. Good start." : "You look like yourself, in something else.");
        return Reply.Yes(line);
    }

    private static bool Has(IReadOnlyList<string> list, string id) { foreach (string x in list) if (x == id) return true; return false; }

    private void WearDown(MobPlayer p, Worn w, double by)
    {
        if (w.Item.Lasts > 900) return;
        double was = w.Wear;
        w.Wear = Math.Min(100, w.Wear + by);
        if (was < 70 && w.Wear >= 70 && w.Wear < 100) Tell(p.Number, Icon.Face, $"{w.Item.Name}: not much longer. A mirror would help.");
        if (was < 100 && w.Wear >= 100)
        {
            Tell(p.Number, Icon.Face, _rng.Fresh(Disguises.SlipLines(w.Item.Part), _s.UsedLines));
            p.Person.Look.Items.Remove(w);
            if (w.Item.Part == Part.Clothes) p.Person.Look.Items.Add(new Worn { Id = "own_clothes" });
            if (w.Item.Part is not (Part.Walk or Part.Accent)) p.Wardrobe.Remove(w.Id);
            if (p.Place == Place.Floor && !p.Person.Hidden) Do(p.Number, Deed.DisguiseSlipped);
        }
    }

    // ---- Time ----

    /// <summary>Moves the evening on, in minutes of the player's own time (a hunt lasts a few of them). Any size is fine.</summary>
    public void Tick(double minutes)
    {
        if (Far is not null) return;
        while (minutes > 1e-9) { double dt = Math.Min(0.25, minutes); minutes -= dt; Step(dt); }
    }

    private void Step(double dt)
    {
        _s.Minute += dt;
        if (_s.DarkMinutes > 0 && (_s.DarkMinutes -= dt) <= 0) Order(OrderKind.LightsOn, 0, 0, "The light is back. Everybody checks their pockets, then their neighbours.");
        foreach (var e in _s.Exits) e.GuardedMinutes = Math.Max(0, e.GuardedMinutes - dt);
        if (_s.Temper != HouseTemper.Quiet) _s.Eye.Tick(dt);
        for (int i = 0; i < _s.Players.Count; i++) StepPlayer(_s.Players[i], dt);
        for (int i = _s.Hunts.Count - 1; i >= 0; i--) StepHunt(_s.Hunts[i], dt);
        TeamStep(dt);
        StoryTick(dt);
    }

    private readonly List<int> _here = [];
    private void StepPlayer(MobPlayer p, double dt)
    {
        if (p.Place is Place.CarPark or Place.Car or Place.BackRoom or Place.Road or Place.Home) Ground(p);
        p.BigWinAgo += dt; p.TalkedRecently += dt;
        p.Tipsy = Math.Max(0, p.Tipsy - dt * 0.6);
        if (p.PlotId.Length > 0)
        {
            double was = p.SatMinutes;
            p.SatMinutes += dt;
            if (p.BigWinAgo is >= 8 and < 100 && p.BigWinAgo - dt < 8 && p.WonHere > 0) Do(p.Number, Deed.StayedAfterWin);
            if (p.Favour is { Kind: FavourKind.SitAt } f && f.Game == p.PlotGame) { if (was == 0) f.Progress = 0; FavourStep(p, FavourKind.SitAt, dt); }
        }
        if (p.Place == Place.Floor && !p.Gone)
        {
            foreach (var w in new List<Worn>(p.Person.Look.Items))
            {
                double speed = 1;
                if ((w.Item.Weak & Weak.Drink) != 0) speed += p.Tipsy / 40;
                if ((w.Item.Weak & Weak.Warmth) != 0) speed += 0.6 * p.Person.Crowd;
                if ((w.Item.Weak & Weak.Talk) != 0 && p.TalkedRecently < 1) speed += 1.5;
                WearDown(p, w, dt / (w.Item.Lasts * 60) * 100 * speed);
            }
            if (p.Favour is { Kind: FavourKind.Wear } wear) foreach (var w in p.Person.Look.Items) if (w.Id == wear.ItemId) { FavourStep(p, FavourKind.Wear, dt); break; }
            FavourEyes(p, dt);
        }
        if (_s.Temper == HouseTemper.Quiet || p.Place != Place.Floor || p.Gone || p.Talk is not null) return;

        p.Person.Talking = p.TalkedRecently < 0.5;
        _here.Clear(); foreach (var o in _s.Players) if (o != p && o.Person.DossierId != 0 && o.Person.DossierId != p.Person.DossierId) _here.Add(o.Person.DossierId);
        var known = _s.Eye.Watch(p.Person, _s.Eyes, dt, _rng, _here);
        if (known is not null) Order(OrderKind.Recognised, p.Number, 0, $"Somebody turns a page, looks at you, and turns no further. \"{known.Alias}.\"");
        Report();
        if (_s.Eye.File(p.Person.DossierId) is { } file) React(p, file, dt);
    }

    /// <summary>Passes the movements of the bar on to whoever wears the face.</summary>
    private void Report()
    {
        foreach (var c in _s.Eye.TakeChanges())
            foreach (var p in _s.Players)
            {
                if (c.DossierId != p.Person.DossierId) continue;
                Tell(p.Number, c.Icon, $"{(c.Delta >= 0 ? "+" : "-")}{Math.Abs(c.Delta):0} {c.Text}{(c.By.Length > 0 && c.Delta > 0 ? $" ({c.By})" : "")}");
                _s.News[_s.News.Count - 1].Delta = c.Delta;
                LastChange[p.Number] = c;
            }
    }

    /// <summary>The newest movement of each player's bar with its reason (not saved).</summary>
    public Dictionary<int, DangerChange> LastChange { get; } = [];

    // ---- What the house does ----

    private void React(MobPlayer p, Dossier file, double dt)
    {
        if (file.Stage < p.Answered && file.Stage < Stage.Hunted) p.Answered = file.Stage;
        while (p.Answered < file.Stage) { p.Answered++; Enter(p, file, p.Answered); }
        if (p.InviteMinutes > 0 && (p.InviteMinutes -= dt) <= 0) { p.InviteMinutes = 0; Do(p.Number, Deed.SaidNo, 0.8); }
        if (file.Stage >= Stage.Noticed && (p.NextDrink -= dt) <= 0 && HuntFor(p.Number) is null)
        {
            p.NextDrink = _rng.Range(9, 15);
            Order(OrderKind.FreeDrink, p.Number, Nearest(p, EyeKind.Waiter), _rng.Fresh(Lines.Drinks, _s.UsedLines));
        }
        if (file.Stage >= Stage.Watched && p.PlotGame == Game.Blackjack && p.PlotId.Length > 0 && file.Counting > 12 && _rng.Chance(dt / 7))
            Order(OrderKind.ShuffleEarly, p.Number, 0, _rng.Fresh(Lines.Shuffles, _s.UsedLines), p.PlotId);
        // Staying at the table after the smiles have gone is an answer, too.
        if (file.Stage == Stage.Pressed && p.PlotId.Length > 0 && (p.StillHere += dt) >= 8) { p.StillHere = 0; Do(p.Number, Deed.StillHere); }
        p.NextEncounter -= dt;
        if (p.NextEncounter <= 0 && p.Talk is null && HuntFor(p.Number) is null)
        {
            p.NextEncounter = _rng.Range(8, 16);
            if (p.ScoutNear) MaybeStart(p, "scoutprice", 0.6);
            if (file.Stage == Stage.Pressed) MaybeStart(p, "double", 0.35);
            if (p.Person.Look.At(Part.Beard) is not null) MaybeStart(p, "lookalike", 0.25);
            if (_s.Evening >= 3 && p.PlotGame == Game.Slot && p.PlotId.Length > 0) MaybeStart(p, "monday", 0.5);
        }
    }

    private void Enter(MobPlayer p, Dossier file, Stage stage)
    {
        int n = p.Number;
        switch (stage)
        {
            case Stage.Noticed:
                Order(OrderKind.TakeNote, n, Nearest(p, EyeKind.PitBoss), _rng.Fresh(Lines.Noticed, _s.UsedLines));
                p.NextDrink = 2;
                break;
            case Stage.Watched:
                int camera = Nearest(p, EyeKind.Camera);
                Aim(camera, GoalKind.WatchPerson, p);
                Order(OrderKind.TurnCamera, n, camera, _rng.Fresh(Lines.Cameras, _s.UsedLines));
                int scout = Nearest(p, EyeKind.Scout);
                if (scout != 0) { Aim(scout, GoalKind.SitNear, p); p.ScoutNear = true; p.NextEncounter = Math.Min(p.NextEncounter, 5); Order(OrderKind.SitDownNear, n, scout, _rng.Fresh(Lines.Scouts, _s.UsedLines), p.PlotId); }
                if (p.PlotId.Length > 0) { p.LimitCut = true; Order(OrderKind.LowerLimit, n, 0, _rng.Fresh(Lines.Limits, _s.UsedLines), p.PlotId, 0.5); }
                break;
            case Stage.Pressed:
                Order(OrderKind.StopSmiling, n, 0, _rng.Fresh(Lines.Pressed, _s.UsedLines));
                TeamFalls(p, 1);
                if (!p.Knows("dinner:" + _s.Evening)) { p.InviteMinutes = 3; Order(OrderKind.Invite, n, Nearest(p, EyeKind.PitBoss), _rng.Fresh(Lines.Invites, _s.UsedLines)); }
                if (MustGoDown(n)) Order(OrderKind.BringDown, n, Nearest(p, EyeKind.Guard), "\"The lift is this way,\" says a guard. You had not asked.");
                Guard("main_door", 20, n, true);
                break;
            case Stage.Hunted:
                StartHunt(p);
                break;
        }
    }

    /// <summary>The answer to "The manager would like to buy you dinner".</summary>
    public Reply AnswerInvite(int player, bool yes)
    {
        if (Far is not null) return Away("AnswerInvite", yes);
        var p = Player(player);
        if (p.InviteMinutes <= 0) return Reply.No("Nobody has asked.");
        p.InviteMinutes = 0;
        if (!yes) { Do(player, Deed.SaidNo); return Reply.Yes("\"Another time,\" says the pit boss, and writes down which."); }
        p.Facts.Add("dinner:" + _s.Evening);
        Begin(p, "dinner");
        return Reply.Yes();
    }

    /// <summary>The glass on the tray. Yes: friendlier and slower. No: nothing happens.</summary>
    public Reply AnswerDrink(int player, bool yes)
    {
        if (Far is not null) return Away("AnswerDrink", yes);
        if (!yes) return Reply.Yes("No drink for you. Nobody minds.");
        Do(player, Deed.Drink);
        return Reply.Yes();
    }

    private void Guard(string exitId, double minutes, int player, bool say)
    {
        foreach (var e in _s.Exits)
            if (e.Id == exitId)
            {
                bool was = e.GuardedMinutes > 0;
                e.GuardedMinutes = Math.Max(e.GuardedMinutes, minutes);
                if (was) return;
            }
        int guard = 0;
        foreach (var o in _s.Eyes) if (o.Kind is EyeKind.Guard or EyeKind.Doorman && o.Goal.Kind == GoalKind.Work) { guard = o.Id; o.Goal = new Goal { Kind = GoalKind.GuardDoor, ExitId = exitId, Player = player }; break; }
        var order = Order(OrderKind.GuardDoor, player, guard, say ? _rng.Fresh(Lines.Doors, _s.UsedLines) : "");
        order.ExitId = exitId;
    }

    private int Nearest(MobPlayer p, EyeKind kind)
    {
        Observer? best = null;
        double d = double.MaxValue;
        foreach (var o in _s.Eyes)
        {
            if (o.Kind != kind || o.Off || o.BribedBy != 0 || o.Goal.Kind == GoalKind.Approach) continue;
            double x = Tools.Distance(o.X, o.Z, p.Person.X, p.Person.Z);
            if (x < d) { d = x; best = o; }
        }
        return best?.Id ?? 0;
    }

    private void Aim(int observer, GoalKind kind, MobPlayer p)
    {
        foreach (var o in _s.Eyes) if (o.Id == observer) { o.Goal = new Goal { Kind = kind, Player = p.Number, X = p.Person.X, Z = p.Person.Z }; o.Attention = 0.95; }
    }

    // ---- News and orders ----

    private HouseOrder Order(OrderKind kind, int player, int observer, string text, string plot = "", double factor = 1)
    {
        var o = new HouseOrder { Number = ++_s.LastNumber, Minute = _s.Minute, Kind = kind, Player = player, ObserverId = observer, PlotId = plot, Factor = factor, Text = text };
        _s.Orders.Add(o);
        if (_s.Orders.Count > 200) _s.Orders.RemoveAt(0);
        if (text.Length > 0) Tell(player, kind switch { OrderKind.FreeDrink or OrderKind.Invite => Icon.Glass, OrderKind.TurnCamera => Icon.Camera, OrderKind.GuardDoor => Icon.Door, _ => Icon.Eye }, text);
        return o;
    }

    private void Tell(int player, Icon icon, string text, decimal amount = 0)
    {
        _s.News.Add(new MobNews { Number = ++_s.LastNumber, Minute = _s.Minute, Player = player, Icon = icon, Text = text, Amount = amount });
        if (_s.News.Count > 200) _s.News.RemoveAt(0);
    }

    // ---- The end of an evening ----

    /// <summary>The player drives home. What is in the pocket comes along and is safe.</summary>
    public Reply DriveHome(int player)
    {
        if (Far is not null) return Away("DriveHome");
        var p = Player(player);
        if (p.Place != Place.Car) return Reply.No("The car first.");
        if (p.Talk is not null) return Reply.No("There is still somebody talking.");
        TeamHome(player);
        p.Boot += p.Pocket;
        string text = p.Winnings > 0 ? $"Home, {Tools.Money(p.Winnings)} up. You sleep with one shoe on." : p.Winnings < 0 ? $"Home, {Tools.Money(-p.Winnings)} down. They like you a little better now." : "Home, neither up nor down. Nobody will ever write a song about tonight.";
        p.Pocket = 0;
        p.Gone = true; p.Place = Place.Home;
        StoryHome(p);
        Tell(player, Icon.Car, text);
        return Reply.Yes(text);
    }

    /// <summary>Next evening, when everybody has gone home (or was sent). Each player starts at the car with everything in the boot.</summary>
    public Reply NextEvening()
    {
        if (Far is not null) return Away("NextEvening");
        foreach (var p in _s.Players) if (!p.Gone) return Reply.No($"{p.Name} is still out there.");
        _s.Evening++;
        _s.Minute = 0;
        _s.Raining = _rng.Chance(0.25);
        _s.DarkMinutes = 0;
        _s.Hunts.Clear();
        TeamEvening();
        _s.Eye.NextEvening();
        foreach (var o in _s.Eyes) { o.Goal = new Goal(); if (o.BribedBy != 0 && _rng.Chance(0.6)) o.BribedBy = 0; }
        foreach (var e in _s.Exits) { e.GuardedMinutes = 0; if (e.Uses > 0 && _rng.Chance(0.4)) e.Uses--; }
        foreach (var p in _s.Players)
        {
            Ground(p); p.Gone = false; p.Place = Place.Car; p.Person.Hidden = true; p.Evenings++; p.Winnings = 0; p.StartMoney = p.Pocket;
            p.Tipsy = 0; p.InviteMinutes = 0; p.Answered = Stage.Nobody; p.PlotId = ""; p.BigWinAgo = 999; p.ScoutNear = false; p.LimitCut = false; p.NextEncounter = 6;
            if (p.Favour is { } f && _s.Evening > f.DueEvening) BreakFavour(p, f);
            if (p.Knows("named_someone")) { p.Facts.Remove("named_someone"); Tell(p.Number, Icon.Talk, "Somebody who always sat at the end of the bar does not sit there any more. The stool is empty. You know why, and the barman knows that you know."); }
            MaybeInCar(p);
        }
        StoryEvening();
        return Reply.Yes($"Evening {_s.Evening}.{(_s.Raining ? " It rains. Think of your hair." : "")}");
    }
}
