using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Lbc
{
    /// <summary>Everything that works in every part of the game: pause menu, quick save and load, picture, hiding the interface, rules card, wallet.</summary>
    public static class PauseMenu
    {
        private enum Page { None, Main, Saves, Settings, LoadQuick, Rules, Pot }
        private static Page _page; private static CursorLockMode _lock; private static bool _seen, _hidden; private static float _shotT = 99; private static string _shot; private static float _rate, _rateT; private static int _rateN; private static float _bag;
        /// <summary>Set by the network part while friends are in the game: the world goes on, and nobody goes back in time.</summary>
        public static bool Friends => Lbc.Friends.On;
        public static bool IsOpen => _page != Page.None && _page != Page.Rules;
        /// <summary>The world stands still.</summary>
        public static bool Frozen => IsOpen && !Friends;
        /// <summary>The page "Shared money" is open; it has its own line for messages.</summary>
        internal static bool OnPot => _page == Page.Pot;
        public static bool Hidden => _hidden && _page == Page.None;
        /// <summary>The game the player sits at.</summary>
        public static Station At => GameRoot.Stations.FirstOrDefault(s => s.Seated);
        private static SaveSlot Slot => GameRoot.Mode is OwnerMode ? Saves.House : GameRoot.Mode is GuestMode ? Session.Slot : null;
        /// <summary>Why the player can not go now, "" = can go.</summary>
        public static string WhyStay { get { var s = At; return s != null && !s.CanLeave ? s.LeaveReason : ""; } }

        public static void Show() { if (_page == Page.None) Open(Page.Main); Sound.Play("button", null, .5f); }
        public static void Close() { if (_page == Page.None) return; _page = Page.None; KeyPage.Open(); Free(false); }
        private static void Free(bool on) { if (GameRoot.Testing || WatchTest.On) return; Cursor.lockState = on ? CursorLockMode.None : _lock; Cursor.visible = Cursor.lockState != CursorLockMode.Locked; }
        private static void Open(Page p) { if (_page == Page.None) { _lock = Cursor.lockState; Free(true); } _page = p; _seen = false; }
        public static void Demo(string what) { _page = what == "saves" ? Page.Saves : what == "quick" ? Page.LoadQuick : what == "rules" ? Page.Rules : what == "" ? Page.None : what == "pot" ? Page.Pot : what == "pause" ? Page.Main : Page.Settings; if (_page == Page.Settings) Options.Open(what); }

        /// <summary>Once a frame, after the mode has drawn.</summary>
        public static void Tick(Ui ui, float dt)
        {
            Rate(ui); if (_page == Page.None) Hotkeys(ui, dt); if (_page == Page.None) return; if (!_seen) { _seen = true; ui.Navigate(); ui.Modal(); return; } // the key that opened it must not press a button in the same frame
            float cx = ui.W / 2, cy = ui.H / 2; var slot = Slot;
            switch (_page)
            {
                case Page.Settings: if (Options.Draw(ui)) _page = Page.Main; break;
                case Page.Saves: if (SavePages.List(ui, slot, WhyStay, Loaded)) _page = Page.Main; break;
                case Page.Rules: TableRules.Draw(ui, At); if (At == null || ui.Button(cx - 100, cy + 250, 200, 54, "Done", true, Act.Menu, true) || ui.Key(Act.Rules)) Close(); break;
                case Page.LoadQuick:
                    ui.Navigate(); ui.Modal(); ui.Panel(cx - 390, cy - 150, 780, 290); var q = Saves.List(slot).FirstOrDefault(e => e.Key == "quick"); ui.Center("Load the quick save?", cx, cy - 96, 42, Pal.Gold, Face.Serif); ui.Center(q == null ? "There is none" : q.Time.ToString("d MMM, HH:mm", System.Globalization.CultureInfo.InvariantCulture) + "   " + q.What.Line, cx, cy - 40, 28, Pal.Cream, Face.Bold, 720); ui.Center("Now: " + slot.Line + ". Now stays as \"Before loading\".", cx, cy + 2, 22, Pal.Dim, Face.Text, 720);
                    if (ui.Button(cx - 250, cy + 50, 240, 60, "Load", q != null, Act.Confirm, true)) { string no = Saves.Load(slot, "quick"); if (no != "") { Hud.Toast(no, Pal.Lose); Close(); } else Loaded(); } else if (ui.Button(cx + 10, cy + 50, 240, 60, "No", true, Act.Menu)) Close(); break;
                case Page.Main: Main(ui, slot, cx, cy); break; case Page.Pot: if (PotUi.Draw(ui)) Close(); break;
            }
        }
        private static void Main(Ui ui, SaveSlot slot, float cx, float cy)
        {
            string stay = WhyStay; bool can = stay == ""; ui.Navigate(); ui.Modal(); ui.Panel(cx - 240, cy - 330, 480, TeamPot.Active ? 754 : 680); ui.Center(slot?.Name ?? "Lucky Break", cx, cy - 276, 46, Pal.Gold, Face.Serif, 430); ui.Center(!can ? stay + ". Then you can go." : Friends ? "Your friends play on. The room does not stop." : slot?.Line ?? "", cx, cy - 230, 22, can ? Pal.Dim : Pal.Lose, Face.Text, 440);
            float y = cy - 196; bool B(string s, bool on = true, Act key = Act.None, bool main = false, string sub = null) { bool hit = ui.Button(cx - 180, y, 360, 62, s, on, key, main, sub); y += 74; return hit; }
            if (B("Back to the game", true, Act.Menu, true)) { Close(); return; } if (B("Saves", slot != null, Act.None, false, slot != null && slot.OneLife ? "One life: saved by itself" : null)) _page = Page.Saves; if (B("Settings")) { Options.Open("Sound"); _page = Page.Settings; } if (B("Keys")) { Options.Open("Keys"); _page = Page.Settings; }
            if (TeamPot.Active && B("Shared money")) { PotUi.Opened(); _page = Page.Pot; return; } if (At != null && B("Rules of this game")) { _page = Page.Rules; return; } if (GameRoot.Mode is OwnerMode o && o.TutorialLine is string tut && B(tut)) { o.TutorialSwitch(); Close(); return; } if (B("Main menu", can)) { if (!MayGo()) return; _page = Page.None; Session.LeaveGame(); GameRoot.Go("MenuMode"); return; } if (B("Quit to Windows", can)) { if (!MayGo()) return; Session.LeaveGame(); Application.Quit(); }
        }
        /// <summary>An older save was loaded: enter the same part of the game again.</summary>
        private static void Loaded() { string mode = GameRoot.Mode.GetType().Name; _page = Page.None; GameRoot.Go(mode); Hud.Toast("Loaded: " + Slot?.Line, Pal.Gold, 4); }

        private static void Hotkeys(Ui ui, float dt)
        {
            var slot = Slot; if (Keys.Down(Act.HideScreen)) _hidden = !_hidden; else if (_hidden && Keys.Down(Act.Menu)) _hidden = false; if (Keys.Down(Act.FullScreen) && !GameRoot.Testing) Options.ToggleWindow(); if (Keys.Down(Act.Picture)) Shoot(); if ((_shotT += dt) > .6f && _shot != null) { Hud.Toast("Picture: " + _shot, Pal.Gold, 4); _shot = null; }
            if (slot == null || ui.DialogOpen) return;
            if (Keys.Down(Act.QuickSave)) QuickSave(slot); else if (Keys.Down(Act.QuickLoad)) { string no = Friends ? "Not while friends are here" : WhyStay != "" ? WhyStay : Saves.WhyNoWayBack(slot); if (no != "") Hud.Toast(no); else if (!Saves.Has(slot, "quick")) Hud.Toast("There is no quick save yet"); else Open(Page.LoadQuick); }
            else if (At != null && !Encounters.Holds && Keys.Down(Act.Rules)) Open(Page.Rules); if (TeamPot.Active && Keys.Down(Act.Team)) { PotUi.Opened(); Open(Page.Pot); return; } if (GameRoot.Mode is GuestMode && At == null) Bag(ui, dt, slot);
        }
        private static void QuickSave(SaveSlot slot) { string no = WhyStay != "" ? WhyStay : Saves.Save(slot, "quick"); Hud.Toast(no == "" ? "Saved" : no, no == "" ? Pal.Gold : Pal.Cream); if (no == "") Sound.Play("button", null, .5f); }
        /// <summary>Wallet and bag, as long as the key is held. Other parts add lines.</summary>
        public static readonly List<Func<(string, string)>> BagLines = new List<Func<(string, string)>>();
        private static void Bag(Ui ui, float dt, SaveSlot slot)
        {
            _bag = Mathf.MoveTowards(_bag, Keys.Held(Act.Bag) ? 1 : 0, dt * 7); if (_bag <= 0) return; var w = slot.P.Wallet; var l = new List<(string, string)> { ("Money", Session.Money(w.Balance)), ("You owe the house", Session.Money(w.Debt)), ("Rounds played", w.RoundsPlayed.ToString("#,0")), ("Won", Session.Money(w.LifetimeWon)), ("Lost", Session.Money(w.LifetimeLost)) }; l.AddRange(BagLines.Select(f => f()).Where(p => !string.IsNullOrEmpty(p.Item1)));
            float x = -440 + 470 * Mathf.SmoothStep(0, 1, _bag), y = 260, h = 96 + l.Count * 44; ui.Panel(x, y, 420, h); ui.Text(slot.Name, x + 28, y + 20, 38, Pal.Gold, 0, Face.Serif); for (int i = 0; i < l.Count; i++) { ui.Text(l[i].Item1, x + 28, y + 84 + i * 44, 24, Pal.Dim); ui.Text(l[i].Item2, x + 392, y + 84 + i * 44, 25, Pal.Cream, 1, Face.Digits); }
        }
        private static void Shoot() { try { string dir = Path.Combine(GameRoot.Testing ? Session.Folder : Path.GetDirectoryName(Session.Folder), "Pictures"); Directory.CreateDirectory(dir); string name = "Lucky Break " + DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss") + ".png"; ScreenCapture.CaptureScreenshot(Path.Combine(dir, name)); _shot = "Pictures\\" + name; _shotT = 0; } catch (Exception e) { Hud.Toast("No picture: " + e.Message, Pal.Lose); } }
        private static void Rate(Ui ui) { _rateN++; if ((_rateT += Time.unscaledDeltaTime) >= .5f) { _rate = _rateN / _rateT; _rateN = 0; _rateT = 0; } if (Options.ShowRate) { ui.Round(ui.W - 104, 2, 98, 20, 6, new Color(0, 0, 0, .5f)); ui.Center(_rate.ToString("0") + " fps", ui.W - 55, 12, 16, Pal.Cream, Face.Digits); } }

        private static float _warned = -99;
        /// <summary>Alt+F4 in the middle of a round: the first time a warning.</summary>
        public static bool MayQuit() { if (WhyStay == "") return MayGo(); if (Time.realtimeSinceStartup - _warned < 8) return true; _warned = Time.realtimeSinceStartup; Hud.Toast("A round is running. Close again to leave: your stake is lost then.", Pal.Lose, 7); return false; }
        /// <summary>Before the game is left in any way: the first time it says what of the shared pot would stay behind, the second time it lets go.</summary>
        internal static bool MayGo() { string s = TeamPot.Behind; if (s == "" || Time.realtimeSinceStartup - _warned < 8) return true; _warned = Time.realtimeSinceStartup; Hud.Toast(s, Pal.Lose, 8); return false; }
    }

    /// <summary>A card with the rules of the game the player sits at.</summary>
    public static class TableRules
    {
        private static readonly Dictionary<string, string> Text = new Dictionary<string, string>
        {
            ["blackjack"] = "Get closer to 21 than the dealer without going over.\nPictures count 10, an ace 1 or 11. An ace with a ten is a blackjack.\nHit takes a card, stand keeps what you have.\nDouble: twice the bet for exactly one more card.\nSplit: two equal cards become two hands.",
            ["threecard"] = "You and the dealer get three cards each.\nPlay: a second bet as high as the ante. Fold: the ante is lost.\nThe dealer needs a queen or better, or only the ante pays.\nA straight beats a flush here. Pair Plus pays for your hand alone.",
            ["sicbo"] = "Three dice are shaken under the glass. Bet on what they show.\nSmall is 4 to 10, big is 11 to 17. Both lose when all three are alike.\nBet on the total, on one number, on two numbers or on doubles.\nEvery field says what it pays. Rare ones pay more.",
            ["faro"] = "Click a card on the cloth to bet on it. Each turn shows two cards:\nthe first loses, the second wins 1 to 1. Other bets stay on the cloth.\nTwo alike: the bank takes half. A copper turns your bet round.\nThe beads show how many cards of each kind are left.\nA bet on the last one of a kind is fair: the house earns nothing.\nBefore the last turn you may bet on the order of the last three cards.",
            ["war"] = "You and the dealer get one card each. The higher one wins.\nAce is high, suits do not count.\nOn a tie, go to war: bet the same again and get one more card.\nHigher or equal wins the second bet, and the first comes back.\nOr take back half your bet. Going to war is the better choice.",
            ["paigow"] = "You get seven cards and make two hands of them: five and two.\nThe five must beat the two. House way does it for you.\nBoth beat the dealer: you win, less 5%. Only one does: nobody wins.\nEqual hands go to the dealer. The joker is an ace,\nor it completes a straight or a flush.",
            ["race"] = "Six horses, two times round.\nWin: your horse comes in first.\nFirst two: your two horses come in first and second, in any order.\nThe board shows what each bet pays. Rare ones pay more.",
            ["ultimate"] = "You play your best five of seven cards against the dealer.\nAnte and blind are equal bets. Raise once: 4x or 3x before the flop,\n2x after it, 1x at the end.\nThe blind pays extra from a straight on. Trips pays for your hand alone.",
            ["baccarat"] = "Bet on the player, the banker or a tie.\nThe hand closest to 9 wins. Tens and pictures count 0;\nof a sum like 15 only the 5 counts.\nThe third card follows fixed rules. You only choose the bet.",
            ["roulette"] = "Put chips on numbers or groups of numbers, then spin.\nThe fewer numbers a bet covers, the more it pays.\nPoint at a place on the table to see what it is.",
            ["craps"] = "Pass line: 7 or 11 on the first roll wins, 2, 3 or 12 loses.\nAny other number is the point: roll it again before a 7.\nDon't pass is the other way round.\nPoint at a bet to see what it is.",
            ["poker"] = "Texas Hold'em: two cards are yours, five are for everybody.\nThe best five cards win the pot, or you win when all others fold.\nCheck, call, raise or fold in every round of betting.",
            ["moneywheel"] = "Bet on a symbol, then the wheel turns.\nWhere the pointer stops, that symbol wins.\nRare symbols pay more and come less often.",
            ["slot"] = "Choose the coin and the bet, then spin.\nThe page \"Pays\" shows every symbol, what it pays\nand what starts the special games.",
            ["keno"] = "Mark your numbers, then the draw begins.\nThe more of your numbers come, the more you win.\nThe table beside it shows the pays for your number of marks.",
            ["bingo"] = "Buy a card, then balls are drawn.\nA full line on your card is a bingo.",
            ["scoundrel"] = "A dungeon made of a deck of cards.\nClubs and spades are monsters, diamonds weapons, hearts potions.\nDeal with three of the four cards of a room, the last one stays.\nA weapon that was used only hits weaker monsters after that.",
            ["pazaak"] = "Get closer to 20 than the other player. Three sets win the match.\nEvery turn draws a card. Then you may play one of your four hand cards,\nend the turn or stand.\nOver 20 at the end of your turn loses the set.",
        };
        public static void Draw(Ui ui, Station s) { ui.Navigate(); ui.Modal(.5f); if (s == null) return; float cx = ui.W / 2, cy = ui.H / 2; ui.Panel(cx - 480, cy - 270, 960, 600); ui.Panel(cx - 480, cy - 270, 960, 600); /* twice: the writing on the felt must not shine through */ ui.Center(s.Title, cx, cy - 212, 48, Pal.Gold, Face.Serif); if (s.Info != null) ui.Center(s.Info, cx, cy - 164, 23, Pal.Dim, Face.Text, 880); ui.Paragraph(Text.TryGetValue(s.Plot.kind, out var t) ? t : "", cx - 430, cy - 116, 860, 27); }
    }
}
