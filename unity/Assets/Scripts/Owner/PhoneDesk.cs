using System;
using System.Collections.Generic;
using System.Linq;
using Casino.Manager;
using UnityEngine;

namespace Lbc
{
    /// <summary>The lower half of the computer's first page: the last days, the next bills, the best and the weakest games.</summary>
    public sealed partial class OwnerMode
    {
        private readonly List<(string name, decimal win)> _deskGames = new List<(string, decimal)>(); private readonly List<(string name, decimal amount, int due)> _deskBills = new List<(string, decimal, int)>(); private float _deskAt = -9; private ManagerGame _deskOf;
        private void DeskNumbers()
        {
            if (_deskOf == _g && Time.unscaledTime - _deskAt < 1) return; _deskOf = _g; _deskAt = Time.unscaledTime; _deskGames.Clear(); _deskBills.Clear();
            foreach (var p in _g.Plots) if (p.Owned) _deskGames.Add((Catalog.Game(p.Kind).Name + " " + p.Id.Substring(p.Id.LastIndexOf('-') + 1), _g.NumbersOf(p).SevenDays.Win)); _deskGames.Sort((a, b) => b.win.CompareTo(a.win));
            foreach (var b in _g.Bills) _deskBills.Add((b.Name, b.Amount, b.DueDay - _g.Day)); _deskBills.Sort((a, b) => a.due.CompareTo(b.due));
        }
        private void DeskCards(Ui ui, float x, float y, float w, float h)
        {
            if (h < 150 || !_g.SecondVersion) return; DeskNumbers(); h = Mathf.Min(h, 380); float cw = (w - 32) / 3; int lines = Mathf.Max(2, (int)((h - 60) / 30));
            void Card(int i, string title, App to) { float l = x + i * (cw + 16); ui.Round(l, y, cw, h, 14, new Color(1, .93f, .8f, .06f)); ui.Text(title, l + 16, y + 12, 22, Pal.Gold, 0, Face.Bold); if (ui.Button(l + cw - 84, y + 8, 72, 32, "Open", true)) Launch(to); }
            Card(0, "Last days", App.Money); Card(1, "Bills", App.Bills); Card(2, "Your games, 7 days", App.Games);
            // the last days: one bar for each, up for a gain and down for a loss
            int n = Mathf.Min(7, _g.Reports.Count); if (n == 0) ui.Text("Your first day is still to come.", x + 16, y + 56, 18, Pal.Dim);
            else
            {
                float most = 1; for (int i = 0; i < n; i++) most = Mathf.Max(most, Mathf.Abs((float)_g.Reports[_g.Reports.Count - n + i].Profit)); float bw = (cw - 32) / 7, mid = y + 56 + (h - 96) / 2, half = (h - 96) / 2 - 20;
                for (int i = 0; i < n; i++)
                {
                    var r = _g.Reports[_g.Reports.Count - n + i]; float k = (float)r.Profit / most, len = Mathf.Max(3, Mathf.Abs(k) * half), l = x + 16 + i * bw; bool up = r.Profit >= 0; ui.Round(l + 4, up ? mid - len : mid, bw - 8, len, 4, up ? Pal.Win : Pal.Lose);
                    ui.Center(Short(r.Profit), l + bw / 2, up ? mid - len - 11 : mid + len + 11, 15, Pal.Cream, Face.Text, bw); ui.Center(r.Weekday.Length > 3 ? r.Weekday.Substring(0, 3) : r.Weekday, l + bw / 2, y + h - 18, 16, Pal.Dim, Face.Text, bw);
                }
                ui.Rect(x + 16, mid, cw - 32, 1, Pal.GoldDark);
            }
            float bx = x + cw + 16; if (_deskBills.Count == 0) ui.Text("Nothing to pay.", bx + 16, y + 56, 18, Pal.Dim); for (int i = 0; i < _deskBills.Count && i < lines; i++) { var b = _deskBills[i]; float yy = y + 54 + i * 30; ui.Text(b.name, bx + 16, yy, 18); ui.Text(b.due < 0 ? "late" : b.due == 0 ? "today" : b.due == 1 ? "tomorrow" : "in " + b.due + " days", bx + cw * .62f, yy, 17, b.due <= 0 ? Pal.Lose : Pal.Dim, .5f); ui.Text(Session.Money(b.amount), bx + cw - 16, yy, 18, null, 1, Face.Bold); }
            float gx = x + 2 * (cw + 16); int all = _deskGames.Count; if (all == 0) ui.Text("You own no game yet.", gx + 16, y + 56, 18, Pal.Dim); int top = all <= lines ? all : (lines + 1) / 2;
            for (int i = 0; i < all && i < lines; i++) { var g = _deskGames[i < top ? i : all - lines + i]; float yy = y + 54 + i * 30 + (i >= top ? 6 : 0); if (i == top && top > 0) ui.Rect(gx + 16, yy - 4, cw - 32, 1, Pal.GoldDark); ui.Text(g.name, gx + 16, yy, 18); ui.Text((g.win > 0 ? "+" : "") + Session.Money(Math.Round(g.win)), gx + cw - 16, yy, 18, g.win < 0 ? Pal.Lose : Pal.Win, 1, Face.Bold); }
        }
        private static string Short(decimal v) { decimal a = Math.Abs(v); string s = a >= 1000 ? (a / 1000).ToString(a >= 10000 ? "0" : "0.0", System.Globalization.CultureInfo.InvariantCulture) + "k" : a.ToString("0", System.Globalization.CultureInfo.InvariantCulture); return (v < 0 ? "-" : "+") + s; }
    }
}
