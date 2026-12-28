using System;
using System.Collections.Generic;
using System.Linq;

namespace Lbc.Meet
{
    // The encounter engine. It knows nothing of Unity, keyboard, camera, saved games or money: the floor hands in bodies, players and deeds,
    // and gets back a list of events. In multiplayer it runs on the host only; every deed carries the number of the player who acts.

    /// <summary>Somebody on the floor as the engine sees it. Negative ids are people the engine itself asked for.</summary>
    public sealed class Body { public int Id, Seed; public string Job = "guest", Sit, At, Model; public float X, Z, Vx, Vz, Yaw; public bool Fem, Free = true; }
    /// <summary>A player as the engine sees him. Stage is the mob's interest 1 to 5; Face changes with a disguise.</summary>
    public sealed class Guest { public int No, Stage = 1, Face; public float X, Z, Yaw, Speed; public decimal Balance; public string Game, Zone = ""; public bool Round, Away; /// <summary>The house talks to this player: whatever runs stands still until that is over.</summary>
        public bool Waits; }
    /// <summary>What a player did. What: reply, esc, press, fight, take, talk, bump, hover, stare, block, between, queue, seat, round, enter.</summary>
    public struct Deed { public int Player, Scene, N, Person; public string What, Arg; public decimal Amount; }
    public sealed class Choice { public string Tone, Text; public decimal Pay; public bool Can; internal Reply R; }
    /// <summary>What everybody can see or hear now. The floor shows it; "money" is booked by the player's own side.</summary>
    public sealed class Ev { public string What, Arg, Text, Who, Tone; public int Scene, Player, Person, N; public decimal Amount; public float T, X, Z; public List<Choice> Choices; public List<int> Seen; }

    /// <summary>How somebody is made, worked out from the seed.</summary>
    public sealed class Nature
    {
        public string Name; public int Temper, Humour, Nose, Pride, Drunk, Rich;
        private static readonly string[] F = { "Bev", "Carol", "Dot", "Gwen", "Hattie", "Ivy", "Joan", "Kay", "Lorna", "Mabel", "Nell", "Peg", "Rita", "Sal", "Tess", "Vera", "Wanda", "Yvonne", "Connie", "Fran" }, M = { "Al", "Barney", "Chuck", "Doug", "Earl", "Floyd", "Gus", "Hank", "Irv", "Jerry", "Ken", "Lou", "Mort", "Norm", "Otis", "Pete", "Ralph", "Stan", "Ted", "Walt" };
        public static Nature Of(int seed, bool fem) { var r = new Random(seed * 131 + 17); int D() => r.Next(100) < 50 ? 1 : r.Next(100) < 50 ? 0 : 2; var l = fem ? F : M; return new Nature { Name = l[r.Next(l.Length)], Temper = D(), Humour = D(), Nose = D(), Pride = D(), Drunk = r.Next(100) < 70 ? 0 : r.Next(1, 3), Rich = D() }; }
    }

    /// <summary>What is kept of one player between evenings. Plain data, saved by the player's own side.</summary>
    public sealed class Memory
    {
        public sealed class Known { public string Key { get; set; } public string Name { get; set; } public string Model { get; set; } public int Seed { get; set; } public int Like { get; set; } public int Face { get; set; } public int Met { get; set; } }
        public int Evenings { get; set; } public int Warmth { get; set; } public int Fights { get; set; } public Dictionary<string, int> Seen { get; set; } = new Dictionary<string, int>(); public Dictionary<string, Known> People { get; set; } = new Dictionary<string, Known>(); public Dictionary<string, int> Flags { get; set; } = new Dictionary<string, int>();
    }

    /// <summary>What the house does after trouble. The mob library will answer this; until then <see cref="MildHouse"/>.</summary>
    public interface IHouse { /* "warn" or "fine" */ string Trouble(int player, int fightsTonight); }
    public sealed class MildHouse : IHouse { public string Trouble(int player, int fightsTonight) => fightsTonight <= 1 ? "warn" : "fine"; }

    /// <summary>A named person who comes back.</summary>
    public sealed class Regular { public string Key, Name, Model, Top, Legs, Hair; public int Seed; }

    public sealed class Engine
    {
        public enum Level { Off, Quiet, Normal, Lively }
        public Level Trouble = Level.Normal; public IHouse House = new MildHouse(); public float Time { get; private set; } public readonly Dictionary<string, Tale> Tales; public readonly Dictionary<string, Regular> Regulars;
        public readonly List<(float t, string id, Size size, bool asked)> Log = new List<(float, string, Size, bool)>(); public readonly List<string> Errors = new List<string>();
        private sealed class Bond { public int Temper, Bumps; public float Last; }
        private sealed class Desk { public Guest G; public Memory M; public Scene Now; public float Small, Mid, Big, Quiet; public readonly Dictionary<string, float> Cool = new Dictionary<string, float>(); public int Fights, Wins, Losses; public decimal Won, Net; public float WinT = -999; public readonly List<(float at, string id, int who)> Later = new List<(float, string, int)>(); }
        private sealed class Fight { public int My = 100, His = 100; public float T, Next = 1.6f, Wind = -1, Open, Dodge, Hold; public string Foe; public int Power; }
        private sealed class Scene { public int Id; public Tale Tale; public Desk Owner; public int Actor; public readonly Dictionary<string, int> Cast = new Dictionary<string, int>(); public Node Node; public int At; public float Wait, Left, Age, Far; public List<Choice> Ask; public string Coming; public decimal S, M, L; public Fight Fight; public (int left, int hit, int miss, float t, string good, string bad)? Press; public (string kind, string taken, string left)? Item; public bool Follow, Began; public int Steps; public readonly HashSet<int> Gone = new HashSet<int>(); }
        private readonly Random _r; private readonly Dictionary<int, Desk> _desks = new Dictionary<int, Desk>(); private readonly Dictionary<int, Body> _bodies = new Dictionary<int, Body>(); private readonly Dictionary<(int who, int player), Bond> _bonds = new Dictionary<(int, int), Bond>(); private readonly Dictionary<int, Nature> _natures = new Dictionary<int, Nature>(); private readonly Dictionary<int, Regular> _guests = new Dictionary<int, Regular>(); private readonly Dictionary<int, string> _keys = new Dictionary<int, string>();
        private readonly HashSet<string> _said = new HashSet<string>(); private readonly HashSet<string> _tonight = new HashSet<string>(); private List<Ev> _out = new List<Ev>(), _back = new List<Ev>(); private int _sceneNo, _newNo = -1; private float _think;

        public Engine(Dictionary<string, Tale> tales, IEnumerable<Regular> regulars, Random random) { Tales = tales; Regulars = regulars.ToDictionary(x => x.Key); _r = random; }
        public void Join(Guest g, Memory m) { m.Evenings++; _desks[g.No] = new Desk { G = g, M = m, Small = 25, Mid = 110 + _r.Next(60), Big = 700 + _r.Next(900) }; }
        public Memory MemoryOf(int player) => _desks[player].M; public bool Talking(int player) => _desks.TryGetValue(player, out var d) && d.Now != null; /// <summary>For tests: seconds of the fight of this player, -1 = none.</summary>
        public float FightT(int player) => _desks.TryGetValue(player, out var d) && d.Now?.Fight != null ? d.Now.Fight.T : -1; public string Running(int player) => _desks[player].Now?.Tale.Id;
        /// <summary>Whether somebody has a part in a running encounter.</summary>
        public bool InPlay(int id) { foreach (var d in _desks.Values) if (d.Now != null && d.Now.Cast.ContainsValue(id) && !d.Now.Gone.Contains(id)) return true; return false; }
        public int WhoIn(int player, string role) { var s = _desks[player].Now; return s != null && s.Cast.TryGetValue(role, out int id) ? id : 0; }
        private bool Chance(double p) => _r.NextDouble() * 100 < p; private float Rate => Trouble == Level.Quiet ? 2.2f : Trouble == Level.Lively ? .45f : 1;

        // ---- people

        private Nature Of(int id) { if (!_natures.TryGetValue(id, out var n)) { _bodies.TryGetValue(id, out var b); n = Nature.Of(b?.Seed ?? id, b?.Fem ?? false); if (_guests.TryGetValue(id, out var g)) n.Name = g.Name; if (b == null) return n; if (b.Job == "guard" || b.Job == "boss") { n.Drunk = 0; n.Temper = 0; } _natures[id] = n; } return n; }
        public string NameOf(int id) { _bodies.TryGetValue(id, out var b); return b == null ? Of(id).Name : b.Job == "guard" ? "Guard" : b.Job == "boss" ? "Pit boss" : b.Job == "waitress" ? "Waitress" : b.Job == "dealer" ? "Dealer" : b.Job == "bartender" ? "Bartender" : b.Job == "cashier" ? "Cashier" : Of(id).Name; }
        private Bond With(int who, int player) { if (!_bonds.TryGetValue((who, player), out var b)) _bonds[(who, player)] = b = new Bond(); return b; }
        private string KeyOf(int id) => _keys.TryGetValue(id, out var k) ? k : "g" + (_bodies.TryGetValue(id, out var b) ? b.Seed : id);
        private Memory.Known Knows(int id, Desk d) => d.M.People.TryGetValue(KeyOf(id), out var k) ? k : null;
        public int TemperOf(int who, int player) => _bonds.TryGetValue((who, player), out var b) ? b.Temper : 0;
        private void Heat(Scene s, int who, int by) { var b = With(who, s.Owner.G.No); b.Temper = Math.Max(0, Math.Min(3, b.Temper + by)); b.Last = Time; Say(s, "temper", who, n: b.Temper); }
        private void Like(Desk d, int who, int by) { string k = KeyOf(who); if (!d.M.People.TryGetValue(k, out var p)) { _bodies.TryGetValue(who, out var b); d.M.People[k] = p = new Memory.Known { Key = k, Name = NameOf(who), Model = b?.Model, Seed = b?.Seed ?? 0, Face = d.G.Face }; if (d.M.People.Count > 40) { var old = d.M.People.Values.Where(x => !Regulars.ContainsKey(x.Key) && x.Key != k).OrderBy(x => Math.Abs(x.Like)).FirstOrDefault(); if (old != null) d.M.People.Remove(old.Key); } } p.Like = Math.Max(-5, Math.Min(5, p.Like + by)); p.Met++; p.Face = d.G.Face; }
        private static float Dist(float x, float z, float a, float b) => (float)Math.Sqrt((x - a) * (x - a) + (z - b) * (z - b));
        private float Dist(Body b, Guest g) => Dist(b.X, b.Z, g.X, g.Z);

        // ---- one step

        /// <summary>Moves everything on. bodies and players are the present state of the floor.</summary>
        public List<Ev> Tick(float dt, List<Body> bodies, List<Guest> players)
        {
            Time += dt; if (bodies != null) { _bodies.Clear(); foreach (var b in bodies) _bodies[b.Id] = b; } foreach (var g in players) if (_desks.TryGetValue(g.No, out var d)) d.G = g;
            foreach (var d in _desks.Values.ToList()) { if (d.Now != null) { if (!d.G.Waits) Run(d.Now, dt); } else if (d.Quiet > 0) d.Quiet -= dt; if (!d.G.Away) { d.Small -= dt / Rate; d.Mid -= dt / Rate; d.Big -= dt / Rate; } }
            if ((_think -= dt) < 0) { _think = 1; foreach (var d in _desks.Values) if (!d.G.Away) Think(d); foreach (var b in _bonds.Values) if (b.Temper > 0 && Time - b.Last > 90) { b.Temper--; b.Last = Time; } }
            var done = _out; _out = _back; _out.Clear(); return _back = done; // events of deeds between two steps are kept
        }
        private Ev Say(Scene s, string what, int person = 0, string arg = null, int n = 0, float t = 0, string text = null) { var e = new Ev { What = what, Scene = s?.Id ?? 0, Player = s?.Owner.G.No ?? 0, Person = person, Arg = arg, N = n, T = t, Text = text }; _out.Add(e); return e; }

        /// <summary>The state words that hold for a player now; encounters ask for them in their "when".</summary>
        private HashSet<string> Tags(Desk d)
        {
            var g = d.G; var t = new HashSet<string> { "any", g.Zone }; t.Add(g.Game == null ? "walk" : "table"); if (g.Game != null) { t.Add(g.Game); t.Add(g.Round ? "round" : "pause"); if (g.Game != "slot" && g.Game != "scoundrel" && g.Game != "keno" && g.Game != "bingo" && g.Game != "pazaak") t.Add("felt"); } if (d.Wins >= 3 || d.Net > Math.Max(100, g.Balance / 4)) t.Add("winning"); if (d.Losses >= 5) t.Add("losing"); if (Time - d.WinT < 90) t.Add("fresh"); if (g.Balance < 50) t.Add("broke"); if (g.Balance >= 1500) t.Add("rich"); if (d.M.Warmth >= 4) t.Add("warm"); if (d.M.Warmth <= -3) t.Add("cold"); if (d.M.Evenings > 1) t.Add("back"); t.Add("stage" + g.Stage); if (g.Stage >= 3) t.Add("hot"); if (d.M.People.Values.Any(p => p.Like <= -3 && p.Face == g.Face)) t.Add("foe"); if (d.M.People.Values.Any(p => p.Like >= 3 && p.Face == g.Face)) t.Add("pal"); if (d.M.People.Values.Any(p => Math.Abs(p.Like) >= 3 && p.Face != g.Face)) t.Add("newface"); if (Time > 300) t.Add("late"); return t;
        }
        private void Think(Desk d)
        {
            if (d.Now != null) return; for (int i = 0; i < d.Later.Count; i++) if (d.Later[i].at <= Time && Tales.TryGetValue(d.Later[i].id, out var next)) { if (next.Seat ? d.G.Round : d.G.Game != null) continue; var l = d.Later[i]; d.Later.RemoveAt(i); if (Begin(d, next, l.who, true)) return; if (Time - l.at < 240) d.Later.Add((Time + 20, l.id, l.who)); return; }
            if (Trouble == Level.Off || d.Quiet > 0) return; if (d.Big <= 0 && Pick(d, null, Size.Big, 0)) { d.Big = 1800 + _r.Next(600); d.Mid = Math.Max(d.Mid, 150); return; } if (d.Mid <= 0 && Pick(d, null, Size.Scene, 0)) { d.Mid = 240 + _r.Next(120); d.Small = Math.Max(d.Small, 40); return; } if (d.Small <= 0 && Pick(d, null, Size.Remark, 0)) d.Small = 60 + _r.Next(60);
        }
        private static readonly HashSet<string> Direct = new HashSet<string> { "bump", "hover", "stare", "block", "between", "queue", "seat", "enter", "bigwin", "jackpot", "talk", "take", "never", "stool" };
        /// <summary>Looks for a fitting encounter that was not seen lately and starts it.</summary>
        private bool Pick(Desk d, string deed, Size? size, int who)
        {
            var tags = Tags(d); bool staff = false; if (deed != null) { tags.Add(deed); if (who != 0 && _bodies.TryGetValue(who, out var w0) && w0.Job != "guest") { staff = true; tags.Add("p-staff"); tags.Add("p-" + w0.Job); } } var l = new List<(Tale t, double w)>();
            foreach (var t in Tales.Values)
            {
                if (size.HasValue && t.Size != size || !t.Again && _tonight.Contains(t.Id) || d.Cool.TryGetValue(t.Id, out float c) && c > Time) continue; if (!t.When.Any(w => w.All(x => x[0] == '!' ? !tags.Contains(x.Substring(1)) : tags.Contains(x)) && (!staff || w.Any(x => x.StartsWith("p-"))) && (deed != null ? w.Contains(deed) : !w.Any(Direct.Contains)))) continue; if (d.G.Game != null && !t.Seat || t.Seat && d.G.Game != null && d.G.Round && t.Size != Size.Remark) continue;
                d.M.Seen.TryGetValue(t.Id, out int seen); bool stale = t.Again && t.Size == Size.Remark && !t.Nodes.Values.Any(n => n.Steps.Any(x => x.Kind == StepKind.Say && x.Text.Any(q => !_said.Contains(q)))); l.Add((t, t.Weight / (1 + seen * (t.Again ? .02 : 1.5)) * (stale ? .01 : 1)));
            }
            for (int n = 0; n < 5 && l.Count > 0; n++) { double all = l.Sum(x => x.w), at = _r.NextDouble() * all; int i = 0; while (i < l.Count - 1 && (at -= l[i].w) > 0) i++; var t = l[i].t; l.RemoveAt(i); if (Begin(d, t, who, deed != null)) return true; }
            return false;
        }
        /// <summary>Starts an encounter by name; who = the person it is about (0 = search).</summary>
        public bool Start(int player, string id, int who = 0) => Begin(_desks[player], Tales[id], who, true);
        private bool Begin(Desk d, Tale t, int who, bool asked)
        {
            if (d.Now != null) return false; var s = new Scene { Id = ++_sceneNo, Tale = t, Owner = d, Actor = d.G.No, Node = t.Nodes[t.First] }; foreach (var (role, how) in t.Cast) { int id = Find(s, how.TrimEnd('?'), who); if (id == 0 && how.EndsWith("?")) continue; if (id == 0) { foreach (int x in s.Cast.Values) if (x < 0 && !_bodies.ContainsKey(x)) Forget(x); return false; } s.Cast[role] = id; if (id < 0 && !_bodies.ContainsKey(id)) _wanted.Add(id); }
            decimal b = d.G.Balance; s.S = Round(b * .01m, 2, 200); s.M = Round(b * .03m, 5, 1000); s.L = Round(b * .08m, 10, 5000); d.Now = s; if (!t.Again) _tonight.Add(t.Id); d.M.Seen.TryGetValue(t.Id, out int seen); d.M.Seen[t.Id] = seen + 1; if (t.Pause > 0) d.Cool[t.Id] = Time + t.Pause; Log.Add((Time, t.Id, t.Size, asked));
            Say(s, "begin", s.Cast.Count > 0 ? s.Cast.Values.First() : 0, t.Id); foreach (var c in s.Cast) Hold(s, c.Value); _wanted.Clear(); return true;
        }
        private readonly HashSet<int> _wanted = new HashSet<int>(); private void Forget(int id) { _guests.Remove(id); _keys.Remove(id); _natures.Remove(id); _wanted.Remove(id); }
        private void Hold(Scene s, int id) { if (_wanted.Contains(id)) { var g = _guests[id]; Say(s, "enter", id, g.Key).Who = g.Name; } Say(s, "hold", id); }
        private static decimal Round(decimal v, decimal least, decimal most) { v = Math.Max(least, Math.Min(most, v)); return v < 10 ? Math.Round(v) : v < 100 ? Math.Round(v / 5) * 5 : v < 1000 ? Math.Round(v / 25) * 25 : Math.Round(v / 100) * 100; }

        /// <summary>Finds somebody for a role: near, mate, walk[:f|m], guard, boss, waitress, dealer, bartender, cashier, foe, pal, new:key, seat.</summary>
        private int Find(Scene s, string how, int who)
        {
            var g = s.Owner.G; if (how == "near") return who != 0 && (_bodies.ContainsKey(who) || _guests.ContainsKey(who)) ? who : how == "near" && who == 0 ? Find(s, "walk", 0) : 0; bool Taken(int id) => s.Cast.ContainsValue(id) || _desks.Values.Any(d => d.Now != null && d.Now.Cast.ContainsValue(id));
            if (how == "foe" || how == "pal" || how == "ghost") { var p = s.Owner.M.People.Values.Where(x => how == "foe" ? x.Like <= -3 && x.Face == g.Face : how == "pal" ? x.Like >= 3 && x.Face == g.Face : Math.Abs(x.Like) >= 3 && x.Face != g.Face).OrderBy(x => _r.Next()).FirstOrDefault(); if (p == null) return 0; foreach (var b in _bodies.Values) if (b.Job == "guest" && KeyOf(b.Id) == p.Key) return Taken(b.Id) || !b.Free ? 0 : b.Id; return Regulars.ContainsKey(p.Key) ? Bring(Regulars[p.Key]) : p.Model == null ? 0 : Bring(new Regular { Key = p.Key, Name = p.Name, Model = p.Model, Seed = p.Seed }); }
            if (how.StartsWith("new:")) { string key = how.Substring(4); var reg = Regulars[key]; foreach (var k in _keys) if (k.Value == key && _bodies.TryGetValue(k.Key, out var b)) return Taken(b.Id) ? 0 : b.Id; return Bring(reg); }
            if (how.StartsWith("mate")) { var a = _bodies.TryGetValue(s.Cast.Values.First(), out var q) ? q : null; float ax = a?.X ?? g.X, az = a?.Z ?? g.Z; return Near(_bodies.Values.Where(b => b.Job == "guest" && b.Free && !Taken(b.Id) && (how.Length == 4 || b.Fem)), ax, az, 5); }
            if (who != 0 && _bodies.TryGetValue(who, out var asked) && asked.Job == how) return who; string job = how; string sex = null; if (how.StartsWith("walk")) { job = "guest"; if (how.Length > 5) sex = how.Substring(5); } if (how == "seat") { return Near(_bodies.Values.Where(b => b.Job == "guest" && b.Sit != null && b.At == g.Game + "" && !Taken(b.Id)), g.X, g.Z, 4); }
            float reach = s.Tale.Size == Size.Remark ? (s.Tale.Id == "floor.enter" ? 16 : 7) : job == "guest" ? 13 : job == "dealer" ? 5 : job == "bartender" || job == "cashier" ? 7 : 45; return Near(_bodies.Values.Where(b => b.Job == job && b.Free && !Taken(b.Id) && (sex == null || b.Fem == (sex == "f")) && (job != "guest" || b.Sit == null)), g.X, g.Z, reach, job == "guest" ? 1.5f : 0);
        }
        private int Near(IEnumerable<Body> l, float x, float z, float reach, float least = 0) { int best = 0; float d = reach; foreach (var b in l) { float q = Dist(b.X, b.Z, x, z); if (q < d && q >= least) { d = q; best = b.Id; } } return best; }
        private int Bring(Regular r) { int id = _newNo--; _guests[id] = r; _keys[id] = r.Key; return id; }

        // ---- what players do

        public void Do(Deed a)
        {
            if (!_desks.TryGetValue(a.Player, out var d)) return; if (a.What == "round") { Round(d, a); return; }
            if (a.What == "reply" || a.What == "esc" || a.What == "press" || a.What == "fight" || a.What == "take")
            { // any player who stands near may act in a running scene
                var s = _desks.Values.Select(x => x.Now).FirstOrDefault(x => x != null && x.Id == a.Scene); if (s == null) return; if (s.Owner != d && !s.Cast.Values.Any(id => _bodies.TryGetValue(id, out var b) && Dist(b, d.G) < 6)) return;
                switch (a.What)
                {
                    case "esc": if (s.Owner == d) { if (s.Press.HasValue) { Enter(s, s.Press.Value.bad); s.Press = null; } else if (s.Item.HasValue) { Enter(s, s.Item.Value.left); s.Item = null; } else if (s.Fight != null) EndFight(s, "ran"); else End(s, "away"); } break;
                    case "reply": if (s.Ask != null && a.N >= 0 && a.N < s.Ask.Count && s.Ask[a.N].Can) Answer(s, d, s.Ask[a.N]); break;
                    case "press": if (s.Press.HasValue && s.Owner == d) Press(s); break;
                    case "take": if (s.Item.HasValue) { s.Actor = d.G.No; var i = s.Item.Value; s.Item = null; Say(s, "item", 0, "gone"); Enter(s, i.taken); } break;
                    case "fight": if (s.Fight != null) Strike(s, d, a.N); break;
                }
                return;
            }
            if (d.G.Away || Trouble == Level.Off && a.What != "talk") return; if (a.What == "bump") { var b = With(a.Person, a.Player); if (Time - b.Last > 1) b.Bumps++; b.Last = Time; if (d.Now != null && d.Now.Cast.ContainsValue(a.Person) && d.Now.Fight == null) Heat(d.Now, a.Person, 1); }
            if (d.Now != null) return; if (a.What != "talk" && a.What != "bump" && d.Quiet > 0 && a.What != "bigwin") return; float pause = a.What == "bump" ? 4 : a.What == "talk" ? 0 : a.What == "hover" ? 40 : a.What == "stare" ? 90 : 75; string key = "!" + a.What; if (d.Cool.TryGetValue(key, out float c) && c > Time) return;
            if (Pick(d, a.What, null, a.Person)) { d.Cool[key] = Time + pause; if (a.What != "bump" && a.What != "talk") d.Mid = Math.Max(d.Mid, 60); d.Small = Math.Max(d.Small, 25); }
        }
        private void Round(Desk d, Deed a)
        { // N 0 loss, 1 win, 2 big, 3 jackpot; Amount = net
            d.Net += a.Amount; if (a.N > 0) { d.Wins++; d.Losses = 0; d.Won = a.Amount; d.WinT = Time; } else { d.Losses++; d.Wins = 0; d.Net *= .8m; } if (a.N >= 2 && d.Now == null && Trouble != Level.Off) Pick(d, a.N == 3 ? "jackpot" : "bigwin", null, 0);
        }

        // ---- running a scene

        private void Run(Scene s, float dt)
        {
            var d = s.Owner; s.Age += dt; float most = s.Tale.Size == Size.Big ? 300 : 200; if (s.Age > most) { End(s, null); return; } foreach (int id in s.Cast.Values) if (!_bodies.ContainsKey(id) && s.Age > 3 && !s.Gone.Contains(id)) { End(s, null); return; }
            if (s.Fight != null) { Brawl(s, dt); return; }
            if (s.Coming != null) { bool there = _bodies.TryGetValue(s.Cast[s.Coming], out var b) && Dist(b, d.G) < 1.9f; if (there || (s.Left -= dt) < 0) { bool lost = !there && (b == null || Dist(b, d.G) > 7); Say(s, "stay", s.Cast[s.Coming]); s.Coming = null; if (lost) { End(s, null); return; } } else return; }
            if (!s.Follow && s.Cast.Count > 0 && s.Age > 2 && !s.Item.HasValue) { bool sat = d.G.Game != null && !s.Tale.Seat, far = !s.Cast.Values.Any(id => _bodies.TryGetValue(id, out var b) && !s.Gone.Contains(id) && Dist(b, d.G) < (s.Tale.Size == Size.Remark ? 12 : 5.5f)); if (sat || far) s.Far += dt; else s.Far = 0; if (s.Far > 1.2f) { End(s, "away"); return; } }
            if (s.Press.HasValue) { var p = s.Press.Value; p.t += dt; s.Press = p; if (p.t > 12) { s.Press = null; Say(s, "press", 0, "end"); Enter(s, p.bad); } return; }
            if (s.Item.HasValue) { if ((s.Left -= dt) < 0) { var i = s.Item.Value; s.Item = null; Say(s, "item", 0, "gone"); Enter(s, i.left); } return; }
            if (s.Ask != null) { if (d.G.Round) { s.Far += dt; if (s.Far > 45) End(s, "away"); return; } if ((s.Left -= dt) < 0) { s.Ask = null; Say(s, "asked"); Enter(s, s.Node.Silent ?? "silent"); } return; }
            if ((s.Wait -= dt) > 0) return; int guard = 0; while (d.Now == s && guard++ < 60) { if (s.At >= s.Node.Steps.Count) { if (s.Node.Replies.Count > 0) Question(s); else End(s, null); return; } var st = s.Node.Steps[s.At++]; if (Step(s, st)) return; }
        }
        private bool Step(Scene s, Step st)
        {
            switch (st.Kind)
            {
                case StepKind.Say: if (st.Who == "P") { Speak(s, 0, st.Text, s.Actor); return true; } if (!s.Cast.TryGetValue(st.Who, out int who)) return false; Speak(s, who, st.Text, 0); return true;
                case StepKind.If: if (Holds(s, st.Cond)) Enter(s, st.To); return false;
                case StepKind.Chance: if (Chance(st.Percent) && !(s.Tale.Size == Size.Remark && Old(s.Tale, st.To))) Enter(s, st.To); return false;
                case StepKind.Go: Enter(s, st.To); return false;
                default: return Act(s, st.Args);
            }
        }
        private bool Old(Tale t, string node) => t.Nodes.TryGetValue(node, out var n) && n.Steps.Any(x => x.Kind == StepKind.Say) && n.Steps.Where(x => x.Kind == StepKind.Say).All(x => x.Text.All(_said.Contains));
        private void Speak(Scene s, int who, string[] text, int player) { string t = Fill(s, Fresh(text)); float len = Math.Max(1.7f, 1 + t.Length * .052f); var e = Say(s, "say", who, player: player, len: len, text: t); bool ask = s.At >= s.Node.Steps.Count && s.Node.Replies.Count > 0; s.Wait = ask ? .35f : len; }
        private Ev Say(Scene s, string what, int who, int player, float len, string text) { var e = Say(s, what, who, null, 0, len, text); e.Who = who == 0 ? "You" : NameOf(who); if (who == 0) e.Player = player; else e.N = TemperOf(who, s.Owner.G.No); return e; }
        /// <summary>A wording that was not used this evening, as long as there is one.</summary>
        private string Fresh(string[] l) { var f = l.Where(x => !_said.Contains(x)).ToArray(); if (f.Length == 0) { foreach (var x in l) _said.Remove(x); f = l; } string t = f[_r.Next(f.Length)]; _said.Add(t); return t; }
        private string Fill(Scene s, string t)
        {
            if (t.IndexOf('{') < 0) return t; t = t.Replace("{s}", Cash(s.S)).Replace("{m}", Cash(s.M)).Replace("{l}", Cash(s.L)).Replace("{2m}", Cash(s.M * 2)).Replace("{won}", Cash(s.Owner.Won > 0 ? s.Owner.Won : s.M)); foreach (var c in s.Cast) t = t.Replace("{" + c.Key + "}", NameOf(c.Value)); return t;
        }
        public static string Cash(decimal v) => "$" + v.ToString(v == Math.Floor(v) ? "#,0" : "#,0.00", System.Globalization.CultureInfo.InvariantCulture);
        private void Enter(Scene s, string node) { if (s.Owner.Now != s) return; if (node == "end") { End(s, null); return; } if (!s.Tale.Nodes.TryGetValue(node, out var n) && !Tales["common"].Nodes.TryGetValue(node, out n)) { if (node != "silent" && node != "away") Errors.Add(s.Tale.Id + ": no node " + node); End(s, null); return; } if (++s.Steps > 80) { Errors.Add(s.Tale.Id + ": runs in a circle"); End(s, null); return; } s.Node = n; s.At = 0; s.Far = 0; NodeSeen?.Invoke(s.Tale.Id, n.Name); }
        /// <summary>What the guards know: conditions that begin with "sec:".</summary>
        public Func<string, bool> Guards;
        /// <summary>For tests.</summary>
        public Action<string, string> NodeSeen;
        private void Question(Scene s)
        {
            decimal cash = s.Owner.G.Balance; s.Ask = s.Node.Replies.Where(r => r.Cond == null || Holds(s, r.Cond)).Take(4).Select(r => { decimal p = r.Pay == null ? 0 : Sum(s, r.Pay); return new Choice { R = r, Tone = r.Tone, Text = Fill(s, Fresh(r.Text)), Pay = p, Can = p <= cash }; }).ToList(); if (!s.Ask.Any(c => c.Can)) { s.Ask = null; Enter(s, s.Node.Silent ?? "silent"); return; }
            s.Left = 9 + s.Ask.Sum(c => c.Text.Length) * .035f; var e = Say(s, "ask", s.Cast.Count > 0 ? s.Cast.Values.First() : 0, null, 0, s.Left); e.Choices = s.Ask;
        }
        private void Answer(Scene s, Desk by, Choice c)
        {
            s.Ask = null; s.Actor = by.G.No; Say(s, "asked"); var e = Say(s, "say", 0, by.G.No, Math.Max(1.2f, .7f + c.Text.Length * .035f), c.Text); e.Tone = c.Tone; s.Wait = e.T; if (c.Pay > 0) Money(s, -c.Pay, c.Tone);
            int a = s.Cast.Count > 0 ? s.Cast.Values.First() : 0; if (a != 0 && _bodies.TryGetValue(a, out var b) && b.Job == "guest") { var n = Of(a); int h = c.Tone == "Polite" ? (n.Pride == 2 && Chance(30) ? 0 : -1) : c.Tone == "Joke" ? (n.Humour > 0 ? -1 : 2) : c.Tone == "Rude" ? 1 + n.Temper / 2 : c.Tone == "Threaten" ? (n.Temper == 0 ? -1 : 2) : 0; if (h != 0) Heat(s, a, h); } Enter(s, c.R.To);
        }
        private decimal Sum(Scene s, string a) => a == "s" ? s.S : a == "m" ? s.M : a == "l" ? s.L : a == "2m" ? s.M * 2 : a == "2s" ? s.S * 2 : a == "2l" ? s.L * 2 : decimal.Parse(a);
        private void Money(Scene s, decimal amount, string why) { var g = _desks[s.Actor].G; if (amount < 0) amount = -Math.Min(-amount, g.Balance); if (amount == 0) return; g.Balance += amount; var e = Say(s, "money"); e.Player = s.Actor; e.Amount = amount; e.Text = why; }

        private bool Holds(Scene s, string cond) => cond.Split('+').All(c => { bool no = c[0] == '!'; if (no) c = c.Substring(1); return One(s, c) != no; });
        private bool One(Scene s, string c)
        {
            var d = s.Owner; string role = "A"; if (c.Length > 2 && c[1] == '.') { role = c.Substring(0, 1); c = c.Substring(2); } s.Cast.TryGetValue(role, out int id); var n = Of(id); int temper = TemperOf(id, d.G.No); var k = Knows(id, d); bool face = k != null && k.Face == d.G.Face;
            switch (c)
            {
                case "hot": return n.Temper == 2; case "mild": return n.Temper == 0; case "funny": return n.Humour == 2; case "dry": return n.Humour == 0; case "proud": return n.Pride == 2; case "nosy": return n.Nose == 2; case "drunk": return n.Drunk > 0; case "well": return n.Rich == 2; case "fem": return _bodies.TryGetValue(id, out var b) && b.Fem; case "friend": return face && k.Like >= 3; case "enemy": return face && k.Like <= -3; case "known": return face; case "staffed": return _bodies.TryGetValue(id, out var sb) && sb.Job != "guest"; case "newfaced": return k != null && !face || d.G.Face > 0 && _bodies.TryGetValue(id, out var fb) && fb.Job != "guest"; case "suspects": return k != null && !face && n.Nose > 0;
                case "again": return With(id, d.G.No).Bumps >= 2; case "calm": return temper == 0; case "angry": return temper >= 2; case "boil": return temper >= 3; case "ran": return d.G.Speed > 4; case "seated": return d.G.Game != null; case "began": return s.Began; case "house": return House.Trouble(s.Actor, d.Fights) == "warn"; case "can_m": return d.G.Balance >= s.M; case "alone": return _desks.Count == 1;
            }
            if (c.StartsWith("sec:")) return Guards != null && Guards(c.Substring(4)); if (c.StartsWith("flag:")) return d.M.Flags.ContainsKey(c.Substring(5)); if (c.StartsWith("has:")) return s.Cast.ContainsKey(c.Substring(4)); if (c.StartsWith("game:")) return d.G.Game == c.Substring(5); return Tags(d).Contains(c);
        }
        public static readonly HashSet<string> Known = new HashSet<string>("face mood arms gesture look film prop drop dark hush alarm bird sound shake toast crowd confetti floor music turn step freeze fightshow guard".Split(' ')), Own = new HashSet<string>("come leave exit goto heat like warmth pay gain steal suspect fight press item later flag call wait follow stay began swap loose".Split(' '));
        /// <summary>Does a stage direction; true when the scene has to wait.</summary>
        private bool Act(Scene s, string[] a)
        {
            var d = s.Owner; int who = a.Length > 1 && s.Cast.TryGetValue(a[1], out int w) ? w : 0; string arg = a.Length > 2 ? a[2] : null; int Num(int i, int or) => a.Length > i && int.TryParse(a[i], out int v) ? v : or; string Rest(int i) => string.Join(" ", a.Skip(i));
            switch (a[0])
            {
                case "come": if (who == 0) return false; if (s.Gone.Remove(who)) s.Follow = false; Say(s, "come", who); s.Coming = a[1]; s.Left = who < 0 ? 24 : 14; return true;
                case "call": { int id = Find(s, a[2], 0); if (id == 0) return false; if (id < 0 && !_bodies.ContainsKey(id)) _wanted.Add(id); s.Cast[a[1]] = id; Hold(s, id); _wanted.Clear(); Say(s, "come", id); s.Coming = a[1]; s.Left = 14; return true; }
                case "leave": case "exit": Say(s, a[0], who); s.Gone.Add(who); if (s.Cast.Count(x => !s.Gone.Contains(x.Value)) == 0) s.Follow = true; return false;
                case "goto": Say(s, "goto", who, arg); return false; case "swap": { int x = s.Cast[a[1]]; s.Cast[a[1]] = s.Cast[a[2]]; s.Cast[a[2]] = x; return false; } case "loose": s.Follow = true; return false;
                case "heat": Heat(s, who, Num(2, 1)); return false; case "like": Like(d, who, Num(2, 1)); return false; case "warmth": d.M.Warmth = Math.Max(-10, Math.Min(10, d.M.Warmth + Num(1, 1))); return false;
                case "pay": case "steal": Money(s, -Sum(s, a[1]), Rest(2)); return false; case "gain": Money(s, Sum(s, a[1]), Rest(2)); return false;
                case "suspect": { var e = Say(s, "suspect", 0, a[1], Num(2, 1)); e.Player = s.Actor; e.X = d.G.X; e.Z = d.G.Z; e.Seen = _bodies.Values.Where(b => Dist(b, d.G) < 9 && b.Job != "guest").Select(b => b.Id).ToList(); return false; }
                case "began": s.Began = true; return false;
                case "fight": { var n = Of(who); s.Fight = new Fight { Foe = a[1], Power = 17 + n.Temper * 3 - n.Drunk * 2 }; d.Fights++; d.M.Fights++; Heat(s, who, 3); var e = Say(s, "fight", who, "start", 20); var sus = Say(s, "suspect", 0, "fight", 8); sus.X = d.G.X; sus.Z = d.G.Z; sus.Seen = _bodies.Values.Where(b => Dist(b, d.G) < 12 && b.Job != "guest").Select(b => b.Id).ToList(); return true; }
                case "press": s.Press = (Num(1, 3), 0, 0, 0, a[2], a[3]); Say(s, "press", 0, "start", Num(1, 3), 0, Rest(4)); return true;
                case "item": s.Item = (a[1], a[2], a[3]); s.Left = Num(4, 25); Say(s, "item", 0, a[1], 0, s.Left, Rest(5)); return true;
                case "later": { int sec = Num(1, 200); d.Later.Add((Time + sec, a[2], a.Length > 3 && s.Cast.TryGetValue(a[3], out int l) ? l : 0)); return false; }
                case "flag": d.M.Flags[a[1]] = d.M.Evenings; return false; case "wait": s.Wait = float.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture); return true; case "follow": s.Follow = true; Say(s, "follow", who); return false; case "stay": s.Follow = false; Say(s, "stay", who); return false;
            }
            if (!Known.Contains(a[0])) { Errors.Add(s.Tale.Id + ": unknown direction " + a[0]); return false; } if (who != 0) Say(s, a[0], who, arg, Num(3, 0)); else Say(s, a[0], 0, a.Length > 1 ? a[1] : null, Num(2, 0)).Text = a.Length > 1 ? Fill(s, Rest(1)) : null; return false;
        }
        private void End(Scene s, string node)
        {
            if (s.Owner.Now != s) return; if (node != null && s.Tale.Nodes.TryGetValue(node, out var n) && s.Node != n && s.Steps++ < 80) { s.Ask = null; s.Press = null; s.Item = null; s.Follow = true; s.Coming = null; Say(s, "asked"); Say(s, "press", 0, "end"); Say(s, "item", 0, "gone"); s.Node = n; s.At = 0; s.Wait = 0; s.Far = 0; NodeSeen?.Invoke(s.Tale.Id, n.Name); return; }
            s.Owner.Now = null; s.Owner.Quiet = s.Tale.Size == Size.Remark ? 6 : 14; foreach (int id in s.Cast.Values) if (!s.Gone.Contains(id)) Say(s, "free", id); Say(s, "end", 0, s.Tale.Id);
        }
        /// <summary>Ends whatever a player is in, without a word.</summary>
        public void Break(int player) { var s = _desks[player].Now; if (s != null) { s.Fight = null; End(s, null); } }

        // ---- the short light fight: 0 dodge, 1 shove, 2 swing, 3 hands up

        private void Brawl(Scene s, float dt)
        {
            var f = s.Fight; f.T += dt; f.Open -= dt; f.Dodge -= dt; f.Hold -= dt; if (!s.Cast.TryGetValue(f.Foe, out int foe) || !_bodies.TryGetValue(foe, out var b)) { EndFight(s, "ran"); return; } float far = Dist(b, s.Owner.G); if (far > 4.5f && f.T > 1.5f) { EndFight(s, "ran"); return; } if (f.T >= 20) { EndFight(s, "guards"); return; }
            if (f.Wind >= 0) { f.Wind += dt; if (f.Wind > .8f) { f.Wind = -1; f.Next = 1.1f + (float)_r.NextDouble() * 1.1f; if (f.Dodge > 0) { f.Open = 1.5f; Bar(s, foe, "miss"); } else if (far < 2.4f) { f.My -= f.Power + _r.Next(8); Bar(s, foe, "hit"); if (f.My <= 0) EndFight(s, "lost"); } else Bar(s, foe, "miss"); } }
            else if (f.Open <= 0 && (f.Next -= dt) < 0) { f.Wind = 0; Bar(s, foe, "wind"); }
        }
        private void Bar(Scene s, int foe, string what) { var e = Say(s, "fight", foe, what, s.Fight.His); e.Amount = s.Fight.My; }
        private void Strike(Scene s, Desk by, int n)
        {
            var f = s.Fight; int foe = s.Cast[f.Foe]; if (n == 3) { EndFight(s, "hands"); return; } if (f.Hold > 0) return; if (n == 0) { f.Dodge = .6f; f.Hold = .75f; Bar(s, foe, "dodge"); return; }
            if (n == 1) { f.Hold = 1.1f; f.His -= 10; if (f.Wind >= 0) { f.Wind = -1; f.Next = 1.2f; } Bar(s, foe, "shove"); } else { f.Hold = .95f; bool open = f.Open > 0; if (!open && Chance(42)) { Bar(s, foe, "block"); return; } f.His -= open ? 34 : 15; f.Open = 0; Bar(s, foe, open ? "clean" : "swing"); } if (f.His <= 0) EndFight(s, "won");
        }
        private void EndFight(Scene s, string how) { int foe = s.Cast.TryGetValue(s.Fight.Foe, out int x) ? x : 0; s.Fight = null; Say(s, "fight", foe, "end").Text = how; if (how == "won") Say(s, "floor", foe, "down"); s.Follow = true; s.Wait = .8f; if (foe != 0) Like(s.Owner, foe, -2); Enter(s, how); }

        // ---- a steady hand: press when the marker is in the middle

        public const float Swing = 1.5f, Good = .13f;
        /// <summary>Where the marker is, 0 to 1.</summary>
        public static float Marker(float t) { float k = t / Swing % 2; return k < 1 ? k : 2 - k; }
        private void Press(Scene s) { var p = s.Press.Value; bool good = Math.Abs(Marker(p.t) - .5f) < Good; p.left--; if (good) p.hit++; else p.miss++; Say(s, "press", 0, good ? "good" : "miss", p.left); if (p.left > 0) { s.Press = p; return; } s.Press = null; Say(s, "press", 0, "end"); s.Wait = .5f; Enter(s, p.hit > p.miss ? p.good : p.bad); }
    }
}
