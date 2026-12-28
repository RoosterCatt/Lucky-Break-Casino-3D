using System;
using System.Collections.Generic;
using System.Linq;
using Casino.Core;
using Casino.Core.Poker;
using Casino.Mob;
using UnityEngine;
using MobPlace = Casino.Mob.Place;

namespace Lbc
{
    /// <summary>The pages of the story: people, jobs, the Boss's table, endings, journal, safe house. They ask GuestGame and show its answer.</summary>
    public static partial class GuestMob
    {
        private enum Leaf { None, Giver, Act, Person, Jobs, Job, Blown, Table, End, Over } private static Leaf _page; private static bool _later; private static string _ended = "", _line2 = ""; private static bool _pickWay; private static float _scene;
        private static void Open(Leaf l) { _page = l; _card = Card.Story; _line2 = ""; _pickWay = false; _scene = 0; _shownHand = null; }
        private static void Shut() { _page = Leaf.None; _card = Card.None; _by = null; _line2 = ""; }
        private static string JobTitle(string id) => StoryBook.Jobs.First(j => j.Id == id).Title;
        private static string MoodOf(CrewMember c) => c.HeldUntil > 0 ? "in their back room" : c.Loyalty >= 80 ? "loyal to the bone" : c.Loyalty >= 55 ? "in a good mood" : c.Loyalty >= 35 ? "restless" : "about to leave";
        private static Color MoodTone(CrewMember c) => c.HeldUntil > 0 || c.Loyalty < 35 ? Pal.Lose : c.Loyalty < 55 ? Pal.Gold : Pal.Win;

        private static void StoryCard(Ui ui, float dt)
        {
            if (!StoryOn) { Shut(); return; } switch (_page) { case Leaf.Giver: Giver(ui); return; case Leaf.Act: ActPage(ui, dt); return; case Leaf.Person: if (_by == null || _by.M.P.Go == null) { Shut(); return; } if (_by.R.Id == "host") Host(ui); else if (_by.R.Id.StartsWith("name") && _mob.Chapter?.Id == "name") Suspect(ui, _by.R.Id[4] - '0'); else if (_by.R.Id == "name0") Host(ui); else Hand(ui, _by.R.Id); return; case Leaf.Jobs: Jobs(ui); return; case Leaf.Job: JobStep(ui, dt); return; case Leaf.Blown: Blown(ui); return; case Leaf.Table: Table(ui); return; case Leaf.End: Ending(ui); return; case Leaf.Over: Over(ui); return; default: Shut(); return; }
        }
        /// <summary>The panel at the bottom, so that whoever talks can be seen above it.</summary>
        private static void Sheet(Ui ui, float h, string title, string text, out float x, out float y, out float w) { w = Mathf.Min(1180, ui.W - 340); x = ui.W / 2 - w / 2; y = ui.H - h - 36; ui.Panel(x, y, w, h); ui.Text(title, x + 34, y + 18, 34, Pal.Gold, 0, Face.Serif); x += 34; w -= 68; y += 68; if (!string.IsNullOrEmpty(text)) y += ui.Paragraph(text, x, y, w, 23, Pal.Cream) + 14; }
        private static bool Bye(Ui ui, string text = "Goodbye") => ui.Button(ui.W / 2 + Mathf.Min(1180, ui.W - 340) / 2 - 214, ui.H - 36 - 66, 180, 50, text, true, Act.Menu);

        // ---- people

        private static void Host(Ui ui)
        {
            var c = _mob.Chapter; if (c == null) { Shut(); return; } bool choose = Tale.Way < 0 || _pickWay; int rows = choose ? c.Ways.Length : c.Ways[Tale.Way].Steps.Length; Sheet(ui, 300 + rows * 72, _by.R.Name, _line2 != "" ? _line2 : c.Text, out float x, out float y, out float w);
            if (choose)
            {
                y = Mathf.Max(y, ui.H - 118 - rows * 76); for (int i = 0; i < c.Ways.Length; i++) { if (ui.Button(x, y, 330, 62, c.Ways[i].Name, true, i < 4 ? Foot[i] : Act.None, i == Tale.Way)) { int way = i; var r = Act1(m => m.ChooseWay(Me, way)); _pickWay = false; _line2 = r.Message; if (_mob.Chapter != c) Shut(); return; } ui.Paragraph(c.Ways[i].Text, x + 350, y + 4, w - 350, 21, Pal.Dim); y += 76; }
                if (Bye(ui, Tale.Way < 0 ? "Let me think" : "Back")) { if (Tale.Way < 0) Shut(); else _pickWay = false; } return;
            }
            y = Mathf.Max(y, ui.H - 118 - rows * 64); Steps(ui, x, ref y, w); float by = ui.H - 36 - 66; float bx = x; bool B(string t, bool on, Act k, bool main = false, float bw = 250) { bool hit = ui.Button(bx, by, bw, 50, t, on, k, main); bx += bw + 12; return hit; }
            decimal due = _mob.PaymentDue; if (due > 0) { decimal pay = Math.Min(due, Math.Floor(My.Boot)); if (B(pay > 0 ? "Pay " + Session.Money(pay) + " from the car" : "No money in the car", pay > 0, Act.Answer1, true, 330)) { var r = Act1(m => m.PayStory(Me, pay)); _line2 = r.Ok ? "The money changes hands. It never looked so small." : r.Message; if (_mob.Chapter != c) Shut(); return; } }
            var open = OpenSteps().ToList(); if (open.Any(s => s.Key == "favour") && B(My.Favour != null ? "One favour at a time" : "Ask for a job", My.Favour == null, Act.Answer2)) { _line2 = Act1(m => m.AskForFavour(Me)).Message; return; } if (open.Any(s => s.Key.StartsWith("job:")) && B("The plan", Tale.Job == null, Act.Answer2, true, 200)) { Open(Leaf.Jobs); return; }
            if (c.Id == "table" && due <= 0 && B(Tale.Table != null ? "Back to the table" : "Sit down", true, Act.Answer1, true)) { if (Tale.Table == null) { var r = Act1(m => m.SitAtBossTable(Me)); if (!r.Ok) { _line2 = r.Message; return; } Open(Leaf.Table); _line2 = r.Message; } else Open(Leaf.Table); return; }
            if (c.Ways.Length > 1 && B("Another way", true, Act.Answer3, false, 180)) { _pickWay = true; _line2 = ""; return; } if (Bye(ui)) Shut();
        }
        private static void Steps(Ui ui, float x, ref float y, float w)
        {
            var c = _mob.Chapter; if (c == null || Tale.Way < 0) return; foreach (var s in c.Ways[Tale.Way].Steps) { bool done = _mob.StepProgress(s) >= s.Needed; ui.Circle(x + 11, y + 14, 10, done ? Pal.Win : Pal.GoldDark); if (done) ui.Center("\u2713", x + 11, y + 14, 17, Pal.Ink); ui.Text(s.Text + Progress(s), x + 34, y, 24, done ? Pal.Dim : Pal.Cream, 0, Face.Bold); ui.Text(s.Tip, x + 34, y + 30, 19, Pal.Dim); if (s.Needed > 1) { ui.Round(x + w - 220, y + 10, 210, 8, 4, new Color(.2f, .17f, .15f)); float k = Mathf.Clamp01((float)(_mob.StepProgress(s) / s.Needed)); if (k > .03f) ui.Round(x + w - 220, y + 10, 210 * k, 8, 4, Pal.Gold); } y += 64; }
        }
        /// <summary>Does this person fit every clue that was found? The clues are the texts of the story book.</summary>
        internal static bool Fits(int i) { var s = StoryBook.Suspects[i]; int[] own = { s.Hand, s.Smoke, s.Shoes, s.Hour }; foreach (var clue in Tale.Clues) for (int k = 0; k < 4; k++) if (StoryBook.Clues[k][1 - own[k]] == clue) return false; return true; }
        private static void Suspect(Ui ui, int i)
        {
            var c = _mob.Chapter; Sheet(ui, 430, _by.R.Name, _line2 != "" ? _line2 : GuestGame.SuspectText(i), out float x, out float y, out float w); ui.Text("What you know", x, y, 21, Pal.Dim); y += 30; if (Tale.Clues.Count == 0) ui.Text("Nothing yet. Ask, listen, and let evenings pass.", x, y, 22, Pal.Cream); foreach (var clue in Tale.Clues) { ui.Text(clue, x, y, 22, Pal.Cream); y += 30; }
            float by = ui.H - 36 - 66; bool wrong = Tale.WrongNames.Contains(i), can = _mob.StepProgress(c.Ways[0].Steps[0]) >= 3 && !wrong && Tale.Way >= 0; if (ui.Button(x, by, 260, 50, "Ask about that night", true, Act.Answer1)) { int had = Tale.Clues.Count; Did(Deed.Questions, 1, 2); Orders(); _line2 = Tale.Clues.Count > had ? "A pause, half a second too long. That was worth something." : "\"I hear nothing, I see nothing, and I am off at two.\""; return; }
            if (ui.Button(x + 272, by, 330, 50, wrong ? "Not this one" : can ? "Say: it was you" : "Three clues first", can, Act.Answer2, can)) { var r = Act1(m => m.Accuse(Me, i)); _line2 = r.Message; if (r.Ok) { Hud.Toast(r.Message, Pal.Gold, 9); Shut(); } return; } if (i == 0 && InLog("interest") && ui.Button(x + 614, by, 250, 50, "About the interest", true, Act.Answer3)) { Greet("name0"); return; } if (Bye(ui)) Shut();
        }
        private static void Hand(Ui ui, string id)
        {
            var c = StoryBook.Contacts.First(k => k.Id == id); var mine = Tale.Crew.FirstOrDefault(m => m.Id == id); Sheet(ui, 330, c.Name + ", " + c.Role.ToLowerInvariant(), _line2 != "" ? _line2 : c.Text, out float x, out float y, out float w); y = Mathf.Max(y, ui.H - 210); float by = ui.H - 36 - 66;
            if (mine == null)
            {
                ui.Text("Skill", x, y, 22, Pal.Dim); Pips(ui, x + 60, y + 14, c.Skill); ui.Text($"Takes {c.Cut * 100:0} % of every job", x + 220, y, 22, Pal.Dim); ui.Text(Does(c.Role), x + 520, y, 22, Pal.Cream); if (ui.Button(x, by, 420, 50, Tale.Crew.Count >= 4 ? "There are four chairs" : "Hire for " + Session.Money(c.Price) + " from the car", Tale.Crew.Count < 4 && My.Boot >= c.Price, Act.Answer1, true)) { _line2 = Act1(m => m.Hire(Me, id)).Message; if (_mob.Chapter == null) Shut(); return; }
            }
            else
            {
                ui.Circle(x + 8, y + 14, 8, MoodTone(mine)); ui.Text(MoodOf(mine), x + 26, y, 22, Pal.Cream); ui.Text($"Takes {c.Cut * 100:0} %", x + 440, y, 22, Pal.Dim); string t = c.Role switch { "Distraction" => _drawT > 0 ? "Everybody looks already" : CanDraw ? "Make them look at you" : "Enough for tonight", "Insider" => "Which doors are watched?", "Forger" => "What do they have on me?", "Spotter" => "Who is looking?", _ => "Is the car ready?" };
                if (ui.Button(x, by, 360, 50, t, c.Role != "Distraction" || CanDraw, Act.Answer1, true)) { if (c.Role == "Distraction") { Draw(); Shut(); return; } _line2 = Tells(c.Role); return; } if (ui.Button(x + 372, by, 180, 50, "Let go", Tale.Job == null, Act.None)) { var r = Act1(m => m.LetGo(Me, id)); Hud.Toast(r.Message, Pal.Cream, 7); Shut(); return; }
            }
            if (Bye(ui)) Shut();
        }
        private static void Pips(Ui ui, float x, float y, int n) { for (int i = 0; i < 5; i++) ui.Circle(x + i * 20, y, 7, i < n ? Pal.Gold : new Color(.28f, .23f, .19f)); }
        private static string Does(string role) => role switch { "Spotter" => "Warns you before it gets hot", "Driver" => "Waits for you with a car", "Forger" => "Papers, pages, signatures", "Distraction" => "Everybody looks the other way", _ => "Knows doors, stairs and fuses" };
        /// <summary>What a member of the crew knows: all of it is what the library says at this moment.</summary>
        private static string Tells(string role)
        {
            switch (role)
            {
                case "Spotter": { var me = _mode.Place; var by = _mob.Observers.Where(o => !o.Off && Sight.Clarity(o, me.x, me.z, .8, 0) > .15).Select(o => o.Kind == EyeKind.Camera ? "a camera" : o.Name).Distinct().Take(4).ToList(); return by.Count == 0 ? "\"Here? Nobody. You could dance.\"" : "\"At this moment: " + string.Join(", ", by) + ".\""; }
                case "Insider": { var shut = _mob.Observers.Where(o => o.Goal.Kind == GoalKind.GuardDoor).Select(o => Exits.Find(o.Goal.ExitId)?.Name.ToLowerInvariant()).Where(n => n != null).Distinct().ToList(); var best = Exits.All.Where(e => e.Outside && _mob.ExitProblem(Me, e.Id) == "").OrderByDescending(e => _mob.ExitChance(Me, e.Id)).FirstOrDefault(); return (shut.Count == 0 ? "\"Nobody stands at a door tonight." : "\"They stand at " + string.Join(" and ", shut) + ".") + (best == null ? "\"" : $" I would take {best.Name.ToLowerInvariant()}: {GuestGame.Odds100(_mob.ExitChance(Me, best.Id))}.\""); }
                case "Forger": { var f = _mob.Eye.File(My.Person.DossierId); return f == null ? "\"On this face? Not a line. It is a beautiful blank page.\"" : f.InBlackBook ? "\"You are in the black book. The drawing is unkind, but it is you.\"" : f.Stage >= Casino.Mob.Stage.Noticed ? "\"There is a file. Thin, but somebody sharpened a pencil for it.\"" : "\"A name on a card. Nothing that a new hat would not cure.\""; }
                default: return "\"Engine warm, radio off. If they come after you, I am by the front door.\"";
            }
        }

        // ---- jobs

        private static void Jobs(Ui ui)
        {
            var l = _mob.JobsOpen; float h = Mathf.Max(1, l.Count) * 192 + 170, w = 1100, x = ui.W / 2 - w / 2, y = ui.H / 2 - h / 2; ui.Panel(x, y, w, h); ui.Center("Jobs", ui.W / 2, y + 44, 42, Pal.Gold, Face.Serif); y += 84; if (l.Count == 0) ui.Center("Nothing tonight. Ask again tomorrow.", ui.W / 2, y + 40, 25, Pal.Cream);
            foreach (var j in l)
            {
                ui.Round(x + 30, y, w - 60, 180, 14, new Color(.12f, .095f, .075f, .95f)); ui.Text(j.Title, x + 52, y + 12, 28, Pal.Gold, 0, Face.Serif); ui.Text("Worth " + Session.Money(j.Take), x + w - 52, y + 14, 25, Pal.Win, 1, Face.Digits); ui.Paragraph(j.Text, x + 52, y + 48, w - 300, 20, Pal.Cream); var roles = j.Phases.SelectMany(p => p.Options).Select(o => o.Role).Where(r => r != "").Distinct().ToList(); float rx = x + 52; foreach (var r in roles) { bool has = IdOfRole(r) != null; ui.Circle(rx + 6, y + 158, 6, has ? Pal.Win : new Color(.35f, .28f, .24f)); ui.Text(r, rx + 18, y + 146, 19, has ? Pal.Cream : Pal.Dim); rx += Ui.Width(r, 19) + 46; }
                if (ui.Button(x + w - 230, y + 104, 176, 52, "Do it", Tale.Job == null, Act.None, true)) { var r = Act1(m => m.StartJob(Me, j.Id)); if (r.Ok) { Hud.Toast("The job is on. The gold mark shows where it begins.", Pal.Gold, 7); Shut(); } else Say(r); return; } y += 192;
            }
            ui.Center("Green: you have somebody for that. A calm bar, a better safe house and the right people raise every chance.", ui.W / 2, y + 14, 19, Pal.Dim, Face.Text, w - 60); if (ui.Button(ui.W / 2 - 90, y + 32, 180, 46, "Back", true, Act.Menu)) Shut();
        }
        private static string _jobLine = "", _jobWho = ""; private static bool _jobOk; private static int _jobTrouble;
        /// <summary>One step of a job. The chance is the number that the library throws the dice with.</summary>
        private static void JobStep(Ui ui, float dt)
        {
            if (_scene > 0) { bool over = Tale.Job == null; Sheet(ui, 260, _jobOk ? "It works" : "That did not go as planned", _jobLine, out _, out _, out _); Trouble(ui, over ? _jobTrouble : Tale.Job.Trouble); if (_scene > 1) { _scene -= dt; return; } if (Bye(ui, over ? "Good" : "Go on") || ui.Key(Act.Confirm)) { bool bad = Tale.Job != null && Tale.Job.Blown; Shut(); if (bad) Open(Leaf.Blown); } return; }
            var j = Tale.Job; if (j == null || j.Blown) { Shut(); return; } var ph = j.Def.Phases[j.Phase]; Sheet(ui, 440, j.Def.Title + $"   {j.Phase + 1} of {j.Def.Phases.Length}", ph.Text, out float x, out float y, out float w); Trouble(ui, j.Trouble); y = ui.H - 330;
            for (int i = 0; i < ph.Options.Length; i++)
            {
                var o = ph.Options[i]; double c = _mob.JobChance(i); string id = o.Role == "" ? null : IdOfRole(o.Role); if (ui.Button(x, y, 640, 56, o.Text, true, Foot[i])) { int k = i, was = j.Trouble, news = _mob.News.Count == 0 ? 0 : _mob.News[_mob.News.Count - 1].Number; var r = Act1(m => m.DoJob(Me, k)); _jobTrouble = Tale.Job?.Trouble ?? was; _jobOk = Tale.Job != null ? Tale.Job.Trouble == was : _mob.News.Any(n => n.Number > news && n.Text.Contains(o.Works)); if (Tale.Job == null && !_jobOk) _jobTrouble = was + 1; _jobLine = (_jobOk ? o.Works : o.Fails) + (Tale.Job == null ? " " + r.Message : ""); _scene = 2.2f; if (id != null && FigureOf(id) is Actor f) { f.M.P.Gesture(1); if (o.Role == "Distraction") { f.M.P.Feel(Mood.Cheer, 5); Crowd.Heads(f.M.P.HeadAt, 14, .8); } } Sound.Play(_jobOk ? "blip" : "door", null, .7f, _jobOk ? 1.2f : .6f); return; }
                ui.Text((c * 100).ToString("0") + " %", x + 740, y + 9, 30, c > .65 ? Pal.Win : c > .45 ? Pal.Gold : Pal.Lose, 1, Face.Digits); ui.Text(o.Role == "" ? "You alone" : id != null ? Tale.Crew.First(m => m.Id == id).Who.Name : "Nobody for this: " + o.Role.ToLowerInvariant(), x + 770, y + 14, 21, o.Role != "" && id == null ? Pal.Lose : Pal.Dim); y += 66;
            }
            if (Bye(ui, "Not yet")) Shut();
        }
        private static void Trouble(Ui ui, int n) { float x = ui.W / 2 + Mathf.Min(1180, ui.W - 340) / 2 - 190, y = ui.H; _ = y; float top = _scene > 0 ? ui.H - 260 - 36 : ui.H - 440 - 36; ui.Text("Trouble", x, top + 22, 21, Pal.Dim); for (int i = 0; i < 3; i++) ui.Circle(x + 94 + i * 24, top + 36, 8, i < n ? Pal.Lose : new Color(.28f, .23f, .19f)); }
        private static void Blown(Ui ui)
        {
            var j = Tale.Job; if (j == null || !j.Blown) { Shut(); return; } var l = Tale.Crew.Where(c => c.HeldUntil == 0).ToList(); Sheet(ui, 300 + (l.Count + 1) * 60, "It went wrong", j.Def.Blown + "\nSomebody has to stay behind, so that the others get away.", out float x, out float y, out float w); y = ui.H - 60 - (l.Count + 1) * 60; string who = null; if (ui.Button(x, y, 620, 52, "I stay. The others go", true, Act.Answer1, true)) who = ""; ui.Text("They will remember it. So will the chair", x + 640, y + 12, 21, Pal.Dim); y += 60;
            for (int i = 0; i < l.Count; i++) { if (ui.Button(x, y, 620, 52, l[i].Who.Name + " stays", true, i < 3 ? Foot[i + 1] : Act.None)) who = l[i].Id; ui.Text("Back in two evenings, and hurt", x + 640, y + 12, 21, Pal.Dim); y += 60; } if (who == null) return; Shut(); var r = Act1(m => m.LeaveBehind(Me, who)); Hud.Toast(r.Message, Pal.Cream, 9);
        }

        // ---- the Boss's table: the library deals and decides; this page shows the last hand until the player asks for the next

        private sealed class Shown { public List<int> Mine, His; public int Open; public string Text; public bool Over; } private static Shown _shownHand;
        private static string HandName(List<int> cards) { var v = HandEvaluator.Evaluate(cards.Select(BossTable.CardOf).ToList()); return v.Category switch { HandCategory.HighCard => "Nothing yet, only a high card", HandCategory.OnePair => "A pair", HandCategory.TwoPair => "Two pairs", HandCategory.ThreeOfAKind => "Three of a kind", HandCategory.Straight => "A straight", HandCategory.Flush => "A flush", HandCategory.FullHouse => "A full house", _ => "Better than a full house" }; }
        private static void Table(Ui ui)
        {
            var t = Tale.Table; if (t == null && _shownHand == null) { Shut(); return; } float cx = ui.W / 2; ui.Rect(0, 0, ui.W, ui.H, Pal.Hex("#120D0B")); ui.Sprite(Shapes.Soft, cx - 1000, -260, 2000, 1300, new Color(1, .8f, .5f, .13f)); ui.Sprite(Shapes.Circle, cx - 820, 350, 1640, 900, Pal.Hex("#3A2417")); ui.Sprite(Shapes.Circle, cx - 780, 378, 1560, 850, Pal.Hex("#14503A")); ui.Sprite(Shapes.Soft, cx - 600, 380, 1200, 560, new Color(1, 1, .8f, .1f));
            // Mr. Sunday, against the light; the left ear is the one that is on the right for you
            var dark = Pal.Hex("#231A15"); ui.Round(cx - 150, 236, 300, 170, 70, dark); ui.Circle(cx - 66, 168, 13, Pal.Hex("#7E5D45")); bool ear = _shownHand == null && t != null && t.Tell.Contains("ear"); float mv = ear ? Mathf.Sin(Time.time * 9) * 2.5f : 0; ui.Circle(cx + 66 + mv, 168 - Mathf.Abs(mv), 13, Pal.Hex("#7E5D45")); ui.Sprite(Shapes.Circle, cx - 62, 88, 124, 164, Pal.Hex("#8E6A4E")); ui.Round(cx - 60, 82, 120, 44, 22, Pal.Hex("#C9C3B8")); ui.Circle(cx - 24, 164, 5, Pal.Ink); ui.Circle(cx + 24, 164, 5, Pal.Ink); ui.Rect(cx - 18, 212, 36, 4, Pal.Hex("#5A3226")); ui.Rect(cx - 3, 260, 6, 110, Pal.Burgundy);
            var mine = _shownHand?.Mine ?? t.Yours; int open = _shownHand?.Open ?? t.HisOpenCard; var his = _shownHand?.His; void Cards(float y, float cw, Func<int, Texture> f) { float gap = cw * 1.12f, x0 = cx - gap * 2 - cw / 2; for (int i = 0; i < 5; i++) { ui.Round(x0 + i * gap - 2, y + 3, cw + 6, cw * 1.4f + 4, 8, new Color(0, 0, 0, .35f)); ui.Texture(f(i), x0 + i * gap, y, cw, cw * 1.4f, Color.white); } }
            Cards(416, 92, i => his != null && his.Count == 5 ? Art.Card(BossTable.CardOf(his[i])) : i == 0 ? Art.Card(BossTable.CardOf(open)) : Art.CardBack); Cards(636, 124, i => Art.Card(BossTable.CardOf(mine[i])));
            void Pile(float x, float y, int n, string who) { for (int i = 0; i < n; i++) { float px = x + i / 5 * 46 - (n - 1) / 5 * 23, py = y - i % 5 * 9; ui.Sprite(Shapes.Circle, px - 20, py - 12, 40, 26, Pal.Ink); ui.Sprite(Shapes.Circle, px - 19, py - 12, 38, 22, i % 5 == 4 ? Pal.Gold : Pal.Burgundy); } ui.Center(who + ": " + n, x, y + 42, 24, Pal.Cream); } Pile(cx - 510, 720, t?.YourChips ?? (_won ? 26 : 0), "You"); Pile(cx - 470, 520, t?.HisChips ?? (_won ? 0 : 26), "Mr. Sunday");
            ui.Center(HandName(mine), cx, 836, 23, Pal.Gold); float tx = cx + 372, tw = Mathf.Min(430, ui.W / 2 - 392); if (_shownHand != null)
            {
                ui.Paragraph(_shownHand.Text, tx, 480, tw, 23, Pal.Cream, Face.Serif); if (ui.Button(cx - 150, 880, 300, 62, _shownHand.Over ? "Stand up" : "Next hand", true, Act.Confirm, true)) { bool over = _shownHand.Over; _shownHand = null; _line2 = ""; if (over || t == null) Shut(); } return;
            }
            ui.Paragraph(_line2 != "" ? _line2 : $"Hand {t.Hand}. {t.Tell}", tx, 480, tw, 24, Pal.Cream, Face.Serif); ui.Paragraph(t.HeRaised ? "He has raised by two chips." : "He has put in one chip and waits.", tx, 690, tw, 23, t.HeRaised ? Pal.Gold : Pal.Dim); if (_line2 != "") { if (ui.Button(cx - 150, 880, 300, 62, "Look at the cards", true, Act.Confirm, true)) _line2 = ""; return; }
            string move = null; float b = cx - 480; if (ui.Button(b, 880, 230, 66, "Fold", true, Foot[0], false, "costs 1")) move = "fold"; if (ui.Button(b + 243, 880, 230, 66, "Call", true, Foot[1], false, t.HeRaised ? "for 3" : "for 1")) move = "call"; if (ui.Button(b + 486, 880, 230, 66, "Raise", true, Foot[2], true, t.HeRaised ? "for 5" : "for 3")) move = "raise"; if (My.Knows("leg_story") && !My.Knows("leg_said")) { if (ui.Button(b + 729, 880, 230, 66, "\"The horse?\"", true, Foot[3], false, "once")) move = "leg"; } if (ui.Button(cx - 100, 966, 200, 46, "Take a break", true, Act.Menu)) { Shut(); return; } if (move == null) return;
            var keep = new Shown { Mine = t.Yours.ToList(), Open = t.HisOpenCard }; var res = Act1(m => m.PlayBossHand(Me, move)); keep.Text = res.Message; keep.Over = Tale.Table == null; if (t.HisShown.Count == 5) keep.His = t.HisShown.ToList(); _won = keep.Over && res.Ok; _shownHand = keep; Sound.Play(move == "fold" ? "card_slide" : "card_deal", null, .8f);
        }
        private static bool _won;

        // ---- the end, and the list

        private static void Ending(Ui ui)
        {
            var l = _mob.EndingsOpen; bool more = l.Any(k => k.Item1 == "sea") && l.All(k => k.Item1 != "bakery"); float h = (more ? 300 : 260) + l.Count * 76, w = 860, x = ui.W / 2 - w / 2, y = ui.H / 2 - h / 2; ui.Panel(x, y, w, h); ui.Center("What now?", ui.W / 2, y + 52, 46, Pal.Gold, Face.Serif); ui.Center("It is done. One question is left, and nobody can answer it for you.", ui.W / 2, y + 106, 24, Pal.Cream, Face.Text, w - 80); y += 146; foreach (var (id, name) in l) { if (ui.Button(x + 60, y, w - 120, 62, name)) { End(id); return; } y += 76; } if (more) { ui.Center("There is one more way. It belongs to somebody who bakes, and he only talks downstairs.", ui.W / 2, y + 12, 20, Pal.Dim, Face.Text, w - 80); y += 36; } if (ui.Button(ui.W / 2 - 110, y + 14, 220, 50, "Not tonight", true, Act.Menu)) { _later = true; Shut(); }
        }
        private static void Over(Ui ui)
        {
            var l = Finished; if (l.Count == 0) { Shut(); return; } var f = l[l.Count - 1]; float cx = ui.W / 2; ui.Rect(0, 0, ui.W, ui.H, Pal.Hex("#0C0A10")); string e = Tale.Ending; var glow = e == "sea" ? new Color(.4f, .7f, .9f, .3f) : e == "bakery" ? new Color(1, .7f, .35f, .35f) : e == "chair" ? new Color(.7f, .15f, .12f, .3f) : e == "house" ? new Color(1, .62f, .2f, .38f) : e == "topple" ? new Color(.35f, .45f, .8f, .22f) : new Color(1, .9f, .6f, .3f); ui.Sprite(Shapes.Soft, cx - 900, 60, 1800, 720, glow); Scene(ui, e, cx, 330);
            ui.Center(f[0], cx, 90, 54, Pal.Gold, Face.Serif); ui.Panel(cx - 560, 500, 1120, 440); ui.Paragraph(_ended, cx - 510, 530, 1020, 25, Pal.Cream, Face.Serif); ui.Center($"{Count(f[1], "evening")}   {Count(f[2], "escape")}   caught {Count(f[3], "time")}   {Count(f[4], "headstone")}   {Session.Money(decimal.Parse(f[5]))} from jobs", cx, 806, 23, Pal.Gold); if (ui.Button(cx - 400, 850, 390, 62, "Go on without a story", true, Act.Confirm, true)) Shut(); if (ui.Button(cx + 10, 850, 390, 62, "A new story", true, Act.None, false, "A new face, the same money")) { Shut(); NewStory(); }
        }
        private static void Scene(Ui ui, string e, float cx, float y)
        {
            switch (e)
            {
                case "sea": ui.Circle(cx + 160, y - 60, 54, Pal.Hex("#F3D9A0")); for (int i = 0; i < 5; i++) ui.Rect(cx - 420 + i * 30, y + 40 + i * 16, 840 - i * 60, 6, new Color(.6f, .8f, .9f, .5f - i * .07f)); ui.Round(cx - 330, y - 40, 150, 80, 6, Pal.Hex("#3B4654")); ui.Rect(cx - 280, y - 14, 24, 30, Pal.Hex("#FFD98A")); break;
                case "chair": ui.Round(cx - 90, y - 150, 180, 230, 40, Pal.Hex("#5A1518")); ui.Round(cx - 74, y - 134, 148, 190, 30, Pal.Hex("#7B1F22")); ui.Round(cx - 120, y + 30, 240, 60, 20, Pal.Hex("#5A1518")); ui.Rect(cx - 100, y + 90, 14, 50, Pal.Black); ui.Rect(cx + 86, y + 90, 14, 50, Pal.Black); break;
                case "house": // the front with a new sign: the old name is still on the ladder
                    ui.Round(cx - 300, y - 150, 600, 270, 10, Pal.Hex("#4A1E1C")); ui.Round(cx - 270, y - 128, 540, 74, 12, Pal.Hex("#140C0A")); ui.Outline(cx - 270, y - 128, 540, 74, 12, Pal.Gold); ui.Center(Session.Player.Name.ToUpperInvariant() + "'S", cx, y - 91, 44, Pal.Hex("#FFD98A"), Face.Serif, 500); for (int i = 0; i < 14; i++) { ui.Circle(cx - 262 + i * 40.3f, y - 134, 5, i % 2 == 0 ? Pal.Hex("#FFE9B0") : Pal.Hex("#A8642C")); }
                    ui.Round(cx - 62, y - 30, 124, 150, 6, Pal.Hex("#FFDFA0")); ui.Rect(cx - 1, y - 30, 3, 150, Pal.Hex("#7A5A2C")); for (int s = -1; s < 2; s += 2) ui.Round(cx + s * 180 - 60, y - 24, 120, 84, 6, Pal.Hex("#F3C878")); ui.Rect(cx + 246, y - 140, 6, 262, Pal.Hex("#A98240")); ui.Rect(cx + 286, y - 140, 6, 262, Pal.Hex("#A98240")); for (int i = 0; i < 8; i++) ui.Rect(cx + 246, y - 120 + i * 32, 46, 5, Pal.Hex("#A98240")); ui.Round(cx + 320, y + 84, 190, 38, 6, Pal.Hex("#241A15"), -6); ui.Center("LUCKY BREAK", cx + 415, y + 103, 19, Pal.Hex("#7A5A4A"), Face.Bold, 0, -6); break;
                case "topple": // the big lamp is off, the town behind it is on
                    ui.Circle(cx + 300, y - 110, 38, Pal.Hex("#E9E2C8")); ui.Circle(cx + 316, y - 120, 35, Pal.Hex("#12141F")); for (int i = 0; i < 15; i++) { float bh = 40 + i * 47 % 90, bx = cx - 420 + i * 57; if (Mathf.Abs(bx + 24 - cx) < 130) continue; ui.Rect(bx, y + 120 - bh, 48, bh, Pal.Hex("#1B2236")); for (int k = 0; k < 6; k++) if ((i * 5 + k * 3) % 4 < 3) ui.Rect(bx + 8 + k % 2 * 20, y + 130 - bh + k / 2 * 20, 10, 10, Pal.Hex("#FFD27A")); }
                    ui.Round(cx - 110, y - 60, 220, 180, 8, Pal.Hex("#15131A")); ui.Rect(cx - 5, y - 110, 10, 52, Pal.Hex("#2A2630")); ui.Circle(cx, y - 122, 34, Pal.Hex("#2A2630")); ui.Circle(cx, y - 122, 27, Pal.Hex("#3A3640")); ui.Center("LUCKY BREAK", cx, y - 30, 24, Pal.Hex("#3E3844")); break;
                case "bakery": ui.Round(cx - 210, y - 130, 420, 250, 12, Pal.Hex("#6B4326")); ui.Round(cx - 180, y - 40, 230, 130, 6, Pal.Hex("#FFDFA0")); ui.Round(cx + 80, y - 50, 90, 170, 6, Pal.Hex("#4A2C18")); for (int i = 0; i < 3; i++) ui.Round(cx - 164 + i * 72, y + 46, 60, 32, 15, Pal.Hex("#A8642C")); ui.Round(cx - 230, y - 100, 460, 42, 10, Pal.Hex("#A33A2A")); break;
                default: ui.Round(cx - 120, y - 150, 110, 260, 4, Pal.Hex("#7A5A2C")); ui.Round(cx + 10, y - 150, 110, 260, 4, Pal.Hex("#7A5A2C")); ui.Circle(cx - 26, y - 10, 7, Pal.Gold); ui.Circle(cx + 26, y - 10, 7, Pal.Gold); for (int i = 0; i < 6; i++) { float px = cx - 330 + i * 130; if (Mathf.Abs(px - cx) < 100) continue; ui.Circle(px, y + 20, 20, Pal.Hex("#2A2230")); ui.Round(px - 24, y + 40, 48, 76, 20, Pal.Hex("#2A2230")); } break;
            }
        }

        // ---- the journal: story, crew, notes

        private static int _tab; private static bool _sure;
        private static string Short(string name) { foreach (var cut in new[] { " from ", " and ", "," }) { int i = name.IndexOf(cut); if (i > 0) return name.Substring(0, i); } return name; }
        private static void Member(Ui ui, CrewMember m, float x, ref float y, float w) { ui.Round(x - 6, y, w + 12, 50, 10, new Color(.12f, .095f, .075f, .95f)); ui.Circle(x + 16, y + 25, 8, MoodTone(m)); ui.Text(Short(m.Who.Name), x + 36, y + 10, 23, Pal.Cream, 0, Face.Bold); ui.Text(m.Who.Role, x + w * .29f, y + 11, 21, Pal.Dim); ui.Text(MoodOf(m), x + w * .48f, y + 11, 21, MoodTone(m)); ui.Text($"{m.Who.Cut * 100:0} %", x + w - 12, y + 11, 21, Pal.Gold, 1, Face.Digits); y += 56; }

        // ---- the first question

        private static string Count(string n, string what) => n + " " + what + (n == "1" ? "" : "s");
        /// <summary>A page covers the middle of the screen: messages go to the edge above it, one at a time.</summary>
        public static bool PageOpen => On && _held;
        private static void Question(Ui ui)
        {
            float cx = ui.W / 2, y = 700; ui.Center("How would you like to play?", cx, y, 27, Pal.Gold, Face.Serif); bool story = ui.Button(cx - 430, y + 28, 280, 78, "The story", true, Act.Confirm, true, "Chapters, a crew, an ending"), free = ui.Button(cx - 140, y + 28, 280, 78, "Free play", true, Act.None, false, "Only you and the house"), quiet = ui.Button(cx + 150, y + 28, 280, 78, "Quiet house", true, Act.None, false, "No mob at all"); if (!story && !free && !quiet) return; _slot.State["mob_told"] = "1"; if (quiet) { Change("quiet"); return; } _card = Card.None; if (story) StartStory(); Session.Save();
        }

        // ---- outside: works in front of any room that stands in Rooms, a drawn page or a model

        /// <summary>True: the safe house has the page. In the car park only a small list is added.</summary>
        private static bool StoryRoom(Ui ui, IMobPlace room, float dt)
        {
            if (!StoryOn) return false; if (Where == MobPlace.Home) { House(ui, room is Page); return true; } if (Where != MobPlace.CarPark) return false; float x = ui.W - 400, y = 150; var l = new List<ContactDef>(); foreach (var c in StoryBook.Contacts) if (c.Role == "Driver" && Tonight(c.Id)) l.Add(c); bool wide = _list || Ui.Robot || room is Page; float step = wide ? 122 : 48; ui.Panel(x, y, 370, 112 + l.Count * step); ui.Text("Drivers for hire, and home", x + 22, y + 14, 23, Pal.Dim); y += 52;
            // on foot the mouse looks around, so every line has a key
            for (int i = 0; i < l.Count; i++) { var c = l[i]; ui.Text(c.Name, x + 22, y + 2, 23, Pal.Cream, 0, Face.Bold); if (wide) ui.Paragraph(c.Text, x + 22, y + 40, 326, 17, Pal.Dim); if (ui.Button(x + 190, y - 2, 160, 38, "Hire " + Session.Money(c.Price), Tale.Crew.Count < 4 && My.Boot >= c.Price, Foot[i])) { Say(Act1(m => m.Hire(Me, c.Id))); return true; } y += step; } if (ui.Button(x + 20, y, 330, 44, "To the safe house", My.Talk == null && !My.Gone, Foot[l.Count])) { Do(m => m.Go(Me, MobPlace.Car)); if (My.Talk == null) Do(m => m.Go(Me, MobPlace.Home)); Orders(); return true; } return false;
        }
        private static void House(Ui ui, bool drawn)
        {
            float cx = ui.W / 2, px = cx + 40, pw = Mathf.Min(720, ui.W / 2 - 80); if (drawn) Den(ui, px - 40); ui.Panel(px, 60, pw, 960); float x = px + 30, y = 84, w = pw - 60; ui.Text("The safe house", x, y, 40, Pal.Gold, 0, Face.Serif); y += 60; string last = ""; for (int i = _mob.News.Count - 1; i >= 0; i--) if (_mob.News[i].Player == Me) { last = _mob.News[i].Text; break; } y += Mathf.Min(90, ui.Paragraph(last, x, y, w, 20, Pal.Dim)) + 16; ui.Text("In the car", x, y, 22, Pal.Dim); ui.Text(Session.Money(My.Boot), x + w, y - 2, 27, Pal.Win, 1, Face.Digits); y += 44;
            for (int i = 0; i < 5; i++) { ui.Circle(x + 12, y + 14, 10, i <= Tale.Hideout ? Pal.Gold : new Color(.28f, .23f, .19f)); ui.Text(GuestGame.Hideouts[i], x + 34, y, 22, i <= Tale.Hideout ? Pal.Cream : Pal.Dim); if (i == Tale.Hideout + 1) { decimal cost = GuestGame.HideoutPrices[i]; if (ui.Button(x + w - 210, y - 6, 210, 38, "Buy for " + Session.Money(cost), My.Boot >= cost)) { Say(Act1(m => m.ImproveHideout(Me))); return; } } y += 40; } ui.Text("Every step: a better mood, and 2 % on every job.", x, y, 18, Pal.Dim); y += 40;
            ui.Text(Tale.Crew.Count == 0 ? "Nobody lives here but you." : "Your people", x, y, 22, Pal.Dim); y += 32; foreach (var m in Tale.Crew) { float ty = y; Member(ui, m, x, ref y, w); _ = ty; } y = Mathf.Max(y + 6, 760); if (ui.Button(x, y, w, 54, Tale.Job != null ? "A job is on: " + JobTitle(Tale.Job.Id) : "Plan a job", Tale.Job == null, Act.Answer1)) { Open(Leaf.Jobs); return; } y += 62; if (ui.Button(x, y, w, 54, _mob.Chapter != null ? "Read the journal: " + _mob.Chapter.Title : "Read the journal", true, Act.Answer2)) { _card = Card.Journal; _tab = 0; return; } y += 70;
            if (My.Gone) { if (ui.Button(x, y, w * .6f - 6, 60, "The next evening", true, Act.Confirm, true)) Next(); if (ui.Button(x + w * .6f + 6, y, w * .4f - 6, 60, "Main menu", true, Act.Menu)) Leave(); } else if (ui.Button(x, y, w, 60, "Back to the casino", true, Act.Menu, true)) { Enter(MobPlace.Car); if (My.Talk == null) Enter(MobPlace.CarPark); }
        }
        /// <summary>A drawing of the room; every step that was bought can be seen in it. A model takes its place through Rooms.</summary>
        private static void Den(Ui ui, float w)
        {
            int n = Tale.Hideout; ui.Rect(0, 0, ui.W, ui.H, Pal.Hex(n > 1 ? "#3A2C26" : "#2A2422")); ui.Rect(0, 760, ui.W, 320, Pal.Hex(n > 1 ? "#4A3020" : "#33261C")); for (int i = 0; i < 7; i++) ui.Rect(0, 800 + i * 44, ui.W, 2, new Color(0, 0, 0, .3f)); float s = n >= 1 ? 1 : .5f; ui.Sprite(Shapes.Soft, w * .5f - 520, -60, 1040, 900, new Color(1, .8f, .5f, .22f * s + .06f)); ui.Rect(w * .5f - 1, 0, 3, 170, Pal.Black); ui.Circle(w * .5f, 184, 18, Pal.Hex("#FFE9B0"));
            float vw = n >= 4 ? 380 : 170, vx = 90; ui.Round(vx - 10, 190, vw + 20, 250, 6, Pal.Hex("#5B4632")); ui.Rect(vx, 200, vw, 230, Pal.Hex("#0D1424")); if (n >= 4) { for (int i = 0; i < 9; i++) { float bh = 60 + i * 53 % 110; ui.Rect(vx + 8 + i * 41, 430 - bh, 34, bh, Pal.Hex("#1B2236")); for (int k = 0; k < 6; k++) if ((i * 7 + k * 3) % 4 < 2) ui.Rect(vx + 13 + i * 41 + k % 2 * 14, 438 - bh + k / 2 * 18, 8, 9, Pal.Hex("#FFD27A")); } ui.Center("LUCKY BREAK", vx + 200, 300, 24, Pal.Hex("#FF6A4A")); } else ui.Rect(vx + vw / 2 - 3, 200, 6, 230, Pal.Hex("#5B4632"));
            ui.Round(70, 830, 300, 60, 20, Pal.Hex("#8C8373")); ui.Round(80, 812, 84, 34, 14, Pal.Hex("#C9C0AE")); ui.Round(170, 822, 200, 50, 14, Pal.Hex("#5C3A3A")); if (n >= 2) { ui.Round(w * .52f, 330, 150, 330, 60, Pal.Hex("#A98240")); ui.Round(w * .52f + 12, 342, 126, 306, 50, Pal.Hex("#8FA5AC")); ui.Rect(w * .52f + 40, 390, 8, 180, new Color(1, 1, 1, .25f), 20); } if (n >= 3) { ui.Rect(w * .76f, 330, 150, 430, Pal.Hex("#6B4A2B")); ui.Rect(w * .76f + 14, 346, 122, 170, Pal.Hex("#5A3C22")); ui.Rect(w * .76f + 14, 534, 122, 210, Pal.Hex("#5A3C22")); ui.Circle(w * .76f + 130, 560, 7, Pal.Gold); }
            for (int i = 0; i < Tale.Crew.Count; i++) { if (Tale.Crew[i].HeldUntil > 0) continue; float x = w * .44f + i * w * .13f; var c = Pal.Hex(Hands.First(h => h.Id == Tale.Crew[i].Id).Top); ui.Circle(x, 640, 34, Pal.Hex("#B98A68")); ui.Round(x - 36, 604, 72, 34, 17, Pal.Hex("#3A2A20")); ui.Round(x - 54, 676, 108, 160, 34, c); if (n < 1) ui.Center(Tale.Crew[i].Who.Name.Split(' ')[0], x, 880, 18, Pal.Cream); } if (n >= 1) { ui.Round(w * .36f, 800, w * .56f, 34, 8, Pal.Hex("#7A5230")); ui.Rect(w * .4f, 834, 18, 130, Pal.Hex("#5E3E24")); ui.Rect(w * .87f, 834, 18, 130, Pal.Hex("#5E3E24")); ui.Round(w * .55f, 782, 110, 18, 3, Pal.Hex("#E8E0CC")); ui.Round(w * .7f, 772, 24, 28, 6, Pal.Hex("#B5432F")); }
        }
    }
}
