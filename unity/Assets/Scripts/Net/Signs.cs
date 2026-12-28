using System;
using Casino.Mob;
using UnityEngine;

namespace Lbc
{
    /// <summary>
    /// Signals between friends: the wheel on one held key, the gesture of my own figure, and what I see of others. Who sees and understands a signal, and what the house makes of it,
    /// is decided by the host's GuestGame (GuestMob.Sign). In a quiet house nobody watches: there the code of the first evening is used, and every computer decides for its own player.
    /// </summary>
    public static class Signs
    {
        // what the wheel and the line at the bottom say, in the order of Signals.Small and Signals.Clear
        private static readonly string[] Mine_ = { "scratch an ear", "put a hand on your chin", "look at your watch", "straighten your collar", "rub your nose", "turn a ring", "pull at a sleeve", "rub your neck", "tap a chip twice", "fold your arms", "run a hand through your hair", "stretch both arms", "put your hands on your hips", "put both hands behind your head", "take hold of your jacket", "yawn", "wipe your forehead", "fan some air" };
        public static int IdOf(Gesture g) { for (int i = 0; i < 9; i++) { if (Signals.Small[i].Id == g.Id) return i + 1; if (Signals.Clear[i].Id == g.Id) return i + 10; } return 0; }
        private static Gesture ById(int id) => id < 10 ? Signals.Small[id - 1] : Signals.Clear[id - 10];

        private static int _id; private static float _t, _open; private static string _did = ""; private static bool _on, _used; private static Vector2 _to; private static int _pick = -1;
        public static bool Open => _on; /// <summary>For tests: my gesture now, and the last line that a quiet house gave me.</summary>
        public static int Now => _t > 0 ? _id : 0; public static string SawLast = ""; public static int Picked => _pick;
        public static void Begin() { _id = 0; _t = 0; _did = ""; _used = false; SawLast = ""; Shut(); }
        /// <summary>My gesture in the free bits of what I tell the others about my figure.</summary>
        public static ushort Into(ushort s) { if (_t > .4f) s |= (ushort)(_id & 7 | (_id >> 3) << 14); return s; }

        /// <summary>Makes the gesture. False: not now.</summary>
        public static bool Send(Signal what, bool clear)
        {
            if (_t > 0) return false; string no = GuestMob.NoSigns; if (no != "") { Hud.Toast(no, Pal.Gold); return false; }
            var g = Signals.GestureOf(GuestMob.CodeNow, what, clear); _id = IdOf(g); _t = Person.SignLong + .4f; _did = "You " + Mine_[_id - 1] + ".  " + Signals.Of(what).Read; GuestMob.Sign(what, clear); return true;
        }

        /// <summary>A wall between two pairs of eyes, or a slot machine: those are taller than people.</summary>
        public static bool Blocked(Vector3 a, Vector3 b)
        {
            if (FriendsUi.Hidden(a, b)) return true; foreach (var s in GameRoot.Stations) { if (s.Plot.kind != "slot" || (s.Root.position - a).sqrMagnitude > 400) continue; var p = s.Root.InverseTransformPoint(a); var q = s.Root.InverseTransformPoint(b); var f = World.Footprint("slot") / 2 - Vector2.one * .05f; if (FriendsUi.Crosses(p.x, p.z, q.x, q.z, -f.x, -f.y, f.x, f.y)) return true; } return false;
        }
        /// <summary>The eyes of somebody, and where they look: the body and the head together.</summary>
        public static Vector3 Eyes(Casino.Net.Stance s, out float yaw) { yaw = s.Yaw + (s.Looks ? s.Head : 0); return new Vector3(s.X, s.Y + ((s.Pose & 15) == (int)Pose.Sit ? 1.2f : 1.62f), s.Z); }

        /// <summary>A friend begins a gesture. With the mob on the host tells me what it means, if I see it. In a quiet house I look myself.</summary>
        internal static void Saw(Actors.Actor a, int id)
        {
            if (GuestMob.On || !(GameRoot.Mode is GuestMode g) || Friends.Me == null || id > 18) return; var from = a.P.HeadAt; var me = Stage.Cam.transform.position; float yaw = g.At != null ? g.Body + g.Head.x : g.Yaw; var move = ById(id);
            if (!Signals.Sees(me.x, me.z, yaw, from.x, from.z, move.Clear, Blocked(me, from))) return; foreach (var d in Signals.All) if (Signals.GestureOf(0, d.Id, move.Clear).Id == move.Id) { FriendsUi.Tell(a.Name, move.Text + ": " + d.Read); SawLast = d.Id.ToString(); return; }
        }

        // ---- the wheel

        private static void Shut() { if (_on && GameRoot.Mode is GuestMode g) g.Grab(false); _on = Keys.Wheel = false; _pick = -1; }
        internal static void Draw(Ui ui, GuestMode g, float dt, bool busy)
        {
            if (_t > 0) { _t -= dt; float a = Mathf.Clamp01(Mathf.Min(_t * 2, (Person.SignLong + .4f - _t) * 6)); float w = Ui.Width(_did, 24) + 48, y = g.At != null ? ui.H * .66f : ui.H * .8f; ui.Round(ui.W / 2 - w / 2, y, w, 46, 14, new Color(.04f, .03f, .02f, .78f * a)); ui.Center(_did, ui.W / 2, y + 23, 24, Pal.A(Pal.Cream, a)); }
            bool held = Keys.Held(Act.Signal), can = !busy && !g.Paused && !g.PanelOpen && !GuestMob.PageOpen && Friends.Me.State == Casino.Net.ClientState.In; if (!held) _used = false;
            if (!_on)
            {
                if (!held || !can || _used) return; string no = GuestMob.NoSigns; if (no != "") { _used = true; Hud.Toast(no, Pal.Gold); return; } _on = Keys.Wheel = true; _to = Vector2.zero; _open = 0; _pick = -1; g.Grab(true);
            }
            if (!can) { _used = true; Shut(); return; } Ui.TurningAt = Time.frameCount; /* the mouse points at nothing now: no bet, no chair */ _open += dt;
            bool clear = Keys.Held(Act.Sprint) || (Ui.Robot ? Ui.RobotRight : Input.GetMouseButton(1)), asked = ui.DialogOpen || Encounters.Asks || Time.frameCount - Keys.AnswerAt <= 1; // an open question keeps the numbers
            var m = Keys.Mouse(); _to = Vector2.ClampMagnitude(_to + new Vector2(m.x, -m.y) / Mathf.Max(.2f, Options.Mouse), 24); int n = Signals.All.Count; _pick = _to.magnitude < 7 ? -1 : Mathf.RoundToInt(Mathf.Repeat(Mathf.Atan2(_to.x, _to.y) * Mathf.Rad2Deg, 360) / (360f / n)) % n;
            int number = -1; if (!asked) { Keys.WheelAt = Time.frameCount; for (int i = 0; i < n; i++) if (Ui.Pressed(KeyCode.Alpha1 + i) || Ui.Pressed(KeyCode.Keypad1 + i)) number = i; }
            if (number >= 0 || !held) { int pick = number >= 0 ? number : _pick; _used = true; Shut(); if (pick >= 0) Send((Signal)pick, clear); return; }
            int code = GuestMob.CodeNow; float cx = ui.W / 2, cy = ui.H / 2 - 30, al = Mathf.Clamp01(_open * 8); ui.Circle(cx, cy, 175, new Color(.04f, .03f, .02f, .94f * al));
            ui.Center(clear ? "Clear" : "Small", cx, cy - 62, 44, Pal.A(Pal.Gold, al), Face.Serif); ui.Center(clear ? "seen up to 18 m, also by them" : "seen up to 8 m", cx, cy - 18, 21, Pal.A(Pal.Cream, al)); ui.Center(Keys.Name(Act.Sprint) + " or right mouse:", cx, cy + 32, 20, Pal.A(Pal.Dim, al)); ui.Center("a clear gesture", cx, cy + 58, 20, Pal.A(Pal.Dim, al)); ui.Center("let go: do it", cx, cy + 100, 20, Pal.A(Pal.Dim, al));
            for (int i = 0; i < n; i++)
            {
                float d = i * Mathf.PI * 2 / n, x = cx + Mathf.Sin(d) * 465, y = cy - Mathf.Cos(d) * 268; const float w = 370, h = 92; bool on = i == _pick; ui.Round(x - w / 2, y - h / 2, w, h, 16, on ? new Color(.42f, .3f, .1f, .97f * al) : new Color(.07f, .055f, .045f, .93f * al)); if (!asked) ui.Text((i + 1).ToString(), x - w / 2 + 18, y - 24, 32, Pal.A(Pal.Gold, al), 0, Face.Digits);
                ui.Text(Signals.All[i].Wheel, x - w / 2 + 56, y - 36, 27, Pal.A(Pal.Cream, al), 0, Face.Bold); ui.Text(Mine_[IdOf(Signals.GestureOf(code, (Signal)i, clear)) - 1], x - w / 2 + 56, y + 3, 22, Pal.A(on ? Pal.Cream : Pal.Dim, al));
            }
        }
    }
}
