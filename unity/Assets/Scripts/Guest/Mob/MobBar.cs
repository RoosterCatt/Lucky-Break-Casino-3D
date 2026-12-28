using System;
using System.Collections.Generic;
using Casino.Mob;
using UnityEngine;
using MobPlace = Casino.Mob.Place;
using MobStage = Casino.Mob.Stage;

namespace Lbc
{
    /// <summary>The danger bar, why it moved, who looks, and everything the player can answer or use on the floor.</summary>
    public static partial class GuestMob
    {
        private sealed class Line { public Icon I; public string S; public double D; public float T; }
        private static readonly List<Line> _lines = new List<Line>(); private static float _shown, _seen; private static int _news; private static MobStage _stageWas; private static float _flash = 9;
        private static readonly Color[] Tones = { Pal.Dim, Pal.Hex("#D8C27A"), Pal.Hex("#E8A33C"), Pal.Hex("#E5702E"), Pal.Hex("#E0352B") };
        private static void ClearBar() { _lines.Clear(); _shown = (float)_mob.Danger(Me); _stageWas = _mob.StageOf(Me); _flash = 9; _seen = 0; }
        private static void Note(Icon i, string s, double d = 0) { if (string.IsNullOrEmpty(s)) return; int bar = s.IndexOf(' '); if (bar > 0 && bar < 5 && (s[0] == '+' || s[0] == '-')) s = s.Substring(bar + 1); while (_lines.Count > 2) { int k = _lines.FindIndex(l => l.D == 0); _lines.RemoveAt(k < 0 ? 0 : k); } if (s.Length > 96) { int cut = s.LastIndexOf(' ', 96); _more = s.Substring(cut + 1); s = s.Substring(0, cut); } _lines.Add(new Line { I = i, S = s, D = d }); if (_more != null) { var m = _more; _more = null; _lines.Add(new Line { I = Icon.None, S = m }); } }
        private static string _more; private static int _belowAt = -9; private static float _below;
        /// <summary>First free line on the left under money, bar and quest line.</summary>
        internal static float Below => Time.frameCount - _belowAt <= 1 ? _below : TeamPot.In ? 154 : Session.Debt > 0 ? 136 : 102;

        private static void Bar(Ui ui, float dt)
        {
            float danger = (float)_mob.Danger(Me); var stage = _mob.StageOf(Me); _shown = Mathf.Lerp(_shown, danger, 1 - Mathf.Exp(-dt * 4)); _seen = Mathf.Lerp(_seen, Where == MobPlace.Floor ? (float)_mob.Seen(Me) : 0, 1 - Mathf.Exp(-dt * 5)); if (stage != _stageWas) { _stageWas = stage; _flash = 0; } _flash += dt;
            float x = 26, y = TeamPot.In ? 152 : Session.Debt > 0 ? 134 : 100, w = 300; var tone = Tones[(int)stage]; ui.Round(x, y, w, 52, 14, Pal.Glass); if (_flash < 2.4f && _flash % .6f < .35f) ui.Outline(x, y, w, 52, 14, tone); ui.Text(GuestGame.StageName(stage), x + 18, y + 5, 23, tone, 0, Face.Bold); Eye(ui, x + w - 34, y + 18, _seen);
            ui.Round(x + 16, y + 35, w - 32, 8, 4, new Color(.2f, .17f, .15f)); if (_shown > .5f) ui.Round(x + 16, y + 35, Mathf.Max(8, (w - 32) * _shown / 100), 8, 4, tone); for (int i = 1; i < 5; i++) ui.Rect(x + 16 + (w - 32) * i / 5f - 1, y + 33, 2, 12, Pal.Ink);
            y += 60; y += Lbc.Guards.Sign(ui, x, y); y += GoalLine(ui, x, y); _below = y; _belowAt = Time.frameCount; y += Shared.SignRoom; if (!_mode.PanelOpen && (!StoryOn || _card == Card.None && Where != MobPlace.Home)) for (int i = 0; !Quiet && i < _lines.Count; i++) { var l = _lines[i]; l.T += dt; float a = Mathf.Min(1, (8 - l.T) * 2); if (a <= 0) { _lines.RemoveAt(i--); continue; } float tw = Ui.Width(l.S, 20) + 56; ui.Round(x, y, tw, 34, 10, new Color(.05f, .04f, .03f, .82f * a)); if (l.I != Icon.None) Glyph(ui, l.I, x + 20, y + 17, Pal.A(l.D > 0 ? Pal.Lose : l.D < 0 ? Pal.Win : Pal.Gold, a), l.D); ui.Text(l.S, x + 40, y + 5, 20, Pal.A(Pal.Cream, a)); y += 38; }
            if (Where == MobPlace.Floor && My.Favour is Favour f) { if (_favour != f.Progress || _favourLine == null) { _favour = f.Progress; _favourLine = "A favour: " + f.Title + (f.Needed > 1 ? "  " + Math.Min(100, Math.Floor(f.Progress / f.Needed * 100)) + " %" : ""); } ui.Text(_favourLine, x + 6, y + 2, 20, Pal.Gold); } else _favourLine = null;
        }
        private static double _favour; private static string _favourLine;
        private static void Eye(Ui ui, float x, float y, float how) { var c = Color.Lerp(new Color(.4f, .36f, .3f), how > .5f ? Pal.Lose : Pal.Gold, how * 2); float open = Mathf.Lerp(.12f, 1, Mathf.Clamp01(how * 2.5f)); ui.Sprite(Shapes.Circle, x - 15, y - 9 * open, 30, 18 * open, c); if (open > .3f) { ui.Circle(x, y, 6.5f * open, Pal.Ink); ui.Circle(x + 2, y - 2, 1.8f, Pal.Cream); } }
        /// <summary>Small signs for the reasons; made of a few shapes.</summary>
        private static void Glyph(Ui ui, Icon i, float x, float y, Color c, double d)
        {
            switch (i)
            {
                case Icon.Eye: case Icon.Face: ui.Sprite(Shapes.Circle, x - 11, y - 7, 22, 14, c); ui.Circle(x, y, 4.5f, Pal.Ink); break;
                case Icon.Camera: ui.Round(x - 11, y - 6, 16, 12, 3, c); ui.Rect(x + 6, y - 3, 5, 6, c); break;
                case Icon.Dice: ui.Round(x - 9, y - 9, 18, 18, 4, c); ui.Circle(x - 4, y - 4, 2, Pal.Ink); ui.Circle(x + 4, y + 4, 2, Pal.Ink); ui.Circle(x, y, 2, Pal.Ink); break;
                case Icon.Money: case Icon.Envelope: ui.Circle(x, y, 10, c); ui.Center("$", x, y, 16, Pal.Ink); break;
                case Icon.Count: ui.Round(x - 8, y - 11, 13, 19, 3, Pal.A(c, .55f)); ui.Round(x - 3, y - 8, 13, 19, 3, c); break;
                case Icon.Door: ui.Round(x - 7, y - 11, 14, 22, 2, c); ui.Circle(x + 3, y, 1.8f, Pal.Ink); break;
                case Icon.Glass: ui.Round(x - 7, y - 9, 14, 13, 5, c); ui.Rect(x - 1.5f, y + 3, 3, 6, c); ui.Rect(x - 6, y + 8, 12, 2.5f, c); break;
                case Icon.Clock: ui.Circle(x, y, 10, c); ui.Rect(x - 1, y - 7, 2, 8, Pal.Ink); ui.Rect(x, y - 1, 6, 2, Pal.Ink); break;
                case Icon.Talk: ui.Round(x - 11, y - 9, 22, 14, 6, c); ui.Rect(x - 5, y + 3, 5, 6, c, 35); break;
                case Icon.Shovel: ui.Rect(x - 1.5f, y - 11, 3, 14, c); ui.Round(x - 6, y + 1, 12, 11, 5, c); break;
                case Icon.Car: ui.Round(x - 11, y - 2, 22, 8, 3, c); ui.Round(x - 6, y - 8, 12, 9, 3, c); ui.Circle(x - 6, y + 6, 3, c); ui.Circle(x + 6, y + 6, 3, c); break;
                case Icon.Fist: ui.Round(x - 9, y - 8, 18, 15, 5, c); for (int k = 0; k < 3; k++) ui.Rect(x - 5 + k * 5, y - 7, 1.5f, 7, Pal.Ink); break;
                default: ui.Center(d > 0 ? "+" : d < 0 ? "-" : "!", x, y, 24, c); break;
            }
        }

        // ---- on the floor

        private sealed class Way { public string Id, Name, Hint; public bool Here, Can; public Vector3 At; } private static readonly List<Way> _ways = new List<Way>(); private static float _wayT;
        private static void Ways() { _ways.Clear(); foreach (var e in Exits.All) { bool spot = Spots.TryGetValue(e.Id, out var at); if (!spot && Where != MobPlace.Floor) continue; string no = _mob.ExitProblem(Me, e.Id); _ways.Add(new Way { Id = e.Id, Name = e.Name, At = at, Here = !spot, Can = no.Length == 0, Hint = no.Length > 0 ? no : GuestGame.Odds100(_mob.ExitChance(Me, e.Id)) }); } }
        private static readonly Act[] Foot = { Act.Answer1, Act.Answer2, Act.Answer3, Act.Answer4 }, Chair = { Act.SeatAnswer1, Act.SeatAnswer2, Act.SeatAnswer3, Act.SeatAnswer4 };
        internal static void Try(string id) { TestTried = true; var r = Do(m => m.TryExit(Me, id)); Sound.Play("door", null, .7f); Orders(); if (r.Message.Length > 0) { if (My.Talk != null) Note(Icon.Door, r.Message); else Hud.Toast(r.Message, r.Ok ? Pal.Win : Pal.Lose, 6); } _wayT = 0; }
        /// <summary>The player uses the front door. True: the car park is there, the menu waits.</summary>
        public static bool Door() { if (!On) return false; if (Hunted) Try("main_door"); else { Session.LeaveGame(); Enter(MobPlace.CarPark); } return true; }
        internal static bool Enter(MobPlace to) { if (to == MobPlace.Floor && Lbc.Guards.Shut()) return false; if (to == MobPlace.Floor) Floors.SlipNow(); var r = Do(m => m.Go(Me, to)); if (!r.Ok) { Say(r); return false; } if (to == MobPlace.Floor) { _look = 0; _held = true; } Sound.Play("door", null, .5f); Orders(); return true; }

        private static void Floor(Ui ui, float dt)
        {
            bool sits = _mode.At != null; _atDoor = false; var keys = sits ? Chair : Foot; if (_offer != Offer.None && !Encounters.Holds)
            {
                _offerT -= dt; bool dinner = _offer == Offer.Dinner; if (dinner && My.InviteMinutes <= 0 || _offerT <= 0) { if (!dinner) Do(m => { m.AnswerDrink(Me, false); return 0; }); Send(); }
                else { if (sits) Keys.AnswerAt = Time.frameCount; float w = sits ? 366 : 620, x = sits ? 26 : ui.W / 2 - w / 2, y = sits ? ui.H * .5f : ui.H * .56f, bw = sits ? w - 40 : 284; ui.Panel(x, y, w, sits ? 166 : 118); ui.Center(dinner ? "The manager would like to buy you dinner" : "\"With the compliments of the house.\"", x + w / 2, y + 34, 26, Pal.Cream, Face.Serif, w - 30); bool yes = ui.Button(x + 20, y + 62, bw, 44, dinner ? "Follow them" : "Take the glass", !sits || !dinner || _mode.At.CanLeave, keys[0]), no = ui.Button(sits ? x + 20 : x + 316, sits ? y + 112 : y + 62, bw, 44, dinner ? "Another time" : "No, thank you", true, keys[1]); if (yes || no) { if (dinner) Say(Do(m => m.AnswerInvite(Me, yes))); else { Note(Icon.Glass, Do(m => m.AnswerDrink(Me, yes)).Message); if (yes) Sound.Play("potion", null, .6f); } Send(); } }
            }
            if ((_wayT -= dt) <= 0) { _wayT = .5f; if (Hunted) Ways(); else _ways.Clear(); if (!Hunted) Sound.Duck = 1; }
            if (Hunted && !sits && _ways.Count > 0)
            {
                float x = ui.W - 392, y = 130; ui.Round(x, y, 366, 44 + _ways.Count * 40, 16, Pal.Glass); ui.Text("Ways out", x + 18, y + 8, 24, Tones[4], 0, Face.Bold); y += 42; int key = 0; for (int i = 0; i < _ways.Count; i++)
                { var w = _ways[i]; var c = w.Can ? Pal.Cream : Pal.Dim; if (w.Here && w.Can && key < 3) { var k = Foot[key++]; ui.Round(x + 14, y + 4, 28, 28, 6, Pal.Gold); ui.Center(Keys.Name(k), x + 28, y + 18, 18, Pal.Ink); if (!Encounters.Holds && _offer == Offer.None && ui.Key(k)) { Try(w.Id); return; } } else if (!w.Here) { var d = w.At - _mode.Place; float turn = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg - _mode.Yaw; float r = turn * Mathf.Deg2Rad; ui.Line(x + 28 - Mathf.Sin(r) * 9, y + 18 + Mathf.Cos(r) * 9, x + 28 + Mathf.Sin(r) * 11, y + 18 - Mathf.Cos(r) * 11, 3, c); ui.Circle(x + 28 + Mathf.Sin(r) * 11, y + 18 - Mathf.Cos(r) * 11, 4, c); } ui.Text(w.Name, x + 50, y + 1, 20, c, 0, Face.Bold); ui.Text(w.Can ? w.Hint : "not now", x + 352, y + 3, 18, w.Can ? Pal.Gold : Pal.Dim, 1); y += 40; }
            }
            bool story = StoryFloor(ui, _mode.Place, dt); if (sits || Encounters.Holds || _mode.PanelOpen) return; var me = _mode.Place; if (ui.Key(Act.Journal)) { _card = Card.Journal; return; } if (ui.Key(Act.Hat)) Hat(); if (story) return; /* a person or a place of the story has the key E, but the journal opens anywhere */
            string best = null; foreach (var s in Spots) if (s.Key != "main_door" && (s.Value - me).sqrMagnitude < 2.2f && LooksAt(s.Key)) best = s.Key; _atDoor = best != null; if (best == "washroom") { ui.Prompt(Keys.Name(Act.Use), "Washroom", "A mirror, a lock, and what is in your bag"); if (ui.Key(Act.Use)) Enter(MobPlace.Washroom); return; }
            if (best == "bag") { if (My.Favour is Favour f && f.Id == "bag") { ui.Prompt(Keys.Name(Act.Use), "A brown bag", "It is for you. Do not look inside"); if (ui.Key(Act.Use)) { Say(Do(m => m.TakeBag(Me))); Orders(); } return; } }
            else if (best != null) { bool ok = _mob.ExitProblem(Me, best).Length == 0; if (_near != best || Time.time > _nearT) { _near = best; _nearT = Time.time + .5f; _nearS = ok ? "Slip out this way: " + GuestGame.Odds100(_mob.ExitChance(Me, best)) : _mob.ExitProblem(Me, best); } ui.Prompt(Keys.Name(Act.Use), Exits.Find(best).Name, _nearS); if (ok && ui.Key(Act.Use)) Try(best); return; }
            Watcher who = null; float far = 2.6f; foreach (var w in _eyes) if (w.P?.Go != null && w.By == null && (w.O.Kind == EyeKind.PitBoss || w.O.Kind == EyeKind.Guard || w.O.Kind == EyeKind.Doorman)) { var d = w.P.T.position - me; d.y = 0; float m = d.magnitude; if (m < far && Mathf.Abs(Mathf.DeltaAngle(_mode.Yaw, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg)) < 50) { far = m; who = w; } }
            if (who != null) { ui.Center(Keys.Name(Act.Word) + "  A quiet word with " + who.O.Name, ui.W / 2, ui.H * .7f + 122, 22, Pal.Cream); if (ui.Key(Act.Word)) { _word = who; Turn(who.P); } }
        }
        private static string _near, _nearS = ""; private static float _nearT;
        /// <summary>Hat and glasses off, or on again from the bag, wherever one stands.</summary>
        private static void Hat() { var p = My; var on = new List<string>(); bool had = false; foreach (var w in p.Person.Look.Items) if (w.Item.Part == Part.Hat || w.Item.Part == Part.Glasses) had = true; else on.Add(w.Id); if (!had) foreach (var id in p.Spare) { var part = Disguises.Item(id).Part; if ((part == Part.Hat || part == Part.Glasses) && !on.Exists(o => Disguises.Item(o).Part == part)) { on.Add(id); had = true; } } if (!had) { Hud.Toast("No hat and no glasses with you"); return; } Say(Do(m => m.Dress(Me, on))); Orders(); }
    }
}
