using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Casino.Mob;
using UnityEngine;
using MobPlace = Casino.Mob.Place;

namespace Lbc
{
    /// <summary>Guards and friends: a friend who takes somebody's chair is reported, a guard comes to that friend, says the piece on the friend's screen and hears the answer. The host keeps the book.</summary>
    public static partial class Guards
    {
        private sealed class FarVisit { public int Player; public Crowd.Member Victim, G; public float T, Again; public bool Asked, Down, Words; }
        private static readonly List<FarVisit> _far = new List<FarVisit>(); public static int FarWarnings;
        /// <summary>Host: a friend sat down on the chair of this guest.</summary>
        private static void FarKicked(Crowd.Member g)
        {
            int who = GuestMob.FriendNear(g.P.T.position, 2.6f); if (who == 0 || !GuestMob.On) return; GuestMob.FarSay(g.P, Pick(Lines4.Angry), 2, 3); var what = _book.Kicked(who); if (what == AfterKick.Scene) { if (Encounters.FarQuarrel(who, g)) Quarrels++; return; } if (what != AfterKick.Reports || _far.Any(v => v.Player == who)) return; FarCome(who, g);
        }
        internal static bool FarBusy(int who) => _far.Any(v => v.Player == who && !v.Down);
        internal static void FarOnFloor(int who, int floor) { if (On) _book.OnFloor(who, FloorBook.All[floor - 1]); }
        /// <summary>Host: somebody has told what this friend said. A guard comes as soon as one is free.</summary>
        internal static void FarTalked(int who) { if (On && _book.Saw(who, Offence.Report)) _farOwed.Add(who); }
        private static readonly HashSet<int> _farOwed = new HashSet<int>(); private static readonly List<int> _farOwedNow = new List<int>();
        internal static bool FarCome(int who, Crowd.Member victim, bool down = false, bool words = false) { bool ok = false; if (GuestMob.At(who, out var at)) Crowd.AtFloor(at, () => ok = Come(who, victim, down, words)); return ok; }
        private static bool Come(int who, Crowd.Member victim, bool down, bool words) { if (!On || !GuestMob.At(who, out var at)) return false; var guard = Guard(at); if (guard == null) return false; Crowd.Keep(guard); guard.P.Speed = 1.5f; _far.Add(new FarVisit { Player = who, Victim = victim, G = guard, Down = down, Words = words }); if (victim != null) { string t = Pick(Lines4.Report); Encounters.Shout(victim.P, t, 2, 3.6f, true); GuestMob.FarSay(victim.P, t, 2, 3.6f); } return true; }
        /// <summary>Five times a second at the host.</summary>
        internal static void FarTick(float dt, IEnumerable<int> friends, double minutes)
        {
            if (!On) return; foreach (int f in friends) _book.Tick(f, minutes, !GuestMob.Outside(f));
            if (_farOwed.Count > 0) { _farOwedNow.Clear(); _farOwedNow.AddRange(_farOwed); foreach (int f in _farOwedNow) if (GuestMob.Outside(f) || !_far.Any(v => v.Player == f) && FarCome(f, null, false, true)) _farOwed.Remove(f); }
            for (int i = _far.Count - 1; i >= 0; i--) { var v = _far[i]; if (!Here(v.G)) { _far.RemoveAt(i); continue; } Crowd.AtFloor(v.G.P.T.position, () => FarStep(v, dt)); }
        }
        private static void FarStep(FarVisit v, float dt)
        {
            {
                v.T += dt; v.Again -= dt; if (!Here(v.G) || !GuestMob.At(v.Player, out var at) || GuestMob.Outside(v.Player) || v.T > 90 || World.FloorOf(at.x) != World.FloorOf(v.G.P.T.position.x)) { FarLeave(v); _far.Remove(v); return; }
                if (v.Down && v.Asked) { if (v.Again <= 0 && Far(v.G.P.T.position, at) > 1.6f) { v.Again = .7f; var w = at - v.G.P.T.position; Send(v.G, Crowd.Beside(at, Mathf.Atan2(-w.x, -w.z) * Mathf.Rad2Deg, 1.1f, v.G) ?? at, null); } return; }
                if (v.Asked) { Turn(v.G.P, at); if (v.T > 25) FarAnswer(v.Player, Manner.Plain); return; } float d = Far(v.G.P.T.position, at);
                if (d < 2.3f || d < 4.5f && v.T > 25 && !v.G.P.Moving) { /* people or stools stand between: he speaks from there */ v.G.P.Stop(); v.G.Then = null; Turn(v.G.P, at); v.G.P.Arms = Arms.Hip; v.G.P.Gesture(1); v.Asked = true; v.T = 0; if (v.Down) { v.G.P.Speed = 1.7f; string word = GuestMob.AlongWord; GuestMob.FarSay(v.G.P, word, 1, 3.2f, "The guard"); GuestMob.TellGuard(v.Player, 3, word); return; } int n = _book.Of(v.Player).Warnings; if (v.Words) GuestMob.TellGuard(v.Player, 4, n + 1 >= _book.Of(v.Player).Most ? "People still tell me what you talk about. I have run out of warnings for you." : n == 0 ? "Somebody has told me what you were talking about. We do not like that kind of talk in this house." : "We have talked before, and now I hear what you talk about. Choose another subject."); else GuestMob.TellGuard(v.Player, 0, n + 1 >= _book.Of(v.Player).Most ? "That was somebody's chair again. I have run out of warnings for you." : n == 0 ? "Somebody was sitting there. You do not throw people off their chairs in this house." : "We have talked about this before. Chairs with people in them are taken."); }
                else if (v.Again <= 0) { v.Again = 1.4f; var w = at - v.G.P.T.position; Send(v.G, Crowd.Beside(at, Mathf.Atan2(-w.x, -w.z) * Mathf.Rad2Deg, 1.2f, v.G) ?? at, null); }
            }
        }
        private static void FarLeave(FarVisit v) { if (!Here(v.G)) return; v.G.P.Speed = 1.15f; v.G.P.Arms = Arms.Front; Crowd.Release(v.G, false); }
        /// <summary>Host: what the friend said to the guard. Only counts while a guard stands there and asks.</summary>
        internal static void FarAnswer(int player, Manner how)
        {
            int i = _far.FindIndex(v => v.Player == player && v.Asked && !v.Down); if (i < 0) return; var x = _far[i]; _far.RemoveAt(i); FarLeave(x); var r = _book.Warn(player, how); FarWarnings++; GuestMob.FarWarned(player, r.Points, r.Number, r.Out);
            GuestMob.TellGuard(player, r.Out ? 2 : 1, r.Out ? "That was the last warning. You are shown out" : r.Number == 1 ? "Your first warning" : r.Number == 2 ? "Your second warning" : "Your third warning. The next one is the door");
        }
        internal static double FarBarred(int player) => On ? _book.Of(player).Barred : 0;
        internal static void FarStop() { foreach (var v in _far) FarLeave(v); _far.Clear(); _farOwed.Clear(); }
    }

    public static partial class GuestMob
    {
        private const int WGuard = 24, TGuard = 23, TSay = 24; private static string _guard; private static float _guardT; private static bool _guardTalk; private static double _farMinute;
        internal static bool At(int player, out Vector3 at) { at = default; if (_host == null || !_visitors.ContainsKey(player) || !_host.Where(player, out var s)) return false; at = new Vector3(s.X, 0, s.Z); return true; }
        internal static int FriendNear(Vector3 p, float reach) { int best = 0; foreach (var v in _visitors.Values) if (At(v.Id, out var at)) { at.y = p.y; float d = (at - p).magnitude; if (d < reach) { reach = d; best = v.Id; } } return best; }
        /// <summary>The house talks to this friend just now: nobody else begins anything.</summary>
        internal static bool Talks(int player) { if (_mob != null) foreach (var p in _mob.Players) if (p.Number == player) return p.Talk != null; return false; }
        internal static bool Outside(int player) => !On || _mob.Players.All(p => p.Number != player) || _mob.Player(player).Place != MobPlace.Floor;
        private static byte[] Words(int kind, params string[] s) { var m = new MemoryStream(); var w = new BinaryWriter(m); w.Write((byte)kind); foreach (var x in s) w.Write(x.Length > 400 ? x.Substring(0, 400) : x); return m.ToArray(); }
        internal static void TellGuard(int player, int kind, string text) => _host?.Tell(player, TGuard, Words(kind, text));
        internal static void FarWarned(int player, double points, int number, bool last) => Do(m => { m.Warned(player, points, number, last); if (last) m.Go(player, MobPlace.CarPark); return 0; });
        private static void FarGuards() { if (_host == null) return; FarDown(); Lbc.Guards.FarTick(Beat, _visitors.Keys, Math.Max(0, _mob.Minute - _farMinute)); _farMinute = _mob.Minute; Encounters.FarSpeech(_said2); foreach (var s in _said2) foreach (var v in _visitors.Values) if (At(v.Id, out var at) && new Vector2(at.x - s.at.x, at.z - s.at.z).sqrMagnitude < 121) _host.Tell(v.Id, TSay, SayBytes(s)); _said2.Clear(); }
        private static readonly List<(Vector3 at, string name, string text, int temper, float seconds)> _said2 = new List<(Vector3, string, string, int, float)>();
        /// <summary>Host: words that the player here is too far away to hear, so that Encounters.Shout says nothing; friends near them hear them.</summary>
        internal static void FarSay(Person p, string text, int temper, float seconds, string who = "A guest") { if (_mode != null && p?.Go != null && (_mode.Place - p.T.position).sqrMagnitude > 121) _said2.Add((p.T.position, who, text, temper, seconds)); }
        internal static string AlongWord => Along[UnityEngine.Random.Range(0, Along.Length)];
        private static byte[] SayBytes((Vector3 at, string name, string text, int temper, float seconds) s) { var m = new MemoryStream(); var w = new BinaryWriter(m); w.Write(s.at.x); w.Write(s.at.z); w.Write((byte)s.temper); w.Write(s.seconds); w.Write(s.name ?? ""); w.Write(s.text.Length > 400 ? s.text.Substring(0, 400) : s.text); return m.ToArray(); }
        public static int Overheard, GuardAsks; public static string LastSaid = ""; internal static bool GuardWaits => _guard != null;
        /// <summary>Friend: words of the people here, and of the guard who has come.</summary>
        private static void FarWords(int code, byte[] d)
        {
            var r = new BinaryReader(new MemoryStream(d)); if (code == TGuard) { int kind = r.ReadByte(); string t = r.ReadString(); if (kind == 3) { FarAlong(); return; } if (kind == 0 || kind == 4) { _guardTalk = kind == 4; _guard = t; _guardT = 20; GuardAsks++; Sound.Play("button_back", null, .5f); } else { _guard = null; Hud.Toast(t, Pal.Lose, 5); if (kind == 2 && _mode?.At != null && _mode.At.CanLeave) _mode.StandUp(); /* a round is played to its end first; then the car park comes on the screen, and with it I get up */ } return; }
            if (code == TSay) { var at = new Vector3(r.ReadSingle(), 0, r.ReadSingle()); int temper = r.ReadByte(); float s = r.ReadSingle(); string name = r.ReadString(), text = r.ReadString(); if (Encounters.Heard2(text)) return; Overheard++; LastSaid = name + ": " + text; Encounters.FarHear(at, name, text, temper, s); }
        }
        internal static void GuardSay(Manner how) { if (_guard == null) return; _guard = null; _line?.Wish(WGuard, new[] { (byte)how }); }
        private static readonly Act[] Standing = { Act.Answer1, Act.Answer2, Act.Answer3 }, Sitting = { Act.SeatAnswer1, Act.SeatAnswer2, Act.None };
        private static void FarUi(Ui ui, float dt)
        {
            if (!Remote) return; Encounters.FarDraw(ui, dt); if (_guard == null) return; if ((_guardT -= dt) < 0) { GuardSay(Manner.Plain); return; } float w = 860, x = ui.W / 2 - w / 2, y = ui.H - 404; ui.Panel(x, y, w, 206); ui.Text("The guard:", x + 24, y + 16, 25, Pal.Gold, 0, Face.Bold); ui.Paragraph(_guard, x + 24, y + 52, w - 48, 24, Pal.Cream); ui.Round(x + 20, y + 7, (w - 40) * _guardT / 20, 4, 2, Pal.Gold);
            string[] say = { "I am sorry", "Understood", _guardTalk ? "I was only joking" : "It was my chair first" }; for (int i = 0; i < 3; i++) if (ui.Button(x + 24 + i * 274, y + 136, 262, 50, say[i], true, _mode?.At != null ? Sitting[i] : Standing[i])) GuardSay(i == 0 ? Manner.Sorry : i == 1 ? Manner.Plain : Manner.Cheeky);
        }
    }

    public static partial class Encounters
    {
        private static readonly HashSet<Speech> _toldFar = new HashSet<Speech>(), _farStill = new HashSet<Speech>(); private static readonly List<(Speech s, Vector3 at)> _farSaid = new List<(Speech, Vector3)>();
        /// <summary>Host: everything said since the last time, by whom, and where.</summary>
        internal static void FarSpeech(List<(Vector3, string, string, int, float)> into)
        {
            _farStill.Clear(); foreach (var s in _speech) { _farStill.Add(s); if (!_toldFar.Add(s)) continue; Vector3 at; if (s.Mine) at = (GameRoot.Mode as GuestMode)?.Place ?? Vector3.zero; else if (_who.TryGetValue(s.Who, out var p) && p.Go != null) at = p.T.position; else continue; into.Add((at, s.Mine ? Friends.NameOf(1) : s.Name, s.Text, s.Temper, s.Long)); } _toldFar.IntersectWith(_farStill);
        }
        /// <summary>Friend: somebody over there says something.</summary>
        internal static void FarHear(Vector3 at, string name, string text, int temper, float seconds) { while (_farSaid.Count > 3) _farSaid.RemoveAt(0); seconds = Mathf.Clamp(seconds, 1, 12); _farSaid.Add((new Speech { Who = -1, Name = name, Text = text, Temper = Mathf.Clamp(temper, 0, TemperColour.Length - 1), Left = seconds + .5f, Long = seconds, Heard = true }, at)); }
        internal static void FarDraw(Ui ui, float dt)
        {
            for (int i = _farSaid.Count - 1; i >= 0; i--)
            {
                var (s, at) = _farSaid[i]; if ((s.Left -= dt) < 0) { _farSaid.RemoveAt(i); continue; } Person who = null; float d = 1.4f; foreach (var a in Actors.Everybody) if (a.P.Go != null) { var q = a.P.T.position - at; q.y = 0; if (q.sqrMagnitude < d) { d = q.sqrMagnitude; who = a.P; } }
                if (who == null) { Subtitle(ui, s, 12, true); continue; } _who[-1] = who; Bubble(ui, s); _who.Remove(-1);
            }
        }
    }
}
