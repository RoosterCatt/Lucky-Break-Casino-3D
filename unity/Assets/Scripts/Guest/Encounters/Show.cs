using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lbc.Meet;
using UnityEngine;

namespace Lbc
{
    /// <summary>
    /// Brings the encounters to life for the player at this computer: tells the engine what the player does, moves the people,
    /// shows speech, answers, fight and money. All decisions are made in <see cref="Engine"/>.
    /// </summary>
    public static partial class Encounters
    {
        private sealed class Speech { public int Who; public string Name, Text; public float Left, Long; public int Temper; public bool Mine, Heard; }
        private sealed class Walker { public Vector3 At; public float Again; public string How; public int For; }
        private static Engine _e; private static Memory _mem; private static readonly List<Body> _bodies = new List<Body>(); private static readonly Dictionary<Person, Body> _body = new Dictionary<Person, Body>(); private static readonly Dictionary<int, Person> _who = new Dictionary<int, Person>(); private static readonly Dictionary<int, Crowd.Member> _member = new Dictionary<int, Crowd.Member>(); private static readonly List<(Person p, string job)> _staff = new List<(Person, string)>();
        private static readonly List<Guest> _players = new List<Guest>(); private static readonly Guest _me = new Guest(); private static int _ids; private static float _scan;
        private static readonly List<Speech> _speech = new List<Speech>(); private static readonly Dictionary<int, Walker> _walk = new Dictionary<int, Walker>(); private static readonly Dictionary<int, GameObject> _props = new Dictionary<int, GameObject>(); private static readonly Dictionary<int, (Arms was, float left)> _film = new Dictionary<int, (Arms, float)>();
        private static List<Choice> _ask; private static int _scene, _lead; private static float _askLeft, _askLong; private static bool _fight, _press; private static int _foe, _my, _his, _pressLeft; private static float _pressT, _flash, _wind, _fightT; private static string _pressText, _blow; private static float _blowT;
        private static GameObject _item; private static string _itemText; private static float _dark, _darkTo, _darkLeft, _hush, _hushLeft, _alarm, _alarmBeep, _freeze, _shake, _bits; private static GameObject _bird; private static float _birdLeft, _birdT;
        private static Vector3 _pos, _was; private static float _yaw, _speed, _hover, _stare, _still, _pair, _queue, _enter, _bumpWait; private static int _hoverWho, _stareWho; private static Station _at; private static bool _hooked, _roundEnded; private static decimal _worth;
        /// <summary>The level "Trouble on the floor": 0 off, 1 quiet, 2 normal, 3 lively.</summary>
        public static int Level { get; private set; } = 2; private static readonly string[] Names = { "Off", "Quiet", "Normal", "Lively" };
        /// <summary>From the mob rules: how much the house watches this player (1 to 5) and which face he wears (changes with a disguise).</summary>
        public static int Watched = 1, Disguise;
        /// <summary>To the mob rules: something suspicious happened (kind in Arg, weight in N, place, and which staff could see it in Seen).</summary>
        public static event Action<Ev> Suspicious;
        /// <summary>The player has an answer to give or a fight to win: prompts of the room wait, Escape belongs to the encounter.</summary>
        public static bool Holds => _ask != null || _fight || _press; /// <summary>Escape was used up in this picture.</summary>
        public static bool Ate { get; private set; } public static Vector3 Sway { get; private set; }
        internal static Engine Engine => _e; private static string File => Path.Combine(Session.Folder, "people-" + Session.Player.Id + ".json"); private static string LevelFile => Path.Combine(Session.Folder, "trouble.txt");

        // ---- begin and end

        /// <summary>The first time anything is written takes half a second: done with made-up people while the house opens. Empty lists are not enough, each kind of entry has its own first time.</summary>
        public static void Warm()
        {
            var m = new Memory(); m.Seen["a"] = 1; m.Flags["a"] = 1; m.People["a"] = new Memory.Known { Key = "a", Name = "a", Model = "a" }; System.Text.Json.JsonSerializer.Deserialize<Memory>(System.Text.Json.JsonSerializer.Serialize(m));
            System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, string> { ["a"] = "b" })); System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, decimal>>(System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, decimal> { ["a"] = 1.5m }));
        }
        public static void Start(params (Person p, string job)[] staff)
        {
            Stop(); _mem = null; try { if (System.IO.File.Exists(File)) _mem = System.Text.Json.JsonSerializer.Deserialize<Memory>(System.IO.File.ReadAllText(File)); } catch (Exception x) { Debug.LogWarning("People start fresh: " + x.Message); try { System.IO.File.Copy(File, File + ".broken", true); } catch { } } _mem ??= new Memory(); LoadLevel(); foreach (var f in new[] { Face.Text, Face.Bold }) Fonts.Get(f).TryAddCharacters("abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789 .,:;!?'()$-+%<>");
            _e = new Engine(Lines.All(), Lines.Regulars, new System.Random(GameRoot.Testing ? 11 : Environment.TickCount)) { Trouble = (Engine.Level)Level }; foreach (var m in Script.Mistakes) Debug.LogError("Encounter text: " + m); _staff.Clear(); _staff.AddRange(staff.Where(s => s.p != null)); foreach (var s in GameRoot.Stations) if (s.Dealer != null) _staff.Add((s.Dealer, "dealer"));
            _ids = 0; _enter = 3; _players.Clear(); _players.Add(_me); _me.Balance = Session.Balance; _me.Game = null; _me.Round = false; _e.Join(_me, _mem); Crowd.Kicked = g => { if (Guards.On) Guards.Kicked(g); else if (_body.TryGetValue(g.P, out var b)) Do("stool", b.Id); }; _e.Guards = Guards.Asks; if (!_hooked) { _hooked = true; Session.RoundDone += Round; }
        }
        public static void Stop()
        {
            Low = 0; if (_e == null) return; Purse.Settle(); Save(true); _e = null; Quiet(); _speech.Clear(); _walk.Clear(); foreach (var p in _props.Values) if (p != null) UnityEngine.Object.Destroy(p); _props.Clear(); _film.Clear(); _body.Clear(); _who.Clear(); _member.Clear(); _bodies.Clear(); Crowd.Kicked = null; Crowd.Freeze = false; if (_item != null) UnityEngine.Object.Destroy(_item); if (_bird != null) UnityEngine.Object.Destroy(_bird); _item = _bird = null; _dark = _darkTo = _hush = _hushLeft = _alarm = _freeze = _shake = _bits = 0; Sway = Vector3.zero; if (!GameRoot.Testing) AudioListener.volume = 1;
        }
        private static void Quiet() { _ask = null; _fight = _press = false; }
        private static System.Threading.Tasks.Task _saving = System.Threading.Tasks.Task.CompletedTask;
        /// <summary>The disk may be slow, so it is written beside the game; wait: on leaving, everything must be on the disk.</summary>
        private static void Save(bool wait = false)
        {
            if (_mem == null || Session.Player == null) return; try { string to = File, text = System.Text.Json.JsonSerializer.Serialize(_mem); _saving = _saving.ContinueWith(t => { try { System.IO.File.WriteAllText(to + ".new", text); if (System.IO.File.Exists(to)) System.IO.File.Delete(to); System.IO.File.Move(to + ".new", to); } catch (Exception x) { Debug.LogWarning("Saving people failed: " + x.Message); } }, System.Threading.Tasks.TaskScheduler.Default); if (wait) _saving.Wait(3000); } catch (Exception x) { Debug.LogWarning("Saving people failed: " + x.Message); }
        }
        private static bool _loaded; private static void LoadLevel() { if (_loaded) return; _loaded = true; try { if (System.IO.File.Exists(LevelFile) && int.TryParse(System.IO.File.ReadAllText(LevelFile), out int l)) Level = Mathf.Clamp(l, 0, 3); } catch (IOException) { } }
        public static string LevelName { get { LoadLevel(); return "Trouble: " + Names[Level]; } }
        public static void SetLevel(int level) { Level = (level + 4) % 4; if (_e != null) _e.Trouble = (Engine.Level)Level; try { System.IO.File.WriteAllText(LevelFile, Level.ToString()); } catch (IOException) { } }

        // ---- what the player does

        private static void Do(string what, int person = 0, int n = 0, decimal amount = 0) { if (Friends.Remote) { FarDo(what, person, n); return; } _e?.Do(new Deed { What = what, Player = 0, Person = person, N = n, Scene = _scene, Amount = amount }); }
        private static void Round(decimal staked, decimal returned, bool special) { if (_e == null) return; _roundEnded = true; decimal net = returned - staked; Do("round", 0, net <= 0 ? 0 : special || staked > 0 && net >= staked * 50 ? 3 : staked > 0 && net >= staked * 8 ? 2 : 1, net); }
        /// <summary>Somebody right in front of the player to talk to.</summary>
        public static int InFront(out string name)
        {
            name = null; if (_e == null || _e.Talking(0)) return 0; int best = 0; float score = 99; var f = Quaternion.Euler(0, _yaw, 0) * Vector3.forward; foreach (var b in _bodies) { if (!b.Free && !Guards.Angry(b.Id) || !_who.TryGetValue(b.Id, out var p) || p.Go == null) continue; var d = p.T.position - _pos; d.y = 0; float m = d.magnitude; if (m > 1.9f || m < .1f) continue; float a = Vector3.Angle(f, d); if (a < 24 && m + a / 30 < score) { score = m + a / 30; best = b.Id; } } if (best != 0) name = Called(best); return best;
        }
        public static void Talk(int who) { if (Guards.MakeUp(who)) return; GuestMob.Chatted(who); Do("talk", who); }

        /// <summary>Every frame of guest mode, before the room reads the keys.</summary>
        public static void Tick(Ui ui, float dt, Vector3 pos, float yaw, Station at, bool open)
        {
            Ate = false; if (_e == null || dt <= 0) return; double before = _clock.Elapsed.TotalMilliseconds; _clock.Start(); _pos = pos; _yaw = yaw; if (_at != at) { _at = at; if (at == null) Purse.Settle(); } if (_roundEnded && (at == null || !at.Busy && at.CanLeave)) { _roundEnded = false; Purse.Settle(); }
            _speed = Mathf.Lerp(_speed, (pos - _was).magnitude / dt, .4f); if ((pos - _was).magnitude > 2) _speed = 0; _was = pos; bool scan = (_scan -= dt) <= 0; if (scan) { _scan = .1f; Scan(); if (Crowd.OtherFloor != 0) Crowd.Elsewhere(() => Scan(true)); } FarDesks(dt, scan);
            _me.X = pos.x; _me.Z = pos.z; _me.Yaw = yaw; _me.Speed = _speed; _me.Balance = Purse.Balance; _me.Game = at?.Plot.kind; _me.Round = at != null && (at.Busy || !at.CanLeave); _me.Stage = Watched; _me.Face = Disguise; _me.Away = !open; if (scan) _me.Zone = World.ZoneAt(pos)?.id ?? "";
            if (scan && open) Notice(.1f); if (open) Keys(ui); foreach (var ev in Friends.Remote ? FarNews() : _e.Tick(open || _fight || _desks2.Count > 0 ? dt : 0, scan ? _bodies : null, _players)) { if (ev.Player != 0) { FarHappen(ev); continue; } Happen(ev); _last = ev.What + " " + ev.Arg; } Move(dt); if (open) Draw(ui, dt); _clock.Stop(); double took = _clock.Elapsed.TotalMilliseconds - before; if (took > _worst) { _worst = took; _worstWas = _last; } _last = scan ? "scan" : ""; if (took > 3) _over++; _ticks++; _seconds += dt;
        }
        private static void Scan(bool more = false)
        {
            if (!more) _bodies.Clear(); if (Friends.Remote) FarScan(); foreach (var g in Crowd.Everybody) { var b = Of(g.P, Crowd.JobOf(g), g.Seed); if (b == null) continue; _member[b.Id] = g; if (g.Held && !g.P.Moving && !g.Asked && !_e.InPlay(b.Id) && !GuestMob.InCast(g) && !Guards.InCast(g)) Crowd.Release(g, true); /* nobody stays held when a way was blocked */ b.Sit = Crowd.Sits(g) || g.There && g.Seat?.At != null ? g.Seat?.Kind ?? "chair" : null; b.At = g.There ? g.Seat?.At?.Plot.kind : null; b.Free = g.P.Go.activeSelf && (!g.P.Moving || g.P.Walking) && !Guards.InCast(g); /* nobody is taken out of a scene of the guards */ } if (!more) foreach (var s in _staff) { var b = Of(s.p, s.job, 40 + _ids); if (b != null) b.Free = true; }
        }
        private static Body Of(Person p, string job, int seed)
        {
            if (p.Go == null) return null; if (!_body.TryGetValue(p, out var b)) { b = new Body { Id = ++_ids, Job = job, Model = p.Go.name, Fem = p.Go.name.Contains("woman"), Seed = seed }; _body[p] = b; _who[b.Id] = p; } var at = p.T.position; b.X = at.x; b.Z = at.z; b.Vx = p.Velocity.x; b.Vz = p.Velocity.z; b.Yaw = p.T.eulerAngles.y; _bodies.Add(b); return b;
        }

        /// <summary>Notices what the player does among people: ten times a second.</summary>
        private static void Notice(float dt)
        {
            _bumpWait -= dt; if (_enter > 0 && (_enter -= dt) <= 0) Do("enter"); if (_at != null) { _hover = _stare = _still = _pair = _queue = 0; return; } var f = Quaternion.Euler(0, _yaw, 0) * Vector3.forward; var look = Stage.Cam.transform; int hover = 0, stare = 0, a = 0, b2 = 0; float best = 5, side = 0; bool walker = false; if (_speed > .4f) _still = 0; else _still += dt;
            foreach (var b in _bodies)
            {
                float dx = b.X - _pos.x, dz = b.Z - _pos.z, q = dx * dx + dz * dz; if (q > 16) continue; float m = Mathf.Sqrt(q);
                if (_bumpWait <= 0 && _speed > 1.2f && m < (b.Sit != null ? .42f : .56f) && dx * f.x + dz * f.z > -.2f) { _bumpWait = 2.5f; if (_who.TryGetValue(b.Id, out var p)) { p.Feel(Mood.None, 0); if (b.Sit == null && _member.TryGetValue(b.Id, out var g) && !g.Held) { var away = new Vector3(dx, 0, dz).normalized; Crowd.Nudge(g, p.T.position + away * .45f); } p.LookAt(Stage.Cam.transform.position, 3); } Do("bump", b.Id); Guards.Bumped(); return; }
                if (b.Job != "guest" || _speed > .4f || m < .2f) continue; float ang = Vector3.Angle(f, new Vector3(dx, 0, dz)); if (b.Sit == "slot" && m < 1.65f && ang < 50) { var back = Quaternion.Euler(0, b.Yaw, 0) * Vector3.forward; if (Vector3.Dot(back, new Vector3(dx, 0, dz) / m) > .45f) hover = b.Id; }
                if (m < 3.6f && _who.TryGetValue(b.Id, out var h)) { float s = Vector3.Angle(look.forward, h.HeadAt - look.position); if (s < best) { best = s; stare = b.Id; } } if (m < 1.15f && new Vector2(b.Vx, b.Vz).sqrMagnitude > .3f) walker = true; if (b.Sit == null && m < 1.25f) { float r = dx * f.z - dz * f.x; if (a == 0) { a = b.Id; side = r; } else if (r * side < 0) b2 = b.Id; }
            }
            if (hover != 0 && hover == _hoverWho) { if ((_hover += dt) > 3.2f) { Do("hover", hover); _hover = -20; } } else { _hover = 0; _hoverWho = hover; } if (stare != 0 && stare == _stareWho && hover == 0) { if ((_stare += dt) > 4) { Do("stare", stare); _stare = -25; } } else { _stare = 0; _stareWho = stare; }
            if (b2 != 0) { if ((_pair += dt) > 2.2f) { Do("between", a); _pair = -20; } } else if (_pair > 0) _pair = 0; if (_still > 6 && walker) { Do("block", a); _still = -15; } if (_speed < .4f && Crowd.InQueue(_pos)) { if ((_queue += dt) > 2) { var g = Crowd.First("queue"); if (g != null && _body.TryGetValue(g.P, out var w)) Do("queue", w.Id); _queue = -30; } } else if (_queue > 0) _queue = 0;
        }
        private static Lbc.Act KeyFor(int i) => (_at != null ? Lbc.Act.SeatAnswer1 : Lbc.Act.Answer1) + i;
        private static void Keys(Ui ui)
        {
            if (Ui.Robot && UnityEngine.Random.value < .012f) { if (_ask != null) Do("reply", 0, UnityEngine.Random.Range(0, 4)); else if (_press) Do("press"); else if (_fight) Do("fight", 0, UnityEngine.Random.Range(0, 3)); }
            if (_fight) { for (int i = 0; i < 4; i++) if (ui.Key(KeyFor(i))) Do("fight", 0, i); if (ui.Key(Lbc.Act.Menu)) { Ate = true; Do("esc"); } return; } if (_press) { if (ui.Key(Lbc.Act.Use) || _at == null && ui.Clicked) Do("press"); if (ui.Key(Lbc.Act.Menu)) { Ate = true; Do("esc"); } return; }
            if (_at != null && (_fight || _ask != null && !_me.Round)) Lbc.Keys.AnswerAt = Time.frameCount; if (_ask != null && !_me.Round && (_at == null || _askLong - _askLeft > .4f)) { for (int i = 0; i < _ask.Count; i++) if (_ask[i].Can && ui.Key(KeyFor(i))) { Do("reply", 0, i); return; } if (_at == null && ui.Key(Lbc.Act.Menu)) { Ate = true; Do("esc"); } }
            if (_item != null && Near(_item.transform.position, 1.7f) && ui.Key(Lbc.Act.Use)) { Do("take"); Sound.Play("chip_slide", null, .4f); }
        }
        /// <summary>A thing lies at the player's feet; E belongs to it.</summary>
        public static bool ItemNear => _item != null && Near(_item.transform.position, 1.7f); private static bool Near(Vector3 p, float d) { p.y = 0; return (p - _pos).sqrMagnitude < d * d; }

        // ---- what happens

        private static void Happen(Ev v)
        {
            _who.TryGetValue(v.Person, out var p); if (p != null && p.Go == null) p = null; _member.TryGetValue(v.Person, out var g); if (g != null && g.P.Go == null) g = null; var eye = EyeNow;
            switch (v.What)
            {
                case "begin": _scene = v.Scene; _lead = v.Person; break;
                case "end": Quiet(); Save(); if (_item != null) { UnityEngine.Object.Destroy(_item); _item = null; } break;
                case "enter": { var r = Lines.Regulars.FirstOrDefault(x => x.Key == v.Arg); var k = r == null && _mem.People.TryGetValue(v.Arg, out var known) ? known : null; Color? C(string h) => h == null ? (Color?)null : Pal.Hex(h); var n = Crowd.Bring(r?.Model ?? k?.Model ?? "person_man", r?.Seed ?? k?.Seed ?? 5, v.Who, C(r?.Top), C(r?.Legs), C(r?.Hair), _pos); var b = new Body { Id = v.Person, Job = "guest", Model = n.P.Go.name, Fem = n.P.Go.name.Contains("woman"), Seed = r?.Seed ?? k?.Seed ?? 5 }; _body[n.P] = b; _who[v.Person] = n.P; _member[v.Person] = n; break; }
                case "hold": if (g != null) Crowd.Keep(g); break;
                case "free": Drop(v.Person); if (g != null) Crowd.Release(g, false); break;
                case "leave": Drop(v.Person); if (g != null) { Crowd.Keep(g); var to = _pos + (p.T.position - _pos).normalized * 7; if (!Crowd.Send(g, World.Free(to) ? to : Floors.Door, () => Crowd.Release(g, true))) Crowd.Release(g, true); } break;
                case "exit": Drop(v.Person); if (g != null) { if (Crowd.JobOf(g) == "guest") Crowd.Dismiss(g); else Crowd.Release(g, true); } break;
                case "come": if (g != null) { Crowd.Keep(g); _walk[v.Person] = new Walker { How = "come", For = _as }; } else if (p != null) p.LookAt(eye, 8); break;
                case "follow": if (g != null) _walk[v.Person] = new Walker { How = "follow", For = _as }; break;
                case "stay": _walk.Remove(v.Person); if (p != null) Turn(p); break;
                case "say": Speak(v, p); break;
                case "ask": _ask = v.Choices; _scene = v.Scene; _lead = v.Person; _askLeft = _askLong = v.T; Sound.Play("blip", null, .25f); break;
                case "asked": _ask = null; break;
                case "money": Purse.Move(v.Amount, v.Text, _at != null); Sound.Play(v.Amount > 0 ? "chip_stack" : "chip_slide", null, .7f); Hud.Toast((v.Amount > 0 ? "+" : "-") + Session.Money(Math.Abs(v.Amount)) + (Tones.Contains(v.Text) || string.IsNullOrEmpty(v.Text) ? "" : ", " + v.Text), v.Amount > 0 ? Pal.Win : Pal.Lose, 4); break;
                case "suspect": Suspicious?.Invoke(v); break; case "guard": Guards.Told(v.Arg); break;
                case "temper": if (p != null && v.N >= 2) { if (p.Arms == Arms.Hang) p.Arms = Arms.Hip; if (v.N >= 3) { p.Arms = Arms.Hang; p.Gesture(1); } p.LookAt(eye, 6); } break;
                case "turn": case "face": if (p != null) Turn(p); break;
                case "look": if (p != null) p.LookAt(eye, 4); break;
                case "step": if (g != null && !Crowd.Sits(g)) { var d = (p.T.position - _pos).normalized; Crowd.Nudge(g, v.Arg == "back" ? p.T.position + d * .7f : _pos + d * .95f); } break;
                case "arms": if (p != null && !Busy(p)) p.Arms = v.Arg == "hip" ? Arms.Hip : v.Arg == "phone" ? Arms.Phone : v.Arg == "front" ? Arms.Front : Arms.Hang; break;
                case "mood": if (p != null) p.Feel(v.Arg == "cheer" ? Mood.Cheer : v.Arg == "clap" ? Mood.Clap : v.Arg == "slump" ? Mood.Slump : Mood.Talk, v.Arg == "talk" ? 4 : 2.6f); break;
                case "gesture": p?.Gesture(int.TryParse(v.Arg, out int ge) ? ge : 0); break;
                case "prop": Drop(v.Person); if (p != null && v.Arg != "none") { var t = Things.Make(v.Arg); p.Hold(t, true, Vector3.zero); if (v.Arg != "bag") p.Arms = Arms.Tray; _props[v.Person] = t; } break;
                case "item": if (_item != null) UnityEngine.Object.Destroy(_item); _item = null; if (v.Arg != "gone") { _scene = v.Scene; _item = Things.Make(v.Arg); _item.transform.position = Floor(); _item.transform.rotation = Quaternion.Euler(0, UnityEngine.Random.Range(0, 360), 0); _itemText = v.Text; Hud.Toast(v.Text, Pal.Cream, 5); } break;
                case "crowd": People(v.Arg); break; case "film": for (int i = 0; i < 3; i++) Film(); break;
                case "dark": _darkTo = int.Parse(v.Arg) > 0 ? .84f : 0; _darkLeft = int.Parse(v.Arg); break; case "hush": _hushLeft = int.Parse(v.Arg); break; case "alarm": _alarm = int.Parse(v.Arg); _alarmBeep = 0; break; case "freeze": _freeze = int.Parse(v.Arg); break;
                case "bird": if (int.Parse(v.Arg) > 0) { if (_bird == null) _bird = Things.Make("bird"); _birdLeft = int.Parse(v.Arg); _birdT = 0; } else _birdLeft = Mathf.Min(_birdLeft, 2.5f); break;
                case "sound": Sound.Play(v.Arg, p?.T.position + Vector3.up); break; case "shake": _shake = Mathf.Max(_shake, int.Parse(v.Arg) * .33f); break; case "confetti": _bits = 4; break; case "music": break; case "toast": Hud.Toast(v.Text); break;
                case "fightshow": foreach (int id in new[] { v.Person, _e.WhoIn(0, v.Arg) }) if (_who.TryGetValue(id, out var x) && x.Go != null) { x.Gesture(1); _shows.Add((x, 2.4f)); } var one = p; if (_who.TryGetValue(_e.WhoIn(0, v.Arg), out var two) && one != null) { Toward(one, two.T.position); Toward(two, one.T.position); } break;
                case "floor": if (p != null) { p.Stop(); p.Pose = Lying; if (!CanLie) p.Feel(Mood.Slump, 6); _down[v.Person] = 7; } break;
                case "press": if (v.Arg == "start") { _press = true; _pressT = 0; _pressLeft = v.N; _pressText = v.Text; _scene = v.Scene; } else if (v.Arg == "end") _press = false; else { _pressLeft = v.N; _blow = v.Arg == "good" ? "Good!" : "Missed"; _blowT = .7f; Sound.Play(v.Arg == "good" ? "wheel_tick" : "button_back", null, .6f); } break;
                case "fight": Blow(v, p); break;
            }
        }
        private static readonly HashSet<string> Tones = new HashSet<string> { "Polite", "Joke", "Rude", "Threaten", "Bribe", "Lie", "Ignore" }; private static readonly List<(Person p, float left)> _shows = new List<(Person, float)>(); private static readonly Dictionary<int, float> _down = new Dictionary<int, float>();
        /// <summary>The hands are full.</summary>
        private static bool Busy(Person p) => p.Arms == Arms.Glass || p.Arms == Arms.Tray;
        private static readonly Pose Lying = Enum.TryParse("Floor", out Pose lying) ? lying : Pose.Stand; private static bool CanLie => Lying != Pose.Stand; // sitting on the floor: comes with the new figures
        private static void Drop(int who) { _walk.Remove(who); if (_props.TryGetValue(who, out var t)) { if (t != null) UnityEngine.Object.Destroy(t); _props.Remove(who); if (_who.TryGetValue(who, out var h) && h.Go != null && h.Arms == Arms.Tray) h.Arms = Arms.Hang; } if (_who.TryGetValue(who, out var p) && p.Go != null && p.Arms == Arms.Hip && _member.TryGetValue(who, out var g) && Crowd.JobOf(g) == "guest") p.Arms = Arms.Hang; }
        private static void Toward(Person p, Vector3 at) { var d = at - p.T.position; d.y = 0; if (d.sqrMagnitude > .01f && p.Pose != Pose.Sit && !p.Moving) p.Face(Quaternion.LookRotation(d).eulerAngles.y); }
        private static void Turn(Person p) { p.LookAt(EyeNow, 7); if (_body.TryGetValue(p, out var b) && (b.Job == "guest" || b.Job == "guard" || b.Job == "boss" || b.Job == "waitress")) Toward(p, _pos); }
        private static void Speak(Ev v, Person p)
        {
            if (v.Text.StartsWith("(")) return; bool mine = v.Person == 0; _speech.RemoveAll(s => s.Who == v.Person || _speech.Count > 2); _speech.Add(new Speech { Who = v.Person, Name = mine ? "You" : v.Who, Text = v.Text, Left = v.T + .5f, Long = v.T, Temper = v.N, Mine = mine }); if (p == null) return; p.Feel(Mood.Talk, v.T * .8f); if (!Near(p.T.position, 7)) return; Turn(p);
        }
        private static Vector3 Floor() { for (int i = 0; i < 40; i++) { var q = _pos + Quaternion.Euler(0, _yaw + (i % 2 == 0 ? 1 : -1) * i * 4, 0) * Vector3.forward * UnityEngine.Random.Range(1.6f, 2.8f); if (World.Free(q)) return q + Vector3.up * .01f; } return _pos + Vector3.up * .01f; }
        private static void People(string how) { Crowd.Heads(_pos + Vector3.up * 1.5f, 8, how == "look" ? .75 : .95); if (how == "gasp") { Sound.Play("crowd_gasp"); return; } if (how == "look") return; foreach (var g in Crowd.Everybody) if (!g.Held && !g.P.Moving && Near(g.P.T.position, 7) && UnityEngine.Random.value < .7f && Crowd.JobOf(g) == "guest") g.P.Feel(how == "cheer" ? Mood.Cheer : Mood.Clap, UnityEngine.Random.Range(1.4f, 3)); Sound.Play(how == "cheer" ? "crowd_cheer" : "crowd_clap"); }
        private static void Film() { var g = Crowd.Everybody.Where(x => !x.Held && Crowd.JobOf(x) == "guest" && !x.P.Moving && x.P.Pose != Pose.Sit && !Busy(x.P) && Near(x.P.T.position, 7) && _body.TryGetValue(x.P, out var b) && !_film.ContainsKey(b.Id)).OrderBy(x => (x.P.T.position - _pos).sqrMagnitude).FirstOrDefault(); if (g == null) return; int id = _body[g.P].Id; _film[id] = (g.P.Arms, 9); g.P.Arms = Arms.Phone; Toward(g.P, _pos); g.P.LookAt(_pos + Vector3.up * 1.5f, 9); }
        private static void Blow(Ev v, Person p)
        {
            _my = (int)v.Amount; _his = v.N; string s = null; switch (v.Arg) { case "start": _fight = true; _foe = v.Person; _my = _his = 100; _fightT = 0; _wind = 0; _scene = v.Scene; Film(); Film(); Crowd.Heads(_pos + Vector3.up * 1.5f, 10, 1); return; case "end": _fight = false; return; case "wind": _wind = .8f; p?.Gesture(4); return; case "hit": s = "Ouch!"; _shake = 1.2f; _flash = .5f; Sound.Play("punch"); break; case "miss": _wind = 0; s = "Missed you!"; p?.Feel(Mood.Slump, .8f); break; case "dodge": s = "Dodge"; _duck = .4f; break; case "shove": s = "Shove"; _wind = 0; Push(v.Person, .5f); break; case "swing": s = "Hit"; _shake = .3f; Push(v.Person, .2f); Sound.Play("punch"); break; case "clean": s = "Clean hit!"; _shake = .5f; Push(v.Person, .4f); p?.Feel(Mood.Slump, .9f); Sound.Play("punch"); break; case "block": s = "Blocked"; p?.Gesture(1); break; } _blow = s; _blowT = .8f;
        }
        private static float _duck; private static void Push(int who, float far) { if (_member.TryGetValue(who, out var g) && g.P.Go != null) { var d = (g.P.T.position - _pos).normalized; Crowd.Nudge(g, g.P.T.position + d * far); } }

        // ---- every frame: people on the way, darkness, bird, shaking

        private static readonly List<int> _tmp = new List<int>();
        private static void Move(float dt)
        {
            if (_walk.Count > 0) { _tmp.Clear(); _tmp.AddRange(_walk.Keys); foreach (int id in _tmp) { var w = _walk[id]; if (!_member.TryGetValue(id, out var g) || g.P.Go == null) { _walk.Remove(id); continue; } For(w.For); float d = Flat(g.P.T.position - _pos); w.Again -= dt; if (w.How == "follow") { if (d > 2.9f && w.Again < 0) { w.Again = 1.4f; Aim(g, w, 2.1f); } continue; } if (d < 1.55f) { if (g.P.Walking && d < 1.25f) { g.P.Stop(); g.Then = null; Turn(g.P); } if (!g.P.Moving) { _walk.Remove(id); Turn(g.P); } } else if (w.Again < 0 && (!g.P.Walking || Flat(w.At - _pos) > 1.8f)) { w.Again = .9f; Aim(g, w, _at != null ? 1.5f : 1.15f); } } For(0); }
            if (_fight && _member.TryGetValue(_foe, out var foe) && foe.P.Go != null) { _fightT += dt; _wind -= dt; float d = Flat(foe.P.T.position - _pos); if (!foe.P.Walking && (d > 1.35f || d < .8f)) { var to = _pos + (foe.P.T.position - _pos).normalized * 1.05f; Crowd.Nudge(foe, to); } else if (!foe.P.Moving) Toward(foe.P, _pos); foe.P.LookAt(Stage.Cam.transform.position, 1); if (_wind < 0 && !foe.P.Moving && _fightT % 2 < dt) foe.P.Gesture(1); }
            for (int i = _shows.Count - 1; i >= 0; i--) { var s = _shows[i]; if (s.p.Go == null || s.left < 0) { _shows.RemoveAt(i); continue; } if ((int)(s.left * 2) != (int)((s.left - dt) * 2)) s.p.Gesture(i % 2 == 0 ? 4 : 1); _shows[i] = (s.p, s.left - dt); }
            if (_film.Count > 0) { _tmp.Clear(); _tmp.AddRange(_film.Keys); foreach (int id in _tmp) { var f = _film[id]; if (f.left < 0) { if (_who.TryGetValue(id, out var p) && p.Go != null) p.Arms = f.was; _film.Remove(id); } else _film[id] = (f.was, f.left - dt); } }
            if (_down.Count > 0) { _tmp.Clear(); _tmp.AddRange(_down.Keys); foreach (int id in _tmp) { _down[id] -= dt; if (!_who.TryGetValue(id, out var p) || p.Go == null) _down.Remove(id); else if (_down[id] < 0 || p.Pose != Lying) { if (p.Pose == Lying) p.Pose = Pose.Stand; _down.Remove(id); } } }
            if (_darkTo > 0 && (_darkLeft -= dt) < 0) _darkTo = 0; _dark = Mathf.MoveTowards(_dark, _darkTo, dt * (_darkTo > 0 ? 9 : 1.6f)); _hushLeft -= dt; _hush = Mathf.MoveTowards(_hush, _hushLeft > 0 ? 1 : 0, dt * 2.5f); if (!GameRoot.Testing) AudioListener.volume = 1 - .94f * _hush; _freeze -= dt; Crowd.Freeze = _freeze > 0; if (_alarm > 0) { _alarm -= dt; if ((_alarmBeep -= dt) < 0) { _alarmBeep = 1.6f; Sound.Play("alarm", null, .5f); } }
            if (_bird != null) { _birdT += dt; if ((_birdLeft -= dt) < 0) { UnityEngine.Object.Destroy(_bird); _bird = null; } else { var z = World.ZoneAt(_pos); float up = Mathf.Min(3.1f, (z?.ceiling ?? 4) - .7f) + Mathf.Sin(_birdT * 1.3f) * .3f + (_birdLeft < 2.5f ? (2.5f - _birdLeft) * 1.2f : 0); var c = new Vector3(Mathf.Sin(_birdT * 1.1f) * 2.6f, up, Mathf.Cos(_birdT * 1.1f) * 2.6f) + _pos + Quaternion.Euler(0, _yaw, 0) * Vector3.forward * 3.4f; var d = c - _bird.transform.position; _bird.transform.position = _birdT < .1f ? c : Vector3.Lerp(_bird.transform.position, c, 1 - Mathf.Exp(-dt * 3)); if (d.sqrMagnitude > .0004f) _bird.transform.rotation = Quaternion.LookRotation(d); float flap = Mathf.Sin(_birdT * 22) * 42; Kit.Find(_bird, "wing l").localRotation = Quaternion.Euler(0, 0, -flap); Kit.Find(_bird, "wing r").localRotation = Quaternion.Euler(0, 0, flap); } }
            _shake = Mathf.MoveTowards(_shake, 0, dt * 2.2f); _duck = Mathf.MoveTowards(_duck, 0, dt); float t = Time.time * 31; Sway = new Vector3(Mathf.Sin(t) * 1.6f * _shake + Mathf.Sin(_duck / .4f * Mathf.PI) * 9, Mathf.Sin(t * 1.31f) * 1.4f * _shake, Mathf.Sin(t * .83f) * 2.6f * _shake + Mathf.Sin(_duck / .4f * Mathf.PI) * 7);
        }
        private static float Flat(Vector3 d) { d.y = 0; return d.magnitude; }
        private static void Aim(Crowd.Member g, Walker w, float reach) { var to = Crowd.Beside(_pos, _yaw, reach, g) ?? Crowd.Beside(_pos, _yaw, reach + .6f, g); w.At = _pos; if (to.HasValue) Crowd.Send(g, to.Value, () => Turn(g.P)); }

        // ---- the picture

        private static readonly Color[] TemperColour = { Pal.Win, Pal.Gold, Pal.Hex("#F08A3C"), Pal.Hex("#E5402F") }; private static readonly Dictionary<string, Color> ToneColour = new Dictionary<string, Color> { ["Polite"] = Pal.Hex("#4E8F6A"), ["Joke"] = Pal.Hex("#B08A2E"), ["Rude"] = Pal.Hex("#A8562A"), ["Threaten"] = Pal.Hex("#A02A2A"), ["Bribe"] = Pal.Hex("#5F7A2E"), ["Lie"] = Pal.Hex("#6A4C93"), ["Ignore"] = Pal.Hex("#55504A") };
        private static readonly string[] Moves = { "Dodge", "Shove", "Swing", "Hands up" };
        private static void Draw(Ui ui, float dt)
        {
            if (_dark > 0) ui.Rect(0, 0, ui.W, ui.H, new Color(.01f, .008f, .02f, _dark)); if (_alarm > 0) ui.Rect(0, 0, ui.W, ui.H, new Color(1, .1f, .05f, .1f * (.5f + .5f * Mathf.Sin(_alarm * 4)))); if (_flash > 0) { _flash -= dt * 1.6f; ui.Rect(0, 0, ui.W, ui.H, new Color(.8f, .1f, .05f, _flash * .5f)); }
            if (_bits > 0) { _bits -= dt; float a = Mathf.Min(1, _bits); for (int i = 0; i < 46; i++) { float x = (i * 137.5f + Mathf.Sin(_bits * 2 + i) * 30) % ui.W, y = ((4 - _bits) * (190 + i * 37 % 170) + i * 61 % 400) - 340; if (y > -20) ui.Rect(x, y, 14, 8, Pal.A(i % 3 == 0 ? Pal.Gold : i % 3 == 1 ? Pal.Red : Pal.Cream, a), i * 40 + _bits * 200); } }
            bool kept = _ask == null; for (int i = _speech.Count - 1; i >= 0; i--) { var q = _speech[i]; q.Left -= dt; if (!kept && !q.Mine && (q.Who == _lead || _lead == 0)) { kept = true; q.Left = Mathf.Max(q.Left, .4f); /* the line stays as long as its answers */ } if (q.Left < 0) _speech.RemoveAt(i); } foreach (var s in _speech) if (!s.Mine) Bubble(ui, s);
            bool sit = _at != null; Low = 0; float y0 = sit ? _at.TalkTop : ui.H - 330; int last = _speech.Count - 1; while (last >= 0 && _speech[last].Heard) last--; if (last >= 0) y0 = Subtitle(ui, _speech[last], y0, sit); else if (sit) y0 += 8; if (_ask != null) { if (!_me.Round) _askLeft -= dt; if (!sit || !_me.Round) Answers(ui, sit ? y0 + 8 : ui.H - 262, sit); if (sit) y0 += _ask == null ? 0 : _ask.Count * 45 + 32; } if (sit && (last >= 0 || Asks)) Low = y0;
            if (_fight) FightBar(ui); if (_press) { _pressT += dt; PressBar(ui); } if (_blowT > 0 && _blow != null) { _blowT -= dt; ui.Center(_blow, ui.W / 2 + 3, ui.H * .34f + 3, 62, new Color(0, 0, 0, _blowT), Face.Serif); ui.Center(_blow, ui.W / 2, ui.H * .34f, 62, Pal.A(Pal.Gold, Mathf.Min(1, _blowT * 2)), Face.Serif); }
            if (_item != null && !Holds) { bool near = ItemNear; if (near) ui.Prompt("E", "Pick it up", _itemText); else Marker(ui, _item.transform.position + Vector3.up * .25f); }
        }

        /// <summary>How far down the talk reaches at the top of the screen while the player sits; 0 without one. Other boxes stay below it.</summary>
        public static float Low { get; private set; } /// <summary>Answers wait for a click at the table.</summary>
        public static bool Asks => _ask != null && _at != null && !_me.Round;
        private static bool OnScreen(Ui ui, Vector3 p, out Vector2 at) { var v = Stage.Cam.WorldToViewportPoint(p); at = new Vector2(v.x * ui.W, (1 - v.y) * ui.H); return v.z > .2f && v.x > -.02f && v.x < 1.02f && v.y > -.05f && v.y < 1.2f; }
        private static void Marker(Ui ui, Vector3 p) { if (!OnScreen(ui, p, out var at)) return; float r = 9 + Mathf.Sin(Time.time * 5) * 3; ui.Ring(at.x, at.y, r + 5, Pal.A(Pal.Gold, .8f)); ui.Circle(at.x, at.y, 4, Pal.Gold); }
        private static List<string> Wrap(string s, float size, float width, Face face) { var l = new List<string>(); string line = ""; float gap = Ui.Width("a a", size, face) - Ui.Width("aa", size, face), x = 0; foreach (string w in s.Split(' ')) { float ww = Ui.Width(w, size, face); /* single words: measuring is slow and words come again */ if (line.Length > 0 && x + gap + ww > width) { l.Add(line); line = w; x = ww; } else { x += line.Length == 0 ? ww : gap + ww; line = line.Length == 0 ? w : line + " " + w; } } l.Add(line); return l; }
        /// <summary>Speech above the head. Someone outside the picture gets a small arrow at its edge.</summary>
        private static void Bubble(Ui ui, Speech s)
        {
            if (!_who.TryGetValue(s.Who, out var p) || p.Go == null) return; float a = Mathf.Min(1, Mathf.Min((s.Long + .5f - s.Left) * 6, s.Left * 3)); var top = p.HeadAt + Vector3.up * .3f; bool seen = OnScreen(ui, top, out var at) && p.Go.activeSelf;
            if (!seen) { var l = Stage.Cam.transform.InverseTransformPoint(p.T.position); bool right = l.x > 0; float x = right ? ui.W - 30 : 30; ui.Circle(right ? x - 4 : x + 4, ui.H * .42f, 25, Pal.A(Pal.Glass, a)); ui.Center(right ? ">" : "<", right ? x - 4 : x + 4, ui.H * .42f, 32, Pal.A(TemperColour[s.Temper], a)); return; }
            const float size = 25; var lines = Wrap(s.Text, size, 380, Face.Text); float w = 0; foreach (var l in lines) w = Mathf.Max(w, Ui.Width(l, size)); w += 36; float h = lines.Count * 32 + 20, cx = Mathf.Clamp(at.x, w / 2 + 12, ui.W - w / 2 - 12), y = Mathf.Clamp(at.y - h - 16, 12, _at != null ? Mathf.Max(12, ui.H * .3f - h) : ui.H * .62f - h);
            if (_at != null && y < 190 && Mathf.Abs(cx - ui.W / 2) < 620 + w / 2) { ui.Circle(at.x, Mathf.Max(200, at.y - 10), 9, Pal.A(TemperColour[s.Temper], a)); return; } // the line stands right there already
            if (y + h + 4 < at.y) for (int i = 0; i < 3; i++) ui.Circle(Mathf.Lerp(cx, at.x, i * .4f + .1f), y + h + 1 + i * 6, 8 - i * 2, new Color(.97f, .94f, .86f, .95f * a)); ui.Round(cx - w / 2 + 2, y + 4, w, h, 16, new Color(0, 0, 0, .4f * a)); ui.Round(cx - w / 2, y, w, h, 16, new Color(.97f, .94f, .86f, .95f * a)); if (s.Temper > 0) ui.Outline(cx - w / 2, y, w, h, 16, Pal.A(TemperColour[s.Temper], a)); for (int i = 0; i < lines.Count; i++) ui.Center(lines[i], cx, y + 26 + i * 32, size, Pal.A(Pal.Ink, a), Face.Text);
        }
        private static float Subtitle(Ui ui, Speech s, float y, bool top)
        {
            float a = Mathf.Min(1, Mathf.Min((s.Long + .5f - s.Left) * 6, s.Left * 3)), size = top ? 25 : 28, max = Mathf.Min(top ? 860 : 1040, ui.W - 800); string name = s.Name + ":"; float nw = Ui.Width(name, size, Face.Bold) + 12; var l = Wrap(s.Text, size, max - nw, Face.Text); float w = 0; foreach (var q in l) w = Mathf.Max(w, Ui.Width(q, size)); w += nw + 52; float h = l.Count * size * 1.3f + 20, x = ui.W / 2 - w / 2; if (!top) { y = (_ask != null || _fight || _press ? ui.H - 276 : ui.H - 90) - h; }
            ui.Round(x, y, w, h, 14, Pal.A(new Color(.05f, .04f, .035f, .84f), a)); float tx = x + 24; if (!s.Mine) { ui.Circle(tx + 4, y + 10 + size * .66f, 6, Pal.A(TemperColour[s.Temper], a)); tx += 16; } ui.Text(name, tx, y + 10, size, Pal.A(s.Mine ? Pal.Cyan : Pal.Gold, a), 0, Face.Bold); for (int i = 0; i < l.Count; i++) ui.Text(l[i], tx + nw, y + 10 + i * size * 1.3f, size, Pal.A(Pal.Cream, a)); return y + h;
        }
        private static void Answers(Ui ui, float y, bool sit)
        {
            const float size = 25, row = 45; float w = 0; foreach (var c in _ask) w = Mathf.Max(w, Ui.Width(c.Text + (c.Pay > 0 ? "  (" + Session.Money(c.Pay) + ")" : ""), size)); w += 226; float x = ui.W / 2 - w / 2, h = _ask.Count * row + 24; ui.Panel(x, y, w, h); ui.Round(x + 20, y + 7, (w - 40) * Mathf.Clamp01(_askLeft / _askLong), 4, 2, Pal.Gold);
            for (int i = 0; i < _ask.Count; i++)
            {
                var c = _ask[i]; float ry = y + 16 + i * row; bool over = sit && ui.Hover(x + 8, ry, w - 16, row - 3); if (over) ui.Round(x + 8, ry, w - 16, row - 3, 9, new Color(1, .9f, .7f, .12f)); float al = c.Can ? 1 : .4f; ui.Round(x + 16, ry + 5, 36, 32, 8, Pal.A(Pal.Gold, al)); ui.Center(Lbc.Keys.Name(KeyFor(i)), x + 34, ry + 21, sit ? 18 : 22, Pal.Ink); ui.Round(x + 62, ry + 7, 104, 28, 8, Pal.A(ToneColour[c.Tone], al)); ui.Center(c.Tone, x + 114, ry + 21, 19, Pal.A(Pal.Cream, al)); ui.Text(c.Text, x + 180, ry + 5, size, Pal.A(Pal.Cream, al)); if (c.Pay > 0) ui.Text("(" + Session.Money(c.Pay) + ")", x + w - 22, ry + 5, size, Pal.A(Pal.Gold, al), 1);
                if (Ui.Robot) ui.Seen.Add(("Answer " + c.Tone, new Vector2(x + w / 2, ry + 20))); if (over && ui.Clicked && c.Can) { Do("reply", 0, i); _ask = null; return; }
            }
        }
        private static void FightBar(Ui ui)
        {
            float cx = ui.W / 2, y = ui.H - 226; ui.Panel(cx - 460, y, 920, 166); ui.Text("You", cx - 436, y + 14, 23, Pal.Cyan, 0, Face.Bold); ui.Bar(cx - 436, y + 48, 420, 18, Mathf.Clamp01(_my / 100f), Pal.Cyan); ui.Text(Called(_foe), cx + 436, y + 14, 23, Pal.Gold, 1, Face.Bold); ui.Bar(cx + 16, y + 48, 420, 18, Mathf.Clamp01(_his / 100f), Pal.Hex("#E5702F")); ui.Center(Mathf.CeilToInt(Mathf.Max(0, 20 - _fightT)).ToString(), cx, y + 28, 24, Pal.Dim, Face.Digits);
            for (int i = 0; i < 4; i++) { float x = cx - 436 + i * 220; bool hot = i == 0 && _wind > 0; ui.Round(x, y + 84, 208, 62, 14, hot ? Pal.Gold : Pal.Hex("#2B231B")); ui.Outline(x, y + 84, 208, 62, 14, Pal.GoldDark); ui.Center(Lbc.Keys.Name(KeyFor(i)) + "  " + Moves[i], x + 104, y + 115, 25, hot ? Pal.Ink : Pal.Cream); } if (_wind > 0 && _who.TryGetValue(_foe, out var p) && p.Go != null && OnScreen(ui, p.HeadAt + Vector3.up * .35f, out var at)) { ui.Circle(at.x, Mathf.Max(60, at.y), 34, Pal.Hex("#E5402F")); ui.Center("!", at.x, Mathf.Max(60, at.y), 52, Pal.Cream); }
        }
        private static void PressBar(Ui ui)
        {
            float w = 620, x = ui.W / 2 - w / 2, y = ui.H - 226; ui.Panel(x - 30, y, w + 60, 136); ui.Center(_pressText, ui.W / 2, y + 28, 26, Pal.Gold); ui.Round(x, y + 54, w, 26, 13, Pal.Hex("#2B231B")); ui.Round(x + w * (.5f - Engine_Good), y + 54, w * Engine_Good * 2, 26, 8, Pal.Hex("#2F8F57")); float m = Meet.Engine.Marker(_pressT); ui.Round(x + w * m - 5, y + 46, 10, 42, 5, Pal.Cream); ui.Center("E in the green part    " + _pressLeft + " to go", ui.W / 2, y + 108, 21, Pal.Dim, Face.Text);
        }
        private const float Engine_Good = Meet.Engine.Good;

        // ---- for the guards

        /// <summary>One line without an encounter. far: words between others, only a bubble, and only when the player is near enough to hear them.</summary>
        internal static void Shout(Person p, string text, int temper, float seconds, bool far = false)
        {
            if (_e == null || p?.Go == null) return; p.Feel(Mood.Talk, seconds * .7f); if (!_body.TryGetValue(p, out var b) || far && !Near(p.T.position, 11)) return; _speech.RemoveAll(s => s.Who == b.Id); while (_speech.Count > 2) _speech.RemoveAt(0); _speech.Add(new Speech { Who = b.Id, Name = _e.NameOf(b.Id), Text = text, Left = seconds + .5f, Long = seconds, Temper = temper, Heard = far });
        }
        internal static bool InPlay(Person p) => _e != null && _body.TryGetValue(p, out var b) && _e.InPlay(b.Id);
        /// <summary>Starts a talk about somebody now, if the player is free for it.</summary>
        internal static bool Tell(string id, int who) => _e != null && who != 0 && _e.Start(0, id, who);
        /// <summary>The quarrel about a chair. False: not now.</summary>
        internal static bool Quarrel(Crowd.Member g) { if (_e == null || _e.Talking(0) || !_body.TryGetValue(g.P, out var b)) return false; return _e.Start(0, "stool.mine", b.Id); /* by name: as a wish it falls under the quiet minutes after every talk and never began */ }
        internal static string LastLine => _speech.Count > 0 ? _speech[_speech.Count - 1].Text : ""; internal static string Subject => _e?.Running(0) ?? "";
        internal static void Hush() { _e?.Break(0); _speech.Clear(); }
        internal static void Gasp(Vector3 at) { if (Near(at, 16)) Sound.Play("crowd_gasp", at, 1, .7f); Crowd.Heads(at + Vector3.up * 1.5f, 10, 1); }

        // ---- for tests

        /// <summary>Starts an encounter now, for pictures and checks. Without a name only the list of people is brought up to date.</summary>
        public static bool Force(string id, int who = 0) { if (_e == null) return false; _pos = GameRoot.Mode is GuestMode m ? m.Place : _pos; _was = _pos; Scan(); _me.X = _pos.x; _me.Z = _pos.z; foreach (var v in _e.Tick(0, _bodies, _players).ToList()) Happen(v); return id != null && _e.Start(0, id, who); }
        private static readonly System.Diagnostics.Stopwatch _clock = new System.Diagnostics.Stopwatch(); private static int _ticks, _heard, _over; private static double _worst; private static string _last = "", _worstWas = ""; private static float _seconds;
        internal static bool Speaking => _speech.Count > 0; internal static Person Speaker { get { for (int i = _speech.Count - 1; i >= 0; i--) if (!_speech[i].Mine && _who.TryGetValue(_speech[i].Who, out var p)) return p; return _who.TryGetValue(_fight ? _foe : _lead, out var l) && Holds ? l : null; } }
        /// <summary>What happened since the last report and what it cost.</summary>
        internal static string Report() { if (_e == null) return "SOAK MEET not running"; var l = _e.Log.Skip(_heard).ToList(); _heard = _e.Log.Count; float h = Mathf.Max(1, _seconds) / 3600; string s = $"SOAK MEET {_seconds:0} s, level {Names[Level]}: {l.Count(x => !x.asked && x.size == Size.Remark) / h:0} remarks, {l.Count(x => !x.asked && x.size == Size.Scene) / h:0.0} scenes, {l.Count(x => !x.asked && x.size == Size.Big) / h:0.0} big, {l.Count(x => x.asked) / h:0} set off by the player, all an hour; cost {_clock.Elapsed.TotalMilliseconds / Mathf.Max(1, _ticks):0.000} ms a frame, worst {_worst:0.0} ({_worstWas}), {_over} above 3; {_e.Errors.Count} errors; " + string.Join(" ", l.Select(x => x.id)); _clock.Reset(); _worst = 0; _over = 0; s += "\n" + Crowd.Cost(); _ticks = 0; _seconds = 0; return s; }
        internal static int IdOf(Person p) => _body.TryGetValue(p, out var b) ? b.Id : 0;
        internal static bool Asking => _ask != null; internal static bool Pressing => _press; internal static bool Fighting => _fight; internal static bool Item => _item != null;
        internal static void Act(string what, int n = 0) => Do(what, 0, n);
        internal static bool Running => _e != null && _e.Talking(0);
        internal static int HeldCount => Crowd.Everybody.Count(g => g.Held);
    }
}
