using System;
using System.Collections.Generic;
using System.Linq;
using Casino.Mob;
using UnityEngine;
using MobPlace = Casino.Mob.Place;

namespace Lbc
{
    /// <summary>The people of the acts: who gives which quest, where they stand, what they sell; the pinned quest and its goal line; the card between two acts.</summary>
    public static partial class GuestMob
    {
        /// <summary>People of the acts who always stand at their place. The seller of a floor is among them.</summary>
        private static readonly Role[] Steady =
        {
            new Role("agnes", "Agnes Thimble", "person_cashier", "#5E7A6E", -7.6f, -20.6f) { Hair = "#C9C6C0" },
            new Role("verity", "Verity Plum", "person_woman3", "#4A1E4F", 2.6f - World.Apart, -16.8f) { Hair = "#2A1512" },
            new Role("finch", "Leopold Finch", "person_man3", "#23262E", -6.3f - 2 * World.Apart, -6.9f) { Hair = "#B8B4AC" },
            new Role("steward", "The Steward", "person_man4", "#14241C", 3.9f - 3 * World.Apart, -9.2f) { Hair = "#B8B4AC" },
            new Role("wick", "Mr. Wick", "person_man5", "#5A675F", -14.9f - 4 * World.Apart, 17.0f) { Hair = "#D2CEC6" },
            new Role("sunday", "Mr. Sunday", "person_man", "#141C33", 1.4f - 5 * World.Apart, 18.2f) { Hair = "#E8E4DA" },
            new Role("sister", "The lady who comes on Mondays", "person_woman4", "#7A2F3C", -13.0f - 5 * World.Apart, 11.6f) { Hair = "#DAD6CE" },
        };
        /// <summary>He sits at the piano (Floors makes him) and never gets up.</summary>
        private static readonly Role Pianist = new Role("cosmo", "Cosmo", "person_man5", "#0F0F12", -.68f - World.Apart, 17.5f);
        private static readonly Role[] Placed = Steady.Concat(new[] { Pianist }).ToArray();
        private static readonly Role Doorman = new Role("lift", "Hollis at the lift", "person_guard", "#101014", 23.35f, 11.75f);
        private static readonly Dictionary<string, string> Lives = new Dictionary<string, string> { { "interest", "name0" }, { "lift", "lift" }, { "rope", "verity" }, { "tune", "cosmo" }, { "paper", "cosmo" }, { "balcony", "verity" }, { "fog", "finch" }, { "ear", "finch" }, { "behind", "finch" }, { "armchair", "finch" }, { "quiet", "steward" }, { "guard", "steward" }, { "fund", "steward" }, { "corridor", "steward" }, { "sums", "wick" }, { "second", "wick" }, { "carried", "wick" }, { "top", "wick" }, { "window", "sunday" }, { "spare", "sunday" }, { "majority", "sister" }, { "topple", "sister" } };
        private static readonly Dictionary<string, string> Hello = new Dictionary<string, string>
        {
            { "agnes", "\"Lost property,\" she says. \"Teeth, umbrellas, a tuba. If you have lost your patience, I have three.\"" }, { "verity", "\"Good evening. You are on the list,\" says Verity Plum. She writes you on the list." }, { "cosmo", "He plays on with one hand and gives you the other. \"Requests cost extra,\" says Cosmo. \"Silence, too.\"" }, { "finch", "\"Do not say anything yet,\" says Leopold Finch. \"It is still looking at you.\"" }, { "steward", "\"You sit very quietly,\" says the Steward. You are standing. He seems to know something about your evening." }, { "wick", "\"One moment,\" says Mr. Wick, and finishes a column. \"There. You were not in it. Good evening.\"" }, { "sunday", "\"Lucky,\" says Mr. Sunday to the window. The window does not answer. It never does. \"I like that about it,\" he says." }, { "sister", "\"Roses die in a week,\" she says. \"Percent do not. I water both. Have you seen my lemon?\"" },
            { "lift", "\"It goes up,\" says Hollis. \"It also goes down. People ask about the first one only.\"" }, { "name0", "Vane smiles with the part of his face that is not needed elsewhere." },
        };
        private static List<LogEntry> _log = new List<LogEntry>(); private static List<StepDef> _open_ = new List<StepDef>(); private static float _openT;
        /// <summary>The open quests, looked up twice a second.</summary>
        private static List<LogEntry> OpenLog() { if (Time.unscaledTime > _openT || _openT - Time.unscaledTime > 1) { _openT = Time.unscaledTime + .5f; _log = _mob.Log.ToList(); _open_ = _log.Where(e => e.Way >= 0).SelectMany(e => e.Def.Quest.Ways[e.Way].Steps.Where(s => _mob.Progress(e.Id, s) < s.Needed)).ToList(); } return _log; }
        private static IEnumerable<StepDef> OpenSteps() { OpenLog(); return _open_; }
        private static bool InLog(string quest) => OpenLog().Any(e => e.Id == quest);
        private static bool IsSeller(string id) => ShareList.Contacts.Any(c => c.Id == id);
        private static bool Gives(string id) => id == "lift" || Placed.Any(r => r.Id == id) || id == "name0" && _mob.Chapter?.Id != "debt" && _mob.Chapter?.Id != "name";
        private static IEnumerable<Role> ActCast() { foreach (var r in Steady) if (r.Id != "sunday" || _mob.Chapter?.Id != "table") yield return r; /* at his table he is the host of the chapter */ if (InLog("interest") && _mob.Chapter?.Id != "debt" && _mob.Chapter?.Id != "name") yield return Names[0]; }
        private static Role GiverOf(string quest) => Lives.TryGetValue(quest, out var id) ? id == "lift" ? Doorman : Placed.FirstOrDefault(r => r.Id == id) ?? Names[0] : HostOf(quest);
        private static bool SameFloor(Role r) => World.FloorOf(r.X) == Floors.Now - 1;

        // ---- the goal line: one quest, the one the player pinned

        private static string Pin { get => _slot.State.TryGetValue("story_pin", out var s) ? s : ""; set { _slot.State["story_pin"] = value; _goalT = 0; } }
        private static LogEntry? Pinned() { var l = OpenLog(); foreach (var e in l) if (e.Id == Pin) return e; foreach (var e in l) if (!e.Def.Side) return e; return l.Count > 0 ? l[0] : (LogEntry?)null; }
        private static Vector3 LiftSpot => Floors.Now == 1 ? new Vector3(22.8f, 0, 13) : Floors.LiftAt(-1.3f);
        /// <summary>A place of a person, or the lift when that person is on another floor.</summary>
        private static Aim3 To(Role r, string text) { if (r == null) return new Aim3 { Text = text }; if (!SameFloor(r)) return new Aim3 { Text = text + (World.FloorOf(r.X) >= Floors.Now ? "  (take the lift)" : "  (downstairs)"), Where = "The lift", At = LiftSpot }; return new Aim3 { Text = text, Where = r.Name, At = FigureOf(r.Id)?.M.P.T.position ?? (r == Doorman ? new Vector3(22.6f, 0, 12.2f) : r == Pianist ? SpotNear(r.X, r.Z - 1.4f) : SpotNear(r.X, r.Z)) }; }
        /// <summary>What to do next for a quest that is not a chapter of the old story.</summary>
        private static Aim3 GoalOf(LogEntry e)
        {
            var who = GiverOf(e.Id); if (e.Way < 0) return To(who, e.Def.Quest.Title + ": choose a way"); foreach (var s in e.Def.Quest.Ways[e.Way].Steps)
            {
                if (_mob.Progress(e.Id, s) >= s.Needed) continue; string t = s.Text + Progress(e.Id, s), k = s.Key; if (Later(s)) return new Aim3 { Text = e.Def.Quest.Title + ": all ready. The way up opens in a later update" };
                if (k.StartsWith("ride:")) return new Aim3 { Text = t, Where = "The lift", At = LiftSpot }; if (k.StartsWith("met:")) return To(Placed.FirstOrDefault(r => r.Id == k.Substring(4)), t); if (k == "shares") return To(Seller(), t); if (k == "pay") return To(who, t);
                if (k == "rounds:up" && Floors.Now == 1) return new Aim3 { Text = t + "  (take the lift)", Where = "The lift", At = LiftSpot }; if (k == "backdoor") return Floors.Now == 1 ? new Aim3 { Text = t, Where = "A side way out", At = Spots["side_door"] } : new Aim3 { Text = t + "  (downstairs)", Where = "The lift", At = LiftSpot };
                if (k == "favour") return My.Favour != null ? new Aim3 { Text = "The favour: " + My.Favour.Title } : To(who ?? Steady[0], t + ": ask " + (who ?? Steady[0]).Name); if (k == "deed:Drink" || k == "deed:SmallTalk" || k == "gossipdeed") return new Aim3 { Text = t, Where = "People", At = World.Points.bar.Pos }; return new Aim3 { Text = t };
            }
            return null;
        }
        private static Role Seller() { Role best = Steady[0]; foreach (var r in Placed) if (SameFloor(r) && IsSeller(r.Id)) best = r; return ShareList.Lots.Any(l => l.Floor == Floors.Now && !_mob.Shares.Has(l.Id)) ? best : Placed.FirstOrDefault(r => r != best && IsSeller(r.Id)) ?? best; }
        /// <summary>A step that needs a floor which is not built yet.</summary>
        private static bool Later(StepDef s) => s.Key.StartsWith("ride:") && s.Key[5] - '0' > HouseRules.Built;
        private static string Progress(string quest, StepDef s) { double p = _mob.Progress(quest, s); if (s.Needed <= 1) return ""; if (s.Key == "carried" || s.Key == "pay" || s.Key.StartsWith("rich")) return $"  {Session.Money((decimal)Math.Floor(p))} of {Session.Money((decimal)s.Needed)}"; return s.Key == "shares" ? $"  {p:0} % of {s.Needed:0} %" : $"  {Math.Floor(p):0} of {s.Needed:0}"; }

        // ---- talking to one of them

        private static string _with = ""; private static bool _deal; private static int _which;
        private static void Greet(string id) { _with = id; _deal = false; _which = 0; Open(Leaf.Giver); if (_mob.FloorsOn && (Placed.Any(r => r.Id == id))) { Do(m => { m.Met(Me, id); return 0; }); _must = true; Orders(); _openT = 0; } }
        private static void Giver(Ui ui)
        {
            var role = _with == "lift" ? Doorman : _with == "name0" ? Names[0] : Placed.FirstOrDefault(r => r.Id == _with); if (role == null || _with != "lift" && _with != "cosmo" && (_by == null || _by.M.P.Go == null)) { Shut(); return; } if (_deal) { Deal(ui, role); return; }
            var l = OpenLog().Where(e => Lives.TryGetValue(e.Id, out var who) && who == _with).ToList(); bool sells = IsSeller(_with); float x, y, w, by = ui.H - 36 - 66;
            if (l.Count == 0) { Sheet(ui, 250, role.Name, _line2 != "" ? _line2 : _with == "sunday" && Tale.Finished ? "\"You are still here,\" says Mr. Sunday. \"So am I. Shall we call it a view?\" He has moved the third chair. It is yours." : Hello[_with], out x, out y, out w); if (sells && ui.Button(x, by, 330, 50, "What do you sell?", true, Act.Answer1, true)) { _deal = true; _line2 = ""; return; } if (_with == "lift") ui.Text(NextFloor(), x, by - 40, 21, Pal.Dim); if (Bye(ui)) Shut(); return; }
            var e = l[Mathf.Min(_which, l.Count - 1)]; var q = e.Def.Quest; bool choose = e.Way < 0 || _pickWay; int rows = choose ? q.Ways.Length : q.Ways[e.Way].Steps.Length; Sheet(ui, 268 + rows * (choose ? 76 : 64), role.Name + ":  " + q.Title, _line2 != "" ? _line2 : q.Text, out x, out y, out w);
            if (choose) { y = Mathf.Max(y, ui.H - 118 - rows * 76); if (Ways(ui, e, x, y, w)) return; if (Bye(ui, e.Way < 0 ? "Let me think" : "Back")) { if (e.Way < 0) Shut(); else _pickWay = false; } return; }
            y = Mathf.Max(y, ui.H - 118 - rows * 64); foreach (var s in q.Ways[e.Way].Steps) { StepRow(ui, e.Id, s, x, y, w, 24); y += 64; }
            float bx = x; bool B(string t, bool on, Act k, bool main = false, float bw = 240) { bool hit = ui.Button(bx, by, bw, 50, t, on, k, main); bx += bw + 12; return hit; }
            decimal due = _mob.DueFor(e.Id); if (due > 0) { decimal pay = Math.Min(due, Math.Floor(My.Boot)); if (B(pay > 0 ? "Pay " + Session.Money(pay) + " from the car" : "No money in the car", pay > 0, Act.Answer1, true, 320)) { Pay(e.Id, pay); return; } }
            else if (OpenSteps().Any(s => s.Key == "favour") && B(My.Favour != null ? "One favour at a time" : "Ask for a job", My.Favour == null, Act.Answer1, true)) { _line2 = Act1(m => m.AskForFavour(Me)).Message; _openT = 0; return; }
            if (sells && B("What do you sell?", true, Act.Answer2)) { _deal = true; _line2 = ""; return; } if (q.Ways.Length > 1 && B("Another way", true, Act.Answer3, false, 180)) { _pickWay = true; _line2 = ""; return; } if (l.Count > 1 && B("Something else", true, Act.Answer4, false, 200)) { _which = (_which + 1) % l.Count; _line2 = ""; return; } if (Bye(ui)) Shut();
        }
        private static string NextFloor() { var n = _mob.Floors.Next; return n == null ? "Every floor is open to you." : _mob.Floors.Open >= HouseRules.Built ? "The floors above " + FloorBook.All[HouseRules.Built - 1].Name + " open later: the builders are still in." : $"{n.Name} opens at {Session.Money(n.Price)}. Your best so far: {Session.Money(Math.Floor(_mob.Floors.Highest))}"; }
        private static void Pay(string quest, decimal pay) { var r = Act1(m => m.PayStory(Me, quest, pay)); _line2 = r.Ok ? "The money changes hands. It never looked so small." : r.Message; _openT = 0; }
        private static bool Ways(Ui ui, LogEntry e, float x, float y, float w) { var q = e.Def.Quest; for (int i = 0; i < q.Ways.Length; i++) { if (ui.Button(x, y, 330, 62, q.Ways[i].Name, true, i < 4 ? Foot[i] : Act.None, i == e.Way)) { Choose(e.Id, i); return true; } ui.Paragraph(q.Ways[i].Text, x + 350, y + 4, w - 350, 21, Pal.Dim); y += 76; } return false; }
        private static void Choose(string quest, int way) { var r = Act1(m => m.ChooseWay(Me, quest, way)); _pickWay = false; _line2 = r.Message; _openT = 0; if (Pin == "") Pin = quest; }
        private static void StepRow(Ui ui, string quest, StepDef s, float x, float y, float w, float size)
        {
            double p = _mob.Progress(quest, s); bool done = p >= s.Needed, later = Later(s); ui.Circle(x + 11, y + 14, 10, done ? Pal.Win : later ? new Color(.28f, .23f, .19f) : Pal.GoldDark); if (done) ui.Center("\u2713", x + 11, y + 14, 17, Pal.Ink); ui.Text(s.Text + Progress(quest, s), x + 34, y, size, done || later ? Pal.Dim : Pal.Cream, 0, Face.Bold); ui.Text(later ? Builders : s.Tip, x + 34, y + 30, 19, Pal.Dim); if (s.Needed > 1) { ui.Round(x + w - 220, y + 10, 210, 8, 4, new Color(.2f, .17f, .15f)); float k = Mathf.Clamp01((float)(p / s.Needed)); if (k > .03f) ui.Round(x + w - 220, y + 10, 210 * k, 8, 4, Pal.Gold); }
        }
        /// <summary>Pieces of the house, sold in person.</summary>
        private static void Deal(Ui ui, Role role)
        {
            var contact = ShareList.Contacts.First(c => c.Id == _with); var lots = ShareList.Lots.Where(l => l.Floor == contact.Floor).ToList(); Sheet(ui, 296 + lots.Count * 62, role.Name + ":  pieces of the house", _line2 != "" ? _line2 : contact.Text, out float x, out float y, out float w); y = ui.H - 158 - lots.Count * 62; ui.Text($"You hold {_mob.Shares.Percent} % of the Lucky Break.  In the car {Session.Money(My.Boot)}", x, y, 21, Pal.Cream); Notice(ui, x + w - 330, y); y += 40;
            for (int i = 0; i < lots.Count; i++)
            {
                var l = lots[i]; string no = _mob.Shares.Has(l.Id) ? "Yours" : _mob.ShareProblem(Me, l.Id); ui.Text(l.Name, x, y + 10, 24, no == "Yours" ? Pal.Dim : Pal.Cream, 0, Face.Bold); ui.Text(l.Percent + " %", x + 480, y + 10, 24, Pal.Gold, 1, Face.Digits); if (no == "Yours") ui.Text("Yours", x + 520, y + 12, 21, Pal.Win); else { if (ui.Button(x + 520, y, 250, 50, "Buy for " + Session.Money(_mob.SharePrice(l.Id)), no == "", i < 4 ? Foot[i] : Act.None, no == "")) { var r = Act1(m => m.BuyShare(Me, l.Id)); _line2 = r.Message.Length > 0 ? r.Message : "A signature, a stamp, and a piece of paper that does not mention you."; _openT = 0; return; } if (no != "") ui.Text(Cut(no, w - 790, 19), x + 790, y + 14, 19, Pal.Dim); } y += 62;
            }
            if (Bye(ui, "Back")) { _deal = false; _line2 = ""; }
        }
        private static void Notice(Ui ui, float x, float y) { float a = (float)_mob.Shares.Attention; ui.Text("Noticed", x, y, 21, Pal.Dim); ui.Round(x + 96, y + 10, 220, 8, 4, new Color(.2f, .17f, .15f)); if (a > 2) ui.Round(x + 96, y + 10, 2.2f * a, 8, 4, a >= 75 ? Pal.Lose : a >= 50 ? Pal.Gold : Pal.Win); }
        private static string Cut(string s, float w, float size, Face face = Face.Text) { if (Ui.Width(s, size, face) <= w) return s; _cut = true; var key = (s, w * 100 + size, -(int)face); if (_lines_.TryGetValue(key, out var had)) return had[0]; int lo = Math.Min(4, s.Length), hi = s.Length; while (lo < hi) { int m = (lo + hi + 1) / 2; if (Ui.Width(s.Substring(0, m) + "...", size, face) <= w) lo = m; else hi = m - 1; } string t = s.Substring(0, lo).TrimEnd() + "..."; if (_lines_.Count > 200) _lines_.Clear(); _lines_[key] = new[] { t }; return t; }

        /// <summary>The doorman of the lift and the pianist are no guests of the crowd: they are asked here. True: one of them has the key.</summary>
        private static bool Hollis(Ui ui, Vector3 me) { if (Floors.Riding || !Floors.Has) return false; var r = Floors.Now == 1 ? Doorman : Pianist; var d = new Vector3(r.X, 0, r.Z) - me; d.y = 0; if (d.magnitude > (r == Pianist ? 2.6f : 1.9f) || Mathf.Abs(Mathf.DeltaAngle(_mode.Yaw, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg)) > 40) return false; _nearStory = true; ui.Prompt(Keys.Name(Act.Use), "Talk to " + r.Name); if (ui.Key(Act.Use)) { _mode.LookAt(new Vector3(r.X, r == Pianist ? 1.5f : 1.65f, r.Z)); Greet(r.Id); } return true; }

        // ---- a card when an act ends and the next begins

        /// <summary>Tests see the card only when they ask for it.</summary>
        internal static bool Cards = false; private static int _actShown; private static float _actT;
        private static int _actCards; private static bool ActCard() { if (GameRoot.Testing && !Cards || _mob.Act == null || Tale.Finished || Floors.Riding || _down != null) return false; int was = _slot.State.TryGetValue("story_act", out var s) && int.TryParse(s, out int n) ? n : 0; if (was == _mob.Act.Number) return false; _actShown = was < _mob.Act.Number ? was : 0; _slot.State["story_act"] = _mob.Act.Number.ToString(); _actT = 0; _actCards++; Open(Leaf.Act); Sound.Play("lift_bell", null, .5f); return true; }
        private static void ActPage(Ui ui, float dt)
        {
            var a = _mob.Act; if (a == null) { Shut(); return; } _actT += dt; float k = Mathf.Clamp01(_actT * 2), cx = ui.W / 2; ui.Rect(0, 0, ui.W, ui.H, Pal.A(Pal.Hex("#0C0A10"), .93f * k)); ui.Sprite(Shapes.Soft, cx - 900, 120, 1800, 800, new Color(1, .8f, .45f, .16f * k)); if (_actShown > 0) { ui.Center($"Act {_actShown} is over: {ActBook.Acts[_actShown - 1].Title}", cx, 210, 30, Pal.A(Pal.Dim, k)); ui.Center("\u2713", cx, 268, 34, Pal.A(Pal.Win, k)); }
            ui.Center("Act " + a.Number, cx, 390, 40, Pal.A(Pal.Cream, k)); ui.Center(a.Title, cx, 480, 78, Pal.A(Pal.Gold, k), Face.Serif, ui.W - 200); ui.Rect(cx - 160, 556, 320, 2, Pal.A(Pal.GoldDark, k)); ui.Center(FloorBook.All[a.Number - 1].Name, cx, 600, 26, Pal.A(Pal.Dim, k)); ui.Center(a.Aim, cx, 670, 27, Pal.A(Pal.Cream, k), Face.Text, 1000); if (_actT > .4f && (ui.Button(cx - 130, 800, 260, 58, "Go on", true, Act.Confirm, true) || ui.Key(Act.Menu)) || _actT > 14) Shut();
        }
    }
}
