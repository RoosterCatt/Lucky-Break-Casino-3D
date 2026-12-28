using System.Globalization;
using System.Text;

namespace Casino.Mob;

/// <summary>What the page "Shared money" shows to a player; it comes from the host.</summary>
public sealed class PotPage
{
    public bool On { get; internal set; }
    /// <summary>The host has switched it off and waits for the chips that are still out.</summary>
    public bool Closing { get; internal set; }
    public decimal Free { get; internal set; }
    /// <summary>In the hands of the members.</summary>
    public decimal Carried { get; internal set; }
    public decimal Worth => Free + Carried;
    public List<PotRow> Rows { get; } = [];
    public PotRow? Of(int player) => Rows.Find(r => r.Player == player);
}
public sealed record PotRow(int Player, string Name, decimal PutIn, decimal Percent, decimal Part, decimal Carries, bool Away);

/// <summary>Both sides write numbers and texts the same way: fields between ';' and '|'.</summary>
internal static class PotText
{
    internal static readonly CultureInfo Plain = CultureInfo.InvariantCulture;
    internal static string N(decimal d) => d.ToString(Plain);
    internal static decimal D(string s) => decimal.Parse(s, NumberStyles.Number | NumberStyles.AllowLeadingSign, Plain);
    internal static int I(string s) => int.Parse(s, NumberStyles.AllowLeadingSign, Plain);
    internal static string Clean(string s) { var b = new StringBuilder(); foreach (char c in s) if (c != ';' && c != '|' && c != ':' && c >= ' ') b.Append(c); return b.Length > 24 ? b.ToString(0, 24) : b.ToString(); }
    internal static decimal Cents(decimal d) => Math.Floor(d * 100) / 100;
    internal static string New() => Guid.NewGuid().ToString("N").Substring(0, 10);
}

/// <summary>
/// The player's side of the shared money. A player carries chips of the pot in the hand and plays with these; the own wallet is not touched. Everything that makes
/// the hand smaller begins here, everything that makes it bigger comes from the host; so the same money cannot be bet twice, and nobody waits for the host in a round.
/// What is done gets a number and is sent until the host has it. When the connection is gone for good, <see cref="Home"/> is what this player owns.
/// </summary>
public sealed class PotHand(int me, Action<decimal> pay)
{
    private sealed class Op { public int N; public char K; public decimal A; public string T = ""; }
    private readonly string _id = PotText.New(); private readonly List<Op> _ops = []; private int _next, _heard, _seizeSeen, _seizeDone; private decimal _g, _w, _take; private bool _news = true, _wanted; private double _quiet, _again;
    /// <summary>Plays from the pot.</summary>
    public bool In { get; private set; }
    /// <summary>On the way out: the rest comes when the others have put their chips back.</summary>
    public bool Leaving { get; private set; }
    /// <summary>The chips of the pot that this player carries.</summary>
    public decimal Hand { get; private set; }
    /// <summary>Taken by guards so far.</summary>
    public decimal Lost { get; private set; }
    /// <summary>How much to carry: 0 = a little, 1 = my part, 2 = half of the pot, 3 = all of it.</summary>
    public int Level { get; private set; } = 1;
    /// <summary>The host wants the chips back for a moment, because somebody is leaving.</summary>
    public bool Recalled { get; private set; }
    public PotPage Page { get; private set; } = new();
    /// <summary>What happened, for the screen; each only once.</summary>
    public Queue<string> Words { get; } = new();
    public bool Settled => _ops.Count == 0;
    private decimal _lying, _own; private bool _saysIn;

    public void Carry(int level) { Level = Math.Max(0, Math.Min(3, level)); _again = 0; }
    /// <summary>The caller takes the money out of the own wallet right after this. Nothing is allowed too, the first time: whoever has no money plays with what the others leave free.</summary>
    public bool Join(string name, decimal amount)
    {
        amount = PotText.Cents(amount); if (!Page.On || Page.Closing || Leaving || amount < 0 || amount == 0 && In || amount > TeamBankroll.Most) return false;
        if (amount == 0) Level = 2; /* the own part would be nothing */ Add('J', amount, PotText.Clean(name)); In = true; return true;
    }
    /// <summary>A round with the chips in the hand. Parts of a cent stay with the house. False: more was lost than was in the hand, a mistake of ours.</summary>
    public bool Round(decimal staked, decimal returned)
    {
        decimal net = PotText.Cents(returned - staked); bool ok = Hand + net >= 0; if (!ok) net = -Hand; if (net == 0) return ok; Hand += net; Add('R', net); return ok;
    }
    /// <summary>Only while no chips of this player lie anywhere.</summary>
    public void Leave() { if (!In || Leaving) return; Give(Hand); Add('L', 0); Leaving = true; }
    private void Give(decimal amount) { if (amount <= 0) return; Hand -= amount; Add('G', amount); }
    private void Add(char k, decimal a, string t = "") { _ops.Add(new Op { N = ++_next, K = k, A = a, T = t }); _news = true; }

    /// <summary>Now and then: chips come and go. <paramref name="free"/>: no chips of this player lie on a table, nobody is after this player, no talk.
    /// <paramref name="lost"/>: a guard has this player, the chips can be taken away.</summary>
    public void Step(double dt, bool free, bool lost)
    {
        _again -= dt; if (!In) return;
        if (_seizeSeen > _seizeDone && lost) { decimal was = Hand; Hand = 0; Lost += was; _seizeDone = _seizeSeen; Add('S', _seizeSeen, PotText.N(was)); if (was > 0) Words.Enqueue($"They took the {Tools.Money(was)} of the team that you carried. The rest of the pot is safe."); return; }
        if (!free || _seizeSeen > _seizeDone) return;
        if (Recalled || Leaving) { Give(Hand); return; }
        if (_wanted || _again > 0 || _ops.Exists(o => o.K == 'T' || o.K == 'J') || Page.Of(me) is not { } row) return;
        decimal want = Math.Floor(Level switch { 0 => row.Part / 10, 1 => row.Part, 2 => Math.Max(row.Part, Page.Worth / 2), _ => Page.Worth }), can = Math.Min(want, Hand + Page.Free);
        if (can - Hand >= 1 && Hand < can * 0.8m) { Add('T', can - Hand); _again = 1; } else if (Hand > want * 1.25m && Hand - want >= 1) Give(Hand - want);
    }

    /// <summary>For the check of the sums: what the host does not know yet. <paramref name="desk"/> is the host's side.</summary>
    public decimal OnTheWay(PotDesk desk) { var (done, w) = desk.Known(me); decimal d = w - _w; foreach (var o in _ops) if (o.N > done) d += o.K is 'J' or 'R' ? o.A : o.K == 'S' ? -PotText.D(o.T) : 0; return d; }

    /// <summary>For tests: this player has heard news of the host, and the host does not know that yet. Nothing else can make the two sides disagree.</summary>
    internal bool Unclear(PotDesk desk) => desk.HeardBy(me) != _heard;
    /// <summary>For tests: chips of the others were lost after the line broke for good, and the host never hears of it. The others keep that money.</summary>
    internal bool Untold { get { decimal d = Hand + _take; foreach (var o in _ops) if (o.K is 'J' or 'G') d += o.A; return d < 0; } }

    /// <summary>What belongs to this player if nothing more is heard from the host: goes to the own wallet, and into every save until then.</summary>
    public decimal Home { get { decimal d = Hand + _take; foreach (var o in _ops) if (o.K is 'J' or 'G') d += o.A; return Math.Max(0, d); } }

    /// <summary>The next message for the host, null = nothing new. <paramref name="lying"/>: money of this player on tables, whoever owns it. <paramref name="wallet"/>: the own money.</summary>
    public string? Out(double dt, decimal lying, decimal wallet)
    {
        _quiet += dt; if (lying != _lying || wallet != _own || In != _saysIn) { _lying = lying; _own = wallet; _saysIn = In; _news = true; }
        if (!_news && (_ops.Count == 0 || _quiet < 1)) return null; _news = false; _quiet = 0;
        var b = new StringBuilder($"{_id};{_heard};{(In ? 1 : 0)};{PotText.N(lying)};{PotText.N(wallet)}"); foreach (var o in _ops) { if (b.Length > 800) break; /* the rest when these have arrived */ b.Append($";{o.N}|{o.K}|{PotText.N(o.A)}|{o.T}"); } return b.ToString();
    }
    /// <summary>After a lost connection everything that the host does not have yet is said again.</summary>
    public void Again() => _news = true;

    public void Hear(string text)
    {
        var f = text.Split(';'); int n = PotText.I(f[0]); _news = true; if (n <= _heard) return;
        int have = PotText.I(f[1]); decimal g = PotText.D(f[2]), w = PotText.D(f[3]); string flags = f[5]; bool was = In; int seize = PotText.I(f[6]);
        var p = new PotPage { On = flags[0] == '1', Closing = flags[1] == '1', Free = PotText.D(f[7]) }; decimal carried = 0; for (int i = 8; i < f.Length; i++) { var x = f[i].Split('|'); p.Rows.Add(new(PotText.I(x[0]), x[1], PotText.D(x[2]), PotText.D(x[3]), PotText.D(x[4]), PotText.D(x[5]), x[6] == "1")); carried += PotText.D(x[5]); } p.Carried = carried;
        _heard = n; _ops.RemoveAll(o => o.N <= have); Hand += g - _g; _g = g; _take = PotText.D(f[4]); Recalled = flags[2] == '1'; _wanted = flags[3] == '1'; if (_seizeSeen < seize) _seizeSeen = seize; Page = p;
        decimal money = w - _w; _w = w; if (In && _ops.Count == 0 && Hand == 0 && p.Of(me) is null) { In = Leaving = false; Level = 1; _take = 0; }
        if (money > 0) { pay(money); Words.Enqueue($"{Tools.Money(money)} from the pot. It is in your own wallet."); }
    }
}

/// <summary>The host's side: the pot itself, and for every player what was said and what has arrived. Only this one gives chips out, one request after the other.</summary>
public sealed class PotDesk
{
    private sealed class Sent { public int N, Done; public decimal G, W, T; }
    private sealed class Rec
    {
        public string Id = "", Last = ""; public int Done, Heard, N, Seize, SeizeDone, HasDone; public decimal G, W, T, HasG, HasW, HasT, Want, Lying, Own; public double WantFor, LeavingFor, Quiet; public bool Leaving, Local, Away, In, Ready;
        public readonly List<Sent> Out = []; public readonly List<(int N, decimal A)> Got = [];
        /// <summary>Money that this player gave (put in, or chips put back) and that has arrived here, but the player has only heard of what came until <paramref name="done"/>: goes home with the player if the line breaks now.</summary>
        public decimal Open(int done) { decimal d = 0; foreach (var g in Got) if (g.N > done) d += g.A; return d; }
        /// <summary>The most that this player may take home if the line breaks now.</summary>
        public decimal Promised { get { decimal m = Math.Max(0, HasT + Open(HasDone)); foreach (var s in Out) m = Math.Max(m, s.T + Open(s.Done)); return m; } }
    }
    private readonly Dictionary<int, Rec> _rec = []; private bool _closing;
    public TeamBankroll Pot { get; } = TeamBankroll.New();
    public bool On => Pot.On; public bool Closing => _closing;
    internal int HeardBy(int player) => _rec.TryGetValue(player, out var r) ? r.Heard : 0;
    internal (int Done, decimal Paid) Known(int player) => _rec.TryGetValue(player, out var r) ? (r.Done, r.W) : (0, 0);
    /// <summary>For tests: more was lost than the own part, as far as it is known here. If that player wins some back after the line broke for good, nobody hears of it.</summary>
    internal bool Short(int player) => _rec.TryGetValue(player, out var r) && Pot.Has(player) && Pot.HandOf(player) - Math.Min(r.G - r.HasG, Pot.HandOf(player)) + r.HasT + r.Open(r.HasDone) < 0;
    /// <summary>For tests and the log: things that must never happen.</summary>
    public int Wrong { get; private set; } public string WhatWrong { get; private set; } = ""; private void Bad(string what) { Wrong++; WhatWrong = what; }
    /// <summary>Changes with everything that is worth a save.</summary>
    public int Changes { get; private set; }

    public void Player(int player, bool local) { if (!_rec.TryGetValue(player, out var r)) _rec[player] = r = new Rec(); r.Local = local; }
    public void Away(int player, bool away) { if (_rec.TryGetValue(player, out var r)) r.Away = away; }
    /// <summary>The own money of a player who plays from the pot, null = this one does not.</summary>
    public decimal? OwnMoney(int player) => _rec.TryGetValue(player, out var r) && r.In ? r.Own : null;
    /// <summary>Everybody who is here has heard the last news.</summary>
    public bool Quiet { get { foreach (var r in _rec.Values) if (!r.Local && !r.Away && r.Out.Count > 0) return false; return true; } }
    public bool AnyBets { get { foreach (var r in _rec.Values) if (r.Lying > 0) return true; return false; } }

    /// <summary>The host's switch. Off: the chips come back first, then everybody is paid.</summary>
    public Reply Switch(bool on, bool betsOpen)
    {
        if (_closing || on == On) return Reply.Yes(); if (betsOpen || AnyBets) return Reply.No("Not while a bet is open. Finish the round first.");
        if (on) return Pot.Switch(true, false); _closing = true; Changes++; return Reply.Yes("The pot is being shared out.");
    }
    /// <summary>This player was caught: the chips in the hand are lost.</summary>
    public void Caught(int player) { if (_rec.TryGetValue(player, out var r) && Pot.Has(player)) { r.Seize++; r.Want = 0; } }

    private void Pay(Rec r, decimal amount) { r.W += amount; Changes++; }
    private void Payments() { for (int i = Pot.Payments.Count - 1; i >= 0; i--) { var p = Pot.Payments[i]; Pot.Paid(p.Number); if (_rec.TryGetValue(p.Player, out var r)) Pay(r, p.Amount); else Pot.Found(p.Amount); } }

    /// <summary>A message of a player.</summary>
    public void Hear(int player, string text)
    {
        if (!_rec.TryGetValue(player, out var r)) return; var f = text.Split(';'); if (f[0] != r.Id) { if (r.Id != "") { Gone(player); _rec[player] = r = new Rec { Local = r.Local }; } r.Id = f[0]; }
        int heard = PotText.I(f[1]); r.Heard = Math.Max(r.Heard, heard); if (r.Out.FindLast(s => s.N <= heard) is { } last) { r.HasG = last.G; r.HasW = last.W; r.HasT = last.T; r.HasDone = last.Done; r.Out.RemoveAll(s => s.N <= heard); r.Got.RemoveAll(g => g.N <= r.HasDone); }
        r.In = f[2] == "1"; r.Lying = PotText.D(f[3]); r.Own = PotText.D(f[4]);
        for (int i = 5; i < f.Length; i++)
        {
            var x = f[i].Split('|'); int n = PotText.I(x[0]); if (n != r.Done + 1) continue; r.Done = n; decimal a = PotText.D(x[2]); Changes++; if (x[1] is "J" or "G") r.Got.Add((n, a));
            switch (x[1])
            {
                case "J": if (_closing || a < 0 || !Pot.Join(player, x[3], a).Ok) Pay(r, a); break;
                case "T": if (a > 0 && !r.Leaving && r.Seize == r.SeizeDone) { r.Want = a; r.WantFor = 0; } break;
                case "G": if (!Pot.Hold(player, TeamBankroll.Hand, -a)) Bad($"{player} gives {a}, has {Pot.HandOf(player)}"); break;
                case "R": try { Pot.Play(player, Math.Max(0, -a), Math.Max(0, a)); } catch (InvalidOperationException) { Bad($"{player} played {a}, has {Pot.HandOf(player)}"); } break;
                case "S": r.SeizeDone = (int)a; decimal h = Pot.HandOf(player); if (h > 0) Pot.Book(player, TeamBankroll.Hand, h, 0); break;
                case "L": r.Leaving = true; r.LeavingFor = 0; r.Want = 0; break;
            }
        }
    }

    /// <summary>Somebody is gone for good. That one goes home with what was heard last.</summary>
    public void Gone(int player)
    {
        if (!_rec.TryGetValue(player, out var r)) return; _rec.Remove(player); Changes++; Payments(); decimal lost = Gone(Pot, player, r); if (lost > 0) Bad($"{player} was promised {lost} too much"); Payments();
    }
    private static decimal Gone(TeamBankroll pot, int player, Rec r)
    {
        decimal waits = r.W - r.HasW, goes = r.HasT + r.Open(r.HasDone); if (pot.Has(player)) { if (waits > 0) pot.Found(waits); return pot.Gone(player, goes, r.G - r.HasG); }
        // paid out, and the news did not arrive: that one takes home what was promised before
        waits -= Math.Max(0, goes); if (waits > 0) pot.Found(waits); return Math.Max(0, -waits);
    }
    /// <summary>What the host owns if everything ends now: everybody else goes home, the rest is the host's. For every save, and at the end.</summary>
    public decimal Rest(int host)
    {
        var pot = Pot.Copy(); decimal own = 0; foreach (var r in _rec) if (r.Key != host) { Gone(pot, r.Key, r.Value); } else { own += r.Value.W - r.Value.HasW; }
        if (pot.HandOf(host) is > 0 and var h) pot.Hold(host, TeamBankroll.Hand, -h); if (pot.Members.Count == 0 && own == 0 && pot.OnTables == 0) return pot.Rest();
        pot.ShareOut(); foreach (var p in pot.Payments) own += p.Amount; return own + pot.Rest();
    }

    /// <summary>Free money that has to stay because it is promised to the others.</summary>
    private decimal Kept(int but) { decimal d = 0; foreach (var o in _rec) if (o.Key != but && !o.Value.Local && Pot.Has(o.Key)) d += o.Value.Promised + Pot.Claimed(o.Key); return d; }
    /// <summary>The player was promised more than the part is worth now, because somebody has lost since then, and has not heard it: when the line stays broken, that one takes home what was promised. So nobody is paid before.</summary>
    private bool TooMuch(int player) => _rec.TryGetValue(player, out var r) && !r.Local && Pot.Has(player) && r.Promised > Pot.CashOf(player);
    private bool AnyTooMuch { get { foreach (int p in _rec.Keys) if (TooMuch(p)) return true; return false; } }
    /// <summary>Several times a second. Chips are given out, people leave, the pot is closed.</summary>
    public void Tick(double dt)
    {
        foreach (var r in _rec)
        {
            var x = r.Value; if (x.Want <= 0) continue; x.WantFor += dt; decimal can = Pot.Free - Kept(r.Key); if (can < x.Want && x.WantFor < 2 && !_closing) continue; can = Math.Min(can, x.Want); x.Want = 0; if (can > 0 && !_closing && Pot.Hold(r.Key, TeamBankroll.Hand, can)) { x.G += can; Changes++; }
        }
        foreach (var r in _rec)
        {
            var x = r.Value; if (!x.Leaving) continue; x.LeavingFor += dt; bool out_ = false; foreach (var b in Pot.Bets) if (_rec.TryGetValue(b.Player, out var o) && !o.Away) out_ = true; if (out_ && x.LeavingFor < 10 || Pot.Free - Pot.PartOf(r.Key) < Kept(r.Key) && Pot.Bets.Count > 0 || Pot.Free - Pot.CashOf(r.Key) < Kept(r.Key)) continue; if (x.Ready = TooMuch(r.Key)) continue;
            Pot.Leave(r.Key); Payments(); x.Leaving = false; Changes++;
        }
        if (_closing && Pot.Bets.Count == 0 && !AnyTooMuch) { Pot.Switch(false, false); _closing = false; Changes++; }
        Payments(); if (Pot.Members.Count == 0 && Pot.Bets.Count == 0 && Pot.Free > 0) foreach (var r in _rec.Values) if (r.Local) { Pay(r, Pot.Rest()); break; }
    }

    /// <summary>The next message for a player, null = nothing new.</summary>
    public string? Out(int player, double dt)
    {
        if (!_rec.TryGetValue(player, out var r)) return null; r.Quiet += dt; if (r.Away) return null; if (!r.Local && r.G == r.HasG && r.W == r.HasW && r.Quiet < 0.1) return null;
        decimal kept = 0; bool leaving = false; foreach (var o in _rec) { kept += o.Value.Want; if (o.Value.Away && Pot.Has(o.Key)) kept += o.Value.Promised; if (o.Value.Leaving) { leaving = true; if (o.Key != player) kept += Pot.CashOf(o.Key); } }
        r.T = Pot.Has(player) ? Math.Min(Pot.AtOnce(kept)[player], Math.Max(0, Pot.Free - Kept(player)) - Pot.Claimed(player)) : 0; /* never more than what is there if everybody goes at once */ var v = Pot.View();
        if (r.Ready) r.T = Math.Min(r.T, Pot.CashOf(player)); /* what is paid in a moment, see TooMuch */ var b = new StringBuilder($"{r.Done};{PotText.N(r.G)};{PotText.N(r.W)};{PotText.N(r.T)};{(On ? 1 : 0)}{(_closing ? 1 : 0)}{(_closing || leaving ? 1 : 0)}{(r.Want > 0 ? 1 : 0)};{r.Seize};{PotText.N(v.Free)}");
        foreach (var l in v.Lines) b.Append($";{l.Player}|{PotText.Clean(l.Name)}|{PotText.N(l.PutIn)}|{PotText.N(l.Percent)}|{PotText.N(l.Worth)}|{PotText.N(Pot.HandOf(l.Player))}|{(_rec.TryGetValue(l.Player, out var o) && o.Away ? 1 : 0)}");
        string s = b.ToString(); if (s != r.Last) { r.Last = s; r.N++; r.Out.Add(new Sent { N = r.N, Done = r.Done, G = r.G, W = r.W, T = r.T }); } else if (r.Out.Count == 0 || r.Quiet < 1) return null;
        r.Quiet = 0; if (r.Local) { r.HasG = r.G; r.HasW = r.W; r.HasT = r.T; r.HasDone = r.Done; r.Out.Clear(); r.Got.Clear(); } return $"{r.N};{s}";
    }
}
