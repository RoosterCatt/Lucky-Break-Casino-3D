using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Lbc
{
    /// <summary>Everything a key can do. The game asks Keys.Down(Act.Jump), never for a key of its own.</summary>
    public enum Act
    {
        None,
        Forward, Back, Left, Right, Sprint, Jump, Crouch, Stroll,
        Use, Answer1, Answer2, Answer3, Answer4, Talk, SeatAnswer1, SeatAnswer2, SeatAnswer3, SeatAnswer4, Push, Dodge, Wave,
        Map, Bag, Journal, Hat, LookBack, LookAround, Word,
        Deal, StandUp, Repeat, Clear, Double, Undo, View, Rules, Borrow, Chip1, Chip2, Chip3, Chip4, Chip5, Chip6, Chip7, Chip8,
        Card1, Card2, Card3, Card4, Fold,
        BjStand, BjDouble, BjSplit, BjSurrender, BjInsurance, BjCount,
        Raise, HalfPot, Pot, AllIn, Raise1, Raise2, Raise3, Raise4, UltimatePays,
        SlotPays, SlotCoin, SlotLess, SlotMore, SlotMax, QuickPick, NewCard,
        SideDeck, PzStand, PzMinus, PzSecond, PzSecondMinus, PzCancel, BareHands, AvoidRoom,
        Phone, CamForward, CamBack, CamLeft, CamRight, TurnLeft, TurnRight, Closer, Farther, Pause, Speed1, Speed2, Speed3, OnFoot,
        Games, Staff, House, Adverts, Books, Goals, Words, NextProblem, Cameras, Security, PlaceTurn, PlaceMode, SkipStep,
        Confirm, PayBack,
        Menu, QuickSave, QuickLoad, HideScreen, FullScreen, Picture, Chat, Speak, Team, Signal
    }

    /// <summary>The player's keys: two for every action, changeable, kept in Saves\keys.json.</summary>
    public static class Keys
    {
        /// <summary>Situations. Two actions may share a key when they never meet in one.</summary>
        [Flags] public enum On { Foot = 1, OwnerFoot = 2, Bet = 4, Blackjack = 8, Holdem = 16, Ultimate = 32, Slot = 64, Lounge = 128, Pazaak = 256, Scoundrel = 512, Owner = 1024, Dialog = 2048, /* somebody asks the player something at a table */ SeatTalk = 4096, Tables = SeatTalk | Bet | Blackjack | Holdem | Ultimate | Slot | Lounge | Pazaak | Scoundrel, Walking = Foot | OwnerFoot, All = 8191 }
        public sealed class Def
        {
            public Act Act; public string Group, Name; public On On; public KeyCode[] Standard; public readonly KeyCode[] Now = new KeyCode[2];
            /// <summary>Can not be left without a key.</summary>
            public bool Must;
            /// <summary>Nothing in the game uses it yet: not on the page. Whoever builds the feature calls Keys.Ready(act).</summary>
            public bool Later;
        }
        public static readonly List<Def> All = new List<Def>(); private static readonly Dictionary<Act, Def> _by = new Dictionary<Act, Def>(); public static readonly List<string> Groups = new List<string>();
        private static string _path;
        /// <summary>Goes up with every change, for pictures that show key names.</summary>
        public static int Version { get; private set; }

        private static Def Add(string group, Act a, string name, On on, KeyCode k1 = KeyCode.None, KeyCode k2 = KeyCode.None, bool must = false, bool later = false)
        {
            var d = new Def { Act = a, Group = group, Name = name, On = on, Standard = new[] { k1, k2 }, Must = must, Later = later }; d.Now[0] = k1; d.Now[1] = k2; All.Add(d); _by[a] = d; if (!Groups.Contains(group)) Groups.Add(group); return d;
        }
        static Keys()
        {
            string g = "Walking"; var w = On.Walking;
            Add(g, Act.Forward, "Forward", w, KeyCode.W, KeyCode.UpArrow, true); Add(g, Act.Back, "Back", w, KeyCode.S, KeyCode.DownArrow); Add(g, Act.Left, "Left", w, KeyCode.A, KeyCode.LeftArrow); Add(g, Act.Right, "Right", w, KeyCode.D, KeyCode.RightArrow);
            Add(g, Act.Sprint, "Sprint", w, KeyCode.LeftShift); Add(g, Act.Jump, "Jump and climb", w, KeyCode.Space); Add(g, Act.Crouch, "Crouch", w, KeyCode.LeftControl); Add(g, Act.Stroll, "Walk slowly", w, KeyCode.LeftAlt);
            g = "People"; Add(g, Act.Use, "Use, sit, talk", On.Foot | On.OwnerFoot, KeyCode.E, KeyCode.None, true); for (int i = 0; i < 4; i++) Add(g, Act.Answer1 + i, "Answer " + (i + 1), On.Foot | On.Dialog, KeyCode.Alpha1 + i, KeyCode.Keypad1 + i);
            Add(g, Act.Talk, "Talk, when a seat is near too", On.Foot, KeyCode.T); for (int i = 0; i < 4; i++) Add(g, Act.SeatAnswer1 + i, "Answer " + (i + 1) + " at a table", On.SeatTalk, KeyCode.Alpha1 + i, KeyCode.Keypad1 + i);
            Add(g, Act.Push, "Push (a chair while running)", On.Foot, KeyCode.Mouse0); Add(g, Act.Dodge, "Dodge", On.Foot, KeyCode.Q, KeyCode.None, false, true); Add(g, Act.Wave, "Gestures with friends", On.Foot, KeyCode.G, KeyCode.None, false, false);
            g = "On the floor"; Add(g, Act.Map, "Map", On.Foot, KeyCode.M); Add(g, Act.Bag, "Wallet and bag", On.Foot, KeyCode.Tab); Add(g, Act.Journal, "Journal", On.Foot, KeyCode.J, KeyCode.None, false, true); Add(g, Act.Hat, "Hat and glasses on or off", On.Foot, KeyCode.H, KeyCode.None, false, true); Add(g, Act.Word, "A quiet word with staff", On.Foot, KeyCode.B); Add(g, Act.LookBack, "Look behind you", w, KeyCode.C); Add(g, Act.LookAround, "Look around (hold)", On.Foot | On.Tables, KeyCode.Mouse2, KeyCode.Y);
            g = "Tables"; var t = On.Tables; Add(g, Act.Deal, "Play or deal", t, KeyCode.Space, KeyCode.None, true); Add(g, Act.StandUp, "Stand up", t, KeyCode.Escape, KeyCode.Backspace); Add(g, Act.Repeat, "Repeat bet", On.Bet | On.Blackjack | On.Ultimate, KeyCode.R); Add(g, Act.Clear, "Clear bets", On.Bet | On.Lounge, KeyCode.C); Add(g, Act.Double, "Double bets", On.Bet, KeyCode.X); Add(g, Act.Undo, "Undo", On.Bet, KeyCode.Z); Add(g, Act.View, "Other view", t, KeyCode.W); Add(g, Act.Rules, "Rules", t, KeyCode.I); Add(g, Act.Borrow, "Borrow", t | On.Dialog, KeyCode.B);
            for (int i = 0; i < 8; i++) Add(g, Act.Chip1 + i, "Chip or stake " + (i + 1), On.Bet | On.Lounge, KeyCode.Alpha1 + i, KeyCode.Keypad1 + i);
            g = "Single games"; Add(g, Act.BjStand, "Blackjack: stand", On.Blackjack, KeyCode.S); Add(g, Act.BjDouble, "Blackjack: double", On.Blackjack, KeyCode.D); Add(g, Act.BjSplit, "Blackjack: split", On.Blackjack, KeyCode.P); Add(g, Act.BjSurrender, "Blackjack: surrender", On.Blackjack, KeyCode.U); Add(g, Act.BjInsurance, "Blackjack: insurance", On.Blackjack, KeyCode.N); Add(g, Act.BjCount, "Blackjack: count helper", On.Blackjack | On.Bet, KeyCode.K);
            Add(g, Act.Raise, "Hold'em: raise", On.Holdem, KeyCode.R); Add(g, Act.Fold, "Poker: fold", On.Holdem | On.Ultimate, KeyCode.F); Add(g, Act.HalfPot, "Hold'em: half pot", On.Holdem, KeyCode.H); Add(g, Act.Pot, "Hold'em: pot", On.Holdem, KeyCode.P); Add(g, Act.AllIn, "Hold'em: all in", On.Holdem, KeyCode.A);
            for (int i = 0; i < 4; i++) Add(g, Act.Raise1 + i, "Ultimate: raise " + (i + 1) + "x", On.Ultimate, KeyCode.Alpha1 + i, KeyCode.Keypad1 + i); Add(g, Act.UltimatePays, "Ultimate: pays", On.Ultimate | On.Bet, KeyCode.T);
            Add(g, Act.SlotPays, "Slots: pays", On.Slot, KeyCode.P); Add(g, Act.SlotCoin, "Slots: coin", On.Slot, KeyCode.C); Add(g, Act.SlotLess, "Slots: bet less", On.Slot, KeyCode.A); Add(g, Act.SlotMore, "Slots: bet more", On.Slot, KeyCode.D); Add(g, Act.SlotMax, "Slots: highest bet", On.Slot, KeyCode.M); Add(g, Act.QuickPick, "Keno: quick pick", On.Lounge, KeyCode.Q); Add(g, Act.NewCard, "Bingo: new card", On.Lounge, KeyCode.N);
            for (int i = 0; i < 4; i++) Add(g, Act.Card1 + i, "Card " + (i + 1) + " (slots, Pazaak, Scoundrel)", On.Slot | On.Pazaak | On.Scoundrel, KeyCode.Alpha1 + i, KeyCode.Keypad1 + i);
            Add(g, Act.SideDeck, "Pazaak: side deck", On.Pazaak | On.Bet, KeyCode.D); Add(g, Act.PzStand, "Pazaak: stand", On.Pazaak, KeyCode.S); Add(g, Act.PzMinus, "Pazaak: play as minus", On.Pazaak, KeyCode.F); Add(g, Act.PzSecond, "Pazaak: second value", On.Pazaak, KeyCode.G); Add(g, Act.PzSecondMinus, "Pazaak: second as minus", On.Pazaak, KeyCode.H); Add(g, Act.PzCancel, "Pazaak: cancel", On.Pazaak, KeyCode.C); Add(g, Act.BareHands, "Scoundrel: bare hands", On.Scoundrel, KeyCode.F); Add(g, Act.AvoidRoom, "Scoundrel: avoid room", On.Scoundrel, KeyCode.Q);
            g = "Owner"; var o = On.Owner; Add(g, Act.Phone, "Phone", o | On.OwnerFoot, KeyCode.Tab); Add(g, Act.CamForward, "Camera forward", o, KeyCode.W, KeyCode.UpArrow); Add(g, Act.CamBack, "Camera back", o, KeyCode.S, KeyCode.DownArrow); Add(g, Act.CamLeft, "Camera left", o, KeyCode.A, KeyCode.LeftArrow); Add(g, Act.CamRight, "Camera right", o, KeyCode.D, KeyCode.RightArrow); Add(g, Act.TurnLeft, "Turn left", o, KeyCode.Q); Add(g, Act.TurnRight, "Turn right", o, KeyCode.E); Add(g, Act.Closer, "Closer (also mouse wheel)", o, KeyCode.PageUp); Add(g, Act.Farther, "Farther (also mouse wheel)", o, KeyCode.PageDown);
            Add(g, Act.Pause, "Pause", o, KeyCode.P, KeyCode.Space); for (int i = 0; i < 3; i++) Add(g, Act.Speed1 + i, "Speed " + (1 << i) + "x", o, KeyCode.Alpha1 + i, KeyCode.Keypad1 + i); Add(g, Act.OnFoot, "Walk through the house", o | On.OwnerFoot, KeyCode.G);
            Add(g, Act.Games, "Games", o, KeyCode.T); Add(g, Act.Staff, "Staff", o, KeyCode.F); Add(g, Act.House, "House", o, KeyCode.H); Add(g, Act.Adverts, "Adverts", o, KeyCode.V); Add(g, Act.Books, "Books", o, KeyCode.B); Add(g, Act.Goals, "Goals", o, KeyCode.J); Add(g, Act.Words, "Words", o, KeyCode.L); Add(g, Act.NextProblem, "Next problem", o, KeyCode.N); Add(g, Act.Cameras, "Cameras of the house", o, KeyCode.C, KeyCode.None, false, true); Add(g, Act.Security, "Security", o, KeyCode.K, KeyCode.None, false, true);
            Add(g, Act.PlaceTurn, "Turn what you hold", o | On.OwnerFoot, KeyCode.R); Add(g, Act.PlaceMode, "Build mode", o | On.OwnerFoot, KeyCode.Z); Add(g, Act.SkipStep, "Tutorial: next step", o | On.OwnerFoot, KeyCode.X);
            g = "Everywhere"; Add(g, Act.Menu, "Menu, back", On.All, KeyCode.Escape, KeyCode.None, true); Add(g, Act.Confirm, "OK, next", On.Owner | On.Dialog, KeyCode.Return, KeyCode.KeypadEnter); Add(g, Act.PayBack, "Pay back at the cashier", On.Dialog, KeyCode.P); Add(g, Act.QuickSave, "Quick save", On.All, KeyCode.F5); Add(g, Act.QuickLoad, "Load the quick save", On.All, KeyCode.F9); Add(g, Act.HideScreen, "Hide the interface", On.All, KeyCode.F10); Add(g, Act.FullScreen, "Full screen or window", On.All, KeyCode.F11); Add(g, Act.Picture, "Take a picture", On.All, KeyCode.F12);
            Add(g, Act.Chat, "Chat with friends", On.Foot | On.Tables, KeyCode.Return, KeyCode.None, false, false); Add(g, Act.Team, "Shared money with friends", On.Foot | On.Tables, KeyCode.O); Add(g, Act.Signal, "Signal to friends (hold)", On.Foot | On.Tables, KeyCode.L); Add(g, Act.Speak, "Speak to friends (hold)", On.Foot | On.Tables | On.Dialog, KeyCode.V, KeyCode.Mouse3);
        }

        public static Def Of(Act a) => _by[a];
        /// <summary>A feature behind this action exists now: it shows on the page "Keys".</summary>
        public static void Ready(params Act[] acts) { foreach (var a in acts) _by[a].Later = false; }

        // ---- asking

        /// <summary>The page "Keys" is waiting for a key: nothing else may react to it.</summary>
        public static bool Listening; /// <summary>The menu lies over a room that goes on (friends): the player in it stands still.</summary>
        public static bool Shut;
        /// <summary>A name is being typed: letters and digits are letters now.</summary>
        public static bool Typing;
        private static bool Works(KeyCode k) => k != KeyCode.None && !(Typing && ((int)k >= 32 && (int)k <= 126 || k == KeyCode.Backspace || k >= KeyCode.Keypad0 && k <= KeyCode.KeypadPlus));
        /// <summary>Somebody waits for an answer at the table, in this picture or the one before: the keys of the answers belong to the answers, not to the chips.</summary>
        public static int AnswerAt = -9; private static bool Answers(Act a) => a >= Act.SeatAnswer1 && a <= Act.SeatAnswer4; /* while the wheel of signals is open the numbers belong to it */ public static int WheelAt = -9; private static bool Taken(KeyCode k) { if (Time.frameCount - WheelAt <= 1 && (k >= KeyCode.Alpha0 && k <= KeyCode.Alpha9 || k >= KeyCode.Keypad0 && k <= KeyCode.Keypad9)) return true; if (k == KeyCode.None || Time.frameCount - AnswerAt > 1) return false; for (var a = Act.SeatAnswer1; a <= Act.SeatAnswer4; a++) { var n = _by[a].Now; if (n[0] == k || n[1] == k) return true; } return false; }
        public static bool Down(Act a) { if (a == Act.None || Listening || Shut || Ui.Typing) return false; var k = _by[a].Now; bool mine = Answers(a) || a == Act.Menu; return Works(k[0]) && Ui.Pressed(k[0]) && (mine || !Taken(k[0])) || Works(k[1]) && Ui.Pressed(k[1]) && (mine || !Taken(k[1])); }
        public static bool Held(Act a) { if (a == Act.None || Listening || Shut || Ui.Typing) return false; var k = _by[a].Now; return Works(k[0]) && Ui.Held(k[0]) || Works(k[1]) && Ui.Held(k[1]); }
        private static float One(Act plus, Act minus) => (Held(plus) ? 1 : 0) - (Held(minus) ? 1 : 0);
        /// <summary>Direction of the walking keys: x right, z forward, not longer than 1.</summary>
        public static Vector3 Walk() => new Vector3(One(Act.Right, Act.Left), 0, One(Act.Forward, Act.Back)).normalized;
        public static Vector3 Camera() => new Vector3(One(Act.CamRight, Act.CamLeft), 0, One(Act.CamForward, Act.CamBack)).normalized;
        public static Vector2 RobotLook; /// <summary>How far the mouse turned the head in this frame, in degrees: x to the right, y down.</summary>
        /* the mouse chooses on the wheel instead of turning the head */ public static bool Wheel; public static Vector2 Look() => Wheel ? Vector2.zero : Mouse(); public static Vector2 Mouse() { if (Shut || Ui.Typing) return Vector2.zero; if (Ui.Robot) return RobotLook; if (GameRoot.Testing) return Vector2.zero; float s = 1.7f * Options.Mouse; return new Vector2(Input.GetAxisRaw("Mouse X") * s, Input.GetAxisRaw("Mouse Y") * s * (Options.FlipMouse ? 1 : -1)); }

        /// <summary>The pointer of Windows: it is put away while the mouse turns the head at a table, and lies at the old place afterwards.</summary>
        [StructLayout(LayoutKind.Sequential)] public struct Spot { public int X, Y; } [DllImport("user32")] private static extern bool GetCursorPos(out Spot at); [DllImport("user32")] private static extern bool SetCursorPos(int x, int y); public static void PointerAt(out Spot at) { at = default; if (Windows) GetCursorPos(out at); } public static void PointerTo(Spot at) { if (Windows) SetCursorPos(at.X, at.Y); }
        /// <summary>False on Linux: nothing of Windows may be called there.</summary>
        public static readonly bool Windows = System.IO.Path.DirectorySeparatorChar == '\\' && System.Environment.GetEnvironmentVariable("LBC_AS_LINUX") == null;

        // ---- names

        /// <summary>What is printed on the key of this action, "" when it has none.</summary>
        public static string Name(Act a) { if (a == Act.None) return ""; var k = _by[a].Now; return Name(k[0] != KeyCode.None ? k[0] : k[1]); }
        public static string Name(KeyCode k)
        {
            if (k == KeyCode.None) return ""; if (k >= KeyCode.Alpha0 && k <= KeyCode.Alpha9) return ((int)k - 48).ToString(); if (k >= KeyCode.Keypad0 && k <= KeyCode.Keypad9) return "Num " + (k - KeyCode.Keypad0);
            switch (k)
            {
                case KeyCode.Escape: return "Esc"; case KeyCode.Return: return "Enter"; case KeyCode.KeypadEnter: return "Num Enter"; case KeyCode.LeftShift: return "Shift"; case KeyCode.RightShift: return "Right Shift"; case KeyCode.LeftControl: return "Ctrl"; case KeyCode.RightControl: return "Right Ctrl"; case KeyCode.LeftAlt: return "Alt"; case KeyCode.RightAlt: case KeyCode.AltGr: return "Right Alt";
                case KeyCode.UpArrow: return "Up"; case KeyCode.DownArrow: return "Down"; case KeyCode.LeftArrow: return "Left"; case KeyCode.RightArrow: return "Right"; case KeyCode.PageUp: return "Page Up"; case KeyCode.PageDown: return "Page Down"; case KeyCode.CapsLock: return "Caps Lock"; case KeyCode.Mouse0: return "Left mouse"; case KeyCode.Mouse1: return "Right mouse"; case KeyCode.Mouse2: return "Wheel click";
                case KeyCode.KeypadPlus: return "Num +"; case KeyCode.KeypadMinus: return "Num -"; case KeyCode.KeypadMultiply: return "Num *"; case KeyCode.KeypadDivide: return "Num /"; case KeyCode.KeypadPeriod: return "Num .";
            }
            if (k >= KeyCode.Mouse3 && k <= KeyCode.Mouse6) return "Mouse " + (k - KeyCode.Mouse0 + 1); return Printed(k) ?? k.ToString();
        }
        // Unity counts keys by their place on an American keyboard; the label must be what the player's own keyboard shows there.
        [DllImport("user32")] private static extern uint MapVirtualKeyW(uint code, uint kind);
        private static readonly Dictionary<KeyCode, string> _printed = new Dictionary<KeyCode, string>(); private static readonly string[] Rows = { "1234567890-=", "qwertyuiop[]", "asdfghjkl;'`", "\\zxcvbnm,./" }; private static readonly uint[] First = { 2, 16, 30, 43 };
        private static string Printed(KeyCode k)
        {
            if ((int)k < 33 || (int)k > 126) return null; if (!Windows) return ((char)k).ToString().ToUpperInvariant(); if (_printed.TryGetValue(k, out var had)) return had; string s = ((char)k).ToString().ToUpperInvariant();
            try { for (int r = 0; r < Rows.Length; r++) { int i = Rows[r].IndexOf((char)k); if (i < 0) continue; uint c = MapVirtualKeyW(MapVirtualKeyW(First[r] + (uint)i, 1), 2) & 0x7FFFFFFF; if (c > 32) s = ((char)c).ToString().ToUpperInvariant(); } } catch { }
            return _printed[k] = s;
        }

        // ---- changing

        private static bool Friends(Act a, Act b) => a == Act.Menu && b == Act.StandUp || a == Act.StandUp && b == Act.Menu || Answers(a) != Answers(b); // Escape first stands up, then opens the menu; an answer at a table goes before the chips
        /// <summary>Other actions that would react to this key in the same situation.</summary>
        public static List<Def> Clashes(Act a, KeyCode k) { var me = _by[a]; return k == KeyCode.None ? new List<Def>() : All.Where(d => d != me && (d.On & me.On) != 0 && (d.Now[0] == k || d.Now[1] == k) && !Friends(a, d.Act)).ToList(); }
        public static bool Clashing(Def d) => Clashes(d.Act, d.Now[0]).Count > 0 || Clashes(d.Act, d.Now[1]).Count > 0;
        /// <summary>The left and right mouse button do everything else in the game; only pushing may use them.</summary>
        public static bool Allowed(Act a, KeyCode k) => k != KeyCode.Mouse0 && k != KeyCode.Mouse1 || a == Act.Push;
        public static void Set(Act a, int slot, KeyCode k) { var n = _by[a].Now; if (k != KeyCode.None && n[1 - slot] == k) n[1 - slot] = KeyCode.None; n[slot] = k; Save(); }
        /// <summary>Takes the key away from the others; they get the key that was here before, if they had none left.</summary>
        public static void Swap(Act a, int slot, KeyCode k) { var before = _by[a].Now[slot]; foreach (var d in Clashes(a, k)) for (int i = 0; i < 2; i++) if (d.Now[i] == k) d.Now[i] = Clashes(d.Act, before).All(x => x.Act == a) && Allowed(d.Act, before) ? before : KeyCode.None; Set(a, slot, k); foreach (var d in All) if (d.Must && d.Now[0] == KeyCode.None && d.Now[1] == KeyCode.None) Back(d); Save(); }
        private static void Back(Def d) { for (int i = 0; i < 2; i++) if (Clashes(d.Act, d.Standard[i]).Count == 0) d.Now[i] = d.Standard[i]; if (d.Now[0] == KeyCode.None && d.Now[1] == KeyCode.None) { foreach (var x in Clashes(d.Act, d.Standard[0])) for (int i = 0; i < 2; i++) if (x.Now[i] == d.Standard[0]) x.Now[i] = KeyCode.None; d.Now[0] = d.Standard[0]; } }
        /// <summary>Takes a key away. False when it is the last one of an important action.</summary>
        public static bool Remove(Act a, int slot) { var d = _by[a]; if (d.Must && d.Now[1 - slot] == KeyCode.None) return false; d.Now[slot] = KeyCode.None; Save(); return true; }
        public static void Reset(string group = null) { foreach (var d in All) if (group == null || d.Group == group) { d.Now[0] = d.Standard[0]; d.Now[1] = d.Standard[1]; } Save(); }

        private static readonly KeyCode[] Possible = Enum.GetValues(typeof(KeyCode)).Cast<KeyCode>().Where(k => k > KeyCode.None && k <= KeyCode.Mouse6).Distinct().ToArray();
        /// <summary>The key that went down in this frame, for the page "Keys".</summary>
        public static KeyCode Caught() { if (Ui.Robot) return Ui.RobotKey; if (!Input.anyKeyDown) return KeyCode.None; foreach (var k in Possible) if (Input.GetKeyDown(k)) return k; return KeyCode.None; }

        // ---- the file

        public static void Load(string path)
        {
            _path = null; Reset(); _path = path; var f = SaveFile.Read(path); if (f == null) return; var known = new HashSet<Act>(); for (int i = 0; i < 4; i++) { string id = (Act.SeatAnswer1 + i).ToString(); if (f.TryGetValue(id, out string old) && old.StartsWith("F" + (i + 1) + ",")) f[id] = KeyCode.Alpha1 + i + "," + (KeyCode.Keypad1 + i); /* they were F1 to F4 until 2026-12-26 */ }
            if (!f.ContainsKey(nameof(Act.Speak))) foreach (string id in new[] { nameof(Act.LookBack), nameof(Act.View) }) if (f.TryGetValue(id, out string v) && v == "V,None") f.Remove(id); // V is for speaking since 3D-12
            foreach (var d in All) if (f.TryGetValue(d.Act.ToString(), out string s)) { var p = s.Split(','); for (int i = 0; i < 2; i++) { d.Now[i] = i < p.Length && Enum.TryParse<KeyCode>(p[i], out var k) && Enum.IsDefined(typeof(KeyCode), k) && Allowed(d.Act, k) ? k : KeyCode.None; } if (!d.Must || d.Now[0] != KeyCode.None || d.Now[1] != KeyCode.None) known.Add(d.Act); }
            foreach (var d in All) if (!known.Contains(d.Act)) { d.Now[0] = d.Now[1] = KeyCode.None; if (d.Must) Back(d); else for (int i = 0; i < 2; i++) if (Clashes(d.Act, d.Standard[i]).Count == 0) d.Now[i] = d.Standard[i]; } // new in this version: only free keys
            Version++;
        }
        private static void Save() { Version++; if (_path == null) return; var f = new SaveFile("keys"); foreach (var d in All) f[d.Act.ToString()] = d.Now[0] + "," + d.Now[1]; f.Write(_path); }
    }
}
