using System.Collections.Generic;
using Casino.Mob;
using UnityEngine;
using MobPlace = Casino.Mob.Place;

namespace Lbc
{
    /// <summary>Signals and what the house thinks connects the friends: the real places for the rules at the host, and the page "Your team" in the journal.</summary>
    public static partial class GuestMob
    {
        /// <summary>Why no signal can be made now, "" when it can.</summary>
        public static string NoSigns => !On ? "" : My.Talk != null || My.Gone ? "Not now. Somebody is looking at your hands." : My.Place != MobPlace.Floor ? "Nobody watches out here. Just talk." : "";
        private static CodeView _code; private static int _codeAt = -999; private static GuestGame _codeOf;
        private static CodeView Code { get { if (_code == null || _codeOf != _mob || Time.frameCount - _codeAt > 30) { _code = _mob.CodeOf(Me); _codeAt = Time.frameCount; _codeOf = _mob; } return _code; } }
        /// <summary>The code this player knows. Without a mob it stays the first one.</summary>
        public static int CodeNow => On ? Code.Code : 0;
        public static void Sign(Signal what, bool clear) { if (On) Say(Do(m => m.Signal(Me, what, clear))); }

        /// <summary>Host: who could see this player now. Everybody is put where the figure really is, on the chair too, before the rules measure.</summary>
        private static IReadOnlyList<Viewer> Lookers(int from)
        {
            var l = new List<Viewer>(); if (_host == null || !_host.Where(from, out var s)) return l; var a = Signs.Eyes(s, out _); Stands(from, s); foreach (var p in _mob.Players)
            {
                if (p.Number == from || p.Place != MobPlace.Floor || !_host.Where(p.Number, out var t)) continue; bool away = false; foreach (var i in _host.Players) away |= i.Id == p.Number && i.Away; if (away) continue;
                var b = Signs.Eyes(t, out float yaw); Stands(p.Number, t); l.Add(new Viewer(p.Number, yaw, (a - b).sqrMagnitude > 400 || Signs.Blocked(b, a)));
            }
            return l;
        }
        private static void Stands(int player, Casino.Net.Stance s) { var p = _mob.Player(player); if (p.Place == MobPlace.Floor) _mob.Move(player, s.X, s.Z, p.Person.Light, p.Person.Crowd); }

        // ---- the page

        private static bool HasTeam => _mob.Teamwork && _mob.Players.Count > 1;
        private static void TeamPage(Ui ui, float x, float y, float w, float h)
        {
            var c = Code; ui.Text("Your code", x, y - 4, 40, Pal.Gold, 0, Face.Serif); ui.Text(c.Text, x, y + 52, 24, c.Old ? Pal.Lose : Soft); float left = w * .66f, top = y; y += 104; float a = x + left * .28f, b = x + left * .52f, k = x + left * .845f;
            ui.Text("It means", x + 14, y, 20, Pal.Dim); ui.Text("Small, 8 m", a, y, 20, Pal.Dim); ui.Text("Clear, 18 m", b, y, 20, Pal.Dim); ui.Text("The house knows it", k, y, 20, Pal.Dim); y += 34;
            for (int i = 0; i < c.Lines.Count; i++)
            {
                var l = c.Lines[i]; if (i % 2 == 0) ui.Round(x, y - 4, left, 58, 8, new Color(1, .93f, .8f, .035f)); ui.Text(l.Wheel, x + 14, y + 10, 25, Pal.Cream, 0, Face.Bold); ui.Text(l.Small, a, y + 11, 23, Pal.Cream); ui.Text(l.Clear, b, y + 11, 23, Pal.Cream); ui.Bar(k, y + 20, left * .14f, 12, (float)l.Known, l.Known >= .6 ? Pal.Lose : l.Known >= .3 ? Pal.Gold : Pal.Win); y += 60;
            }
            y += 22; bool here = Where == MobPlace.CarPark || Where == MobPlace.Car; if (ui.Button(x, y, 250, 58, "A new code", here && My.Talk == null, Act.None, here)) { _codeAt = -999; Say(Do(m => m.NewCode(Me))); } ui.Paragraph(here ? "Friends who are out here learn it at once, the others when they come out." : "You can make a new one in the car park or in the car.", x + 274, y + 14, left - 290, 23, Soft);
            float rx = x + left + 56, rw = w - left - 56; y = top; ui.Text("What the house thinks", rx, y - 4, 40, Pal.Gold, 0, Face.Serif); y += 66; var ties = _mob.TiesOf(Me); foreach (var p in _mob.Players)
            {
                if (p.Number == Me) continue; double v = 0; string say = "They have not put you two together."; foreach (var t in ties) if (t.Player == p.Number) { v = t.Strength; say = t.Text; } ui.Text("You and " + p.Name, rx, y, 27, Friends.ColourOf(p.Number), 0, Face.Bold); y += 40; ui.Bar(rx, y, rw, 14, (float)v / 100, v >= 55 ? Pal.Lose : v >= 35 ? Pal.Gold : Pal.Win); y += 24; y += ui.Paragraph(say, rx, y, rw, 23, Pal.Cream) + 22; if (y > 720) break;
            }
            ui.Paragraph("Big bets right after a signal tie you together. If one of you is caught, they look for the others.", rx, y + 4, rw, 21, Pal.Dim);
        }
    }
}
