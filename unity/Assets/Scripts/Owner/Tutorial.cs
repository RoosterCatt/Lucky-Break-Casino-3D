using System;
using System.Collections.Generic;
using Casino.Manager;
using UnityEngine;

namespace Lbc
{
    /// <summary>The tutorial of a new house. A step is what is learned, the task is what has to be done for it right now; the task is worked out again and again from the state of the house, so nothing done early, late, twice or not at all can stop it. It is kept with the house, for each owner.</summary>
    public sealed partial class OwnerMode
    {
        internal enum Step { Walk, Phone, Game, Good, Place, Paint, Dealer, Open, Look, Goals, Above, /* a card to read: the rest comes tomorrow */ Tomorrow, Bill, /* a card to read */ End }
        internal enum Todo { None, Walk, Phone, Loan, Game, BuildIt, Good, OnFoot, Fetch, Carry, Put, Paint, Dealer, Open, Look, LookRead, Goals, GoalsRead, Above, AboveRead, Tomorrow, Bill, End }
        private const int Count = 12; private static int Number(Step s) => s < Step.Tomorrow ? (int)s + 1 : Count;
        /// <summary>What can glow in the phone, at the computer and in the panels from above.</summary>
        private enum Spot { None, PhoneButton, Home, Tile, Sub, Game, Good, Hire, Bill, Loan, OpenDoors }

        /// <summary>One owner's way through the tutorial.</summary>
        private sealed class Lesson
        {
            public Step At; public Todo Now; public bool Read, Run; public float Turned, Walked, LastYaw, Flash; public Vector3 LastPos; public bool Started; public int Bills = -1;
            public string Text = "", How = ""; public float TextHigh, HowHigh; public int Sig = -1; public float Fresh; public int FreshSig = -1;
            public Spot Want; public int WantN; public string WantId = ""; public bool Row, Seen; public Vector2 Shine; public int ShineAt = -99; public GameKind Kind; public bool CanGame, CanGood, CanPaint; public string GoodId = "", PaintId = ""; public StaffMember Dealer;
            public string Held; public int Try; public Vector3? Aim, To; public float TrailT; public int Dots; public int Metres = -1; public string Far = "";
        }
        private Lesson _lesson; private bool _ask; private GameObject _mark; private GameObject[] _dots; private Material _markMat;
        /// <summary>In test runs nobody asks about the tutorial unless a test wants it.</summary>
        public static bool TutorialInTests;
        private string TutKey => Who == null ? "tutorial" : "tutorial." + Who;
        private bool Asking => _ask && _g != null && _g.PendingDecision == null && !_offer && !_invite && !FamilyCard && !FamilyOver && _g.Phase == GamePhase.Preparing;
        /// <summary>The first hour after opening runs, then the clock waits, however slowly somebody reads. The people go on.</summary>
        private bool TutorialHolds => _lesson != null && _lesson.At < Step.Bill && !_lesson.Run && _g.Phase == GamePhase.Open && _g.Minute >= 60;
        /// <summary>The line in the pause menu, null = there is none (an old house).</summary>
        public string TutorialLine => _g == null || !_g.SecondVersion || _g.Phase == GamePhase.Lost ? null : _lesson != null ? "End the tutorial" : "Start the tutorial";
        public void TutorialSwitch() { if (TutorialLine == null) return; if (_lesson != null) TutorialDone("done"); else TutorialStart(); Save(); }

        // ---- begin and end

        private void TutorialBegin()
        {
            TutorialEnd(); var s = Saves.House; if (s == null || !_g.SecondVersion || GameRoot.Testing && !TutorialInTests) return;
            if (s.State.TryGetValue(TutKey, out string was)) { if (Enum.TryParse<Step>(was, out var at) && Enum.IsDefined(typeof(Step), at)) _lesson = new Lesson { At = at }; }
            else _ask = Options.AskTutorial && _g.Day == 1 && _g.Phase == GamePhase.Preparing;
        }
        private void TutorialEnd() { _lesson = null; _ask = false; Unmark(); }
        private void TutorialStart() { _ask = false; _lesson = new Lesson(); Remember(Step.Walk.ToString()); if (_walk) { _phone = _desktop = false; } }
        private void TutorialDone(string how) { TutorialEnd(); Remember(how); }
        private void Remember(string s) { if (Saves.House != null) Saves.House.State[TutKey] = s; }
        private void Unmark() { if (_mark != null) _mark.SetActive(false); if (_dots != null) foreach (var d in _dots) if (d != null) d.SetActive(false); }

        // ---- every frame

        private void TutorialFrame(float dt)
        {
            var l = _lesson; if (l == null) return; if (_g.Phase == GamePhase.Lost) { TutorialDone("done"); return; } if (_g.Phase == GamePhase.Closed && l.At < Step.Bill) Go(Step.Bill); /* the first day is over: what is left is the bill */
            if (l.Flash > 0) l.Flash -= dt; if (!l.Started) { l.Started = true; l.LastYaw = _yaw; l.LastPos = _pos; }
            if (_walk) { l.Turned += Mathf.Abs(Mathf.DeltaAngle(l.LastYaw, _yaw)); float went = (_pos - l.LastPos).magnitude; if (went < 2) l.Walked += went; } l.LastYaw = _yaw; l.LastPos = _pos;
            int sig = Signature(); if ((l.Fresh -= dt) <= 0 || sig != l.FreshSig) { l.Fresh = .3f; l.FreshSig = sig; Refresh(l); } if (Over(l)) { Go(l.At + 1); Refresh(l); }
            l.Now = TodoOf(l); var want = l.Want; int wn = l.WantN; string wi = l.WantId; Point(l); if (l.Want != want || l.WantN != wn || l.WantId != wi) l.ShineAt = -99; sig = Signature(); if (sig != l.Sig) { l.Sig = sig; TutWords(l); } Guide(l, dt); l.Seen = false;
        }
        private void Go(Step s) { var l = _lesson; l.At = s; l.Read = false; l.Flash = 1; l.Fresh = 0; l.Bills = -1; Remember(s.ToString()); if (s == Step.Paint) _apps.ShowRoom(World.ZoneAt(_pos)?.id); Sound.Play("blip", null, .45f); }
        private App OpenApp => _phone || _desktop ? _app : !_walk && _tab != Tab.None ? AppOf(_tab) : (App)(-1);
        private int Signature() { var l = _lesson; return ((((int)l.Now * 40 + (int)OpenApp + 1) * 8 + _apps.SubOf(OpenApp)) * 2 + (_walk ? 1 : 0)) * 2 + (_phone || _desktop ? 1 : 0) + Keys.Version * 1000003 + (_g.Phase == GamePhase.Open ? 500009 : 0) + (_build ? 700001 : 0); }

        /// <summary>What costs a little to find out: a few times a second is enough.</summary>
        private void Refresh(Lesson l)
        {
            if (l.At == Step.Game || l.At == Step.Open || l.At == Step.Place) { l.CanGame = true; if (_g.CanBuyGame(GameKind.Blackjack).Ok) l.Kind = GameKind.Blackjack; else if (_g.CanBuyGame(GameKind.Roulette).Ok) l.Kind = GameKind.Roulette; else if (_g.CanBuyGame(GameKind.Slot).Ok) l.Kind = GameKind.Slot; else l.CanGame = false; }
            if (l.At == Step.Good) { l.CanGood = false; foreach (var g in Goods.All) if (!g.IsSurface && g.Kind == GoodKind.Plant && _g.CanOrderGood(g.Id).Ok) { l.CanGood = true; l.GoodId = g.Id; break; } if (!l.CanGood) foreach (var g in Goods.All) if (!g.IsSurface && _g.CanOrderGood(g.Id).Ok) { l.CanGood = true; l.GoodId = g.Id; break; } }
            if (l.At == Step.Paint) { l.CanPaint = false; string room = _apps.Room; foreach (var g in Goods.All) if (g.IsSurface && _g.CanPaint(room, g.Id).Ok) { l.CanPaint = true; l.PaintId = g.Id; break; } }
            if (l.At == Step.Dealer) { l.Dealer = null; foreach (var c in _g.Candidates) if (c.Role == StaffRole.Dealer) { l.Dealer = c; break; } }
        }
        private bool HasDealer() { foreach (var m in _g.Staff) if (m.Role == StaffRole.Dealer) return true; return false; }
        private bool HasTable() { foreach (var p in _g.Plots) if (p.Owned && Catalog.Game(p.Kind).NeedsDealer) return true; return false; }
        private bool OwnsGame() { foreach (var p in _g.Plots) if (p.Owned) return true; return false; }
        private string StoredGame() { foreach (var p in _g.Plots) if (p.Owned && p.Stored) return p.Id; return null; }
        private bool Painted() { foreach (var z in World.Zones) if (_g.LookOf(z.id) != null) return true; return false; }
        private bool LoanLeft => _g.Finance.Loan + 1000 <= _g.Finance.LoanLimit;

        /// <summary>The step is learned, was done before, or can not be done in this house now.</summary>
        private bool Over(Lesson l)
        {
            switch (l.At)
            {
                case Step.Walk: return !_walk || l.Walked >= 3 && l.Turned >= 25 || l.Walked >= 9;
                case Step.Phone: return _phone || _desktop;
                case Step.Game: return OwnsGame() || !l.CanGame && !LoanLeft;
                case Step.Good: return _g.OwnGoods.Count > 0 || !l.CanGood;
                case Step.Place: return AnyGame() || !OwnsGame();
                case Step.Paint: return Painted() || !l.CanPaint;
                case Step.Dealer: return HasDealer() || !HasTable() || l.Dealer == null || _g.Finance.Cash < 50;
                case Step.Open: return _g.Phase == GamePhase.Open || !OwnsGame() && !l.CanGame && !LoanLeft;
                case Step.Look: if (_pick != null && _g.Plot(_pick)?.Owned != false || _pickGuest != 0 || _footFile || OpenApp == App.Debts) l.Read = true; else if (l.Read) return true; return !AnyGame() && _g.Guests.Count == 0;
                case Step.Goals: if (OpenApp == App.Goals) l.Read = true; else if (l.Read) return true; return false;
                case Step.Above: if (!_walk) l.Read = true; else if (l.Read) return true; return false;
                case Step.Tomorrow: return _g.Day > 1 && _g.Bills.Count > 0;
                case Step.Bill: int n = _g.Bills.Count; bool paid = l.Bills > n && n >= 0; if (_g.Phase != GamePhase.Closed) l.Bills = n; return paid;
                default: return false;
            }
        }
        /// <summary>What has to be done now, from what is there now.</summary>
        private Todo TodoOf(Lesson l)
        {
            Todo Buy() => _hold != null && _hold.Id == null && _hold.Good == null ? Todo.BuildIt : l.CanGame ? Todo.Game : Todo.Loan;
            switch (l.At)
            {
                case Step.Walk: return Todo.Walk;
                case Step.Phone: return Todo.Phone;
                case Step.Game: return Buy();
                case Step.Good: return Todo.Good;
                case Step.Place: case Step.Open: if (!OwnsGame()) return Buy(); if (AnyGame()) return Todo.Open; if (_hold != null && _g.Plot(_hold.Id ?? "") != null) return _hold.Open ? Todo.Put : Todo.Carry; return _walk ? Todo.Fetch : Todo.OnFoot;
                case Step.Paint: return Todo.Paint;
                case Step.Dealer: return Todo.Dealer;
                case Step.Look: return l.Read ? Todo.LookRead : Todo.Look;
                case Step.Goals: return l.Read ? Todo.GoalsRead : Todo.Goals;
                case Step.Above: return l.Read ? Todo.AboveRead : Todo.Above;
                case Step.Tomorrow: return Todo.Tomorrow;
                case Step.Bill: return _g.Bills.Count > 0 && _g.Day > 1 && _g.Phase != GamePhase.Closed ? Todo.Bill : Todo.None;
                default: return Todo.End;
            }
        }

        // ---- the words

        private static string K(Act a) => Keys.Name(a);
        private void TutWords(Lesson l)
        {
            bool up = _phone || _desktop; string open = _walk ? K(Act.Phone) + " takes out the phone." : "Open the phone."; string t = "", h = ""; string Way(App a, string there) => OpenApp == a ? there : OpenApp < 0 ? open : OpenApp == App.None ? "Tap " + Apps.NameOf(a) + "." : _phone ? "Tap Home, then " + Apps.NameOf(a) + "." : "Open " + Apps.NameOf(a) + ".";
            switch (l.Now)
            {
                case Todo.Walk: t = "This is your casino. Look around and take a few steps."; h = "Mouse: look. " + K(Act.Forward) + " " + K(Act.Left) + " " + K(Act.Back) + " " + K(Act.Right) + ": walk. " + K(Act.Sprint) + ": run."; break;
                case Todo.Phone: t = "Take out your phone. You run the house with it."; h = _walk ? "Press " + K(Act.Phone) + "." : open; break;
                case Todo.Loan: t = "Money is short. Take a loan from the bank."; h = Way(App.Bills, "The loan is at the end of the list."); break;
                case Todo.Game: t = l.At == Step.Game ? "Order your first game: " + Catalog.Game(l.Kind).Name + "." : "You need a game first. Order one."; h = Way(App.Shop, "Tap its price."); break;
                case Todo.BuildIt: t = "Choose a place for it. Green fits."; h = "Click to put it down. " + K(Act.PlaceTurn) + " turns it."; break;
                case Todo.Good: t = "Order one nice thing for the room, like a plant."; h = Way(App.Shop, _apps.SubOf(App.Shop) == 1 ? "Tap a price." : "Tap Things."); break;
                case Todo.OnFoot: t = "Your game waits in a crate. Fetch it on foot."; h = K(Act.OnFoot) + " brings you down to the hall."; break;
                case Todo.Fetch: t = "Fetch the crate with your game at the back door."; h = up ? "Put the phone away with " + K(Act.Phone) + ". Follow the gold dots." : "Follow the gold dots. Take it with " + K(Act.Use) + "."; break;
                case Todo.Carry: t = "Bring it to a good place. The gold ring is one."; h = K(Act.Use) + " opens the crate there."; break;
                case Todo.Put: t = "Green fits, red does not. Put it down."; h = "Click: put down. " + K(Act.PlaceTurn) + " or wheel: turn."; break;
                case Todo.Paint: t = "Give a room a new wall, floor or ceiling."; h = Way(App.Shop, _apps.SubOf(App.Shop) == 2 ? "Tap a price. Styles that match please guests." : "Tap Rooms."); break;
                case Todo.Dealer: t = "A table needs a dealer. Hire one."; h = Way(App.Staff, _apps.SubOf(App.Staff) == 1 ? "More dots mean a better dealer." : "Tap Hire."); break;
                case Todo.Open: t = "All is ready. Open the doors."; h = "Press " + K(Act.Confirm) + ", or use the phone."; if (up) h = OpenApp == App.None ? "Tap Open the doors." : _phone ? "Tap Home first." : "Get up first."; else if (_build) h = K(Act.PlaceMode) + " ends building. Then press " + K(Act.Confirm) + "."; break;
                case Todo.Look: t = "Look closer at a game or a guest."; h = _walk ? up ? "Put the phone away with " + K(Act.Phone) + "." : "Go close and press " + K(Act.Use) + "." : _build ? K(Act.PlaceMode) + " ends building. Then click on one." : "Click on one."; break;
                case Todo.LookRead: t = "Here you see how it goes: money, mood, how full."; h = "Close it with " + K(Act.Menu) + " when you are ready."; break;
                case Todo.Goals: t = "See what to aim for: open Goals."; h = Way(App.Goals, ""); break;
                case Todo.GoalsRead: t = "Happy guests give points. Points give levels, and levels open new things. Stars show how good the house is now."; h = _phone ? "Put the phone away when you are ready." : "Close it when you are ready."; break;
                case Todo.Above: t = "Now see the whole house from above."; h = up ? "Put the phone away, then press " + K(Act.OnFoot) + "." : "Press " + K(Act.OnFoot) + "."; break;
                case Todo.AboveRead: t = "From here you see everything, and you can build with the mouse."; h = K(Act.OnFoot) + " brings you back to the hall."; break;
                case Todo.Tomorrow: t = _g.Day == 1 ? "That is all for today. Your first bills come tonight, and one last step comes with them." : "That is all for now. When the next bills come, one last step comes with them."; h = StoredGood() ? "Something still waits for you at the back door." : "Guests also want drinks and a clean hall: hire for that."; break;
                case Todo.Bill: t = "Your bills are here. Pay one."; h = Way(App.Bills, _g.Bills.Count > 0 && _g.Finance.Cash < _g.Bills[0].Amount ? "Money is short: the bank helps, further down." : _g.AutoPay ? "Tap Pay. The rest is paid by itself on the last day." : "Tap Pay. Late bills cost a fee."); break;
                case Todo.End: { decimal paid = 0; foreach (var q in _g.Goals) if (q.Done) paid += q.Reward; t = "You know it all now. Good luck!"; h = paid > 0 ? "Your goals paid you " + Session.Money(paid) + " so far. More wait in Goals." : "Goals pay you money. See what is next there."; break; }
            }
            l.Text = t; l.How = h; l.TextHigh = Height(t, TutW - 40, 24, Face.Bold); l.HowHigh = Height(h, TutW - 40, 20);
        }
        private bool StoredGood() { foreach (var g in _g.OwnGoods) if (g.Stored) return true; return false; }

        // ---- what glows

        private void Point(Lesson l)
        {
            l.Want = Spot.None; l.WantN = 0; l.WantId = ""; l.Row = false; App to = App.None; int sub = -1; Spot row = Spot.None; int n = 0; string id = "";
            switch (l.Now)
            {
                case Todo.Phone: l.Want = Spot.PhoneButton; return;
                case Todo.Loan: to = App.Bills; row = Spot.Loan; break;
                case Todo.Game: to = App.Shop; sub = 0; row = Spot.Game; n = (int)l.Kind; break;
                case Todo.Good: to = App.Shop; sub = 1; row = Spot.Good; id = l.GoodId; break;
                case Todo.Paint: to = App.Shop; sub = 2; row = Spot.Good; id = l.PaintId; break;
                case Todo.Dealer: to = App.Staff; sub = 1; row = Spot.Hire; n = l.Dealer?.Id ?? 0; break;
                case Todo.Open: l.Want = OpenApp == App.None ? Spot.OpenDoors : OpenApp > App.None && _phone ? Spot.Home : Spot.OpenDoors; return;
                case Todo.Goals: to = App.Goals; break;
                case Todo.Bill: to = App.Bills; if (_g.Bills.Count > 0 && _g.Finance.Cash >= _g.Bills[0].Amount) { row = Spot.Bill; n = _g.Bills[0].Id; } else row = Spot.Loan; break;
                default: return;
            }
            if (OpenApp < 0) l.Want = Spot.PhoneButton; else if (OpenApp != to) { if (OpenApp == App.None || _desktop) { l.Want = Spot.Tile; l.WantN = (int)to; } else l.Want = _phone ? Spot.Home : Spot.PhoneButton; } else if (sub >= 0 && _apps.SubOf(to) != sub) { l.Want = Spot.Sub; l.WantN = sub; } else { l.Want = row; l.WantN = n; l.WantId = id; l.Row = row != Spot.None; }
        }
        /// <summary>Called by the pages behind everything that can be meant; draws a breathing gold frame around the one that is.</summary>
        private void Glow(Ui ui, Spot what, int n, float x, float y, float w, float h) { var l = _lesson; if (l == null || l.Want != what || l.WantN != n || what == Spot.Good) return; l.Seen = true; Lit(ui, x, y, w, h); }
        private void Glow(Ui ui, string good, float x, float y, float w, float h) { var l = _lesson; if (l == null || l.Want != Spot.Good || l.WantId != good) return; l.Seen = true; Lit(ui, x, y, w, h); }
        /// <summary>The row that is meant is on another page: the arrow glows.</summary>
        private bool ElsewhereOnThePages => _lesson != null && _lesson.Row && !_lesson.Seen;
        private void Lit(Ui ui, float x, float y, float w, float h) { var l = _lesson; if (l == null) return; l.Shine = new Vector2(x + w / 2, y + h / 2); l.ShineAt = Time.frameCount; float a = .5f + .5f * Mathf.Sin(Time.unscaledTime * 5), g = 4 + a * 5; var c = Pal.A(Pal.Gold, .55f + .45f * a); ui.Outline(x - g, y - g, w + g * 2, h + g * 2, 16, c); ui.Outline(x - g - 3, y - g - 3, w + g * 2 + 6, h + g * 2 + 6, 18, Pal.A(c, .5f)); }

        // ---- the way in the room

        private void Guide(Lesson l, float dt)
        {
            if (l.Now == Todo.Fetch || l.Now == Todo.Carry) { string id = StoredGame(); foreach (var p in _g.Plots) if (p.Owned && p.Stored && !_g.HasArrived(p)) { _g.DeliverNow(); Crates(); break; } if (l.Now == Todo.Fetch) l.To = id != null && _crates.TryGetValue(id, out var c) ? c.transform.position : new Vector3(22, 0, 12.5f); }
            if (l.Now == Todo.Carry || l.Now == Todo.Put) { Search(l); l.To = l.Aim; }
            else if (l.Now == Todo.Look) { l.To = null; float best = 1e9f; foreach (var p in _g.Plots) if (p.Owned && !p.Stored) { var at = Pos(p.X, p.Z); float d = (at - _pos).sqrMagnitude; if (d < best) { best = d; l.To = at; } } if (l.To == null) foreach (var f in _figs) { var at = f.Value.P.T.position; float d = (at - _pos).sqrMagnitude; if (d < best) { best = d; l.To = at; } } }
            else if (l.Now != Todo.Fetch) l.To = null; if (l.Now != Todo.Carry && l.Now != Todo.Put) l.Held = null;
            if (l.To == null || Busy || !_walk) { Unmark(); l.TrailT = 0; return; }
            if (_mark == null) { _markMat = Kit.Clear(new Color(1, .78f, .25f, .85f), Shapes.Ring.texture); var soft = Kit.Clear(new Color(1, .78f, .25f, .8f), Shapes.Soft.texture); _mark = Kit.Flat(_root, _markMat, "tutorial mark"); _dots = new GameObject[14]; for (int i = 0; i < _dots.Length; i++) { _dots[i] = Kit.Flat(_root, soft, "tutorial dot"); _dots[i].transform.localScale = new Vector3(.34f, 1, .34f); } }
            var to = l.To.Value; to.y = 0; float size = l.Now == Todo.Fetch ? .9f : 1.5f, puls = size * (1 + .06f * Mathf.Sin(Time.time * 4)); if (!_mark.activeSelf) _mark.SetActive(true); _mark.transform.SetPositionAndRotation(to + Vector3.up * .025f, Quaternion.Euler(0, Time.time * 20, 0)); _mark.transform.localScale = new Vector3(puls, 1, puls);
            if ((l.TrailT -= dt) > 0) return; l.TrailT = .5f; int n = 0; var way = (to - _pos).sqrMagnitude < 9 ? null : World.Path(_pos, to); if (way != null) { var from = _pos; from.y = 0; float next = 1.6f; foreach (var p in way) { var a = p; a.y = 0; float len = (a - from).magnitude; while (next <= len && n < _dots.Length) { _dots[n].transform.position = Vector3.Lerp(from, a, next / len) + Vector3.up * .02f; n++; next += 1.3f; } next -= len; from = a; if (n >= _dots.Length) break; } }
            for (int i = 0; i < _dots.Length; i++) if (_dots[i].activeSelf != i < n) _dots[i].SetActive(i < n);
        }
        /// <summary>A place where the game fits, one try a picture: first where the building would put one of its kind.</summary>
        private void Search(Lesson l)
        {
            if (l.Held != _hold.Id) { l.Held = _hold.Id; l.Try = 0; l.Aim = null; } if (l.Aim != null) return; var all = _plan.Plots; if (l.Try >= all.Count * 2) return; var i = all[l.Try % all.Count]; bool same = i.Kind == _hold.Kind; bool turn = l.Try++ < all.Count; if (same != turn || !_g.CanPlace(_hold.Id, i.X, i.Z, i.Yaw).Ok) return; l.Aim = Pos(i.X, i.Z); if (!_hold.Open) _hold.Yaw = Mathf.Repeat((float)i.Yaw, 360);
        }

        // ---- on the screen

        private const float TutW = 430;
        private void TutorialScreen(Ui ui)
        {
            if (Asking) { Question(ui); return; } var l = _lesson; if (l == null || l.Now == Todo.None || _offer || _invite || FamilyCard || FamilyOver || _g.PendingDecision != null || _g.Phase == GamePhase.Closed || _g.Phase == GamePhase.Lost) return;
            if (_walk && !Busy && l.To is Vector3 to) Arrow(ui, l, to); bool card = l.Now == Todo.Tomorrow || l.Now == Todo.End, wait = TutorialHolds, free = PhoneFree; string head = card ? "Tutorial" : TutHeads[Number(l.At)]; Color edge = l.Flash > 0 ? Color.Lerp(Pal.GoldDark, Pal.Win, l.Flash) : Pal.GoldDark;
            if (_desktop) { float w0 = Mathf.Min(1360, ui.W - 60), x0 = (ui.W - w0) / 2; Solid(ui, x0, 8, w0, 90); ui.Outline(x0, 8, w0, 90, 18, edge); ui.Text(head, x0 + 24, 18, 18, Pal.Gold, 0, Face.Bold); ui.Text(l.Text, x0 + 24, 38, l.Text.Length > 80 ? 17 : 23, Pal.Cream, 0, Face.Bold); ui.Text(l.How, x0 + 24, 70, 18, Pal.Dim); if (ui.Button(x0 + w0 - 260, 44, 120, 42, card ? "All right" : "Skip step", true, Act.SkipStep)) Next(l); else if (ui.Button(x0 + w0 - 130, 44, 110, 42, "End")) { TutorialDone("done"); Save(); } return; }
            float x = _walk ? 20 : _tab != Tab.None ? 820 : 168, y = 112, w = TutW, h = 46 + l.TextHigh + 8 + l.HowHigh + 14 + (wait ? 26 : 0) + 58; ui.Panel(x, y, w, h); ui.Outline(x, y, w, h, 18, edge); ui.Text(head, x + 20, y + 14, 19, Pal.Gold, 0, Face.Bold); if (!card) ui.Bar(x + w - 170, y + 22, 150, 8, Number(l.At) / (float)Count, Pal.Gold);
            float yy = y + 46; Flow(ui, l.Text, x + 20, yy, w - 40, 24, Pal.Cream, Face.Bold); yy += l.TextHigh + 8; Flow(ui, l.How, x + 20, yy, w - 40, 20, Pal.Gold); yy += l.HowHigh + 8; if (wait) { ui.Text("The clock waits for you.", x + 20, yy, 18, Pal.Dim); if (free && ui.Button(x + w - 142, yy - 2, 122, 28, "Let it run")) l.Run = true; yy += 26; }
            if (ui.Button(x + 20, yy + 6, 180, 42, card ? "All right" : "Skip step", true, Act.SkipStep, card)) { Next(l); return; } if (free) { if (!card && ui.Button(x + 210, yy + 6, 200, 42, "End the tutorial")) { TutorialDone("done"); Save(); } } else if (!card) ui.Text(MenuHint, x + 216, yy + 16, 18, Pal.Dim);
        }
        private static readonly string[] TutHeads = MakeHeads(); private static string[] MakeHeads() { var s = new string[Count + 1]; for (int i = 0; i <= Count; i++) s[i] = "Tutorial, step " + i + " of " + Count; return s; }
        private string _menuHint; private int _menuHintV = -1; private string MenuHint { get { if (_menuHintV != Keys.Version) { _menuHintV = Keys.Version; _menuHint = "End it: menu, " + K(Act.Menu); } return _menuHint; } }
        private void Next(Lesson l) { if (l.At == Step.End) { TutorialDone("done"); Save(); } else Go(l.At + 1); }

        /// <summary>Over the place while it is in the picture, else at the edge of the screen, with the way in metres.</summary>
        private void Arrow(Ui ui, Lesson l, Vector3 to)
        {
            var cam = Stage.Cam.transform; float metres = (new Vector3(to.x, 0, to.z) - _pos).magnitude; if (metres < 2.2f && l.Now != Todo.Put) return; int m = Mathf.RoundToInt(metres); if (m != l.Metres) { l.Metres = m; l.Far = m + " m"; } float bob = Mathf.Sin(Time.unscaledTime * 5) * 6; var at = new Vector3(to.x, l.Now == Todo.Fetch ? 1.35f : 1.5f, to.z);
            if (Screen(ui, at, out var p) && p.x > 60 && p.x < ui.W - 60 && p.y > 130 && p.y < ui.H - 150) { p.y -= 26 - bob; Head(ui, p, Vector2.up, 20); ui.Center(l.Far, p.x, p.y - 38, 22, Pal.Cream); return; }
            var d = cam.InverseTransformPoint(at); var way = new Vector2(d.x, -d.y); if (d.z < 0) way = new Vector2(d.x >= 0 ? 1 : -1, 0) * Mathf.Max(1, way.magnitude); if (way.sqrMagnitude < .0001f) way = Vector2.right; way.Normalize(); float rx = ui.W * .5f - 90, ry = ui.H * .5f - 190, k = Mathf.Min(Mathf.Abs(way.x) < .001f ? 1e9f : rx / Mathf.Abs(way.x), Mathf.Abs(way.y) < .001f ? 1e9f : ry / Mathf.Abs(way.y)); var e = new Vector2(ui.W * .5f, ui.H * .5f) + way * (k + bob); Head(ui, e, way, 30); ui.Center(l.Far, e.x - way.x * 52, e.y - way.y * 44, 24, Pal.Cream);
        }
        /// <summary>An arrow head that points along d (y down).</summary>
        private static void Head(Ui ui, Vector2 tip, Vector2 d, float s) { var n = new Vector2(-d.y, d.x); var a = tip - d * s + n * s * .8f; var b = tip - d * s - n * s * .8f; ui.Line(a.x, a.y, tip.x, tip.y, s * .55f, Pal.Ink); ui.Line(b.x, b.y, tip.x, tip.y, s * .55f, Pal.Ink); ui.Line(a.x, a.y, tip.x, tip.y, s * .32f, Pal.Gold); ui.Line(b.x, b.y, tip.x, tip.y, s * .32f, Pal.Gold); }

        private void Question(Ui ui)
        {
            ui.Modal(.55f); float w = 720, h = 380, x = (ui.W - w) / 2, y = (ui.H - h) / 2; ui.Panel(x, y, w, h); ui.Center("Would you like to see the tutorial?", ui.W / 2, y + 60, 40, Pal.Gold, Face.Serif, w - 60); ui.Center("It shows you how to run the house, step by step. About 6 minutes.", ui.W / 2, y + 116, 24, Pal.Cream, Face.Text, w - 80);
            if (ui.Button(x + 60, y + 160, w - 120, 68, "Yes, show me", true, Act.Answer1, true)) { TutorialStart(); Save(); return; } if (ui.Button(x + 60, y + 242, w - 120, 58, "No, thanks", true, Act.Answer2)) { TutorialDone("no"); Save(); return; } ui.Center("You can start it later in the menu (" + K(Act.Menu) + ").", ui.W / 2, y + 338, 20, Pal.Dim, Face.Text, w - 80);
        }
    }
}
