using System;
using System.Collections.Generic;
using System.Linq;
using Casino.Mob;
using UnityEngine;
using MobPlace = Casino.Mob.Place;

namespace Lbc
{
    /// <summary>
    /// A place outside the big hall. The logic is in GuestMob; a place only shows itself. Today they are drawn pages (the class Page).
    /// To put in a model: write a class with this interface that loads the model, sets the camera, and calls the same functions of GuestMob; then set GuestMob.Rooms[place].
    /// Backdrop is drawn behind a talk as well, Draw only when nobody talks.
    /// </summary>
    public interface IMobPlace { void Open(); void Backdrop(Ui ui, float dt); void Draw(Ui ui, float dt); void Close(); }

    public static partial class GuestMob
    {
        public static readonly Dictionary<MobPlace, IMobPlace> Rooms = new Dictionary<MobPlace, IMobPlace> { { MobPlace.CarPark, new Page(MobPlace.CarPark, CarPark) }, { MobPlace.Car, new Page(MobPlace.Car, Car) }, { MobPlace.Washroom, new Page(MobPlace.Washroom, Washroom) }, { MobPlace.Kitchen, new Page(MobPlace.Kitchen, Kitchen) }, { MobPlace.BackRoom, new Page(MobPlace.BackRoom, null) }, { MobPlace.Road, new Page(MobPlace.Road, null) }, { MobPlace.Home, new Page(MobPlace.Home, Home) } };
        private enum Card { None, Intro, Stone, Journal, Story } private static Card _card; private static float _stone, _talkT; private static string _asked = ""; private static Watcher _word; private static IMobPlace _room; private static string _wordLine = "";
        private static bool Screen() { if (!On) return false; if (_card == Card.None && Where == MobPlace.Floor && My.Talk == null && _word == null) { if (_room != null) { _room.Close(); _room = null; _part = Part.Clothes; _pick = null; } return false; } return true; }

        private static void Pages(Ui ui, float dt)
        {
            ui.Navigate(); var at = Where; IMobPlace room = null; if (at != MobPlace.Floor) Rooms.TryGetValue(at, out room); if (room != _room) { _room?.Close(); _room = room; _room?.Open(); _pick = null; } bool floor = at == MobPlace.Floor; ui.Modal(floor ? .5f : room is Room3D || _card == Card.Stone ? 0 : 1); if (_card != Card.Stone) room?.Backdrop(ui, dt);
            switch (_card) { case Card.Intro: Intro(ui); return; case Card.Stone: Stone(ui, dt); return; case Card.Journal: StoryJournal(ui); return; case Card.Story: StoryCard(ui, dt); return; }
            if (My.Talk != null) { Talk(ui, dt); return; } if (_word != null) { Word(ui); return; } if (room != null && (at == MobPlace.CarPark || at == MobPlace.Car || at == MobPlace.Home || at == MobPlace.Washroom) && ui.Key(Act.Journal)) { _card = Card.Journal; Mouse(false); return; /* the log opens outside as well */ } if (room == null || StoryRoom(ui, room, dt)) return; room.Draw(ui, dt);
        }
        private static void Head(Ui ui, string title, string sub) { ui.Center(title, ui.W / 2, 70, 54, Pal.Gold, Face.Serif); if (sub != null) ui.Center(sub, ui.W / 2, 118, 23, Pal.Dim, Face.Text, 900); }

        // ---- talks

        private static string _mine = "", _mineOf = "";
        /// <summary>Words stand in quotes, what the player does stands in brackets: an answer never looks like something the other one says.</summary>
        internal static string Said(string s) => s.StartsWith("\"") ? s : "[" + s.TrimEnd('.', ' ') + "]";
        private static void Talk(Ui ui, float dt)
        {
            var t = My.Talk; if (_asked != t.Text) { _asked = t.Text; _talkT = 0; } _talkT += dt; float w = Mathf.Min(1180, ui.W - 380), x = ui.W / 2 - w / 2; var l = _mob.Answers(Me); if (_mineOf != t.ScriptId) { _mineOf = t.ScriptId; _mine = ""; } bool told = _mine != ""; float h = (told ? 226 : 190) + l.Count * 54, y = ui.H - h - 40; ui.Panel(x, y, w, h); if (told) { ui.Text("You", x + 34, y + 18, 21, Pal.Gold); ui.Text(_mine, x + 88, y + 18, 21, Pal.Dim); y += 36; } ui.Text(t.Speaker, x + 34, y + 18, 32, Pal.Gold, 0, Face.Serif); ui.Paragraph(t.Text, x + 34, y + 62, w - 68, 25, Pal.A(Pal.Cream, Mathf.Clamp01(_talkT * 3)), Face.Text);
            y += 176; int pick = -1; for (int i = 0; i < l.Count; i++) { if (i < 4 ? ui.Button(x + 30, y, w - 250, 46, Said(l[i].Text), _talkT > .4f, Foot[i]) : ui.Choice(i + 1, x + 30, y, w - 250, 46, Said(l[i].Text), _talkT > .4f)) { pick = l[i].Index; _mine = Said(l[i].Text); _mineOf = t.ScriptId; } ui.Text(l[i].Hint, x + w - 206, y + 11, 20, Pal.Dim); y += 54; } if (pick >= 0) { Say(Do(m => m.Answer(Me, pick))); Orders(); Settled(); }
        }
        /// <summary>After a talk the player may be somewhere else.</summary>
        private static void Settled() { _again.Clear(); if (Where == MobPlace.CarPark) Sound.Play("door", null, .6f); }
        private static void Word(Ui ui)
        {
            var w = _word; if (w.P?.Go == null) { _word = null; return; } float cx = ui.W / 2, y = ui.H - 420; ui.Panel(cx - 380, y, 760, 370); ui.Center(w.O.Name, cx, y + 40, 36, Pal.Gold, Face.Serif); ui.Center(_wordLine == "" ? "Looks at you, and waits." : _wordLine, cx, y + 88, 22, Pal.Cream, Face.Text, 700); decimal have = Wallet; void Done(string s) { _wordLine = s; Orders(); }
            if (ui.Button(cx - 350, y + 130, 340, 50, "Talk about the weather", true, Act.Answer1)) { Did(Deed.SmallTalk, 1, 4); Done("The weather is agreed on."); } if (ui.Button(cx + 10, y + 130, 340, 50, "Tip $10", have >= 10, Act.Answer2)) { Purse.Move(-10, "tip", false); Did(Deed.Tip, 1, 3); Done("The ten dollars were never there."); } if (ui.Button(cx - 350, y + 188, 340, 50, "Ask how closely they look", true, Act.Answer3)) { Did(Deed.Questions); Done("\"If I wanted to be alone, I would go to " + Quietest() + ".\""); }
            decimal[] sums = { 200, 500, 1000 }; for (int i = 0; i < 3; i++) if (ui.Choice(4 + i, cx - 350 + i * 236, y + 250, 228, 50, "Envelope $" + sums[i].ToString("#,0"), have >= sums[i])) { decimal s = sums[i]; Done(Do(m => m.Bribe(Me, w.O.Id, s)).Message); } if (ui.Button(cx - 90, y + 310, 180, 44, "Good night", true, Act.Menu)) { _word = null; _wordLine = ""; }
        }
        private static string Quietest() { string best = "the car park"; double low = 9; foreach (var z in World.Zones) { double s = Sight.Together(_mob.Observers, z.Area.center.x, z.Area.center.y, Light(z.id), 0, out _); if (s < low) { low = s; best = z.name; } } return best; }

        // ---- cards

        private static void Intro(Ui ui)
        {
            float cx = ui.W / 2, y = 125; ui.Panel(cx - 460, y, 920, 705); ui.Center("The house", cx, y + 60, 50, Pal.Gold, Face.Serif); string[] l = { "The Lucky Break belongs to people who do not like to lose.", "The bar at the top left shows how much they think about you. Win a lot, bet strangely or make trouble, and it goes up, but only when somebody sees it. The little eye tells you.", "Time, tips, small talk and losing bring it down. So does another face: your car has a wardrobe.", "Your car stands outside the front door. Money in the boot is safe. Money on you is not.", _slot.OneLife ? "This is a \"One life\" game: when they bury you, the money on you AND the money and clothes in the car are gone." : "If it goes wrong, that face and all money on it are gone for good. The boot of the car and your saved game stay." };
            y += 110; foreach (var s in l) y += Mathf.Max(66, ui.Paragraph(s, cx - 400, y, 800, 24, Pal.Cream) + 18); Question(ui);
        }
        private static void Stone(Ui ui, float dt)
        {
            _stone += dt; if (Stone3D(ui)) return; var g = _mob.Graves[_mob.Graves.Count - 1]; ui.Rect(0, 0, ui.W, ui.H, Color.black); if (_stone < 2.2f) return; float a = Mathf.Clamp01((_stone - 2.2f) / 2.5f), cx = ui.W / 2, y = 150; ui.Sprite(Shapes.Soft, cx - 900, 560, 1800, 520, new Color(.95f, .72f, .4f, .2f * a)); ui.Sprite(Shapes.Circle, cx - 620, 830, 1240, 150, new Color(.36f, .28f, .19f, a)); var st = new Color(.5f, .49f, .47f, a); ui.Circle(cx, y + 230, 230, st); ui.Rect(cx - 230, y + 230, 460, 510, st); ui.Circle(cx, y + 230, 214, new Color(.58f, .57f, .54f, a)); ui.Rect(cx - 214, y + 230, 428, 510, new Color(.58f, .57f, .54f, a)); var ink = new Color(.13f, .12f, .11f, a);
            ui.Center(g.Name, cx, y + 130, 42, ink, Face.Serif, 380); ui.Center("known as \"" + g.Face + "\"", cx, y + 180, 23, ink, Face.Serif, 400); string[] r = { "Evenings", g.Evenings.ToString(), "Best win", Session.Money(g.BestWin), "Took along", Session.Money(g.MoneyBuried) }; for (int i = 0; i < 3; i++) { ui.Text(r[i * 2], cx - 170, y + 222 + i * 36, 22, ink); ui.Text(r[i * 2 + 1], cx + 170, y + 222 + i * 36, 23, ink, 1, Face.Bold); }
            ui.Center(g.Epitaph, cx, y + 390, 25, ink, Face.Serif, 380); ui.Center("Last words:", cx, y + 480, 18, Pal.A(ink, .8f)); ui.Center("\"" + g.LastWords + "\"", cx, y + 526, 22, ink, Face.Text, 380); if (_stone < 5) return; ui.Center(_mob.OneLife ? "One life: the car is gone as well. Your saved game is still there." : "In the boot of the car: " + Session.Money(My.Boot) + ". Your saved game is still there.", cx, 955, 24, Pal.Cream); if (ui.Button(cx - 170, 985, 340, 60, "The next face", true, Act.Confirm, true)) { _card = Card.None; Next(); }
        }
        private static void Next() { Say(Do(m => m.NextEvening())); _must = true; Orders(); Session.Save(); }

        // ---- places as drawn pages

        private sealed class Page : IMobPlace
        {
            private readonly MobPlace _at; private readonly Action<Ui> _draw; private float _t; public Page(MobPlace at, Action<Ui> draw) { _at = at; _draw = draw; } public void Open() { _t = 0; } public void Close() { }
            public void Draw(Ui ui, float dt) { if (_draw != null) _draw(ui); else if (ui.Button(ui.W / 2 - 100, ui.H - 120, 200, 56, "Go on")) Enter(MobPlace.CarPark); }
            public void Backdrop(Ui ui, float dt)
            {
                _t += dt; float w = ui.W, h = ui.H; void Soft(float x, float y, float sx, float sy, Color c) => ui.Sprite(Shapes.Soft, x - sx / 2, y - sy / 2, sx, sy, c); switch (_at)
                {
                    case MobPlace.CarPark: case MobPlace.Car: case MobPlace.Home: ui.Rect(0, 0, w, h, Pal.Hex("#0B0E18")); ui.Rect(0, h * .62f, w, h * .38f, Pal.Hex("#14141A")); ui.Circle(w * .84f, 170, 46, Pal.Hex("#E9E2C8")); ui.Circle(w * .84f + 18, 158, 42, Pal.Hex("#0B0E18")); for (int i = 0; i < 4; i++) { float lx = w * (.12f + i * .25f); ui.Rect(lx - 3, h * .3f, 6, h * .34f, Pal.Hex("#22232B")); Soft(lx, h * .3f, 260, 200, new Color(1, .8f, .45f, .35f)); Soft(lx, h * .66f, 420, 90, new Color(1, .75f, .4f, .16f)); } if (_at != MobPlace.Home) { float x = w * .5f - 210, y = h * .6f; ui.Round(x, y, 420, 74, 24, Pal.Hex("#5B2A22")); ui.Round(x + 90, y - 58, 230, 80, 30, Pal.Hex("#4A211B")); ui.Round(x + 108, y - 46, 92, 46, 12, Pal.Hex("#1B2230")); ui.Round(x + 212, y - 46, 92, 46, 12, Pal.Hex("#1B2230")); ui.Circle(x + 90, y + 74, 34, Pal.Black); ui.Circle(x + 330, y + 74, 34, Pal.Black); ui.Circle(x + 90, y + 74, 15, Pal.Dim); ui.Circle(x + 330, y + 74, 15, Pal.Dim); } if (_mob.Raining) for (int i = 0; i < 40; i++) { float rx = (i * 97.3f + _t * 60) % w, ry = (i * 173.7f + _t * 1300) % h; ui.Rect(rx, ry, 2, 26, new Color(.7f, .8f, 1, .22f), 6); } break;
                    case MobPlace.Washroom: ui.Rect(0, 0, w, h, Pal.Hex("#22302E")); for (int i = 0; i < w / 90; i++) ui.Rect(i * 90, 0, 2, h, new Color(0, 0, 0, .25f)); for (int i = 0; i < 12; i++) ui.Rect(0, i * 90, w, 2, new Color(0, 0, 0, .25f)); Soft(w * .28f, 420, 900, 900, new Color(.8f, 1, .92f, .12f)); break;
                    case MobPlace.Kitchen: ui.Rect(0, 0, w, h, Pal.Hex("#2B2621")); ui.Rect(0, h * .66f, w, 26, Pal.Hex("#8B8F92")); for (int i = 0; i < 7; i++) { ui.Rect(w * (.1f + i * .13f), 150, 4, 60, Pal.Dim); ui.Round(w * (.1f + i * .13f) - 34, 205, 72, 44, 14, Pal.Hex("#A5672F")); } Soft(w * .7f, h * .55f, 700, 420, new Color(1, .6f, .25f, .16f + .02f * Mathf.Sin(_t * 9))); break;
                    case MobPlace.BackRoom: ui.Rect(0, 0, w, h, Pal.Hex("#100D0B")); ui.Rect(w / 2 - 1.5f, 0, 3, 120, Pal.Black); Soft(w / 2, 330, 1100, 760, new Color(1, .82f, .5f, .2f + .015f * Mathf.Sin(_t * 13))); ui.Circle(w / 2, 132, 18, Pal.Hex("#FFE9B0")); ui.Round(w / 2 - 420, 440, 840, 30, 8, Pal.Hex("#4A3524")); ui.Rect(w / 2 - 380, 470, 18, 150, Pal.Hex("#33241A")); ui.Rect(w / 2 + 362, 470, 18, 150, Pal.Hex("#33241A")); ui.Circle(w / 2, 290, 52, Pal.Hex("#0A0807")); ui.Round(w / 2 - 105, 335, 210, 120, 46, Pal.Hex("#0A0807")); ui.Rect(w / 2 - 70, 248, 140, 9, Pal.Hex("#0A0807")); ui.Round(w / 2 - 44, 212, 88, 42, 10, Pal.Hex("#0A0807")); break;
                    case MobPlace.Road: ui.Rect(0, 0, w, h, Pal.Hex("#05060A")); for (int i = 0; i < 60; i++) ui.Circle((i * 211.7f) % w, (i * 89.3f) % (h * .5f), 1.2f + i % 3 * .5f, new Color(1, 1, .9f, .5f)); ui.Rect(0, h * .56f, w, h * .44f, Pal.Hex("#15110B")); Soft(w / 2, h * .72f, 1300, 420, new Color(1, .85f, .55f, .3f)); for (int i = 0; i < 6; i++) { float k = (i + _t * 1.5f % 1) / 6; ui.Rect(w / 2 - 3 - 10 * k * k, h * (.57f + .43f * k * k), 6 + 20 * k * k, 6 + 60 * k * k, new Color(.9f, .85f, .6f, .5f)); } break;
                }
            }
        }
        private static void CarPark(Ui ui)
        {
            Head(ui, "The car park", _mob.Raining ? "It rains. Dye and powder do not like that." : "Quiet, except for one cigarette."); float x = ui.W / 2, y = ui.H - 250; if (Card4(ui, x - 610, y, "To your car", "Boot, wardrobe, mirror")) Enter(MobPlace.Car); if (Card4(ui, x - 300, y, "The smoker", "Knows a lot, sells some of it")) { Say(Do(m => m.TalkTo(Me, "smoker"))); Orders(); } if (Card4(ui, x + 10, y, "Go in", My.Gone ? "Not tonight" : "Through the front door")) Inside(); if (Card4(ui, x + 320, y, "Leave", "Save and go to the menu")) Leave();
        }
        private static void Leave() { if (!PauseMenu.MayGo()) return; Session.Save(); GameRoot.Go("MenuMode"); }
        private static bool Card4(Ui ui, float x, float y, string a, string b) => ui.Button(x, y, 290, 96, a, true, Act.None, false, b);
        private static void Inside() { if (!Enter(MobPlace.Floor)) return; _mode.Put(World.Spawn.Pos, 0); }
        private static List<string> _pick; private static Part _part = Part.Clothes; private static readonly string[] Parts = Enum.GetNames(typeof(Part));
        private static List<string> Worn => My.Person.Look.Items.Select(w => w.Id).ToList();
        private static void Car(Ui ui)
        {
            _pick ??= Worn; var p = My; Head(ui, "The car", null); float x = ui.W / 2 - 700; Portrait(ui, x + 170, 330, _pick); float y = 660; ui.Panel(x - 10, y, 380, 300); ui.Text("On you", x + 12, y + 16, 23, Pal.Dim); ui.Text(Session.Money(Wallet), x + 350, y + 14, 27, Pal.Cream, 1, Face.Digits); ui.Text("In the boot", x + 12, y + 52, 23, Pal.Dim); ui.Text(Session.Money(p.Boot), x + 350, y + 50, 27, Pal.Win, 1, Face.Digits); decimal have = Math.Floor(Wallet), boot = Math.Floor(p.Boot); decimal[] step = { 100, 500, 0 };
            for (int i = 0; i < 3; i++) { decimal a = step[i] == 0 ? have : step[i], b = step[i] == 0 ? boot : step[i]; if (ui.Button(x + 8 + i * 118, y + 98, 112, 46, step[i] == 0 ? "All in" : "In " + step[i], a > 0 && a <= have)) { Say(Do(m => m.ToBoot(Me, a))); Orders(); } if (ui.Button(x + 8 + i * 118, y + 150, 112, 46, step[i] == 0 ? "All out" : "Out " + step[i], b > 0 && b <= boot)) { Say(Do(m => m.FromBoot(Me, b))); Orders(); } }
            if (ui.Button(x + 8, y + 210, 170, 60, "Get out", true, Act.Menu)) Enter(MobPlace.CarPark); if (ui.Button(x + 186, y + 210, 170, 60, "Drive home", !p.Gone, Act.None, false, "Ends the evening")) { Do(m => m.DriveHome(Me)); Orders(); return; }
            Wardrobe(ui, x + 400, 170, true);
        }
        private static void Wardrobe(Ui ui, float x, float y, bool car)
        {
            var p = My; for (int i = 0; i < Parts.Length; i++) if (ui.Button(x + i * 126, y, 120, 44, Parts[i], true, Act.None, (int)_part == i)) _part = (Part)i; y += 58; ui.Panel(x - 8, y, 1016, 640); y += 12; foreach (var it in Disguises.All)
            {
                if (it.Part != _part) continue; bool own = p.Wardrobe.Contains(it.Id) || it.Price == 0, here = car ? own : p.Spare.Contains(it.Id) || Worn.Contains(it.Id) || it.Price == 0 && (it.Part == Part.Walk || it.Part == Part.Accent); if (!car && !here) continue; bool on = _pick.Contains(it.Id); ui.Round(x, y, 1000, 62, 10, on ? new Color(.35f, .27f, .12f, .8f) : new Color(.1f, .085f, .07f, .8f)); ui.Text(it.Name, x + 14, y + 5, 23, own ? Pal.Cream : Pal.Dim, 0, Face.Bold); ui.Text(it.Pitch, x + 14, y + 33, 18, Pal.Dim);
                if (own) { if (ui.Button(x + 872, y + 10, 118, 42, on ? "Take off" : "Put on")) { if (on) _pick.Remove(it.Id); else { _pick.RemoveAll(o => Disguises.Item(o).Part == it.Part); _pick.Add(it.Id); } } if (car && it.Price > 0) { bool bag = p.Spare.Contains(it.Id); if (ui.Button(x + 762, y + 10, 104, 42, bag ? "In bag" : "To bag", bag || p.Spare.Count < 3, Act.None, bag)) { var l = p.Spare.ToList(); if (bag) l.Remove(it.Id); else l.Add(it.Id); Say(Do(m => m.Pack(Me, l))); } } }
                else if (ui.Button(x + 822, y + 10, 168, 42, "Buy " + Session.Money(it.Price), Wallet + p.Boot >= it.Price)) { Say(Do(m => m.Buy(Me, it.Id))); Orders(); } y += 68;
            }
            bool change = !new HashSet<string>(_pick).SetEquals(Worn); if (ui.Button(x + 700, 890, 300, 62, change ? "Change" : "Looks right", change, Act.Confirm, change)) { var r = Say(Do(m => m.Dress(Me, _pick))); Orders(); if (r.Ok) Sound.Play("card_shuffle", null, .5f); _pick = null; }
        }
        private static void Washroom(Ui ui)
        {
            _pick ??= Worn; Head(ui, "The washroom", "Only what you wear and what is in your bag. No cameras: even they have manners."); float x = ui.W / 2 - 700; Portrait(ui, x + 170, 370, _pick); Wardrobe(ui, x + 400, 170, false); if (ui.Button(x, 760, 340, 64, "Back to the floor", true, Act.Menu)) { if (Enter(MobPlace.Floor)) _mode.Put(Spots["washroom"], 180); }
        }
        private static void Kitchen(Ui ui)
        {
            Head(ui, "The kitchen", "Steam, noise, and nobody asks. Not for long."); if ((_wayT -= Time.deltaTime) <= 0) { _wayT = .5f; Ways(); } float x = ui.W / 2 - 420, y = 220; foreach (var w in _ways) { if (ui.Button(x, y, 840, 58, w.Name + ":  " + w.Hint, w.Can)) { Try(w.Id); return; } y += 66; } if (ui.Button(x, y + 14, 840, 58, "Back to the floor", true, Act.Menu)) { if (Enter(MobPlace.Floor)) _mode.Put(Spots["kitchen"], 180); }
        }
        private static void Home(Ui ui)
        {
            Head(ui, "Home", null); string last = ""; for (int i = _mob.News.Count - 1; i >= 0; i--) if (_mob.News[i].Player == Me) { last = _mob.News[i].Text; break; } float cx = ui.W / 2; ui.Panel(cx - 420, 300, 840, 380); ui.Center(last, cx, 390, 27, Pal.Cream, Face.Serif, 740); ui.Center("In the boot: " + Session.Money(My.Boot), cx, 490, 30, Pal.Win, Face.Digits); if (ui.Button(cx - 390, 580, 380, 64, "The next evening", true, Act.Confirm, true)) Next(); if (ui.Button(cx + 10, 580, 380, 64, "Main menu", true, Act.Menu)) Leave();
        }

        /// <summary>What the player looks like, as a drawing.</summary>
        private static void Portrait(Ui ui, float cx, float y, List<string> items)
        {
            DisguiseItem Of(Part p) { foreach (var id in items) { var i = Disguises.Item(id); if (i.Part == p) return i; } return null; } Color Tone(DisguiseItem i, string plain) => i == null ? Pal.Hex(plain) : i.Style switch { Style.Smart => Pal.Hex("#22242E"), Style.Work => Pal.Hex("#3E5570"), Style.Holiday => Pal.Hex("#C8743A"), Style.Flashy => Pal.Hex("#A23A6E"), Style.Old => Pal.Hex("#7D7468"), Style.Sport => Pal.Hex("#2F7D5B"), _ => Pal.Hex(plain) };
            ui.Round(cx - 180, y - 190, 360, 500, 26, Pal.Hex("#0F1418")); ui.Outline(cx - 180, y - 190, 360, 500, 26, Pal.GoldDark); var skin = Pal.Hex("#C99B78"); var cl = Of(Part.Clothes); var hair = Of(Part.Hair); var beard = Of(Part.Beard); var hat = Of(Part.Hat); var glass = Of(Part.Glasses); var bag = Of(Part.Bag); ui.Round(cx - 30, y + 50, 60, 70, 10, Pal.Hex("#B4865F")); ui.Round(cx - 130, y + 100, 260, 200, 60, Tone(cl, "#5A4A3C")); ui.Rect(cx - 2, y + 130, 4, 160, new Color(0, 0, 0, .35f)); if (cl != null && cl.Style == Style.Holiday) for (int i = 0; i < 9; i++) ui.Circle(cx - 90 + i % 5 * 45, y + 150 + i / 5 * 60 + i % 2 * 20, 11, Pal.Hex("#F4D35E")); if (cl != null && cl.Style == Style.Smart) { ui.Line(cx, y + 170, cx - 34, y + 108, 12, Pal.Cream); ui.Line(cx, y + 170, cx + 34, y + 108, 12, Pal.Cream); ui.Line(cx, y + 118, cx, y + 190, 11, Pal.Burgundy); }
            var hc = hair == null ? Pal.Hex("#4A3323") : hair.Style == Style.Old ? Pal.Hex("#C9C5BC") : hair.Style == Style.Flashy ? Pal.Hex("#C2562B") : hair.Style == Style.Smart ? Pal.Hex("#14110F") : Pal.Hex("#D8B45A"); ui.Circle(cx, y - 14, 88, hc); if (hair != null) ui.Round(cx - 88, y - 14, 176, 78, 30, hc); ui.Sprite(Shapes.Circle, cx - 72, y - 76, 144, 174, skin); ui.Circle(cx - 27, y, 7, Pal.Ink); ui.Circle(cx + 27, y, 7, Pal.Ink); ui.Round(cx - 8, y + 6, 16, 32, 8, Pal.Hex("#BD8E6B")); ui.Rect(cx - 20, y + 58, 40, 4, Pal.Hex("#7A3B34"));
            if (beard != null) { bool full = beard.Hides > .15; if (full) { ui.Sprite(Shapes.Circle, cx - 62, y + 40, 124, 92, hc); ui.Rect(cx - 18, y + 60, 36, 5, Pal.Hex("#7A3B34")); } ui.Round(cx - 34, y + 42, 68, 13, 6, Color.Lerp(hc, Color.black, .2f)); } if (glass != null) { bool dark = glass.Hides > .12; foreach (int s in new[] { -1, 1 }) { ui.Ring(cx + s * 29, y, 25, Pal.Ink); if (dark) ui.Circle(cx + s * 29, y, 22, new Color(.03f, .03f, .05f, .92f)); } ui.Rect(cx - 7, y - 3, 14, 4, Pal.Ink); } if (hat != null) { var c = Tone(hat, "#3C332B"); ui.Round(cx - 118, y - 62, 236, 20, 10, c); ui.Round(cx - 72, y - 130, 144, 78, 24, c); ui.Rect(cx - 72, y - 74, 144, 12, Color.Lerp(c, Color.black, .45f)); } if (bag != null) { ui.Round(cx + 88, y + 210, 80, 78, 14, Tone(bag, "#6B4A2B")); ui.Ring(cx + 128, y + 206, 24, Tone(bag, "#6B4A2B")); }
            string line = null; if (items.Count > 0) { if (_drawn != string.Join(",", items)) { _drawn = string.Join(",", items); var look = My.Person.Look; _drawnLine = new HashSet<string>(items).SetEquals(look.Items.Select(w => w.Id)) ? Disguises.Remark(look) ?? Disguises.CostumeLine(look) ?? "" : ""; } line = _drawnLine; } if (!string.IsNullOrEmpty(line)) ui.Center(line, cx, y + 282, 18, Pal.Cream, Face.Text, 340);
        }
        private static string _drawn, _drawnLine;
    }
}
