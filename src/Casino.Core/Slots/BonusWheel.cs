namespace Casino.Core.Slots;

/// <summary>What a single wedge of the Golden Wheel Bonus wheel awards.</summary>
public enum BonusWedgeKind
{
    /// <summary>A flat credit prize (× denomination = cash). The bread-and-butter of the wheel.</summary>
    Money,
    /// <summary>Launches a bonus Coin Link round (the <see cref="CashLinkFeature"/>), whose award is
    /// added on top — the wheel can hand the player a Cash-On-Reels / collect event.</summary>
    CashLink,
    /// <summary>Awards one of the machine's four progressive tiers (mini/minor/major/grand) — the pot is
    /// paid and reset. This is how Golden Wheel's jackpots are won now: through the wheel, not a hidden roll.</summary>
    Jackpot,
    /// <summary>A multiplier wedge (5×/10×/20×). Landing it re-spins the wheel
    /// among the non-multiplier wedges and multiplies that re-spin's <b>money</b> prize by the factor; a
    /// re-spun Coin Link or jackpot pays as normal (unmultiplied). The re-spin excludes multiplier wedges,
    /// so a multiplier always resolves to a real prize and never chains. Multiplying a <i>fixed</i> credit
    /// value (not the bet) keeps the wheel's return constant across bet levels, like the money wedges.</summary>
    Multiplier,
}

/// <summary>
/// One wedge of the Bonus wheel. A <see cref="BonusWedgeKind.Money"/> wedge carries its
/// <see cref="MoneyCredits"/>; a <see cref="BonusWedgeKind.Jackpot"/> wedge names its
/// <see cref="JackpotTier"/>; a <see cref="BonusWedgeKind.CashLink"/> wedge carries neither. The
/// <see cref="Weight"/> is the wedge's angular share, i.e. its relative landing probability (grand
/// narrow/rare, money wide/common). Pure data, so the wheel travels with the machine definition.
/// </summary>
public sealed record BonusWedge(BonusWedgeKind Kind, decimal MoneyCredits, string JackpotTier, double Weight, int Multiplier = 0)
{
    public static BonusWedge Money(decimal credits, double weight) => new(BonusWedgeKind.Money, credits, "", weight);
    public static BonusWedge CashLink(double weight) => new(BonusWedgeKind.CashLink, 0m, "", weight);
    public static BonusWedge Jackpot(string tier, double weight) => new(BonusWedgeKind.Jackpot, 0m, tier, weight);
    /// <summary>A 5×/10×/20× multiplier wedge (see <see cref="BonusWedgeKind.Multiplier"/>).</summary>
    public static BonusWedge Multiply(int factor, double weight) => new(BonusWedgeKind.Multiplier, 0m, "", weight, factor);
}

/// <summary>
/// Tuning for the Golden Wheel Bonus wheel (Golden Wheel only; null on every other machine). The wheel is
/// <b>triggered</b> per spin with a flat chance (<see cref="TriggerChancePerSpin"/>), independent of the
/// bet — faithful to the real cabinet, where a wheel coin lands on reel 1 regardless of how much you bet.
/// What the <i>bet level</i> controls is the number of <b>pointers</b> on the wheel: 1 pointer at bet
/// level 1 up to <see cref="SlotMachine.MaxBetLevel"/> pointers at max bet, each an independent read that
/// pays its own wedge (real behaviour: "bet a dollar you get one pointer … $2, 3, 4 and $5"). Because the
/// trigger is flat per spin and each pointer is an independent spin, the wheel's return as a fraction of
/// turnover is <b>constant across bet levels AND denomination-agnostic</b> — N pointers pay N× but N× the
/// bet is wagered, so the ratio holds (see <see cref="BonusWheelFeature.SpinWheel"/>). When it fires each
/// pointer lands on one <see cref="Wedges"/> entry by weight. Money / Coin Link awards are a bonus layered
/// on the base game (excluded from the base-RTP band, with their own measured EV test); jackpot wedges pay
/// the live progressive pots. Pure data — no RNG, no UI.
/// </summary>
public sealed record BonusWheelConfig(IReadOnlyList<BonusWedge> Wedges, double TriggerChancePerSpin)
{
    /// <summary>Validate the wheel is internally sane; thrown by <see cref="SlotMachine.Validate"/>.</summary>
    public void Validate(string machineName)
    {
        if (TriggerChancePerSpin < 0) throw new InvalidOperationException($"{machineName}: Bonus wheel trigger chance must be non-negative.");
        if (Wedges.Count == 0) throw new InvalidOperationException($"{machineName}: Bonus wheel needs wedges.");
        foreach (var w in Wedges)
        {
            if (w.Weight <= 0) throw new InvalidOperationException($"{machineName}: Bonus wedge weight must be positive.");
            switch (w.Kind)
            {
                case BonusWedgeKind.Money when w.MoneyCredits <= 0m:
                    throw new InvalidOperationException($"{machineName}: a money wedge must award positive credits.");
                case BonusWedgeKind.Jackpot when string.IsNullOrEmpty(w.JackpotTier):
                    throw new InvalidOperationException($"{machineName}: a jackpot wedge must name a tier.");
                case BonusWedgeKind.Multiplier when w.Multiplier <= 1:
                    throw new InvalidOperationException($"{machineName}: a multiplier wedge must carry a factor > 1.");
            }
        }
        // A wheel of nothing but multiplier wedges has no prize to multiply — the re-spin pool would be empty.
        if (Wedges.All(w => w.Kind == BonusWedgeKind.Multiplier))
            throw new InvalidOperationException($"{machineName}: the Bonus wheel needs at least one non-multiplier wedge.");
    }
}

/// <summary>
/// The outcome of one Bonus wheel spin. <see cref="WedgeIndex"/> is the landed wedge (so the UI can
/// rotate the wheel to it); <see cref="Wedge"/> is that wedge. The award is split by kind so the caller
/// can settle each through the right path: <see cref="MoneyCredits"/> pays straight out (× denomination),
/// <see cref="TriggersCashLink"/> tells the caller to run a bonus <see cref="CashLinkFeature"/> round, and
/// <see cref="JackpotTierWon"/> names the progressive tier to award and reset via the <see cref="JackpotBank"/>.
/// </summary>
public sealed record BonusWheelResult(
    int WedgeIndex, BonusWedge Wedge,
    int MultiplierFactor = 1, int ReSpinIndex = -1, BonusWedge? ReSpinWedge = null)
{
    /// <summary>The wedge whose prize is actually paid: the multiplied re-spin wedge when a multiplier was
    /// landed, otherwise the wedge the pointer stopped on. The re-spin pool excludes multipliers, so this is
    /// never itself a multiplier.</summary>
    private BonusWedge Prize => ReSpinWedge ?? Wedge;

    /// <summary>Credits paid out (× denomination = cash), with the multiplier applied to a money prize.</summary>
    public decimal MoneyCredits => Prize.Kind == BonusWedgeKind.Money ? Prize.MoneyCredits * MultiplierFactor : 0m;
    public bool TriggersCashLink => Prize.Kind == BonusWedgeKind.CashLink;
    public string? JackpotTierWon => Prize.Kind == BonusWedgeKind.Jackpot ? Prize.JackpotTier : null;
    public bool IsJackpot => Prize.Kind == BonusWedgeKind.Jackpot;
    /// <summary>True when a multiplier wedge was landed (and the wheel re-spun for the prize it multiplies).</summary>
    public bool IsMultiplier => MultiplierFactor > 1;
}

/// <summary>
/// The outcome of one Bonus wheel <b>spin with N pointers</b> (N = bet level, real cabinet behaviour): the
/// per-pointer <see cref="Pointers"/> results (each the same independent single-pointer read
/// <see cref="BonusWheelFeature.Spin"/> produces, so the UI can place a pointer on each landed wedge), plus
/// the aggregated award. <see cref="WheelMoneyCredits"/> is the summed money across pointers (each pointer's
/// own multiplier already applied); <see cref="TriggersCashLink"/> is true if <i>any</i> pointer hit a Cash
/// Link wedge (resolved as a single bonus round, not one per pointer); <see cref="JackpotTierWon"/> is the
/// <b>highest</b> tier if any pointer hit a jackpot wedge (a spin awards at most one jackpot). Each pointer
/// is an independent spin, so the wheel pays N× at bet level N while N× the credits are wagered — the return
/// as a fraction of turnover is constant across bet levels.
/// </summary>
public sealed record WheelSpinResult(IReadOnlyList<BonusWheelResult> Pointers)
{
    public int PointerCount => Pointers.Count;

    /// <summary>Summed money credits across every pointer (× denomination = cash), each pointer's own
    /// multiplier already applied to its money prize.</summary>
    public decimal WheelMoneyCredits => Pointers.Sum(p => p.MoneyCredits);

    /// <summary>True if any pointer landed a Coin Link wedge — resolved as a single bonus Coin Link round.</summary>
    public bool TriggersCashLink => Pointers.Any(p => p.TriggersCashLink);

    /// <summary>Whether any pointer landed a multiplier (for the read-out headline).</summary>
    public bool AnyMultiplier => Pointers.Any(p => p.IsMultiplier);

    /// <summary>The single jackpot tier this spin awards: the highest tier among any jackpot pointers, else
    /// null. A spin never pays more than one progressive tier even if two pointers land a jackpot wedge.</summary>
    public string? JackpotTierWon
    {
        get
        {
            string? best = null;
            int bestRank = -1;
            foreach (var p in Pointers)
            {
                if (p.JackpotTierWon is not { } tier) continue;
                int rank = JackpotTierRank(tier);
                if (rank > bestRank) { bestRank = rank; best = tier; }
            }
            return best;
        }
    }

    public bool IsJackpot => JackpotTierWon is not null;

    // Highest-first ordering of the four Golden Wheel tiers, so the aggregate awards the biggest one landed.
    private static int JackpotTierRank(string tier) => tier switch
    {
        "Grand" => 4, "Major" => 3, "Minor" => 2, "Mini" => 1, _ => 0,
    };
}

/// <summary>
/// The pure Bonus wheel engine (Golden Wheel only). Mirrors the split used by <see cref="SlotEngine"/>
/// and <see cref="CashLinkFeature"/>: <see cref="Triggers"/> and <see cref="Spin"/> are the only methods
/// that touch randomness (via the injected <see cref="IRng"/>); <see cref="PickWedge"/> is a deterministic
/// weighted selection a unit test can pin exactly. The wheel decides <i>which</i> wedge lands; the caller
/// settles the award (money out, a Coin Link round, or a jackpot tier from the bank) so this stays pure
/// and free of economy state.
/// </summary>
public static class BonusWheelFeature
{
    /// <summary>Does this spin trigger the Bonus wheel? A flat per-spin chance, independent of the bet —
    /// the machine's wheel coin lands regardless of stake (the bet decides how many pointers spin, not
    /// whether the wheel fires). Flat-per-spin keeps the feature's return a constant fraction of turnover at
    /// every bet level and denomination. Chance is capped at 1.</summary>
    public static bool Triggers(SlotMachine machine, IRng rng)
    {
        ArgumentNullException.ThrowIfNull(machine);
        ArgumentNullException.ThrowIfNull(rng);
        var config = machine.BonusWheel
            ?? throw new InvalidOperationException($"{machine.Name} has no Bonus wheel configured.");
        double chance = Math.Min(1.0, config.TriggerChancePerSpin);
        return rng.NextDouble() < chance;
    }

    /// <summary>Spin the wheel: land on one wedge, chosen by weight. A multiplier wedge re-spins once among
    /// the non-multiplier wedges and multiplies that re-spin's money prize by its factor (Coin Link / jackpot
    /// re-spins pay as normal); the pool excludes multipliers so it always resolves to a real prize and never
    /// chains. The multiplier applies to a fixed credit value (not the bet), keeping the wheel's return
    /// constant across bet levels.</summary>
    public static BonusWheelResult Spin(SlotMachine machine, IRng rng)
    {
        ArgumentNullException.ThrowIfNull(machine);
        ArgumentNullException.ThrowIfNull(rng);
        var config = machine.BonusWheel
            ?? throw new InvalidOperationException($"{machine.Name} has no Bonus wheel configured.");
        var wedges = config.Wedges;
        int index = PickWedge(wedges, rng);
        var wedge = wedges[index];
        if (wedge.Kind != BonusWedgeKind.Multiplier)
            return new BonusWheelResult(index, wedge);

        // Multiplier landed: re-spin among the non-multiplier wedges for the prize to multiply.
        var poolIndices = new List<int>(wedges.Count);
        for (int i = 0; i < wedges.Count; i++)
            if (wedges[i].Kind != BonusWedgeKind.Multiplier) poolIndices.Add(i);
        var pool = poolIndices.Select(i => wedges[i]).ToList();
        int localIndex = PickWedge(pool, rng);
        int prizeIndex = poolIndices[localIndex];
        return new BonusWheelResult(index, wedge, wedge.Multiplier, prizeIndex, wedges[prizeIndex]);
    }

    /// <summary>Spin the wheel with <paramref name="pointerCount"/> pointers (= the bet level on the real
    /// cabinet: 1 pointer at bet level 1, up to <see cref="SlotMachine.MaxBetLevel"/> at max bet). Each
    /// pointer is an independent <see cref="Spin"/> (its own weighted read + any multiplier re-spin); the
    /// results are returned together in a <see cref="WheelSpinResult"/> that sums the money, flags a single
    /// Coin Link round if any pointer hit one, and awards the highest jackpot tier any pointer landed. Since
    /// each pointer is an independent spin, N pointers pay N× while N× the credits are wagered — the return
    /// stays a constant fraction of turnover across bet levels.</summary>
    public static WheelSpinResult SpinWheel(SlotMachine machine, IRng rng, int pointerCount)
    {
        ArgumentNullException.ThrowIfNull(machine);
        ArgumentNullException.ThrowIfNull(rng);
        if (pointerCount < 1) throw new ArgumentOutOfRangeException(nameof(pointerCount), pointerCount, "Pointer count must be at least 1.");
        var pointers = new BonusWheelResult[pointerCount];
        for (int i = 0; i < pointerCount; i++)
            pointers[i] = Spin(machine, rng);
        return new WheelSpinResult(pointers);
    }

    /// <summary>Choose a wedge index by <see cref="BonusWedge.Weight"/> — the deterministic core the
    /// tests pin. A single-wedge wheel always returns 0.</summary>
    public static int PickWedge(IReadOnlyList<BonusWedge> wedges, IRng rng)
    {
        ArgumentNullException.ThrowIfNull(wedges);
        ArgumentNullException.ThrowIfNull(rng);
        double total = 0d;
        foreach (var w in wedges) total += w.Weight;
        double roll = rng.NextDouble() * total;
        for (int i = 0; i < wedges.Count; i++)
        {
            roll -= wedges[i].Weight;
            if (roll < 0) return i;
        }
        return wedges.Count - 1;
    }
}
