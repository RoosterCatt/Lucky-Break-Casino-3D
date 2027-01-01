using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Lbc
{
    /// <summary>Settings of the player and their pages: Sound, Picture, Play, Keys. Everything works at once and is kept in Saves\options.json.</summary>
    public static class Options
    {
        [Serializable] private class Data { public float effects = .8f, music = .45f, room = .6f, bright = 1, mouse = 1, scale = 1, fov = 66, text = 1; public bool mirrors = true, bob = true, smooth = true, shadows = true, rate, flip, words = true, tutorial = true; public int voice = 1; public bool listen = true; public string mic = ""; public float friends = .8f; public int quality = 2, people = 2, limit = 0, mob = 0, width = 1600, height = 675; public int version = 2; }
        private static Data _d = new Data(); private static string Path => System.IO.Path.Combine(Session.Folder, "options.json");
        public static float Mouse { get => _d.mouse; set => _d.mouse = value; } public static bool Bob { get => _d.bob; set => _d.bob = value; } public static bool FlipMouse => _d.flip;
        /// <summary>Field of view while walking, 50 to 90.</summary>
        public static float View => _d.fov; public static float TextSize => _d.text; public static bool ShowRate => _d.rate;
        /// <summary>My voice for friends: 0 off, 1 hold a key, 2 always on. The microphone by name, "" = the standard one. Loudness of friends.</summary>
        public static int VoiceMode { get => _d.voice; set => _d.voice = value; } /// <summary>The house may listen to what I say; off: only to what I write.</summary>
        public static bool VoiceWords { get => _d.listen; set => _d.listen = value; } public static string VoiceMic { get => _d.mic; set => _d.mic = value; } public static float VoiceFriends { get => _d.friends; set => _d.friends = value; }
        /// <summary>Lines of what people say on the screen.</summary>
        public static bool Subtitles => _d.words; /// <summary>A new house asks whether the owner wants the tutorial.</summary>
        public static bool AskTutorial { get => _d.tutorial; set => _d.tutorial = value; }
        /// <summary>What a new profile or house starts with: full, light, quiet.</summary>
        public static string Mob => Mobs[Mathf.Clamp(_d.mob, 0, 2)]; public static readonly string[] Mobs = { "full", "light", "quiet" };
        /// <summary>How many of the people of the room are there: 0.45 to 1.</summary>
        public static float People => _d.people == 0 ? .45f : _d.people == 1 ? .72f : 1;

        public static void Load()
        {
            _d = new Data(); try { if (File.Exists(Path)) _d = JsonUtility.FromJson<Data>(File.ReadAllText(Path)) ?? _d; } catch { try { File.Copy(Path, Path + ".damaged", true); } catch { } SaveFile.Notes.Add("The settings could not be read. The standard is used."); _d = new Data(); }
            float C(float v, float a, float b, float standard) => float.IsNaN(v) ? standard : Mathf.Clamp(v, a, b); _d.effects = C(_d.effects, 0, 1, .8f); _d.music = C(_d.music, 0, 1, .45f); _d.room = C(_d.room, 0, 1, .6f); _d.bright = C(_d.bright, .6f, 1.4f, 1); _d.mouse = C(_d.mouse, .3f, 2, 1); _d.scale = C(_d.scale, .5f, 1, 1); _d.fov = C(_d.fov, 50, 90, 66); _d.text = C(_d.text, 1, 1.2f, 1); _d.limit = Mathf.Clamp(_d.limit, 0, Limits.Length - 1); _d.people = Mathf.Clamp(_d.people, 0, 2); _d.quality = Mathf.Clamp(_d.quality, 0, 3); _d.voice = Mathf.Clamp(_d.voice, 0, 2); _d.mic ??= ""; _d.friends = C(_d.friends, 0, 1, .8f);
            Sound.Effects = _d.effects; Sound.Music = _d.music; Sound.Room = _d.room; Stage.Mirrors = _d.mirrors; Stage.Brightness = _d.bright;
        }
        public static void Save() { _d.effects = Sound.Effects; _d.music = Sound.Music; _d.room = Sound.Room; _d.bright = Stage.Brightness; _d.mirrors = Stage.Mirrors; _d.version = 2; SaveFile.Send(Path, JsonUtility.ToJson(_d)); }
        private static readonly int[] Limits = { 0, 30, 60, 120, -1 }; private static readonly string[] LimitNames = { "Like the screen", "30", "60", "120", "None" };
        /// <summary>Hands the picture settings to Unity. Call once the camera is there.</summary>
        public static void Apply()
        {
            Stage.SetBrightness(Stage.Brightness); var cam = Stage.Cam.GetUniversalAdditionalCameraData(); cam.antialiasing = _d.smooth ? AntialiasingMode.SubpixelMorphologicalAntiAliasing : AntialiasingMode.None; cam.renderShadows = _d.shadows; var urp = UniversalRenderPipeline.asset; if (urp != null) urp.msaaSampleCount = _d.smooth ? 4 : 1; if (urp != null && !Mathf.Approximately(urp.renderScale, _d.scale)) urp.renderScale = _d.scale;
            if (GameRoot.Testing) return; int l = Limits[_d.limit]; QualitySettings.vSyncCount = l == 0 ? 1 : 0; Application.targetFrameRate = l == 0 ? -1 : l;
        }
        private static void Preset(int q) { _d.quality = q; if (q == 3) return; _d.scale = q == 0 ? .7f : q == 1 ? .85f : 1; _d.smooth = q > 0; _d.shadows = q > 0; Stage.Mirrors = q == 2; _d.people = q; Apply(); }
        public static void ToggleWindow() { if (Screen.fullScreen) Screen.SetResolution(_d.width, _d.height, false); else { var r = Screen.currentResolution; Screen.SetResolution(r.width, r.height, FullScreenMode.FullScreenWindow); } }

        // ---- the pages

        private static readonly string[] Pages = { "Sound", "Picture", "Play", "Keys", "Voice" }; private static int _page; private static readonly (int w, int h)[] Sizes = { (1280, 540), (1280, 720), (1600, 675), (1600, 900), (1920, 810), (1920, 1080), (2560, 1080) };
        public static void Open(string page = null) { int i = Array.FindIndex(Pages, p => p.Equals(page, StringComparison.OrdinalIgnoreCase)); if (i >= 0) _page = i; KeyPage.Open(); }
        private static string Pc(float v) => Mathf.RoundToInt(v * 100) + " %";
        /// <summary>The settings; true when closed.</summary>
        public static bool Draw(Ui ui)
        {
            ui.Navigate(); ui.Modal(); float w = _page == 3 ? 1380 : 940, h = _page == 3 ? 900 : 760, x = ui.W / 2 - w / 2, y = ui.H / 2 - h / 2; ui.Panel(x, y, w, h); ui.Center("Settings", ui.W / 2, y + 52, 44, Pal.Gold, Face.Serif); bool ask = _page == 3 && KeyPage.Asking;
            for (int i = 0; i < 5; i++) if (ui.Button(ui.W / 2 - 428 + i * 172, y + 92, 162, 50, Pages[i], !ask, Act.None, _page == i)) { _page = i; KeyPage.Open(); } float l = x + 60, r = x + w / 2 + 20, cw = w / 2 - 80, t = y + 200;
            if (_page == 0) { Sound.Effects = ui.Slider(l, t, w - 120, Sound.Effects, "Sounds", Pc(Sound.Effects)); Sound.Music = ui.Slider(l, t + 90, w - 120, Sound.Music, "Music", Pc(Sound.Music)); Sound.Room = ui.Slider(l, t + 180, w - 120, Sound.Room, "Room noise", Pc(Sound.Room)); }
            else if (_page == 1)
            {
                float bright = .6f + ui.Slider(l, t, cw, (Stage.Brightness - .6f) / .8f, "Brightness", Pc(Stage.Brightness)) * .8f; if (bright != Stage.Brightness) Stage.SetBrightness(bright); float scale = Mathf.Round((.5f + ui.Slider(r, t, cw, (_d.scale - .5f) / .5f, "Sharpness of the room", Pc(_d.scale)) * .5f) * 20) / 20; if (scale != _d.scale) { _d.scale = scale; _d.quality = 3; Apply(); }
                int q = Choice(ui, l, t + 62, w - 120, "Quality", _d.quality, "Low", "Middle", "High", "Own"); if (q != _d.quality) Preset(q); int p = Choice(ui, l, t + 140, w - 120, "People in the room", _d.people, "Few", "Some", "Many"); if (p != _d.people) { _d.people = p; _d.quality = 3; }
                int m = Choice(ui, l, t + 218, w - 120, "Pictures a second, at most", _d.limit, LimitNames); if (m != _d.limit) { _d.limit = m; Apply(); }
                float bw = (w - 120 - 36) / 4, by = t + 326; if (ui.Button(l, by, bw, 50, "Mirrors: " + (Stage.Mirrors ? "on" : "off"))) { Stage.Mirrors = !Stage.Mirrors; _d.quality = 3; } if (ui.Button(l + bw + 12, by, bw, 50, "Smooth edges: " + (_d.smooth ? "on" : "off"))) { _d.smooth = !_d.smooth; _d.quality = 3; Apply(); } if (ui.Button(l + (bw + 12) * 2, by, bw, 50, "Shadows: " + (_d.shadows ? "on" : "off"))) { _d.shadows = !_d.shadows; _d.quality = 3; Apply(); } if (ui.Button(l + (bw + 12) * 3, by, bw, 50, "Show the rate: " + (_d.rate ? "on" : "off"))) _d.rate = !_d.rate;
                by += 66; if (ui.Button(l, by, bw * 2 + 12, 50, Screen.fullScreen ? "Full screen" : "Window", true, Act.FullScreen)) ToggleWindow(); if (ui.Button(l + (bw + 12) * 2, by, bw * 2 + 12, 50, "Window size: " + _d.width + " x " + _d.height)) { int i = Array.FindIndex(Sizes, s => s.w == _d.width && s.h == _d.height); var s2 = Sizes[(i + 1) % Sizes.Length]; _d.width = s2.w; _d.height = s2.h; if (!Screen.fullScreen) Screen.SetResolution(_d.width, _d.height, false); }
            }
            else if (_page == 2)
            {
                Mouse = .3f + ui.Slider(l, t, cw, (Mouse - .3f) / 1.7f, "Mouse speed", Pc(Mouse)) * 1.7f; _d.fov = Mathf.Round(50 + ui.Slider(r, t, cw, (_d.fov - 50) / 40, "Field of view", _d.fov.ToString("0") + "°") * 40);
                int tx = Choice(ui, l, t + 62, w - 120, "Size of the texts", _d.text > 1.15f ? 2 : _d.text > 1.05f ? 1 : 0, "Normal", "Bigger", "Biggest"); _d.text = 1 + tx * .1f; int tr = Choice(ui, l, t + 140, w - 120, "Trouble on the floor", Encounters.Level, "Off", "Quiet", "Normal", "Lively"); if (tr != Encounters.Level) Encounters.SetLevel(tr); int here = OwnerMode.MobHere(_d.mob), mob = Choice(ui, l, t + 218, w - 120, GameRoot.Mode is OwnerMode ? "The mob, in this house and in new games" : "The mob", here, "Full", "Light", "Quiet house"); if (mob != here) { _d.mob = mob; GuestMob.Change(Mob); OwnerMode.MobChange(Mob); }
                float bw = (w - 120 - 24) / 3, by = t + 326; if (ui.Button(l, by, bw, 50, "Mouse up and down: " + (_d.flip ? "reversed" : "normal"))) _d.flip = !_d.flip; if (ui.Button(l + bw + 12, by, bw, 50, "Step sway: " + (Bob ? "on" : "off"))) Bob = !Bob; if (ui.Button(l + (bw + 12) * 2, by, bw, 50, "Subtitles: " + (_d.words ? "on" : "off"))) _d.words = !_d.words; if (ui.Button(l, by + 62, w - 120, 46, _d.tutorial ? "Tutorial in new houses: the game asks" : "Tutorial in new houses: never ask")) _d.tutorial = !_d.tutorial;
            }
            else if (_page == 4) Voice.Page(ui, l, t, w - 120);
            else KeyPage.Draw(ui, x + 40, y + 160, w - 80, h - 250);
            if (ask) return false; if (_page != 3 && ui.Button(x + 40, y + h - 76, 220, 52, "Standard")) Standard(); bool done = ui.Button(ui.W / 2 - 100, y + h - 76, 200, 52, "Done", true, Act.Menu, true); if (done) Save(); return done;
        }
        private static void Standard() { var n = new Data(); if (_page == 0) { Sound.Effects = n.effects; Sound.Music = n.music; Sound.Room = n.room; } else if (_page == 1) { Stage.Brightness = 1; _d.rate = false; _d.limit = 0; Preset(2); } else if (_page == 4) { _d.voice = n.voice; _d.listen = n.listen; _d.mic = n.mic; _d.friends = n.friends; } else { _d.mouse = n.mouse; _d.fov = n.fov; _d.text = 1; Encounters.SetLevel(2); _d.mob = 0; _d.flip = false; _d.bob = true; _d.words = true; _d.tutorial = true; } }
        /// <summary>A row of buttons of which one is chosen.</summary>
        public static int Choice(Ui ui, float x, float y, float w, string label, int now, params string[] names) { ui.Text(label, x, y - 2, 22, Pal.Dim); float bw = (w - (names.Length - 1) * 10) / names.Length; for (int i = 0; i < names.Length; i++) if (ui.Button(x + i * (bw + 10), y + 28, bw, 42, names[i], true, Act.None, i == now)) now = i; return now; }
        public static void Show(string page) => _page = Array.IndexOf(Pages, page);
    }

    /// <summary>The page "Keys".</summary>
    public static class KeyPage
    {
        private static int _group, _sheet; private static Act _ask; private static int _slot; private static KeyCode _clash; private static bool _all; private static string _said = ""; private static int _asked;
        public static bool Asking => _ask != Act.None || _all;
        public static void Open() { _ask = Act.None; _clash = KeyCode.None; _all = false; _said = ""; Keys.Listening = false; }
        public static void Demo(Act a, KeyCode clash) { _group = Keys.Groups.IndexOf(Keys.Of(a).Group); _sheet = 0; _ask = a; _slot = 0; _clash = clash; _asked = Time.frameCount; Keys.Listening = clash == KeyCode.None; }
        /// <summary>For tests: opens the group of this action and says where its key button is.</summary>
        public static string Label(Keys.Def d, int slot) { string s = Keys.Name(d.Now[slot]); return s == "" ? "-" : s; }

        public static void Draw(Ui ui, float x, float y, float w, float h)
        {
            float gw = 190; for (int i = 0; i < Keys.Groups.Count; i++) if (ui.Button(x, y + i * 60, gw, 50, Keys.Groups[i], !Asking, Act.None, i == _group)) { _group = i; _sheet = 0; _said = ""; }
            const int rows = 13; var list = Keys.All.Where(d => d.Group == Keys.Groups[_group] && !d.Later).ToList(); int sheets = (list.Count + rows * 2 - 1) / (rows * 2); _sheet = Mathf.Clamp(_sheet, 0, sheets - 1); float left = x + gw + 30, cw = (w - gw - 50) / 2;
            for (int i = 0; i < rows * 2 && i + _sheet * rows * 2 < list.Count; i++)
            {
                var d = list[i + _sheet * rows * 2]; float cx = left + i / rows * (cw + 20), cy = y + i % rows * 44; ui.Text(d.Name, cx + 6, cy + 7, 21, Keys.Clashing(d) ? Pal.Lose : Pal.Cream);
                for (int s = 0; s < 2; s++) { string k = Label(d, s); if (ui.Button(cx + cw - 276 + s * 138, cy, 130, 38, k, !Asking)) { _ask = d.Act; _slot = s; _clash = KeyCode.None; _asked = Time.frameCount; Keys.Listening = true; _said = ""; } }
            }
            float by = y + h - 40; if (sheets > 1 && ui.Button(left + cw * 2 - 120, by, 140, 44, "More (" + (_sheet + 1) + "/" + sheets + ")", !Asking)) _sheet = (_sheet + 1) % sheets; if (ui.Button(left, by, 260, 44, "Standard for this group", !Asking)) { Keys.Reset(Keys.Groups[_group]); _said = "Standard keys"; } if (ui.Button(left + 270, by, 200, 44, "Standard for all", !Asking)) _all = true; if (_said != "") ui.Text(_said, left + 490, by + 10, 21, Pal.Gold);
            if (_all) { Box(ui, "Standard keys for everything?", "Your own keys are lost."); if (ui.Button(ui.W / 2 - 230, ui.H / 2 + 30, 220, 54, "Yes", true, Act.Confirm, true)) { Keys.Reset(); _all = false; _said = "Standard keys"; } if (ui.Button(ui.W / 2 + 10, ui.H / 2 + 30, 220, 54, "No", true, Act.Menu)) _all = false; return; }
            if (_ask == Act.None) return; var a = Keys.Of(_ask);
            if (_clash != KeyCode.None)
            {
                var other = Keys.Clashes(_ask, _clash); Box(ui, Keys.Name(_clash) + " is taken", string.Join(", ", other.Take(3).Select(o => o.Name)) + (other.Count > 3 ? " ..." : "")); if (ui.Button(ui.W / 2 - 350, ui.H / 2 + 30, 220, 54, "Swap", true, Act.Confirm, true)) { Keys.Swap(_ask, _slot, _clash); _said = a.Name + ": " + Keys.Name(_ask); Close(); } if (ui.Button(ui.W / 2 - 110, ui.H / 2 + 30, 220, 54, "Another key")) { _clash = KeyCode.None; _asked = Time.frameCount; Keys.Listening = true; } if (ui.Button(ui.W / 2 + 130, ui.H / 2 + 30, 220, 54, "Cancel", true, Act.Menu)) Close(); return;
            }
            Box(ui, a.Name + ": press a key", "Escape cancels, Delete takes the key away"); if (Time.frameCount == _asked) return; var k2 = Keys.Caught(); if (k2 == KeyCode.None) return;
            if (k2 == KeyCode.Escape) Close(); else if (k2 == KeyCode.Delete) { _said = Keys.Remove(_ask, _slot) ? a.Name + ": no key here" : a.Name + " needs at least one key"; Close(); } else if (!Keys.Allowed(_ask, k2)) { _said = "The mouse buttons are needed for clicking"; Close(); } else if (Keys.Clashes(_ask, k2).Count > 0) { _clash = k2; Keys.Listening = false; } else { Keys.Set(_ask, _slot, k2); _said = a.Name + ": " + Keys.Name(k2); Close(); }
        }
        private static void Close() { _ask = Act.None; _clash = KeyCode.None; Keys.Listening = false; }
        private static void Box(Ui ui, string head, string text) { ui.Rect(0, 0, ui.W, ui.H, new Color(0, 0, 0, .55f)); ui.Panel(ui.W / 2 - 390, ui.H / 2 - 130, 780, 250); ui.Panel(ui.W / 2 - 390, ui.H / 2 - 130, 780, 250); ui.Center(head, ui.W / 2, ui.H / 2 - 78, 38, Pal.Gold, Face.Serif, 720); ui.Center(text, ui.W / 2, ui.H / 2 - 24, 24, Pal.Cream, Face.Text, 720); }
    }
}
