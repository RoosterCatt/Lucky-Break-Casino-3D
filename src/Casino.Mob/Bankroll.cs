using System.Numerics;

namespace Casino.Mob;

/// <summary>Somebody who has money in the pot.</summary>
public sealed class PotMember
{
    public int Player { get; internal set; }
    public string Name { get; internal set; } = "";
    /// <summary>Everything this one has put in, for the page at the end.</summary>
    public decimal PutIn { get; internal set; }
    /// <summary>Whole number. The part of the pot is Shares / all shares.</summary>
    public decimal Shares { get; internal set; }
}

/// <summary>Part of an open bet that belongs to somebody who has left the team.</summary>
public sealed class PotClaim
{
    public int Player { get; internal set; }
    public decimal Stake { get; internal set; }
}

/// <summary>Money of the pot that lies on a table.</summary>
public sealed class PotBet
{
    public int Player { get; internal set; }
    public string Table { get; internal set; } = "";
    public decimal Stake { get; internal set; }
    public List<PotClaim> Claims { get; internal set; } = [];
    internal decimal Claimed { get { decimal c = 0; foreach (var x in Claims) c += x.Stake; return c; } }
}

/// <summary>Money on its way to somebody's own wallet. It stays here until <see cref="TeamBankroll.Paid"/> says that it has arrived.</summary>
public sealed class PotPayment
{
    public int Number { get; internal set; }
    public int Player { get; internal set; }
    public decimal Amount { get; internal set; }
    public string Text { get; internal set; } = "";
}

internal sealed class PotState
{
    public int Version { get; set; } = 1;
    public bool On { get; set; }
    public decimal Cash { get; set; }
    /// <summary>All that ever came in, and all that the tables gave (+) or took (-): for <see cref="TeamBankroll.Balanced"/>.</summary>
    public decimal In { get; set; }
    public decimal Won { get; set; }
    public decimal Out { get; set; }
    public int LastPayment { get; set; }
    public List<PotMember> Members { get; set; } = [];
    public List<PotBet> Bets { get; set; } = [];
    public List<PotPayment> Payments { get; set; } = [];
}

/// <summary>One line of the page "Shared money".</summary>
public sealed record PotLine(int Player, string Name, decimal PutIn, decimal Percent, decimal Worth);
public sealed record PotView(bool On, decimal Free, decimal OnTables, List<PotLine> Lines, string Text);

/// <summary>
/// The shared money of a team. Only the host has one, and books one thing after the other; so the same money is never bet twice.
/// Whole cents only. Rule for what a division leaves over: everybody gets the lower cent. What is left stays in the pot; if nobody is in it
/// any more, it goes out one cent each, in the order in which people joined. In a quiet house (no GuestGame) the app keeps one of its own.
/// </summary>
public sealed class TeamBankroll
{
    private const decimal New1 = 10_000; // shares for one cent in an empty pot
    public const decimal Most = 1_000_000_000_000m;
    private readonly PotState _s;
    internal TeamBankroll(PotState s) => _s = s;
    public static TeamBankroll New() => new(new PotState());
    public static TeamBankroll Load(string json) => new(SaveText.Read<PotState>(json));
    public string Save() => SaveText.Write(_s);

    public bool On => _s.On;
    /// <summary>What can be bet now.</summary>
    public decimal Free => _s.Cash;
    public decimal OnTables { get { decimal m = 0; foreach (var b in _s.Bets) m += b.Stake; return m; } }
    public IReadOnlyList<PotMember> Members => _s.Members;
    public IReadOnlyList<PotBet> Bets => _s.Bets;
    public IReadOnlyList<PotPayment> Payments => _s.Payments;
    public bool Has(int player) => _s.Members.Exists(m => m.Player == player);
    /// <summary>What belongs to the members: free money and their part of the open bets, at what was put down.</summary>
    public decimal Worth { get { decimal m = _s.Cash; foreach (var b in _s.Bets) m += b.Stake - b.Claimed; return m; } }
    private decimal AllShares { get { decimal n = 0; foreach (var m in _s.Members) n += m.Shares; return n; } }
    /// <summary>Nothing made, nothing lost. False would be a mistake of ours.</summary>
    public bool Balanced { get { decimal wait = 0; foreach (var p in _s.Payments) wait += p.Amount; return _s.In + _s.Won == _s.Cash + OnTables + wait + _s.Out && _s.Cash >= 0; } }

    private static bool Whole(decimal amount) => amount == decimal.Truncate(amount * 100) / 100;
    /// <summary>amount * part / all, rounded down to a cent.</summary>
    private static decimal Part(decimal amount, decimal part, decimal all) => all <= 0 ? 0 : (decimal)(Int(amount) * Int(part) / Int(all)) / 100;
    private static BigInteger Int(decimal x) => (BigInteger)(x * 100);

    /// <summary>The host's switch. <paramref name="betsOpen"/>: is money of anybody on any table, also from an own wallet?</summary>
    public Reply Switch(bool on, bool betsOpen)
    {
        if (on == _s.On) return Reply.Yes();
        if (betsOpen || _s.Bets.Count > 0) return Reply.No("Not while a bet is open. Finish the round first.");
        if (!on) ShareOut();
        _s.On = on;
        return Reply.Yes(on ? "One pot for everybody. Put in what you like." : "Everybody plays with their own money again.");
    }

    /// <summary>Puts money in, the first time or again. The first time it may be nothing: whoever has no money can play with the pot too, but owns no part of it. The caller has taken it out of the own wallet. Shares are bought at what the pot is worth now.</summary>
    public Reply Join(int player, string name, decimal amount)
    {
        if (!_s.On) return Reply.No("There is no shared pot tonight.");
        if (amount == 0 && !Has(player)) { _s.Members.Add(new PotMember { Player = player, Name = name }); Orphans(); return Reply.Yes("You play with the shared money. None of it is yours."); }
        if (amount <= 0 || !Whole(amount) || amount > Most || Worth + amount > Most) return Reply.No("That is not a sum of money.");
        decimal worth = Worth, all = AllShares;
        if (worth <= 0) { foreach (var x in _s.Members) x.Shares = 0; all = 0; }
        var m = _s.Members.Find(x => x.Player == player);
        if (m is null) _s.Members.Add(m = new PotMember { Player = player, Name = name });
        m.Shares += all <= 0 ? amount * 100 * New1 : (decimal)(Int(amount) * (BigInteger)all / Int(worth));
        m.PutIn += amount; _s.Cash += amount; _s.In += amount;
        // Many pots that were nearly empty make huge numbers: shorten them, everybody alike.
        if (AllShares > 1e22m) foreach (var x in _s.Members) x.Shares = decimal.Truncate(x.Shares / 10_000);
        return Reply.Yes($"{Tools.Money(amount)} in the pot. {Percent(m):0.#} percent of it is yours.");
    }

    /// <summary>Everybody who owned a part is gone and money is still there: it stays with those who are left, everybody alike.</summary>
    private void Orphans() { if (_s.Members.Count == 0 || AllShares > 0 || Worth <= 0) return; foreach (var m in _s.Members) m.Shares = Worth * 100 * New1; }
    private decimal Percent(PotMember m) => AllShares <= 0 ? 0 : Math.Round(m.Shares * 100 / AllShares, 1);

    /// <summary>Money goes on a table (more than 0) or comes back before the round begins (less than 0). False: not a member, or not enough; nothing has changed.</summary>
    public bool Hold(int player, string table, decimal change)
    {
        if (!Whole(change)) return false;
        var b = _s.Bets.Find(x => x.Player == player && x.Table == table);
        if (change < 0) { if (b is null || b.Stake < -change) return false; Finish(b, -change, -change); return true; }
        if (!_s.On || !Has(player) || change > _s.Cash) return false;
        if (change == 0) return true;
        if (b is null) _s.Bets.Add(b = new PotBet { Player = player, Table = table });
        b.Stake += change; _s.Cash -= change;
        return true;
    }

    /// <summary>A bet, or a part of it, is settled. Also for somebody who has left meanwhile. Returns what was booked: a part of a cent stays with the house.</summary>
    public decimal Book(int player, string table, decimal staked, decimal returned)
    {
        var b = _s.Bets.Find(x => x.Player == player && x.Table == table);
        if (b is null || staked <= 0 || !Whole(staked) || staked > b.Stake || returned < 0) throw new InvalidOperationException("This bet is not open");
        return Finish(b, staked, Math.Truncate(returned * 100) / 100);
    }

    private decimal Finish(PotBet b, decimal staked, decimal returned)
    {
        decimal rest = returned, total = b.Stake;
        var owed = new List<(int Player, decimal Amount)>();
        var parts = new List<decimal>(); decimal over = b.Claimed - (total - staked);
        foreach (var c in b.Claims) { decimal part = staked == total ? c.Stake : Part(c.Stake, staked, total); parts.Add(part); over -= part; }
        // Rounded down, the claims could be more than what still lies there: one cent more each, in order.
        for (int i = 0; over > 0; i = (i + 1) % parts.Count) if (b.Claims[i].Stake > parts[i]) { parts[i] += 0.01m; over -= 0.01m; }
        for (int i = 0; i < parts.Count; i++) { decimal money = Part(returned, parts[i], staked); b.Claims[i].Stake -= parts[i]; rest -= money; owed.Add((b.Claims[i].Player, money)); }
        // Nobody is in the pot any more: the last cents go to those who have left, one each.
        if (_s.Members.Count == 0) for (int i = 0; rest > 0 && i < owed.Count; i = (i + 1) % owed.Count) { decimal cent = Math.Min(rest, 0.01m); owed[i] = (owed[i].Player, owed[i].Amount + cent); rest -= cent; }
        b.Stake -= staked; _s.Cash += rest; _s.Won += returned - staked;
        if (b.Stake == 0) _s.Bets.Remove(b);
        foreach (var (player, amount) in owed) Send(player, amount, "Your part of a bet that was still open.");
        Orphans();
        return returned;
    }

    // ---- What a member carries: chips of the pot in the own hand. Games are played with these, so nobody ever bets the same money twice.

    public const string Hand = "hand";
    private PotBet? InHand(int player) => _s.Bets.Find(x => x.Player == player && x.Table == Hand);
    /// <summary>Chips of the pot that this player carries. Whoever is caught loses these: Book(player, Hand, HandOf(player), 0).</summary>
    public decimal HandOf(int player) => InHand(player)?.Stake ?? 0;
    /// <summary>What belongs to this member now: the part of everything, wherever it is.</summary>
    public decimal PartOf(int player) => _s.Members.Find(m => m.Player == player) is { } x ? Part(Worth, x.Shares, AllShares) : 0;
    /// <summary>What <see cref="Leave"/> pays at once.</summary>
    internal decimal CashOf(int player) => _s.Members.Find(m => m.Player == player) is { } x ? Part(_s.Cash, x.Shares, AllShares) : 0;
    /// <summary>A round was played with the chips in the hand. Won chips stay in the hand; who has left the pot and still has a part of these chips wins and loses with them.</summary>
    public void Play(int player, decimal staked, decimal returned)
    {
        var b = InHand(player); decimal net = returned - staked;
        if (b is null || staked < 0 || returned < 0 || staked > b.Stake || !Whole(net)) throw new InvalidOperationException("These chips are not in this hand");
        if (net < 0) { Finish(b, -net, 0); return; }
        foreach (var c in b.Claims) c.Stake += Part(net, c.Stake, b.Stake);
        b.Stake += net; _s.Won += net; Orphans();
    }

    /// <summary>Part of the chips in this hand that belongs to people who have left the pot. It has to stay here for them.</summary>
    internal decimal Claimed(int player) { decimal d = 0; if (InHand(player) is { } b) foreach (var c in b.Claims) d += c.Stake; return d; }
    /// <summary>
    /// How much more than the own hand each member can be given at once, by number (less than 0: that much in the hand belongs to the others). This is what a
    /// friend takes home when the connection breaks for good. All together never more than the free money without <paramref name="reserve"/>.
    /// </summary>
    public Dictionary<int, decimal> AtOnce(decimal reserve = 0)
    {
        var d = new Dictionary<int, decimal>(); decimal sum = 0, free = Math.Max(0, _s.Cash - reserve);
        foreach (var m in _s.Members) { decimal t = PartOf(m.Player) - HandOf(m.Player) + Claimed(m.Player); d[m.Player] = t; if (t > 0) sum += t; }
        if (sum > free) foreach (var m in _s.Members) if (d[m.Player] > 0) d[m.Player] = Part(free, d[m.Player], sum);
        foreach (var m in _s.Members) d[m.Player] -= Claimed(m.Player);
        return d;
    }

    /// <summary>
    /// Somebody is gone and cannot be asked: goes home with the own hand, without the last chips that never arrived there (<paramref name="back"/>), and with what was promised (see <see cref="AtOnce"/>). Returns what was promised and is not there any more, normally 0.
    /// </summary>
    public decimal Gone(int player, decimal promised, decimal back = 0)
    {
        back = Math.Min(back, HandOf(player)); decimal hand = HandOf(player) - back, lost = 0; promised = Math.Max(promised, -hand); /* more was lost than the own part: goes home with nothing */
        _s.Cash += back - promised; if (_s.Cash < 0) { lost = -_s.Cash; _s.Cash = 0; }
        // Who left before and still has a part of this hand is paid from the free money, never more than there is: the hand is gone.
        if (InHand(player) is { } b) { foreach (var c in b.Claims) { decimal a = Math.Min(c.Stake, _s.Cash); _s.Cash -= a; Send(c.Player, a, "Your part of the pot."); } _s.Bets.Remove(b); }
        _s.Out += hand + promised - lost; _s.Members.RemoveAll(m => m.Player == player); Orphans();
        return lost;
    }

    /// <summary>Money that could not be brought to anybody goes back into the pot.</summary>
    public void Found(decimal amount) { _s.Cash += amount; _s.In += amount; Orphans(); }
    /// <summary>Free money of a pot that has no members any more: whoever has the house keeps it.</summary>
    public decimal Rest() { if (_s.Members.Count > 0) return 0; decimal m = _s.Cash; _s.Cash = 0; _s.Out += m; return m; }

    /// <summary>A second book with the same numbers, to see what would become of everybody. Fast: the app asks before every save.</summary>
    internal TeamBankroll Copy()
    {
        var c = new PotState { On = _s.On, Cash = _s.Cash, In = _s.In, Won = _s.Won, Out = _s.Out, LastPayment = _s.LastPayment };
        foreach (var m in _s.Members) c.Members.Add(new PotMember { Player = m.Player, Name = m.Name, PutIn = m.PutIn, Shares = m.Shares });
        foreach (var b in _s.Bets) { var n = new PotBet { Player = b.Player, Table = b.Table, Stake = b.Stake }; foreach (var x in b.Claims) n.Claims.Add(new PotClaim { Player = x.Player, Stake = x.Stake }); c.Bets.Add(n); }
        foreach (var x in _s.Payments) c.Payments.Add(new PotPayment { Number = x.Number, Player = x.Player, Amount = x.Amount, Text = x.Text });
        return new(c);
    }

    private void Send(int player, decimal amount, string text)
    {
        if (amount > 0) _s.Payments.Add(new PotPayment { Number = ++_s.LastPayment, Player = player, Amount = amount, Text = text });
    }

    /// <summary>Somebody leaves or drops out: gets the part of the free money now, and of every open bet when it is settled.</summary>
    public Reply Leave(int player)
    {
        var m = _s.Members.Find(x => x.Player == player);
        if (m is null) return Reply.No("You have no money in the pot.");
        if (_s.Members.Count == 1) { decimal was = _s.Cash; ShareOut(); return Reply.Yes($"{Tools.Money(was)} from the pot. It was all yours."); }
        decimal all = AllShares, cash = Part(_s.Cash, m.Shares, all);
        foreach (var b in _s.Bets) Claim(b, player, Part(b.Stake - b.Claimed, m.Shares, all));
        _s.Cash -= cash; _s.Members.Remove(m); Orphans();
        Send(player, cash, "Your part of the pot.");
        return Reply.Yes($"{Tools.Money(cash)}: your part of the pot.{(_s.Bets.Count > 0 ? " The open bets follow." : "")}");
    }

    private static void Claim(PotBet b, int player, decimal stake)
    {
        if (stake <= 0) return;
        if (b.Claims.Find(c => c.Player == player) is { } c) c.Stake += stake; else b.Claims.Add(new PotClaim { Player = player, Stake = stake });
    }

    /// <summary>The end of the evening: everybody gets their part. Money on tables follows when it is settled. The pot is empty after it.</summary>
    public void ShareOut()
    {
        if (_s.Members.Count == 0) return;
        decimal all = AllShares, cash = _s.Cash;
        List<decimal> Split(decimal amount)
        {
            var l = new List<decimal>(); decimal left = amount;
            // Shares of nothing: the pot was lost before anybody added to it. Then amount is 0 as well.
            foreach (var m in _s.Members) { decimal x = Part(amount, m.Shares, all); l.Add(x); left -= x; }
            for (int i = 0; left > 0; i = (i + 1) % l.Count) if (_s.Members[i].Shares > 0 || all <= 0) { l[i] += 0.01m; left -= 0.01m; }
            return l;
        }
        foreach (var b in _s.Bets) { var part = Split(b.Stake - b.Claimed); for (int i = 0; i < part.Count; i++) Claim(b, _s.Members[i].Player, part[i]); }
        var money = Split(cash);
        for (int i = 0; i < money.Count; i++) Send(_s.Members[i].Player, money[i], $"The pot is shared out. You had put in {Tools.Money(_s.Members[i].PutIn)}.");
        _s.Cash = 0; _s.Members.Clear();
    }

    /// <summary>The own wallet has it. Every number only once.</summary>
    public bool Paid(int number)
    {
        var p = _s.Payments.Find(x => x.Number == number);
        if (p is null) return false;
        _s.Payments.Remove(p); _s.Out += p.Amount;
        return true;
    }

    public PotView View()
    {
        var lines = new List<PotLine>(); decimal all = AllShares, worth = Worth;
        foreach (var m in _s.Members) lines.Add(new(m.Player, m.Name, m.PutIn, Percent(m), Part(worth, m.Shares, all)));
        return new(_s.On, Free, OnTables, lines, !_s.On ? "Everybody plays with their own money." : lines.Count == 0 ? "The pot is empty. It looks like a hat." : $"{Tools.Money(Free)} in the pot, {Tools.Money(OnTables)} on the tables.");
    }
}
