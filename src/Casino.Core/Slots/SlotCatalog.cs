namespace Casino.Core.Slots;

/// <summary>
/// The house's floor of slot machines: three classic 3-reel games and four 5-reel video
/// slots, each with its own theme, symbol set, payline count, denominations and minimum bet.
/// Every machine is validated on first access so a mis-defined table fails loudly at startup.
///
/// <para>Design notes. Classic machines are wild/scatter-free with short strips, so their RTP
/// is <i>exactly</i> enumerable in tests. Video machines add a wild (substitutes on lines) and
/// a scatter (pays anywhere on the total bet) and use longer strips, so their RTP is measured
/// by Monte-Carlo. Pay-table multipliers are tuned so every machine keeps a real house edge
/// at a modern online-floor level (base RTP ~0.94 for the seven standard machines, ~5–6% edge;
/// Golden Wheel runs a ~0.905 base that its Coin Link + Bonus-wheel features loosen to
/// ~0.955 effective — the flagship); see <c>SlotRtpTests</c>.</para>
/// </summary>
public static class SlotCatalog
{
    private static IReadOnlyList<SlotMachine>? _all;

    /// <summary>All machines, lazily built and validated once. Classics first, then video.</summary>
    public static IReadOnlyList<SlotMachine> All => _all ??= Build();

    public static SlotMachine ById(string id) =>
        All.FirstOrDefault(m => m.Id == id) ?? throw new KeyNotFoundException($"No slot machine '{id}'.");

    private static IReadOnlyList<SlotMachine> Build()
    {
        var machines = new List<SlotMachine>
        {
            LuckySevens(), LibertyBell(), DoubleDiamond(),
            PharaohsFortune(), HauntedHollow(), GoldRush(), OceanTreasure(),
            WheelOfFortune(),
        };
        foreach (var m in machines) m.Validate();
        return machines;
    }

    // ---- Shared helpers ---------------------------------------------------

    private static SlotSymbol Sym(string id, string name, string glyph) => new(id, name, glyph);
    private static SlotSymbol Wild(string id, string name, string glyph) => new(id, name, glyph) { IsWild = true };
    private static SlotSymbol Scat(string id, string name, string glyph) => new(id, name, glyph) { IsScatter = true };

    // Canonical paylines for a 3-reel, 3-row classic (mid, top, bottom, V, inverted-V).
    private static readonly int[][] Lines3 =
    {
        new[] { 1, 1, 1 }, new[] { 0, 0, 0 }, new[] { 2, 2, 2 },
        new[] { 0, 1, 2 }, new[] { 2, 1, 0 },
    };

    // 25 canonical paylines for a 5-reel, 3-row video slot (rows 0=top,1=mid,2=bottom).
    private static readonly int[][] Lines5 =
    {
        new[]{1,1,1,1,1}, new[]{0,0,0,0,0}, new[]{2,2,2,2,2},
        new[]{0,1,2,1,0}, new[]{2,1,0,1,2}, new[]{0,0,1,2,2}, new[]{2,2,1,0,0},
        new[]{1,0,0,0,1}, new[]{1,2,2,2,1}, new[]{0,1,0,1,0}, new[]{2,1,2,1,2},
        new[]{1,0,1,0,1}, new[]{1,2,1,2,1}, new[]{0,1,1,1,0}, new[]{2,1,1,1,2},
        new[]{1,1,0,1,1}, new[]{1,1,2,1,1}, new[]{0,0,1,0,0}, new[]{2,2,1,2,2},
        new[]{0,2,0,2,0}, new[]{2,0,2,0,2}, new[]{1,0,2,0,1}, new[]{1,2,0,2,1},
        new[]{0,1,2,2,2}, new[]{2,1,0,0,0},
        // Extra five for a 30-line cabinet (Golden Wheel).
        new[]{0,0,2,0,0}, new[]{2,2,0,2,2}, new[]{0,2,2,2,0}, new[]{2,0,0,0,2},
        new[]{1,0,1,2,1},
    };

    private static int[][] TakeLines(int[][] source, int n) => source.Take(n).ToArray();

    // =======================================================================
    //  CLASSIC MACHINES (3 reels, wild/scatter-free, exact-RTP testable)
    // =======================================================================

    // 1. Lucky Sevens — retro Vegas penny slot, single centre line.
    private static SlotMachine LuckySevens()
    {
        var cherry = Sym("cherry", "Cherry", "🍒");
        var lemon = Sym("lemon", "Lemon", "🍋");
        var orange = Sym("orange", "Orange", "🍊");
        var bell = Sym("bell", "Bell", "🔔");
        var seven = Sym("seven", "Lucky Seven", "7");
        var symbols = new[] { seven, bell, orange, lemon, cherry };

        // Strip length 24 per reel (same composition across the three reels).
        (SlotSymbol, int)[] w =
        {
            (cherry, 6), (lemon, 6), (orange, 5), (bell, 4), (seven, 3),
        };
        var reel = Reel.FromWeights(w);

        var pay = new[]
        {
            new PayRule("cherry", 2, 2m),  new PayRule("cherry", 3, 8m),
            new PayRule("lemon", 3, 10m),  new PayRule("orange", 3, 15m),
            new PayRule("bell", 3, 33m),   new PayRule("seven", 3, 142m),
        };

        return new SlotMachine
        {
            Id = "lucky-sevens",
            Name = "Lucky Sevens",
            Theme = "Retro Vegas",
            Blurb = "One line, penny stakes, and a 128× seven.",
            Reels = new[] { reel, reel, reel },
            RowCount = 1,
            Paylines = new[] { new[] { 0, 0, 0 } },
            PayTable = pay,
            Symbols = symbols,
            Denominations = new[] { 0.01m, 0.05m, 0.25m, 1.00m },
            MaxBetLevel = 5,
            AccentHex = "#E0313B",
            CabinetHex = "#2A0E10",
            ReelHex = "#FBF3E0",
        };
    }

    // 2. Liberty Bell — antique fruit machine, five lines, low volatility.
    private static SlotMachine LibertyBell()
    {
        var cherry = Sym("cherry", "Cherry", "🍒");
        var grapes = Sym("grapes", "Grapes", "🍇");
        var melon = Sym("melon", "Melon", "🍉");
        var bell = Sym("bell", "Bell", "🔔");
        var star = Sym("star", "Star", "⭐");
        var symbols = new[] { star, bell, melon, grapes, cherry };

        (SlotSymbol, int)[] w =
        {
            (cherry, 7), (grapes, 6), (melon, 5), (bell, 4), (star, 2),
        };
        var reel = Reel.FromWeights(w);

        var pay = new[]
        {
            new PayRule("cherry", 2, 2m), new PayRule("cherry", 3, 6m),
            new PayRule("grapes", 2, 2m), new PayRule("grapes", 3, 8m),
            new PayRule("melon", 3, 14m), new PayRule("bell", 3, 40m),
            new PayRule("star", 3, 242m),
        };

        return new SlotMachine
        {
            Id = "liberty-bell",
            Name = "Liberty Bell",
            Theme = "Antique fruit machine",
            Blurb = "Five lines of old-time fruit and bells.",
            Reels = new[] { reel, reel, reel },
            RowCount = 3,
            Paylines = TakeLines(Lines3, 5),
            PayTable = pay,
            Symbols = symbols,
            Denominations = new[] { 0.05m, 0.10m, 0.25m },
            MaxBetLevel = 5,
            AccentHex = "#C9A227",
            CabinetHex = "#241A0A",
            ReelHex = "#FCF6E3",
        };
    }

    // 3. Twin Diamonds — high-roller gem slot, five lines, high volatility.
    private static SlotMachine DoubleDiamond()
    {
        var diamond = Sym("diamond", "Diamond", "💎");
        var sapphire = Sym("sapphire", "Sapphire", "🔷");
        var ruby = Sym("ruby", "Ruby", "🟥");
        var emerald = Sym("emerald", "Emerald", "🟩");
        var topaz = Sym("topaz", "Topaz", "🟨");
        var symbols = new[] { diamond, sapphire, ruby, emerald, topaz };

        (SlotSymbol, int)[] w =
        {
            (topaz, 7), (emerald, 6), (ruby, 5), (sapphire, 4), (diamond, 2),
        };
        var reel = Reel.FromWeights(w);

        var pay = new[]
        {
            new PayRule("emerald", 3, 12m), new PayRule("ruby", 3, 22m),
            new PayRule("sapphire", 3, 55m),
            new PayRule("diamond", 2, 5m), new PayRule("diamond", 3, 460m),
        };

        return new SlotMachine
        {
            Id = "double-diamond",
            Name = "Twin Diamonds",
            Theme = "High-roller gems",
            Blurb = "Cold, hard carats — a 400× diamond jackpot.",
            Reels = new[] { reel, reel, reel },
            RowCount = 3,
            Paylines = TakeLines(Lines3, 5),
            PayTable = pay,
            Symbols = symbols,
            Denominations = new[] { 0.10m, 0.25m, 0.50m },
            MaxBetLevel = 5,
            AccentHex = "#5FC7E6",
            CabinetHex = "#0B1E2A",
            ReelHex = "#EAF6FB",
        };
    }

    // =======================================================================
    //  VIDEO MACHINES (5 reels, 3 rows, wild + scatter, Monte-Carlo RTP)
    // =======================================================================

    /// <summary>
    /// Build a 5-reel video slot from its theme pieces. All four video machines share the same
    /// reel-strip shape and pay-table skeleton (so their RTP is predictable and comparable),
    /// but differ in symbols, palette, payline count, denominations — and a per-machine
    /// <paramref name="payScale"/> and <paramref name="volatility"/> knob that tune the feel:
    /// higher volatility rebalances the strip toward rarer, bigger hits.
    /// </summary>
    private static SlotMachine BuildVideo(
        string id, string name, string theme, string blurb,
        SlotSymbol wild, SlotSymbol scatter,
        SlotSymbol h1, SlotSymbol h2, SlotSymbol m1, SlotSymbol m2, SlotSymbol l1, SlotSymbol l2,
        int lineCount, decimal[] denoms,
        string accent, string cabinet, string reelHex,
        decimal payScale = 1.0m, int volatility = 0,
        int betUnits = 0, // 0 = one credit per line (BetUnits defaults to lineCount); >0 = a bet-multiplier cabinet
        IReadOnlyList<JackpotTier>? jackpotTiers = null,
        CashLinkConfig? cashLink = null,
        BonusWheelConfig? bonusWheel = null,
        FreeGamesConfig? freeGames = null)
    {
        var symbols = new[] { wild, scatter, h1, h2, m1, m2, l1, l2 };

        // Strip length 40. Volatility>0 makes the top symbols and wild rarer (bigger swings).
        int wildW = 2, scatW = 3, h1W = 3, h2W = 3, m1W = 5, m2W = 5, l1W = 9, l2W = 10;
        if (volatility > 0) { wildW = 1; scatW = 3; h1W = 2; h2W = 3; m1W = 4; m2W = 5; l1W = 10; l2W = 12; }

        (SlotSymbol, int)[] w =
        {
            (wild, wildW), (scatter, scatW), (h1, h1W), (h2, h2W),
            (m1, m1W), (m2, m2W), (l1, l1W), (l2, l2W),
        };
        var reel = Reel.FromWeights(w);

        decimal S(decimal x) => Math.Round(x * payScale, 2);
        var pay = new List<PayRule>
        {
            new(wild.Id, 3, S(10m)),  new(wild.Id, 4, S(60m)),  new(wild.Id, 5, S(400m)),
            new(h1.Id, 3, S(10m)),    new(h1.Id, 4, S(50m)),    new(h1.Id, 5, S(250m)),
            new(h2.Id, 3, S(8m)),     new(h2.Id, 4, S(40m)),    new(h2.Id, 5, S(150m)),
            new(m1.Id, 3, S(5m)),     new(m1.Id, 4, S(20m)),    new(m1.Id, 5, S(80m)),
            new(m2.Id, 3, S(4m)),     new(m2.Id, 4, S(15m)),    new(m2.Id, 5, S(60m)),
            new(l1.Id, 3, S(2m)),     new(l1.Id, 4, S(8m)),     new(l1.Id, 5, S(25m)),
            new(l2.Id, 3, S(2m)),     new(l2.Id, 4, S(6m)),     new(l2.Id, 5, S(20m)),
            // Scatter pays on the TOTAL bet, independent of paylines.
            new(scatter.Id, 3, S(2m)), new(scatter.Id, 4, S(8m)), new(scatter.Id, 5, S(40m)),
        };

        return new SlotMachine
        {
            Id = id, Name = name, Theme = theme, Blurb = blurb,
            Reels = new[] { reel, reel, reel, reel, reel },
            RowCount = 3,
            Paylines = TakeLines(Lines5, lineCount),
            PayTable = pay,
            Symbols = symbols,
            Denominations = denoms,
            MaxBetLevel = 5,
            BetUnits = betUnits, // 0 → defaults to lineCount (one credit per line)
            MinScatterToPay = 3,
            AccentHex = accent, CabinetHex = cabinet, ReelHex = reelHex,
            JackpotTiers = jackpotTiers,
            CashLink = cashLink,
            BonusWheel = bonusWheel,
            FreeGames = freeGames,
        };
    }

    // 4. Pharaoh's Treasure — Egyptian, 20 lines, penny video ($0.20 min).
    private static SlotMachine PharaohsFortune() => BuildVideo(
        "pharaohs-fortune", "Pharaoh's Treasure", "Ancient Egypt",
        "Wild pharaohs and scatter scarabs across 20 lines.",
        wild: Wild("pharaoh", "Pharaoh", "👑"), scatter: Scat("scarab", "Scarab", "🪲"),
        h1: Sym("sphinx", "Sphinx", "🦁"), h2: Sym("cobra", "Cobra", "🐍"),
        m1: Sym("cat", "Sacred Cat", "🐈"), m2: Sym("pyramid", "Pyramid", "🔺"),
        l1: Sym("urn", "Canopic Urn", "🏺"), l2: Sym("gem", "Blue Gem", "🔵"),
        lineCount: 20, denoms: new[] { 0.01m, 0.02m, 0.05m },
        accent: "#E8C34A", cabinet: "#1A1305", reelHex: "#F6EEC9",
        payScale: 0.428m); // tuned to ~0.94 RTP / modern online-floor edge (was 0.407 → 89.4%; loosened 2026-09-12)

    // 5. Haunted Hollow — Halloween, 25 lines, penny video ($0.25 min).
    private static SlotMachine HauntedHollow() => BuildVideo(
        "haunted-hollow", "Haunted Hollow", "Halloween night",
        "Wild pumpkins, scatter ghosts, 25 spooky lines.",
        wild: Wild("pumpkin", "Jack-o'-Lantern", "🎃"), scatter: Scat("ghost", "Ghost", "👻"),
        h1: Sym("vampire", "Vampire", "🧛"), h2: Sym("zombie", "Zombie", "🧟"),
        m1: Sym("wolf", "Werewolf", "🐺"), m2: Sym("bat", "Bat", "🦇"),
        l1: Sym("candy", "Candy", "🍬"), l2: Sym("grave", "Headstone", "🪦"),
        lineCount: 25, denoms: new[] { 0.01m, 0.02m, 0.05m, 0.10m },
        accent: "#F27A21", cabinet: "#180A22", reelHex: "#F3E9F7",
        payScale: 0.428m); // tuned to ~0.94 RTP / modern online-floor edge (was 0.416 → 91.4%; loosened 2026-09-12)

    // 6. Gold Rush — Wild West mining, 10 lines, $0.80 min, high volatility.
    private static SlotMachine GoldRush() => BuildVideo(
        "gold-rush", "Gold Rush", "Wild West mining",
        "Dynamite wilds and money-bag scatters — strike it rich.",
        wild: Wild("dynamite", "Dynamite", "🧨"), scatter: Scat("moneybag", "Money Bag", "💰"),
        h1: Sym("cowboy", "Prospector", "🤠"), h2: Sym("horse", "Horse", "🐎"),
        m1: Sym("train", "Steam Train", "🚂"), m2: Sym("whiskey", "Whiskey", "🥃"),
        l1: Sym("coin", "Gold Coin", "🪙"), l2: Sym("cactus", "Cactus", "🌵"),
        lineCount: 10, denoms: new[] { 0.08m, 0.10m, 0.25m },
        accent: "#D99A2B", cabinet: "#211405", reelHex: "#F7EFD8",
        payScale: 0.437m, volatility: 1); // tuned to ~0.94 RTP / modern online-floor edge (was 0.412 → 88.7%; loosened 2026-09-12)

    /// <summary>The four escalating progressive tiers of the Golden Wheel cabinet: mini is
    /// common and small, grand is rare and huge. Seeds/rates climb per tier; the hit weights make
    /// grand the rarest slice of the wheel when a jackpot fires.</summary>
    private static readonly JackpotTier[] WheelTiers =
    {
        new("Mini",     50m,    0.05m, HitWeight: 60),
        new("Minor",    250m,   0.15m, HitWeight: 25),
        new("Major",    2_500m, 0.40m, HitWeight: 12),
        new("Grand",    25_000m,0.80m, HitWeight: 3),
    };

    /// <summary>Golden Wheel's Coin Link / Cash-On-Reels tuning. Coins land occasionally; most are
    /// small; a collect banks the window and the Big Money pot. Coin values scale with the denomination.
    /// The feature's return is a bonus on top of the ~0.91 base RTP and is measured by its own EV test
    /// (<c>CashLinkTests</c>), never rolled into the base-RTP band.</summary>
    // Tuned so the feature adds ~3.3% of turnover on top of the ~0.91 base, keeping Golden Wheel's TOTAL return a
    // genuine house edge (~0.94) — measured and asserted in CashLinkTests. Collects are deliberately rare
    // (2% of coins) so the Big Money pot climbs into a satisfying reveal rather than dribbling out; the
    // 15-credit seed is the pot's reset floor (× denomination = its cash floor). NOTE: the feature return as a
    // fraction of turnover is measured against the per-spin CREDIT stake, which is the bet units (20), NOT the
    // line count — coins land per window cell, and the bet-multiplier cabinet's 30-line layout keeps the stake
    // at 20 credits/level, so these rates are unaffected by the line count and did not need retuning at 5R30L.
    private static readonly CashLinkConfig WheelCashLink = new(
        CoinChance: 0.06,
        ValueWeights: new (int, double)[] { (1, 40), (2, 26), (3, 16), (5, 10), (10, 5), (25, 3) },
        CollectChance: 0.02,
        BigMoneyChance: 0.04,
        BigMoneySeedCredits: 15m);

    /// <summary>Golden Wheel's Bonus wheel — money, multiplier and
    /// jackpot wedges. The face is
    /// the machine's full ~25-wedge spread: the real big credit values (200 up to 8000, small wide/common and
    /// big narrow/rare), the 5×/10×/20× multiplier wedges, a Coin Link wedge, and the four progressive
    /// jackpot wedges (grand rarest). The bet level sets how many pointers spin (1 at bet level 1 up to 5 at
    /// max bet — the machine's "$1 = one pointer … $5 = all five"); each pointer independently pays its
    /// own wedge, and a multiplier wedge re-spins for the prize it multiplies.
    ///
    /// <para><b>Economics.</b> The trigger is a FLAT per-spin chance (the wheel coin lands regardless of bet,
    /// like the real machine), so the wheel is denomination-agnostic AND bet-level-agnostic: N pointers pay N×
    /// at bet level N while N× the credits are wagered, keeping the return a constant fraction of turnover (the
    /// multiplier multiplies a <i>fixed</i> credit value, not the bet, so it too is bet-agnostic). The wheel is
    /// a moderately rare showpiece (~1 in ~700 spins; retuned 2026-09-13 from ~1 in 1,390 to appear twice as
    /// often, with the top money values trimmed to hold the same ~1.8% return and house edge).
    /// The money + multiplier + Cash-Link wedges are the measured bonus (asserted in <c>BonusWheelTests</c>,
    /// excluded from the base-RTP band); the four jackpot wedges pay the live pots and are excluded from the
    /// band exactly like the Model-A roll they replace, tuned so a jackpot fires about as rarely as that roll
    /// did (grand ≈ 1 in ~1.5M spins at bet level 1).</para></summary>
    // Trigger 0.00132/spin → ~1 in 758 spins (flat, any bet). Retuned 2026-09-13 (user ruling "2× more
    // often, trim the top"): the wheel now appears ~1.8× as often as the old ~1 in 1,390 showpiece, with the
    // money values roughly halved and the top wedge trimmed 8000 → 3500, so the money return stays ~1.8% of
    // turnover and the house edge is held. (The trigger is 0.00132, not a flat 2×, because the new money wedges
    // average ~53% of the old values, not exactly 50%; tuned empirically so the money-only return lands on 1.8%
    // and the four-feature total returns to ~96.43% — clear of the 0.965 house-edge ceiling.)
    // Expected award ≈ 250 credits per pointer (money + multiplier re-spins + a small Cash-Link share); at bet
    // level N the wheel pays ≈ 250N over a 20N-credit stake → bonus ≈ 1.8% of turnover at every bet level;
    // measured/asserted in BonusWheelTests. The jackpot wedge weights are HALVED alongside the raised trigger
    // (10 of ~539) so the per-spin jackpot rarity stays ~constant (~1 in 40k at bet level 1) — the jackpot is a
    // per-spin showpiece independent of wheel frequency.
    private static readonly BonusWheelConfig WheelBonus = new(
        Wedges: new[]
        {
            // Money wedges — trimmed to ~half the old values (top 3500, was 8000); small common, big rare.
            BonusWedge.Money(100m,  120),
            BonusWedge.Money(150m,  100),
            BonusWedge.Money(200m,   85),
            BonusWedge.Money(250m,   60),
            BonusWedge.Money(300m,   38),
            BonusWedge.Money(350m,   28),
            BonusWedge.Money(450m,   18),
            BonusWedge.Money(800m,    7),
            BonusWedge.Money(1000m,   4.5),
            BonusWedge.Money(1200m,   3.5),
            BonusWedge.Money(1500m,   2.5),
            BonusWedge.Money(1800m,   2),
            BonusWedge.Money(2200m,   1.3),
            BonusWedge.Money(2500m,   1),
            BonusWedge.Money(3000m,   0.7),
            BonusWedge.Money(3500m,   0.5),
            // Multiplier wedges — land one to re-spin and multiply the money prize (5×/10×/20×).
            BonusWedge.Multiply(5,  12),
            BonusWedge.Multiply(10,  4),
            BonusWedge.Multiply(20,  1),
            // A Coin Link wedge — lands the player a bonus Cash-On-Reels / collect round.
            BonusWedge.CashLink(40),
            // The four progressive jackpot wedges — weights halved with the doubled trigger to hold the
            // per-spin jackpot rarity constant; the showpiece, grand narrowest/rarest.
            BonusWedge.Jackpot("Mini",  5.5),
            BonusWedge.Jackpot("Minor",  3),
            BonusWedge.Jackpot("Major",  1.25),
            BonusWedge.Jackpot("Grand",  0.25),
        },
        TriggerChancePerSpin: 0.00132);

    /// <summary>Golden Wheel's Free Games feature — a rare, dramatic showpiece (user ruling 2026-09-13,
    /// "faithful & dramatic": big coins, the pot climbs into the thousands, kept rare so Golden Wheel's documented
    /// ~0.96 house edge is untouched). A flat per-spin trigger (bet-independent, like the Bonus wheel) awards
    /// a pick of three Big Money seed values, then 10 free spins whose coins — the machine's big values
    /// (30 up to 1500 credits) — all feed the growing pot, which pays out in full at the end. The seed and
    /// coin values are in credits, so the feature is denomination-agnostic; its EV is a bonus on top of the
    /// base game and is measured/banded at bet level 1 in <c>FreeGamesTests</c> (coins land per window cell, so
    /// like the Coin Link feature the return fraction is measured against the per-spin credit stake = the bet
    /// units (20), not the line count, so the bet-multiplier 30-line layout leaves it unchanged).</summary>
    // Trigger 0.000165/spin → ~1 in 6,060 spins (flat, any bet). "Rare enough but still obtainable" (user
    // ruling 2026-09-13, refining the earlier "faithful & dramatic"): a player in a real session will hit it,
    // yet it stays clearly rarer than the Bonus wheel (~1 in 1,390) — a genuine showpiece. Expected award
    // ≈ 600 credits per feature (seed E≈200 + 10 spins × ~40 coin credits, top coin 250); return = 0.000165 ×
    // 600 / 20 lines ≈ 0.50% of turnover at bet level 1. Coins are more modest than the first cut (the pot
    // climbs into the hundreds, spiking toward ~1k on a hot run) — the price of the higher hit rate while
    // keeping base(~0.909) + Coin Link(~3.3%) + wheel(~1.8%) + this UNDER the 0.965 house-edge band, so Golden Wheel's
    // documented edge is untouched (measured/asserted in FreeGamesTests: total ≈ 0.964).
    private static readonly FreeGamesConfig WheelFreeGames = new(
        TriggerChancePerSpin: 0.000165,
        SpinCount: 10,
        StartingValueOptions: new[] { 100m, 200m, 300m },
        CoinChance: 0.10,
        CoinValueWeights: new (int, double)[] { (10, 54), (20, 27), (40, 11), (90, 5), (250, 3) });

    // 8. Golden Wheel — a tropical cabinet with
    // coins and a big pot. Symbols: a Golden Wheel wild, a Hibiscus
    // scatter, tropical picture highs (Parrotfish, Pineapple) and card-royal lows (A/K/Q/J — the 8-symbol
    // video shape can't carry all six royals). Tropical purple/gold theme + the GOLDEN WHEEL wordmark.
    // 30 lines with a $1.00 min — the machine's "5R30L" layout: the display reads "PLAYING 30
    // LINES WITH A BET MULTIPLIER OF N", i.e. it evaluates 30 paylines but stakes a fixed bet-multiplier, not
    // one credit per line. We model that with BetUnits = 20 (20 credits per level × 5¢ = the $1.00 minimum,
    // held independent of the 30 lines). FOUR-tier progressive + Coin Link. Base RTP is line-count-neutral
    // (the per-line bet is the fixed spin cost spread over the lines, so bet & win both scale together).
    private static SlotMachine WheelOfFortune() => BuildVideo(
        "wheel-of-fortune", "Golden Wheel", "Coins and a big pot",
        "Coin Link coins, Big Money pot and a four-tier progressive over 30 lines at a $1 minimum.",
        wild: Wild("wheel", "Golden Wheel", "🎡"), scatter: Scat("star", "Hibiscus", "🌺"),
        h1: Sym("gem", "Parrotfish", "🐠"), h2: Sym("crown", "Pineapple", "🍍"),
        m1: Sym("bell", "Ace", "A"), m2: Sym("cash", "King", "K"),
        l1: Sym("clover", "Queen", "Q"), l2: Sym("coin", "Jack", "J"),
        lineCount: 30, denoms: new[] { 0.05m, 0.10m, 0.25m, 0.50m, 1.00m },
        accent: "#F5C518", cabinet: "#2A1140", reelHex: "#F3E7FA",
        payScale: 0.412m, // low-vol — line count is RTP-neutral (per-line bet = spin cost / lines, so bet & win scale together)
        betUnits: 20,     // real cabinet: 30 lines at a fixed bet multiplier → $1 min (20 credits × 5¢) held at 30 lines
        jackpotTiers: WheelTiers,
        cashLink: WheelCashLink,
        bonusWheel: WheelBonus,
        freeGames: WheelFreeGames);

    // 7. Ocean Treasure — under the sea, 20 lines, $1.00 min.
    private static SlotMachine OceanTreasure() => BuildVideo(
        "ocean-treasure", "Ocean Treasure", "Under the sea",
        "Pearl wilds and anchor scatters over 20 deep-sea lines.",
        wild: Wild("pearl", "Pearl", "🐚"), scatter: Scat("anchor", "Anchor", "⚓"),
        h1: Sym("shark", "Shark", "🦈"), h2: Sym("octopus", "Octopus", "🐙"),
        m1: Sym("fish", "Angelfish", "🐠"), m2: Sym("crab", "Crab", "🦀"),
        l1: Sym("coral", "Coral", "🪸"), l2: Sym("wave", "Wave", "🌊"),
        lineCount: 20, denoms: new[] { 0.05m, 0.10m, 0.25m, 0.50m },
        accent: "#3FA9C9", cabinet: "#06202A", reelHex: "#E7F6FB",
        payScale: 0.428m); // tuned to ~0.94 RTP / modern online-floor edge (was 0.412 → 90.5%; loosened 2026-09-12)
}
