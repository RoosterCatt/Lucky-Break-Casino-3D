using System;
using System.Collections.Generic;
using System.Linq;
using Casino.Manager;
using Casino.Mob;
using UnityEngine;

namespace Lbc
{
    /// <summary>The desk of the family: office, people, security, business, files, ways out; the file of one visitor; cards and endings.
    /// Shown is only what Clues, Evidence and ProvenAs say about a visitor.</summary>
    public sealed partial class OwnerMode
    {
        private enum Desk { None, Office, People, Security, Business, Files, Ways }
        private static readonly (Desk d, string name)[] Desks = { (Desk.Office, "Office"), (Desk.People, "People"), (Desk.Security, "Security"), (Desk.Business, "Business"), (Desk.Files, "Files"), (Desk.Ways, "Ways out") };
        private static readonly Measure[] Measures = (Measure[])Enum.GetValues(typeof(Measure)); private static readonly Gear[] Gears = (Gear[])Enum.GetValues(typeof(Gear)); private static readonly Venture[] Ventures = (Venture[])Enum.GetValues(typeof(Venture)); private static readonly Color Row = new Color(1, 1, 1, .045f), Off = new Color(.3f, .26f, .2f);
        private Desk _desk; private int _deskPage, _sending; private bool _newPeople; private string _sure = ""; private float _sureT, _cardT; private int _cardAge; private string _cardSeen = "";

        /// <summary>A button that asks once more before it does something that cannot be undone.</summary>
        private bool Sure(Ui ui, string id, float x, float y, float w, float h, string label, bool on, Color? tone = null) { bool ask = _sure == id; if (!ui.Button(x, y, w, h, ask ? "Sure?" : label, on, Act.None, ask, null, tone)) return false; if (ask) { _sure = ""; return true; } _sure = id; _sureT = 4; return false; }
        private static string Cash(decimal v) => (v > 0 ? "+" : "") + Session.Money(Math.Round(v));
        private static Color Heat(double v) => v > 65 ? Pal.Lose : v > 35 ? Pal.Gold : Pal.Win;
        private static string RoleName(SoldierRole r) => r == SoldierRole.CameraOperator ? "Camera operator" : r == SoldierRole.PitBoss ? "Pit boss" : r.ToString();
        private static string RoleText(SoldierRole r) => r switch { SoldierRole.Guard => "Stands at a door, a table or the vault. Keeps the Marina out.", SoldierRole.Scout => "Poses as a guest and watches people. The best eyes on the floor.", SoldierRole.CameraOperator => "Sees as much as your cameras do.", SoldierRole.PitBoss => "Knows the tables, and has a feeling.", SoldierRole.Cleaner => "Things are tidy afterwards. Nobody asks what things.", SoldierRole.Fixer => "Has friends in dull offices. The law cools down faster.", SoldierRole.Forger => "Beautiful handwriting. All of them.", SoldierRole.Accountant => "Rounds so well that it hardly shows.", _ => "Somebody's nephew." };
        /// <summary>What a boss can see of somebody's loyalty: a rough word, and nothing at all of people with a good poker face.</summary>
        private static (string, Color) Feeling(Soldier p) => p.Nerve >= 68 ? ("Hard to read", Pal.Dim) : p.Loyalty >= 70 ? ("Devoted", Pal.Win) : p.Loyalty >= 45 ? ("Seems content", Pal.Cream) : p.Loyalty >= 22 ? ("Grumbles", Pal.Gold) : ("Looks at the door", Pal.Lose);
        private static string BossWord(double a) => a <= 0 ? "Content" : a < 1 ? "Counting" : a < 2 ? "Displeased" : "One more mistake";

        // ---- text without waiting: Ui.Paragraph measures every beginning of every line, which stops the picture for up to 70 ms at the first long card

        private static readonly float[][] _letters = new float[4][]; private static readonly Dictionary<(string, float, float, int), string[]> _broken = new Dictionary<(string, float, float, int), string[]>(); private static readonly List<string> _lines = new List<string>();
        /// <summary>Width of a text from the widths of its letters. The letters are measured behind the loading picture.</summary>
        private static float Long(string s, float size, Face face = Face.Text) { var l = _letters[(int)face]; if (l == null) { l = _letters[(int)face] = new float[95]; float one = Ui.Width("n", 100, face), two = Ui.Width("nn", 100, face); for (int i = 0; i < 95; i++) l[i] = Mathf.Max(0, Ui.Width("n" + (char)(32 + i) + "n", 100, face) - two) / one; } float w = 0; for (int i = 0; i < s.Length; i++) { int c = s[i] - 32; w += c >= 0 && c < 95 ? l[c] : l['e' - 32]; } return w * Ui.Width("n", size, face); }
        /// <summary>Like Ui.Paragraph; first = how many lines may be drawn already (a long text appears line by line within a few pictures).</summary>
        private static float Flow(Ui ui, string s, float x, float y, float width, float size, Color? c = null, Face face = Face.Text, float align = 0, int first = 999)
        {
            var lines = Broken(s, width, size, face); float high = High(size, face); for (int i = 0; i < lines.Length && i < first; i++) ui.Text(lines[i], x + width * align, y + i * high, size, c, align, face); return lines.Length * high;
        }
        private static float High(float size, Face face) => Ui.Width("n", size, face) / Mathf.Max(1e-4f, Unit(face)) * 1.32f;
        /// <summary>How high <see cref="Flow"/> will be, so that a box is made for the text and not the other way round.</summary>
        private static float Height(string s, float width, float size, Face face = Face.Text) => Broken(s, width, size, face).Length * High(size, face);
        private static string[] Broken(string s, float width, float size, Face face)
        {
            var key = (s, width, size * Ui.TextScale, (int)face); if (!_broken.TryGetValue(key, out var lines)) { _lines.Clear(); foreach (string para in s.Split('\n')) { float w = 0, gap = Long(" ", size, face); int from = 0, at = 0; while (at < para.Length) { int end = para.IndexOf(' ', at); if (end < 0) end = para.Length; float ww = Long(para.Substring(at, end - at), size, face); if (w > 0 && w + gap + ww > width * .985f) { _lines.Add(para.Substring(from, at - from).TrimEnd()); from = at; w = ww; } else w += (w > 0 ? gap : 0) + ww; at = end + 1; } _lines.Add(para.Substring(from)); } if (_broken.Count > 900) _broken.Clear(); _broken[key] = lines = _lines.ToArray(); }
            return lines;
        }
        private static readonly float[] _units = new float[4]; private static float Unit(Face f) { if (_units[(int)f] == 0) { float was = Ui.TextScale; Ui.TextScale = 1; _units[(int)f] = Ui.Width("n", 100, f) / 100; Ui.TextScale = was; } return _units[(int)f]; }
        /// <summary>A new panel is built over a few pictures, some rows in each, because every new line of text costs up to 0.2 ms once.</summary>
        private int _age, _fileAge; private string _ageOf = "", _fileOf = ""; private bool Early(int row) => row >= _age * 2;

        // ---- always on screen

        private bool FamilyInterface(Ui ui, float dt)
        {
            if (_fam == null) return false; FamilyClock.Begin(); if ((_sureT -= dt) <= 0) _sure = ""; _cardT += dt; bool cam = _cam >= 0; if (cam) CameraView(ui, dt); FamilyClock.End("camera view"); return cam;
        }
        /// <summary>Over the normal owner screen from above: strip, buttons, desk or file, signs, ticker.</summary>
        private void FamilyAbove(Ui ui)
        {
            if (_fam == null) { if ((!GameRoot.Testing || FamilyInTests) && Saves.House != null && ui.Button(20, 120 + 62 * 9 + 20, 128, 54, "Family", _g.PendingDecision == null, Act.None, false, "off")) _invite = true; return; } FamilyClock.Begin(); if (_tab != Tab.None && _desk != Desk.None) _desk = Desk.None; Strip(ui); float y = 120 + 62 * 9 + 20;
            if (ui.Button(20, y, 128, 54, "Family", true, Act.None, _desk != Desk.None && _desk != Desk.Security)) Open(_desk == Desk.None ? Desk.Office : Desk.None); if (ui.Key(Act.Security)) Open(_desk == Desk.Security ? Desk.None : Desk.Security); if (ui.Button(20, y + 62, 128, 54, "Cameras", _g.PendingDecision == null, Act.Cameras)) { CameraOn(0); return; }
            if (_desk != Desk.None) { FamilyClock.End("screens"); FamilyClock.Begin(); DeskPanel(ui); FamilyClock.End("desk"); FamilyClock.Begin(); } if (_pick != null || _pickGuest != 0) _who = _man = 0; if (_who != 0) { FamilyClock.End("screens"); FamilyClock.Begin(); FilePanel(ui); FamilyClock.End("file"); FamilyClock.Begin(); } else if (_man != 0) ManCard(ui); Heads(ui); Said(ui, Time.deltaTime); Ticker(ui);
            int ring = _who != 0 ? _who : _man; if (ring != 0 && _men.TryGetValue(ring, out var m)) { _ring.SetActive(true); _ring.transform.SetPositionAndRotation(new Vector3(m.P.T.position.x, .02f, m.P.T.position.z), Quaternion.identity); _ring.transform.localScale = new Vector3(1.1f, 1, 1.1f); } FamilyClock.End("screens");
        }
        private void Open(Desk d) { _desk = d; _deskPage = 0; if (d != Desk.None) _tab = Tab.None; }
        private bool FamilyEscape() { if (_fam == null) return false; if (_sending != 0) _sending = 0; else if (_who != 0 || _man != 0) _who = _man = 0; else if (_desk != Desk.None) _desk = Desk.None; else return false; return true; }

        private void Strip(Ui ui)
        {
            float w = Mathf.Min(560, ui.W / 2 - 710 - 30); if (w < 200) return; ui.Panel(20, 14, w, 78); bool wide = w > 480; float c = wide ? (w - 40) / 4 : (w - 32) / 2; void Bar(int i, string n, double v, Color col) { float x = 38 + i * c; ui.Text(n, x, 26, 18, Pal.Dim); ui.Bar(x, 58, c - 22, 11, (float)v / 100, col); }
            Bar(0, "Respect", _fam.Respect, _fam.Respect > 50 ? Pal.Win : _fam.Respect > 25 ? Pal.Gold : Pal.Lose); Bar(1, "The law", _fam.Law, Heat(_fam.Law)); if (!wide) return; float x2 = 38 + 2 * c; ui.Text("The Boss", x2, 26, 18, Pal.Dim); for (int i = 0; i < 3; i++) ui.Circle(x2 + 9 + i * 26, 63, 8, _fam.BossAnger >= i + 1 ? Pal.Lose : _fam.BossAnger > i ? Pal.Gold : Off); float x3 = 38 + 3 * c; int d = _fam.DaysToEnvelope; ui.Text("Envelope", x3, 26, 18, Pal.Dim); ui.Text(d == 0 ? "tonight" : d + (d == 1 ? " day" : " days"), x3, 50, 20, d == 0 && _fam.Envelope < _fam.EnvelopeAsked ? Pal.Lose : _fam.Envelope >= _fam.EnvelopeAsked ? Pal.Win : Pal.Cream, 0, Face.Bold);
        }
        // ---- three kinds of messages, three places: answers under the money bar, notes of the people at the bottom right, news of the house at the bottom left

        private string _said = ""; private Color _saidC; private float _saidT; private bool _saidSerif;
        /// <summary>What somebody answers to an order. A newer message at the top of the screen takes the place.</summary>
        private void Say(string text, Color c, float seconds = 0, bool serif = false) { if (string.IsNullOrEmpty(text)) return; GameRoot.Ui.ClearToasts(); _said = text; _saidC = c; _saidSerif = serif; _saidT = seconds > 0 ? seconds : Mathf.Clamp(text.Length * .06f, 3, 10); }
        /// <summary>A card, a report or an ending has the screen for itself; the notes wait behind it.</summary>
        private bool Quiet => _g.Phase == GamePhase.Closed || _g.Phase == GamePhase.Lost || _g.PendingDecision != null || _invite || FamilyCard || FamilyOver;
        private static void Hint(Ui ui, string t, float cx, float cy, Color c) { float w = Ui.Width(t, 21, Face.Bold) + 32; ui.Round(cx - w / 2, cy - 18, w, 36, 10, Pal.Glass); ui.Center(t, cx, cy, 21, c); }
        private bool RightPanel => _who != 0 || _man != 0 || _pick != null || _pickGuest != 0;
        /// <summary>The part of the screen that no panel covers, from left to right.</summary>
        private void Free(Ui ui, out float left, out float right) { left = _cam >= 0 ? 380 : _walk ? 20 : _desk != Desk.None || _tab != Tab.None ? 940 : 164; right = RightPanel ? ui.W - 510 : ui.W - 24; }
        private void Said(Ui ui, float dt)
        {
            if (Quiet) return;             if (_sending == 0 && ((_saidT -= dt) <= 0 || _said == "" || ui.Noted)) { _said = ""; return; } bool send = _sending != 0; string text = send ? "Click the person that " + (SoldierOf(_sending)?.Name ?? "") + " should watch" : _said; Face face = _saidSerif && !send ? Face.Serif : Face.Bold; Free(ui, out float l, out float r);
            float size = 24, w = Mathf.Min(760, r - l - 20, Long(text, size, face) * 1.03f + 48), h = Height(text, w - 40, size, face) + 24, x = (l + r - w) / 2, y = _cam >= 0 ? 126 : 108; ui.Round(x, y, w, h, 12, Pal.Glass); ui.Outline(x, y, w, h, 12, Pal.GoldDark); Flow(ui, text, x + 20, y + 9, w - 40, size, send ? Pal.Gold : _saidC, face, .5f);
        }
        private void Ticker(Ui ui)
        {
            if (Quiet) return;             Free(ui, out _, out float right); float w = Mathf.Min(440, right - 740), y = ui.H - (_g.Phase == GamePhase.Preparing ? 124 : 78 /* above the button of the phone */); if (_cam >= 0) y = ui.H - 30; else if (w < 260) { w = Mathf.Min(440, right - 170); y = ui.H - 224; } /* a small window with a file open: above the news, not beside them */ for (int i = _told.Count - 1; i >= 0; i--) { var t = _told[i]; float a = Mathf.Clamp01((10 - t.at) / 2), h = Height(t.text, w - 28, 18) + 14; y -= h + 6; ui.Round(right - w, y, w, h, 8, new Color(.04f, .03f, .025f, .82f * a)); Flow(ui, t.text, right - w + 14, y + 5, w - 28, 18, Pal.A(t.c, a)); }
        }

        // ---- the desk

        private void DeskPanel(Ui ui)
        {
            float x = 164, y = 112, w = 760, h = ui.H - 220; Solid(ui, x, y, w, h); float tw = (w - 110) / Desks.Length; for (int i = 0; i < Desks.Length; i++) if (ui.Button(x + 24 + i * tw, y + 18, tw - 6, 44, Desks[i].name, true, Act.None, _desk == Desks[i].d)) { _desk = Desks[i].d; _deskPage = 0; } if (ui.Button(x + w - 62, y + 18, 44, 44, "x")) { _desk = Desk.None; return; }
            string now = (int)_desk + "/" + _deskPage + (_newPeople ? "n" : ""); if (_ageOf != now) { _ageOf = now; _age = 0; } _age++; float yy = y + 84, bottom = y + h - 20; switch (_desk) { case Desk.Office: Office(ui, x, yy, w, bottom); break; case Desk.People: People(ui, x, yy, w, bottom); break; case Desk.Security: Security(ui, x, yy, w); break; case Desk.Business: Business(ui, x, yy, w, bottom); break; case Desk.Files: Files(ui, x, yy, w, bottom); break; case Desk.Ways: Ways(ui, x, yy, w); break; }
        }
        private int Pages(Ui ui, float x, float y, int count, int per) { int pages = Mathf.Max(1, Mathf.CeilToInt(count / (float)per)); _deskPage = Mathf.Clamp(_deskPage, 0, pages - 1); if (pages > 1) { if (ui.Button(x - 190, y, 54, 40, "<", _deskPage > 0)) _deskPage--; ui.Center(_deskPage + 1 + " / " + pages, x - 95, y + 20, 21); if (ui.Button(x - 54, y, 54, 40, ">", _deskPage < pages - 1)) _deskPage++; } return _deskPage * per; }

        private void Office(Ui ui, float x, float yy, float w, float bottom)
        {
            float half = (w - 72) / 2, x2 = x + 40 + half; void Bar(float bx, string n, double v, Color c, string word) { ui.Text(n, bx, yy, 21, Pal.Dim); ui.Text(word, bx + half - 10, yy, 21, c, 1, Face.Bold); ui.Bar(bx, yy + 30, half - 10, 11, (float)v / 100, c); }
            double r = _fam.Respect, l = _fam.Law, m = _fam.RivalAnger, a = _fam.BossAnger; Bar(x + 28, "Respect in the family", r, r > 50 ? Pal.Win : r > 25 ? Pal.Gold : Pal.Lose, r.ToString("0")); Bar(x2, "What the law knows", l, Heat(l), l.ToString("0")); yy += 58; Bar(x + 28, "Anger of the Marina", m, Heat(m), m.ToString("0")); Bar(x2, "The Boss", a * 33.4, a >= 1.5 ? Pal.Lose : a > 0 ? Pal.Gold : Pal.Win, BossWord(a)); yy += 66;
            int d = _fam.DaysToEnvelope; ui.Text("The envelope", x + 28, yy, 26, Pal.Gold, 0, Face.Bold); ui.Text(Session.Money(_fam.Envelope) + " of " + Session.Money(_fam.EnvelopeAsked), x + w - 38, yy, 24, _fam.Envelope >= _fam.EnvelopeAsked ? Pal.Win : Pal.Cream, 1, Face.Digits); yy += 34; ui.Text(d == 0 ? "He opens it tonight, after closing." : "He opens it in " + d + (d == 1 ? " day." : " days.") + " Three strikes, and you go for a drive.", x + 28, yy, 19, d == 0 ? Pal.Gold : Pal.Dim); yy += 32; if (Early(3)) return; decimal need = Math.Max(0, _fam.EnvelopeAsked - _fam.Envelope), cash = _g.Finance.Cash; float b = (w - 56 - 24) / 4; bool alive = _fam.Ending == FamilyEnding.None;
            if (ui.Button(x + 28, yy, b, 46, "Put in $100", alive && cash >= 100)) Order(p => _fam.FillEnvelope(p, 100)); if (ui.Button(x + 36 + b, yy, b, 46, "Put in $500", alive && cash >= 500)) Order(p => _fam.FillEnvelope(p, 500)); if (ui.Button(x + 44 + b * 2, yy, b, 46, "Put in $2,000", alive && cash >= 2000)) Order(p => _fam.FillEnvelope(p, 2000)); if (ui.Button(x + 52 + b * 3, yy, b, 46, need > 0 ? "Fill up" : "Full", alive && need > 0 && cash >= need, Act.None, true)) Order(p => _fam.FillEnvelope(p, need)); yy += 64;
            if (Early(5)) return; ui.Text("Your own drawer", x + 28, yy, 26, Pal.Gold, 0, Face.Bold); ui.Text(Session.Money(_fam.Drawer), x + w - 38, yy, 24, Pal.Cream, 1, Face.Digits); yy += 34; ui.Text("Money that is in no book. Until somebody reads the books very carefully.", x + 28, yy, 19, Pal.Dim); yy += 32;
            if (ui.Button(x + 28, yy, b, 46, "Take $500", alive && cash >= 500)) Order(p => _fam.Skim(p, 500)); if (ui.Button(x + 36 + b, yy, b, 46, "Take $2,000", alive && cash >= 2000)) Order(p => _fam.Skim(p, 2000)); if (ui.Button(x + 44 + b * 2, yy, b, 46, "Put $500 back", _fam.Drawer >= 500)) Order(p => _fam.PutBack(p, 500)); if (ui.Button(x + 52 + b * 3, yy, b, 46, "Put all back", _fam.Drawer > 0)) { decimal all = _fam.Drawer; Order(p => _fam.PutBack(p, all)); } yy += 64;
            if (Early(7)) return; if (_fam.RaidWarning > 0) { ui.Round(x + 18, yy, w - 36, 60, 12, new Color(.5f, .1f, .06f, .55f)); ui.Text(_fam.RaidWarning <= _fam.Day ? "The police come tonight" : "The police come tomorrow", x + 34, yy + 17, 24, Pal.Cream, 0, Face.Bold); if (ui.Button(x + w - 196, yy + 8, 162, 44, "Tidy up", alive, Act.None, true)) Order(p => _fam.TidyUp(p)); yy += 70; }
            if (_fam.Heist is HeistPlan hp) { ui.Text("Something about the vault", x + 28, yy, 24, Pal.Lose, 0, Face.Bold); yy += 30; for (int i = Mathf.Max(0, hp.Hints.Count - 2); i < hp.Hints.Count; i++) yy += Flow(ui, hp.Hints[i], x + 28, yy, w - 56, 18, Pal.Cream) + 6; yy += 6; }
            ui.Text("Lately", x + 28, yy, 24, Pal.Gold, 0, Face.Bold); yy += 32; for (int i = _fam.News.Count - 1; i >= 0; i--) { var n = _fam.News[i]; if (n.Icon == Icon.Note) continue; if (Early(12 + _fam.News.Count - i)) return; int lines = Mathf.CeilToInt(Long(n.Text, 17) / (w - 80)); if (yy + lines * 23 > bottom - 62) break; yy += Flow(ui, n.Text, x + 28, yy, w - 56, 17, Pal.Dim) + 5; }
            float o = bottom - 46; ui.Text("The family in this house", x + 28, o + 10, 19, Pal.Dim); string mob = Saves.House?.Mob ?? "full"; if (ui.Button(x + w - 372, o, 104, 42, "Full", true, Act.None, mob == "full") && mob != "full") { FamilySwitch("full"); return; } if (ui.Button(x + w - 260, o, 104, 42, "Light", true, Act.None, mob == "light") && mob != "light") { FamilySwitch("light"); return; } if (Sure(ui, "off", x + w - 148, o, 110, 42, "Off", true)) FamilySwitch("quiet");
        }

        private static readonly List<Soldier> _list = new List<Soldier>();
        private void People(Ui ui, float x, float yy, float w, float bottom)
        {
            if (ui.Button(x + 28, yy, 170, 44, "Yours (" + _fam.People.Count + ")", true, Act.None, !_newPeople)) { _newPeople = false; _deskPage = 0; } if (ui.Button(x + 206, yy, 170, 44, "Looking for work", true, Act.None, _newPeople)) { _newPeople = true; _deskPage = 0; } _list.Clear(); _list.AddRange(_newPeople ? _fam.Candidates : _fam.People); decimal wages = 0; foreach (var p in _fam.People) wages += p.Wage; int per = Mathf.Max(1, (int)((bottom - yy - 60) / 104)), from = Pages(ui, x + w - 28, yy, _list.Count, per); ui.Text("Wages " + Session.Money(wages) + " a night" + (_fam.Day <= 7 && wages > 0 ? ", half this week" : ""), x + 392, yy + 11, 18, Pal.Dim); yy += 58; if (_list.Count == 0) ui.Text(_newPeople ? "Nobody today. Tomorrow somebody will have heard of you." : "Nobody works for you yet. Start with a scout and a guard.", x + 28, yy, 22);
            for (int i = from; i < _list.Count && i < from + per; i++)
            {
                if (Early(i - from + 1)) break; var p = _list[i]; ui.Round(x + 18, yy, w - 36, 98, 12, Row); ui.Text(p.Name, x + 34, yy + 3, 24, Pal.Cream, 0, Face.Bold); ui.Text(RoleName(p.Role) + ", " + Session.Money(p.Wage) + " a night", x + 34, yy + 31, 18, Pal.Gold); for (int k = 0; k < 5; k++) ui.Circle(x + 335 + k * 18, yy + 18, 5, k < p.Skill ? Pal.Gold : Off); bool more = ui.Hover(x + 18, yy, w - 250, 94); Flow(ui, more ? RoleText(p.Role) : p.Trait + ". " + p.TraitText, x + 34, yy + 55, w - 290, 15, more ? Pal.Cream : Pal.Dim); int id = p.Id;
                if (_newPeople) { if (ui.Button(x + w - 170, yy + 14, 136, 44, "Hire", true, Act.None, true)) Order(b => _fam.Hire(b, id)); yy += 104; continue; }
                var f = Feeling(p); ui.Text(f.Item1, x + 330, yy + 31, 18, f.Item2); if (ui.Button(x + w - 230, yy + 8, 92, 36, "Raise")) Order(b => _fam.Raise(b, id)); if (Sure(ui, "go" + id, x + w - 132, yy + 8, 98, 36, "Let go", true)) { Order(b => _fam.Fire(b, id)); break; } if (Shown(p.Role) && p.Role != SoldierRole.Nephew || p.Role == SoldierRole.CameraOperator) Duty(ui, p, x + w - 230, yy + 50, 196); yy += 104;
            }
            _list.Clear();
        }
        /// <summary>One button with what somebody does now, which leads to the next thing: floor, vault (guards), after somebody.</summary>
        private void Duty(Ui ui, Soldier p, float x, float y, float w)
        {
            int id = p.Id; if (p.AtVault) { if (ui.Button(x, y, w, 34, "At the vault: call back")) Order(b => _fam.GuardVault(b, id, false)); return; } if (p.Watches != 0) { if (ui.Button(x, y, w, 34, "Stop watching")) Order(b => _fam.Watch(b, id, 0)); return; }
            bool guard = p.Role == SoldierRole.Guard; if (ui.Button(x, y, guard ? w / 2 - 3 : w, 34, _sending == id ? "Click a guest" : "Send to", _fam.IsOpen, Act.None, _sending == id)) { _sending = _sending == id ? 0 : id; if (_sending != 0) _desk = Desk.None; } if (guard && ui.Button(x + w / 2 + 3, y, w / 2 - 3, 34, "Vault")) Order(b => _fam.GuardVault(b, id, true));
        }

        private void Security(Ui ui, float x, float yy, float w)
        {
            decimal keep = 0; int have = 0; foreach (var g in Gears) if (_fam.Owns(g)) { keep += FamilyGame.Of(g).Upkeep; have++; } ui.Text(have + " of " + Gears.Length + " steps, " + Session.Money(keep) + " a night", x + 28, yy, 20, Pal.Dim); yy += 32; foreach (var g in Gears) { if (Early((int)g + 1)) break; var o = FamilyGame.Of(g); bool own = _fam.Owns(g), wait = g == Gear.TurningCameras && !_fam.Owns(Gear.MoreCameras); ui.Round(x + 18, yy, w - 36, 66, 12, Row); ui.Circle(x + 46, yy + 34, 12, own ? Pal.Gold : Off); if (own) ui.Center("✓", x + 46, yy + 34, 17, Pal.Hex("#1A120C")); ui.Text(o.Name, x + 72, yy + 8, 23, own ? Pal.Gold : Pal.Cream, 0, Face.Bold); ui.Text(o.Text, x + 72, yy + 39, 17, Pal.Dim); if (own) ui.Text(Session.Money(o.Upkeep) + " a night", x + w - 36, yy + 12, 17, Pal.Dim, 1); else if (ui.Button(x + w - 180, yy + 8, 144, 52, Session.Money(o.Price), !wait && _g.Finance.Cash >= o.Price, Act.None, true, wait ? "needs cameras" : Session.Money(o.Upkeep) + " a night")) Order(b => _fam.Buy(b, g)); yy += 71; }
        }
        private void Business(Ui ui, float x, float yy, float w, float bottom)
        {
            foreach (var v in Ventures) { if (Early((int)v + 1)) break; var o = FamilyGame.Of(v); bool on = _fam.Runs(v), star = _g.Reputation >= o.Stars; ui.Round(x + 18, yy, w - 36, 106, 12, Row); ui.Text(o.Name, x + 34, yy + 9, 24, on ? Pal.Gold : Pal.Cream, 0, Face.Bold); Flow(ui, o.Text, x + 34, yy + 42, w - 270, 17, Pal.Dim); ui.Text((o.Income >= 0 ? "+" : "-") + Session.Money(Math.Abs(o.Income)) + " a night", x + w - 36, yy + 6, 17, o.Income >= 0 ? Pal.Win : Pal.Gold, 1); ui.Text("the law: " + (o.Law > .5 ? "loud" : o.Law > 0 ? "quiet" : "helps"), x + w - 36, yy + 82, 15, Pal.Dim, 1); if (on) { if (Sure(ui, "stop" + v, x + w - 180, yy + 28, 144, 50, "Stop", true)) Order(b => _fam.Stop(b, v)); } else if (ui.Button(x + w - 180, yy + 28, 144, 50, Session.Money(o.Price), star && _g.Finance.Cash >= o.Price, Act.None, true, star ? null : "needs " + o.Stars.ToString("0.0") + " stars")) Order(b => _fam.Start(b, v)); yy += 114; }
        }

        private static readonly List<Visitor> _files = new List<Visitor>();
        private void Files(Ui ui, float x, float yy, float w, float bottom)
        {
            _files.Clear(); foreach (var v in _fam.Visitors) if (v.Here && Noticed(v)) _files.Add(v); int here = _files.Count; foreach (var v in _fam.Visitors) if (!v.Here && Noticed(v)) _files.Add(v); ui.Text(_fam.IsOpen ? here == 0 ? "Nobody has caught an eye tonight. Look around yourself." : here + (here == 1 ? " person" : " people") + " of interest in the house" : "The house is closed.", x + 28, yy + 8, 20, Pal.Dim); int per = Mathf.Max(1, (int)((bottom - yy - 120) / 78)), from = Pages(ui, x + w - 28, yy, _files.Count, per); yy += 52;
            for (int i = from; i < _files.Count && i < from + per && !Early(i - from + 1); i++) { var v = _files[i]; bool over = ui.Hover(x + 18, yy, w - 200, 72); ui.Round(x + 18, yy, w - 36, 72, 12, over ? new Color(1, 1, 1, .1f) : Row); ui.Text(v.Name, x + 34, yy + 8, 23, v.Here ? Pal.Cream : Pal.Dim, 0, Face.Bold); ui.Text(v.Here ? PlotName(v.PlotId) + (v.Proven ? ", " + v.ProvenAs : "") : v.Proven ? v.ProvenAs : "not here", x + 34, yy + 39, 18, v.Proven ? Pal.Lose : Pal.Dim); double e = _fam.Evidence(v.Id); ui.Text("Evidence", x + 330, yy + 10, 17, Pal.Dim); ui.Bar(x + 330, yy + 38, 150, 10, (float)e / 100, e > 60 ? Pal.Lose : Pal.Gold); ui.Text(Cash(v.Tonight), x + w - 190, yy + 23, 21, v.Tonight > 0 ? Pal.Lose : Pal.Win, 1, Face.Digits); if (ui.Button(x + w - 170, yy + 12, 134, 48, "Camera", v.Here)) { CameraTo(v.Id); break; } if (over && ui.Clicked) { OpenFile(v.Id); if (_men.TryGetValue(v.Id, out var m)) _focus = m.P.T.position; } yy += 78; }
            ui.Text("Right: " + _fam.CaughtRight + "   Wrong: " + _fam.CaughtWrong + "   Lost to cheats: " + Session.Money(Math.Max(0, Math.Round(_fam.LossesToCheats))), x + 28, bottom - 30, 19, Pal.Dim); _files.Clear();
        }
        private static string PlotName(string plot) { int d = plot.LastIndexOf('-'); foreach (var g in Catalog.Games) if (d > 0 && g.Kind.ToString().Length == d && plot.StartsWith(g.Kind.ToString(), StringComparison.OrdinalIgnoreCase)) return g.Name + " " + plot.Substring(d + 1); return plot; }
        private void Ways(Ui ui, float x, float yy, float w) { Flow(ui, "Nobody stays in this chair for ever. These are the doors, and what each still needs.", x + 28, yy, w - 56, 21, Pal.Dim); yy += 70; foreach (var o in _fam.WaysOut) { ui.Round(x + 18, yy, w - 36, 108, 12, Row); ui.Text(o.Name, x + 34, yy + 10, 27, o.Missing == "" ? Pal.Gold : Pal.Cream, 0, Face.Serif); Flow(ui, o.Missing == "" ? "The door is open. It closes behind you." : o.Missing, x + 34, yy + 48, w - 260, 19, Pal.Dim); var e = o.Ending; if (Sure(ui, "way" + e, x + w - 180, yy + 28, 144, 52, "Go", o.Missing == "")) { Order(b => _fam.Choose(b, e), true); return; } yy += 118; } }

        // ---- one person

        private void FilePanel(Ui ui)
        {
            var v = _fam.Find(_who); if (v == null) { _who = 0; return; } if (_fileOf != v.Name) { _fileOf = v.Name; _fileAge = 0; } _fileAge++; float w = Mathf.Clamp(ui.W - 954, 420, 470) /* beside the desk in a small window */, x = ui.W - w - 20, y = 112, h = ui.H - 172; ui.Panel(x, y, w, h); ui.Text(v.Name, x + 24, y + 14, 31, Pal.Gold, 0, Face.Serif); if (ui.Button(x + w - 60, y + 14, 44, 40, "x")) { _who = 0; return; } ui.Text((v.Here ? PlotName(v.PlotId) : "Not in the house") + (v.Proven ? ":  " + v.ProvenAs : ""), x + 24, y + 54, 20, v.Proven ? Pal.Lose : Pal.Dim); float yy = y + 86; void Line(string a, string b, Color c) { ui.Text(a, x + 24, yy, 20, Pal.Dim); ui.Text(b, x + w - 24, yy, 20, c, 1, Face.Bold); yy += 27; } Line("Won from you tonight", Cash(v.Tonight), v.Tonight > 0 ? Pal.Lose : Pal.Win); if (v.Total != v.Tonight) Line("In all", Cash(v.Total), v.Total > 0 ? Pal.Lose : Pal.Win); double e = _fam.Evidence(v.Id); ui.Text("Evidence", x + 24, yy, 20, Pal.Dim); ui.Bar(x + 130, yy + 8, w - 230, 12, (float)e / 100, e > 60 ? Pal.Lose : Pal.Gold); ui.Text(e.ToString("0"), x + w - 24, yy, 20, Pal.Cream, 1, Face.Bold); yy += 34;
            if (_fileAge < 2) return; float foot = y + h - 350, clues = yy;
            if (_fileAge < 4) return; bool can = v.Here && _fam.IsOpen && !FamilyStops && _g.PendingDecision == null; yy = foot - 34; int who = v.Id, n = 0; float sw = (w - 48 - 18) / 4; ui.Text("", x, yy, 10); foreach (var p in _fam.People) { if (n >= 4 || p.AtVault || !(Shown(p.Role) && p.Role != SoldierRole.Nephew || p.Role == SoldierRole.CameraOperator)) continue; int id = p.Id; bool on = p.Watches == who; int sp = p.Name.IndexOf(' '); if (ui.Button(x + 24 + n * (sw + 6), yy, sw, 34, sp > 0 ? p.Name.Substring(0, sp) : p.Name, can, Act.None, on)) { Order(b => _fam.Watch(b, id, on ? 0 : who)); break; } n++; } if (n == 0) ui.Text("You have nobody who could watch.", x + 24, yy + 6, 17, Pal.Dim);
            yy = foot + 8; float bw = (w - 48 - 8) / 2; string hint = ""; for (int i = 0; i < Measures.Length && i < (_fileAge - 4) * 3; i++) { var m = Measures[i]; if (m == Measure.Drive && Saves.House?.Mob == "light") continue; var o = FamilyGame.Of(m); float bx = x + 24 + i % 2 * (bw + 8), by = yy + i / 2 * 43; bool hard = m >= Measure.Bar && m != Measure.Recruit; if (ui.Hover(bx, by, bw, 38)) hint = o.Hint; string label = m == Measure.Comp ? "Honoured guest" : o.Name; bool go = hard ? Sure(ui, "m" + m, bx, by, bw, 38, label, can, m == Measure.Drive ? Pal.Hex("#3A1216") : (Color?)null) : ui.Button(bx, by, bw, 38, label, can); if (go) { Order(b => _fam.Do(b, who, m)); if (_fam.Find(who) is Visitor still && !still.Here) _who = 0; return; } }
            if (_cam < 0 && ui.Button(x + 24 + bw + 8, yy + 5 * 43, bw, 38, "Look by camera", v.Here && !FamilyStops, Act.None, true)) { CameraTo(who); return; } Flow(ui, hint != "" ? hint : can ? "Evidence first. Being wrong costs more than being late." : "", x + 24, yy + 6 * 43 + 2, w - 48, 17, hint != "" ? Pal.Cream : Pal.Dim);
            yy = clues; /* last, because every text after a list that grows has to be made again */ if (v.Clues.Count == 0) Flow(ui, "Nobody has seen anything yet. Send somebody, or look yourself.", x + 24, yy, w - 48, 19, Pal.Dim); for (int i = v.Clues.Count - 1; i >= 0 && v.Clues.Count - i < (_fileAge - 4) * 2; i--) { var c = v.Clues[i]; int lines = Mathf.CeilToInt(Long(c.Text, 17) / (w - 60)); if (yy + 22 + lines * 23 > foot - 44) { ui.Text("and " + (i + 1) + " older", x + 24, yy, 16, Pal.Dim); break; } ui.Text(c.By + (c.Day == _fam.Day ? ", " + ManagerGame.ClockText(c.Minute) : ", day " + c.Day), x + 24, yy, 16, Pal.Gold, 0, Face.Bold); yy += 21; yy += Flow(ui, c.Text, x + 24, yy, w - 48, 17, Pal.Cream) + 5; }
        }
        private void ManCard(Ui ui)
        {
            var p = SoldierOf(_man); if (p == null) { _man = 0; return; } float w = 430, x = ui.W - w - 20, y = 112; ui.Panel(x, y, w, 330); ui.Text(p.Name, x + 24, y + 16, 31, Pal.Gold, 0, Face.Serif); if (ui.Button(x + w - 60, y + 14, 44, 40, "x")) { _man = 0; return; } ui.Text(RoleName(p.Role) + ", " + Session.Money(p.Wage) + " a night", x + 24, y + 58, 20, Pal.Dim); for (int k = 0; k < 5; k++) ui.Circle(x + 32 + k * 20, y + 102, 6, k < p.Skill ? Pal.Gold : Off); var f = Feeling(p); ui.Text(f.Item1, x + w - 24, y + 90, 20, f.Item2, 1, Face.Bold); float yy = y + 124; yy += Flow(ui, p.Trait + ". " + p.TraitText, x + 24, yy, w - 48, 19, Pal.Cream) + 8; string now = p.AtVault ? "Sits in front of the vault." : p.Watches != 0 ? "Watches " + (_fam.Find(p.Watches)?.Name ?? "somebody") + "." : "Looks at everybody a little."; Flow(ui, now, x + 24, yy, w - 48, 19, Pal.Dim); if (p.Role != SoldierRole.Nephew) Duty(ui, p, x + 24, y + 268, w - 48);
        }

        // ---- cards, invitation, endings

        private void FamilyModal(Ui ui)
        {
            if (_g.PendingDecision != null || _g.Phase == GamePhase.Closed || _g.Phase == GamePhase.Lost) return; if (_invite) { Invite(ui); return; } if (_fam == null) return; if (FamilyOver) { Ending(ui); return; } var c = _fam.Card; if (c == null) return; FamilyClock.Begin();
            var o = _fam.CardOptions; string key = c.Id + c.NodeId; if (_cardSeen != key) { _cardSeen = key; _cardT = 0; _cardAge = 0; } _cardAge++; ui.Modal(.55f); float w = 860, th = Mathf.CeilToInt(Long(c.Text, 24, Face.Serif) / (w - 130)) * 33 + 10, h = 130 + th + Mathf.Max(1, o.Count) * 80 + 30, x = ui.W / 2 - w / 2, y = ui.H / 2 - h / 2; ui.Panel(x, y, w, h); ui.Center(c.Title, ui.W / 2, y + 50, 36, Pal.Gold, Face.Serif, w - 60); Flow(ui, c.Text, x + 50, y + 92, w - 100, 24, Pal.Cream, Face.Serif, 0, _cardAge * 2); float yy = y + 112 + th; bool ready = _cardT > .25f; // a click for the last card does not answer the next one
            if (c.Over) { if (ui.Button(ui.W / 2 - 130, yy, 260, 62, "Good", ready, Act.Confirm, true)) Order(b => { _fam.CloseCard(b); return Reply.Yes(); }); } else for (int i = 0; i < o.Count; i++) if (ui.Button(x + 50, yy + i * 80, w - 100, 70, o[i].Text, ready, i < 4 ? Act.Answer1 + i : Act.None, false, o[i].Hint == "" ? null : o[i].Hint)) { int k = o[i].Index; Order(b => _fam.AnswerCard(b, k), true); break; } FamilyClock.End("card");
        }
        private void Invite(Ui ui)
        {
            ui.Modal(.6f); float w = 900, h = 610, x = ui.W / 2 - w / 2, y = ui.H / 2 - h / 2; ui.Panel(x, y, w, h); ui.Center("Somebody owns the building", ui.W / 2, y + 56, 42, Pal.Gold, Face.Serif); Flow(ui, "Your casino can now belong to the family. You run it for the Boss: every week he wants an envelope. You hire guards and scouts, buy cameras, and find out who at your tables plays a different game from the others. The police and the people from the Marina are interested, too.\n\nYour house, your money and your staff stay as they are. You can change this at any time: Family, Office.", x + 60, y + 100, w - 120, 23, Pal.Cream);
            if (ui.Button(x + 60, y + 376, w - 120, 62, "Yes, the full story", true, Act.Answer1, true, "envelopes, evidence, raids, and a drive if it goes wrong")) Join("full"); else if (ui.Button(x + 60, y + 448, w - 120, 62, "Yes, but gently", true, Act.Answer2, false, "smaller sums, a slower law, nobody goes for a drive")) Join("light"); else if (ui.Button(x + 60, y + 520, w - 120, 62, "No, thank you", true, Act.Answer3, false, "the house stays exactly as it was")) Join("quiet");
        }
        private void Join(string mob) { _invite = false; if (mob != "quiet" && Saves.House.State.ContainsKey("family")) { FamilySwitch(mob); if (_fam == null || _fam.Ending == FamilyEnding.None) return; FamilyEnd(); } Saves.House.Mob = mob; if (mob != "quiet") FamilyNew(mob == "light"); Save(); }
        private void Ending(Ui ui)
        {
            bool bad = _fam.Ending == FamilyEnding.Prison || _fam.Ending == FamilyEnding.SixFeetUnder; ui.Modal(bad ? .92f : .7f); float w = 960, th = Mathf.CeilToInt(Long(_fam.EndText, 25, Face.Serif) / (w - 150)) * 35, h = 290 + th, x = ui.W / 2 - w / 2, y = ui.H / 2 - h / 2; ui.Panel(x, y, w, h); string name = _fam.Ending switch { FamilyEnding.Chair => "The chair", FamilyEnding.Sea => "The sea", FamilyEnding.Honest => "An honest house", FamilyEnding.Prison => "A small room", FamilyEnding.SixFeetUnder => "Six feet under", _ => "Desmond" }; ui.Center(name, ui.W / 2, y + 58, 48, bad ? Pal.Lose : Pal.Gold, Face.Serif); Flow(ui, _fam.EndText, x + 60, y + 104, w - 120, 25, Pal.Cream, Face.Serif); ui.Center("Day " + _fam.Day + ",  " + _fam.CaughtRight + " right and " + _fam.CaughtWrong + " wrong,  " + Session.Money(_fam.Drawer) + " in the drawer", ui.W / 2, y + 132 + th, 21, Pal.Dim); float by = y + h - 96;
            if (ui.Button(x + 60, by, 270, 64, "Start again", true, Act.None, bad)) { var s = Saves.House; Save(); FamilyEnd(); Unhook(); _g = null; Exit(); Saves.Restart(s); Saves.House = s; Enter(); return; } if (!bad && ui.Button(x + 345, by, 270, 64, "Play on without them", true, Act.Confirm, true)) { FamilyKeep(Saves.House); FamilySwitch("quiet"); return; } if (ui.Button(x + w - 330, by, 270, 64, "Menu")) PauseMenu.Show();
        }
        /// <summary>Under the report of the day: what the family did with the night.</summary>
        private void FamilyReport(Ui ui)
        {
            if (_fam == null || _morning == "") return; float w = 1080, x = ui.W / 2 - w / 2, y = 902; ui.Panel(x, y, w, 146); ui.Text("The family", x + 30, y + 12, 25, Pal.Gold, 0, Face.Serif); decimal tables = _under.Booked.TryGetValue("Tables", out var t) ? t : 0; ui.Text("People of interest at the tables " + Cash(tables), x + w - 30, y + 16, 20, tables >= 0 ? Pal.Win : Pal.Lose, 1, Face.Bold); ui.Text(_morning + " These are in tomorrow's book.", x + 30, y + 46, 19, Pal.Cream); string last = ""; for (int i = _fam.News.Count - 1; i >= 0 && last == ""; i--) { var n = _fam.News[i]; if (n.Icon == Icon.Envelope || n.Icon == Icon.Badge || n.Icon == Icon.Fire || n.Icon == Icon.Star || n.Icon == Icon.Door || n.Icon == Icon.Eye && n.Minute >= FamilyGame.NightMinutes - 1) if (n.Minute >= FamilyGame.NightMinutes - 1) last = n.Text; } Flow(ui, last != "" ? last : "A quiet night. In this business that is a compliment.", x + 30, y + 74, w - 60, 19, Pal.Dim);
        }
    }
}
