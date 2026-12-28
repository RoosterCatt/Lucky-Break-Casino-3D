using System;
using System.Linq;
using Casino.Core.Slots;
using Casino.Manager;
using UnityEngine;

namespace Lbc
{
    /// <summary>The card on a thing, a game or a person: a click from above, E on foot. All numbers come from the rules.</summary>
    public sealed partial class OwnerMode
    {
        private static string Whole(decimal v) => Session.Money(Math.Round(v)); private static Color Sign(decimal v) => v >= 0 ? Pal.Win : Pal.Lose;
        private bool CardHead(Ui ui, float x, float y, float w, string name, string under) { ui.Center(name, x + (w - 60) / 2, y + 36, 32, Pal.Gold, Face.Serif, w - 100); ui.Center(under, x + (w - 60) / 2, y + 66, 18, Pal.Dim, Face.Text, w - 90); if (!ui.Button(x + w - 58, y + 14, 44, 40, "x")) return true; CardClose(); return false; }

        private void ThingCard(Ui ui)
        {
            if (_g.FindGood(_pick) is PlacedGood good) { GoodCard(ui, good); return; } var p = _g.Plot(_pick); if (p == null || p.Stored) { _pick = null; return; } if (!p.Owned) { PlotCard(ui); return; }
            float w = 450, h = p.Kind == GameKind.Slot ? 760 : 728, x = ui.W - w - 20, y = Mathf.Min(112, ui.H - h - 14); ui.Panel(x, y, w, h); var info = Catalog.Game(p.Kind); bool open = _g.Phase == GamePhase.Open; string state = p.Broken ? "Broken" : p.IsRunning ? "Running" : !open ? "Ready for tonight" : string.IsNullOrEmpty(p.ClosedReason) ? "Closed" : p.ClosedReason; if (!CardHead(ui, x, y, w, NameOf(p.Id), state + (p.Level > 1 ? "   level " + p.Level : ""))) return;
            var n = _g.NumbersOf(p); float l = x + 22, r = x + w - 22, yy = y + 88, cw = (w - 44 - 92) / 3; string[] heads = { "Today", "7 days", "In all" }; var cols = new[] { n.Today, n.SevenDays, n.All }; for (int i = 0; i < 3; i++) ui.Text(heads[i], l + 92 + cw * (i + 1), yy, 17, Pal.Dim, 1); yy += 24;
            void Row(string name, Func<GameStats, string> v, Func<GameStats, Color> c = null) { ui.Text(name, l, yy, 19, Pal.Dim); for (int i = 0; i < 3; i++) ui.Text(v(cols[i]), l + 92 + cw * (i + 1), yy, 20, c?.Invoke(cols[i]) ?? Pal.Cream, 1, Face.Bold); yy += 27; }
            Row("Earned", s => Whole(s.Win), s => Sign(s.Win)); Row("Rounds", s => s.Rounds.ToString("#,0")); Row("Bets", s => Whole(s.Handle)); Row("Edge", s => s.Handle > 0 ? (s.Hold * 100).ToString("0.0") + " %" : "-", s => s.Handle > 0 ? Sign(s.Win) : Pal.Dim); Row("How full", s => (s.Full * 100).ToString("0") + " %");
            ui.Text("The odds promise " + (n.PromisedEdge * 100).ToString("0.0") + " %. Few rounds swing a lot.", l, yy, 17, Pal.Dim); yy += 34;
            ui.Text("Players", l, yy, 20, Pal.Dim); ui.Text(p.Seats.Count(s => s != 0) + " of " + p.Seats.Length + (p.QueueLength > 0 ? ", " + p.QueueLength + " waiting" : ""), r, yy, 20, Pal.Cream, 1, Face.Bold); yy += 28; if (info.NeedsDealer) { ui.Text("Dealer", l, yy, 20, Pal.Dim); ui.Text(_g.FindStaff(p.DealerId)?.Name ?? "nobody", r, yy, 20, p.DealerId > 0 ? Pal.Cream : Pal.Lose, 1, Face.Bold); yy += 28; }
            ui.Text("Condition", l, yy + 6, 20, Pal.Dim); ui.Bar(l + 120, yy + 14, 130, 12, (float)p.Condition / 100, p.Condition > 60 ? Pal.Win : p.Condition > 30 ? Pal.Gold : Pal.Lose); if (ui.Button(r - 130, yy, 130, 38, p.RepairMinutes > 0 ? "In work" : "Repair " + Session.Money(_g.RepairPrice(p)), p.RepairMinutes <= 0 && (p.Condition < 98 || p.Broken))) Tell(_g.RepairGame(p.Id)); yy += 52;
            decimal top = _g.HighestLimit(p); decimal[] steps = { 1, 2, 3, 5, 10, 15, 20, 25, 50, 100, 150, 200, 300, 500, 1000, 1500, 2000, 5000 }; decimal Near(decimal v, int d) { int i = Array.FindIndex(steps, s => s >= v); if (i < 0) i = steps.Length - 1; return steps[Mathf.Clamp(i + d, 0, steps.Length - 1)]; }
            void Limit(string name, decimal v, float bx, Action<decimal> set, decimal low, decimal high) { float bw = (w - 56) / 2; ui.Text(name, bx, yy, 17, Pal.Dim); ui.Center(Session.Money(v), bx + bw / 2, yy + 40, 24, Pal.Cream, Face.Digits); if (ui.Button(bx, yy + 22, 46, 36, "-", Near(v, -1) >= low && v > low)) set(Near(v, -1)); if (ui.Button(bx + bw - 46, yy + 22, 46, 36, "+", Near(v, 1) <= high && v < high)) set(Near(v, 1)); }
            Limit("Smallest bet", p.MinBet, l, v => Tell(_g.SetLimits(p.Id, v, p.MaxBet)), 1, p.MaxBet); Limit("Highest bet, up to " + Session.Money(top), p.MaxBet, l + (w - 56) / 2 + 12, v => Tell(_g.SetLimits(p.Id, p.MinBet, v)), p.MinBet, top); yy += 70;
            var rules = Catalog.Rules(p.Kind); if (rules.Count > 1) { float rw = (w - 44 - (rules.Count - 1) * 8) / rules.Count; for (int i = 0; i < rules.Count; i++) if (ui.Button(l + i * (rw + 8), yy, rw, 38, rules[i].Name.Replace("Blackjack pays ", "Pays "), true, Act.None, p.Rule == rules[i].Rule)) Tell(_g.SetHouseRule(p.Id, rules[i].Rule)); yy += 46; }
            if (p.Kind == GameKind.Slot)
            {
                int all = SlotCatalog.All.Count, now = p.Variant % all; if (_swapFor != p.Id) { _swapFor = p.Id; _swap = now; } if (ui.Button(l, yy, 46, 44, "<")) _swap = (_swap + all - 1) % all; if (ui.Button(l + 52, yy, 46, 44, ">")) _swap = (_swap + 1) % all;
                ui.Text(_swap == now ? "Another machine here?" : SlotCatalog.All[_swap].Name, l + 112, yy + 9, 21, _swap == now ? Pal.Dim : Pal.Cream, 0, Face.Bold); if (_swap != now && ui.Button(r - 100, yy, 100, 44, "Change", true, Act.None, true)) { string id = p.Id; Tell(_g.SetMachine(id, _swap)); PlaceSync(); } yy += 52;
            }
            float by = y + h - 122, half = (w - 54) / 2; var up = _g.CanUpgradeGame(p); if (_g.SecondVersion && ui.Button(l, by, half, 50, "Move", p.RepairMinutes <= 0, Act.None, true)) { MoveThing(p.Id); return; } if (_g.SecondVersion && ui.Button(l + half + 10, by, half, 50, "Pack up", p.RepairMinutes <= 0, Act.None, false, "into its crate")) { string id = p.Id; Tell(_g.PickUp(id)); CardClose(); if (_walk && _g.Plot(id)?.Stored == true) Carry(id); return; }
            if (ui.Button(l, by + 58, half, 50, p.Level < Catalog.MaxLevel ? "Improve" : "Best there is", up.Ok, Act.None, false, p.Level < Catalog.MaxLevel ? up.Ok || up.Message.Length > 26 ? "for " + Session.Money(_g.UpgradePrice(p)) : up.Message : null)) Tell(_g.UpgradeGame(p.Id)); SellButton(ui, p.Id, l + half + 10, by + 58, half);
        }
        private string _swapFor; private int _swap; private string _sellSure; private float _sellSureT;
        /// <summary>Asks once more on the button itself.</summary>
        private void SellButton(Ui ui, string id, float x, float y, float w) { bool sure = _sellSure == id && Time.unscaledTime < _sellSureT; if (!ui.Button(x, y, w, 50, sure ? "Really sell it?" : "Sell", true, Act.None, false, "for " + Session.Money(_g.PriceIfSold(id)))) return; if (!sure) { _sellSure = id; _sellSureT = Time.unscaledTime + 3; return; } _sellSure = null; Tell(_g.Sell(id)); CardClose(); PlaceSync(); }

        private void GoodCard(Ui ui, PlacedGood g)
        {
            var i = Goods.Find(g.Good); float w = 420, h = 330, x = ui.W - w - 20, y = 112; ui.Panel(x, y, w, h); if (!CardHead(ui, x, y, w, i.Name, i.Taste + " style")) return; var room = _g.RoomOf(g.Area); float yy = y + 92; yy += ui.Paragraph(i.Text, x + 22, yy, w - 44, 21) + 10; ui.Text(room.Name + ", style " + room.Style, x + 22, yy, 20, Pal.Cream, 0, Face.Bold); yy += 30; ui.Paragraph(room.Hint, x + 22, yy, w - 44, 19, Pal.Dim);
            float by = y + h - 122, half = (w - 54) / 2; if (ui.Button(x + 22, by, half, 50, "Move", true, Act.None, true)) { MoveThing(g.Key); return; } if (ui.Button(x + 32 + half, by, half, 50, "Pack up", true, Act.None, false, "into its crate")) { string id = g.Key; Tell(_g.PickUp(id)); CardClose(); if (_walk) Carry(id); return; } if (ui.Button(x + 22, by + 58, half, 50, "The room", true)) { _paint = g.Area; _pick = null; return; } SellButton(ui, g.Key, x + 32 + half, by + 58, half);
        }

        private void PersonCard(Ui ui)
        {
            var q = _g.FindGuest(_pickGuest); if (q == null) { _pickGuest = 0; return; } float w = 420, h = 520, x = ui.W - w - 20, y = 112; ui.Panel(x, y, w, h); string kind = q.ShownAs switch { Archetype.HighRoller => "High roller", Archetype.PartyGroup => "Party guest", Archetype.CardCounter => "Card counter", _ => q.ShownAs.ToString() }; if (!CardHead(ui, x, y, w, q.Name, kind)) return;
            float yy = y + 92; void Line(string a, string b, Color? c = null) { ui.Text(a, x + 22, yy, 20, Pal.Dim); ui.Text(b, x + w - 22, yy, 20, c ?? Pal.Cream, 1, Face.Bold); yy += 28; } Line("Money left", Whole(q.Purse)); Line(q.Net >= 0 ? "Has won" : "Has lost", Whole(Math.Abs(q.Net)), q.Net >= 0 ? Pal.Win : Pal.Lose); if (q.Debt > 0) Line("Owes you", Session.Money(q.Debt), Pal.Lose); Line("Likes", Catalog.Game(q.Favourite).Name); string at = q.Target == TargetKind.Plot && q.TargetPlotId != null ? NameOf(q.TargetPlotId) : q.Target == TargetKind.Bar ? "the bar" : q.Target == TargetKind.Cage ? "the cashier" : "the door"; Line(q.Arrived ? "Is at" : "Goes to", at);
            void Bar(string n, double v, Color c) { ui.Text(n, x + 22, yy, 20, Pal.Dim); ui.Bar(x + 180, yy + 9, w - 202, 12, (float)v / 100, c); yy += 28; } Bar("Mood", q.Mood, q.Mood > 60 ? Pal.Win : q.Mood > 35 ? Pal.Gold : Pal.Lose); Bar("Thirst", q.Thirst, Pal.Blue); Bar("Energy", q.Energy, Pal.Gold); if (!string.IsNullOrEmpty(q.Thought)) ui.Paragraph("“" + q.Thought + "”", x + 22, yy + 6, w - 44, 21, Pal.Cream, Face.Serif);
            float by = y + h - 66, half = (w - 54) / 2; if (ui.Button(x + 22, by, half, 50, "Ask to leave", true, Act.None, false, "politely")) { Tell(_g.SendAway(q.Id, true)); CardClose(); return; } if (ui.Button(x + 32 + half, by, half, 50, "Never again", true, Act.None, false, "on the black list")) { Tell(_g.PutOnBlackList(q.Id)); CardClose(); }
        }
    }
}
