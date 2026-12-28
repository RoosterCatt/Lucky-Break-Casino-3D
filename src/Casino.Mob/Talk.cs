using System.Globalization;
using Casino.Core;

namespace Casino.Mob;

public enum Tone { Polite, Joke, Lie, Beg, Pay, Name, Offer, Rude, Run, Silent, Truth }

/// <summary>How a talk ended.</summary>
public enum TalkEnd { None, Free, Paid, Marked, Favour, SecondChance, Fled, Drive, Buried, Over }

/// <summary>One command of a script: "belief +10", "pay 50%", "if money 500".</summary>
public sealed record Fx(string Verb, double Value, bool Percent, string Word);

public sealed class TalkChoice
{
    public Tone Tone { get; init; }
    public string Text { get; init; } = "";
    /// <summary>Chance in percent before character and mood count; 100 = always works.</summary>
    public int Chance { get; init; } = 100;
    public string Next { get; init; } = "";
    public string Fail { get; init; } = "";
    public List<Fx> Needs { get; init; } = [];
    public List<Fx> Effects { get; init; } = [];
}

public sealed class TalkNode
{
    public string Id { get; init; } = "";
    /// <summary>Different wordings of the same thing.</summary>
    public List<string> Texts { get; } = [];
    public List<Fx> Effects { get; } = [];
    public List<TalkChoice> Choices { get; } = [];
}

public sealed class TalkScript
{
    public string Id { get; init; } = "";
    public string Speaker { get; init; } = "";
    /// <summary>What this character likes to hear, in points of chance.</summary>
    public Dictionary<Tone, int> Likes { get; } = [];
    public Dictionary<string, TalkNode> Nodes { get; } = [];
}

/// <summary>
/// Reads the talk scripts. A script is plain text:
/// <code>
/// # id | Speaker | likes Joke 15, Beg -10
/// == node
/// What is said.
/// ~ The same, said differently.
/// ! belief +5; pay 50%
/// * [Lie 55] What you answer. {if money 500; patience -10} -> node if it works | node if not
/// </code>
/// Targets with "!" end the talk: !free !paid !marked !favour !chance !fled !drive !buried !over.
/// </summary>
public static class TalkBook
{
    public static readonly IReadOnlyDictionary<string, TalkScript> All = Read(BackRoomTexts.Script, EncounterTexts.Script);

    internal static Dictionary<string, TalkScript> Read(params string[] sources)
    {
        var all = new Dictionary<string, TalkScript>();
        TalkScript? script = null;
        TalkNode? node = null;
        foreach (string source in sources)
            foreach (string raw in source.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("//", StringComparison.Ordinal)) continue;
                if (line[0] == '#')
                {
                    var parts = line.Substring(1).Split('|');
                    script = new TalkScript { Id = parts[0].Trim(), Speaker = parts[1].Trim() };
                    if (parts.Length > 2)
                        foreach (string like in parts[2].Replace("likes", "").Split(','))
                        {
                            var words = like.Trim().Split(' ');
                            script.Likes[(Tone)Enum.Parse(typeof(Tone), words[0])] = int.Parse(words[1], CultureInfo.InvariantCulture);
                        }
                    all.Add(script.Id, script);
                }
                else if (line.StartsWith("==", StringComparison.Ordinal))
                {
                    node = new TalkNode { Id = line.Substring(2).Trim() };
                    script!.Nodes.Add(node.Id, node);
                }
                else if (line[0] == '!') node!.Effects.AddRange(Parse(line.Substring(1)));
                else if (line[0] == '*') node!.Choices.Add(ReadChoice(line));
                else node!.Texts.Add(line[0] == '~' ? line.Substring(1).Trim() : line);
            }
        return all;
    }

    private static TalkChoice ReadChoice(string line)
    {
        int open = line.IndexOf('['), close = line.IndexOf(']'), arrow = line.LastIndexOf("->", StringComparison.Ordinal);
        if (open < 0 || close < 0 || arrow < 0) throw new FormatException("Bad choice: " + line);
        var head = line.Substring(open + 1, close - open - 1).Split(' ');
        string text = line.Substring(close + 1, arrow - close - 1).Trim();
        List<Fx> needs = [], effects = [];
        int brace = text.LastIndexOf('{');
        if (brace >= 0 && text.EndsWith("}", StringComparison.Ordinal))
        {
            foreach (var fx in Parse(text.Substring(brace + 1, text.Length - brace - 2))) (fx.Verb.StartsWith("if", StringComparison.Ordinal) ? needs : effects).Add(fx);
            text = text.Substring(0, brace).Trim();
        }
        var targets = line.Substring(arrow + 2).Split('|');
        return new TalkChoice
        {
            Tone = (Tone)Enum.Parse(typeof(Tone), head[0]), Chance = head.Length > 1 ? int.Parse(head[1], CultureInfo.InvariantCulture) : 100,
            Text = text, Needs = needs, Effects = effects, Next = targets[0].Trim(), Fail = targets.Length > 1 ? targets[1].Trim() : targets[0].Trim(),
        };
    }

    private static List<Fx> Parse(string text)
    {
        var list = new List<Fx>();
        foreach (string part in text.Split(';'))
        {
            var words = part.Trim().Split(' ');
            if (words[0].Length == 0) continue;
            int at = 1;
            string verb = words[0];
            if (verb == "if") verb = "if " + words[at++];
            string rest = at < words.Length ? words[at] : "";
            bool percent = rest.EndsWith("%", StringComparison.Ordinal);
            bool number = double.TryParse(rest.TrimEnd('%'), NumberStyles.Float, CultureInfo.InvariantCulture, out double value);
            list.Add(new Fx(verb, value, percent, number ? "" : rest));
        }
        return list;
    }

    internal static TalkEnd EndOf(string target) => target switch
    {
        "!free" => TalkEnd.Free, "!paid" => TalkEnd.Paid, "!marked" => TalkEnd.Marked, "!favour" => TalkEnd.Favour, "!chance" => TalkEnd.SecondChance,
        "!fled" => TalkEnd.Fled, "!drive" => TalkEnd.Drive, "!buried" => TalkEnd.Buried, "!over" => TalkEnd.Over, _ => TalkEnd.None,
    };
}

/// <summary>A talk that is going on. Plain data for the save; the texts come from the script.</summary>
public sealed class TalkState
{
    public string ScriptId { get; internal set; } = "";
    public string NodeId { get; internal set; } = "open";
    /// <summary>What the speaker says now, names and sums filled in.</summary>
    public string Text { get; internal set; } = "";
    /// <summary>0..100. At 0 the speaker has had enough.</summary>
    public double Patience { get; internal set; } = 60;
    /// <summary>0..100: how much of it is believed.</summary>
    public double Belief { get; internal set; } = 40;
    /// <summary>How many points harder everything is than it is written.</summary>
    internal double Doubt { get; set; }
    public string Speaker => TalkBook.All[ScriptId].Speaker;
    internal TalkNode Node => TalkBook.All[ScriptId].Nodes[NodeId];
}

/// <summary>An answer that can be given now.</summary>
/// <param name="Hint">How good the chances look, in words; "" for a sure thing.</param>
public sealed record TalkOption(int Index, Tone Tone, string Text, string Hint);
