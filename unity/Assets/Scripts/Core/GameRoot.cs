using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

namespace Lbc
{
    /// <summary>One of the big parts of the game: menu, guest, owner. Found by class name.</summary>
    public interface IMode { void Enter(); void Tick(Ui ui, float dt); void Exit(); void Demo(string what); }

    /// <summary>Starts everything and calls everybody once a frame. Also takes the test pictures.</summary>
    public sealed class GameRoot : MonoBehaviour
    {
        public static GameRoot I; public static Ui Ui; public static readonly List<Station> Stations = new List<Station>(); public static IMode Mode { get; private set; } public static bool Testing { get; private set; } public static bool Quitting;
        private static readonly Dictionary<string, IMode> _modes = new Dictionary<string, IMode>(); private Canvas _canvas; private static int _failures; public static RenderTexture ShotTarget;
        private static Func<Plot, bool> _filled = _ => true;

        /// <summary>The number that makes a test run repeatable.</summary>
        public static int Seed => int.Parse(Arg("-seed") ?? "7");
        internal static string Arg(string name) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, name); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }

        /// <summary>False while the house is being built. Loading goes in small steps with a picture after each: the graphics driver gives back what was used for drawing only when a picture is finished, and all in one go it took 7 GB.</summary>
        public static bool Ready { get; private set; } private float _done;
        private IEnumerator Start()
        {
            I = this; string shots = Arg("-shots"), soak = Arg("-soak"), robot = Arg("-robot"); Testing = shots != null || soak != null || robot != null || Arg("-smoke") != null || Arg("-nettest") != null; string folder = Arg("-data") ?? (Testing ? Path.Combine(Path.GetTempPath(), "lbc3d-test-" + Guid.NewGuid().ToString("N").Substring(0, 8)) : Path.Combine(Path.GetDirectoryName(Application.dataPath), "Saves"));
            Application.targetFrameRate = Testing ? -1 : 144; if (!Testing) QualitySettings.vSyncCount = 1; if (Testing) { Application.logMessageReceived += (m, stack, type) => { if (type == LogType.Exception) _failures++; if (type == LogType.Exception && stack.Contains("Lbc.GameRoot+<")) { Debug.Log("TESTRUN broke off: the test itself failed"); Application.Quit(3); } }; QualitySettings.vSyncCount = 0; AudioListener.volume = 0; Session.Rng = new Casino.Core.SeededRng(int.Parse(Arg("-seed") ?? "7")); UnityEngine.Random.InitState(7); }
            _data = Application.dataPath; ReadCode(); Session.Open(folder); Keys.Load(Path.Combine(folder, "keys.json")); Options.Load(); World.Load(Testing ? Arg("-world") : null); Stage.Build(); Options.Apply();
            var cv = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas)) { layer = 5 }; _canvas = cv.GetComponent<Canvas>(); _canvas.renderMode = Testing ? RenderMode.WorldSpace : RenderMode.ScreenSpaceOverlay; /* in test pictures the interface is drawn by its own camera and laid over the room, see Grab */ _canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2 | AdditionalCanvasShaderChannels.TexCoord3;
            Ui = new Ui((RectTransform)cv.transform, true) { ClickSound = () => Sound.Play("button", null, .6f) }; int sees = Stage.Cam.cullingMask; Stage.Cam.cullingMask = 0; yield return null; int built = 0;
            var types = typeof(GameRoot).Assembly.GetTypes(); string only = Arg("-only"); _games = types.Select(t => (t, a: t.GetCustomAttribute<GameAttribute>())).Where(p => p.a != null).ToDictionary(p => p.a.Kind, p => p);
            foreach (var plot in World.Plots)
            {
                if (only != null && !only.Split(',').Any(o => plot.id == o || plot.kind == o)) continue; if (!_games.ContainsKey(plot.kind)) continue;
                float began = Time.realtimeSinceStartup; BuildStation(plot); _done = ++built / (float)World.Plots.Length; bool drew = Time.realtimeSinceStartup - began > .05f; for (int rest = drew ? 10 : 1; rest > 0; rest--) yield return null; /* the driver needs a few pictures to give the memory back */
            }
            Fill(_ => true); yield return null; Sound.Warm(); yield return null; SaveFile.Warm(); yield return null; foreach (Face f in Enum.GetValues(typeof(Face))) { Fonts.Warm(f); yield return null; } yield return Art.Warm(); yield return Lbc.Games.Pazaak.WarmFaces(); yield return Lbc.Games.Scoundrel.WarmFaces(); yield return OwnerMode.FamilyWarm(); Encounters.Warm(); yield return null; yield return GuestMob.Warm(); try { Lbc.Games.Slot.Warm(Stations); } catch (Exception e) { Debug.LogException(e); } yield return null;
            foreach (var t in types) if (typeof(IMode).IsAssignableFrom(t) && !t.IsInterface) _modes[t.Name] = (IMode)Activator.CreateInstance(t);
            Stage.Cam.cullingMask = sees; foreach (var z in World.Zones) for (int turn = 0; turn < 4; turn++) { Stage.Cam.transform.SetPositionAndRotation(new Vector3(z.Area.center.x, 1.66f, z.Area.center.y), Quaternion.Euler(3, turn * 90, 0)); yield return null; } /* one look round every room behind the loading picture: the graphics card prepares a surface when it first sees it, and that stopped the picture for up to 0.2 s */
            yield return GuestMob.WarmRooms(); Ready = true; if (Arg("-peek") != null) Debug.Log("PEEK first: " + _codeRead); if (!Testing && Arg("-watch") == null) Application.wantsToQuit += PauseMenu.MayQuit;
            Go("MenuMode"); if (Arg("-nettest") != null) StartCoroutine(NetTest.Run()); else if (shots != null) StartCoroutine(Shots(shots, Arg("-out"))); else if (soak != null) StartCoroutine(Soak(soak)); else if (robot != null) StartCoroutine(RobotPlay(robot)); else if (Testing) StartCoroutine(Smoke()); else if (Arg("-peek") != null) StartCoroutine(Peek(Arg("-peek"), Arg("-out"))); else if (Arg("-watch") != null) StartCoroutine(WatchTest.Run(Arg("-watch")));
        }

        private static Dictionary<string, (Type t, GameAttribute a)> _games;
        /// <summary>Puts one table with its game into the world.</summary>
        internal static Station BuildStation(Plot plot)
        {
            if (!_games.TryGetValue(plot.kind, out var g)) return null; var s = (Station)Activator.CreateInstance(g.t); s.Plot = plot; s.Title = g.a.Title; s.Root = new GameObject(plot.id).transform; s.Root.SetPositionAndRotation(plot.Pos, plot.Rot);
            try { s.Build(); Crowd.PullIn(s); Stations.Add(s); return s; } catch (Exception e) { Debug.LogError("Station " + plot.id + " failed to build"); Debug.LogException(e); _failures++; Destroy(s.Root.gameObject); return null; }
        }
        internal static void Regrid() => World.BuildGrid(_filled);

        /// <summary>Brings the program files (90 MB) into memory while the house loads. Windows fetches them piece by piece when a piece is first needed, and on a slow disk each of those stopped the picture.</summary>
        private static void ReadCode() => new System.Threading.Thread(() => { try { var clock = System.Diagnostics.Stopwatch.StartNew(); var buffer = new byte[1 << 20]; long all = 0; foreach (string f in Directory.EnumerateFiles(Path.GetDirectoryName(_data), "*.*", SearchOption.AllDirectories)) if (f.EndsWith(".dll") || f.EndsWith(".exe")) using (var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { int n; while ((n = s.Read(buffer, 0, buffer.Length)) > 0) all += n; } _codeRead = $"{all / 1000000} MB of program files read in {clock.Elapsed.TotalSeconds:0.0} s"; } catch (Exception) { /* only a help: the game runs without it */ } }) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal }.Start(); private static string _data, _codeRead = "program files not read yet";

        /// <summary>Which plots have a game on them. The others are empty floor.</summary>
        public static void Fill(Func<Plot, bool> filled) { _filled = filled; foreach (var s in Stations) if (s.Root.gameObject.activeSelf != filled(s.Plot)) s.Root.gameObject.SetActive(filled(s.Plot)); World.BuildGrid(filled); Stage.RefreshProbes(); }
        public static bool IsFilled(Plot p) => _filled(p);
        /// <summary>Changes to a mode by class name: MenuMode, GuestMode, OwnerMode.</summary>
        public static void Go(string mode) { if (!_modes.TryGetValue(mode, out var m)) { Hud.Toast("Not there yet"); return; } PauseMenu.Close(); Mode?.Exit(); Mode = m; Ui?.ClearToasts(); m.Enter(); }
        public static bool HasMode(string mode) => _modes.ContainsKey(mode);
        /// <summary>The line from the eye through the mouse.</summary>
        public static Ray MouseRay(Ui ui) { var c = Stage.Cam; return c.ViewportPointToRay(new Vector3(ui.Mouse.x / ui.W, 1 - ui.Mouse.y / ui.H, 0)); }
        /// <summary>A game's routine broke: note it, never stop the casino.</summary>
        public static void Failed(Station s, Exception e) { _failures++; Debug.LogError($"FAILED {s.Plot.id}: {e.GetType().Name} {e.Message}"); }

        private void Update()
        {
            if (_canvas == null || Ui == null) return; float dt = Mathf.Min(Time.deltaTime, .1f); var cam = Stage.Cam; float h = 1080, w = h * cam.pixelWidth / Mathf.Max(1, cam.pixelHeight); if (!Testing) _canvas.scaleFactor = cam.pixelHeight / h; else { var rt = (RectTransform)_canvas.transform; float k = Stage.UiCam.orthographicSize * 2 / h; rt.sizeDelta = new Vector2(w, h); rt.localScale = new Vector3(k, k, k); rt.SetPositionAndRotation(Stage.UiCam.transform.position + Vector3.forward * 5, Quaternion.identity); Stage.UiCam.aspect = w / h; } Ui.Begin(w, h, !Testing && !WatchTest.On);
            if (!Ready) { Ui.Rect(0, 0, w, h, Color.black); Ui.Center("LUCKY BREAK", w / 2, h / 2 - 40, 84, Pal.Gold, Face.Bold); Ui.Center("Opening the house", w / 2, h / 2 + 34, 28, Pal.Dim); Ui.Rect(w / 2 - 220, h / 2 + 78, 440, 4, new Color(1, 1, 1, .12f)); Ui.Rect(w / 2 - 220, h / 2 + 78, 440 * _done, 4, Pal.Gold); Ui.End(); return; }
            float world = PauseMenu.Frozen ? 0 : dt; Jackpots.Tick(world); Sound.Tick(); Friends.Tick(dt); if (!PauseMenu.Frozen) { DevLine.Tick(Ui); Keys.Shut = PauseMenu.IsOpen; Mode?.Tick(Ui, dt); if (!DevLine.Open) FriendsUi.Draw(Ui, dt); DevLine.Draw(Ui); Keys.Shut = false; } decimal risk = 0; var eye = cam.transform.position;
            foreach (var s in Stations) if (s.Root.gameObject.activeInHierarchy) { float d = (s.Root.position - eye).sqrMagnitude; bool active = s.Seated || d < 100; if (s.Seated || s.Busy || d < 900) s.Step(world, active); if (s.Seated) risk = s.Risk; if (s.Shut > 0) s.Shut -= world; if (s.Dealer != null && d < 400 && (d < 30 || Vector3.Dot(s.Root.position - eye, cam.transform.forward) > 0)) s.Dealer.Tick(world); }
            Session.Tick(world, risk); SaveFile.Tick(); Hud.Draw(Ui, world); PauseMenu.Tick(Ui, dt); Ui.Toasts(); WatchTest.Draw(Ui); Ui.End(); if (!Testing && _canvas.enabled == PauseMenu.Hidden) _canvas.enabled = !PauseMenu.Hidden;
        }
        private void LateUpdate() { if (Ready) Stage.LateTick(); }
        private void OnApplicationQuit() { Quitting = true; Friends.Stop(); if (!Testing) { Session.Save(); Jackpots.Save(); Options.Save(); (Mode as IDisposable)?.Dispose(); SaveFile.Flush(); } }

        // ---- test runs, all without a window: LuckyBreakCasino3D.exe -batchmode -shots "name=view;..." -out folder

        /// <summary>Room and interface as one picture. The interface is taken over black and over white; the difference tells how much of the room shows through.</summary>
        internal static byte[] Grab(int w, int h)
        {
            Color32[] Read(RenderTexture r) { RenderTexture.active = r; var x = new Texture2D(w, h, TextureFormat.RGBA32, false); x.ReadPixels(new Rect(0, 0, w, h), 0, 0); RenderTexture.active = null; var c = x.GetPixels32(); Destroy(x); return c; }
            var ui = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); Stage.UiCam.targetTexture = ui; Color32[] Over(Color c) { Stage.UiCam.backgroundColor = c; Stage.UiCam.Render(); return Read(ui); }
            var room = Read(ShotTarget); var dark = Over(Color.black); var light = Over(Color.white); Stage.UiCam.targetTexture = null; RenderTexture.ReleaseTemporary(ui); var lin = new float[256]; for (int i = 0; i < 256; i++) lin[i] = Mathf.GammaToLinearSpace(i / 255f); var back = new byte[4097]; for (int i = 0; i <= 4096; i++) back[i] = (byte)Mathf.RoundToInt(255 * Mathf.LinearToGammaSpace(i / 4096f));
            byte Mix(byte a, byte d, byte l) => d == 0 && l == 255 ? a : back[(int)(4096 * Mathf.Clamp01(lin[d] + lin[a] * Mathf.Max(0, lin[l] - lin[d])))]; for (int i = 0; i < room.Length; i++) room[i] = new Color32(Mix(room[i].r, dark[i].r, light[i].r), Mix(room[i].g, dark[i].g, light[i].g), Mix(room[i].b, dark[i].b, light[i].b), 255);
            var t = new Texture2D(w, h, TextureFormat.RGB24, false); t.SetPixels32(room); var png = t.EncodeToPNG(); Destroy(t); return png;
        }
        /// <summary>film:plot (or x,z,yaw):eye x,y,z,look x,y,z,fov in the space of the table:seconds before:pictures:frames between (30 a second)[:demo step, or "play" = the player sits there]: one movement as a sheet of small pictures.</summary>
        private IEnumerator Film(string name, string[] v, string dir)
        {
            float F(string x) => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture); if (!(Mode is GuestMode)) Go("GuestMode"); var g = (GuestMode)Mode; g.StandUp(); var s = Stations.FirstOrDefault(x => x.Plot.id == v[1]); Vector3 at; Quaternion turn; if (s != null) { at = s.Root.position; turn = s.Root.rotation; } else { var q = v[1].Split(','); at = new Vector3(F(q[0]), 0, F(q[1])); turn = Quaternion.Euler(0, F(q[2]), 0); }
            var c = v[2].Split(',').Select(F).ToArray(); Vector3 eye = at + turn * new Vector3(c[0], c[1], c[2]), look = Quaternion.LookRotation(at + turn * new Vector3(c[3], c[4], c[5]) - eye).eulerAngles; var cam = new[] { eye.x, eye.y, eye.z, look.y, look.x, c[6] }; Person.Always = name.Contains("_h") ? int.Parse(name.Split(new[] { "_h" }, StringSplitOptions.None)[1]) : -1; Crowd.Fill(at, 3.4f); bool plays = v.Length > 6 && v[6] == "play"; if (v.Length > 6) { g.SitAt(s, 0); if (!plays) s.Demo(int.Parse(v[6])); }
            int n = int.Parse(v[4]), step = int.Parse(v[5]), cols = Mathf.Min(n, n > 12 ? 5 : n > 6 ? 4 : n > 4 ? 3 : 2), rows = (n + cols - 1) / cols, w = 1920 / cols, h = w * 3 / 4; var small = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); var sheet = new Texture2D(w * cols, h * rows, TextureFormat.RGB24, false); FreeCam = cam; Stage.Cam.targetTexture = small; for (int i = (int)(F(v[3]) * 30); i > 0; i--) { if (plays && !s.Busy && i % 20 == 0) s.AutoPlay(); yield return null; }
            for (int k = 0; k < n; k++) { for (int i = 0; i < step; i++) { if (plays && !s.Busy && i % 20 == 0) s.AutoPlay(); yield return null; } yield return new WaitForEndOfFrame(); UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(Stage.Cam, new UnityEngine.Rendering.RenderPipeline.StandardRequest { destination = small }); RenderTexture.active = small; sheet.ReadPixels(new Rect(0, 0, w, h), k % cols * w, (rows - 1 - k / cols) * h); RenderTexture.active = null; }
            Stage.Cam.targetTexture = ShotTarget; Destroy(small); File.WriteAllBytes(Path.Combine(dir, name + ".png"), sheet.EncodeToPNG()); Destroy(sheet); Debug.Log("SHOT " + name);
        }
        private IEnumerator Shots(string list, string dir)
        {
            Directory.CreateDirectory(dir); Time.captureDeltaTime = 1 / 30f; int w = int.Parse(Arg("-w") ?? "1920"), h = int.Parse(Arg("-h") ?? "810"); ShotTarget = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); Stage.Cam.targetTexture = ShotTarget; yield return null; yield return null; Stage.RefreshProbes();
            foreach (string item in list.Split(';'))
            {
                if (item.Trim().Length == 0) continue; var kv = item.Split('='); string[] v = kv[1].Split(':'); FreeCam = null; int frames = 45; if (v[0] == "film") { yield return Film(kv[0], v, dir); continue; }
                try
                {
                    // cam:x,y,z,yaw,pitch[,fov][:seconds]   seat:plot:step[:view[:seconds]]   stand:plot   mode:MenuMode[:what]   walker[:seconds] beside somebody who walks
                    if (v[0] == "cam") { if (!(Mode is GuestMode)) Go("GuestMode"); (Mode as GuestMode).StandUp(); var f = v[1].Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); FreeCam = f; if (v.Length > 2) frames = (int)(float.Parse(v[2], System.Globalization.CultureInfo.InvariantCulture) * 30); }
                    else if (v[0] == "cast") { if (!(Mode is GuestMode)) Go("GuestMode"); (Mode as GuestMode).StandUp(); FreeCam = CastView.Show(v); frames = 40; }
                    else if (v[0] == "walker") { if (!(Mode is GuestMode)) Go("GuestMode"); (Mode as GuestMode).StandUp(); frames = v.Length > 1 ? (int)(float.Parse(v[1], System.Globalization.CultureInfo.InvariantCulture) * 30) : 60; }
                    else if (v[0] == "fans") { if (!(Mode is GuestMode)) Go("GuestMode"); StartCoroutine(Crowd.TestFans(kv[0], v, (GuestMode)Mode)); frames = (int.Parse(v[4]) + (v.Length > 5 ? 3 : 1)) * 30; }
                    else if (v[0] == "chair") { /* chair:blackjack-1:0:1[:6] = sit down on chair 0, step 1, wait 6 seconds */ if (!(Mode is GuestMode)) Go("GuestMode"); var g = (GuestMode)Mode; g.StandUp(); var s = Stations.First(x => x.Plot.id == v[1]); Crowd.TestOnly(s, int.Parse(v[2])); g.SitAt(s); s.Demo(int.Parse(v[3])); if (v.Length > 4) frames = (int)(float.Parse(v[4], System.Globalization.CultureInfo.InvariantCulture) * 30); }
                    else if (v[0] == "seat" || v[0] == "stand") { if (!(Mode is GuestMode)) Go("GuestMode"); var g = (GuestMode)Mode; g.StandUp(); var s = Stations.First(x => x.Plot.id == v[1]); if (v[0] == "stand") g.StandBefore(s); else { g.SitAt(s, v.Length > 3 ? int.Parse(v[3]) : 0); s.Demo(int.Parse(v[2])); if (v.Length > 4) frames = (int)(float.Parse(v[4], System.Globalization.CultureInfo.InvariantCulture) * 30); } }
                    else if (v[0] == "meet") { /* meet:<encounter>:<seconds>[:answers[:plot]] */ if (!(Mode is GuestMode)) Go("GuestMode"); frames = (int)(float.Parse(v[2], System.Globalization.CultureInfo.InvariantCulture) * 30); if (!EncounterTest.Stage(v[1], v.Length > 3 ? v[3] : null, v.Length > 4 ? v[4] : null)) Debug.LogError("SOAK SHOT could not start " + v[1]); }
                    else if (v[0] == "up") { /* up:<cheat scene or guard>:<seconds>, on the second floor */ if (!(Mode is GuestMode)) Go("GuestMode"); frames = (int)(float.Parse(v[2], System.Globalization.CultureInfo.InvariantCulture) * 30); GuardTest.Upstairs(v[1]); }
                    else { Go(v[1]); if (v.Length > 2) Mode.Demo(v[2]); if (v.Length > 3) frames = (int)(float.Parse(v[3], System.Globalization.CultureInfo.InvariantCulture) * 30); }
                }
                catch (Exception e) { Debug.LogError("SHOT " + kv[0] + " failed: " + e); _failures++; continue; }
                for (int i = 0; i < frames; i++) { if (v[0] == "walker") FreeCam = Crowd.BesideWalker(i == frames - 24 && frames > 24); if (v[0] == "cast") CastView.Frame(v[2], 1 / 30f); if (v[0] == "meet") EncounterTest.Frame(1 / 30f); if (v[0] == "up" && v[1] != "guard") FreeCam = GuardTest.Beside() ?? FreeCam; yield return null; } yield return new WaitForEndOfFrame(); Canvas.ForceUpdateCanvases(); foreach (var c in Camera.allCameras.Where(c => c != Stage.UiCam && c != Stage.Cam).OrderBy(c => c.depth)) c.Render(); UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(Stage.Cam, new UnityEngine.Rendering.RenderPipeline.StandardRequest { destination = ShotTarget }); // batch mode draws nothing by itself; this request includes the interface
                if (kv[0].StartsWith("bench"))
                { // picture time with everything the game draws in one frame: mirror, room, table lamp; the read-back waits for the graphics card
                    var px = new Texture2D(1, 1, TextureFormat.RGBA32, false); var watch = new System.Diagnostics.Stopwatch(); double cpu = 0; int calls = 60; for (int i = 0; i < calls + 5; i++) { if (i == 5) { watch.Start(); cpu = 0; } double at = Time.realtimeSinceStartupAsDouble; foreach (var c in Camera.allCameras.Where(c => c != Stage.Cam).OrderBy(c => c.depth)) c.Render(); UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(Stage.Cam, new UnityEngine.Rendering.RenderPipeline.StandardRequest { destination = ShotTarget }); cpu += Time.realtimeSinceStartupAsDouble - at; RenderTexture.active = ShotTarget; px.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); RenderTexture.active = null; }
                    Debug.Log($"SOAK BENCH {kv[0]} {w}x{h}: {watch.Elapsed.TotalMilliseconds / calls:0.0} ms a picture, {cpu / calls * 1000:0.0} ms of it processor"); var logic = new System.Diagnostics.Stopwatch(); logic.Start(); for (int i = 0; i < 60; i++) { Update(); LateUpdate(); } Debug.Log($"SOAK BENCH {kv[0]}: {logic.Elapsed.TotalMilliseconds / 60:0.0} ms game code a frame");
                }
                File.WriteAllBytes(Path.Combine(dir, kv[0] + ".png"), Grab(w, h)); Debug.Log("SHOT " + kv[0]);

            }
            Done();
        }
        /// <summary>How fast the real window runs with the brake off: "cam:x,y,z,yaw,pitch" stands still for 6 seconds, "tour:60" walks through the house.</summary>
        private IEnumerator Pace(string name, string[] v)
        {
            if (!(Mode is GuestMode)) Go("GuestMode"); (Mode as GuestMode).StandUp(); int sync = QualitySettings.vSyncCount, target = Application.targetFrameRate; QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
            var way = v[0] == "cam" ? null : v.Length > 2 && v[2] == "6" ? new[] { new[] { -750f, -20, 0 }, new[] { -750f, -8, 0 }, new[] { -752f, 3, 0 }, new[] { -756f, 9, -30 }, new[] { -757.5f, 15.5f, 0 }, new[] { -752f, 18.8f, 40 }, new[] { -748.6f, 17, 60 }, new[] { -742f, 14, 60 }, new[] { -739.4f, 18.4f, 20 }, new[] { -733.6f, 17.6f, 150 }, new[] { -734f, 9.4f, 180 }, new[] { -736f, 4, 180 }, new[] { -738.6f, -.2f, 250 }, new[] { -744f, -.4f, 270 }, new[] { -757f, -.4f, 270 }, new[] { -762f, -.4f, 300 }, new[] { -764.6f, 4.6f, 350 }, new[] { -764f, 9.4f, 330 }, new[] { -767f, 17.4f, 90 }, new[] { -761.4f, 18.6f, 120 }, new[] { -764f, 7.4f, 180 }, new[] { -762.4f, -1, 140 }, new[] { -757f, -.4f, 90 }, new[] { -750f, -5, 180 }, new[] { -750f, -14.4f, 270 }, new[] { -757.4f, -14.4f, 290 }, new[] { -766f, -17, 40 }, new[] { -757.4f, -14.4f, 90 }, new[] { -743f, -14.4f, 60 }, new[] { -736f, -12, 60 } } /* floor 6 */ : v.Length > 2 && v[2] == "5" ? new[] { new[] { -600f, -20, 0 }, new[] { -601.5f, -13.4f, 300 }, new[] { -608f, -13.4f, 270 }, new[] { -613.2f, -11.4f, 270 }, new[] { -613.4f, -6, 0 }, new[] { -609.4f, -.6f, 60 }, new[] { -609, 7.8f, 330 }, new[] { -613.2f, 13, 0 }, new[] { -611, 17.8f, 270 }, new[] { -600, 17.8f, 90 }, new[] { -587f, 17.8f, 90 }, new[] { -586.8f, 14, 180 }, new[] { -588.2f, 7.4f, 180 }, new[] { -590.2f, 2.9f, 160 }, new[] { -586.6f, .6f, 160 }, new[] { -586.6f, -6, 180 }, new[] { -588, -13.4f, 90 }, new[] { -593.6f, -13.4f, 270 } } /* floor 5 */ : v.Length > 2 && v[2] == "4" ? new[] { new[] { -450f, -20, 0 }, new[] { -453.7f, -10, 0 }, new[] { -453f, -4, 30 }, new[] { -453f, 2, 330 }, new[] { -460f, 2, 270 }, new[] { -462.5f, 6, 300 }, new[] { -463.6f, 10, 0 }, new[] { -459f, 12, 60 }, new[] { -450f, 14.5f, 0 }, new[] { -441f, 14, 120 }, new[] { -436.4f, 9, 180 }, new[] { -438.5f, 2, 120 }, new[] { -436.4f, -6, 180 }, new[] { -438.5f, -12.6f, 200 }, new[] { -446f, -13, 270 }, new[] { -454f, -13, 270 }, new[] { -461.5f, -14, 200 } } /* floor 4 */ : v.Length > 2 ? new[] { new[] { -300f, -20, 0 }, new[] { -302f, -4, 0 }, new[] { -306f, 0, -90 }, new[] { -312f, -1, -120 }, new[] { -312f, 4, -20 }, new[] { -311f, 12, 0 }, new[] { -304f, 11, 90 }, new[] { -296f, 11, 90 }, new[] { -289f, 12, 120 }, new[] { -288f, 4, 180 }, new[] { -288f, -1, 200 }, new[] { -294f, 0, 270 }, new[] { -300f, 6, 180 }, new[] { -300f, -18, 180 }, new[] { -291f, -18, 60 }, new[] { -309f, -18, 300 } } /* floor 3 */ : new[] { new[] { 0f, -27, 0 }, new[] { 0f, -18, 0 }, new[] { -9f, -17, -30 }, new[] { -15.6f, -14, -10 }, new[] { -15.6f, 6, 0 }, new[] { -10f, 12, 90 }, new[] { 0f, 12, 90 }, new[] { 10f, 12, 120 }, new[] { 14f, 4, 170 }, new[] { 14f, -10, 180 }, new[] { 8f, -17, 250 }, new[] { 0f, -18, 330 }, new[] { 0f, -4, 0 }, new[] { -4f, 10, 200 }, new[] { 0f, -18, 180 } };
            var f = way == null ? v[1].Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray() : new[] { 0, 1.66f, -27, 0, 3f }; if (way == null) FreeCam = f; float time = way == null ? 6 : float.Parse(v[1]); yield return new WaitForSecondsRealtime(3);
            int jumps = 0; var all = new List<float>(); float start = Time.realtimeSinceStartup, last = start; while (last - start < time)
            {
                if (way != null) { float at = (last - start) / time * (way.Length - 1); int i = Mathf.Min((int)at, way.Length - 2); float k = at - i; if (v.Length > 2 && Floors.Now != int.Parse(v[2])) { if (++jumps > 3) { Debug.LogError($"FAILED PEEK {name}: does not stay on floor {v[2]}, back on {Floors.Now}"); break; } Session.Wallet.ApplyRound(0, 1300000); Debug.Log($"PEEK {name}: from floor {Floors.Now} to {v[2]}, second {last:0}"); Floors.Jump(int.Parse(v[2])); Debug.Log($"PEEK {name}: on floor {Floors.Now}"); start = last = Time.realtimeSinceStartup; yield return new WaitForSecondsRealtime(4); start = last = Time.realtimeSinceStartup; all.Clear(); } (Mode as GuestMode).PutAt(new Vector3(Mathf.Lerp(way[i][0], way[i + 1][0], k), 0, Mathf.Lerp(way[i][1], way[i + 1][1], k)), Mathf.LerpAngle(way[i][2], way[i + 1][2], k)); }
                yield return null; float now = Time.realtimeSinceStartup; all.Add((now - last) * 1000); last = now;
            }
            all.Sort(); float P(float q) => all[Mathf.Min(all.Count - 1, (int)(all.Count * q))]; Debug.Log($"PEEK {name} {Screen.width}x{Screen.height}: {all.Count / (last - start):0} pictures a second without brake; {all.Average():0.0} ms, 1 in 100 above {P(.99f):0.0}, worst {all[all.Count - 1]:0.0}; {all.Count(x => x > 16.7f)} of {all.Count} above 16.7, {all.Count(x => x > 33.4f)} above 33.4");
            QualitySettings.vSyncCount = sync; Application.targetFrameRate = target;
        }
        /// <summary>-peek "name=view;..." -out folder: the real game in its real window takes pictures of itself, exactly as the player sees it. Started by tools\peek.ps1 on a desktop nobody sees.</summary>
        private IEnumerator Peek(string list, string dir)
        {
            Directory.CreateDirectory(dir); AudioListener.volume = 0; yield return new WaitForSecondsRealtime(2);
            foreach (string item in list.Split(';'))
            {
                var kv = item.Split('='); string[] v = kv[1].Split(':'); FreeCam = null; if (v[0] == "cam" || v[0] == "tour") { yield return Pace(kv[0], v); yield return new WaitForEndOfFrame(); var shot = ScreenCapture.CaptureScreenshotAsTexture(); File.WriteAllBytes(Path.Combine(dir, kv[0] + ".png"), shot.EncodeToPNG()); Destroy(shot); continue; }
                try { if (v[0] == "seat") { if (!(Mode is GuestMode)) Go("GuestMode"); var g = (GuestMode)Mode; g.StandUp(); var s = Stations.First(x => x.Plot.id == v[1]); g.SitAt(s, 0); s.Demo(int.Parse(v[2])); } else { if (v[1] == "OwnerMode" && Saves.House == null && Saves.Houses.Count > 0) Saves.House = Saves.Houses[0]; /* peek.ps1 -Saves: a copy of real saves */ Go(v[1]); if (v.Length > 2) Mode.Demo(v[2]); } } catch (Exception e) { Debug.LogError("PEEK " + kv[0] + " failed: " + e); continue; }
                if (v[0] == "floors") { yield return FloorTest.Run(v[1]); _failures += FloorTest.Bad; continue; }
                if (Mode is OwnerMode own && v.Length > 2 && v[2].StartsWith("place-") && (v[2] == "place-pace" || v[2].StartsWith("place-first"))) { own.CloseOnly = v[2] == "place-first-close"; yield return v[2] == "place-pace" ? own.PlacePace() : own.PlaceFirst(); } yield return new WaitForSecondsRealtime(2.5f); int n = Time.frameCount; float t = Time.realtimeSinceStartup; yield return new WaitForSecondsRealtime(2); Debug.Log($"PEEK {kv[0]} {Screen.width}x{Screen.height}: {(Time.frameCount - n) / (Time.realtimeSinceStartup - t):0} pictures a second"); yield return new WaitForEndOfFrame(); var x = ScreenCapture.CaptureScreenshotAsTexture(); File.WriteAllBytes(Path.Combine(dir, kv[0] + ".png"), x.EncodeToPNG()); Destroy(x);
            }
            Debug.Log("PEEK finished"); Application.Quit();
        }
        public static float[] FreeCam;

        /// <summary>-soak "plot:rounds;plot:rounds" plays by itself and checks the money.</summary>
        private IEnumerator Soak(string list)
        {
            Station.Fast = true; Time.captureDeltaTime = .1f; Go("GuestMode"); var g = (GuestMode)Mode;
            foreach (string item in list.Split(';'))
            {
                var kv = item.Split(':'); if (kv[0] == "up") { g.StandUp(); /* the chair goes away with its floor */ Session.Wallet.ApplyRound(0, 200000); Floors.Jump(int.Parse(kv[1])); yield return null; yield return null; continue; } /* what follows is on this floor */ int want = int.Parse(kv[1]); var s = Stations.FirstOrDefault(x => x.Plot.id == kv[0]); if (s == null) { Debug.LogError("SOAK no station " + kv[0]); _failures++; continue; }
                g.StandUp(); g.SitAt(s, 0); int from = s.Rounds, stuck = 0, last = from, bad = _failures; decimal staked = 0, back = 0; Action<decimal, decimal, bool> note = (a, b, c) => { staked += a; back += b; }; Session.RoundDone += note; int frames = 0; decimal start = Session.Balance, borrowed = 0, purse = Purse.Total;
                while (s.Rounds - from < want && frames < want * 400 + 2000)
                {
                    if (Session.Balance < 50 && !s.Busy && s.CanLeave) { decimal add = 100000; Session.Wallet.ApplyRound(0, add); borrowed += add; }
                    if (!s.Busy) { try { s.AutoPlay(); } catch (Exception e) { Failed(s, e); Debug.LogException(e); break; } }
                    if (s.Rounds == last) { if (++stuck > 1500) { Debug.LogError("SOAK " + kv[0] + " got stuck after " + (last - from) + " rounds"); _failures++; break; } } else { stuck = 0; last = s.Rounds; } frames++; yield return null;
                }
                Session.RoundDone -= note; bool ok = Math.Abs(start + borrowed + Purse.Total - purse - staked + back - Session.Balance) < .000000001m; /* thirds of a cent round off in the 23rd digit */ if (!ok) _failures++; Debug.Log($"SOAK {kv[0]}: {s.Rounds - from} rounds, staked {staked}, returned {back} ({(staked > 0 ? back / staked * 100 : 0):0.0} %), money {(ok ? "adds up" : "DOES NOT ADD UP, off by " + (Session.Balance - (start + borrowed - staked + back)))}, {_failures - bad} failures");
            }
            Done();
        }
        /// <summary>-robot "plot:seconds;owner:seconds;walk:seconds;life:seconds" plays with a made-up mouse and keyboard, clicking buttons and felts at random.</summary>
        private IEnumerator RobotPlay(string list)
        {
            Ui.Robot = true; Time.captureDeltaTime = 1 / 30f; var r = new System.Random(int.Parse(Arg("-seed") ?? "7")); yield return null; yield return null; Go("GuestMode"); yield return null;
            foreach (string item in list.Split(';'))
            {
                var kv = item.Split(':'); if (kv[0] == "trouble") { Encounters.SetLevel(int.Parse(kv[1])); continue; } if (kv[0] == "up") { /* what follows happens on this floor */ if (!(Mode is GuestMode)) Go("GuestMode"); Session.Wallet.ApplyRound(0, 20000); Floors.Jump(int.Parse(kv[1])); yield return null; continue; } if (kv[0] == "owner2") { yield return OwnerTest.Run(kv[1]); _failures += OwnerTest.Bad; continue; } if (kv[0] == "tutorial") { yield return TutorialTest.Run(kv[1]); _failures += TutorialTest.Bad; continue; } if (kv[0] == "family") { yield return FamilyTest.Run(kv[1]); _failures += FamilyTest.Bad; continue; } if (kv[0] == "acts") { yield return ActTest.Run(kv[1]); _failures += ActTest.Bad; continue; } if (kv[0] == "floors") { yield return FloorTest.Run(kv[1]); _failures += FloorTest.Bad; continue; } if (kv[0] == "shell") { yield return ShellTest.Run(kv[1]); _failures += ShellTest.Bad; continue; } if (kv[0] == "mob") { yield return MobTest.Run(kv[1]); _failures += MobTest.Bad; continue; } if (kv[0] == "meet") { yield return EncounterTest.Run(); _failures += EncounterTest.Bad; continue; } if (kv[0] == "guards") { yield return GuardTest.Run(kv[1]); _failures += GuardTest.Bad; continue; } if (kv[0] == "place") { yield return PlaceTest.Run(kv[1]); _failures += PlaceTest.Bad; continue; } int bad = _failures, clicks = 0, buttons = 0, keys = 0, frames = (int)(float.Parse(kv[1]) * 30); decimal staked = 0, back = 0, added = 0; Action<decimal, decimal, bool> note = (a, b, c) => { staked += a; back += b; }; var used = new HashSet<string>(); Application.LogCallback hear = (m, st, ty) => { };
                if (kv[0] == "owner") { Go("OwnerMode"); } else if (Mode is GuestMode == false) Go("GuestMode"); var g = Mode as GuestMode; Station s = null; if (kv[0] != "owner" && kv[0] != "walk" && kv[0] != "life") { s = Stations.FirstOrDefault(x => x.Plot.id == kv[0]); if (s == null) { Debug.LogError("SOAK ROBOT no station " + kv[0]); _failures++; continue; } if (Session.Balance < 5000) Session.Wallet.ApplyRound(0, 5000); g.StandUp(); g.SitAt(s, 0); }
                Session.RoundDone += note; Application.logMessageReceived += hear; decimal start = Session.Balance, debt = Session.Wallet.Debt, purse = Purse.Total; int rounds = s?.Rounds ?? 0, left = 0, shown = 0; float far = 0; var from = Stage.Cam.transform.position;
                for (int i = 0; i < frames; i++)
                {
                    Ui.RobotClick = Ui.RobotRight = false; Ui.RobotKey = KeyCode.None; if (kv[0] == "life") Crowd.Watch(i == 0); else if (kv[0] == "walk") { if (i % 40 == 0) { Ui.RobotHeld.Clear(); Ui.RobotHeld.Add(new[] { KeyCode.W, KeyCode.W, KeyCode.A, KeyCode.D, KeyCode.S }[r.Next(5)]); if (r.Next(2) == 0) Ui.RobotHeld.Add(KeyCode.LeftShift); g.Turn(r.Next(-70, 70)); } var at = Stage.Cam.transform.position; at.y = 0; far = Mathf.Max(far, (at - from).magnitude); if (World.ZoneAt(at) == null && !Floors.Cabin(at)) { Debug.LogError("SOAK ROBOT left the building at " + at); _failures++; } }
                    else if (i % 4 == 0)
                    {
                        var seen = Ui.Seen.Where(b => b.label != "Stand up" && b.label != "Main menu" && b.label != "Quit to Windows" && b.label != "Quit" && b.label != "Back" && !(kv[0] == "owner" && b.label.StartsWith("Fire"))).ToList(); bool mouse = seen.Count == 0 || r.Next(100) < 45; var open = seen.FirstOrDefault(b => b.label.StartsWith("Open the doors")); if (kv[0] == "owner" && (seen.Count < 3 || r.Next(14) == 0)) { var all = Keys.All.Where(d => !d.Later && d.Now[0] != KeyCode.None).ToList(); Ui.RobotKey = seen.Count < 3 && r.Next(2) == 0 ? KeyCode.Escape : all[r.Next(all.Count)].Now[0]; keys++; }
                        if (mouse) Ui.RobotMouse = new Vector2((float)(.12 + r.NextDouble() * .76) * Ui.W, (float)(.12 + r.NextDouble() * .72) * Ui.H); else { var b = open.label != null && r.Next(3) == 0 ? open : seen[r.Next(seen.Count)]; Ui.RobotMouse = b.at; used.Add(b.label); buttons++; }
                    }
                    else if (i % 4 == 2) { if (r.Next(12) == 0) Ui.RobotRight = true; else { Ui.RobotClick = true; clicks++; } }
                    yield return null; if (kv[0] != "owner" && Guards.Barred) { /* shown out after its last warning: straight back in, or it would click on to the menu and start another player */ shown++; Guards.TestPass(3); Guards.TestGoIn(); if (s == null) Floors.SlipNow(); } if (s != null && !s.Seated) { left++; g.SitAt(s, 0); } if (kv[0] == "owner" && !(Mode is OwnerMode)) { left++; Go("OwnerMode"); }
                }
                Ui.RobotClick = Ui.RobotRight = false; Ui.RobotMouse = new Vector2(-999, -999); Ui.RobotHeld.Clear(); for (int i = 0; s != null && i < 3000 && (s.Busy || !s.CanLeave); i++) { if (!s.Busy) s.AutoPlay(); yield return null; }
                Application.logMessageReceived -= hear; Session.RoundDone -= note; string money = ""; if (kv[0] != "owner" && Mode != g) { Debug.LogError("SOAK ROBOT " + kv[0] + " ended up in another game"); _failures++; } if (s != null) { bool ok = Math.Abs(start + added + Purse.Total - purse - staked + back + (Session.Wallet.Debt - debt) - Session.Balance) < .000000001m; if (!ok) _failures++; if (s.Rounds == rounds) { _failures++; money = "NO ROUND PLAYED, "; } money += $"{s.Rounds - rounds} rounds, staked {staked}, returned {back}, money {(ok ? "adds up" : "DOES NOT ADD UP " + (Session.Balance - (start - staked + back)))}, "; g.StandUp(); }
                if (kv[0] == "life") _failures += Crowd.Report(); if (kv[0] != "owner") Debug.Log(Encounters.Report());
                Debug.Log($"SOAK ROBOT {kv[0]}: {clicks} clicks, {keys} keys, {buttons} on {used.Count} different buttons, {money}{(kv[0] == "walk" ? $"walked up to {far:0.0} m, " : "")}{(left > 0 ? left + " times left, " : "")}{(shown > 0 ? shown + " times shown out, " : "")}{_failures - bad} failures" + (Arg("-names") != null || s != null && s.Rounds == rounds ? "  [" + string.Join(", ", used) + "]" : ""));
            }
            Done();
        }
        /// <summary>-smoke 1: every station once through all demo steps, all modes entered.</summary>
        private IEnumerator Smoke()
        {
            Time.captureDeltaTime = 1 / 30f; foreach (var m in _modes.Keys.ToList()) { Go(m); for (int i = 0; i < 20; i++) yield return null; } Go("GuestMode"); var g = (GuestMode)Mode;
            foreach (var s in Stations) for (int step = 0; step < 3; step++) { try { g.StandUp(); g.SitAt(s, 0); s.Demo(step); } catch (Exception e) { Failed(s, e); Debug.LogException(e); } for (int i = 0; i < 12 || i < 1500 && s.Busy; i++) yield return null; /* a player cannot get up in the middle of a round */ }
            yield return RoomClosed(); Done();
        }
        /// <summary>The room closes in the middle of a round (a friend who is the host goes): nobody sits there any more, no money comes from it, and the same game can be played again.</summary>
        private IEnumerator RoomClosed()
        {
            var seen = new HashSet<string>(); for (int floor = 1; floor <= HouseRules.Built; floor++)
            {
                if (!(Mode is GuestMode)) Go("GuestMode"); (Mode as GuestMode).StandUp(); Session.Wallet.ApplyRound(0, 200000); Floors.Jump(floor); yield return null; yield return null;
                foreach (string id in Stations.Where(x => x.Plot.kind != "slot" && seen.Add(x.Plot.kind)).Select(x => x.Plot.id).ToList())
                {
                    if (!(Mode is GuestMode)) Go("GuestMode"); if (Floors.Now != floor) Floors.Jump(floor); yield return null; var s = Stations.First(x => x.Plot.id == id); var g = (GuestMode)Mode; g.StandUp(); g.SitAt(s, 0); decimal had = Session.Balance; for (int i = 0; i < 400 && s.CanLeave; i++) { if (!s.Busy) s.AutoPlay(); yield return null; } bool ran = !s.CanLeave;
                    Go("MenuMode"); yield return null; string bad = s.Seated ? "somebody still sits there" : PauseMenu.WhyStay != "" ? "the game may not be closed: " + PauseMenu.WhyStay : Session.Balance > had ? $"money came from it: {had} -> {Session.Balance}" : ""; for (int i = 0; i < 60; i++) yield return null;
                    Go("GuestMode"); if (Floors.Now != floor) Floors.Jump(floor); yield return null; s = Stations.First(x => x.Plot.id == id); g = (GuestMode)Mode; g.StandUp(); g.SitAt(s, 0); int rounds = s.Rounds; for (int i = 0; i < 4000 && (s.Rounds == rounds || !s.CanLeave); i++) { if (!s.Busy) s.AutoPlay(); yield return null; } if (bad == "" && s.Rounds == rounds) bad = "no round any more"; g.StandUp();
                    if (bad != "") { Debug.LogError($"FAILED room closed at {id}: {bad}"); _failures++; } else Debug.Log($"SOAK CLOSED {id}: {(ran ? "in the middle of a round" : "between rounds")}, played again");
                }
            }
            (Mode as GuestMode)?.StandUp();
        }
        internal static void Done() { Debug.Log($"TESTRUN finished with {_failures} failures"); Application.Quit(_failures == 0 ? 0 : 2); }
    }
}
