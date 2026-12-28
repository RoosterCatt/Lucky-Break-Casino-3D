using System.Text.RegularExpressions;
using Lbc.Meet;

int bad = 0; void Bad(string s) { bad++; Console.WriteLine("BAD " + s); }
var tales = Lines.All(); foreach (var m in Script.Mistakes) Bad(m); var common = tales["common"]; var real = tales.Values.Where(t => t.Id != "common").ToList();

// ---- 1. the texts: every way leads on, no word missing, no line twice
var lines = new Dictionary<string, string>(); int replies = 0, playerLines = 0; var ends = new HashSet<string> { "end" };
foreach (var t in tales.Values)
{
    var reach = new HashSet<string>(); var go = new Stack<string>(); go.Push(t.First); foreach (var n in t.Nodes.Keys) if (n == "away" || t == common) go.Push(n); bool Is(string n) => t.Nodes.ContainsKey(n) || common.Nodes.ContainsKey(n) || ends.Contains(n);
    while (go.Count > 0)
    {
        string n = go.Pop(); if (!reach.Add(n) || !t.Nodes.TryGetValue(n, out var node)) continue; void To(string x, int line) { if (!Is(x)) Bad($"{t.Id}.{n} line {line}: leads to nothing: {x}"); go.Push(x); }
        bool closed = false; foreach (var s in node.Steps)
        {
            if (closed) Bad($"{t.Id}.{n}: something after the last jump (line {s.Line})"); if (s.To != null) To(s.To, s.Line); if (s.Kind == StepKind.Go) closed = true; if (s.Kind == StepKind.Do && !Engine.Known.Contains(s.Args[0]) && !Engine.Own.Contains(s.Args[0])) Bad($"{t.Id}.{n}: unknown direction {s.Args[0]}");
            if (s.Kind == StepKind.Do && s.Args[0] == "fight") closed = true; if (s.Kind == StepKind.Do && s.Args[0] == "press") { To(s.Args[2], s.Line); To(s.Args[3], s.Line); closed = true; } if (s.Kind == StepKind.Do && s.Args[0] == "item") { To(s.Args[2], s.Line); To(s.Args[3], s.Line); closed = true; } if (s.Kind == StepKind.Do && s.Args[0] == "later" && !tales.ContainsKey(s.Args[2])) Bad($"{t.Id}: later {s.Args[2]} is missing");
            if (s.Kind == StepKind.Say) foreach (var x in s.Text) { if (lines.TryGetValue(x, out var o)) Bad($"line twice in {o} and {t.Id}: {x}"); lines[x] = t.Id; if (x.Length < 2) Bad($"{t.Id}: empty line"); if (x.Length > 235) Bad($"{t.Id}: too long ({x.Length}): {x}"); if (s.Who == "P") playerLines++; else if (t != common && !t.Cast.Any(c => c.role == s.Who) && !t.Nodes.Values.Any(q => q.Steps.Any(z => z.Kind == StepKind.Do && z.Args[0] == "call" && z.Args[1] == s.Who))) Bad($"{t.Id}: who is {s.Who}"); }
        }
        if (node.Replies.Count > 0) { if (closed) Bad($"{t.Id}.{n}: replies after a jump"); if (node.Silent == null) Bad($"{t.Id}.{n}: no way for silence"); else To(node.Silent, 0); if (node.Replies.Count is < 1 or > 4) Bad($"{t.Id}.{n}: {node.Replies.Count} replies"); foreach (var r in node.Replies) { To(r.To, r.Line); replies += r.Text.Length; if (r.Tone is not ("Polite" or "Joke" or "Rude" or "Threaten" or "Bribe" or "Lie" or "Ignore")) Bad($"{t.Id}: tone {r.Tone}"); foreach (var x in r.Text) if (x.Length > 92) Bad($"{t.Id}: reply too long: {x}"); } }
        else if (!closed && node.Steps.Count > 0) Bad($"{t.Id}.{n}: runs out without end");
    }
    foreach (var n in t.Nodes.Keys) if (!reach.Contains(n)) Bad($"{t.Id}: nobody gets to {n}");
}
foreach (var t in tales.Values.Where(t => t.When.Any(w => w.Contains("never")) && t != common)) if (!real.Any(o => o.Nodes.Values.Any(n => n.Steps.Any(s => s.Kind == StepKind.Do && s.Args[0] == "later" && s.Args[2] == t.Id)))) Bad($"{t.Id} is never started");
Console.WriteLine($"TEXT {real.Count} encounters: {real.Count(t => t.Size == Size.Remark)} small, {real.Count(t => t.Size == Size.Scene)} scenes, {real.Count(t => t.Size == Size.Big)} big; {real.Count(t => t.Story)} parts of stories; spoken lines {lines.Count - playerLines} by people + {playerLines} by the player + {replies} answers");
Console.WriteLine("TEXT by theme: " + string.Join(", ", real.GroupBy(t => t.Theme).Select(g => $"{g.Key} {g.Count()}")));

// ---- a small floor without Unity: people on spots, who come when called
if (args.Contains("dump")) { foreach (var l in lines.Keys) Console.WriteLine(l); return 0; }
var covered = new HashSet<string>(); int runs = 0; decimal booked = 0; var kinds = new Dictionary<string, int>();
Sim Make(int seed, decimal cash = 1000, int face = 0) => new Sim(tales, seed, cash, face, covered);
// ---- 2. every encounter, answers by turns until every node was reached (or 400 tries)
foreach (var t in real)
{
    var want = t.Nodes.Keys.Select(n => t.Id + "." + n).ToHashSet(); int tries = 0; while (tries < 400 && !want.IsSubsetOf(covered))
    {
        var s = Make(tries * 7919 + 13, tries % 5 == 4 ? 30 : 1000); s.R = new Random(tries); if (tries % 2 == 1) foreach (var k in s.Mem.Flags.Keys.ToList()) { } if (tries % 3 == 1) foreach (var n in t.Nodes.Values) foreach (var st in n.Steps) if (st.Cond?.StartsWith("flag:") == true) s.Mem.Flags[st.Cond[5..]] = 1; s.Mem.Warmth = tries % 4 == 2 ? 5 : tries % 4 == 3 ? -4 : 0; if (tries % 7 == 3) s.Fresh(); if (t.Seat && t.When.Any(w => w.Contains("felt") || w.Contains("table"))) s.P.Game = "roulette"; s.LikeAll(tries % 6 == 5 ? 4 : tries % 6 == 4 ? -4 : 0); if (tries % 7 == 6) { s.LikeAll(4); s.P.Face = 1; } if (tries % 8 == 7) s.WalkAt = 40 + tries % 90;
        if (t.Cast.Any(c => c.how is "pal")) s.LikeAll(4); if (t.Cast.Any(c => c.how is "foe")) s.LikeAll(-4); if (t.Cast.Any(c => c.how is "ghost")) { s.LikeAll(4); s.P.Face = 1; }
        s.Step(false); if (t.Id.StartsWith("bump.") && tries % 3 == 2) for (int k = 0; k < 3; k++) { s.E.Do(new Deed { What = "bump", Person = s.Someone(tries + 1) }); s.Step(false); s.E.Break(0); for (int q = 0; q < 12; q++) s.Step(false); s.Start = s.P.Balance; s.Sum = s.Forced = 0; } if (tries % 9 == 8) s.Mem.Evenings = 3; tries++; if (!s.E.Start(0, t.Id, t.When.Any(w => w.Any(x => x.StartsWith("p-") && x != "p-staff")) ? s.StaffFor(t) : t.Id == "talk.staff" ? 100 : s.Someone(tries))) { if (tries > 30) { Bad($"{t.Id} cannot be started"); break; } continue; }
        float len = s.Play(330); runs++; if (s.E.Talking(0)) Bad($"{t.Id} never ends"); if (len > 305) Bad($"{t.Id} took {len:0} s"); foreach (var e in s.E.Errors) Bad(e); if (s.Start + s.Sum != s.P.Balance) Bad($"{t.Id} money off by {s.P.Balance - s.Start - s.Sum}"); if (s.P.Balance < 0) Bad($"{t.Id} below zero"); if (s.Forced < -s.Start * .10m && s.Start >= 1000) Bad($"{t.Id} takes {-s.Forced} of {s.Start} without a choice"); if (s.Held.Count > 0) Bad($"{t.Id} did not let go of {string.Join(",", s.Held)}"); booked += s.Sum; foreach (var k in s.Kinds) kinds[k.Key] = kinds.GetValueOrDefault(k.Key) + k.Value; foreach (var x in s.Said) if (x.Contains('{') || x.Contains('}')) Bad($"{t.Id}: open bracket in: {x}");
    }
    want.ExceptWith(covered); if (want.Count > 0) Bad($"never seen in {tries} tries: {string.Join(", ", want)}");
}
Console.WriteLine($"PLAY {runs} runs of {real.Count} encounters, {covered.Count} nodes seen; suspicious acts reported: {string.Join(", ", kinds.OrderByDescending(k => k.Value).Take(20).Select(k => k.Key + " " + k.Value))}");

// ---- 3. evenings: how often does something happen, and are lines repeated while others are left
foreach (Engine.Level lv in new[] { Engine.Level.Quiet, Engine.Level.Normal, Engine.Level.Lively })
{
    int small = 0, mid = 0, big = 0, asked = 0, twice = 0; const int evenings = 20; var ids = new HashSet<string>(); var rep = new Dictionary<string, int>(); for (int i = 0; i < evenings; i++) { var s = Make(500 + i); s.E.Trouble = lv; s.R = new Random(i); s.Evening(3600); foreach (var l in s.E.Log) { ids.Add(l.id); if (l.asked) asked++; else if (l.size == Size.Remark) small++; else if (l.size == Size.Scene) mid++; else big++; } foreach (var g in s.Said.GroupBy(x => x).Where(g => g.Count() > 1)) rep[g.Key] = rep.GetValueOrDefault(g.Key) + 1; twice += s.Said.GroupBy(x => x).Count(g => g.Count() > 1 && g.Key.Length > 3); if (s.Start + s.Sum + s.Table != s.P.Balance) Bad("evening money"); foreach (var e in s.E.Errors) Bad(e); }
    Console.WriteLine($"EVENING {lv}: per hour {small / (float)evenings:0.0} remarks, {mid / (float)evenings:0.0} scenes, {big / (float)evenings:0.0} big, {asked / (float)evenings:0.0} set off by the player (few bumps); {ids.Count} different encounters in {evenings} evenings; lines heard twice an evening {twice / (float)evenings:0.0}"); if (args.Contains("twice")) Console.WriteLine(string.Join("\n", rep.OrderByDescending(x => x.Value).Take(14).Select(x => x.Value + " " + x.Key)));
}
// ---- 4. a second player steps in
{ var s = Make(5); s.Second(); s.Step(false); s.E.Start(0, "hover.look", s.Someone(1)); bool did = false; for (int i = 0; i < 600 && !did; i++) { s.Step(false); if (s.Ask != null) { s.E.Do(new Deed { What = "reply", Player = 1, Scene = s.AskScene, N = 0 }); s.Step(false); did = s.Last.Any(e => e.What == "say" && e.Player == 1); } } if (!did) Bad("the second player could not answer"); else Console.WriteLine("SECOND PLAYER may answer in a running quarrel: yes"); }
Console.WriteLine(bad == 0 ? "ALL GOOD" : bad + " PROBLEMS"); return bad == 0 ? 0 : 1;

sealed class Sim
{
    public Engine E; public Guest P = new Guest { Balance = 1000, Zone = "pit" }; Guest P2; public List<Body> B = new(); public Random R; public Memory Mem = new(); public Dictionary<string, int> Rep = new(); public decimal Start, Sum, Forced, Table; public HashSet<int> Held = new(); public List<string> Said = new(); public Dictionary<string, int> Kinds = new(); public List<Choice> Ask; public int AskScene, WalkAt = -1; float _wait; bool _press, _item, _fight; int _pick; public List<Ev> Last = new(); float _t;
    public Sim(Dictionary<string, Tale> tales, int seed, decimal cash, int face, HashSet<string> seen)
    {
        E = new Engine(tales, Lines.Regulars, new Random(seed)); E.NodeSeen = (a, b) => seen.Add(tales[a].Nodes.ContainsKey(b) ? a + "." + b : "common." + b); R = new Random(seed); P.Balance = Start = cash; P.Face = face; for (int i = 1; i <= 24; i++) B.Add(new Body { Id = i, Seed = seed + i * 31, Fem = i % 2 == 0, X = i % 6 * 1.7f - 4, Z = i / 6 * 1.8f - 3, Sit = i > 18 ? "roulette" : null, At = i > 18 ? "roulette" : null, Model = "m" });
        B.Add(new Body { Id = 100, Job = "guard", X = 3, Z = 3, Seed = 1 }); B.Add(new Body { Id = 101, Job = "boss", X = 5, Z = 3, Seed = 2 }); B.Add(new Body { Id = 102, Job = "waitress", X = 5, Z = 5, Seed = seed + 3 }); B.Add(new Body { Id = 103, Job = "dealer", X = 0, Z = 2, Seed = 4 }); B.Add(new Body { Id = 104, Job = "cashier", X = 2, Z = 6, Seed = 5 }); E.Join(P, Mem); foreach (var k in tales.Values.Where(t => t.Id != "common")) seen.Add(k.Id + "." + k.First);
    }
    public int Someone(int n) => n % 18 + 1; public int StaffFor(Tale t) { string j = t.When[0].First(x => x.StartsWith("p-"))[2..]; return B.First(b => b.Job == j).Id; }
    public void Second() { P2 = new Guest { No = 1, Balance = 500 }; E.Join(P2, new Memory()); }
    public void Fresh() { E.Do(new Deed { What = "round", N = 1, Amount = 60 }); E.Do(new Deed { What = "round", N = 1, Amount = 60 }); E.Do(new Deed { What = "round", N = 1, Amount = 60 }); }
    public void LikeAll(int by) { Mem.People.Clear(); if (by != 0) { foreach (var b in B.Where(b => b.Job == "guest")) Mem.People["g" + b.Seed] = new Memory.Known { Key = "g" + b.Seed, Name = "N", Model = "m", Seed = b.Seed, Like = by }; foreach (var r in Lines.Regulars) Mem.People[r.Key] = new Memory.Known { Key = r.Key, Name = r.Name, Model = r.Model, Seed = r.Seed, Like = by }; } }
    public float Play(float most) { float t = 0; int n = 0; while (E.Talking(0) && t < most) { if (n++ == WalkAt) { P.X += 40; } Step(true); t += .1f; } for (int i = 0; i < 3; i++) Step(true); return t; }
    public void Evening(float len) { for (float t = 0; t < len; t += .1f) { int i = (int)(t * 10); if (i % 3000 == 0) { P.Zone = new[] { "foyer", "pit", "slots", "bar", "lounge" }[R.Next(5)]; } if (i % 4200 == 1200) P.Game = "roulette"; if (i % 4200 == 3000) P.Game = null; if (P.Game != null && i % 350 == 0) { decimal net = R.Next(100) < 47 ? 20 : -20; if (R.Next(60) == 0) net = 400; Table += net; P.Balance += net; E.Do(new Deed { What = "round", N = net > 100 ? 2 : net > 0 ? 1 : 0, Amount = net }); } P.Round = P.Game != null && i % 350 > 220; if (P.Game == null && i % 1500 == 700) E.Do(new Deed { What = "bump", Person = Someone(R.Next(18)) }); Step(true); } }
    public void Step(bool answer)
    {
        var g = P2 == null ? new List<Guest> { P } : new List<Guest> { P, P2 }; Last = E.Tick(.1f, B, g).ToList(); _t += .1f; foreach (var e in Last)
            switch (e.What)
            {
                case "enter": B.Add(new Body { Id = e.Person, Seed = 9000 - e.Person, X = P.X + 3, Z = P.Z, Model = "m" }); break; case "hold": Held.Add(e.Person); break; case "free": case "leave": case "exit": Held.Remove(e.Person); if (e.What == "exit") B.RemoveAll(b => b.Id == e.Person); break; case "come": Held.Add(e.Person); var b = B.FirstOrDefault(x => x.Id == e.Person); if (b != null) { b.X = P.X + .8f; b.Z = P.Z + .8f; } break;
                case "money": Sum += e.Amount; if (e.Text is not ("Polite" or "Joke" or "Rude" or "Threaten" or "Bribe" or "Lie") && e.Amount < 0) Forced += e.Amount; break; case "say": Said.Add(e.Text); break; case "suspect": Kinds[e.Arg] = Kinds.GetValueOrDefault(e.Arg) + 1; break;
                case "ask": Ask = e.Choices; AskScene = e.Scene; _wait = .4f; break; case "asked": Ask = null; break; case "press": _press = e.Arg != "end"; AskScene = e.Scene; break; case "item": _item = e.Arg != "gone"; AskScene = e.Scene; _wait = 1; break; case "fight": _fight = e.Arg != "end"; AskScene = e.Scene; if (e.Arg == "start") _pick = R.Next(5); break;
            }
        if (!answer) return; _wait -= .1f; if (Ask != null && _wait < 0) { int n = R.Next(Ask.Count + 1); if (n < Ask.Count) E.Do(new Deed { What = "reply", Scene = AskScene, N = n }); else _wait = 99; }
        if (_press && R.Next(9) == 0) E.Do(new Deed { What = "press", Scene = AskScene }); if (_item && _wait < 0) { if (R.Next(100) < 70) E.Do(new Deed { What = "take", Scene = AskScene }); _wait = 99; } if (_fight) { if (_pick == 0 && R.Next(30) == 0) E.Do(new Deed { What = "fight", Scene = AskScene, N = 3 }); if (_pick is 1 or 2 && R.Next(6) == 0) E.Do(new Deed { What = "fight", Scene = AskScene, N = R.Next(3) }); if (_pick == 3 && R.Next(4) == 0) E.Do(new Deed { What = "fight", Scene = AskScene, N = 0 }); }
    }
}
