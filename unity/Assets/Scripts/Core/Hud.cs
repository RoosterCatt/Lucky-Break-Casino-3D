using System;
using System.Collections.Generic;
using UnityEngine;

namespace Lbc
{
    /// <summary>Money display, win shows and messages, the same for all games.</summary>
    public static class Hud
    {
        private sealed class Bit { public Vector2 P, V; public float T, Life, Turn, Spin, Size; public int Kind; public Color C; }
        private static readonly List<Bit> _bits = new List<Bit>(); private static float _shown = -1, _winT = 99, _winLife; private static string _win, _sub; private static int _level; private static float _rain, _count; private static decimal _amount; private static Color _tone;
        public static bool ShowMoney; /// <summary>The small box after a round is on the screen: other boxes wait or make room.</summary>
        public static bool Showing => _winT < _winLife; private static float Middle(Ui ui) => _level > 0 ? ui.H * .3f : Mathf.Max(ui.H * .2f, Encounters.Low + 54); /// <summary>Lower edge of the small box, 0 without one.</summary>
        public static float Low(Ui ui) => Showing && _level <= 0 ? Middle(ui) + 74 : 0; public static void Toast(string s, Color? c = null, float seconds = 3) => GameRoot.Ui?.Toast(s, c, seconds);

        /// <summary>The show after a round: 0 small, 1 big, 2 jackpot. Same limits as the 2D game.</summary>
        public static void Result(decimal staked, decimal returned, bool special)
        {
            decimal net = returned - staked; _amount = returned; _count = 0; _winT = 0;
            if (net > 0) { _level = special || staked > 0 && net >= staked * 50 ? 2 : staked > 0 && net >= staked * 8 ? 1 : 0; _win = _level == 2 ? "JACKPOT WIN" : _level == 1 ? "BIG WIN" : "You win"; _tone = Pal.Gold; _winLife = _level == 2 ? 6 : _level == 1 ? 4.2f : 2.4f; _sub = "+" + Session.Money(net); Sound.Play(_level == 2 ? "jackpot" : _level == 1 ? "win_big" : "win_small"); if (_level > 0) { _rain = _level == 2 ? 4 : 1.6f; Sound.Play("coin_burst"); } }
            else if (net == 0 && staked > 0) { _level = -1; _win = "Push"; _sub = "Your bet comes back"; _tone = Pal.Cream; _winLife = 1.8f; Sound.Play("chip_slide"); }
            else if (staked > 0) { _level = -1; _win = returned > 0 ? "Returned " + Session.Money(returned) : "No win"; _sub = Session.Money(net); _tone = Pal.Dim; _winLife = 1.8f; Sound.Play("lose", null, .5f); } else _winT = 99;
        }
        public static void Quiet() { _winT = 99; _bits.Clear(); _rain = 0; }

        public static void Draw(Ui ui, float dt)
        {
            if (ShowMoney && Session.Player != null) Money(ui, dt); _winT += dt;
            if (_winT < _winLife)
            {
                float a = Mathf.Min(1, Mathf.Min(_winT * 6, (_winLife - _winT) * 3)), pop = 1 + Mathf.Max(0, .25f - _winT) * 1.6f, cy = Middle(ui), size = _level == 2 ? 120 : _level == 1 ? 92 : 46;
                if (_level > 0) { ui.Sprite(Shapes.Soft, ui.W / 2 - 700, cy - 240, 1400, 480, new Color(.05f, .03f, 0, .75f * a)); ui.Sprite(Shapes.Soft, ui.W / 2 - 420, cy - 180, 840, 360, new Color(1, .7f, .2f, .22f * a)); _count = Mathf.Min(1, _count + dt / (_level == 2 ? 2.6f : 1.4f)); ui.Center(_win, ui.W / 2 + 4, cy + 5, size * pop, new Color(0, 0, 0, a * .6f), Face.Serif); ui.Center(_win, ui.W / 2, cy, size * pop, Pal.A(_tone, a), Face.Serif); ui.Center(Session.Money(Math.Round(_amount * (decimal)_count, 2)), ui.W / 2, cy + size * .95f, size * .66f, Pal.A(Pal.Cream, a), Face.Digits); }
                else { float w = Mathf.Max(Ui.Width(_win, size, Face.Bold), Ui.Width(_sub, 30, Face.Bold)) + 90; ui.Round(ui.W / 2 - w / 2, cy - 44, w, 108, 24, Pal.A(Pal.Glass, a)); ui.Outline(ui.W / 2 - w / 2, cy - 44, w, 108, 24, Pal.A(_tone, a)); ui.Center(_win, ui.W / 2, cy - 8, size, Pal.A(_tone, a)); ui.Center(_sub, ui.W / 2, cy + 36, 30, Pal.A(_level == 0 ? Pal.Win : Pal.Cream, a), Face.Digits); }
            }
            if (_rain > 0) { _rain -= dt; for (int i = 0; i < (_level == 2 ? 4 : 2); i++) _bits.Add(new Bit { P = new Vector2(UnityEngine.Random.value * ui.W, -30), V = new Vector2(UnityEngine.Random.Range(-60f, 60), UnityEngine.Random.Range(260f, 560)), Life = 4, Turn = UnityEngine.Random.value * 360, Spin = UnityEngine.Random.Range(-300f, 300), Size = UnityEngine.Random.Range(14f, 30), Kind = UnityEngine.Random.Range(0, 3), C = Color.Lerp(Pal.Gold, UnityEngine.Random.value < .5f ? Pal.Red : Pal.Cream, UnityEngine.Random.value * .8f) }); }
            for (int i = _bits.Count - 1; i >= 0; i--) { var b = _bits[i]; b.T += dt; b.V.y += 220 * dt; b.P += b.V * dt; b.Turn += b.Spin * dt; if (b.T > b.Life || b.P.y > ui.H + 40) { _bits.RemoveAt(i); continue; } float sq = Mathf.Abs(Mathf.Cos(b.Turn * Mathf.Deg2Rad * 1.7f)); if (b.Kind == 0) { ui.Sprite(Shapes.Circle, b.P.x - b.Size * sq / 2, b.P.y - b.Size / 2, Mathf.Max(3, b.Size * sq), b.Size, Pal.Gold); } else ui.Rect(b.P.x, b.P.y, b.Size, b.Size * .45f, b.C, b.Turn); }
        }

        private static void Money(Ui ui, float dt)
        {
            decimal laid = GameRoot.Mode is GuestMode m && m.At != null ? Math.Min(m.At.OnTable, Session.ToBet) : 0, free = Session.ToBet - laid; float real = (float)free; if (_shown < 0) _shown = real; _shown = Mathf.Abs(_shown - real) < .5f ? real : Mathf.Lerp(_shown, real, 1 - Mathf.Exp(-dt * 7)); bool pot = TeamPot.In, debt = !pot && Session.Debt > 0; float w = 300, h = pot ? 122 : debt ? 104 : 70, x = 26, y = 24; float next = x + w + 8; void Box(string what, string sum, Color ink) { float wide = Mathf.Max(136, Ui.Width(sum, 28, Face.Digits) + 32); ui.Panel(next, y, wide, 70); ui.Center(what, next + wide / 2, y + 19, 19, Pal.Dim, Face.Text); ui.Center(sum, next + wide / 2, y + 45, 28, ink, Face.Digits); next += wide + 8; } var at = (GameRoot.Mode as GuestMode)?.At; if (at != null) Box("Max bet", at.MaxBetText, at.MaxBet > 0 && at.MaxBet < Floors.BetLimit(at) && at.MaxBet == GuestMob.Limit ? Pal.Lose : Pal.Cream); if (laid > 0) Box("On the table", Session.Money(laid), Pal.Gold); ui.Panel(x, y, w, h);
            ui.Circle(x + 38, y + 35, 19, Pal.Gold); ui.Center("$", x + 38, y + 35, 28, Pal.Ink); ui.Text(_shown == real ? Session.Money(free) : Session.Money((decimal)Mathf.Round(_shown)), x + 70, y + 14, 40, Pal.Cream, 0, Face.Digits); if (pot) PotUi.UnderMoney(ui, x, y, w); if (debt) ui.Text("You owe the house " + Session.Money(Session.Debt), x + 24, y + 68, 21, Pal.Lose);
        }
        public static void ResetMoney() => _shown = -1;
    }
}
