using Casino.Core;

namespace Casino.Manager;

internal static class Names
{
    private static readonly string[] First =
    [
        "Alex", "Robin", "Sam", "Kim", "Jamie", "Noor", "Mika", "Toni", "Charlie", "Dana", "Eli", "Frankie", "Gale", "Harper", "Inez", "Jules",
        "Kai", "Lee", "Morgan", "Nico", "Oakley", "Pat", "Quinn", "Remy", "Sasha", "Taylor", "Uma", "Val", "Wren", "Yuki", "Zoe", "Ada",
        "Bruno", "Carla", "Diego", "Elena", "Femi", "Greta", "Hugo", "Iris", "Jonas", "Keiko", "Luis", "Mara", "Nils", "Olga", "Pedro", "Rosa",
        "Stefan", "Tara", "Viktor", "Wanda", "Amir", "Bella", "Cyrus", "Dora", "Emil", "Farah", "Gus", "Hanna", "Ivan", "Joan", "Karl", "Lena",
    ];
    private static readonly string[] Last =
    [
        "Adler", "Bishop", "Castillo", "Dunn", "Ekberg", "Fontaine", "Grant", "Hale", "Ibarra", "Jensen", "Kowalski", "Lang", "Moreno", "Novak",
        "Okafor", "Park", "Quist", "Rossi", "Sato", "Tanaka", "Ulrich", "Vance", "Weber", "Young", "Zeller", "Brook", "Chen", "Diaz", "Flores", "Marsh",
    ];

    public static string Guest(IRng rng) => rng.Pick(First) + " " + rng.Pick(Last)[0] + ".";
    public static string Staff(IRng rng) => rng.Pick(First) + " " + rng.Pick(Last);
}
