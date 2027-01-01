using System.Globalization;

namespace Casino.Mob;

/// <summary>
/// Playing in somebody else's story. The friend's computer holds a mirror of the host's game to read from; with <see cref="Far"/> set, every
/// function that changes something hands over its name and arguments instead of doing it. The host gives them to <see cref="Perform"/>.
/// </summary>
public sealed partial class GuestGame
{
    /// <summary>Set on a mirror only: where acts go. One line of text, fields parted by <see cref="Cut"/>.</summary>
    public Action<string>? Far { get; set; }
    private const char Cut = '\u001f', Each = '\u001e';
    public const int LongestAct = 1000;

    private Reply Away(string name, params object[] args)
    {
        var s = new System.Text.StringBuilder(name);
        foreach (var a in args) s.Append(Cut).Append(a is IEnumerable<string> l ? string.Join(Each.ToString(), l) : Convert.ToString(a, CultureInfo.InvariantCulture));
        if (s.Length <= LongestAct) Far!(s.ToString());
        return Reply.Yes();
    }

    /// <summary>The whole state as names and values, for a mirror. Where people of the house walk is told roughly: it changes all the time and only matters for finding their figure.</summary>
    public Dictionary<string, string> Picture()
    {
        var d = SaveText.Flat(_s);
        foreach (var k in new List<string>(d.Keys))
        {
            if (k.StartsWith(".Luck", StringComparison.Ordinal) || k.StartsWith(".Team.Luck", StringComparison.Ordinal)) d.Remove(k);
            else if (k.StartsWith(".Eyes.", StringComparison.Ordinal) && (k.EndsWith(".Yaw", StringComparison.Ordinal) || k.EndsWith(".Attention", StringComparison.Ordinal))) d[k] = "0";
            else if (double.TryParse(d[k], NumberStyles.Float, CultureInfo.InvariantCulture, out double v) && d[k].Length > 8 && d[k].IndexOf('.') >= 0 && !Money(k)) d[k] = Math.Round(v, 2).ToString("R", CultureInfo.InvariantCulture);
        }
        return d;
    }
    private static bool Money(string key) => key.EndsWith("Pocket", StringComparison.Ordinal) || key.EndsWith("Boot", StringComparison.Ordinal);
    public static GuestGame Mirror(Dictionary<string, string> picture)
    {
        var d = new Dictionary<string, string>(picture) { [".Luck"] = "4", [".Luck.0"] = "1", [".Luck.1"] = "2", [".Luck.2"] = "3", [".Luck.3"] = "4" };
        return new(SaveText.FromFlat<GuestState>(d));
    }

    /// <summary>
    /// Does what a friend asked for, for this player and nobody else. Everything in the text is checked here; anything strange is refused and changes nothing.
    /// The pocket has to be set before. best = highest bet of the house, floor = the player stands in the hall (what cannot be done from there is refused by the rules).
    /// </summary>
    public Reply Perform(int player, string act, decimal best = 1_000_000)
    {
        var no = Reply.No("");
        if (act is null || act.Length > LongestAct || !_s.Players.Exists(p => p.Number == player)) return no;
        var f = act.Split(Cut);
        string S(int i) => i < f.Length && f[i].Length <= 64 ? f[i] : throw new FormatException();
        int I(int i, int most = 1000) { int v = int.Parse(S(i), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture); return v >= -1 && v <= most ? v : throw new FormatException(); }
        double D(int i, double least, double most) { double v = double.Parse(S(i), NumberStyles.Float, CultureInfo.InvariantCulture); return v >= least && v <= most ? v : throw new FormatException(); }
        decimal M(int i, decimal most) { decimal v = decimal.Parse(S(i), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture); return v >= 0 && v <= most ? v : throw new FormatException(); }
        bool B(int i) => S(i) == "True";
        T E<T>(int i) where T : struct, Enum => Enum.TryParse<T>(S(i), out var v) && Enum.IsDefined(typeof(T), v) ? v : throw new FormatException();
        List<string> L(int i) { var l = new List<string>(); if (i < f.Length && f[i].Length > 0) foreach (var x in f[i].Split(Each)) { if (l.Count >= 24 || x.Length > 40) throw new FormatException(); l.Add(x); } return l; }
        double? Maybe(int i) => S(i) == "" ? null : D(i, -100, 100);
        var me = Player(player); const decimal rich = 1_000_000_000_000m;
        if (!Teamwork && (f[0] is "JoinPot" or "LeavePot" or "Signal" or "NewCode" or "Said" or "TalkOut" or "WalkedOff")) return no; // without friends in the story there is none of it
        try
        {
            switch (f[0])
            {
                case "Go": return Go(player, E<Place>(1));
                case "ToBoot": return ToBoot(player, M(1, rich));
                case "FromBoot": return FromBoot(player, M(1, rich));
                case "Sit": Sit(player, S(1), E<Game>(2), Maybe(3)); return Reply.Yes();
                case "Stand": Stand(player); return Reply.Yes();
                case "Round":
                {
                    if (me.Place != Place.Floor) return no;
                    decimal stake = M(3, best * 40), back = M(4, best * 40_000), open = M(5, best * 40);
                    Odds? odds = S(7) == "" ? null : new Odds(D(7, -1, 1), D(8, .0001, 1000), D(9, .01, 100_000));
                    decimal had = me.Pocket; Round(player, new RoundSeen { PlotId = S(1), Game = E<Game>(2), Stake = stake, Returned = back, OpeningBet = open, Count = Maybe(6), Odds = odds }); me.Pocket = had; /* the friend's own wallet has booked it already */ return Reply.Yes();
                }
                case "Deed": Do(player, E<Deed>(1), D(2, 0, 3)); return Reply.Yes();
                case "Bribe": return Bribe(player, I(1, int.MaxValue), M(2, rich));
                case "Buy": return Buy(player, S(1));
                case "Pack": return Pack(player, L(1));
                case "Dress": return Dress(player, L(1));
                case "AnswerInvite": return AnswerInvite(player, B(1));
                case "AnswerDrink": return AnswerDrink(player, B(1));
                case "DriveHome": return DriveHome(player);
                case "NextEvening": return me.Gone ? NextEvening() : no;
                case "OwnMoney": OwnMoney(player, Math.Min(M(1, rich), me.Pocket + me.Boot)); return Reply.Yes();
                case "QuestWay": return ChooseWay(player, S(1), I(2));
                case "QuestPay": return PayStory(player, S(1), M(2, rich));
                case "Met": Met(player, S(1)); return Reply.Yes();
                case "TryExit": return TryExit(player, S(1));
                case "TalkTo": return TalkTo(player, S(1));
                case "Answer": return me.Talk is null ? no : Answer(player, I(1));
                case "TakeBag": return TakeBag(player);
                case "StartStory": return StartStory();
                case "Way": return ChooseWay(player, I(1));
                case "Pay": return PayStory(player, M(1, rich));
                case "Favour": return AskForFavour(player, S(1) == "" ? null : S(1));
                case "Accuse": return Accuse(player, I(1));
                case "Hire": return Hire(player, S(1));
                case "LetGo": return LetGo(player, S(1));
                case "Hideout": return ImproveHideout(player);
                case "StartJob": return StartJob(player, S(1));
                case "DoJob": return DoJob(player, I(1));
                case "LeaveBehind": return LeaveBehind(player, S(1));
                case "BossSit": return SitAtBossTable(player);
                case "BossHand": return PlayBossHand(player, S(1));
                case "Ending": return Reply.No("How the story ends is decided by whoever invited you.");
                case "BuyShare": return BuyShare(player, S(1));
                case "JoinPot": return JoinPot(player, M(1, rich));
                case "LeavePot": return LeavePot(player);
                case "Signal": return Signal(player, E<Signal>(1), B(2));
                case "NewCode": return NewCode(player);
                case "Said": return Said(player, I(1, 3));
                case "TalkOut": return TalkOut(player, E<Excuse>(1));
                case "WalkedOff": return WalkedOff(player);
                default: return no;
            }
        }
        catch (Exception e) when (e is FormatException or OverflowException or ArgumentException or InvalidOperationException or KeyNotFoundException or IndexOutOfRangeException) { return no; }
    }
}
