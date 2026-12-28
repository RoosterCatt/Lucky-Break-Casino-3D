using System;
using System.Collections.Generic;
using System.Linq;
using Casino.Manager;
using UnityEngine;

namespace Lbc
{
    public enum App { None, Shop, Bills, Staff, Marketing, Money, Guests, Debts, Goals, Messages, Games, Family, Words }

    public sealed partial class OwnerMode
    {
        /// <summary>The apps. One drawing for the phone, the computer in the office and the panel of the view from above: a page is a rectangle, rows fill it column by column.</summary>
        private sealed class Apps
        {
            private readonly OwnerMode O; private ManagerGame G => O._g; private string Who => O.Who; private Ui U;
            public Apps(OwnerMode o) { O = o; }
            public static readonly (App app, string name, string color)[] All = { (App.Messages, "Messages", "#2E8B57"), (App.Shop, "Shop", "#B8722C"), (App.Bills, "Bills", "#A33A3A"), (App.Staff, "Staff", "#2F6DB0"), (App.Marketing, "Marketing", "#A0478F"), (App.Money, "Money", "#3F7F3F"), (App.Guests, "Guests", "#5A5FC0"), (App.Debts, "Debts", "#7A4A2A"), (App.Goals, "Goals", "#B0902A"), (App.Games, "My games", "#1E7F86"), (App.Family, "Family", "#3A3036"), (App.Words, "Words", "#5C6470") };
            public static string NameOf(App a) { foreach (var x in All) if (x.app == a) return x.name; return ""; }
            public static PhoneApp? Lib(App a) => a >= App.Shop && a <= App.Messages ? (PhoneApp)(a - App.Shop) : (PhoneApp?)null;

            // ---- the page
            private float _x0, _w, _top, _bot, _ry, X, Y; private int _col, _cols; public int PageNo; private readonly int[] _sub = new int[13]; private App _app; private float R => X + _w - 14;
            /// <summary>Room for the next row; false when it is on another page.</summary>
            private bool Next(float h, bool box = true) { if (_ry + h > _bot && _ry > _top) { _ry = _top; _col++; } X = _x0 + _col % _cols * (_w + 18); Y = _ry; _ry += h + 8; bool on = _col / _cols == PageNo; if (on && box) U.Round(X, Y, _w, h, 12, Row); return on; }
            private void T(string s, float dx, float dy, float size, Color? c = null, bool bold = false) => U.Text(s, X + dx, Y + dy, size, c ?? Pal.Cream, 0, bold ? Face.Bold : Face.Text);
            private void TR(string s, float dy, float size, Color? c = null, float dx = 0) => U.Text(s, R - dx, Y + dy, size, c ?? Pal.Cream, 1, Face.Bold);
            private bool B(float dx, float dy, float w, float h, string label, bool on = true, bool main = false, string sub = null, bool chosen = false) => U.Button(X + dx, Y + dy, w, h, label, on, Act.None, main || chosen, sub);
            private bool BR(float dy, float w, float h, string label, bool on = true, bool main = true, string sub = null) => U.Button(R - w, Y + dy, w, h, label, on, Act.None, main, sub);
            private float P(string s, float dx, float dy, float w, float size, Color? c = null) => Flow(U, s, X + dx, Y + dy, w, size, c ?? Pal.Dim);
            private static float Hi(string s, float w, float size) => string.IsNullOrEmpty(s) ? 0 : Height(s, w, size);
            private void Head(string s, string right = null, Color? c = null) { if (Next(32, false)) { T(s, 4, 0, 24, Pal.Gold, true); if (right != null) TR(right, 4, 21, c); } }
            private void Note(string s, Color? c = null) { if (string.IsNullOrEmpty(s)) return; float h = Hi(s, _w - 12, 19); if (Next(h, false)) P(s, 4, 0, _w - 12, 19, c); }
            private void Pair(string a, string b, Color? c = null) { if (Next(26, false)) { T(a, 4, 0, 21, Pal.Dim); TR(b, 0, 21, c); } }
            private static string M(decimal v) => Session.Money(Math.Round(v, MidpointRounding.AwayFromZero)); private static string Plus(decimal v) => (v > 0 ? "+" : "") + M(v); private static Color Sign(decimal v) => v >= 0 ? Pal.Win : Pal.Lose;
            private void Do(CommandResult r) => O.Tell(r);
            private int Subs(params string[] names) { ref int s = ref _sub[(int)_app]; if (s >= names.Length) s = 0; float gap = 6, w = (_full - gap * (names.Length - 1)) / names.Length; for (int i = 0; i < names.Length; i++) if (U.Button(_x0 + i * (w + gap), _top, w, 42, names[i], true, Act.None, s == i)) { s = i; PageNo = 0; } for (int i = 0; i < names.Length; i++) O.Glow(U, Spot.Sub, i, _x0 + i * (w + gap), _top, w, 42); _top += 54; _ry = _top; return s; }
            private float _full; public int SubOf(App a) => a > App.None ? _sub[(int)a] : 0; public string Room { get { int i = 0; string id = ""; foreach (var r in G.Rooms) { if (i++ == _room || id == "") id = r.Area; } return id; } } public void ShowRoom(string area) { int i = 0; foreach (var r in G.Rooms) { if (r.Area == area) { _room = i; return; } i++; } } public void Sub(App a, int s) { _sub[(int)a] = s; PageNo = 0; }
            private void NeedsSecond(string what) { Note(what + " come with the new rules. Your old house plays by the old ones."); if (G.Phase != GamePhase.Open) { if (Next(60, false) && B(0, 4, _w, 52, "Look at the new rules", true, true)) O._offer = true; } else Note("After closing you can switch.", Pal.Cream); }

            public void Draw(Ui ui, App a, float x, float y, float w, float bottom)
            {
                U = ui; if (_app != a) { _app = a; PageNo = 0; } _full = w; _cols = w > 940 ? 2 : 1; _x0 = x; _w = (w - 18 * (_cols - 1)) / _cols; _top = _ry = y; _bot = bottom - 50; _col = 0;
                switch (a) { case App.Shop: Shop(); break; case App.Bills: Bills(); break; case App.Staff: Staff(); break; case App.Marketing: Market(); break; case App.Money: Money(); break; case App.Guests: Guests(); break; case App.Debts: Debts(); break; case App.Goals: Goals(); break; case App.Messages: Messages(); break; case App.Games: Games(); break; case App.Words: Words(); break; }
                int pages = _col / _cols + 1; if (PageNo >= pages) PageNo = pages - 1; if (pages > 1) { float cx = x + w / 2; if (ui.Button(cx - 130, bottom - 42, 70, 40, "<", PageNo > 0)) PageNo--; ui.Center(PageNo + 1 + " / " + pages, cx, bottom - 22, 21); if (ui.Button(cx + 60, bottom - 42, 70, 40, ">", PageNo < pages - 1)) PageNo++; if (O.ElsewhereOnThePages) O.Lit(ui, PageNo < pages - 1 ? cx + 60 : cx - 130, bottom - 42, 70, 40); }
            }

            // ---- shop
            private int _machine, _kind, _room; private static readonly GameKind[] Kinds = (GameKind[])Enum.GetValues(typeof(GameKind)); private static readonly string[] Groups = { "All", "Seats", "Green", "Walls", "Signs", "More" };
            private static bool In(GoodKind k, int g) => g == 0 || g == 1 && (k == GoodKind.Furniture || k == GoodKind.Bench) || g == 2 && k == GoodKind.Plant || g == 3 && (k == GoodKind.Picture || k == GoodKind.Screen) || g == 4 && (k == GoodKind.Sign || k == GoodKind.Lamp) || g == 5 && (k == GoodKind.Statue || k == GoodKind.Bin);
            private void Shop()
            {
                bool place = G.SecondVersion && O.Placing; int s = place ? Subs("Games", "Things", "Rooms", "House", "Coming") : Subs("Games", "House"); if (!place && s == 1) s = 3;
                if (s == 0) foreach (var k in Kinds)
                {
                    var i = Catalog.Game(k); if (!Next(100)) continue; var can = G.SecondVersion ? G.CanBuyGame(k) : new CommandResult(G.Finance.Cash >= i.Price && G.Reputation >= i.UnlockStars, G.Reputation < i.UnlockStars ? "Needs " + i.UnlockStars.ToString("0.0") + " stars." : "You need more money.");
                    T(i.Name, 14, 8, 23, can.Ok ? Pal.Cream : Pal.Dim, true); string v = k == GameKind.Slot ? Casino.Core.Slots.SlotCatalog.All[_machine].Name : i.Seats + (i.Seats == 1 ? " seat" : " seats") + (i.NeedsDealer ? ", needs a dealer" : "") + ", " + M(i.UpkeepPerDay) + " a day"; if (k == GameKind.Slot) { int n = Casino.Core.Slots.SlotCatalog.All.Count; if (B(14, 40, 38, 32, "<")) _machine = (_machine + n - 1) % n; if (B(58, 40, 38, 32, ">")) _machine = (_machine + 1) % n; T(v, 106, 44, 19, Pal.Dim); } else T(v, 14, 40, 19, Pal.Dim);
                    if (!can.Ok) T(can.Message, 14, 72, 18, Pal.Lose); else if (G.SecondVersion && G.StarNote(k) is string note && note != "") T(note, 14, 72, 18, Pal.Gold); if (BR(18, 124, 52, M(i.Price), can.Ok)) O.Buy(k, k == GameKind.Slot ? _machine : 0); O.Glow(U, Spot.Game, (int)k, R - 124, Y + 18, 124, 52);
                }
                else if (s == 1) { if (Next(38, false)) { float bw = (_w - 5 * 6) / 6; for (int i = 0; i < 6; i++) if (B(i * (bw + 6), 0, bw, 36, Groups[i], true, false, null, _kind == i)) { _kind = i; PageNo = 0; } } foreach (var g in Casino.Manager.Goods.All) if (!g.IsSurface && In(g.Kind, _kind) && Next(84)) { var can = G.CanOrderGood(g.Id); T(g.Name, 14, 8, 22, can.Ok ? Pal.Cream : Pal.Dim, true); T(can.Ok ? g.Text : can.Message, 14, 40, 18, can.Ok ? Pal.Dim : Pal.Lose); if (BR(14, 112, 50, M(g.Price), can.Ok)) O.Buy(g); O.Glow(U, g.Id, R - 112, Y + 14, 112, 50); } }
                else if (s == 2) { var rooms = G.Rooms.ToList(); if (rooms.Count == 0) return; var r = rooms[_room %= rooms.Count]; if (Next(46, false)) { if (B(0, 0, 52, 42, "<")) _room = (_room + rooms.Count - 1) % rooms.Count; if (B(_w - 52, 0, 52, 42, ">")) _room++; U.Center(r.Name + ", style " + r.Style, X + _w / 2, Y + 21, 23, Pal.Gold, Face.Bold, _w - 120); } Note(r.Hint); foreach (var g in Casino.Manager.Goods.All) if (g.IsSurface && Next(74)) { var can = G.CanPaint(r.Area, g.Id); T(g.Name, 14, 8, 21, can.Ok ? Pal.Cream : Pal.Dim, true); T(can.Ok ? g.Kind + ", " + g.Taste : can.Message, 14, 38, 18, can.Ok ? Pal.Dim : Pal.Lose); if (BR(11, 118, 48, M(G.PaintPrice(r.Area, g.Id)), can.Ok)) Do(G.Paint(r.Area, g.Id, Wall.All, Who)); O.Glow(U, g.Id, R - 118, Y + 11, 118, 48); } }
                else if (s == 3) foreach (var u in Catalog.Upgrades) { if (!Next(112)) continue; int l = G.UpgradeLevel(u.Kind); var can = l >= Catalog.MaxUpgradeLevel ? new CommandResult(false, "") : G.SecondVersion ? G.CanBuyUpgrade(u.Kind) : new CommandResult(G.Finance.Cash >= G.NextUpgradePrice(u.Kind), "You need more money."); T(u.Name, 14, 8, 23, null, true); for (int i = 0; i < Catalog.MaxUpgradeLevel; i++) U.Circle(X + 24 + i * 22, Y + 50, 7, i < l ? Pal.Gold : Off); P(!can.Ok && can.Message != "" ? can.Message : u.Text, 14, 64, _w - 150, 17, can.Ok || can.Message == "" ? Pal.Dim : Pal.Lose); if (BR(22, 116, 52, l < Catalog.MaxUpgradeLevel ? M(G.NextUpgradePrice(u.Kind)) : "Done", can.Ok)) Do(G.BuyUpgrade(u.Kind, Who)); }
                else { int n = 0; for (int i = 0; i < G.Plots.Count; i++) if (G.Plots[i] is { Owned: true, Stored: true } p) { n++; Crate(p.Id, Catalog.Game(p.Kind).Name, G.HasArrived(p)); } for (int i = 0; i < G.OwnGoods.Count; i++) if (G.OwnGoods[i] is { Stored: true } g) { n++; Crate(g.Key, Casino.Manager.Goods.Find(g.Good)?.Name ?? g.Good, G.HasArrived(g)); } if (n == 0) Note("Nothing is on its way."); }
                if (s == 0 && G.SecondVersion && G.Level < Levels.Highest) { var next = Levels.All[G.Level]; string t = "Level " + next.Level + " opens: " + string.Join(", ", next.Opens) + "."; Note(t, Pal.Gold); }
            }
            private void Crate(string id, string name, bool here) { if (!Next(64)) return; T(name, 14, 6, 21, null, true); T(here ? "At the back door" : "On its way", 14, 35, 18, here ? Pal.Win : Pal.Dim); if (BR(10, 136, 44, "Sell " + M(G.PriceIfSold(id)), true, false)) Do(G.Sell(id, Who)); }

            // ---- bills
            private void Bills()
            {
                if (!G.SecondVersion) { NeedsSecond("Bills with dates"); LoanRows(); return; }
                if (G.BillTrouble != "" ) { float h = Hi(G.BillTrouble, _w - 28, 21) + 16; if (Next(h, false)) { U.Round(X, Y, _w, h, 12, new Color(.5f, .1f, .06f, .7f)); P(G.BillTrouble, 14, 7, _w - 28, 21, Pal.Cream); } }
                Head("To pay", M(G.BillsTotal)); if (G.Bills.Count == 0) Note("Nothing is open. New bills come at closing.");
                foreach (var b in G.Bills) if (Next(72)) { int late = G.DaysLate(b), left = b.DueDay - G.Day; T(b.Name, 14, 8, 22, null, true); T(late > 0 ? late + (late == 1 ? " day late" : " days late") + (b.Fee > 0 ? ", fee " + M(b.Fee) : "") : left == 0 ? "due today" : left == 1 ? "due tomorrow" : "due in " + left + " days", 14, 39, 19, late > 0 ? Pal.Lose : left <= 1 ? Pal.Gold : Pal.Dim); if (BR(11, 150, 50, "Pay " + M(b.Amount), G.Finance.Cash >= b.Amount, late > 0 || left <= 1)) { Do(G.PayBill(b.Id, Who)); break; } O.Glow(U, Spot.Bill, b.Id, R - 150, Y + 11, 150, 50); }
                if (Next(56, false)) { float bw = (_w - 8) / 2; if (B(0, 0, bw, 50, "Pay all", G.Bills.Count > 0 && G.Finance.Cash > 0, true)) Do(G.PayAllBills(Who)); if (B(bw + 8, 0, bw, 50, G.AutoPay ? "Pays by itself" : "You pay", true, false, G.AutoPay ? "on the last day" : "tap to change")) Do(G.SetAutoPay(!G.AutoPay, Who)); }
                Head("Insurance", G.WinCover ? "Insured" : "Off", G.WinCover ? Pal.Win : Pal.Dim); Note("For very big wins. The guest gets everything, the company pays you what is above " + M(ManagerGame.WinCoverFrom) + ". Bets up to " + M(ManagerGame.WinCoverBet) + "."); if (G.WinCoverCost > 0) Pair("Cost so far / paid to you", M(G.WinCoverCost) + " / " + M(G.WinCoverPaid));
                if (Next(56, false)) if (B(0, 0, _w, 50, G.WinCover ? "Cancel the insurance" : "Insure, " + M(G.WinCoverPrice) + " today", G.WinCover || G.WinCoverToday || G.Finance.Cash >= G.WinCoverPrice, !G.WinCover, "the price follows the bets")) Do(G.SetWinCover(!G.WinCover, Who)); LoanRows();
            }
            private void LoanRows()
            {
                var f = G.Finance; Head("Bank loan", M(f.Loan) + " of " + M(f.LoanLimit)); Note("Interest " + (f.LoanRate * 100).ToString("0.0") + " % a day"); if (!Next(108, false)) return; float bw = (_w - 16) / 3; decimal[] a = { 1000, 5000, 10000 };
                for (int i = 0; i < 3; i++) { decimal x = a[i]; if (B(i * (bw + 8), 0, bw, 46, "Take " + x.ToString("#,0"), f.Loan + x <= f.LoanLimit)) Do(G.Borrow(x, Who)); if (i == 1) O.Glow(U, Spot.Loan, 0, X + bw + 8, Y, bw, 46); decimal back = Math.Min(x, f.Loan); if (B(i * (bw + 8), 54, bw, 46, "Pay " + x.ToString("#,0"), f.Loan > 0 && f.Cash >= back)) Do(G.Repay(back, Who)); }
            }

            // ---- staff
            private void Staff()
            {
                bool hire = Subs("Your team (" + G.Staff.Count + ")", "Hire") == 1; var list = hire ? G.Candidates : G.Staff; decimal wages = 0; foreach (var m in G.Staff) wages += m.Wage; Pair("Wages", M(wages) + " a day"); if (list.Count == 0) Note(hire ? "Nobody left today. New people come tomorrow." : "Nobody works here yet."); int tables = 0, dealers = 0; foreach (var p in G.Plots) if (p.Owned && !p.Stored && Catalog.Game(p.Kind).NeedsDealer) tables++; foreach (var m in G.Staff) if (m.Role == StaffRole.Dealer) dealers++; if (dealers < tables) Note(tables + (tables == 1 ? " table, " : " tables, ") + dealers + (dealers == 1 ? " dealer." : " dealers.") + " Hire more.", Pal.Lose);
                foreach (var m in list.OrderBy(m => m.Role).ToList())
                {
                    var i = Catalog.StaffFor(m.Role); if (!Next(hire ? 110 : 130)) continue; T(m.Name, 14, 8, 23, null, true); T(i.Name + ", " + M(m.Wage) + " a day", 14, 38, 19, Pal.Dim); for (int k = 0; k < 5; k++) U.Circle(X + 22 + k * 18, Y + 76, 5, k < m.Skill ? Pal.Gold : Off);
                    if (hire) { int row = 0; foreach (string part in Broken(i.Text, _w - 134, 16, Face.Text)) T(part, 116, 65 + 20 * row++, 16, Pal.Dim); if (BR(12, 104, 46, "Hire")) Do(G.Hire(m.Id, Who)); O.Glow(U, Spot.Hire, m.Id, R - 104, Y + 12, 104, 46); continue; }
                    U.Text("Mood", R - 190, Y + 12, 17, Pal.Dim); U.Bar(R - 110, Y + 20, 110, 9, (float)m.Mood / 100, m.Mood > 50 ? Pal.Win : Pal.Lose); U.Text("Energy", R - 190, Y + 38, 17, Pal.Dim); U.Bar(R - 110, Y + 46, 110, 9, (float)m.Energy / 100, Pal.Gold); string at = m.PlotId != null ? m.PlotId.Replace("-", " ") : m.State == StaffState.Break ? "on a break" : m.State == StaffState.OffDuty ? "at home" : ""; TR(at, 66, 17, Pal.Dim);
                    float bw = (_w - 28 - 18) / 4; if (m.Role == StaffRole.Dealer) { if (B(14, 90, bw, 34, "Where?")) Where(m); } if (B(14 + (bw + 6), 90, bw, 34, m.Skill < 5 ? "Train " + M(G.TrainingPrice(m)) : "Trained", m.Skill < 5)) Do(G.Train(m.Id, Who)); if (B(14 + (bw + 6) * 2, 90, bw, 34, "Raise")) Do(G.Raise(m.Id, Who)); if (O.Sure(U, "fire" + m.Id, X + 14 + (bw + 6) * 3, Y + 90, bw, 34, "Fire", true)) Do(G.Fire(m.Id, Who));
                }
            }
            /// <summary>Puts a dealer on the next table in the row, after the last one he is free again.</summary>
            private void Where(StaffMember m) { var t = G.Plots.Where(p => p.Owned && !p.Stored && Catalog.Game(p.Kind).NeedsDealer).Select(p => p.Id).ToList(); int at = t.IndexOf(m.PlotId) + 1; Do(G.AssignDealer(m.Id, at < t.Count ? t[at] : null, Who)); }

            // ---- marketing
            private int _units = 1, _size = 2;
            private void Market()
            {
                if (!G.SecondVersion) { foreach (var c in Catalog.Campaigns) { if (!Next(104)) continue; var run = G.Campaigns.FirstOrDefault(r => r.Kind == c.Kind); T(c.Name, 14, 8, 23, null, true); P(c.Text, 14, 40, _w - 180, 18); bool ok = run == null && G.Reputation >= c.NeedsStars && G.Finance.Cash >= c.Price; if (BR(22, 140, 54, run != null ? "Running" : M(c.Price), ok, true, run != null ? run.DaysLeft + (run.DaysLeft == 1 ? " day left" : " days left") : G.Reputation < c.NeedsStars ? "needs " + c.NeedsStars.ToString("0.0") + " stars" : null)) Do(G.StartCampaign(c.Kind)); } return; }
                int s = Subs("New", "Running", "Results", "Club card");
                if (s == 0)
                {
                    if (Next(62, false)) { T("How long", 4, 0, 17, Pal.Dim); for (int i = 1; i < 5; i++) if (B((i - 1) * 50, 24, 46, 38, i.ToString(), true, false, null, _units == i)) _units = i; float dx = _w - 182; T("Vouchers", dx + 4, 0, 17, Pal.Dim); for (int i = 1; i < 4; i++) if (B(dx + (i - 1) * 62, 24, 58, 38, i == 1 ? "few" : i == 2 ? "some" : "many", true, false, null, _size == i)) _size = i; }
                    foreach (var c in Casino.Manager.Marketing.All) { int n = Mathf.Min(_units, c.MostUnits); float h = 124; if (!Next(h)) continue; var o = G.Offer(c.Kind, n, _size); T(c.Name, 14, 8, 22, o.Ok ? Pal.Cream : Pal.Dim, true); P(c.Text, 14, 38, _w - 164, 17); T(o.Ok ? o.When : o.Why, 14, 96, 17, o.Ok ? Pal.Gold : Pal.Lose); if (BR(12, 130, 50, M(o.Price), o.Ok, true, n + " x " + c.Unit)) Do(G.StartCampaign(c.Kind, n, _size, Who)); if (o.Ok) TR("about +" + o.MoreGuests + " guests", 68, 16, Pal.Win); }
                }
                else if (s == 1) { if (G.Campaigns.Count == 0) Note("Nothing is running."); foreach (var r in G.Campaigns) if (Next(92)) { T(Casino.Manager.Marketing.Of(r.Kind).Name, 14, 8, 22, null, true); T(r.StartsDay > G.Day ? "starts on day " + r.StartsDay : "until day " + r.EndsDay, 14, 38, 18, Pal.Dim); T("Paid " + M(r.Paid) + ", " + r.VouchersUsed + " vouchers " + M(r.VoucherCost), 14, 62, 18, Pal.Dim); TR(r.Guests + " guests", 10, 20); TR("left " + Plus(r.Left), 36, 20, Sign(r.Left)); } }
                else if (s == 2) { if (G.PastCampaigns.Count == 0) Note("Results show here when a campaign is over."); for (int i = G.PastCampaigns.Count - 1; i >= 0; i--) { var r = G.PastCampaigns[i]; if (Next(92)) { T(Casino.Manager.Marketing.Of(r.Kind).Name, 14, 8, 22, null, true); T(r.Guests + " guests left " + M(r.Left), 14, 38, 18, Pal.Dim); T("Price " + M(r.Paid) + ", " + r.VouchersUsed + " vouchers " + M(r.VoucherCost), 14, 62, 18, Pal.Dim); TR(Plus(r.Result), 12, 24, Sign(r.Result)); } } }
                else { Note("Regulars collect points for every dollar they bet and pay with them later. More points: they come more often, and cost more."); Pair("Regulars with a card", (G.ClubMembers * 100).ToString("0") + " %"); bool open = G.Level >= Levels.ClubCard; if (!open) Note("Opens at level " + Levels.ClubCard + ".", Pal.Lose); if (Next(54, false)) { float bw = (_w - 5 * 6) / 6; for (int i = 0; i < 6; i++) if (B(i * (bw + 6), 0, bw, 48, i == 0 ? "Off" : i.ToString(), open, false, null, G.ClubPoints == i)) Do(G.SetClubCard(i, Who)); } }
            }

            // ---- money
            private void Money()
            {
                int s = Subs("Today", "7 days", "By game", "Days"); var f = G.Finance;
                if (s < 2) { if (s == 0) { Pair("In the safe", M(f.Cash), f.Cash < 0 ? Pal.Lose : Pal.Cream); if (G.SecondVersion) { decimal need = G.NeededTonight, soon = G.DueWithin(3); Pair("Needed tonight", M(Math.Max(0, need)), need > f.Cash ? Pal.Lose : null); Pair("Bills in three days", M(soon), soon > f.Cash ? Pal.Lose : null); } if (G.ShortOfMoney) Note("Money is short. See Bills for a loan.", Pal.Lose); } var book = s == 0 ? f.Today : G.MoneyOfDays(7); Head("The house"); foreach (var l in book.HouseLines) Pair(l.Name, Plus(l.Amount), Sign(l.Amount)); Pair("Profit", Plus(book.Profit), Sign(book.Profit)); var other = book.OtherLines; if (other.Count > 0) { Head("Buying, loans, bills"); foreach (var l in other) Pair(l.Name, Plus(l.Amount), Sign(l.Amount)); } }
                else if (s == 2) { foreach (var p in G.Plots.Where(p => p.Owned).OrderByDescending(p => p.Total.Win)) if (Next(84)) { var n = G.NumbersOf(p); T(O.TitleOf(p), 14, 6, 21, null, true); TR(Plus(n.Today.Win) + " today", 6, 20, Sign(n.Today.Win)); T("7 days " + Plus(n.SevenDays.Win) + ", in all " + Plus(n.All.Win), 14, 34, 18, Pal.Dim); T("Odds promised " + M(n.All.Promised) + ", " + (n.PromisedEdge * 100).ToString("0.0") + " %", 14, 58, 18, Pal.Dim); } }
                else { if (G.Reports.Count == 0) Note("The first day is not over yet."); for (int i = G.Reports.Count - 1; i >= 0; i--) { var r = G.Reports[i]; if (Next(58)) { T("Day " + r.Day, 14, 4, 20, null, true); T(r.Visitors + " guests, bets " + M(r.Handle), 14, 30, 17, Pal.Dim); TR(Plus(r.Profit), 14, 23, Sign(r.Profit)); } } }
            }

            // ---- guests and debts
            private static string KindOf(Guest q) => q.ShownAs switch { Archetype.HighRoller => "High roller", Archetype.PartyGroup => "Party guest", Archetype.CardCounter => "Card counter", _ => q.ShownAs.ToString() };
            private void Guests()
            {
                int s = Subs("Here (" + G.Guests.Count + ")", "Say", "Black list"); if (s == 0)
                { if (G.Guests.Count == 0) Note("Nobody is here. Guests come when the doors are open."); foreach (var q in G.Guests.OrderBy(q => q.Mood).ToList()) { if (!Next(104)) continue; T(q.Name, 14, 6, 21, null, true); T(KindOf(q) + (q.Debt > 0 ? ", owes " + M(q.Debt) : q.Voucher != VoucherKind.None ? ", with a voucher" : ""), 14, 33, 18, q.Debt > 0 ? Pal.Lose : Pal.Dim); TR(Plus(q.Net), 6, 21, Sign(q.Net)); U.Bar(R - 120, Y + 42, 120, 9, (float)q.Mood / 100, q.Mood > 60 ? Pal.Win : q.Mood > 35 ? Pal.Gold : Pal.Lose); if (!string.IsNullOrEmpty(q.Thought)) T("“" + (q.Thought.Length > 40 ? q.Thought.Substring(0, 38) + "…" : q.Thought) + "”", 14, 56, 16, Pal.Cream); if (O.Sure(U, "away" + q.Id, R - 230, Y + 70, 110, 30, "Send away", G.PendingDecision == null)) { Do(G.SendAway(q.Id, true, "I was going anyway.", Who)); break; } if (O.Sure(U, "black" + q.Id, R - 112, Y + 70, 112, 30, "Black list", G.SecondVersion)) { Do(G.PutOnBlackList(q.Id, Who)); break; } } }
                else if (s == 1) { var r = G.LastReport; if (r == null) { Note("The first evening is not over yet."); return; } Head("Praise"); foreach (string t in r.Praise) Note("+ " + t, Pal.Win); Head("Complaints"); foreach (string t in r.Complaints) Note("- " + t, Pal.Lose); }
                else { if (G.BlackList.Count == 0) Note("Nobody is on the list."); foreach (var b in G.BlackList) if (Next(62)) { T(b.Name, 14, 6, 21, null, true); T("since day " + b.Day + (b.Owes > 0 ? ", owes " + M(b.Owes) : ""), 14, 33, 18, Pal.Dim); if (BR(9, 116, 44, "Let in", true, false)) { Do(G.TakeOffBlackList(b.Id, Who)); break; } } }
            }
            public int Debtor;
            private void Debts()
            {
                var f = G.Finance; if (!G.SecondVersion) { NeedsSecond("Files of people who owe you"); Credit(); return; }
                if (Debtor != 0 && G.FindDebt(Debtor) is DebtRow d)
                {
                    if (Next(44, false)) { if (B(0, 0, 90, 40, "< All")) Debtor = 0; U.Text(d.Name, X + 104, Y + 6, 25, Pal.Gold, 0, Face.Bold); } Pair("Owes you", M(d.Amount), Pal.Lose); Pair("Since", d.Days + (d.Days == 1 ? " day" : " days")); Pair("Now", d.File.WithFamily ? "with the family" : d.InTheHouse ? "in your house" : "somewhere in town", d.InTheHouse ? Pal.Gold : null); if (d.File.PaidBack > 0) Pair("Paid back so far", M(d.File.PaidBack)); if (d.File.PlanPart > 0) Pair("Plan", M(d.File.PlanPart) + " each visit"); if (d.File.Last != "") Note("Last: " + d.File.Last, Pal.Cream);
                    if (d.File.Heard != "") Note("People say: " + d.File.Heard, Pal.Gold); else if (Next(54, false) && B(0, 0, _w, 48, "Ask around, " + M(G.AskAroundPrice), f.Cash >= G.AskAroundPrice)) Do(G.AskAround(Debtor, Who));
                    foreach (var c in G.DebtChoices(Debtor)) { string t = c.Ok ? c.Hint : c.Why; float h = 54 + Hi(t, _w - 28, 17); if (!Next(h)) continue; if (B(10, 6, _w - 20, 40, c.Text, c.Ok)) { Do(G.DealWithDebtor(Debtor, c.Action, Who)); break; } P(t, 14, 50, _w - 28, 17, c.Ok ? Pal.Dim : Pal.Lose); } return;
                }
                Debtor = 0; var all = G.Debts; Head("They owe you", M(all.Sum(x => x.Amount))); if (all.Count == 0) Note("Nobody owes you money."); foreach (var x in all.OrderByDescending(x => x.InTheHouse).ThenByDescending(x => x.Amount)) if (Next(66)) { T(x.Name, 14, 7, 21, null, true); T(x.File.WithFamily ? "with the family" : x.InTheHouse ? "is here now" : x.Days + " days", 14, 36, 18, x.InTheHouse ? Pal.Gold : Pal.Dim); TR(M(x.Amount), 18, 22, Pal.Lose, 100); if (BR(10, 86, 46, "Talk", true, x.InTheHouse)) { Debtor = x.File.Id; PageNo = 0; break; } } Credit();
            }
            private void Credit()
            {
                var f = G.Finance; Head("Lending to guests", M(f.MarkersOut) + " out"); if (Next(50, false)) { var all = (CreditPolicy[])Enum.GetValues(typeof(CreditPolicy)); float bw = (_w - 6 * (all.Length - 1)) / all.Length; for (int i = 0; i < all.Length; i++) if (B(i * (bw + 6), 0, bw, 44, all[i].ToString(), true, false, null, G.CreditPolicy == all[i])) Do(G.SetCreditPolicy(all[i], G.MarkerInterest, Who)); }
                if (Next(46, false)) { T("Interest: " + (G.MarkerInterest * 100).ToString("0") + " %", 4, 9, 21, Pal.Dim); if (B(_w - 178, 0, 86, 40, "Less", G.MarkerInterest > 0)) Do(G.SetCreditPolicy(G.CreditPolicy, Math.Max(0, G.MarkerInterest - .05m), Who)); if (B(_w - 86, 0, 86, 40, "More", G.MarkerInterest < .25m)) Do(G.SetCreditPolicy(G.CreditPolicy, Math.Min(.25m, G.MarkerInterest + .05m), Who)); }
            }

            // ---- goals, messages, games, words
            private string _name;
            private void Goals()
            {
                if (G.SecondVersion && Next(108)) { T("Level " + G.Level, 14, 8, 34, Pal.Gold, true); Stars(U, R - 118, Y + 30, 24, (float)G.Reputation); TR(G.Reputation.ToString("0.0") + " stars", 50, 18, Pal.Dim); U.Bar(X + 14, Y + 58, _w - 170, 12, (float)G.LevelProgress, Pal.Gold); T(G.Level < Levels.Highest ? Mathf.Max(0, Levels.PointsFor(G.Level + 1) - (int)G.Points) + " points to level " + (G.Level + 1) + ". Happy guests bring them." : "The highest level.", 14, 78, 17, Pal.Dim); }
                int s = G.SecondVersion ? Subs2("Next steps", "Levels", "House") : 0;
                if (s == 0) { int done = 0; foreach (var q in G.Goals) if (q.Done) done++; Pair("Done", done + " of " + G.Goals.Count); bool first = true; foreach (var q in G.Goals) { if (q.Done) continue; float h = 58 + Hi(q.Tip, _w - 28, 18); if (Next(h)) { T(q.Title, 14, 8, 22, first ? Pal.Gold : Pal.Cream, true); if (q.Reward > 0) TR("+" + M(q.Reward), 9, 20, Pal.Win); P(q.Tip, 14, 38, _w - 28, 18); U.Bar(X + 14, Y + h - 13, _w - 28, 6, (float)(q.Progress / Math.Max(1e-9, q.Needed)), Pal.Gold); } first = false; } }
                else if (s == 1) foreach (var l in Levels.All) { if (l.Level < G.Level) continue; string t = string.Join(", ", l.Opens); float h = 20 + Hi(t, _w - 90, 19); h = Mathf.Max(48, h); if (Next(h)) { T(l.Level.ToString(), 14, 9, 25, l.Level <= G.Level ? Pal.Win : Pal.Gold, true); P(t, 66, 9, _w - 90, 19, l.Level <= G.Level ? Pal.Win : Pal.Cream); } }
                else
                {
                    Head("Name on the sign", G.HouseName); if (_name != null) { if (Next(118, false)) { _name = U.Edit(X, Y, _w, _name); if (B(0, 64, _w / 2 - 4, 46, "Write it", _name.Trim() != "", true)) { Do(G.SetHouseName(_name, Who)); _name = null; } if (B(_w / 2 + 4, 64, _w / 2 - 4, 46, "Cancel")) _name = null; } } else if (Next(52, false) && B(0, 0, _w, 46, "Change the name")) _name = G.HouseName;
                    Head("High limit room", G.HighLimitRoom == "" ? "none" : G.RoomOf(G.HighLimitRoom).Name); if (G.Level < Levels.HighLimitRoom) Note("Opens at level " + Levels.HighLimitRoom + ". Bets above $500 are for this room only."); else foreach (var r in G.Rooms) if (Next(50, false) && B(0, 0, _w, 44, r.Name, true, false, null, r.Area == G.HighLimitRoom)) Do(G.SetHighLimitRoom(r.Area, Who));
                }
            }
            private int Subs2(params string[] n) { _top = _ry; int s = Subs(n); return s; }
            public int Letter;
            private void Messages()
            {
                if (!G.SecondVersion) { NeedsSecond("Messages with answers"); return; } PhoneMessage m = null; if (Letter != 0) foreach (var x in G.Messages) if (x.Id == Letter) m = x;
                if (m != null)
                {
                    if (!m.Read) G.ReadMessage(m.Id); if (Next(44, false)) { if (B(0, 0, 90, 40, "< All")) Letter = 0; U.Text(m.From, X + 104, Y + 7, 22, Pal.Dim, 0, Face.Bold); } float th = Hi(m.Text, _w - 28, 22), h = th + 78; if (Next(h)) { U.Center(m.Title, X + _w / 2, Y + 24, 26, Pal.Gold, Face.Serif, _w - 28); P(m.Text, 14, 48, _w - 28, 22, Pal.Cream); TR("day " + m.Day + ", " + m.Time, h - 26, 16, Pal.Dim); }
                    if (m.Open) for (int i = 0; i < m.Options.Count; i++) { if (Next(72, false) && B(0, 0, _w, 64, m.Options[i].Text, true, i == 0, m.Options[i].Hint)) { Do(G.AnswerMessage(m.Id, i, Who)); break; } } else { if (m.Answer >= 0 && m.Answer < m.Options.Count) Note("You: " + m.Options[m.Answer].Text, Pal.Dim); Note(m.Reply, Pal.Gold); }
                    if (m.App != PhoneApp.Messages && Next(54, false) && B(0, 0, _w, 46, "Open " + NameOf(App.Shop + (int)m.App))) { if (m.App == PhoneApp.Debts) Debtor = m.DebtorId; O.Launch(App.Shop + (int)m.App); } return;
                }
                Letter = 0; if (G.Messages.Count == 0) Note("No messages yet."); for (int i = G.Messages.Count - 1; i >= 0; i--) { var x = G.Messages[i]; if (!Next(72)) continue; bool fresh = !x.Read || x.Open; if (fresh) U.Circle(X + 16, Y + 22, 6, x.Open ? Pal.Lose : Pal.Gold); T(x.From, 30, 8, 18, Pal.Dim); TR("day " + x.Day + ", " + x.Time, 8, 16, Pal.Dim); T(x.Title, 30, 34, 22, fresh ? Pal.Cream : Pal.Dim, true); if (x.Open) TR("answer", 38, 17, Pal.Gold); if (U.Hover(X, Y, _w, 72)) U.Outline(X, Y, _w, 72, 12, Pal.Gold); if (Tap(72)) { Letter = x.Id; PageNo = 0; break; } }
            }
            /// <summary>The whole row works like a button, also for the robot.</summary>
            private bool Tap(float h) { if (Ui.Robot) U.Seen.Add(("row", new Vector2(X + _w / 2, Y + h / 2))); if (!U.Hover(X, Y, _w, h) || !U.Clicked) return false; U.ClickSound?.Invoke(); return true; }
            private void Games()
            {
                int n = 0; foreach (var p in G.Plots.Where(p => p.Owned && !p.Stored).OrderByDescending(p => p.Today.Win + p.Yesterday.Win)) { n++; if (!Next(66)) continue; bool bad = p.Broken || !p.IsRunning && G.Phase == GamePhase.Open; T(O.TitleOf(p), 14, 7, 21, null, true); T(p.Broken ? "Broken" : bad ? (string.IsNullOrEmpty(p.ClosedReason) ? "Closed" : p.ClosedReason) : "Yesterday " + Plus(p.Yesterday.Win) + ", condition " + p.Condition.ToString("0") + " %", 14, 36, 18, bad ? Pal.Lose : Pal.Dim); TR(Plus(p.Today.Win), 8, 22, Sign(p.Today.Win)); if (p.Broken || p.Condition < 60) { if (U.Button(R - 104, Y + 35, 104, 28, "Fix " + M(G.RepairPrice(p)))) { Do(G.RepairGame(p.Id)); continue; } } if (Tap(66) && !O._walk) { O._pick = p.Id; O._pickGuest = 0; O._focus = new Vector3((float)p.X, 0, -(float)p.Z); } }
                if (n == 0) Note("You own no games yet. The Shop has them.\n\nGood start: a blackjack table, a roulette table and three or four slot machines. Tables need a dealer.", Pal.Cream);
            }
            private void Words() { foreach (var e in Glossary.Entries) { float h = 38 + Hi(e.Text, _w - 28, 18); if (Next(h)) { T(e.Term, 14, 6, 22, Pal.Gold, true); P(e.Text, 14, 34, _w - 28, 18, Pal.Cream); } } }
        }
    }
}
