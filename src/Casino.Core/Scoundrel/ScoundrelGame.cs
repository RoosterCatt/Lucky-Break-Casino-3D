namespace Casino.Core.Scoundrel;

/// <summary>Where a run stands.</summary>
public enum RunState { NotStarted, InProgress, Won, Dead }

/// <summary>A read-only view of the equipped weapon for the UI: its value, the last monster value it slew
/// (null when fresh — it can still slay anything), and the stack of monster values slain on it (newest last),
/// which is what the Weapon Straight bet reads.</summary>
public readonly record struct WeaponView(int Value, int? LastSlain, IReadOnlyList<int> Slain);

/// <summary>
/// The stateful Scoundrel engine — the casino's second stateful game after craps. It owns the dungeon deck,
/// the current 4-card room, the player's health and equipped weapon, and drives the authentic rules:
/// reveal a room, optionally avoid it (never twice in a row), then face 3 of its 4 cards one at a time
/// (equip a binding weapon, drink one potion per turn, or fight a monster barehanded or on the weapon with
/// its degrade-on-use rule) while the fourth card carries into the next room. The <b>score meter</b> is
/// health minus the monster value still in the dungeon — it starts near −208 and climbs (monotonically) as
/// you clear, and it is what the ante pays out on. Pure logic, RNG-injected, no UI.
/// </summary>
public sealed class ScoundrelGame
{
    public const int MaxHealth = 20;

    private readonly IRng _rng;
    private readonly List<ScoundrelCard> _deck = new();
    private readonly List<ScoundrelCard> _room = new();

    // equipped weapon
    private int _weaponValue;              // 0 = barehanded / none
    private int? _weaponLastSlain;         // null = fresh
    private readonly List<int> _weaponSlain = new();      // values slain on the CURRENT weapon (slay order)
    private readonly HashSet<int> _weaponSlainSet = new(); // distinct values on the current weapon

    // per-turn / room bookkeeping
    private int _roomStartCount;           // cards in the room when this turn began (4, or fewer at the end)
    private int _resolvedThisTurn;
    private bool _potionUsedThisTurn;
    private bool _avoidedLast;

    private StraightResult _bestStraight = StraightResult.None;

    public ScoundrelGame(IRng rng) => _rng = rng ?? throw new ArgumentNullException(nameof(rng));

    // ---- observable state ----------------------------------------------------

    public RunState State { get; private set; } = RunState.NotStarted;
    public int Health { get; private set; }
    public IReadOnlyList<ScoundrelCard> Room => _room;
    public int CardsLeftInDeck => _deck.Count;

    /// <summary>How many rooms have been entered (dealt to full) this run — flavour / progress read-out.</summary>
    public int RoomsEntered { get; private set; }

    /// <summary>The equipped weapon, or null when fighting barehanded.</summary>
    public WeaponView? Weapon => _weaponValue == 0
        ? null
        : new WeaponView(_weaponValue, _weaponLastSlain, _weaponSlain.ToArray());

    /// <summary>Total monster value still unresolved (deck + room) — the "danger left" the meter subtracts.</summary>
    public int RemainingMonsterValue => ScoundrelDeck.MonsterValue(_deck) + ScoundrelDeck.MonsterValue(_room);

    /// <summary>The live score meter: health minus the monster value still in the dungeon. Runs from about
    /// −208 (fresh) up to +20 (cleared at full health). This is what the ante pays out on. Monotonically
    /// non-decreasing across a run.</summary>
    public int Score => Health - RemainingMonsterValue;

    /// <summary>Whether the room can be avoided right now: a full 4-card room, and not straight after an
    /// avoid (you may not duck two rooms in a row).</summary>
    public bool CanAvoid => State == RunState.InProgress && _room.Count == 4 && !_avoidedLast && _resolvedThisTurn == 0;

    /// <summary>Whether a potion has already been drunk this turn (a second one this turn is wasted).</summary>
    public bool PotionUsedThisTurn => _potionUsedThisTurn;

    /// <summary>The best straight slain on a single weapon so far (updated when a weapon is replaced and at
    /// run end). Read by the Weapon Straight side bet.</summary>
    public StraightResult BestStraight
    {
        get
        {
            // fold in the still-equipped weapon's straight without disturbing state
            var live = EvaluateStraight(_weaponSlainSet);
            return Better(_bestStraight, live);
        }
    }

    // ---- run lifecycle -------------------------------------------------------

    /// <summary>Shuffle a fresh dungeon and deal the opening room. Resets all state.</summary>
    public void StartRun()
    {
        _deck.Clear();
        _deck.AddRange(ScoundrelDeck.Shuffled(_rng));
        _room.Clear();
        Health = MaxHealth;
        _weaponValue = 0; _weaponLastSlain = null; _weaponSlain.Clear(); _weaponSlainSet.Clear();
        _avoidedLast = false; _potionUsedThisTurn = false; _resolvedThisTurn = 0;
        RoomsEntered = 0;
        _bestStraight = StraightResult.None;
        State = RunState.InProgress;
        DealRoom();
    }

    /// <summary>Test hook: start a run from an exact, unshuffled dungeon (index 0 = top of the deck, so the
    /// first four cards form the opening room). Lets the gate tests drive scripted scenarios.</summary>
    internal void StartRunWithDeck(IEnumerable<ScoundrelCard> deck)
    {
        _deck.Clear();
        _deck.AddRange(deck);
        _room.Clear();
        Health = MaxHealth;
        _weaponValue = 0; _weaponLastSlain = null; _weaponSlain.Clear(); _weaponSlainSet.Clear();
        _avoidedLast = false; _potionUsedThisTurn = false; _resolvedThisTurn = 0;
        RoomsEntered = 0;
        _bestStraight = StraightResult.None;
        State = RunState.InProgress;
        DealRoom();
    }

    /// <summary>Fill the room up to four cards from the top of the deck and begin a turn.</summary>
    private void DealRoom()
    {
        while (_room.Count < 4 && _deck.Count > 0)
        {
            _room.Add(_deck[0]);
            _deck.RemoveAt(0);
        }
        _roomStartCount = _room.Count;
        _resolvedThisTurn = 0;
        _potionUsedThisTurn = false;
        if (_room.Count > 0) RoomsEntered++;

        // deck and room both empty → the dungeon is cleared (survived)
        if (_room.Count == 0) State = RunState.Won;
    }

    /// <summary>Avoid the current room: scoop all four cards to the bottom of the deck and deal a fresh room.
    /// Only legal when <see cref="CanAvoid"/>.</summary>
    public void Avoid()
    {
        if (!CanAvoid) throw new InvalidOperationException("You can't avoid this room.");
        _deck.AddRange(_room);       // to the bottom, in order
        _room.Clear();
        _avoidedLast = true;
        // RoomsEntered was counted when the avoided room was dealt; the replacement counts again.
        DealRoom();
    }

    /// <summary>Whether the equipped weapon may be used on this monster right now: a weapon must be equipped,
    /// and (once it has slain something) the monster must be no larger than the last monster it slew.</summary>
    public bool CanUseWeaponOn(ScoundrelCard monster)
        => monster.IsMonster && _weaponValue > 0 && (_weaponLastSlain is null || monster.Value <= _weaponLastSlain);

    /// <summary>Face one card from the room. For a monster, <paramref name="useWeapon"/> chooses weapon vs
    /// barehanded (ignored for weapons/potions). Applies the card's effect, removes it from the room, and —
    /// once three cards of a full room are faced — carries the fourth into a freshly dealt room.</summary>
    public void Resolve(ScoundrelCard card, bool useWeapon = false)
    {
        if (State != RunState.InProgress) throw new InvalidOperationException("No run in progress.");
        int idx = _room.IndexOf(card);
        if (idx < 0) throw new InvalidOperationException("That card is not in the current room.");
        if (!CanResolveMore) throw new InvalidOperationException("This turn is complete — the last card carries over.");

        switch (card.Kind)
        {
            case ScoundrelKind.Weapon: EquipWeapon(card.Value); break;
            case ScoundrelKind.Potion: DrinkPotion(card.Value); break;
            case ScoundrelKind.Monster: FightMonster(card.Value, useWeapon); break;
        }

        _room.RemoveAt(idx);
        _resolvedThisTurn++;

        if (Health <= 0)
        {
            Health = 0;
            FinalizeCurrentWeaponStraight();
            State = RunState.Dead;
            return;
        }

        AdvanceTurnIfComplete();
    }

    /// <summary>True while there are still cards this turn the player must face. In a full 4-card room you
    /// face exactly 3 (the fourth carries); in a short end-of-deck room you face all of them.</summary>
    public bool CanResolveMore
    {
        get
        {
            if (State != RunState.InProgress) return false;
            int mustFace = _roomStartCount == 4 ? 3 : _roomStartCount;
            return _resolvedThisTurn < mustFace && _room.Count > 0;
        }
    }

    private void AdvanceTurnIfComplete()
    {
        int mustFace = _roomStartCount == 4 ? 3 : _roomStartCount;
        if (_resolvedThisTurn < mustFace) return;   // still cards to face this turn

        _avoidedLast = false;   // a faced room clears the "no two avoids in a row" lock
        DealRoom();             // carries the remaining card(s) and refills; may set Won
        if (State == RunState.Won) FinalizeCurrentWeaponStraight();
    }

    // ---- card effects --------------------------------------------------------

    private void EquipWeapon(int value)
    {
        // binding: the old weapon (and everything slain on it) is discarded. Bank its straight first.
        FinalizeCurrentWeaponStraight();
        _weaponValue = value;
        _weaponLastSlain = null;
        _weaponSlain.Clear();
        _weaponSlainSet.Clear();
    }

    private void DrinkPotion(int value)
    {
        if (_potionUsedThisTurn) return;              // only the first potion each turn heals
        Health = Math.Min(MaxHealth, Health + value);
        _potionUsedThisTurn = true;
    }

    private void FightMonster(int value, bool useWeapon)
    {
        if (useWeapon && CanUseWeaponOn(new ScoundrelCard(ScoundrelKind.Monster, value, 'C')))
        {
            Health -= Math.Max(0, value - _weaponValue);
            _weaponLastSlain = value;
            _weaponSlain.Add(value);
            _weaponSlainSet.Add(value);
        }
        else
        {
            Health -= value;   // barehanded (or forced, if the weapon can't take it)
        }
    }

    // ---- weapon straight tracking --------------------------------------------

    private void FinalizeCurrentWeaponStraight()
    {
        _bestStraight = Better(_bestStraight, EvaluateStraight(_weaponSlainSet));
    }

    /// <summary>The longest run of consecutive monster values in a set, and whether it contains the full
    /// 10-J-Q-K-A face straight.</summary>
    internal static StraightResult EvaluateStraight(IReadOnlyCollection<int> values)
    {
        if (values.Count == 0) return StraightResult.None;
        var sorted = values.Distinct().OrderBy(v => v).ToList();
        int best = 1, run = 1;
        for (int i = 1; i < sorted.Count; i++)
        {
            run = sorted[i] == sorted[i - 1] + 1 ? run + 1 : 1;
            if (run > best) best = run;
        }
        bool face = new[] { 10, 11, 12, 13, 14 }.All(values.Contains);
        return new StraightResult(best, face);
    }

    private static StraightResult Better(StraightResult a, StraightResult b)
        => ScoundrelPayout.WeaponStraightToOne(b) > ScoundrelPayout.WeaponStraightToOne(a) ? b : a;
}
