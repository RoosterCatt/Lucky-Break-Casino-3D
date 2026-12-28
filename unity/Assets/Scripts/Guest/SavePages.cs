using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Lbc
{
    /// <summary>The pages for profiles, houses and their saves.</summary>
    public static class SavePages
    {
        private enum Ask { None, New, More, Rename, Color, Restart, Delete, Saves }
        private static Ask _ask; private static SaveSlot _on; private static string _text = ""; private static string _color; private static bool _rich, _one; private static int _mob, _level; private static string _key; private static bool _load;
        public static void Reset() { _ask = Ask.None; _on = null; _key = null; }
        public static void Demo(string kind, string what) { Reset(); _on = Saves.Of(kind).FirstOrDefault(); if (Enum.TryParse<Ask>(what, true, out var a)) { _ask = a; _text = _on?.Name ?? ""; if (a == Ask.New) Begin(kind); } }
        private static string When(DateTime t) => t == default ? "" : t.Date == DateTime.Now.Date ? "today " + t.ToString("HH:mm") : t.ToString("d MMM yyyy, HH:mm", System.Globalization.CultureInfo.InvariantCulture);
        private static void Begin(string kind) { _ask = Ask.New; _text = ""; _rich = _one = false; _level = 1; _mob = Array.IndexOf(Options.Mobs, Options.Mob); _color = SaveSlot.Colours.FirstOrDefault(c => Saves.Of(kind).All(s => s.Color != c)) ?? SaveSlot.Colours[0]; }

        /// <summary>All profiles or houses. play gets the chosen one. True = back.</summary>
        public static bool Choose(Ui ui, string kind, Action<SaveSlot> play)
        {
            if (_ask == Ask.Saves) { if (List(ui, _on, "", () => { var s = _on; Reset(); play(s); })) _ask = Ask.More; return false; }
            bool guest = kind == "guest"; ui.Navigate(); var list = Saves.Of(kind); float w = 300, h = 300, gap = 22, x0 = ui.W / 2 - (4 * w + 3 * gap) / 2, y0 = 190; ui.Panel(x0 - 40, 60, 4 * w + 3 * gap + 80, 960); ui.Center(guest ? "Who is playing?" : "Which house?", ui.W / 2, 122, 48, Pal.Gold, Face.Serif); bool back = false; if (_ask != Ask.None) ui.Modal(0);
            for (int i = 0; i < Saves.Most && _ask == Ask.None; i++)
            {
                float x = x0 + i % 4 * (w + gap), y = y0 + i / 4 * (h + 58); if (i >= list.Count) { if (i > list.Count) continue; ui.Outline(x, y, w, h, 18, Pal.A(Pal.GoldDark, .6f)); if (ui.Button(x + 40, y + h / 2 - 34, w - 80, 68, guest ? "New player" : "New house")) Begin(kind); continue; }
                var s = list[i]; bool gold = guest && s.P.Wallet.StartingBalance >= 1000; ui.Round(x, y, w, h, 18, gold ? new Color(.17f, .13f, .04f, .97f) : new Color(.13f, .1f, .08f, .95f)); ui.Outline(x, y, w, h, 18, gold ? Pal.Gold : Pal.GoldDark);
                if (guest) { Chip(ui, x + 52, y + 54, 34, s); ui.Center(s.P.Wallet.Debt > 0 ? "Owes " + Session.Money(s.P.Wallet.Debt) : s.P.Wallet.RoundsPlayed.ToString("#,0") + " rounds played", x + w / 2, y + 164, 20, s.P.Wallet.Debt > 0 ? Pal.Lose : Pal.Dim, Face.Text, w - 24); ui.Center(Session.Money(s.P.Wallet.Balance), x + w / 2, y + 126, 38, Pal.Cream, Face.Digits, w - 30); GuestMob.Lights(ui, s, x + w / 2 - 63, y + 190); }
                else { Plan(ui, x + 16, y + 16, 72, 92, s); ui.Center("Day " + s.Day + ", " + s.Level, x + w / 2 + 44, y + 104, 20, Pal.Dim, Face.Text, w - 130); ui.Center(Session.Money(Math.Round(s.Cash)), x + w / 2, y + 140, 32, s.Over ? Pal.Lose : Pal.Cream, Face.Digits, w - 30); ui.Center(s.Over ? "Closed by the bank" : s.Stars.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " stars", x + w / 2, y + 172, 19, Pal.Dim, Face.Text); }
                ui.Center(s.Name, x + w / 2 + 44, y + 44, 30, Pal.Gold, Face.Serif, w - 118); string tag = string.Join(", ", new[] { gold ? "High roller" : "", s.OneLife ? "One life" : "", s.Mob == "quiet" ? "Quiet" : "" }.Where(t => t != "")); if (tag != "") ui.Center(tag, x + w / 2 + 44, y + 76, 17, Pal.Dim, Face.Text, w - 118); ui.Center(When(s.Last.ToLocalTime()), x + w / 2, y + 202, 17, Pal.A(Pal.Dim, .8f), Face.Text);
                if (ui.Button(x + 16, y + 226, 170, 56, "Play", true, Act.None, true)) { play(s); return false; } if (ui.Button(x + 198, y + 226, 86, 56, "More")) { _on = s; _ask = Ask.More; return false; }
            }
            if (_ask == Ask.None) back = ui.Button(ui.W / 2 - 100, 940, 200, 56, "Back", true, Act.Menu); else Dialog(ui, kind, play); return back;
        }
        private static void Chip(Ui ui, float cx, float cy, float r, SaveSlot s) { var c = Pal.Hex(s.Color); ui.Circle(cx, cy + 3, r + 1, new Color(0, 0, 0, .5f)); ui.Circle(cx, cy, r, c); for (int i = 0; i < 6; i++) { float a = i * 60 * Mathf.Deg2Rad; ui.Rect(cx + Mathf.Sin(a) * r * .84f - r * .14f, cy - Mathf.Cos(a) * r * .84f - r * .14f, r * .28f, r * .28f, Pal.Cream, i * 60); } ui.Circle(cx, cy, r * .66f, Color.Lerp(c, Color.black, .25f)); ui.Center(s.Name.Length == 0 ? "?" : s.Name.Substring(0, 1).ToUpper(), cx, cy, r, Pal.Cream, Face.Serif); }
        /// <summary>The floor plan of a house, small: what it owns is lit.</summary>
        private static void Plan(Ui ui, float x, float y, float w, float h, SaveSlot s) { var own = new HashSet<string>(s.Owned.Split(',')); float k = Mathf.Min(w / 50, h / 62), ox = x + w / 2, oy = y + h / 2; ui.Rect(x, y, w, h, new Color(.06f, .05f, .04f)); foreach (var z in World.Zones) ui.Rect(ox + z.Area.xMin * k, oy - z.Area.yMax * k, z.Area.width * k - 1, z.Area.height * k - 1, new Color(.22f, .17f, .13f)); foreach (var p in World.Plots) if (!p.extra) { bool on = own.Contains(p.id); float d = on ? 4 : 2.5f; ui.Rect(ox + p.Pos.x * k - d / 2, oy - p.Pos.z * k - d / 2, d, d, on ? Pal.Gold : new Color(.42f, .36f, .29f)); } ui.Frame(x, y, w, h, 1, Pal.GoldDark); }

        private static void Dialog(Ui ui, string kind, Action<SaveSlot> play)
        {
            bool guest = kind == "guest"; ui.Modal(); float cx = ui.W / 2, cy = ui.H / 2; void Box(float w, float h, string head) { ui.Panel(cx - w / 2, cy - h / 2, w, h); ui.Center(head, cx, cy - h / 2 + 50, 42, Pal.Gold, Face.Serif, w - 60); }
            switch (_ask)
            {
                case Ask.New:
                    Box(860, 680, guest ? "New player" : "New house"); float y = cy - 246; ui.Text("Name", cx - 380, y, 22, Pal.Dim); _text = ui.Edit(cx - 380, y + 30, 760, _text); y += 104;
                    if (guest) { ui.Text("Colour of the chips", cx - 380, y, 22, Pal.Dim); Colours(ui, cx - 350, y + 62, ref _color); y += 108; _rich = Options.Choice(ui, cx - 380, y, 760, "Money at the start", _rich ? 1 : 0, "Player, $100", "High roller, $1,000") == 1; y += 84; }
                    else { _level = Options.Choice(ui, cx - 380, y + 8, 760, "Difficulty", _level, "Easy", "Normal", "Hard"); y += 100; ui.Text("$60,000 cash, a bank loan of $50,000 and an empty house.", cx - 380, y, 21, Pal.Dim); y += 60; }
                    _mob = Options.Choice(ui, cx - 380, y, 760, "The mob", _mob, "Full", "Light", "Quiet house"); y += 90; if (ui.Button(cx - 380, y + 8, 300, 50, "One life: " + (_one ? "yes" : "no"))) _one = !_one; ui.Text(_one ? "Only the automatic save. What is lost is lost." : "You can save and go back.", cx - 60, y + 20, 22, _one ? Pal.Lose : Pal.Dim);
                    if (ui.Button(cx - 260, cy + 264, 250, 56, "Start", true, Act.Confirm, true)) { var s = guest ? Saves.NewGuest(_text, _color, _rich, _one, Options.Mobs[_mob]) : Saves.NewHouse(_text, new[] { "Easy", "Normal", "Hard" }[_level], Options.Mobs[_mob], _one); Reset(); if (s != null) play(s); return; } if (ui.Button(cx + 10, cy + 264, 250, 56, "Cancel", true, Act.Menu)) _ask = Ask.None; break;
                case Ask.More:
                    Box(560, 640, _on.Name); ui.Center(_on.Line, cx, cy - 226, 24, Pal.Cream, Face.Digits, 500); float b = cy - 196; bool B(string t, bool on = true, Color? tone = null) { bool hit = ui.Button(cx - 200, b, 400, 56, t, on, Act.None, false, null, tone); b += 68; return hit; }
                    if (B("Saves")) { _ask = Ask.Saves; _key = null; } if (B("Rename")) { _ask = Ask.Rename; _text = _on.Name; } if (guest && B("Colour of the chips")) { _ask = Ask.Color; _color = _on.Color; } if (B("Copy", Saves.Room(kind) && !_on.OneLife)) { Saves.Copy(_on); _ask = Ask.None; } if (B("Start again")) _ask = Ask.Restart; if (B("Delete", true, Pal.Hex("#7A1A20"))) _ask = Ask.Delete; if (ui.Button(cx - 100, cy + 244, 200, 52, "Back", true, Act.Menu)) _ask = Ask.None; break;
                case Ask.Rename: Box(700, 280, "Rename"); _text = ui.Edit(cx - 300, cy - 40, 600, _text); if (ui.Button(cx - 230, cy + 50, 220, 56, "OK", _text.Trim() != "", Act.Confirm, true)) { Saves.Rename(_on, _text); _ask = Ask.More; } if (ui.Button(cx + 10, cy + 50, 220, 56, "Cancel", true, Act.Menu)) _ask = Ask.More; break;
                case Ask.Color: Box(860, 300, "Colour of the chips"); Colours(ui, cx - 350, cy - 6, ref _color); if (ui.Button(cx - 230, cy + 66, 220, 56, "OK", true, Act.Confirm, true)) { Saves.Paint(_on, _color); _ask = Ask.More; } if (ui.Button(cx + 10, cy + 66, 220, 56, "Cancel", true, Act.Menu)) _ask = Ask.More; break;
                case Ask.Restart: case Ask.Delete:
                    bool del = _ask == Ask.Delete; Box(820, 310, (del ? "Delete " : "Start again with ") + _on.Name + "?"); ui.Center("Now: " + _on.Line + (guest ? ", " + _on.P.Wallet.RoundsPlayed.ToString("#,0") + " rounds" : ""), cx, cy - 46, 27, Pal.Cream, Face.Bold, 760); ui.Center(del ? "All its saves go too. The files are moved to Saves\\deleted." : _on.OneLife ? "Everything goes back to the beginning. One life: there is no way back." : "Everything goes back to the beginning. Now stays as \"Before loading\".", cx, cy, 22, Pal.Dim, Face.Text, 760);
                    if (ui.Button(cx - 250, cy + 60, 240, 58, del ? "Delete" : "Start again", true, Act.None, false, null, Pal.Red)) { if (del) { Saves.Delete(_on); Reset(); } else { Saves.Restart(_on); _ask = Ask.More; } } else if (ui.Button(cx + 10, cy + 60, 240, 58, "Keep", true, Act.Menu)) _ask = Ask.More; break;
            }
        }
        private static void Colours(Ui ui, float x, float y, ref string now) { for (int i = 0; i < 8; i++) { float cx = x + i * 100; var c = SaveSlot.Colours[i]; if (c == now) ui.Circle(cx, y, 38, Pal.Cream); if (ui.Button(cx - 29, y - 29, 58, 58, c == now ? "✓" : " ", true, Act.None, false, null, Pal.Hex(c))) now = c; } }

        /// <summary>The saves of one profile or house, with loading, and saving when it is the one being played. True = back.</summary>
        public static bool List(Ui ui, SaveSlot s, string stay, Action loaded)
        {
            ui.Navigate(); ui.Modal(); float w = 1080, h = 800, x = ui.W / 2 - w / 2, y = ui.H / 2 - h / 2; ui.Panel(x, y, w, h); ui.Center("Saves of " + s.Name, ui.W / 2, y + 50, 42, Pal.Gold, Face.Serif, w - 80); bool playing = s == Session.Slot && GameRoot.Mode is GuestMode || s == Saves.House && GameRoot.Mode is OwnerMode; string no = PauseMenu.Friends ? "Not while friends are here" : stay != "" ? stay : Saves.WhyNoWayBack(s);
            var all = Entries(s); string wish = null; bool load = false, free = _key == null; float yy = y + 100; foreach (string key in new[] { "auto", "quick", "hand1", "hand2", "hand3", "hand4", "hand5", "before" })
            {
                if (s.OneLife && key != "auto") continue; all.TryGetValue(key, out var e); ui.Round(x + 40, yy, w - 80, 64, 12, new Color(.12f, .095f, .075f, .95f)); ui.Text(e != null ? e.Label : Saves.Title(key), x + 62, yy + 8, 25, e != null ? Pal.Cream : Pal.Dim, 0, Face.Bold); ui.Text(e == null ? "empty" : When(e.Time) + (key.StartsWith("hand") && e.Label != Saves.Title(key) ? "   " + Saves.Title(key) : ""), x + 62, yy + 38, 18, Pal.Dim); if (e != null) { GuestMob.Lights(ui, e.What, x + 300, yy + 47); ui.Text(GuestMob.StoryName(e.What), x + 300, yy + 10, 17, Pal.Dim); } if (e != null) ui.Text(e.What.Line, x + 650, yy + 18, 24, Pal.Gold, .5f, Face.Digits);
                if (playing && key != "auto" && key != "before" && ui.Button(x + w - 316, yy + 9, 126, 46, "Save", stay == "" && free)) { wish = key; load = false; } if (e != null && !(playing && key == "auto") && ui.Button(x + w - 178, yy + 9, 122, 46, "Load", no == "" && free)) { wish = key; load = true; } yy += 72;
            }
            if (free) { if (no != "") ui.Center(no, ui.W / 2, y + h - 98, 22, Pal.Lose, Face.Text, w - 80); if (ui.Button(ui.W / 2 - 100, y + h - 72, 200, 52, "Back", true, Act.Menu, true)) return true; if (wish == null) return false; if (!load && wish == "quick") { Tell(Saves.Save(s, "quick")); _seen = null; } else { _key = wish; _load = load; _text = !load && all.TryGetValue(wish, out var had) && had.Label != Saves.Title(wish) ? had.Label : ""; } return false; }
            ui.Modal(); float cx = ui.W / 2, cy = ui.H / 2; ui.Panel(cx - 400, cy - 160, 800, 310); all.TryGetValue(_key, out var old);
            if (_load) { ui.Center("Load \"" + (old?.Label ?? "") + "\"?", cx, cy - 104, 38, Pal.Gold, Face.Serif, 740); ui.Center("Then: " + old?.What.Line, cx, cy - 50, 25, Pal.Cream, Face.Bold, 740); ui.Center("Now: " + s.Line + (_key == "before" ? ". The two change places." : ". Now stays as \"Before loading\"."), cx, cy - 8, 22, Pal.Dim, Face.Text, 740); }
            else { ui.Center("Name of the save", cx, cy - 112, 36, Pal.Gold, Face.Serif); _text = ui.Edit(cx - 300, cy - 76, 600, _text); if (old != null) ui.Center("Replaces: " + old.Label + ", " + old.What.Line, cx, cy + 8, 21, Pal.Lose, Face.Text, 740); }
            if (ui.Button(cx - 250, cy + 50, 240, 58, _load ? "Load" : "Save", true, Act.Confirm, true)) { string key = _key; _key = null; _seen = null; if (_load) { string r = Saves.Load(s, key); if (r != "") Tell(r); else loaded(); } else Tell(Saves.Save(s, key, _text.Trim() == "" ? null : Saves.Clean(_text, ""))); } else if (ui.Button(cx + 10, cy + 50, 240, 58, "Cancel", true, Act.Menu)) _key = null; return false;
        }
        private static void Tell(string no) => Hud.Toast(no == "" ? "Saved" : no, no == "" ? Pal.Gold : Pal.Lose);
        // the files are not read in every frame: only when something was saved or after two seconds
        private static Dictionary<string, Saves.Entry> _seen; private static SaveSlot _of; private static float _at; private static Dictionary<string, Saves.Entry> Entries(SaveSlot s) { if (_seen == null || _of != s || Time.unscaledTime - _at > 2) { _of = s; _at = Time.unscaledTime; _seen = Saves.List(s).ToDictionary(e => e.Key); } return _seen; }
    }
}
