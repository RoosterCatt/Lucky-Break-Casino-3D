using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using MobPlace = Casino.Mob.Place;

namespace Lbc
{
    /// <summary>The car park on foot: walking, things in the way, what can be used, and the people who live there. Places are in the axes of the model scripts (z to the south), like in MobSets.</summary>
    public static partial class GuestMob
    {
        private static Vector2 _foot = new Vector2(-.6f, 11.6f), _pace; private static float _footYaw, _footPitch, _footUp, _footBob, _footWay, _settle; private static readonly Neck _footNeck = new Neck(); private static bool _list, _locked, _onFoot; private static int _leftFrame = -9; private static string _leftView = "";
        /// <summary>What stands in the way: middle, half width, half depth.</summary>
        private static readonly Vector4[] YardBlocks =
        {
            new Vector4(-5.75f, 2.9f, .95f, 2.47f), new Vector4(-8.45f, 2.7f, .95f, 2.47f), new Vector4(-13.85f, 2.9f, .95f, 2.47f), new Vector4(10.35f, 2.8f, .95f, 2.47f), new Vector4(12.9f, 2.9f, .98f, 2.42f), new Vector4(7.95f, 2.6f, .98f, 2.42f), new Vector4(6.2f, -6.6f, 2.47f, .95f),
            new Vector4(5.6f, 3.3f, 1.5f, .5f), new Vector4(4.55f, 3.3f, .8f, .4f), new Vector4(-7.03f, 6.3f, .36f, .36f), new Vector4(3, -.55f, .24f, .24f), new Vector4(-1.6f, -11, .1f, 1.9f), new Vector4(1.6f, -11, .1f, 1.9f), new Vector4(-5.6f, -12.4f, .42f, .42f), new Vector4(5.6f, -12.4f, .42f, .42f),
            new Vector4(-7.1f, 0, .22f, .22f), new Vector4(3.4f, .1f, .22f, .22f), new Vector4(-16, 8, .22f, .22f), new Vector4(12.2f, 8.4f, .22f, .22f), new Vector4(15.6f, .2f, .22f, .22f),
        };
        private const float Body = .28f;
        private static Vector2 Aside(Vector2 p, float x, float z, float hx, float hz)
        {
            float dx = p.x - Mathf.Clamp(p.x, x - hx, x + hx), dz = p.y - Mathf.Clamp(p.y, z - hz, z + hz), d = Mathf.Sqrt(dx * dx + dz * dz); if (d >= Body) return p; if (d > 1e-4f) return p + new Vector2(dx, dz) / d * (Body - d);
            float ox = hx - Mathf.Abs(p.x - x), oz = hz - Mathf.Abs(p.y - z); if (ox < oz) p.x = x + (p.x < x ? -1 : 1) * (hx + Body); else p.y = z + (p.y < z ? -1 : 1) * (hz + Body); return p;
        }
        private static Vector2 Edge(Vector2 p) => new Vector2(Mathf.Clamp(p.x, -22.5f, 22.5f), Mathf.Clamp(p.y, -13.0f, 16.2f));
        private static bool Free(Vector2 p, MobSet s) { if ((Edge(p) - p).sqrMagnitude > 1e-6f) return false; foreach (var b in YardBlocks) if ((Aside(p, b.x, b.y, b.z, b.w) - p).sqrMagnitude > .0004f) return false; if (s != null) foreach (var m in s.People) if (m.Go.activeSelf) { var q = m.T.localPosition; if ((Aside(p, q.x, -q.z, .16f, .16f) - p).sqrMagnitude > .0004f) return false; } return true; }
        /// <summary>One small step: out of everything that is in the way. In a corner too narrow for a body it stays where it was.</summary>
        private static Vector2 Go(Vector2 from, Vector2 by, MobSet s)
        {
            var p = Edge(from + by); for (int k = 0; k < 3; k++) { foreach (var b in YardBlocks) p = Aside(p, b.x, b.y, b.z, b.w); if (s != null) foreach (var m in s.People) if (m.Go.activeSelf) { var q = m.T.localPosition; p = Aside(p, q.x, -q.z, .16f, .16f); } p = Edge(p); } return Free(p, s) ? p : from;
        }

        private static void YardStart()
        {
            string from = Time.frameCount - _leftFrame <= 1 ? _leftView : ""; (float x, float z, float yaw) at = from == "car" ? (-4.0f, 7.2f, -28f) : from == "" && _mode != null && Flat2(_mode.Place, World.Points.exit.Pos) < 4 ? (0, -8.6f, 180f) : (-.6f, 11.6f, -1.1f);
            YardAt(at.x, at.z, at.yaw);
        }
        private static float Flat2(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
        private static void YardAt(float x, float z, float yaw, float pitch = 3) { _foot = new Vector2(x, z); _footYaw = yaw; _footPitch = pitch; _pace = Vector2.zero; _footUp = z < -8 ? .14f : 0; _settle = 0; _list = false; }

        /// <summary>The eye of the walker. After a talk it glides back to where the player stands.</summary>
        private static void YardEye(MobSet s, bool cut, float dt)
        {
            _settle = cut ? 0 : Mathf.Max(0, _settle - dt); _footUp = Mathf.MoveTowards(_footUp, _foot.y < -8 ? .14f : 0, dt * 1.1f); float bob = Options.Bob ? Mathf.Sin(_footBob) * .018f : 0;
            s.Stand(new Vector3(_foot.x, 1.66f + _footUp + bob, -_foot.y) + _footNeck.Eyes(_footYaw), Quaternion.Euler(_footPitch, _footYaw, 0), GameRoot.Testing ? 58 : Options.View, _settle <= 0 ? 1 : 1 - Mathf.Exp(-dt * 9));
        }
        /// <summary>The mouse belongs to the walker only while he walks.</summary>
        private static void Mouse(bool walks) { if (Ui.Robot || GameRoot.Testing || PauseMenu.IsOpen) return; if (walks) { if (Cursor.lockState != CursorLockMode.Locked && Application.isFocused) Free(false); _locked = true; } else if (_locked) { _locked = false; Free(true); } }

        private static readonly (float x, float z, float reach, string what)[] YardSpots = { (-5.75f, 5.3f, 2.3f, "car"), (3.10f, .62f, 2.1f, "smoker"), (5.3f, 4.55f, 2.1f, "seller"), (6.2f, -5.7f, 2.4f, "taxi"), (4.6f, -6.6f, 1.7f, "taxi"), (0, -13.4f, 2.6f, "door"), (-2.6f, -13.4f, 1.8f, "door"), (2.6f, -13.4f, 1.8f, "door") };
        private static string YardNear()
        {
            string best = null; float bs = 99; var dir = new Vector2(Mathf.Sin(_footYaw * Mathf.Deg2Rad), -Mathf.Cos(_footYaw * Mathf.Deg2Rad)); foreach (var q in YardSpots) { var to = new Vector2(q.x, q.z) - _foot; float d = to.magnitude; if (d > q.reach || d > .5f && Vector2.Angle(dir, to) > 50 || d >= bs) continue; bs = d; best = q.what; } return best;
        }
        private static void YardUse(string what)
        {
            switch (what) { case "car": Enter(MobPlace.Car); break; case "seller": if (Enter(MobPlace.Car)) _part = Casino.Mob.Part.Clothes; break; case "smoker": Say(Do(m => m.TalkTo(Me, "smoker"))); Orders(); _settle = 1; break; case "taxi": Leave(); break; case "door": Inside(); break; }
        }
        /// <summary>Walking and using. The old buttons come with the key of the map, for players without a mouse.</summary>
        private static void CarParkWalk(Ui ui)
        {
            _onFoot = true; bool all = _list || Ui.Robot; Mouse(!_list); float dt = Mathf.Min(Time.deltaTime, .1f); string map = Keys.Name(Act.Map); if (ui.Key(Act.Menu)) { if (_list) _list = false; else { PauseMenu.Show(); return; } } if (ui.Key(Act.Map)) { _list = !_list; Sound.Play("button", null, .5f); }
            if (all)
            {
                float x = 24, y = ui.H - 124; ui.Text("The car park", x + 6, y - 92, 46, Pal.Gold, 0, Face.Serif); ui.Text(_mob.Raining ? "It rains. Dye and powder do not like that." : "Quiet, except for one cigarette.", x + 8, y - 34, 21, Pal.Cream);
                if (Card4(ui, x, y, "To your car", "Boot, wardrobe, mirror")) { YardUse("car"); return; } if (Card4(ui, x + 310, y, "The smoker", "Knows a lot, sells some of it")) { YardUse("smoker"); return; } if (Card4(ui, x + 620, y, "Go in", My.Gone ? "Not tonight" : "Through the front door")) { YardUse("door"); return; } if (Card4(ui, x + 930, y, "Leave", "Save and go to the menu")) { YardUse("taxi"); return; }
            }
            if (_list) return; var look = Keys.Look(); _footPitch = Mathf.Clamp(_footPitch + look.y, -70, 75); var k = Keys.Walk(); _footYaw = _footNeck.Turn(_footYaw, look.x, Keys.Held(Act.LookAround), k.sqrMagnitude > .01f, dt); bool slow = Keys.Held(Act.Stroll), run = Keys.Held(Act.Sprint) && k.z > -.1f; float top = slow ? Lbc.Move.Slow : run ? Lbc.Move.Run : Lbc.Move.Walk, a = _footNeck.Way * Mathf.Deg2Rad;
            var want = new Vector2(k.x * Mathf.Cos(a) + k.z * Mathf.Sin(a), k.x * Mathf.Sin(a) - k.z * Mathf.Cos(a)) * top; _pace = Vector2.MoveTowards(_pace, want, (k.sqrMagnitude > .01f ? 17 : 22) * dt); int parts = Mathf.Max(1, Mathf.CeilToInt(dt / .02f)); var before = _foot; for (int i = 0; i < parts; i++) _foot = Go(_foot, _pace * dt / parts, MobSet.Now); float made = (_foot - before).magnitude; if (dt > 0) _pace = Vector2.ClampMagnitude(_pace, made / dt + .3f); _footBob += made * 4.2f; if ((_footWay += made) > (run ? 1.15f : .8f)) { _footWay = 0; Sound.Play("footstep_marble_" + UnityEngine.Random.Range(1, 7), null, .3f, .85f); }
            if (all) { if (ui.Key(Act.Use) && YardNear() is string r) YardUse(r); return; } ui.Circle(ui.W / 2, ui.H / 2, 3, new Color(1, .95f, .8f, .7f)); ui.Center(Keys.Name(Act.Journal) + "  quests        " + map + "  all choices", ui.W / 2, ui.H - 34, 20, Pal.Dim); if (_mob.Raining) ui.Center("It rains. Dye and powder do not like that.", ui.W / 2, ui.H - 64, 20, Pal.Cream);
            string near = YardNear(); if (near == null) return; var (t, sub) = near switch { "car" => ("Your car", "Boot, wardrobe, mirror"), "smoker" => ("Talk to the smoker", "Knows a lot, sells some of it"), "seller" => ("Look at the clothes", "You try them on at your car"), "taxi" => ("Take the taxi", "Save and go to the menu"), _ => ("Go in", My.Gone ? "Not tonight" : "Through the front door") }; ui.Prompt(Keys.Name(Act.Use), t, sub); if (ui.Key(Act.Use)) YardUse(near);
        }

        // ---- the people: the smoker smokes, now and then somebody goes in or comes out. Only a picture on this computer, nobody the house counts

        private static float _drag = 3, _goT = 2, _goAt = -1; private static Person _passer; private static bool _goesOut; private static readonly (Transform t, Material m)[] _puffs = new (Transform, Material)[5]; private static float _puffT = 99;
        private static readonly Vector2[] PassWay = { new Vector2(-22, 9.6f), new Vector2(-3.2f, 8.8f), new Vector2(-.5f, 2), new Vector2(-.3f, -13.2f) };
        private static void YardPeople(MobSet s) { _passer = s.Add("person_man5", -22, 9.6f, 90, 71, Pal.Hex("#3B3F4A"), Pal.Hex("#22242A")); _passer.Go.SetActive(false); for (int i = 0; i < _puffs.Length; i++) { var m = Kit.Clear(new Color(1, 1, 1, 0), Shapes.Soft.texture); _puffs[i] = (Kit.Flat(s.Root, m, "smoke").transform, m); } }
        private static void YardLife(MobSet s, float dt)
        {
            if (_passer == null) return; var sm = _cast["tip"]; if ((_drag -= dt) < 0) { _drag = UnityEngine.Random.Range(7f, 13f); sm.Gesture(3); _puffT = -1.9f; }
            _puffT += dt; var mouth = sm.HeadAt + sm.T.forward * .16f - Vector3.up * .04f; for (int i = 0; i < _puffs.Length; i++) { var (t, m) = _puffs[i]; float k = (_puffT - i * .16f) / 2.6f; bool on = k > 0 && k < 1; if (t.gameObject.activeSelf != on) t.gameObject.SetActive(on); if (!on) continue; t.position = mouth + sm.T.forward * (.34f * Mathf.Sqrt(k)) + new Vector3(.05f * Mathf.Sin(i * 2.1f + k * 3), .42f * k, .04f * Mathf.Cos(i * 1.7f)); t.localScale = Vector3.one * (.07f + .30f * k); t.rotation = Quaternion.LookRotation(Vector3.up, Stage.Cam.transform.position - t.position); m.SetColor("_BaseColor", new Color(.75f, .72f, .68f, .20f * Mathf.Sin(Mathf.PI * Mathf.Sqrt(k)))); }
            if (_goAt < 0) { if ((_goT -= dt) > 0) return; _goesOut = UnityEngine.Random.value < .4f; _goAt = 0; }
            float length = 0; for (int i = 1; i < PassWay.Length; i++) length += (PassWay[i] - PassWay[i - 1]).magnitude; Vector2 Spot(float way) { if (_goesOut) way = length - way; for (int i = 1; i < PassWay.Length; i++) { float l = (PassWay[i] - PassWay[i - 1]).magnitude; if (way <= l || i == PassWay.Length - 1) return Vector2.Lerp(PassWay[i - 1], PassWay[i], way / l); way -= l; } return PassWay[0]; }
            var at = Spot(_goAt); if (((_onFoot ? _foot : new Vector2(99, 99)) - Spot(_goAt + .7f)).magnitude > 1.0f) _goAt += dt * 1.3f; /* waits for the player in his way */ var ahead = Spot(Mathf.Min(length, _goAt + .5f)) - at; if (ahead.sqrMagnitude > .001f) _passer.DriveYaw = Mathf.LerpAngle(_passer.T.eulerAngles.y, Mathf.Atan2(ahead.x, -ahead.y) * Mathf.Rad2Deg, 1 - Mathf.Exp(-dt * 5)); _passer.Drive = s.Root.position + new Vector3(at.x, .14f * Mathf.InverseLerp(-7.7f, -8.1f, at.y), -at.y); if (!_passer.Go.activeSelf) { _passer.T.position = _passer.Drive.Value; _passer.Go.SetActive(true); } if (_goAt >= length) { _goAt = -1; _goT = UnityEngine.Random.Range(18f, 45f); _passer.Go.SetActive(false); }
        }

        // ---- tests

        /// <summary>Can every spot be reached on foot, and does nobody ever stand in something or leave the car park?</summary>
        private static void YardTest()
        {
            const float g = .15f; var seen = new HashSet<(int, int)>(); var todo = new Queue<(int, int)>(); var start = (Mathf.RoundToInt(-.6f / g), Mathf.RoundToInt(11.6f / g)); todo.Enqueue(start); seen.Add(start); while (todo.Count > 0) { var (x, z) = todo.Dequeue(); foreach (var n in new[] { (x + 1, z), (x - 1, z), (x, z + 1), (x, z - 1) }) if (!seen.Contains(n) && Free(new Vector2(n.Item1 * g, n.Item2 * g), MobSet.Get("carpark"))) { seen.Add(n); todo.Enqueue(n); } }
            string all = ""; int bad = 0; foreach (var q in YardSpots) { float d = seen.Min(c => (new Vector2(c.Item1 * g, c.Item2 * g) - new Vector2(q.x, q.z)).magnitude); all += $" {q.what} {d:0.00}/{q.reach:0.0}"; if (d > q.reach - .3f) bad++; } var r = new System.Random(5); var p = new Vector2(-.6f, 11.6f); int inside = 0; float a = 0; for (int i = 0; i < 200000; i++) { if (i % 40 == 0) a = (float)r.NextDouble() * 6.283f; p = Go(p, new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * .104f, MobSet.Get("carpark")); if (!Free(p, MobSet.Get("carpark"))) inside++; } foreach (var s in new[] { new Vector2(-4, 7.2f), new Vector2(0, -8.6f), new Vector2(-.6f, 11.6f) }) if (!Free(s, MobSet.Get("carpark"))) bad++;
            Debug.Log($"PEEK yard: {seen.Count} places on foot, nearest to each spot{all}; 200000 steps at random, {inside} inside something" + (bad + inside > 0 ? "  FAILED yard" : ""));
        }
        /// <summary>The light of the hall as numbers: settings and the middle colour of all its room pictures.</summary>
        private static void HallLight(string when)
        {
            var t = Shader.GetGlobalTexture("_LbcRooms") as RenderTexture; var a = Shader.GetGlobalVector("_LbcAmbient"); float count = Shader.GetGlobalFloat("_LbcRoomCount"); string sum = ""; if (t != null) for (int room = 0; room < t.volumeDepth / 6; room++) { float l = 0; for (int f = 0; f < 6; f++) { var q = AsyncGPUReadback.Request(t, t.mipmapCount - 1, 0, 1, 0, 1, room * 6 + f, 1, TextureFormat.RGBAFloat); q.WaitForCompletion(); if (!q.hasError) { var c = q.GetData<Color>()[0]; l += (c.r + c.g + c.b) / 18; } } sum += $" {l:0.0000}"; }
            Debug.Log($"PEEK hall light {when}: rooms {count}, ambient {a.x:0.0}/{a.y:0.0}, first room {Shader.GetGlobalVectorArray("_LbcRoomMin")?[0].x:0.0}, pictures{sum}");
        }
    }
}
