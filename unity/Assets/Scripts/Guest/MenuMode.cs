using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Lbc
{
    /// <summary>The first screen: play as a guest, own the casino, or open the 2D game. The room is live behind it.</summary>
    public sealed class MenuMode : IMode
    {
        private float _t; private bool _options, _credits; private string _kind; private SaveSlot _last;
        // slow camera rides: from, to (x, y, z), look at from, look at to
        private static readonly Vector3[][] Rides = { new[] { new Vector3(0, 1.9f, -27), new Vector3(0, 2.6f, -12), new Vector3(0, 1.6f, 0), new Vector3(0, 1.4f, 10) }, new[] { new Vector3(-9, 2.1f, 3), new Vector3(-2, 2.3f, 6), new Vector3(-2, .9f, -10), new Vector3(6, .9f, -12) }, new[] { new Vector3(-13.6f, 1.7f, -16), new Vector3(-15, 1.8f, 4), new Vector3(-20, 1.2f, 0), new Vector3(-20, 1.2f, 10) }, new[] { new Vector3(14, 1.8f, 11), new Vector3(16, 1.9f, 6), new Vector3(23, 1.3f, 2), new Vector3(23, 1.3f, 3) } };

        public void Enter() { _t = 0; _options = _credits = false; _kind = null; SavePages.Reset(); _last = Saves.Latest; GameRoot.Fill(_ => true); Stage.ShowCeiling(true); Crowd.Start(Mathf.RoundToInt(34 * Options.People)); Sound.PlayMusic("music_menu"); Sound.Duck = 1; Hud.ShowMoney = false; Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        public void Exit() => Crowd.Stop();
        public void Demo(string what) { FriendsUi.Open = false; if (what == "friends" || what == "host" || what == "join") FriendsUi.Page(what); string part = what.Contains("-") ? what.Split('-')[1] : ""; _kind = what.StartsWith("players") ? "guest" : what.StartsWith("houses") ? "house" : null; if (_kind != null) SavePages.Demo(_kind, part); _options = what.StartsWith("options"); if (_options) Options.Open(part); if (part == "Ask") KeyPage.Demo(Act.Jump, KeyCode.None); if (part == "Clash") KeyPage.Demo(Act.Jump, KeyCode.E); if (part == "Ask" || part == "Clash") Options.Show("Keys"); _credits = what == "credits"; if (float.TryParse(what, out float t)) _t = t; }

        public void Tick(Ui ui, float dt)
        {
            _t += dt; const float ride = 16; int n = (int)(_t / ride) % Rides.Length; float k = _t / ride % 1, s = Mathf.SmoothStep(0, 1, k); var r = Rides[n]; var cam = Stage.Cam.transform; Vector3 Z(Vector3 v) => v; cam.position = Vector3.Lerp(Z(r[0]), Z(r[1]), s); cam.rotation = Quaternion.LookRotation(Vector3.Lerp(r[2], r[3], s) - cam.position); Stage.Cam.fieldOfView = 58; Crowd.Tick(dt, cam.position); Sound.Loop("amb_crowd", .3f); Sound.Loop("amb_slots", .1f); foreach (string q in new[] { "amb_bar", "amb_dungeon", "amb_cantina" }) Sound.Loop(q, 0);
            float dark = Mathf.Max(0, 1 - Mathf.Min(k, 1 - k) * 14); if (_t < 1.2f) dark = Mathf.Max(dark, 1 - _t / 1.2f); ui.Rect(0, 0, ui.W, ui.H, new Color(0, 0, 0, .22f + dark * .78f)); for (int i = 0; i < 93; i++) ui.Rect(i * 8, 0, 8, ui.H, new Color(.03f, .015f, .01f, .82f * Mathf.Pow(1 - i / 93f, 1.3f)));
            float x = 110, y = 150; if (!FriendsUi.Open && !_options && !_credits && _kind == null) { ui.Text("Lucky Break", x + 4, y + 5, 118, new Color(0, 0, 0, .6f), 0, Face.Serif); ui.Text("Lucky Break", x, y, 118, Pal.Gold, 0, Face.Serif); ui.Text("C A S I N O   3 D", x + 6, y + 138, 38, Pal.Cream, 0, Face.Bold); }
            if (FriendsUi.Open) { FriendsUi.Menu(ui); return; } if (_options) { if (Options.Draw(ui)) _options = false; return; } if (_credits) { Credits(ui); return; }
            if (_kind != null) { if (SavePages.Choose(ui, _kind, Play)) { _kind = null; _last = Saves.Latest; } return; }
            ui.Navigate(); y = 356; if (_last != null) { if (ui.Button(x, y, 470, 84, "Continue", true, Act.Confirm, true, _last.Name + ", " + _last.Line)) { Play(_last); return; } y += 98; }
            if (ui.Button(x, y, 470, 74, "Play as a guest", true, Act.None, _last == null, "Walk in, play every table, beat the house")) _kind = "guest"; y += 88; if (ui.Button(x, y, 470, 74, "Own the casino", true, Act.None, false, "Buy tables, hire staff, watch the money")) _kind = "house"; y += 88; if (ui.Button(x, y, 470, 74, "Play with friends", true, Act.None, false, "Open your house to them, or walk into theirs")) FriendsUi.Open = true; y += 88;
            string old = Classic(); if (ui.Button(x, y, 470, 62, "Open the 2D casino", old != null, Act.None, false, old == null ? "Not found on this computer" : null)) OpenClassic(old); y += 76; if (ui.Button(x, y, 226, 58, "Settings")) { Options.Open("Sound"); _options = true; } if (ui.Button(x + 244, y, 226, 58, "Credits")) _credits = true; y += 72; if (ui.Button(x, y, 470, 58, "Quit")) Application.Quit();
            ui.Text("Play money only. Nothing here can be bought or cashed out.", x, ui.H - 44, 20, new Color(.8f, .74f, .62f, .7f)); Notes(ui);
        }
        private void Play(SaveSlot s) { if (s.IsGuest) { Session.Choose(s); GameRoot.Go("GuestMode"); } else { Saves.House = s; GameRoot.Go("OwnerMode"); } }
        /// <summary>What happened to the saved files, until the player has read it.</summary>
        private static void Notes(Ui ui)
        {
            if (SaveFile.Notes.Count == 0) return; ui.Modal(.5f); int n = Mathf.Min(6, SaveFile.Notes.Count); float h = 190 + 74 * n, x = ui.W / 2 - 450, y = ui.H / 2 - h / 2; ui.Panel(x, y, 900, h); ui.Center("Your saved games", ui.W / 2, y + 50, 40, Pal.Gold, Face.Serif); for (int i = 0; i < n; i++) ui.Paragraph(SaveFile.Notes[i], x + 50, y + 100 + i * 74, 800, 23); if (ui.Button(ui.W / 2 - 100, y + h - 76, 200, 54, "OK", true, Act.Confirm, true) || ui.Key(Act.Menu)) SaveFile.Notes.Clear();
        }

        private static readonly string[] Thanks = { "Roulette wheel sound by YleArkisto (cut and noise-reduced), CC BY 4.0", "freesound.org/people/YleArkisto/sounds/280200", "1970s slot machine sound by YleArkisto (cut and noise-reduced), CC BY 4.0", "freesound.org/people/YleArkisto/sounds/316887", "Slot machine lever sound by designerschoice (cut and noise-reduced), CC BY 4.0", "freesound.org/people/designerschoice/sounds/808161", "Licence: creativecommons.org/licenses/by/4.0", "Other recordings: Kenney and many people on freesound.org, CC0", "People: made with MPFB and MakeHuman assets, CC0", "Listening to words: Vosk by Alpha Cephei, Apache License 2.0" };
        private void Credits(Ui ui)
        {
            float w = 1040, h = 600, x = ui.W / 2 - w / 2, y = ui.H / 2 - h / 2; ui.Panel(x, y, w, h); ui.Panel(x, y, w, h); ui.Navigate(); ui.Center("Credits", ui.W / 2, y + 56, 44, Pal.Gold, Face.Serif);
            for (int i = 0; i < Thanks.Length; i++) { bool link = Thanks[i].StartsWith("freesound"); ui.Text(Thanks[i], x + (link ? 84 : 60), y + 112 + i * 42, link ? 21 : 24, link ? new Color(.8f, .74f, .62f, .85f) : Pal.Cream); }
            if (ui.Button(ui.W / 2 - 100, y + h - 78, 200, 54, "Done", true, Act.Menu, true)) _credits = false;
        }
        /// <summary>The 2D game: path in classic.txt beside the game, or the usual build folder.</summary>
        private static string Classic()
        {
            if (_classic != null) return _classic == "" ? null : _classic; string here = Path.GetDirectoryName(Application.dataPath), note = Path.Combine(here, "classic.txt"); var tries = new[] { File.Exists(note) ? Path.Combine(here, File.ReadAllText(note).Trim()) /* on a flash drive the note says only "Classic 2D\\..." */ : null, Path.Combine(here, @"..\..\Casino\src\Casino.App\bin\Release\net10.0-windows\win-x64\publish\LuckyBreakCasino.exe") }; _classic = tries.Where(f => !string.IsNullOrEmpty(f) && File.Exists(f)).Select(Path.GetFullPath).FirstOrDefault() ?? ""; return _classic == "" ? null : _classic;
        }
        private static string _classic;
        private static void OpenClassic(string exe) { try { Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe), UseShellExecute = true }); if (Screen.fullScreen) Options.ToggleWindow(); Hud.Toast("The 2D casino opens in its own window", Pal.Gold, 5); } catch (Exception e) { Hud.Toast("It did not open: " + e.Message, Pal.Lose, 6); } }
    }
}
