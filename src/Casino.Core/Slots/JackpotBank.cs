namespace Casino.Core.Slots;

/// <summary>
/// One progressive tier a machine offers: its display <see cref="Name"/> (empty for the default
/// single progressive), the <see cref="Seed"/> it resets to, its ambient <see cref="RatePerSecond"/>,
/// and the relative <see cref="HitWeight"/> the tier is chosen with when a jackpot fires (grand
/// rarest). A plain machine has one anonymous tier; a Golden Wheel cabinet has four.
/// </summary>
public sealed record JackpotTier(string Name, decimal Seed, decimal RatePerSecond, double HitWeight = 1.0);

/// <summary>The outcome of a jackpot hit: which tier fell (its display name) and how much it paid.</summary>
public sealed record JackpotWin(string TierName, decimal Amount);

/// <summary>
/// The house progressive jackpots — a growing pot per machine <i>tier</i>. In this single-player
/// build each pot is fed by a slow <i>ambient</i> trickle that simulates other players and casino
/// bots dropping a slice of their wagers into the pool; when multiplayer lands, the same pot becomes
/// a genuinely shared, server-owned total. This is pure state + accrual + roll math — no UI, no
/// timer, no RNG ownership — so it stays serializable and server-portable like the rest of Core.
///
/// <para>A jackpot is <b>won</b> by <see cref="TryWin"/>: a mystery bet-weighted roll (Model A) whose
/// chance scales with the stake and the denomination (see <see cref="CasinoRules.JackpotWinChance"/>).
/// A far rarer <see cref="TryAmbientWin"/> lets a simulated other player take a pot so the human
/// occasionally sees it reset without them. Most machines carry a single anonymous progressive; a
/// tiered machine (Golden Wheel) carries mini/minor/major/grand and the win picks one by weight.</para>
///
/// <para>Storage is keyed by tier: the default single progressive keeps the bare machine id (so old
/// save files migrate untouched), and named tiers use <c>"machineId/tierName"</c>.</para>
/// </summary>
public sealed class JackpotBank
{
    private readonly Dictionary<string, decimal> _amounts = new();

    /// <summary>The default single-progressive reset floor for a machine: a base grand plus a slice
    /// scaled by the top denomination, so a $1 cabinet reads far richer than a penny cabinet.</summary>
    public static decimal SeedFor(SlotMachine machine)
        => decimal.Round(2500m + machine.Denominations.Max() * 45000m, 2);

    /// <summary>Default single-progressive ambient dollars-per-second before jitter — a gentle creep
    /// from ~$3/min on a penny machine to ~$25/min on a dollar machine.</summary>
    public static decimal RateFor(SlotMachine machine)
        => 0.03m + machine.Denominations.Max() * 0.40m;

    /// <summary>The anonymous single progressive a machine falls back to when it declares no tiers.</summary>
    public static JackpotTier DefaultTier(SlotMachine machine) => new("", SeedFor(machine), RateFor(machine));

    /// <summary>The machine's tiers: its declared ones, or a single default progressive.</summary>
    public static IReadOnlyList<JackpotTier> TiersFor(SlotMachine machine)
        => machine.JackpotTiers is { Count: > 0 } tiers ? tiers : new[] { DefaultTier(machine) };

    /// <summary>The richest tier — the headline pot shown in the machine header and gallery card
    /// (the grand on a tiered machine, the single progressive otherwise).</summary>
    public static JackpotTier HeadlineTier(SlotMachine machine) => TiersFor(machine).MaxBy(t => t.Seed)!;

    /// <summary>Storage key for one tier: the bare machine id for the default progressive (so legacy
    /// saves keep working), else <c>"machineId/tierName"</c>.</summary>
    public static string KeyFor(SlotMachine machine, JackpotTier tier)
        => string.IsNullOrEmpty(tier.Name) ? machine.Id : $"{machine.Id}/{tier.Name}";

    /// <summary>A tier's display label — its name, or "Progressive" for the anonymous default.</summary>
    public static string DisplayName(JackpotTier tier)
        => string.IsNullOrEmpty(tier.Name) ? "Progressive" : tier.Name;

    private decimal AmountOf(SlotMachine machine, JackpotTier tier)
    {
        string key = KeyFor(machine, tier);
        if (!_amounts.TryGetValue(key, out var v))
        {
            v = tier.Seed;
            _amounts[key] = v;
        }
        return v;
    }

    /// <summary>Current pot for a specific tier, seeding it on first touch.</summary>
    public decimal Amount(SlotMachine machine, JackpotTier tier) => AmountOf(machine, tier);

    /// <summary>The headline pot for a machine (its richest tier), seeding on first touch.</summary>
    public decimal Amount(SlotMachine machine) => AmountOf(machine, HeadlineTier(machine));

    /// <summary>
    /// Grow every tier of one machine's pot by <paramref name="seconds"/> of ambient contribution,
    /// with per-tick jitter (0.5×–1.8×) so the climb looks lumpy. Never decreases a pot. Amounts are
    /// kept at full precision so even a slow trickle accumulates smoothly; callers format to cents.
    /// </summary>
    public void Accrue(SlotMachine machine, double seconds, IRng rng)
    {
        if (seconds <= 0) return;
        foreach (var tier in TiersFor(machine))
        {
            decimal current = AmountOf(machine, tier);
            double jitter = 0.5 + rng.NextDouble() * 1.3;
            decimal add = tier.RatePerSecond * (decimal)(seconds * jitter);
            if (add > 0m) _amounts[KeyFor(machine, tier)] = current + add;
        }
    }

    /// <summary>Reset every tier of a machine to seed. Returns the headline seed. (Used by the
    /// single-progressive contract and tests; a tier-specific win resets just its tier.)</summary>
    public decimal Reset(SlotMachine machine)
    {
        foreach (var tier in TiersFor(machine)) _amounts[KeyFor(machine, tier)] = tier.Seed;
        return AmountOf(machine, HeadlineTier(machine));
    }

    /// <summary>Reset one tier to its seed — what a jackpot win on that tier does.</summary>
    public decimal Reset(SlotMachine machine, JackpotTier tier)
    {
        _amounts[KeyFor(machine, tier)] = tier.Seed;
        return tier.Seed;
    }

    /// <summary>
    /// The player's per-spin jackpot roll (Model A). With probability
    /// <see cref="CasinoRules.JackpotWinChance"/> the pot hits: a tier is chosen by weight, its
    /// current amount is awarded and it resets. Returns the win, or null on a miss.
    /// </summary>
    public JackpotWin? TryWin(SlotMachine machine, decimal totalBet, decimal denomination, IRng rng)
    {
        double chance = CasinoRules.JackpotWinChance(totalBet, denomination);
        return rng.NextDouble() < chance ? AwardWeightedTier(machine, rng) : null;
    }

    /// <summary>
    /// The ambient "another player on the floor hit it" roll — far rarer than the human's spin (see
    /// <see cref="CasinoRules.JackpotAmbientWinChancePerTick"/>). Called per machine per tick; on a
    /// hit a tier resets and the win is returned so the app can announce it. Null on the common miss.
    /// </summary>
    public JackpotWin? TryAmbientWin(SlotMachine machine, IRng rng)
        => rng.NextDouble() < CasinoRules.JackpotAmbientWinChancePerTick ? AwardWeightedTier(machine, rng) : null;

    private JackpotWin AwardWeightedTier(SlotMachine machine, IRng rng)
    {
        var tier = PickTier(machine, rng);
        decimal award = AmountOf(machine, tier);
        Reset(machine, tier);
        return new JackpotWin(DisplayName(tier), award);
    }

    /// <summary>Choose a tier by <see cref="JackpotTier.HitWeight"/> (grand rarest). A single-tier
    /// machine always returns its one tier.</summary>
    private static JackpotTier PickTier(SlotMachine machine, IRng rng)
    {
        var tiers = TiersFor(machine);
        if (tiers.Count == 1) return tiers[0];
        double total = tiers.Sum(t => t.HitWeight);
        double roll = rng.NextDouble() * total;
        foreach (var tier in tiers)
        {
            roll -= tier.HitWeight;
            if (roll < 0) return tier;
        }
        return tiers[^1];
    }

    /// <summary>Current amounts by tier key, for persistence.</summary>
    public IReadOnlyDictionary<string, decimal> Snapshot() => new Dictionary<string, decimal>(_amounts);

    /// <summary>Reload saved amounts (ignores keys no longer in the catalog; untouched tiers seed
    /// lazily on first access).</summary>
    public void Restore(IReadOnlyDictionary<string, decimal> saved)
    {
        foreach (var kv in saved)
            if (kv.Value > 0m) _amounts[kv.Key] = kv.Value;
    }
}
