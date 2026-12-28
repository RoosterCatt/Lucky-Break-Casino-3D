using System;
using System.Collections.Generic;
using System.Linq;
using Casino.Mob;
using UnityEngine;

namespace Lbc
{
    /// <summary>The journal: tabs above, on the left the list, on the right what was chosen, large and complete. Nothing is cut off, and every step says how it is done.</summary>
    public static partial class GuestMob
    {
        /// <summary>A page has the whole screen: no bar, no money, no messages above it (messages wait).</summary>
        internal static bool WholePage => On && (_card == Card.Journal || _card == Card.Story && (_page == Leaf.Act || _page == Leaf.End || _page == Leaf.Over));
        private static string Whole(LogEntry e)
        {
            var q = e.Def.Quest; if (e.Done) return q.Done; string t = q.Text; if (e.Way < 0) { foreach (var k in q.Ways) t += "\n" + k.Name + ": " + k.Text; return t; } foreach (var s in q.Ways[e.Way].Steps) t += "\n\u2022 " + s.Text + Progress(e.Id, s) + ". " + How(s, GiverOf(e.Id)); return t;
        }
        internal const string Builders = "This floor is still being built. It opens in a later update.";
        private static int _actOpen, _top; private static string _turn = "", _chosen = ""; private static bool _cut; private static readonly Color Rule = new Color(1, .93f, .8f, .13f), Unlit = new Color(.28f, .23f, .19f), Soft = Pal.Hex("#CFC3A8");

        /// <summary>In plain words: where to go and what to press for this kind of step.</summary>
        private static string How(StepDef s, Role who = null)
        {
            string use = Keys.Name(Act.Use), word = Keys.Name(Act.Word), k = s.Key; int c = k.IndexOf(':'); string kind = c < 0 ? k : k.Substring(0, c), what = c < 0 ? "" : k.Substring(c + 1); if (Later(s)) return Builders;
            switch (kind)
            {
                case "carried": return "Win money at any table, then walk out of the front door. What you won counts as soon as you stand in the car park.";
                case "pay": return "The money must lie in your car: go out, use your car and put money into the boot. Then press Pay on this page.";
                case "backdoor": return "Slip out by a side way, not the front door: the side door, the kitchen, the laundry chute. Stand there and press " + use + ". It does not always work.";
                case "kitchen": return "Go through the staff door to the kitchen and press " + use + ".";
                case "wear": return "Go to your car outside, open the wardrobe and put it on. If you do not own it, the man with the clothes in the car park sells it. Then walk in.";
                case "clue": return "One clue comes with every evening. Faster: ask the smoker in the car park, or go to one of the six suspects and choose \"Ask about that night\".";
                case "accuse": return "Compare your clues with the six suspects on the right of this page. Go to the one who fits every clue and choose \"Say: it was you\".";
                case "favour": return My.Favour != null ? "You owe this: " + My.Favour.Text : "Go to " + (who?.Name ?? "the person of this quest") + ", choose \"Ask for a job\", and do what they want.";
                case "gossipdeed": return "Talk to different people of the house or guests (" + use + "), or to the smoker in the car park. The same person counts once an evening.";
                case "home": return "Go out to your car and drive home.";
                case "cleanhome": return "The bar at the top left shows how suspicious you are. Go out and drive home while it still says \"Nobody\". Small bets and few big wins keep it low.";
                case "facetrip": return "Win at least $300, walk out, change your clothes at your car, and go in again. Each time with another look.";
                case "crew": return "The tab \"Your people\" shows who can do this and where to find them tonight. Talk to them and hire them from the money in your car.";
                case "job": return "First hire people (tab \"Your people\"). Then go to your car and drive home: jobs are planned there.";
                case "shares": return "Buy pieces of the house from the people who sell them. The tab \"The house\" shows what you own and whom to ask.";
                case "wins": return "Win a round at any game. Every win counts, small ones too.";
                case "met": return "Walk up to them and press " + use + ".";
                case "rich": return "Win at the tables. The money in your pocket and in the car counts together, what you borrowed does not.";
                case "boss": case "fact": return s.Tip;
                case "ride": { int f = what.Length > 0 ? what[0] - '0' : 2; return "Own " + Session.Money(FloorBook.All[Mathf.Clamp(f, 1, 6) - 1].Price) + " (what you borrowed does not count) and keep the danger bar low, then step into the lift and choose floor " + f + "."; }
                case "rounds": return what == "up" ? "Play on floor 2 or higher. Any game and any bet." : "Sit down at any " + what.ToLowerInvariant() + " table. Any bet counts, winning or losing.";
                case "deed": return what == "SmallTalk" ? "Walk up to somebody, press " + use + " and talk. The same person counts once an evening." : what == "Tip" ? "Stand near a guard or a floor boss, press " + word + " and choose \"Tip $10\"." : what == "Drink" ? "Go to a bar, press " + use + " and take a drink that is not coffee." : s.Tip;
            }
            return s.Tip;
        }

        // ---- the frame of all pages

        private static readonly string[] Tabs = { "The story", "Your people", "Notes", "The house", "Your team" }; private static readonly int[] TabRow = { 0, 1, 3, 2, 4 };
        /// <summary>Dark ground, tabs and the line of facts. Gives back where the page may draw. True: another tab was chosen.</summary>
        private static bool Frame(Ui ui, out float x, out float y, out float w, out float h)
        {
            ui.Navigate(); w = Mathf.Min(ui.W - 160, 1720); x = ui.W / 2 - w / 2; float top = 44; ui.Rect(0, 0, ui.W, ui.H, new Color(.025f, .02f, .018f, .72f)); ui.Round(x - 48, top - 14, w + 96, 1010, 20, new Color(.055f, .046f, .04f, .985f)); float tx = x;
            if (_tab == 4 && !HasTeam) _tab = 0; foreach (int i in TabRow) { if (i == 4 && !HasTeam) continue; float tw = Ui.Width(Tabs[i], 30, Face.Bold) + 36; bool on = _tab == i; if (ui.Area(tx - 18, top, tw, 62, Tabs[i])) { _tab = i; _top = 0; y = h = 0; return true; } ui.Text(Tabs[i], tx, top + 11, 30, on ? Pal.Gold : Pal.Dim, 0, Face.Bold); if (on) ui.Rect(tx, top + 62, tw - 36, 4, Pal.Gold); tx += tw + 14; }
            float fx = x + w; void Fact(string what, string how, Color c) { ui.Text(how, fx, top + 14, 26, c, 1, Face.Digits); fx -= Ui.Width(how, 26, Face.Digits) + 10; ui.Text(what, fx, top + 17, 21, Pal.Dim, 1); fx -= Ui.Width(what, 21) + 34; }
            Fact("In the car", Session.Money(My.Boot), Pal.Cream); Fact("Wallet", Session.Money(Wallet), Pal.Cream); Fact("Evening", _mob.Evening.ToString(), Pal.Cream); ui.Rect(x - 48, top + 66, w + 96, 1, Rule); y = top + 92; h = 800; return false;
        }
        /// <summary>The buttons under the page.</summary>
        private static void LogFoot(Ui ui)
        {
            float w = Mathf.Min(ui.W - 160, 1720), x = ui.W / 2 - w / 2, y = 972; ui.Rect(x - 48, y - 14, w + 96, 1, Rule);
            if (Tale.On) { if (ui.Button(x, y, 210, 46, GoalShown ? "Goal line: on" : "Goal line: off")) _slot.State["story_line"] = GoalShown ? "off" : "on"; if (ui.Button(x + 222, y, 230, 46, _sure ? "Really start again?" : "Start again", !Hunted && My.Talk == null, Act.None, false, null, _sure ? Pal.Lose : (Color?)null)) { if (_sure) { _sure = false; _card = Card.None; NewStory(); return; } _sure = true; } }
            if (ui.Button(x + w - 210, y, 210, 46, "Close", true, Act.Menu) || ui.Key(Act.Journal) && Time.frameCount - _logAt > 1) { _card = Card.None; _sure = false; }
        }
        private static int _logAt; private static int _logSeen = -9;
        private static void StoryJournal(Ui ui)
        {
            if (Time.frameCount - _logSeen > 1) _logAt = Time.frameCount; _logSeen = Time.frameCount; if (Frame(ui, out float x, out float y, out float w, out float h)) return;
            switch (_tab) { case 0: if (Quests(ui, x, y, w, h)) return; break; case 1: PeoplePage(ui, x, y, w, h); break; case 2: Journal(ui, x, y, w, h); break; case 4: TeamPage(ui, x, y, w, h); break; default: HousePage(ui, x, y, w, h); break; } if (_card == Card.Journal) LogFoot(ui); else _sure = false;
        }

        // ---- quests: the list and the chosen one

        /// <summary>True: a button changed something, this picture is not drawn on.</summary>
        private static bool Quests(Ui ui, float x, float y, float w, float h)
        {
            if (!Tale.On) { ui.Text("The story", x, y + 10, 46, Pal.Gold, 0, Face.Serif); ui.Paragraph("Quests, people with secrets, and a way up through all floors of the house. You can play at every table without it.", x, y + 84, Mathf.Min(w, 900), 27, Pal.Cream); if (ui.Button(x, y + 200, 340, 64, "Start the story", !Hunted && My.Talk == null, Act.None, true)) { StartStory(); _tab = 0; return true; } return false; }
            int now = _mob.Act?.Number ?? 1; if (_actOpen < 1 || _actOpen > now) _actOpen = now; bool old = _actOpen < now, over = Tale.Finished; float lw = 520, row = 74; var open = OpenLog(); var main = _mob.LogOf(_actOpen).ToList(); if (!old) foreach (var e in open) if (!e.Def.Side && e.Def.Act != _actOpen) main.Insert(0, e);
            var list = new List<(string head, LogEntry? e)>(); void Group(string head, IEnumerable<LogEntry> what) { var l = what.ToList(); if (l.Count == 0) return; list.Add((head, null)); foreach (var e in l) list.Add((null, e)); } Group("MAIN STORY", main.Where(e => !e.Done)); if (!old) Group("SMALL JOBS", open.Where(e => e.Def.Side)); Group("DONE", main.Where(e => e.Done));
            // the act above the list
            ui.Text("Act " + _actOpen + (over ? ", finished" : old ? ", over" : ""), x, y - 6, 20, Pal.Dim); { string t = ActBook.Acts[_actOpen - 1].Title; float room = now > 1 ? lw - 122 : lw, tw = Ui.Width(t, 32, Face.Serif); ui.Text(t, x, y + 16 + (tw > room ? 3 : 0), tw > room ? 32 * room / tw : 32, Pal.Gold, 0, Face.Serif); } if (now > 1) { if (ui.Button(x + lw - 104, y + 4, 46, 46, "<", _actOpen > 1)) { _actOpen--; _top = 0; _chosen = ""; return true; } if (ui.Button(x + lw - 50, y + 4, 46, 46, ">", _actOpen < now)) { _actOpen++; _top = 0; _chosen = ""; return true; } }
            float ly = y + 72, lh = h - 72; if (AtEnd) { if (ui.Button(x, ly, lw - 4, 56, "Decide how it ends", true, Act.None, true)) { _later = false; Open(Leaf.End); return true; } ly += 70; lh -= 70; }
            var rows = list.Where(r => r.e != null).Select(r => r.e.Value).ToList(); if (rows.Count > 0 && rows.All(e => e.Id != _chosen)) _chosen = (Pinned() is LogEntry p && rows.Any(e => e.Id == p.Id) ? p : rows[0]).Id;
            float need = 0; foreach (var r in list) need += r.head != null ? 44 : row; int most = 0; float rest = need; while (rest > lh - 40 && most < list.Count) { rest -= list[most].head != null ? 44 : row; most++; } float wheel = Ui.Robot || GameRoot.Testing ? 0 : Input.mouseScrollDelta.y; if (wheel != 0) _top -= Math.Sign(wheel); _top = Mathf.Clamp(_top, 0, most); float ry = ly; int last = list.Count;
            for (int i = _top; i < list.Count; i++)
            {
                var (head, item) = list[i]; if (ry + (head != null ? 44 + row : row) > ly + lh - (need > lh ? 40 : 0)) { last = i; break; } if (head != null) { ui.Text(head, x, ry + 14, 19, Pal.Dim, 0, Face.Bold); ry += 44; continue; }
                var e = item.Value; var q = e.Def.Quest; bool on = e.Id == _chosen, pin = !e.Done && Pinned()?.Id == e.Id; if (ui.Area(x, ry, lw - 4, row - 6, q.Title, on)) { _chosen = e.Id; _turn = ""; return true; }
                var step = e.Done || e.Way < 0 ? null : q.Ways[e.Way].Steps.FirstOrDefault(s => _mob.Progress(e.Id, s) < s.Needed); string line = e.Done ? "Done" : e.Way < 0 ? "Choose how you do it" : Ready(e) ? "All done here" : step == null ? "" : step.Text; float side = e.Def.Side ? Ui.Width(Session.Money(e.Def.Reward), 21, Face.Digits) + 14 : pin ? 76 : 0;
                ui.Text(Cut(q.Title, lw - 56 - side, 25, Face.Bold), x + 22, ry + 7, 25, e.Done ? Pal.Dim : Pal.Cream, 0, Face.Bold); ui.Text(Cut(line, lw - 56, 20), x + 22, ry + 38, 20, on && !e.Done ? Pal.Gold : Pal.Dim); if (e.Def.Side) ui.Text(Session.Money(e.Def.Reward), x + lw - 22, ry + 9, 21, Pal.Win, 1, Face.Digits); else if (pin) ui.Text("tracked", x + lw - 22, ry + 11, 18, Pal.Gold, 1); ry += row;
            }
            if (need > lh) { if (ui.Button(x, ly + lh - 36, 110, 34, "Up", _top > 0)) { _top--; return true; } if (ui.Button(x + 118, ly + lh - 36, 110, 34, "Down", last < list.Count)) { _top++; return true; } } if (rows.Count == 0) ui.Paragraph("Nothing is open here.", x, ly + 8, lw, 24, Pal.Dim);
            ui.Rect(x + lw + 22, y - 6, 1, h, Rule); float dx = x + lw + 58, dw = Mathf.Min(x + w - dx, 1040); foreach (var e in rows) if (e.Id == _chosen) return Detail(ui, e, dx, y, dw, h); return false;
        }
        private static bool Detail(Ui ui, LogEntry e, float x, float y, float w, float h)
        {
            var q = e.Def.Quest; float by = y + h - 60, ty = y - 6; var who = e.Done ? null : GiverOf(e.Id); string from = e.Def.Side ? "Small job for " + e.Def.From : who != null ? "Ask " + who.Name : ""; if (from != "") ui.Text(from, x, ty, 20, Pal.Dim); if (e.Def.Side) ui.Text("Reward " + Session.Money(e.Def.Reward), x + w, ty, 22, Pal.Win, 1, Face.Bold); ty += 26; ui.Text(q.Title, x, ty, 42, Pal.Gold, 0, Face.Serif); ty += 66;
            if (e.Done) { ui.Paragraph(q.Done, x, ty, w, 25, Soft); return false; } bool ways = e.Way < 0 || _turn == e.Id; ty += ui.Paragraph(Ready(e) ? "Everything is ready. The way up opens in a later update, and the story goes on there." : q.Text, x, ty, w, 24, Soft) + 22;
            if (ways)
            {
                ui.Text(e.Way < 0 ? "CHOOSE HOW YOU DO IT" : "ANOTHER WAY (what is done stays done)", x, ty, 19, Pal.Dim, 0, Face.Bold); ty += 36; for (int i = 0; i < q.Ways.Length; i++)
                { var k = q.Ways[i]; string first = k.Steps[0].Text; for (int j = 1; j < k.Steps.Length; j++) first += ", then " + k.Steps[j].Text.Substring(0, 1).ToLowerInvariant() + k.Steps[j].Text.Substring(1); first += "."; float th = Lines(k.Text, w - 60, 21) * 21 * 1.32f + Lines(first, w - 60, 20) * 20 * 1.32f + 66; if (ty + th > by + (e.Way < 0 ? 60 : 0)) th = Mathf.Max(80, by - ty); if (ui.Area(x, ty, w, th, k.Name, i == e.Way, i < 4 ? Foot[i] : Act.None)) { Choose(e.Id, i); _turn = ""; return true; } ui.Text(k.Name, x + 28, ty + 12, 26, Pal.Cream, 0, Face.Bold); ui.Text(Keys.Name(Foot[Mathf.Min(i, 3)]), x + w - 22, ty + 13, 22, Pal.Cream, 1, Face.Bold); float a = ui.Paragraph(k.Text, x + 28, ty + 46, w - 60, 21, Pal.Dim); ui.Paragraph(first, x + 28, ty + 48 + a, w - 60, 20, Pal.Gold); ty += th + 12; }
                if (e.Way >= 0 && ui.Button(x, by, 180, 50, "Back")) { _turn = ""; return true; } return false;
            }
            ui.Text(q.Ways.Length > 1 ? "WHAT TO DO: " + q.Ways[e.Way].Name.ToUpperInvariant() : "WHAT TO DO", x, ty, 19, Pal.Dim, 0, Face.Bold); ty += 38;
            foreach (var s in q.Ways[e.Way].Steps)
            {
                double p = _mob.Progress(e.Id, s); bool ok = p >= s.Needed, later = Later(s); ui.Ring(x + 14, ty + 17, 13, ok ? Pal.Win : later ? Unlit : Pal.Gold); if (ok) { ui.Circle(x + 14, ty + 17, 13, Pal.Win); ui.Center("\u2713", x + 14, ty + 17, 19, Pal.Ink); } string much = Progress(e.Id, s).Trim(); ui.Text(Cut(s.Text, w - 50 - (much == "" ? 0 : Ui.Width(much, 22, Face.Bold) + 20), 26, Face.Bold), x + 44, ty, 26, ok || later ? Pal.Dim : Pal.Cream, 0, Face.Bold); if (much != "") ui.Text(much, x + w, ty + 3, 22, ok ? Pal.Dim : Pal.Gold, 1, Face.Bold); ty += 37;
                if (!ok) { ty += ui.Paragraph(How(s, who), x + 44, ty, w - 50, 21, Pal.Dim); if (s.Needed > 1) { ui.Bar(x + 44, ty + 8, w - 44, 6, Mathf.Clamp01((float)(p / s.Needed)), Pal.Gold); ty += 18; } } ty += 18;
            }
            if (q.Id == "name") Suspects(ui, x, ref ty, w, by); bool pinned = Pinned()?.Id == e.Id; float bx = x; if (ui.Button(bx, by, 240, 50, pinned ? "Tracked" : "Track this quest", !pinned, Act.None, !pinned)) { Pin = e.Id; return true; } bx += 252; if (q.Ways.Length > 1) { if (ui.Button(bx, by, 200, 50, "Another way")) { _turn = e.Id; return true; } bx += 212; }
            decimal due = _mob.DueFor(e.Id); if (due > 0) { decimal pay = Math.Min(due, Math.Floor(My.Boot)); if (ui.Button(bx, by, 260, 50, pay > 0 ? "Pay " + Session.Money(pay) : "No money in the car", pay > 0, Act.None, true)) { Pay(e.Id, pay); return true; } } return false;
        }
        /// <summary>Clues and the six who may have talked, side by side; who does not fit is struck out.</summary>
        private static void Suspects(Ui ui, float x, ref float y, float w, float to)
        {
            float half = w * .42f, top = y; ui.Text("YOUR CLUES", x, y, 19, Pal.Dim, 0, Face.Bold); ui.Text("WHO IT COULD BE", x + half + 30, y, 19, Pal.Dim, 0, Face.Bold); y += 32; float a = y; if (Tale.Clues.Count == 0) a += ui.Paragraph("None yet.", x, a, half, 21, Soft); foreach (var clue in Tale.Clues) a += ui.Paragraph("\u2022 " + clue, x, a, half, 21, Pal.Cream) + 4;
            float b = y; for (int i = 0; i < 6 && b < to - 34; i++) { bool no = Tale.WrongNames.Contains(i) || !Fits(i); string s = Cut(GuestGame.SuspectText(i), w - half - 30, 20); ui.Text(s, x + half + 30, b, 20, no ? new Color(.45f, .38f, .33f) : Pal.Cream); if (no) ui.Rect(x + half + 26, b + 14, Ui.Width(s, 20) + 8, 2, new Color(.45f, .38f, .33f)); b += 32; } y = Mathf.Max(a, b);
        }
        private static int Lines(string s, float w, float size) { int n = 1; float line = 0; foreach (var word in s.Split(' ')) { float a = Ui.Width(word + " ", size); if (line + a > w && line > 0) { n++; line = 0; } line += a; } return n; }

        // ---- the other pages

        private static void PeoplePage(Ui ui, float x, float y, float w, float h)
        {
            ui.Text("Your people", x, y - 4, 40, Pal.Gold, 0, Face.Serif); ui.Text($"{Tale.Crew.Count} of 4 chairs taken.   Safe house: {GuestGame.Hideouts[Tale.Hideout].ToLowerInvariant()}", x, y + 50, 22, Pal.Dim); y += 96; if (Tale.Crew.Count == 0) { ui.Text("Nobody works for you yet.", x, y, 25, Pal.Cream); y += 44; } foreach (var m in Tale.Crew) Member(ui, m, x + 6, ref y, w - 12); y += 24; ui.Text("PEOPLE YOU CAN HIRE", x, y, 19, Pal.Dim, 0, Face.Bold); y += 36; if (Tale.Chapter < 1) { ui.Paragraph("They turn up after the first quest of the story.", x, y, w, 24, Pal.Cream); return; }
            float[] at = { 0, .24f, .38f, .50f, .60f, .70f }; string[] heads = { "Name", "Good at", "Skill", "Price", "", "Where tonight" }; for (int i = 0; i < 6; i++) if (heads[i] != "") ui.Text(heads[i], x + 18 + w * at[i], y, 19, Pal.Dim); y += 32; int n = 0;
            foreach (var c in StoryBook.Contacts) { if (InCrew(c.Id) || y > 900) continue; bool here = Tonight(c.Id); string where = c.Role == "Driver" ? "Car park" : !here || _mob.Chapter?.Id == "name" ? "Another evening" : World.ZoneAt(SpotNear(Hands.First(k => k.Id == c.Id).X, Hands.First(k => k.Id == c.Id).Z))?.name ?? "In the hall"; if (n++ % 2 == 0) ui.Round(x, y - 3, w, 42, 8, new Color(1, .93f, .8f, .035f)); ui.Text(c.Name, x + 18, y, 24, here ? Pal.Cream : Pal.Dim, 0, Face.Bold); ui.Text(c.Role, x + 18 + w * at[1], y + 2, 22, Pal.Dim); Pips(ui, x + 26 + w * at[2], y + 18, c.Skill); ui.Text(Session.Money(c.Price), x + 18 + w * at[3], y + 2, 22, Pal.Gold, 0, Face.Digits); ui.Text(where, x + 18 + w * at[5], y + 2, 22, here ? Pal.Cream : Pal.Dim); y += 42; }
        }
        private static void HousePage(Ui ui, float x, float y, float w, float h)
        {
            var s = _mob.Shares; ui.Text("Pieces of the house", x, y - 4, 40, Pal.Gold, 0, Face.Serif); ui.Paragraph("Whoever owns 51 % of the Lucky Break decides what happens in it. The pieces are sold in person, a few on every floor.", x, y + 52, Mathf.Min(w, 1100), 23, Soft); y += 140; ui.Text("Yours", x, y, 21, Pal.Dim); ui.Text(s.Percent + " %", x + w, y - 14, 44, Pal.Cream, 1, Face.Digits); y += 44; ui.Bar(x, y, w, 16, s.Percent / 100f, Pal.Gold); ui.Rect(x + w * .51f, y - 8, 3, 32, Pal.Cream); ui.Text("51 % is the house", x + w * .51f, y + 28, 19, Pal.Dim, .5f); y += 84;
            ui.Text("How closely they watch your buying", x, y, 21, Pal.Dim); y += 34; float a = (float)s.Attention; ui.Bar(x, y, w * .4f, 10, a / 100, a >= 75 ? Pal.Lose : a >= 50 ? Pal.Gold : Pal.Win); y += 50; float half = w * .48f, l = y, r = y; ui.Text("WHAT YOU OWN", x, l, 19, Pal.Dim, 0, Face.Bold); l += 36; if (s.Held.Count == 0) ui.Text("Nothing yet.", x, l, 24, Pal.Cream); foreach (var k in s.Held) { var lot = ShareList.Find(k.Lot); ui.Text(lot.Name, x, l, 23, Pal.Cream); ui.Text(lot.Percent + " %", x + half, l, 23, Pal.Gold, 1, Face.Digits); l += 34; if (l > 900) break; }
            ui.Text("WHOM TO ASK", x + w - half, r, 19, Pal.Dim, 0, Face.Bold); r += 36; bool any = false; foreach (var c in ShareList.Contacts) if (c.Floor <= HouseRules.Built && _mob.KnowsContact(c.Floor)) { any = true; ui.Text(c.Name, x + w - half, r, 23, Pal.Cream); ui.Text("Floor " + c.Floor, x + w, r, 21, Pal.Dim, 1); r += 34; } if (!any) ui.Paragraph("You do not know a seller yet. Talk to the people of the story on every floor.", x + w - half, r, half, 23, Pal.Cream);
        }
        private static void Journal(Ui ui, float x, float y, float w, float h)
        {
            ui.Text("Notes", x, y - 4, 40, Pal.Gold, 0, Face.Serif); float to = y + h; ui.Text("Escapes " + My.Escapes + "     Caught " + My.TimesCaught + "     Headstones " + _mob.Graves.Count, x + w, y + 14, 22, Pal.Dim, 1); y += 62; if (My.Favour is Favour f) { ui.Text("YOU OWE A FAVOUR", x, y, 19, Pal.Dim, 0, Face.Bold); y += 30; y += ui.Paragraph(f.Title + ". " + f.Text, x, y, w, 24, Pal.Gold) + 22; }
            var done = Tale.On ? Finished : null; if (done != null && done.Count > 0) { ui.Text("FINISHED STORIES", x, y, 19, Pal.Dim, 0, Face.Bold); y += 32; for (int i = Math.Max(0, done.Count - 3); i < done.Count; i++) { ui.Text($"{done[i][0]}:  {Count(done[i][1], "evening")}, {Count(done[i][4], "headstone")}", x, y, 22, Pal.Cream); ui.Text(done[i][6], x + w, y, 20, Pal.Dim, 1); y += 32; } y += 16; }
            ui.Text("LATEST", x, y, 19, Pal.Dim, 0, Face.Bold); y += 36; bool any = false; for (int i = _mob.News.Count - 1; i >= 0 && y < to - 30; i--) { var n = _mob.News[i]; if (n.Player != Me && n.Player != 0) continue; any = true; Glyph(ui, n.Icon, x + 14, y + 16, n.Delta > 0 ? Pal.Lose : n.Delta < 0 ? Pal.Win : Pal.Gold, n.Delta); y += Mathf.Max(34, ui.Paragraph(n.Text, x + 44, y, w - 50, 22, Soft)) + 8; } if (!any) ui.Text("Nothing has happened yet.", x, y, 24, Pal.Cream);
        }
        /// <summary>Only the lift is missing, and its floor is not built yet.</summary>
        private static bool Ready(LogEntry e) { if (e.Done || e.Way < 0) return false; bool wait = false; foreach (var s in e.Def.Quest.Ways[e.Way].Steps) if (_mob.Progress(e.Id, s) < s.Needed) { if (!Later(s)) return false; wait = true; } return wait; }
        private static readonly Dictionary<(string, float, int), string[]> _lines_ = new Dictionary<(string, float, int), string[]>();
    }
}
