using System.Globalization;
using UnityEngine;

namespace Lbc
{
    /// <summary>The line for trying things out: the key left of the 1 opens it, "/money 5000" and Enter puts money into the wallet. Works at a table, on foot and outside; a visitor in somebody else's house has none.</summary>
    public static class DevLine
    {
        public static bool Open { get; private set; } private static string _text = "", _said = ""; private static bool _good; private static int _was = -9;
        private const string Help = "/money 5000     adds money     (/money -5000 takes some away)";
        private static bool Down(KeyCode k) => Ui.Robot ? Ui.RobotKey == k : Input.GetKeyDown(k);
        /// <summary>Before the room and the tables read the keys. While the line is open, letters are letters.</summary>
        public static void Tick(Ui ui)
        {
            bool may = GameRoot.Mode is GuestMode && !PauseMenu.IsOpen && !Friends.Remote; if (Open && !may) Shut();
            if (!Open) { if (may && !Ui.Typing && !Keys.Listening && Down(KeyCode.BackQuote)) { Open = true; _text = "/"; _said = ""; Input.ResetInputAxes(); Ui.Typing = true; _was = Time.frameCount; } return; }
            Ui.Typing = true; if (Down(KeyCode.Escape) || Down(KeyCode.BackQuote) && Time.frameCount > _was) { Shut(); return; } if (Down(KeyCode.Return) || Down(KeyCode.KeypadEnter)) { _good = Run(_text, out _said); if (_good) Shut(); else _text = "/"; return; }
            foreach (char c in Ui.Robot || GameRoot.Testing ? RobotText : Input.inputString) if (c == '\b') { if (_text.Length > 0) _text = _text.Substring(0, _text.Length - 1); } else if (!char.IsControl(c) && c != '`' && c != '~' && c != '^' && _text.Length < 40) _text += c; RobotText = "";
        }
        /// <summary>For tests: letters as if typed.</summary>
        public static string RobotText = "";
        private static void Shut() { Open = false; Ui.Typing = false; Input.ResetInputAxes(); }
        public static void Draw(Ui ui)
        {
            if (!Open) return; float w = 760, x = ui.W / 2 - w / 2, y = 150; ui.Round(x, y, w, 108, 14, new Color(.03f, .03f, .03f, .95f)); ui.Outline(x, y, w, 108, 14, Pal.GoldDark); ui.Text(_text + (Time.unscaledTime % 1 < .55f ? "|" : ""), x + 24, y + 16, 30, Pal.Cream, 0, Face.Digits); ui.Text(_said != "" ? _said : Help, x + 24, y + 68, 20, _said != "" ? Pal.Lose : Pal.Dim);
        }
        /// <summary>One order. False: it was not understood, and why.</summary>
        public static bool Run(string line, out string said)
        {
            var p = line.Trim().TrimStart('/').Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries); said = Help; if (p.Length != 2 || p[0].ToLowerInvariant() != "money" && p[0].ToLowerInvariant() != "add") return false;
            if (!decimal.TryParse(p[1].Replace("$", "").Replace(",", ""), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var n) || n == 0) { said = "Only a number, like /money 5000"; return false; }
            n = System.Math.Round(n, 2); if (System.Math.Abs(n) > 100000000m || Session.Balance + n > 999999999m) { said = "That is more than the house has"; return false; }
            Purse.Move(n, "dev", (GameRoot.Mode as GuestMode)?.At != null); Sound.Play("chip_stack", null, .7f); Hud.Toast((n > 0 ? "+" : "-") + Session.Money(System.Math.Abs(n)), n > 0 ? Pal.Win : Pal.Lose, 4); return true;
        }
    }

    /// <summary>What the house lends, more on every floor that is open to the player. The rules of the wallet lend the first $100; the rest is booked in the same way, on both sides.</summary>
    public static class Loan
    {
        private static readonly decimal[] Most = { 100, 100, 500, 2000, 5000, 20000, 50000 };
        public static int Floor { get { int best = 1; for (int f = 2; f <= HouseRules.Built; f++) if (Floors.Earned(f)) best = f; return best; } }
        public static decimal Amount => Most[Floor];
        private static readonly System.Reflection.MethodInfo Debt = typeof(Casino.Core.Economy.Wallet).GetProperty("Debt").GetSetMethod(true);
        public static bool Take(out decimal got)
        {
            got = 0; if (!Session.CanBorrow) return false; decimal want = Amount, before = Session.Debt; if (!Session.Borrow()) return false; got = Session.Debt - before; decimal more = want - got; if (more > 0) { Debt.Invoke(Session.Wallet, new object[] { Session.Debt + more }); Purse.Move(more, "loan", false); got = want; } return true;
        }
    }
}
