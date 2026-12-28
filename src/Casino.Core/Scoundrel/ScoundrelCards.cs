namespace Casino.Core.Scoundrel;

/// <summary>What a card does in the dungeon. Scoundrel repurposes a standard deck: the black suits are
/// monsters, diamonds are weapons, hearts are health potions.</summary>
public enum ScoundrelKind { Monster, Weapon, Potion }

/// <summary>
/// A single dungeon card. Value is the ordered rank (2..10, J=11, Q=12, K=13, A=14). Monsters run the
/// full 2..14 (black aces are the deadliest 14s); weapons and potions are 2..10 only, because the
/// Scoundrel setup removes the red face cards and red aces before play.
/// </summary>
public readonly record struct ScoundrelCard(ScoundrelKind Kind, int Value, char Suit)
{
    public bool IsMonster => Kind == ScoundrelKind.Monster;
    public bool IsWeapon => Kind == ScoundrelKind.Weapon;
    public bool IsPotion => Kind == ScoundrelKind.Potion;

    /// <summary>The rank as it reads on a card face.</summary>
    public string Rank => Value switch { 11 => "J", 12 => "Q", 13 => "K", 14 => "A", _ => Value.ToString() };

    /// <summary>The suit glyph: ♣/♠ monsters, ♦ weapon, ♥ potion.</summary>
    public string SuitGlyph => Suit switch { 'C' => "♣", 'S' => "♠", 'D' => "♦", 'H' => "♥", _ => "?" };

    /// <summary>A short face label like "K♠" or "7♦".</summary>
    public string Label => $"{Rank}{SuitGlyph}";

    public override string ToString() => Label;
}

/// <summary>
/// Builds the 44-card Scoundrel dungeon. From a standard 52-card deck, the setup removes the two Jokers
/// (never in a 52 anyway), the six red face cards (J/Q/K of ♥ and ♦) and the two red aces (A♥, A♦). What
/// remains: 26 monsters (♣ + ♠, values 2..14), 9 weapons (♦ 2..10) and 9 potions (♥ 2..10).
/// </summary>
public static class ScoundrelDeck
{
    public const int MonsterCount = 26;
    public const int WeaponCount = 9;
    public const int PotionCount = 9;
    public const int TotalCards = MonsterCount + WeaponCount + PotionCount; // 44

    /// <summary>The summed value of every monster in a fresh dungeon (two suits of 2..14 = 208). This is
    /// the deepest the score meter can theoretically start from (20 HP − 208).</summary>
    public static readonly int TotalMonsterValue = 2 * Enumerable.Range(2, 13).Sum(); // 2*(2..14) = 208

    /// <summary>A fresh, ordered dungeon (unshuffled).</summary>
    public static List<ScoundrelCard> Build()
    {
        var cards = new List<ScoundrelCard>(TotalCards);
        foreach (int v in Enumerable.Range(2, 13)) // 2..14
        {
            cards.Add(new ScoundrelCard(ScoundrelKind.Monster, v, 'C'));
            cards.Add(new ScoundrelCard(ScoundrelKind.Monster, v, 'S'));
        }
        foreach (int v in Enumerable.Range(2, 9)) // 2..10
        {
            cards.Add(new ScoundrelCard(ScoundrelKind.Weapon, v, 'D'));
            cards.Add(new ScoundrelCard(ScoundrelKind.Potion, v, 'H'));
        }
        return cards;
    }

    /// <summary>A shuffled dungeon using an unbiased Fisher–Yates over the injected RNG.</summary>
    public static List<ScoundrelCard> Shuffled(IRng rng)
    {
        ArgumentNullException.ThrowIfNull(rng);
        var cards = Build();
        for (int i = cards.Count - 1; i > 0; i--)
        {
            int j = rng.Next(0, i + 1);
            (cards[i], cards[j]) = (cards[j], cards[i]);
        }
        return cards;
    }

    /// <summary>The summed value of the monsters in a set of cards — the "danger left in the deck" that the
    /// score meter subtracts from health.</summary>
    public static int MonsterValue(IEnumerable<ScoundrelCard> cards)
        => cards.Where(c => c.IsMonster).Sum(c => c.Value);
}
