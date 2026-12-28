using System.Text;

namespace Casino.Mob;

/// <summary>Somebody near enough to hear. One of the two numbers is 0: an observer of the house, or a guest of the app.</summary>
public readonly record struct Ear(int Observer, int Guest, double Distance);

/// <summary>What a player can say after somebody has heard it.</summary>
public enum Excuse { Joke, Story, Drink, Quiet }

/// <summary>Somebody has heard something and is making up their mind.</summary>
public sealed class Whisper
{
    public int Player { get; internal set; }
    public int Observer { get; internal set; }
    public int Guest { get; internal set; }
    public string Name { get; internal set; } = "";
    /// <summary>1 odd, 2 bad, 3 very bad</summary>
    public int Serious { get; internal set; }
    /// <summary>Minutes left to answer or to walk off.</summary>
    public double Left { get; internal set; }
    public string Text { get; internal set; } = "";
    internal List<int> With { get; set; } = [];
}

/// <summary>It was reported. The app gives it to <see cref="Security.Saw"/> with <see cref="Offence.Report"/>.</summary>
public sealed class TalkReport
{
    public int Number { get; internal set; }
    public int Player { get; internal set; }
    public int Serious { get; internal set; }
    public string By { get; internal set; } = "";
}

/// <summary>
/// Words that a casino does not like to hear. <see cref="Voice"/> is the list for a program that listens to speech, <see cref="Check"/> reads
/// the written chat. Single words like "count", "cheat" or "bet" are never enough.
/// </summary>
public static class Phrases
{
    public const double GuestReach = 4, StaffReach = 6;

    /// <summary>Phrase and how serious it is. Written as spoken: small letters, no signs.</summary>
    public static readonly IReadOnlyList<(string Phrase, int Serious)> Voice =
    [
        ("true count", 3), ("running count", 3), ("card counting", 3), ("card counter", 3), ("counting cards", 3), ("count cards", 3), ("count the cards", 3), ("counting the cards", 3), ("we are cheating", 3),
        ("cheat the casino", 3), ("cheat the house", 3), ("cheat the dealer", 3), ("mark the cards", 3), ("marked cards", 3), ("switch the dice", 3), ("loaded dice", 3), ("beat the shoe", 2),
        ("the count is", 2), ("count is plus", 3), ("count is minus", 3), ("count is high", 3), ("count is low", 2), ("count is good", 2), ("count is up", 2), ("count is hot", 3), ("what is the count", 2), ("whats the count", 2), ("lose the count", 2), ("lost the count", 2),
        ("bet big now", 2), ("come bet big", 3), ("come and bet big", 3), ("bet big here", 3), ("bet the maximum now", 2), ("hot shoe", 2), ("shoe is hot", 2), ("deck is hot", 2), ("table is hot", 1), ("shoe is good", 2), ("shoe is cold", 2), ("deck is cold", 2),
        ("give the signal", 2), ("watch my signal", 2), ("new signal", 1), ("change the code", 1), ("big player", 1), ("back counting", 3), ("we are a team", 1), ("our bankroll", 1), ("lots of tens left", 3), ("tens are due", 2), ("act like we do not know each other", 2), ("pretend you do not know me", 2),
    ];

    /// <summary>Found inside one of these, a phrase means nothing.</summary>
    private static readonly string[] Harmless =
    [
        "the count is dracula", "count is over", "the count is a vampire", "body count is", "calorie count is", "word count is", "the head count is", "head count is", "blood count is", "step count is", "vote count is", "like count is", "follower count is", "view count is",
        "bet big now that", "true count of", "big player on the team", "big players",
    ];

    private static readonly Dictionary<string, string> Long = new()
    {
        ["whats"] = "what is", ["were"] = "we are", ["dont"] = "do not", ["im"] = "i am", ["counts"] = "count is", ["shoes"] = "shoe is", ["decks"] = "deck is", ["tables"] = "table is", ["cheatin"] = "cheating", ["countin"] = "counting",
    };

    /// <summary>0 = nothing; 1 to 3 = how serious. Capital letters, signs, extra spaces and "c0unt" do not hide anything.</summary>
    public static int Check(string text, out string phrase)
    {
        phrase = "";
        if (string.IsNullOrEmpty(text)) return 0;
        // An apostrophe tells "we're" from "were" and "count's" from "counts".
        string plain = Plain(text, false), open = Plain(text, true);
        int top = 0;
        foreach (string t in new[] { plain, open })
        {
            string s = t;
            foreach (string h in Harmless) s = s.Replace(" " + h + " ", " . ");
            foreach (var (p, n) in Voice) if (n > top && s.Contains(" " + p + " ", StringComparison.Ordinal)) { top = n; phrase = p; }
            // "count +4", "count: plus four"
            if (top < 3 && System.Text.RegularExpressions.Regex.IsMatch(s, " count (is |now |about )*(plus|minus) (one|two|three|four|five|six|seven|eight|nine|ten|[0-9]+) ")) { top = 3; phrase = "count is plus"; }
        }
        return top;
    }
    public static int Check(string text) => Check(text, out _);

    private static string Plain(string text, bool open)
    {
        var words = new List<string>(); var w = new StringBuilder(); bool mark = false;
        void End()
        {
            if (w.Length == 0) return;
            string x = w.ToString(); bool letters = false;
            foreach (char c in x) letters |= char.IsLetter(c);
            if (letters) x = x.Replace('0', 'o').Replace('1', 'i').Replace('3', 'e').Replace('4', 'a').Replace('5', 's');
            if (open && mark && Long.TryGetValue(x, out var l)) x = l; else if (x is "whats" or "dont" or "cheatin" or "countin") x = Long[x];
            words.Add(x); w.Clear(); mark = false;
        }
        for (int i = 0; i < text.Length && i < 500; i++)
        {
            char c = char.ToLowerInvariant(text[i]);
            if (c == '$') c = 's';
            if (c is '\'' or '\u2019') { if (w.Length > 0) mark = true; continue; }
            if (char.IsLetterOrDigit(c)) { w.Append(c); continue; }
            End();
            if (c == '+') words.Add("plus"); else if (c == '-' && i + 1 < text.Length && char.IsDigit(text[i + 1])) words.Add("minus"); else if (c is '.' or '!' or '?' or ';') words.Add(".");
        }
        End();
        return " " + string.Join(" ", words) + " ";
    }

    /// <summary>One guest in six is the sort of person who tells somebody. Always the same ones.</summary>
    public static bool Reports(int guest) { uint x = (uint)guest * 2654435761u; x ^= x >> 15; x *= 2246822519u; x ^= x >> 13; return x % 6 == 0; }
}
