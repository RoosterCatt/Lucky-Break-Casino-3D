using System;
using System.Collections.Generic;
using System.Linq;

namespace Lbc.Meet
{
    public enum Size { Remark, Scene, Big }
    public enum StepKind { Say, Do, If, Chance, Go }

    /// <summary>One line of a script: somebody speaks, something happens, or a jump.</summary>
    public sealed class Step { public StepKind Kind; public string Who, To, Cond; public string[] Text, Args; public int Percent, Line; }
    /// <summary>An answer the player can give.</summary>
    public sealed class Reply { public string Tone, To, Cond, Pay; public string[] Text; public int Line; }
    public sealed class Node { public string Name; public readonly List<Step> Steps = new List<Step>(); public readonly List<Reply> Replies = new List<Reply>(); public string Silent; }
    /// <summary>One encounter, read from text. The way to write them stands at the top of Lines1.cs.</summary>
    public sealed class Tale
    {
        public string Id, Theme; public Size Size; public float Weight = 1, Pause; public bool Seat, Again, Story; public List<string[]> When = new List<string[]>(); public List<(string role, string how)> Cast = new List<(string, string)>(); public readonly Dictionary<string, Node> Nodes = new Dictionary<string, Node>(); public string First;
    }

    /// <summary>Reads the encounter texts.</summary>
    public static class Script
    {
        public static readonly List<string> Mistakes = new List<string>();
        private static string[] Alt(string s) => s.Split(new[] { " / " }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).ToArray();

        public static Dictionary<string, Tale> Read(params string[] sources)
        {
            Mistakes.Clear(); var all = new Dictionary<string, Tale>(); foreach (string src in sources)
            {
                Tale t = null; Node n = null; int no = 0; foreach (string raw in src.Replace("\r", "").Split('\n'))
                {
                    no++; string s = raw.Trim(); if (s.Length == 0 || s[0] == '#') continue; void Bad(string why) => Mistakes.Add($"{t?.Id} line {no}: {why}: {s}");
                    if (s.StartsWith("===")) { t = Head(s.Substring(3)); n = null; if (all.ContainsKey(t.Id)) Bad("id twice"); all[t.Id] = t; continue; }
                    if (t == null) { Bad("no head"); continue; }
                    if (s.EndsWith(":") && s.IndexOf(' ') < 0) { n = new Node { Name = s.TrimEnd(':') }; if (t.Nodes.ContainsKey(n.Name)) Bad("node twice"); t.Nodes[n.Name] = n; t.First ??= n.Name; continue; }
                    if (n == null) { n = new Node { Name = "start" }; t.Nodes[n.Name] = n; t.First = "start"; }
                    if (s[0] == '>')
                    { // > Tone [if cond] [pay m] | text / text -> node
                        int bar = s.IndexOf('|'), to = s.LastIndexOf("->", StringComparison.Ordinal); if (bar < 0 || to < bar) { Bad("reply"); continue; } var r = new Reply { Line = no, To = s.Substring(to + 2).Trim(), Text = Alt(s.Substring(bar + 1, to - bar - 1)) }; string head = s.Substring(1, bar - 1).Trim(); foreach (var part in head.Split('[')) { var p = part.Trim().TrimEnd(']'); if (p.StartsWith("if ")) r.Cond = p.Substring(3).Trim(); else if (p.StartsWith("pay ")) r.Pay = p.Substring(4).Trim(); else r.Tone = p; } n.Replies.Add(r); continue;
                    }
                    if (n.Replies.Count > 0 && s[0] != '~') { Bad("after the replies"); continue; }
                    if (s[0] == '~') { n.Silent = s.Substring(1).Replace("->", "").Trim(); continue; }
                    var st = new Step { Line = no }; n.Steps.Add(st);
                    if (s.StartsWith("->")) { st.Kind = StepKind.Go; st.To = s.Substring(2).Trim(); }
                    else if (s[0] == '?') { int to = s.IndexOf("->", StringComparison.Ordinal); if (to < 0) { Bad("jump"); continue; } st.Kind = StepKind.If; st.Cond = s.Substring(1, to - 1).Trim(); st.To = s.Substring(to + 2).Trim(); }
                    else if (s[0] == '%') { int to = s.IndexOf("->", StringComparison.Ordinal); if (to < 0 || !int.TryParse(s.Substring(1, to - 1).Trim(), out st.Percent)) { Bad("chance"); continue; } st.Kind = StepKind.Chance; st.To = s.Substring(to + 2).Trim(); }
                    else if (s[0] == '*') { st.Kind = StepKind.Do; st.Args = s.Substring(1).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); }
                    else { int c = s.IndexOf(':'); if (c < 1 || c > 2) { Bad("what is this"); n.Steps.Remove(st); continue; } st.Kind = StepKind.Say; st.Who = s.Substring(0, c); st.Text = Alt(s.Substring(c + 1)); }
                }
            }
            return all;
        }
        // === id | theme | small|scene|big | when a+b, c | A=near B=mate | w2 pause300 seat again story
        private static Tale Head(string s)
        {
            var p = s.Split('|').Select(x => x.Trim()).ToArray(); var t = new Tale { Id = p[0], Theme = p[1], Size = p[2] == "small" ? Size.Remark : p[2] == "big" ? Size.Big : Size.Scene }; t.When = p[3].Split(',').Select(x => x.Trim().Split('+')).ToList();
            foreach (var c in p[4].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)) { int e = c.IndexOf('='); t.Cast.Add((c.Substring(0, e), c.Substring(e + 1))); }
            if (p.Length > 5) foreach (var o in p[5].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)) { if (o == "seat") t.Seat = true; else if (o == "again") t.Again = true; else if (o == "story") t.Story = true; else if (o.StartsWith("pause")) t.Pause = float.Parse(o.Substring(5)); else if (o[0] == 'w') t.Weight = float.Parse(o.Substring(1), System.Globalization.CultureInfo.InvariantCulture); }
            return t;
        }
    }
}
