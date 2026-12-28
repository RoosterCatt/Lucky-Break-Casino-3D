using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Casino.Mob;
using Casino.Net;
using Lbc.Meet;
using UnityEngine;
using Body = Lbc.Meet.Body;
using Choice = Lbc.Meet.Choice;
using Deed = Lbc.Meet.Deed;
using MobPlace = Casino.Mob.Place;

namespace Lbc
{
    /// <summary>
    /// Encounters of friends. The engine at the host has a desk for every player; whatever happens at the desk of a friend moves the people here and is sent
    /// to that friend, whose screen shows it with the same panels and keys. What the friend does comes back as a deed.
    /// Persons on the wire: number of the figure, or -1 cashier, -2 bartender, -3 the guard at the door, 0 nobody.
    /// </summary>
    public static partial class Encounters
    {
        private const int WDeed = 32, WLook = 33, TEv = 32, Figure = 100000;
        private sealed class Desk { public int Id, Foe; public Guest G; public Vector3 Pos, Was; public float Yaw, Wind; public bool Round, Out, Page; public string Game; public float Allow = 20; }
        private static readonly Dictionary<int, Desk> _desks2 = new Dictionary<int, Desk>(); private static NetHost _talkHost; private static NetClient _talkLine; private static readonly Queue<Ev> _come = new Queue<Ev>(); private static readonly Dictionary<int, string> _called = new Dictionary<int, string>();
        /// <summary>For tests: events sent, deeds heard, answers given by friends, money moved.</summary>
        public static int FarEvents, FarDeeds, FarReplies; public static decimal FarPaid;
        /// <summary>For whom the people act just now: 0 = the player at this computer.</summary>
        private static int _as; private static Vector3 _homePos; private static float _homeYaw; private static Station _homeAt;
        private static Vector3 EyeNow => _as == 0 ? Stage.Cam.transform.position : _pos + Vector3.up * 1.6f;
        private static void For(int player) { if (_as == player) return; if (_as == 0) { _homePos = _pos; _homeYaw = _yaw; _homeAt = _at; } if (player != 0 && _desks2.TryGetValue(player, out var d)) { _as = player; _pos = d.Pos; _yaw = d.Yaw; _at = null; } else { _as = 0; _pos = _homePos; _yaw = _homeYaw; _at = _homeAt; } }
        internal static bool HoldsFriend(int player) => _e != null && _desks2.ContainsKey(player) && _e.Talking(player);
        private static string Called(int id) => !Friends.Remote ? _e.NameOf(id) : _called.TryGetValue(id, out var n) ? n : id < Figure ? _e.NameOf(id) : _who.TryGetValue(id, out var p) && p.Go != null ? p.Go.name.Contains("guard") ? "the guard" : p.Go.name.Contains("waitress") ? "the waitress" : p.Go.name.Contains("pitboss") ? "the pit boss" : p.Go.name.Contains("woman") ? "her" : "him" : "somebody";

        // ---- host

        /// <summary>The host is busy with a page, outside or in the lift: nothing happens to the host, but the people here go on for the friends.</summary>
        internal static void ForFriends(Ui ui, float dt, Vector3 pos, float yaw, Station at)
        {
            if (Friends.Remote && _e != null) FarLook(true); if (Friends.Remote && _e != null && !Floors.Riding && (!GuestMob.On || GuestMob.Where != MobPlace.Floor)) { FarNews(true); Quiet(); _speech.Clear(); if (_item != null) { UnityEngine.Object.Destroy(_item); _item = null; } } /* outside nothing of the hall holds me */
            if (!Friends.Hosting || Friends.Me.Players.Count < 2) return; _me.Waits = GuestMob.On && GuestMob.Where == MobPlace.Floor; Tick(ui, dt, pos, yaw, at, false); _me.Waits = false;
        }
        /// <summary>Every picture before the engine works: friends sit at their desks.</summary>
        private static void FarDesks(float dt, bool scan)
        {
            if (!Friends.Hosting) { if (_desks2.Count > 0) { _desks2.Clear(); _players.RemoveAll(p => p != _me); } return; }
            if (_talkHost != Friends.Host) { _talkHost = Friends.Host; _talkHost.Wished += FarHeard; _talkHost.Gone += (id, why) => { if (!_desks2.TryGetValue(id, out var x)) return; _e?.Break(id); _players.Remove(x.G); _desks2.Remove(id); }; }
            foreach (var p in _talkHost.Players)
            {
                if (p.Id == Mayhem.Local || p.Host) continue; if (!_desks2.TryGetValue(p.Id, out var d)) { if (!_talkHost.Where(p.Id, out _)) continue; _desks2[p.Id] = d = new Desk { Id = p.Id, G = new Guest { No = p.Id } }; _players.Add(d.G); _e.Join(d.G, new Memory()); }
                if (p.Away) { if (!d.G.Away) _e.Break(p.Id); d.G.Away = true; continue; } if (!_talkHost.Where(p.Id, out var s)) continue; d.Pos = new Vector3(s.X, 0, s.Z); d.Yaw = s.Yaw + s.Head; d.Allow = Mathf.Min(20, d.Allow + 15 * dt); float v = (d.Pos - d.Was).magnitude / Mathf.Max(dt, .001f); d.Was = d.Pos; var g = d.G; g.Speed = Mathf.Lerp(g.Speed, v > 12 ? 0 : v, .2f);
                g.X = d.Pos.x; g.Z = d.Pos.z; g.Yaw = d.Yaw; g.Round = d.Round; g.Game = d.Game; bool gone = GuestMob.On && GuestMob.Outside(p.Id) || d.Pos.x > World.Apart; if (gone && !d.Out) _e.Break(p.Id); d.Out = gone; g.Waits = !gone && (d.Page || GuestMob.On && GuestMob.Talks(p.Id)); g.Away = gone || g.Waits; if (!scan) continue; g.Balance = GuestMob.PocketNow(p.Id); g.Zone = World.ZoneAt(d.Pos)?.id ?? "";
            }
            foreach (var d in _desks2.Values) { if (d.Foe == 0 || !_member.TryGetValue(d.Foe, out var foe) || foe.P.Go == null) continue; float far = Flat(foe.P.T.position - d.Pos); if (!foe.P.Walking && (far > 1.35f || far < .8f)) Crowd.Nudge(foe, d.Pos + (foe.P.T.position - d.Pos).normalized * 1.05f); else if (!foe.P.Moving) Toward(foe.P, d.Pos); }
        }
        private static int Wire(int id) { if (id == 0) return 0; if (_member.TryGetValue(id, out var g)) return Crowd.FigureOf(g); for (int i = 0; i < 3 && i < _staff.Count; i++) if (_body.TryGetValue(_staff[i].p, out var b) && b.Id == id) return -i - 1; return 0; }
        private static int Unwire(int n) { if (n < 0) return -n - 1 < Math.Min(3, _staff.Count) && _body.TryGetValue(_staff[-n - 1].p, out var b) ? b.Id : 0; if (n == 0) return 0; foreach (var m in _member) if (m.Value.P.Go != null && Crowd.FigureOf(m.Value) == n) return m.Key; return 0; }
        private static readonly HashSet<string> FarMay = new HashSet<string> { "reply", "press", "fight", "esc", "take", "talk", "bump", "hover", "stare", "between", "block", "queue", "enter" };
        private static void FarHeard(int id, int code, byte[] b)
        {
            if (_e == null || !_desks2.TryGetValue(id, out var d)) return; try
            {
                var r = new BinaryReader(new MemoryStream(b)); if (code == WLook) { d.Round = r.ReadBoolean(); string game = r.ReadString(); d.Game = game.Length is > 0 and < 20 ? game : null; d.Page = r.ReadBoolean(); return; }
                if (code != WDeed || --d.Allow < 0) return; string what = r.ReadString(); int who = r.ReadInt32(), n = r.ReadInt32(), scene = r.ReadInt32(); if (!FarMay.Contains(what) || n < 0 || n > 3) return; int person = Unwire(who); if (who != 0 && (person == 0 || !_who.TryGetValue(person, out var p) || p.Go == null || Flat(p.T.position - d.Pos) > 7)) return;
                FarDeeds++; if (what == "reply") FarReplies++; _e.Do(new Deed { What = what, Player = id, Person = person, N = n, Scene = scene });
            }
            catch (Exception e) when (e is IOException || e is ArgumentException) { Debug.LogWarning("Strange deed of a friend: " + e.Message); }
        }
        /// <summary>Something happens at the desk of a friend: the people move here, the rest is for the friend's screen.</summary>
        private static void FarHappen(Ev v)
        {
            if (!_desks2.TryGetValue(v.Player, out var d)) return; int wire = 0; Crowd.AtFloor(d.Pos, () => { For(v.Player); try { People2(v, d); wire = Wire(v.Person); } finally { For(0); } });
            if (v.What == "money") { v.Amount = GuestMob.FarMoney(v.Player, v.Amount); FarPaid += v.Amount; if (v.Amount == 0) return; } if (v.What == "suspect") { GuestMob.FarTrouble(v.Player, v); return; } if (!Shown.Contains(v.What)) return; FarEvents++; Friends.Host.Tell(v.Player, TEv, Pack(v, wire));
        }
        private static readonly HashSet<string> Shown = new HashSet<string> { "begin", "end", "say", "ask", "asked", "money", "item", "dark", "hush", "alarm", "bird", "sound", "shake", "toast", "confetti", "press", "fight" }, Moves2 = new HashSet<string> { "enter", "hold", "free", "leave", "exit", "come", "follow", "stay", "temper", "turn", "face", "look", "step", "arms", "mood", "gesture", "prop", "crowd", "film", "floor" };
        private static void People2(Ev v, Desk d)
        {
            _who.TryGetValue(v.Person, out var p); if (p != null && p.Go == null) p = null; if (Moves2.Contains(v.What)) { Happen(v); return; } if (v.What == "end") { d.Foe = 0; return; }
            if (v.What == "say") { if (p == null) { if (!v.Text.StartsWith("(")) GuestMob.FarSaid(d.Pos, Friends.NameOf(d.Id), v.Text, 0, v.T, d.Id); return; } p.Feel(Mood.Talk, v.T * .8f); if (Near(p.T.position, 7)) Turn(p); if (!v.Text.StartsWith("(")) { GuestMob.FarSaid(p.T.position, v.Who, v.Text, v.N, v.T, d.Id); } return; }
            if (v.What == "ask" && p != null) { Turn(p); return; }
            if (v.What == "fight") switch (v.Arg) { case "start": d.Foe = v.Person; Film(); Film(); Crowd.Heads(_pos + Vector3.up * 1.5f, 10, 1); break; case "end": d.Foe = 0; break; case "wind": p?.Gesture(4); break; case "shove": Push(v.Person, .5f); break; case "swing": Push(v.Person, .2f); break; case "clean": Push(v.Person, .4f); p?.Feel(Mood.Slump, .9f); break; case "miss": p?.Feel(Mood.Slump, .8f); break; case "block": p?.Gesture(1); break; }
        }
        private static byte[] Pack(Ev v, int wire)
        {
            var m = new MemoryStream(); var w = new BinaryWriter(m); w.Write(v.What); w.Write(v.Arg ?? ""); w.Write(v.Text ?? ""); w.Write(v.Who ?? ""); w.Write(v.Scene); w.Write(wire); w.Write(v.N); w.Write(v.Amount); w.Write(v.T); w.Write((byte)(v.Choices?.Count ?? 0)); if (v.Choices != null) foreach (var c in v.Choices) { w.Write(c.Tone); w.Write(c.Text); w.Write(c.Pay); w.Write(c.Can); } return m.ToArray();
        }
        private static Ev Unpack(byte[] b)
        {
            var r = new BinaryReader(new MemoryStream(b)); var v = new Ev { What = r.ReadString(), Arg = r.ReadString(), Text = r.ReadString(), Who = r.ReadString(), Scene = r.ReadInt32() }; int wire = r.ReadInt32(); v.Person = wire > 0 ? Figure + wire : wire < 0 && -wire - 1 < _staff.Count && _body.TryGetValue(_staff[-wire - 1].p, out var s) ? s.Id : 0; v.N = r.ReadInt32(); v.Amount = r.ReadDecimal(); v.T = Mathf.Clamp(r.ReadSingle(), 0, 60); int n = r.ReadByte(); if (n > 0) { v.Choices = new List<Choice>(); for (int i = 0; i < n && i < 4; i++) v.Choices.Add(new Choice { Tone = r.ReadString(), Text = r.ReadString(), Pay = r.ReadDecimal(), Can = r.ReadBoolean() }); }
            if (v.Who != "" && v.Who != "You" && v.Person != 0) _called[v.Person] = v.Who; return v;
        }
        /// <summary>Host: a guest who was pushed off a chair begins the quarrel with that friend.</summary>
        internal static bool FarQuarrel(int player, Crowd.Member g) => _e != null && _desks2.ContainsKey(player) && !_e.Talking(player) && _body.TryGetValue(g.P, out var b) && _e.Start(player, "stool.mine", b.Id);
        /// <summary>For tests: this encounter with this friend, now.</summary>
        internal static string FarWhy(int player) => $"engine {_e != null}, desk {_desks2.ContainsKey(player)}, talking {_e != null && _desks2.ContainsKey(player) && _e.Talking(player)}";
        internal static float FarFight(int player) => _e?.FightT(player) ?? -1;
        internal static bool FarForce(int player, string id, int who = 0) => _e != null && _desks2.ContainsKey(player) && _e.Start(player, id, who);

        // ---- friend

        private static bool _lookRound, _lookPage; private static string _lookGame = "";
        private static void FarLine()
        {
            if (_talkLine == Friends.Me) return; _talkLine = Friends.Me; _come.Clear(); _called.Clear(); _lookGame = "?"; _talkLine.Told += (code, b) => { if (code != TEv || _e == null) return; try { _come.Enqueue(Unpack(b)); } catch (Exception e) { Debug.LogWarning("Strange event from the host: " + e.Message); } }; _talkLine.StateChanged += s => { if (s != ClientState.In) { _come.Clear(); Quiet(); } else _lookGame = "?"; };
        }
        /// <summary>What the host's engine says about me, instead of an own engine.</summary>
        private static readonly List<Ev> _mine2 = new List<Ev>(); private static List<Ev> FarNews(bool page = false)
        {
            FarLook(page);
            _mine2.Clear(); while (_come.Count > 0) { var v = _come.Dequeue(); if (v.What == "money") { Sound.Play(v.Amount > 0 ? "chip_stack" : "chip_slide", null, .7f); Hud.Toast((v.Amount > 0 ? "+" : "-") + Session.Money(Math.Abs(v.Amount)) + (Tones.Contains(v.Text) || v.Text == "" ? "" : ", " + v.Text), v.Amount > 0 ? Pal.Win : Pal.Lose, 4); continue; } _mine2.Add(v); } return _mine2;
        }
        /// <summary>The host must know what I play, and whether a page hides the hall from me: then nobody speaks to me until it is shut.</summary>
        private static void FarLook(bool page)
        {
            FarLine(); string game = _me.Game ?? ""; if (game == _lookGame && _me.Round == _lookRound && page == _lookPage || _talkLine.State != ClientState.In) return; _lookGame = game; _lookRound = _me.Round; _lookPage = page; var m = new MemoryStream(); var w = new BinaryWriter(m); w.Write(_lookRound); w.Write(game); w.Write(page); _talkLine.Wish(WLook, m.ToArray());
        }
        private static void FarDo(string what, int person, int n)
        {
            FarLine(); if (!FarMay.Contains(what) || _talkLine.State != ClientState.In) return; int wire = person >= Figure ? person - Figure : 0; if (person > 0 && person < Figure) { for (int i = 0; i < 3 && i < _staff.Count; i++) if (_body.TryGetValue(_staff[i].p, out var b) && b.Id == person) wire = -i - 1; if (wire == 0) return; } var m = new MemoryStream(); var w = new BinaryWriter(m); w.Write(what); w.Write(wire); w.Write(n); w.Write(_scene); _talkLine.Wish(WDeed, m.ToArray());
        }
        /// <summary>The people here are figures of the host.</summary>
        private static void FarScan()
        {
            foreach (var a in Actors.All) { if (a.Player || a.P.Go == null) continue; int id = Figure + a.F.Id; if (!_body.TryGetValue(a.P, out var b)) { string n = a.P.Go.name; b = new Body { Id = id, Model = n, Fem = n.Contains("woman") || n.Contains("waitress"), Seed = a.Look >> 8, Job = n.Contains("guard") ? "guard" : n.Contains("waitress") ? "waitress" : n.Contains("pitboss") ? "boss" : n.Contains("dealer") ? "dealer" : "guest" }; _body[a.P] = b; } _who[id] = a.P; var at = a.P.T.position; b.X = at.x; b.Z = at.z; b.Vx = a.P.Velocity.x; b.Vz = a.P.Velocity.z; b.Yaw = a.P.T.eulerAngles.y; b.Sit = a.P.Pose == Pose.Sit ? a.Spot?.Kind ?? "chair" : null; b.Free = a.P.Go.activeSelf; _bodies.Add(b); }
        }
        /// <summary>The words of my own talk come as part of it, not a second time as something overheard.</summary>
        internal static bool Heard2(string text) { foreach (var s in _speech) if (s.Text == text) return true; foreach (var v in _come) if (v.Text == text) return true; return false; }
    }

    public static partial class Crowd { internal static int FigureOf(Member g) => _sent.TryGetValue(g, out int id) ? id : _more.Values.Select(k => k.Sent.TryGetValue(g, out int q) ? q : 0).FirstOrDefault(q => q != 0); }

    public static partial class GuestMob
    {
        internal static decimal PocketNow(int id) => _visitors.TryGetValue(id, out var v) && _host != null ? PocketOf(v) - (_host.AccountOf(id)?.OnTables ?? 0) : Friends.Host?.AccountOf(id)?.Free ?? 0;
        /// <summary>Host: money of an encounter, by the same numbered list as all money of friends. Never more than there is. In a quiet house there is no list and no money moves.</summary>
        internal static decimal FarMoney(int id, decimal amount) { if (_host == null || !_visitors.TryGetValue(id, out var v) || v.Fresh) return 0; amount = Math.Max(amount, -Math.Max(0, PocketNow(id))); if (amount == 0) return 0; FarSent(id, amount, "encounter"); _host.Tell(id, TMoney, v.Dues.New(amount, BootOf(id))); Do(m => 0); _snapNow = true; return amount; }
        private static int _didBy; internal static void FarTrouble(int id, Lbc.Meet.Ev e) { if (!Knows(id)) return; _didBy = id; try { Trouble(e); } finally { _didBy = 0; } }
        /// <summary>Words of a talk with a friend: heard by whoever stands near, here and on the other screens.</summary>
        internal static void FarSaid(Vector3 at, string name, string text, int temper, float seconds, int not) { if (_host == null) return; if (_mode != null && Flat2(_mode.Place - at) < 121) Encounters.FarHear(at, name, text, temper, seconds); foreach (var v in _visitors.Values) if (v.Id != not && At(v.Id, out var p) && Flat2(p - at) < 121) _host.Tell(v.Id, TSay, SayBytes((at, name, text, temper, seconds))); }
        private static float Flat2(Vector3 d) => d.x * d.x + d.z * d.z;
    }
}
