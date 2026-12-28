using System.Collections;
using System.Reflection;
using Casino.Core.Blackjack;
using Casino.Core.Craps;
using Casino.Core.Pazaak;
using Casino.Core.Poker;
using Casino.Core.Roulette;
using Casino.Net;

namespace Casino.Net.Tests;

/// <summary>All shared tables, a player for each that tries everything, and a checker that looks into the bytes for hidden cards.</summary>
public static class Games
{
    public static readonly string[] Ids = { "roulette", "craps", "wheel", "baccarat", "keno", "bingo", "blackjack", "single", "ultimate", "holdem", "pazaak", "race" };
    public static SharedTable Make(string id) => id switch
    {
        "roulette" => new SharedRoulette(id), "craps" => new SharedCraps(id), "wheel" => new SharedMoneyWheel(id), "baccarat" => new SharedBaccarat(id), "keno" => new SharedKeno(id), "bingo" => new SharedBingo(id), "blackjack" => new SharedBlackjack(id, BlackjackRules.VegasClassic, 7),
        "single" => new SharedBlackjack(id, BlackjackRules.SingleDeck), "ultimate" => new SharedUltimate(id), "holdem" => new SharedHoldem(id), "pvp" => new SharedHoldem(id, bots: false), "pazaak" => new SharedPazaak(id), "race" => new SharedRace(id), _ => throw new ArgumentException(id)
    };
    public static List<SharedTable> AddAll(NetHost h) => Ids.Select(i => h.AddTable(Make(i))).ToList();

    /// <summary>One random but sensible thing this player could do now.</summary>
    public static void Play(NetClient c, string id, Random r)
    {
        var t = c.StateOf(id); if (t == null) { c.Watch(id); return; } var me = c.MySeat(t);
        if (me == null) { var free = t.Seats.Select((s, i) => (s, i)).Where(x => x.s.Player == 0).ToList(); if (free.Count > 0) c.Sit(id, free[r.Next(free.Count)].i); return; }
        bool open = t.Phase == TablePhase.Waiting || t.Phase == TablePhase.Betting; decimal has = c.Balance; decimal chip = Math.Max(1, Math.Min(has / 4, r.Next(1, 21))); if (r.Next(12) == 0) chip = has; chip = decimal.Truncate(chip * 100) / 100; if (r.Next(3) != 0) chip = Math.Floor(chip);
        if (t.Kind == TableKind.Holdem)
        {
            if (open) { if (!me.Ready) c.ReadyUp(id); return; } if (t.Choices.Count == 0) return; int a = t.Choices[r.Next(t.Choices.Count)]; if (a == SharedHoldem.Fold && r.Next(3) != 0) return;
            c.Act(id, a, 0, a == SharedHoldem.Raise ? r.Next(6) == 0 ? t.MaxRaise : Math.Min(t.MaxRaise, t.MinRaise + r.Next(0, 5)) : 0); return;
        }
        if (t.Kind == TableKind.Pazaak)
        {
            if (open) { if (r.Next(9) == 0) c.SideDeck(id, Enumerable.Range(0, PazaakLibrary.Catalog.Count).OrderBy(_ => r.Next()).Take(10)); else if (me.Bets.Count == 0) c.Bet(id, 0, 0, 5); else if (!me.Ready) c.ReadyUp(id); return; }
            if (t.Choices.Count == 0) return; int total = me.Row.Sum(x => x.Value); if (r.Next(4) == 0 && t.Choices.Contains(SharedPazaak.PlayCard)) c.Act(id, SharedPazaak.PlayCard, SharedPazaak.Card(r.Next(me.Numbers.Count), total < 17, r.Next(1, 3))); else c.Act(id, total >= 17 ? SharedPazaak.Stand : SharedPazaak.End); return;
        }
        if (!open) { if (t.Choices.Count > 0) c.Act(id, t.Choices[r.Next(t.Choices.Count)], t.Kind == TableKind.Ultimate ? t.Board.Count(x => x != Cards.Back) switch { 0 => r.Next(3, 5), 3 => 2, _ => 1 } : 0); return; }
        if (me.Ready) return; if (r.Next(4) == 0) { c.ReadyUp(id); return; } if (r.Next(25) == 0) { c.ClearBets(id); return; } if (has < 1) return;
        switch (t.Kind)
        {
            case TableKind.Roulette: { int k = r.Next(14), n = r.Next(38); int b = (BetKind)k switch { BetKind.StraightUp => n, BetKind.Split => Math.Max(1, Math.Min(33, n)) * 64 + Math.Max(1, Math.Min(33, n)) + 3, BetKind.Street => n % 12 * 3 + 1, BetKind.Corner => n % 11 * 3 + 1 + r.Next(2), BetKind.SixLine => n % 11 * 3 + 1, BetKind.Column or BetKind.Dozen => r.Next(1, 4), _ => 0 }; c.Bet(id, k, b, chip); break; }
            case TableKind.Craps: { int k = r.Next(21); if (k >= 4 && k <= 7) { var w = me.Bets.Where(x => x.A == k - 4).OrderBy(_ => r.Next()).FirstOrDefault(); if (w.Amount > 0) c.Bet(id, k, w.B, r.Next(4) == 0 ? 0 : w.Amount * r.Next(1, 4)); } else c.Bet(id, k, 0, r.Next(10) == 0 ? 0 : chip); break; }
            case TableKind.MoneyWheel: c.Bet(id, r.Next(7), 0, chip); break;
            case TableKind.Baccarat: c.Bet(id, r.Next(3), 0, chip); break;
            case TableKind.Race: { int k = r.Next(2); c.Bet(id, k, r.Next(k == 0 ? 6 : 15), chip); break; }
            case TableKind.Keno: c.Bet(id, 0, 0, chip, Enumerable.Range(1, 80).OrderBy(_ => r.Next()).Take(r.Next(1, 11)).ToList()); break;
            case TableKind.Bingo: if (r.Next(5) == 0) c.Act(id, 1); else c.Bet(id, 0, 0, chip); break;
            case TableKind.Blackjack: c.Bet(id, 0, 0, Math.Min(chip, 100)); break;
            case TableKind.Ultimate: c.Bet(id, 0, r.Next(2), Math.Min(Math.Floor(has / 7), Math.Min(chip, 50))); break;
        }
    }

    // ---- hidden cards: change what a viewer must not know; the bytes sent to that viewer must stay exactly the same
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static object? Get(object o, string f) => o.GetType().GetField(f, Any)!.GetValue(o);
    public static byte[] Bytes(SharedTable t, int viewer) { var p = new Pack().Write(); t.State(viewer).Io(p); return p.ToArray(); }
    /// <summary>Returns how many hidden things were changed, and fails if one of them shows in the bytes.</summary>
    public static int Peek(SharedTable t, int viewer)
    {
        var undo = new List<Action>(); var before = Bytes(t, viewer); int seat = t.Of(viewer)?.No ?? -1; Card Other(Card c) => new((Rank)(((int)c.Rank - 2 + 5) % 13 + 2), (Suit)(((int)c.Suit + 1) % 4));
        void List(IList l, int i, object to) { var was = l[i]; l[i] = to; undo.Add(() => l[i] = was); }
        switch (t)
        {
            case SharedBlackjack: { var g = (BlackjackGame?)Get(t, "_game"); if (g == null || !g.HoleCardHidden || g.Dealer.Cards.Count < 2) break; List((IList)Get(g.Dealer, "_cards")!, 1, Other(g.Dealer.Cards[1])); break; }
            case SharedUltimate:
                {
                    if (t.Phase != TablePhase.Turns) break; var dealer = (Card[])Get(t, "_dealer")!; for (int i = 0; i < 2; i++) List(dealer, i, Other(dealer[i])); var board = (IList)Get(t, "_board")!; int street = (int)Get(t, "_street")!; for (int i = street == 0 ? 0 : street == 1 ? 3 : 5; i < 5; i++) List(board, i, Other((Card)board[i]!));
                    var hands = (Array)Get(t, "_hands")!; for (int i = 0; i < hands.Length; i++) if (i != seat && hands.GetValue(i) is { } h) { var hole = (Card[])Get(h, "Hole")!; List(hole, 0, Other(hole[0])); List(hole, 1, Other(hole[1])); }
                    break;
                }
            case SharedHoldem:
                {
                    var g = (HoldemTable?)Get(t, "_table"); var res = (HandResult?)Get(t, "_result"); if (g == null || res?.WentToShowdown == true) break; var inHand = (bool[])Get(t, "_in")!;
                    for (int i = 0; i < g.Seats.Count; i++) { var s = g.Seats[i]; if (i == seat && inHand[i] || !s.HasCards) continue; var was = s.Hole; var p = typeof(PokerSeat).GetProperty("Hole")!; p.SetValue(s, new[] { Other(was[0]), Other(was[1]) }); undo.Add(() => p.SetValue(s, was)); } break;
                }
            case SharedPazaak: { var g = (PazaakGame?)Get(t, "_game"); if (g == null) break; foreach (var (f, n) in new[] { ("_playerHand", 0), ("_dealerHand", 1) }) if (n != seat) { var l = (IList)Get(g, f)!; for (int i = 0; i < l.Count; i++) List(l, i, (PazaakCard)l[i]! == PazaakCard.DoubleCard ? PazaakCard.Flip24 : PazaakCard.DoubleCard); } break; }
        }
        var after = Bytes(t, viewer); undo.Reverse(); undo.ForEach(u => u()); Assert.Equal(before, after); Assert.Equal(before, Bytes(t, viewer)); return undo.Count;
    }
}
