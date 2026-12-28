using Casino.Core.Blackjack; // reuse the shared multi-deck Shoe
using Casino.Core.Poker;

namespace Casino.Core.Baccarat;

/// <summary>
/// Drives a Punto Banco coup through a real multi-deck <see cref="Shoe"/>. There are no player
/// decisions in baccarat — the third-card draws are compulsory and fully determined by the totals
/// (<see cref="BaccaratMath"/>), so a coup is dealt start-to-finish in one call. The shoe reshuffles
/// at its cut card between coups, never mid-coup. RNG is injected, so a <see cref="SeededRng"/> makes
/// a session reproducible and the shoe can be test-stacked for an exact tableau.
/// </summary>
public sealed class BaccaratGame
{
    /// <summary>A real baccarat shoe is eight decks.</summary>
    public const int DefaultDeckCount = 8;

    /// <summary>Cut card roughly a dozen cards from the back — the shoe plays down to here, then
    /// reshuffles before the next coup.</summary>
    public const int DefaultReshuffleThreshold = 16;

    private readonly Shoe _shoe;
    private readonly IRng _rng;

    public BaccaratGame(IRng rng, int deckCount = DefaultDeckCount, int reshuffleThreshold = DefaultReshuffleThreshold)
        : this(new Shoe(deckCount, reshuffleThreshold), rng) { }

    /// <summary>Inject a shoe directly — used by tests to stack an exact deal.</summary>
    public BaccaratGame(Shoe shoe, IRng rng)
    {
        _shoe = shoe;
        _rng = rng;
    }

    /// <summary>The shoe in play (exposed for the reshuffle indicator and test stacking).</summary>
    public Shoe Shoe => _shoe;

    /// <summary>Whether the shoe reshuffled just before the coup that is about to be / was just dealt
    /// (the cut card was reached). Read after <see cref="PlayCoup"/> for a "new shoe" banner.</summary>
    public bool JustReshuffled { get; private set; }

    /// <summary>
    /// Deal and resolve one full coup. Reshuffles at the cut card first if due, deals the four
    /// opening cards in the real alternating order (Player, Banker, Player, Banker), then applies the
    /// natural check and the compulsory third-card tableau. Returns the settled <see cref="BaccaratCoup"/>.
    /// </summary>
    public BaccaratCoup PlayCoup()
    {
        JustReshuffled = _shoe.ShouldShuffleForNewRound;
        if (JustReshuffled) _shoe.Shuffle(_rng);

        var player = new List<Card>(3);
        var banker = new List<Card>(3);

        // Real deal order alternates the first four cards.
        player.Add(_shoe.Deal());
        banker.Add(_shoe.Deal());
        player.Add(_shoe.Deal());
        banker.Add(_shoe.Deal());

        int playerTotal = BaccaratMath.HandTotal(player);
        int bankerTotal = BaccaratMath.HandTotal(banker);
        bool playerNatural = BaccaratMath.IsNatural(playerTotal);
        bool bankerNatural = BaccaratMath.IsNatural(bankerTotal);

        if (!playerNatural && !bankerNatural)
        {
            int? playerThirdValue = null;
            if (BaccaratMath.PlayerDraws(playerTotal))
            {
                var third = _shoe.Deal();
                player.Add(third);
                playerThirdValue = BaccaratMath.PointValue(third);
                playerTotal = BaccaratMath.HandTotal(player);
            }

            bool playerDrew = playerThirdValue.HasValue;
            if (BaccaratMath.BankerDraws(bankerTotal, playerThirdValue ?? 0, playerDrew))
            {
                banker.Add(_shoe.Deal());
                bankerTotal = BaccaratMath.HandTotal(banker);
            }
        }

        var outcome = BaccaratMath.DecideOutcome(playerTotal, bankerTotal);
        return new BaccaratCoup(player, banker, playerTotal, bankerTotal, outcome, playerNatural, bankerNatural);
    }
}
