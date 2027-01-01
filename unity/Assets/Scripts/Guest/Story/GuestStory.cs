using System;
using System.Collections.Generic;
using System.Linq;
using Casino.Mob;
using UnityEngine;
using MobPlace = Casino.Mob.Place;

namespace Lbc
{
    /// <summary>
    /// The story against the mob in the hall. Casino.Mob.GuestGame knows the chapters and decides; this part brings the people, shows where to go,
    /// and reports the deeds behind the steps. Pages are in StoryPages.cs. Without a story every hook here returns at once.
    /// </summary>
    public static partial class GuestMob
    {
        private static StoryState Tale => _mob.Story;
        /// <summary>A story is running or was finished in this game.</summary>
        public static bool StoryOn => On && Tale.On;
        private static bool AtEnd => StoryOn && !Tale.Finished && _mob.EndingsOpen.Count > 0;

        // ---- people of the story

        private sealed class Role { public string Id, Name, Model, Top, Hair; public float X, Z; public Role(string id, string name, string model, string top, float x, float z) { Id = id; Name = name; Model = model; Top = top; X = x; Z = z; } }
        /// <summary>Crew and contacts who come into the hall; the drivers wait in the car park until they are hired.</summary>
        private static readonly Role[] Hands =
        {
            new Role("ida", "Ida Pence", "person_woman5", "#6B5A78", -15.2f, 1.5f), new Role("miles", "Miles", "person_man2", "#A8532E", -9.5f, 9.5f), new Role("gwen", "Gwen Carter", "person_woman4", "#31506B", 3.6f, -26.4f), new Role("tom", "Slow Tom", "person_man5", "#6E6A3C", 3.6f, -26.4f),
            new Role("quill", "The Quills", "person_man4", "#2E3440", -12, 16.5f), new Role("hodge", "Hodge", "person_man5", "#5A4632", 15.5f, -7.5f), new Role("coco", "Coco Duval", "person_woman3", "#8E1F3A", 4.2f, -21.8f), new Role("bert", "Bert and the parrot", "person_man3", "#3F6B45", 15.4f, 1),
            new Role("lena", "Lena", "person_woman2", "#3B3550", -3.4f, -24), new Role("mervyn", "Mervyn", "person_man", "#40607A", -20.8f, -16.8f),
        };
        private static readonly Role[] Names =
        {
            new Role("name0", "Vane", "person_man", "#3A2B22", 16.4f, 7.4f), new Role("name1", "Dolly Marsh", "person_woman2", "#7A3E5C", -4.4f, -23.6f), new Role("name2", "Father-in-law Fitch", "person_man5", "#6A6152", -10, 8), new Role("name3", "Rosa Tull", "person_woman4", "#A03A2C", 15.6f, -7), new Role("name4", "Nils", "person_man4", "#20303A", 17.6f, -1.6f), new Role("name5", "The Major", "person_man3", "#4E5A3A", 3, 3),
        };
        /// <summary>Who has the word in each chapter, and where.</summary>
        private static readonly Dictionary<string, Role> Hosts = new Dictionary<string, Role>
        {
            { "debt", Names[0] }, { "name", new Role("host", "The post room", "person_woman", "#4A5B6E", -5.4f, 15.6f) }, { "friend", new Role("host", "Mr. Pym", "person_pitboss", "#4B4F5C", 9.6f, 13) }, { "page", new Role("host", "Benny Quick", "person_man2", "#9A6B2E", 16.4f, 7.4f) }, { "night", new Role("host", "Benny Quick", "person_man2", "#9A6B2E", 16.4f, 7.4f) },
            { "three", new Role("host", "Benny Quick", "person_man2", "#9A6B2E", 16.4f, 7.4f) }, { "table", new Role("host", "Mr. Sunday", "person_man", "#141C33", 9.6f, 13) { Hair = "#E8E4DA" } }, { "vault", new Role("host", "Benny Quick", "person_man2", "#9A6B2E", 16.4f, 7.4f) },
        };
        /// <summary>The last two chapters happen in the Penthouse. Who has an old story and has not earned that floor yet meets the same people in the hall.</summary>
        private static readonly Role SundayUp = new Role("host", "Mr. Sunday", "person_man", "#141C33", 1.4f - 5 * World.Apart, 18.2f) { Hair = "#E8E4DA" }, BennyUp = new Role("host", "Benny Quick", "person_man2", "#9A6B2E", 11.4f - 5 * World.Apart, -17.6f);
        private static bool TopOpen => HouseRules.Built > 5 && _mob.Floors.Open > 5;
        private static Role HostOf(string chapter) => TopOpen && chapter == "table" ? SundayUp : TopOpen && chapter == "vault" ? BennyUp : Hosts.TryGetValue(chapter, out var h) ? h : null;
        /// <summary>Where the steps of a job happen in the hall.</summary>
        private static readonly Dictionary<string, (string where, float x, float z)[]> JobSpots = new Dictionary<string, (string, float, float)[]>
        {
            { "blackbook", new[] { ("The corridor", -8f, 13f), ("The office door", -15.5f, 13f), ("The desk", -20f, 13.2f) } }, { "trolley", new[] { ("By the cage", 4.8f, 16.5f), ("The corner", 7f, 13f), ("The lift", 20.6f, 13f) } }, { "wool", new[] { ("Behind her", -18.6f, 12.8f), ("The bench", -10.5f, 13f) } }, { "keys", new[] { ("The steam room door", 15.4f, 9f), ("The telephone", 20.6f, 13f) } },
            { "vault", new[] { ("Under the cameras", -4.8f, 16.4f), ("The guards", 4.8f, 16.4f), ("The door", 0f, 16.6f), ("The road", 3f, -25f) } }, { "portrait", new[] { ("The portrait", -4.8f, -26.6f), ("The empty wall", -4.8f, -26.6f) } }, { "fish", new[] { ("The fish tank", 4.8f, -24f), ("Forty people", 1f, -20.6f) } },
            { "coats", new[] { ("The cloakroom", -6.2f, -22f), ("The lining", -6.2f, -22f), ("The cloakroom", -6.2f, -22f) } }, { "ledger", new[] { ("The corridor", -8f, 13f), ("The shelf in the office", -15.5f, 13f), ("The shelf in the office", -15.5f, 13f) } },
        };

        /// <summary>Whoever is in the Club when the job at the fish tank goes on does it there.</summary>
        private static readonly (string where, float x, float z)[] ClubTank = { ("The fish tank", -3.2f - 3 * World.Apart, -8.6f), ("The other members", 1.5f - 3 * World.Apart, -10.2f) };
        /// <summary>The true book stands on the Counting Floor; whoever is up there takes it from its own shelf.</summary>
        private static readonly (string where, float x, float z)[] Accounts = { ("The door to Accounts", -5.6f - 4 * World.Apart, -13.4f), ("The shelf in Accounts", -14.2f - 4 * World.Apart, -19.6f), ("The shelf in Accounts", -14.2f - 4 * World.Apart, -19.6f) };
        /// <summary>The last job, done from above: Mr. Sunday keeps the inner door of the vault in his office.</summary>
        private static readonly (string where, float x, float z)[] Safe = { ("The landing, under the camera", -4.4f - 5 * World.Apart, -14.4f), ("The guard in the office", -15.6f - 5 * World.Apart, -10.4f), ("The door in the wall", -17.2f - 5 * World.Apart, -13f), ("The lift", 0f - 5 * World.Apart, -18.6f) };
        private static (string where, float x, float z)[] SpotsOf(string job) => job == "fish" && Floors.Now == 4 ? ClubTank : job == "ledger" && Floors.Now == 5 ? Accounts : job == "vault" && Floors.Now == 6 ? Safe : JobSpots[job];

        private sealed class Actor { public Role R; public Crowd.Member M; public Vector3 At; public float Again, Said; public string Says; }
        private static readonly List<Actor> _actors = new List<Actor>(); private static List<Role> _want = new List<Role>(); private static string _wantKey = ""; private static float _castT, _goalT, _drawT; private static int _heard; private static Actor _by; private static Vector3 _jobAt; private static string _jobKey = "";
        private static readonly HashSet<int> _chatted = new HashSet<int>(); private static int _chatEvening;

        private static Vector3 SpotNear(float x, float z) { var want = new Vector3(x, 0, z); var best = want; float d = 1e9f; for (float a = -2.5f; a <= 2.5f; a += .25f) for (float b = -2.5f; b <= 2.5f; b += .25f) { var q = want + new Vector3(a, 0, b); if (a * a + b * b < d && World.ZoneAt(q) != null && World.Free(q)) { d = a * a + b * b; best = q; } } return best; }
        /// <summary>Somebody of the story: stays where the story put them, also after a chat.</summary>
        internal static bool InCast(Crowd.Member g) { for (int i = 0; i < _actors.Count; i++) if (_actors[i].M == g) return true; return Hears(g); }
        private static bool InCrew(string id) => Tale.Crew.Any(c => c.Id == id);
        /// <summary>Contacts who are in the house tonight: three of them, others on other evenings, and always one of the kind the chapter asks for.</summary>
        private static bool Tonight(string id)
        {
            if (Tale.Chapter < 1 || InCrew(id)) return false; int i = Array.FindIndex(Hands, r => r.Id == id); if (id == "gwen" || id == "tom") return true; int hall = i < 2 ? i : i - 2; int at = _mob.Evening * 3 % 8; for (int k = 0; k < 3; k++) if ((at + k) % 8 == hall) return true;
            string need = RoleNeeded(); return need != null && StoryBook.Contacts.First(c => c.Role == need).Id == id;
        }
        private static string RoleNeeded() { var s = OpenSteps().FirstOrDefault(x => x.Key.StartsWith("crew:")); return s?.Key.Substring(5); }
        private static IEnumerable<StepDef> ChapterSteps() { var c = _mob.Chapter; if (c == null || Tale.Way < 0) return Enumerable.Empty<StepDef>(); return c.Ways[Tale.Way].Steps.Where(s => _mob.StepProgress(s) < s.Needed); }

        private static void StoryBegin() { _heard = _news; _wantKey = ""; _castT = _goalT = 0; _by = null; _scene = 0; _page = Leaf.None; _jobKey = ""; _goal = null; _chatted.Clear(); _openT = 0; if (!StoryOn || Remote) return; StoryCast(); while (_actors.Count < _want.Count) Enter(_want.First(r => _actors.All(f => f.R != r))); }
        private static void StoryEnd() { if (_line != null) _actors.Clear(); foreach (var f in _actors) Crowd.Vanish(f.M); _actors.Clear(); _by = null; }
        private static void StoryCast()
        {
            string key = Floors.Now + (InLog("interest") ? "i" : "") + (TopOpen ? "t" : "") + "/" + Tale.Chapter + "/" + _mob.Evening + "/" + Tale.Finished + "/" + Tale.Way + "/" + string.Join(",", Tale.Crew.Select(c => c.Id + (c.HeldUntil > 0 ? "-" : ""))); if (key == _wantKey) return; _wantKey = key; var l = new List<Role>(); var c0 = _mob.Chapter;
            if (c0 != null && HostOf(c0.Id) is Role host) l.Add(host); if (c0?.Id == "name") l.AddRange(Names); foreach (var h in Hands) if (Tale.Crew.Any(c => c.Id == h.Id && c.HeldUntil == 0) || h.Id != "gwen" && h.Id != "tom" && Tonight(h.Id) && c0?.Id != "name") l.Add(h); l.AddRange(ActCast()); _want = l.Where(SameFloor).Distinct().ToList();
            for (int i = _actors.Count - 1; i >= 0; i--) if (!_want.Contains(_actors[i].R)) { var f = _actors[i]; _actors.RemoveAt(i); if (f.M.P.Go == null) continue; if (Where == MobPlace.Floor) Crowd.Dismiss(f.M); else Crowd.Vanish(f.M); }
        }
        private static void Enter(Role r)
        {
            var at = SpotNear(r.X, r.Z); for (int i = 0; i < _actors.Count; i++) if ((_actors[i].At - at).sqrMagnitude < .8f) at = SpotNear(r.X + 1.1f, r.Z + .6f); int seed = 7300 + r.Name.Length * 31 + r.Name[0]; var m = Crowd.Bring(r.Model, seed, r.Name, Pal.Hex(r.Top), null, r.Hair == null ? (Color?)null : Pal.Hex(r.Hair), at); var f = new Actor { R = r, M = m, At = at }; m.P.T.position = at; m.P.Face(Mathf.Atan2(-at.x, -at.z) * Mathf.Rad2Deg); m.P.Arms = r.Id == "ida" || r.Id == "bert" ? Arms.Front : r.Id == "coco" || r.Id == "name0" ? Arms.Glass : Arms.Hang; _actors.Add(f);
        }
        private static Actor FigureOf(string id) { for (int i = 0; i < _actors.Count; i++) if (_actors[i].R.Id == id && _actors[i].M.P.Go != null) return _actors[i]; return null; }
        private static string IdOfRole(string role) => Tale.Crew.FirstOrDefault(c => c.Who.Role == role && c.HeldUntil == 0)?.Id;

        /// <summary>Four times a second: who is there, where they stand, what they noticed.</summary>
        private static void StoryPeople()
        {
            if (Floors.Riding) return; if (Remote) { FarPeople(); return; } StoryCast(); if (_actors.Count < _want.Count && Where == MobPlace.Floor) Enter(_want.First(r => _actors.All(f => f.R != r))); var me = _mode.Place; float now = Time.time;
            for (int i = 0; i < _actors.Count; i++)
            {
                var f = _actors[i]; if (f.M.P.Go == null) { _actors.RemoveAt(i--); _wantKey = ""; continue; } if (!f.M.Held && !Encounters.Holds) Crowd.Keep(f.M); var home = f.At; if (InCrew(f.R.Id)) { string role = Tale.Crew.First(c => c.Id == f.R.Id).Who.Role; if (role == "Driver") home = Spots["driver"] + new Vector3(-1.6f, 0, .8f); else if (role == "Spotter" && Where == MobPlace.Floor) { /* stays within sight, not at your elbow */ home = f.M.P.T.position; if ((home - me).sqrMagnitude > 64) home = me + (home - me).normalized * 4.5f; } }
                var d = home - f.M.P.T.position; d.y = 0; if (_drawT > 0 && f.R.Id == IdOfRole("Distraction")) continue; if (d.sqrMagnitude > 2.6f && now > f.Again && !f.M.P.Moving) { f.Again = now + 5; Crowd.Send(f.M, SpotNear(home.x, home.z), null); }
                else if (!f.M.P.Moving && (me - f.M.P.T.position).sqrMagnitude < 7 && now > f.Said) { f.Said = now + 9; f.M.P.LookAt(me + Vector3.up * 1.6f, 4); }
            }
            for (int i = _mob.News.Count - 1; i >= 0 && _mob.News[i].Number > _heard; i--) if (_mob.News[i].Text.Contains("our spotter")) { var f = FigureOf(IdOfRole("Spotter") ?? ""); if (f != null) { f.Says = _mob.News[i].Text.StartsWith("Both") ? "Both ears!" : "An ear."; f.Said = now + 7; f.M.P.Gesture(2); Turn(f.M.P); Sound.Play("blip", f.M.P.T.position, .8f, 1.4f); } } if (_mob.News.Count > 0) _heard = _mob.News[_mob.News.Count - 1].Number;
        }

        // ---- the distraction: for forty seconds the eyes nearby look at somebody else, and the library sees where they look

        private static bool CanDraw => StoryOn && Where == MobPlace.Floor && _drawT <= 0 && IdOfRole("Distraction") != null && !(_slot.State.TryGetValue("story_draw", out var e) && e == _mob.Evening.ToString());
        private static void Draw() { var f = FigureOf(IdOfRole("Distraction") ?? ""); if (f == null) return; _slot.State["story_draw"] = _mob.Evening.ToString(); _drawT = 40; f.M.P.Feel(Mood.Cheer, 6); f.Says = "Look at me!"; f.Said = Time.time + 8; Crowd.Heads(f.M.P.HeadAt, 16, .9); Sound.Play("applause", f.M.P.T.position, .8f); }
        /// <summary>After the watchers have told where they look: during a distraction those near it look there.</summary>
        private static void StoryEyes()
        {
            if (_drawT <= 0) return; var f = FigureOf(IdOfRole("Distraction") ?? ""); if (f == null) { _drawT = 0; return; } var at = f.M.P.T.position; for (int i = 0; i < _eyes.Count; i++) { var w = _eyes[i]; if (w.By != null) continue; float x = (float)w.O.X, z = (float)w.O.Z; var d = new Vector2(at.x - x, at.z - z); if (d.sqrMagnitude > 256) continue; Mob.MoveObserver(w.O.Id, x, z, Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg); }
            if (_drawT % 8 < Beat) { f.M.P.Gesture(1); Crowd.Heads(f.M.P.HeadAt, 14, .7); }
        }

        // ---- what is reported to the library

        /// <summary>A chat with a guest or somebody of the staff counts once for each person and evening, and only while the story asks for talk.</summary>
        public static void Chatted(int who) { if (!StoryOn) return; if (_chatEvening != _mob.Evening) { _chatEvening = _mob.Evening; _chatted.Clear(); } bool asked = My.Favour?.Id == "cheer"; foreach (var s in OpenSteps()) if (s.Key == "deed:SmallTalk" || s.Key == "gossipdeed") asked = true; if (!asked || !_chatted.Add(who)) return; Do(m => { m.Do(Me, Deed.SmallTalk); return 0; }); Orders(); }
        /// <summary>A drink at the bar: for the favour that asks for three of them.</summary>
        public static void Drank(int which) { if (On && which > 0 && (My.Favour?.Id == "drinks" || OpenSteps().Any(s => s.Key == "deed:Drink"))) { Do(m => { m.Do(Me, Deed.Drink); return 0; }); Orders(); } }

        // ---- the goal: one line, a place on the map, a mark in the hall

        public sealed class Aim3 { public string Text = "", Where = ""; public Vector3? At; }
        private static Aim3 _goal; private static bool GoalShown => !_slot.State.TryGetValue("story_line", out var s) || s != "off";
        public static Aim3 Goal => _goal;
        private static string Progress(StepDef s) { double p = _mob.StepProgress(s); return s.Needed <= 1 ? "" : s.Key is "carried" || s.Key == "pay" ? $"  {Session.Money((decimal)Math.Floor(p))} of {Session.Money((decimal)s.Needed)}" : $"  {Math.Floor(p):0} of {s.Needed:0}"; }
        private static Aim3 FindGoal() { var g = Search(); if (g?.At is Vector3 at && World.FloorOf(at.x) != Floors.Now - 1) { g.At = LiftSpot; g.Text += Floors.Now == 1 ? "  (take the lift)" : "  (downstairs)"; } return g; }
        private static Aim3 Search()
        {
            var hr = _mob.Chapter == null ? null : HostOf(_mob.Chapter.Id); var host = hr == null ? null : FigureOf(hr.Id); Vector3? hostAt = hr == null ? (Vector3?)null : host?.M.P.T.position ?? SpotNear(hr.X, hr.Z); var door = Spots["main_door"]; var bar = World.Points.bar.Pos;
            if (Tale.Job is JobState j) { if (j.Blown) return new Aim3 { Text = "Somebody has to stay behind. Decide who", Where = "here" }; var spots = SpotsOf(j.Id); var sp = spots[Mathf.Min(j.Phase, spots.Length - 1)]; string k = j.Id + j.Phase + "/" + Floors.Now; if (_jobKey != k) { _jobKey = k; _jobAt = SpotNear(sp.x, sp.z); } return new Aim3 { Text = "Job: " + j.Def.Title + ". " + sp.where, Where = sp.where, At = _jobAt }; }
            if (AtEnd) return new Aim3 { Text = "Decide how it ends", Where = "journal" }; if (Pinned() is LogEntry pin && pin.Id != _mob.Chapter?.Id) return GoalOf(pin); if (_mob.Chapter == null) return null; if (Tale.Way < 0) return new Aim3 { Text = "Talk to " + hr.Name, Where = hr.Name, At = hostAt };
            foreach (var s in ChapterSteps())
            {
                string t = s.Text + Progress(s); switch (s.Key)
                {
                    case "carried": case "facetrip": return new Aim3 { Text = t, Where = "Win, then out", At = door }; case "backdoor": return new Aim3 { Text = t, Where = "A side way out", At = Spots["side_door"] }; case "kitchen": return new Aim3 { Text = t, Where = "The kitchen", At = Spots["kitchen"] };
                    case "deed:SmallTalk": case "gossipdeed": return new Aim3 { Text = t, Where = "People", At = bar }; case "clue": return new Aim3 { Text = t, Where = "Ask people here, or the smoker outside" , At = hostAt }; case "wear:waiter_jacket": case "fact:page_torn": return new Aim3 { Text = t, Where = "Your car", At = door };
                    case "accuse": return new Aim3 { Text = t, Where = "The six are in the house" }; case "favour": return new Aim3 { Text = My.Favour == null ? t : "The favour: " + My.Favour.Title, Where = hr.Name, At = My.Favour == null ? hostAt : (Vector3?)null };
                    default: if (s.Key.StartsWith("crew:")) { var id = StoryBook.Contacts.First(c => c.Role == s.Key.Substring(5)).Id; var r = Hands.First(h => h.Id == id); return new Aim3 { Text = t, Where = r.Name, At = FigureOf(id)?.M.P.T.position ?? SpotNear(r.X, r.Z) }; } return new Aim3 { Text = t, Where = hr.Name, At = hostAt };
                }
            }
            return null;
        }
        /// <summary>Under the bar at the top left. Returns the height it took.</summary>
        private static float GoalLine(Ui ui, float x, float y) { if (!StoryOn || _goal == null || Where != MobPlace.Floor || !GoalShown) return 0; float w = Mathf.Min(Ui.Width(_goal.Text, 20), 560) + 44; ui.Round(x, y, w, 34, 10, Pal.A(Pal.Ink, .85f)); ui.Rect(x + 12, y + 12, 10, 10, Pal.Gold, 45); ui.Text(_goal.Text, x + 32, y + 5, 20, Pal.Gold); return 42; }
        /// <summary>On the floor plan: the goal, the contacts and the crew.</summary>
        public static void OnMap(Ui ui, Func<float, float, Vector2> p)
        {
            if (!StoryOn) return; for (int i = 0; i < _actors.Count; i++) { var f = _actors[i]; if (f.M.P.Go == null || f.R.Id == "host") continue; var a = p(f.M.P.T.position.x, f.M.P.T.position.z); ui.Circle(a.x, a.y, 7, Pal.Ink); ui.Circle(a.x, a.y, 5, InCrew(f.R.Id) ? Pal.Win : Pal.Cream); if (ui.Hover(a.x - 12, a.y - 12, 24, 24)) { ui.Round(a.x - 90, a.y - 46, 180, 30, 8, Pal.Ink); ui.Center(f.R.Name, a.x, a.y - 31, 19, Pal.Cream); } }
            if (_goal?.At is Vector3 g) { var a = p(g.x, g.z); float r = 13 + Mathf.Sin(Time.time * 4) * 2; ui.Rect(a.x - r, a.y - r, r * 2, r * 2, Pal.Ink, 45); ui.Rect(a.x - r + 3, a.y - r + 3, r * 2 - 6, r * 2 - 6, Pal.Gold, 45); }
        }
        private static bool Project(Ui ui, Vector3 p, out Vector2 at) { var v = Stage.Cam.WorldToViewportPoint(p); at = new Vector2(v.x * ui.W, (1 - v.y) * ui.H); return v.z > .3f && v.x > .02f && v.x < .98f && v.y > .05f && v.y < .92f; }

        // ---- every frame on the floor

        private static bool _nearStory; /// <summary>Somebody or something of the story is in front of the player: the room keeps its own hints back.</summary>
        public static bool StoryNear => _nearStory;
        /// <summary>True: a person or a place of the story has the key.</summary>
        private static bool StoryFloor(Ui ui, Vector3 me, float dt)
        {
            _nearStory = false; if (!StoryOn) return false; if (_drawT > 0) _drawT -= dt; if ((_castT -= dt) <= 0) { _castT = .25f; StoryPeople(); } if ((_goalT -= dt) <= 0) { _goalT = .5f; _goal = FindGoal(); }
            for (int i = 0; i < _actors.Count; i++) { var f = _actors[i]; if (f.Says != null && Time.time < f.Said) { if (Project(ui, f.M.P.HeadAt + Vector3.up * .3f, out var a)) { float w = Ui.Width(f.Says, 22) + 32; ui.Round(a.x - w / 2, a.y - 40, w, 36, 12, Pal.Glass); ui.Center(f.Says, a.x, a.y - 22, 22, Pal.Cream); } } else f.Says = null; }
            if (_mode.At != null || Encounters.Holds || _mode.PanelOpen || Hunted || PauseMenu.IsOpen) return false; if (GoalShown && _goal?.At is Vector3 g && Project(ui, g + Vector3.up * 2.05f, out var at)) { float far = Vector3.Distance(g, me); if (far > 2) { ui.Rect(at.x - 8, at.y - 8, 16, 16, Pal.Ink, 45); ui.Rect(at.x - 6, at.y - 6, 12, 12, Pal.Gold, 45); ui.Center(far.ToString("0") + " m", at.x, at.y + 22, 17, Pal.Gold); } }
            if (ActCard()) return true; if (AtEnd && !_later) { Open(Leaf.End); return true; } if (Tale.Job is JobState j) { if (j.Blown) { Open(Leaf.Blown); return true; } if (_goal?.At is Vector3 spot && (spot - me).sqrMagnitude < 2.4f) { _nearStory = true; ui.Prompt(Keys.Name(Act.Use), _goal.Where, "The job: " + j.Def.Title); if (ui.Key(Act.Use)) Open(Leaf.Job); return true; } }
            if (OpenSteps().Any(s => s.Key == "kitchen") && (Spots["kitchen"] - me).sqrMagnitude < 2.2f) { _nearStory = true; ui.Prompt(Keys.Name(Act.Use), "The kitchen", "Staff only. Go in"); if (ui.Key(Act.Use)) Enter(MobPlace.Kitchen); return true; }
            if (Hollis(ui, me)) return true; Actor best = null; float near = 2.3f; for (int i = 0; i < _actors.Count; i++) { var f = _actors[i]; if (f.M.P.Go == null) continue; var d = f.M.P.T.position - me; d.y = 0; float m = d.magnitude; if (m < near && (m < .6f || Mathf.Abs(Mathf.DeltaAngle(_mode.Yaw, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg)) < 42)) { near = m; best = f; } }
            if (best == null) return false; _nearStory = true; ui.Prompt(Keys.Name(Act.Use), "Talk to " + best.R.Name, InCrew(best.R.Id) ? "Your crew: " + Tale.Crew.First(c => c.Id == best.R.Id).Who.Role.ToLowerInvariant() : null); if (ui.Key(Act.Use)) { if (best.M.P.Walking) best.M.P.Stop(); Turn(best.M.P); best.M.P.LookAt(me + Vector3.up * 1.6f, 6); best.M.P.Gesture(); _mode.LookAt(best.M.P.HeadAt); _by = best; if (Gives(best.R.Id)) Greet(best.R.Id); else Open(Leaf.Person); } return true;
        }

        // ---- commands, saving, starting

        /// <summary>A command of the story: booked like everything else, written to the disk at once, and shown.</summary>
        private static Reply Act1(Func<GuestGame, Reply> what) { var r = Do(what); if (!On) return r; _must = true; Orders(); _goalT = _openT = 0; Session.Save(); return r; }
        private static void StoryKeep(SaveSlot s) { if (Tale.On) s.State["story"] = Tale.Chapter + "|" + (Tale.Finished ? "Finished" : _mob.Chapter?.Title ?? (_mob.Act != null && !AtEnd ? _mob.Act.Title : "One question left")) + "|" + _mob.Evening + (_mob.Act != null ? "|" + _mob.Act.Number : ""); else s.State.Remove("story"); }
        public static void StartStory() { if (!On || Tale.On) return; Say(Act1(m => m.StartStory())); _wantKey = ""; }
        /// <summary>From the beginning with a new face. The money on you and in the car stays, the list of finished stories too.</summary>
        internal static void NewStory()
        {
            if (Remote) { Hud.Toast("Only the host can begin a new story", Pal.Gold); return; } decimal boot = My.Boot; Mob.Stand(Me); StoryEnd(); Unwatch(); _mob = GuestGame.New(Session.Rng, _slot.Mob == "light" ? HouseTemper.Light : HouseTemper.Normal, _slot.OneLife); _mob.AddPlayer(Me, Session.Player.Name, Wallet, boot); _mob.Go(Me, MobPlace.Floor); _slot.State.Remove("story_draw"); _slot.State["mob"] = _mob.Save(); _later = false; Begin(); _mode.Put(World.Spawn.Pos, 0); StartStory();
        }
        private static List<string[]> Finished => !_slot.State.TryGetValue("stories", out var s) ? new List<string[]>() : s.Split('\n').Where(l => l != "").Select(l => l.Split('|')).ToList();
        private static void End(string id)
        {
            string name = StoryBook.Endings.First(e => e.Id == id).Name; var r = Do(m => m.ChooseEnding(Me, id)); if (!r.Ok) { Say(r); return; } _slot.State.TryGetValue("stories", out var old); _slot.State["stories"] = old + string.Join("|", name, _mob.Evening, My.Escapes, My.TimesCaught, _mob.Graves.Count, ((long)Tale.Earned).ToString(), DateTime.Now.ToString("yyyy-MM-dd")) + "\n"; if (id == "chair") _slot.State["chair"] = "1"; _ended = r.Message; _must = true; Orders(); Session.Save(); Open(Leaf.Over);
        }
        /// <summary>Eight small lights in the list of saves: how far the story is.</summary>
        public static void Lights(Ui ui, SaveSlot s, float x, float y) { if (s == null || !s.State.TryGetValue("story", out var t)) return; var p = t.Split('|'); if (p.Length < 3 || !int.TryParse(p[0], out int n)) return; int of = 8; if (p.Length > 3 && int.TryParse(p[3], out int act)) { of = 6; n = p[1] == "Finished" ? 6 : act - 1; } for (int i = 0; i < of; i++) { ui.Circle(x + i * 18, y, 7, Pal.Ink); ui.Circle(x + i * 18, y, 5.5f, i < n ? Pal.Gold : i == n ? Pal.Cream : new Color(.28f, .23f, .19f)); } }
        public static string StoryName(SaveSlot s) { if (s == null || !s.State.TryGetValue("story", out var t)) return ""; var p = t.Split('|'); return p.Length < 3 ? "" : p[1] + ", evening " + p[2]; }
    }

    public static partial class Crowd
    {
        /// <summary>Gone at once, for evenings that change while the player is outside.</summary>
        internal static void Vanish(Member g) { if (g == null || !_all.Remove(g)) return; g.Held = false; Leave(g); g.P.Remove(); }
    }
}
