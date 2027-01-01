using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using Casino.Net;
using UnityEngine;

namespace Lbc
{
    /// <summary>All that is drawn for playing together: the menu page, names over the heads, chat, gestures, the list of players.</summary>
    public static class FriendsUi
    {
        [Serializable] private class Data { public string address = "", port = "27315"; public string[] name = new string[8]; public int[] look = new int[8]; }
        private static Data _d; private static string File_ => Path.Combine(Session.Folder, "friends.json"); private static string _password = "", _error = "", _page = ""; private static int _who = 1; private static float _copied; private static List<(string kind, string address)> _mine;
        private static void Load() { if (_d != null) return; Friends.Prepare(); _d = new Data(); try { if (File.Exists(File_)) _d = JsonUtility.FromJson<Data>(File.ReadAllText(File_)) ?? _d; } catch { } if (_d.name == null || _d.name.Length < 8) _d.name = new string[8]; if (_d.look == null || _d.look.Length < 8) _d.look = new int[8]; _who = Session.Player?.Id ?? 1; }
        private static void Keep() { try { File.WriteAllText(File_, JsonUtility.ToJson(_d)); } catch { } }
        public static void Page(string page) { Load(); _open = page != ""; _page = page == "friends" ? "" : page; _error = ""; }

        // ---- writing

        private static string _field; /// <summary>For tests: letters as if typed.</summary>
        public static string RobotText = "";
        private static string Read(string s, int most)
        {
            string typed = Ui.Robot || GameRoot.Testing ? RobotText : Input.inputString; RobotText = ""; if (!GameRoot.Testing && (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl))) { typed = Input.GetKeyDown(KeyCode.V) ? (GUIUtility.systemCopyBuffer ?? "").Trim() : ""; }
            foreach (char c in typed) if (c == '\b') { if (s.Length > 0) s = s.Substring(0, s.Length - 1); } else if (!char.IsControl(c) && s.Length < most) s += c; return s;
        }
        private static string Field(Ui ui, string id, string label, string value, float x, float y, float w, int most, bool secret = false)
        {
            bool on = _field == id, over = ui.Hover(x, y + 30, w, 54); ui.Text(label, x, y, 21, Pal.Dim); ui.Round(x, y + 30, w, 54, 12, new Color(.1f, .08f, .07f, .95f)); ui.Outline(x, y + 30, w, 54, 12, on ? Pal.Gold : over ? Pal.Cream : Pal.GoldDark); if (ui.Clicked) { if (over) _field = id; else if (on) _field = null; }
            if (on) { value = Read(value, most); Ui.Typing = true; } string show = secret ? new string('*', value.Length) : value; ui.Text(show + (on && Time.unscaledTime % 1 < .55f ? "|" : ""), x + 16, y + 41, 27, Pal.Cream); return value;
        }

        // ---- the menu page

        /// <summary>Draws the page "Play with friends". Call it while Open.</summary>
        public static void Menu(Ui ui) { if (Page_(ui)) { _open = false; Friends.Why = ""; } }
        private static bool Page_(Ui ui)
        {
            Load(); Ui.Typing = false; ui.Modal(.35f); float w = 1000, h = 700, x = ui.W / 2 - w / 2, y = ui.H / 2 - h / 2 + 20, cx = ui.W / 2; ui.Panel(x, y, w, h); ui.Center("Play with friends", cx, y + 52, 46, Pal.Gold, Face.Serif);
            if (Friends.Why != "") { _error = Friends.Why; Friends.Why = ""; _open = true; } if (Friends.On) return Waiting(ui, cx, y, h);
            if (_page == "") { ui.Center("One of you opens the house, the others walk in. Up to eight players. Everybody plays with their own money, or the host switches the shared money on.", cx, y + 118, 24, Pal.Dim, Face.Text, 880); if (ui.Button(x + 60, y + 190, 420, 130, "Open my house", true, KeyCode.H, true, "Friends come to me")) { _page = "host"; _error = ""; _mine = null; } if (ui.Button(x + 520, y + 190, 420, 130, "Visit a friend", true, KeyCode.J, true, "I have an address")) { _page = "join"; _error = ""; } if (_error != "") ui.Center(_error, cx, y + 400, 30, Pal.Lose, Face.Bold, 880); if (ui.Button(cx - 100, y + h - 84, 200, 56, "Back", true, KeyCode.Escape)) return true; return false; }

            // who am I
            ui.Text("Your money comes from", x + 60, y + 96, 21, Pal.Dim); float px = x + 60; foreach (var p in Session.Players) { bool me = p.Id == _who; if (ui.Button(px, y + 126, 210, 58, p.Name, true, KeyCode.None, me, Session.Money(p.Wallet.Balance))) _who = p.Id; px += 223; } int k = Mathf.Clamp(_who, 0, 7); if (string.IsNullOrEmpty(_d.name[k]) && _field != "name") foreach (var p in Session.Players) if (p.Id == _who) _d.name[k] = p.Name;
            _d.name[k] = Field(ui, "name", "Name over your head", _d.name[k] ?? "", x + 60, y + 206, 420, NetRules.NameLength); int n = Person.Guests.Length; ui.Text("You look like", x + 520, y + 206, 21, Pal.Dim); if (ui.Button(x + 520, y + 236, 54, 54, "<")) _d.look[k] = (_d.look[k] + n - 1) % n; ui.Center((_d.look[k] % n < Person.Men.Length ? "Man " + (_d.look[k] % n + 1) : "Woman " + (_d.look[k] % n - Person.Men.Length + 1)), x + 654, y + 263, 27, Pal.Cream); if (ui.Button(x + 734, y + 236, 54, 54, ">")) _d.look[k] = (_d.look[k] + 1) % n;
            bool host = _page == "host"; if (!host) _d.address = Field(ui, "address", "Address of your friend", _d.address, x + 60, y + 306, 420, 80); _password = Field(ui, "password", host ? "Password, if you want one" : "Password, if there is one", _password, host ? x + 60 : x + 520, y + 306, host ? 420 : 250, NetRules.PasswordLength, true); _d.port = Field(ui, "port", "Port", _d.port, host ? x + 520 : x + 790, y + 306, 150, 5);
            if (host)
            {
                if (_mine == null) _mine = Friends.Addresses(); ui.Text(_mine.Count == 0 ? "No network found on this computer" : "Your friends need one of these addresses", x + 60, y + 408, 21, Pal.Dim); float ax = x + 60; for (int i = 0; i < _mine.Count && i < 3; i++) { var a = _mine[i]; if (ui.Button(ax, y + 438, 284, 62, a.address, true, KeyCode.None, a.kind == "Hamachi", a.kind == "Hamachi" ? "Hamachi, click to copy" : a.kind == "Same house" ? "Same house, click to copy" : "Other network, click to copy") && !GameRoot.Testing) { GUIUtility.systemCopyBuffer = a.address; _copied = Time.unscaledTime + 2; } ax += 298; } if (_copied > Time.unscaledTime) ui.Center("Copied", cx, y + 520, 24, Pal.Win);
                ui.Center("The first time, Windows asks about its firewall. Choose Allow, or nobody can come in.", cx, y + 548, 23, Pal.Gold, Face.Text, 880);
            }
            else ui.Center("With Hamachi: both start it, join the same network there, and you type the address that begins with 25.", cx, y + 452, 23, Pal.Dim, Face.Text, 880);
            if (_error != "") ui.Center(_error, cx, y + (host ? 582 : 520), 27, Pal.Lose, Face.Bold, 900); bool port = int.TryParse(_d.port, out int pn) && pn > 0 && pn < 65536, named = Text.Clean(_d.name[k] ?? "", NetRules.NameLength) != "";
            if (ui.Button(cx - 330, y + h - 88, 420, 64, host ? "Open the house" : "Walk in", port && named && (host || _d.address.Trim() != ""), KeyCode.Return, true)) { Keep(); _field = null; Session.Choose(_who); _error = ""; if (host) _error = Friends.Open(_d.name[k], _d.look[k], _password, pn, GameRoot.Testing ? IPAddress.Loopback : null) ?? ""; else Friends.Join(_d.address, pn, _password, _d.name[k], _d.look[k]); }
            if (ui.Button(cx + 110, y + h - 88, 220, 64, "Back", true, KeyCode.Escape)) { Keep(); _page = ""; _error = ""; _field = null; } Ui.Typing = false; return false; // the letters have no meaning on this page; Escape and Enter always work
        }
        private static bool Waiting(Ui ui, float cx, float y, float h) { ui.Center(Friends.Hosting ? "Opening the house" : Friends.Me.State == ClientState.Joining ? "Somebody opens the door" : "Looking for " + _d.address, cx, y + 260, 34, Pal.Cream); ui.Center(new string('.', 1 + (int)(Time.unscaledTime * 3) % 3), cx, y + 310, 50, Pal.Gold); if (ui.Button(cx - 110, y + h - 88, 220, 64, "Stop", true, KeyCode.Escape)) { Friends.Stop(); _error = ""; } return false; }

        // ---- in the casino

        /// <summary>All keys of playing together stand here (later: Core\Keys.cs).</summary>
        /// <summary>The page is open in the main menu. The menu needs only a button that sets this and the call of Menu.</summary>
        public static bool Open { get => _open || Friends.Why != ""; set { _open = value; _page = ""; _error = ""; } } private static bool _open;
        private sealed class Said { public int Who; public string Name, Text; public float At; }
        private static readonly List<Said> _log = new List<Said>(); private static readonly Dictionary<int, Said> _bubble = new Dictionary<int, Said>(); private static bool _chat, _hands; private static string _line = ""; private static readonly Dictionary<int, string> _known = new Dictionary<int, string>(); private static readonly List<int> _left = new List<int>();
        private static readonly (string name, int hand, Mood mood, float time)[] Moves = { ("Wave", 8, Mood.None, 0), ("Cheer", -1, Mood.Cheer, 2.5f), ("Clap", -1, Mood.Clap, 3), ("Point", 7, Mood.None, 0), ("Sigh", -1, Mood.Slump, 3), ("Cheers", 3, Mood.None, 0) };
        public static void Begin() { _log.Clear(); _bubble.Clear(); _known.Clear(); _chat = _hands = false; _line = ""; Ui.Typing = false; Signs.Begin(); }
        public static string LastSaid = ""; public static void Hear(int who, string text) { LastSaid = text; var s = new Said { Who = who, Name = Friends.NameOf(who), Text = text, At = Time.unscaledTime }; Add(s); _bubble[who] = s; if (Friends.Me != null && who != Friends.Me.Id) Sound.Play("button", null, .4f, 1.4f); }
        internal static void Tell(string name, string text) => Add(new Said { Name = name, Text = text, At = Time.unscaledTime }); private static void Add(Said s) { _log.Add(s); if (_log.Count > 60) _log.RemoveAt(0); }
        public static void People()
        {
            var me = Friends.Me; if (me == null) return; bool first = _known.Count == 0; foreach (var p in me.Players) if (!_known.ContainsKey(p.Id)) { _known[p.Id] = p.Name; if (!first && p.Id != me.Id) Add(new Said { Name = p.Name, Text = "walks in", At = Time.unscaledTime }); }
            _left.Clear(); foreach (var k in _known.Keys) { bool there = false; foreach (var p in me.Players) there |= p.Id == k; if (!there) _left.Add(k); } foreach (int k in _left) { Add(new Said { Name = _known[k], Text = "has left", At = Time.unscaledTime }); _known.Remove(k); }
        }
        public static void Say(string text) { Friends.Me?.Chat(text); GuestMob.Spoken(text); }
        public static void Gesture(int i) { var m = Moves[i]; Actors.Do(m.hand, m.mood, m.time); }

        public static double Cost;
        public static void Draw(Ui ui, float dt)
        {
            var me = Friends.Me; if (me == null || !(GameRoot.Mode is GuestMode g)) { if (_chat) { _chat = false; Ui.Typing = false; } return; } double from = Time.realtimeSinceStartupAsDouble; bool free = GameRoot.FreeCam == null;
            if (!g.Paused && !GuestMob.WholePage) Names(ui, me); if (me.State == ClientState.Lost) { ui.Panel(ui.W / 2 - 330, 150, 660, 96); ui.Center("The connection is lost", ui.W / 2, 184, 32, Pal.Lose); ui.Center("Trying to come back. Your place is kept for a minute.", ui.W / 2, 222, 22, Pal.Dim, Face.Text); }
            Log(ui, g); if (free) { Voice.Draw(ui); Signs.Draw(ui, g, dt, _chat || _hands); Keys(ui, g); if (g.Paused) People(ui, me); } Cost += (Time.realtimeSinceStartupAsDouble - from) * 1000;
        }
        private static bool Down(KeyCode k) => Ui.Robot ? Ui.RobotKey == k : Input.GetKeyDown(k);
        private static void Keys(Ui ui, GuestMode g)
        {
            if (_chat)
            {
                Ui.Typing = false; if (Down(KeyCode.Escape)) { _chat = false; _line = ""; Input.ResetInputAxes(); return; } if (Down(KeyCode.Return) || Down(KeyCode.KeypadEnter)) { if (_line.Trim() != "") Say(_line); _line = ""; _chat = false; return; }
                Ui.Typing = true; _line = Read(_line, NetRules.ChatLength); float w = 760, x = ui.W / 2 - w / 2, y = ui.H - 270; ui.Panel(x, y, w, 60); string s = _line; while (s.Length > 1 && Ui.Width(s, 26) > w - 190) s = s.Substring(1); ui.Text("Say", x + 20, y + 15, 24, Pal.Gold, 0, Face.Bold); ui.Text(s + (Time.unscaledTime % 1 < .55f ? "|" : ""), x + 80, y + 14, 26, Pal.Cream); return;
            }
            if (_hands)
            {
                Ui.Typing = false; int pick = -1; for (int i = 0; i < Moves.Length; i++) if (Down(KeyCode.Alpha1 + i)) pick = i; float w = Moves.Length * 130, x = ui.W / 2 - w / 2, y = ui.H - 290; ui.Panel(x - 14, y - 14, w + 28, 86); for (int i = 0; i < Moves.Length; i++) { ui.Round(x + i * 130 + 4, y, 122, 58, 12, new Color(.2f, .15f, .1f, .95f)); ui.Center((i + 1) + "  " + Moves[i].name, x + i * 130 + 65, y + 29, 24, Pal.Cream); }
                if (pick >= 0) { Gesture(pick); _hands = false; } else if (Lbc.Keys.Down(Act.Wave) || Down(KeyCode.Escape)) _hands = false; else Ui.Typing = true; return;
            }
            Ui.Typing = false; if (g.Paused) return; if (Lbc.Keys.Down(Act.Chat)) { _chat = true; Input.ResetInputAxes(); RobotText = Ui.Robot ? RobotText : ""; Ui.Typing = true; } else if (Lbc.Keys.Down(Act.Wave)) { _hands = true; Ui.Typing = true; }
        }
        private static void Log(Ui ui, GuestMode g)
        {
            bool page = GuestMob.PageOpen; /* the car and the car park have their own buttons down there */ float now = Time.unscaledTime, y = ui.H - (page ? 262 : g.At != null ? 300 : 96), x = 40; ui.Text(Lbc.Keys.Name(Act.Chat) + " write   " + (Options.VoiceMode == 1 && Lbc.Keys.Name(Act.Speak) != "" ? Lbc.Keys.Name(Act.Speak) + " speak   " : "") + Lbc.Keys.Name(Act.Wave) + " gestures   " + (page ? "" : Lbc.Keys.Name(Act.Signal) + " signals   " + Lbc.Keys.Name(Act.Team) + " shared money"), x - 10, page ? ui.H - 246 : g.At != null ? ui.H - 30 : ui.H - 70, 18, new Color(.9f, .85f, .75f, .45f));
            for (int i = _log.Count - 1, n = 0; i >= 0 && n < 6; i--, n++) { var s = _log[i]; float a = _chat ? 1 : Mathf.Clamp01(12 - (now - s.At)); if (a <= 0) break; string head = s.Name + (s.Who > 0 ? ": " : " "); float w = Ui.Width(head, 22, Face.Bold) + 7, t = Ui.Width(s.Text, 22); y -= 32; ui.Round(x - 10, y - 2, Mathf.Min(w + t + 22, 620), 31, 8, new Color(.04f, .03f, .02f, .55f * a)); ui.Text(head, x, y + 2, 22, Pal.A(s.Who > 0 ? Friends.ColourOf(s.Who) : Pal.Dim, a), 0, Face.Bold); string txt = s.Text; while (txt.Length > 4 && w + t > 600) { txt = txt.Substring(0, txt.Length - 4); t = Ui.Width(txt + "...", 22); if (w + t <= 600) txt += "..."; } ui.Text(txt, x + w, y + 2, 22, Pal.A(Pal.Cream, a)); }
        }
        private static void Names(Ui ui, NetClient me)
        {
            var cam = Stage.Cam; foreach (var a in Actors.All)
            {
                if (!a.Player || !a.P.Go.activeSelf) continue; var at = a.P.HeadAt + Vector3.up * .3f; var v = cam.WorldToViewportPoint(at); if (v.z < .3f || v.z > 26 || v.x < 0 || v.x > 1 || v.y < 0 || v.y > 1.05f || Hidden(cam.transform.position, at)) continue; float k = Mathf.Clamp(3.2f / v.z, .62f, 1.15f), al = Mathf.Clamp01((26 - v.z) / 8), x = v.x * ui.W, y = (1 - v.y) * ui.H; PlayerInfo info = null; for (int i = 0; i < me.Players.Count; i++) if (me.Players[i].Id == a.F.Id) info = me.Players[i];
                bool plate = Games.Holdem.Plated(a.F.Id); if (!plate) { string name = info != null && info.Away ? a.Name + " (away)" : a.Name; float w = Ui.Width(name, 26 * k, Face.Bold) + 26 * k; ui.Round(x - w / 2, y - 18 * k, w, 36 * k, 12 * k, new Color(.04f, .03f, .02f, .8f * al)); ui.Center(name, x, y, 26 * k, Pal.A(a.Colour, al)); if (Voice.Speaks(a.F.Id)) { ui.Round(x + w / 2 + 5 * k, y - 18 * k, 46 * k, 36 * k, 12 * k, new Color(.04f, .03f, .02f, .8f * al)); Voice.Sign(ui, x + w / 2 + 27 * k, y, k, Pal.A(a.Colour, al)); } y -= 40 * k; }
                else if (Voice.Speaks(a.F.Id)) { Voice.Sign(ui, x, y, k, Pal.A(a.Colour, al)); y -= 40 * k; }
                decimal? won = null; for (int i = 0; !plate && i < Friends.Tables.Count && !won.HasValue; i++) won = Friends.Tables[i].ShownFor(a.F.Id); if (!plate && !won.HasValue) won = Watched.WonBy(a.F.Id); if (won.HasValue) { ui.Center(won > 0 ? "+" + Session.Money(won.Value) : won == 0 ? "Push" : Session.Money(won.Value), x, y, 30 * k, Pal.A(won > 0 ? Pal.Win : won < 0 ? Pal.Lose : Pal.Cream, al), Face.Digits); y -= 40 * k; }
                if (_bubble.TryGetValue(a.F.Id, out var s)) { float age = Time.unscaledTime - s.At, life = 3 + s.Text.Length * .06f; if (age > life) { _bubble.Remove(a.F.Id); continue; } string txt = s.Text.Length > 70 ? s.Text.Substring(0, 68) + "..." : s.Text; float tw = Ui.Width(txt, 25 * k) + 34 * k, aa = Mathf.Min(1, (life - age) * 2) * al; ui.Round(x - tw / 2, y - 20 * k, tw, 42 * k, 14 * k, Pal.A(Pal.Cream, aa * .94f)); ui.Center(txt, x, y, 25 * k, Pal.A(Pal.Ink, aa), Face.Text); }
            }
        }
        /// <summary>A wall in between.</summary>
        internal static bool Hidden(Vector3 a, Vector3 b) { foreach (var s in World.Solids) if (s.height >= 2.2f && Crosses(a.x, a.z, b.x, b.z, s.Area.xMin, s.Area.yMin, s.Area.xMax, s.Area.yMax)) return true; return false; }
        /// <summary>Does the line touch the rectangle? Exactly: looking at some points of the line missed the walls, which are thinner than the gaps between the points.</summary>
        internal static bool Crosses(float ax, float az, float bx, float bz, float x0, float z0, float x1, float z1)
        {
            float t0 = 0, t1 = 1; for (int k = 0; k < 2; k++) { float a = k == 0 ? ax : az, d = (k == 0 ? bx : bz) - a, lo = k == 0 ? x0 : z0, hi = k == 0 ? x1 : z1; if (Mathf.Abs(d) < 1e-6f) { if (a <= lo || a >= hi) return false; continue; } float p = (lo - a) / d, q = (hi - a) / d; if (p > q) (p, q) = (q, p); t0 = Mathf.Max(t0, p); t1 = Mathf.Min(t1, q); if (t0 >= t1) return false; } return true;
        }

        /// <summary>Beside the pause menu: who is here. The host can send somebody away.</summary>
        private static void People(Ui ui, NetClient me)
        {
            float x = ui.W / 2 + 250, y = ui.H / 2 - 220, w = Mathf.Min(700, ui.W - x - 20); ui.Panel(x, y, w, 74 + me.Players.Count * 52 + 14); ui.Text(Friends.Hosting ? "In your house (port " + Friends.Host.Port + ")" : "In this house", x + 22, y + 18, 26, Pal.Gold, 0, Face.Serif); y += 66;
            foreach (var p in me.Players)
            {
                ui.Circle(x + 34, y + 20, 9, Friends.ColourOf(p.Id)); string who = p.Name + (p.Id == me.Id ? " (you)" : p.Host ? " (host)" : "") + (p.Away ? ", connection lost" : ""); float room = w - 70 - (p.Id == me.Id ? 90 : Friends.Hosting ? 440 : 236), size = Mathf.Min(24, 24 * room / Mathf.Max(1, Ui.Width(who, 24))); ui.Text(who, x + 56, y + 18 - size / 2, size, Pal.Cream); if (p.Id != me.Id) Voice.Row(ui, p.Name, x + w - (Friends.Hosting ? 216 : 14), y); if (Friends.Hosting && p.Id != me.Id) { ui.Text(Friends.Host.AddressOf(p.Id), x + 56, y + 32, 15, Pal.Dim); if (ui.Button(x + w - 206, y, 92, 40, "Send off")) Friends.Host.Kick(p.Id, "The host has sent you off"); if (ui.Button(x + w - 106, y, 92, 40, "Ban", true, KeyCode.None, false, null, Pal.Red)) Friends.Host.Kick(p.Id, "The host does not want you here", true); } else if (p.Id == me.Id && !Friends.Hosting) ui.Text((me.Delay * 1000).ToString("0") + " ms", x + w - 24, y + 8, 20, Pal.Dim, 1); y += 52;
            }
            Gifts.Draw(ui, x, y + 30, w);
        }
    }
}
