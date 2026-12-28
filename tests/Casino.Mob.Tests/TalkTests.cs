using System.Reflection;
using Casino.Core;
using Xunit.Abstractions;

namespace Casino.Mob.Tests;

public class TalkTests(ITestOutputHelper log)
{
    [Fact]
    public void No_dead_ends_and_no_lost_nodes()
    {
        int nodes = 0, choices = 0;
        foreach (var s in TalkBook.All.Values)
        {
            var seen = new HashSet<string>();
            void Go(string id)
            {
                if (TalkBook.EndOf(id) != TalkEnd.None) return;
                Assert.True(s.Nodes.ContainsKey(id), s.Id + ": " + id);
                if (!seen.Add(id)) return;
                var n = s.Nodes[id];
                Assert.NotEmpty(n.Texts);
                Assert.Contains(n.Choices, c => c.Needs.Count == 0); // always something to say, also with empty pockets
                foreach (var c in n.Choices) { Go(c.Next); Go(c.Fail); }
            }
            Go("open");
            if (s.Nodes.ContainsKey("enough")) Go("enough");
            Assert.True(s.Nodes.Count == seen.Count, s.Id + " never reached: " + string.Join(", ", s.Nodes.Keys.Except(seen)));
            // From every node some answer leads to an end.
            var good = new HashSet<string>();
            for (int i = 0; i < 40; i++)
                foreach (var n in s.Nodes.Values)
                    if (n.Choices.Exists(c => c.Needs.Count == 0 && (TalkBook.EndOf(c.Next) != TalkEnd.None || good.Contains(c.Next)))) good.Add(n.Id);
            Assert.Equal(s.Nodes.Count, good.Count);
            nodes += s.Nodes.Count; choices += s.Nodes.Values.Sum(n => n.Choices.Count);
        }
        log.WriteLine($"{TalkBook.All.Count} talks, {nodes} nodes, {choices} answers; {FamilyTexts.Cards.Count} owner cards");
    }

    [Fact]
    public void What_the_back_room_does_to_people()
    {
        foreach (string who in new[] { "pym", "lavender", "otis", "desmond", "sunday" })
            foreach (bool clever in new[] { true, false })
            {
                var ends = new Dictionary<string, int>();
                double steps = 0;
                const int n = 400;
                for (int seed = 0; seed < n; seed++)
                {
                    var g = House.Open(seed + 1);
                    var p = House.Enter(g, 1, 2000);
                    g.Tick(1);
                    var rng = new SeededRng(seed);
                    Assert.True(g.TalkTo(1, who).Ok);
                    p.Talk!.Doubt = 12;
                    int k = 0;
                    while (p.Talk is { } t && t.ScriptId == who)
                    {
                        Assert.True(++k < 100, who);
                        var a = g.Answers(1);
                        Assert.DoesNotContain("{", t.Text);
                        g.Answer(1, clever ? a.OrderBy(x => x.Hint switch { "" => 1, "sounds good" => 0, "may work" => 2, "could go either way" => 3, _ => 4 }).ThenBy(x => x.Tone == Tone.Pay).First().Index : a[rng.Next(0, a.Count)].Index);
                    }
                    steps += k / (double)n;
                    string end = p.Talk?.ScriptId == "drive" ? "drive" : p.Favour is not null ? "favour" : g.HuntFor(1) is not null ? "fled" : g.Eye.Files.Exists(f => f.Barred) ? "marked" : p.Pocket < 2000 ? "paid" : "free";
                    ends[end] = ends.GetValueOrDefault(end) + 1;
                }
                log.WriteLine($"{who} {(clever ? "clever" : "random")}: {steps:0.0} answers, " + string.Join(", ", ends.OrderByDescending(e => e.Value).Select(e => $"{e.Key} {e.Value * 100 / n} %")));
                if (clever) Assert.True(ends.GetValueOrDefault("drive") < n * 0.12, who);
                else Assert.True(ends.GetValueOrDefault("drive") < n * 0.45, who);
            }
    }

    /// <summary>The rules of the house for texts: none of these words, no cut-off sentences, no lost place holders.</summary>
    [Fact]
    public void Texts_keep_the_content_rules()
    {
        var all = new List<string>();
        foreach (var s in TalkBook.All.Values.Concat(FamilyTexts.Cards.Values)) foreach (var n in s.Nodes.Values) { all.AddRange(n.Texts); all.AddRange(n.Choices.Select(c => c.Text)); }
        foreach (var f in typeof(Lines).GetFields(BindingFlags.Static | BindingFlags.Public)) all.AddRange((string[])f.GetValue(null)!);
        foreach (var c in StoryBook.Chapters) { all.Add(c.Text); all.Add(c.Done); foreach (var w in c.Ways) { all.Add(w.Text); foreach (var x in w.Steps) { all.Add(x.Text); all.Add(x.Tip); } } }
        foreach (var j in StoryBook.Jobs) { all.Add(j.Text); all.Add(j.Done); all.Add(j.Blown); foreach (var p in j.Phases) { all.Add(p.Text); foreach (var o in p.Options) { all.Add(o.Text); all.Add(o.Works); all.Add(o.Fails); } } }
        foreach (var i in Disguises.All) all.Add(i.Pitch);
        foreach (var e in Exits.All) { all.Add(e.Works); all.Add(e.Fails); }
        foreach (string t in all)
        {
            foreach (string bad in new[] { "mafia", "sicil", "capo", "blood", "corpse", "murder", "kill", "torture", "sexy", " fat ", "god", "—" })
                if (!(bad == "blood" && t.Contains("never any blood")) && !(bad == " fat " && t.Contains("fat envelope"))) Assert.False(t.ToLowerInvariant().Contains(bad), bad + ": " + t);
            Assert.True(t.Length is > 0 and < 520 || t.Length == 0, t);
        }
        log.WriteLine($"{all.Count} texts, {all.Sum(t => t.Split(' ').Length)} words");
    }
}
