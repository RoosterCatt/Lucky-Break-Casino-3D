using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Casino.Core;
using Casino.Core.Economy;
using Casino.Core.Profiles;
using Casino.Core.Slots;
using UnityEngine;

namespace Lbc
{
    /// <summary>The saved players and the money of the one who is playing. All money moves through the 2D game's Wallet.</summary>
    public static class Session
    {
        /// <summary>The profile that is playing, with its saves and everything else that belongs to it.</summary>
        public static SaveSlot Slot { get; private set; }
        public static IRng Rng = new SecureRng();
        public static Profile Player => Slot?.P;
        public static Wallet Wallet => Player.Wallet;
        public static decimal Balance => Player?.Wallet.Balance ?? 0; /// <summary>What can be bet now: the own wallet, or the chips of the team that the player carries. Every game asks this one.</summary>
        public static decimal ToBet => TeamPot.In ? TeamPot.Hand : Balance; public static decimal Debt => Player?.Wallet.Debt ?? 0;
        public static IReadOnlyList<Profile> Players => Saves.Guests.Select(s => s.P).ToList();
        public static string Folder { get; private set; }
        /// <summary>After every finished round: staked, returned, whether it was a special win.</summary>
        public static event Action<decimal, decimal, bool> RoundDone;
        private static bool _playedHere;

        public static void Open(string folder)
        {
            Folder = folder; Directory.CreateDirectory(folder); Slot = null; Saves.Open(); Saves.Loaded += s => { if (s == Slot) _playedHere = false; TeamPot.Land(s); }; Jackpots.Open(Path.Combine(folder, "jackpots.json"));
        }
        public static void Choose(int id) => Choose(Saves.Guests.FirstOrDefault(s => s.Id == id) ?? Saves.Guests.FirstOrDefault() ?? Saves.NewGuest("", SaveSlot.Colours[0], false));
        public static void Choose(SaveSlot s) { Slot = s; _playedHere = false; Saves.Playing(s); }
        public static void Forget() { Slot = null; }
        public static void Save() { if (Slot != null) Saves.Auto(Slot); }
        /// <summary>Once a frame: how much of the player's money lies in a running round. It is written down, so that nobody saves a bad hand by closing the game.</summary>
        public static void Tick(float dt, decimal atRisk)
        {
            if (Slot == null) return; if (GameRoot.Mode is GuestMode) { Slot.Minutes += dt / 60; _saveT += dt; } if (atRisk != Slot.Open) { bool more = atRisk > Slot.Open; Slot.Open = atRisk; if (more) { _saveT = 0; Save(); } } else if (_saveT > 180 && atRisk == 0) { _saveT = 0; Save(); }
        }
        private static float _saveT;

        /// <summary>The one way money changes at a game: stake and everything given back for one finished round.
        /// jackpotOrFeature marks a win that deserves the big show.</summary>
        public static void Round(decimal staked, decimal returned, bool jackpotOrFeature = false) { if (!TeamPot.Round(staked, returned)) { Wallet.ApplyRound(staked, returned); _playedHere = true; } Slot.Open = 0; _saveT = 0; Save(); RoundDone?.Invoke(staked, returned, jackpotOrFeature); }

        /// <summary>Leaving a game that was played pays the debt from the balance, as in the 2D game. Returns the amount paid.</summary>
        public static decimal LeaveGame() { if (!_playedHere) return 0; _playedHere = false; decimal paid = Wallet.SettleDebtOnLeave(); if (paid > 0) Save(); return paid; }
        /// <summary>The house lends to nobody who can still bet: from the own wallet, with chips of the team in the hand, or with the own part of the shared pot. Otherwise a team could put loan after loan into it and open every floor with that.</summary>
        public static bool CanBorrow => Wallet.CanBorrow && TeamPot.Left < CasinoRules.SmallestChip;
        public static bool Borrow() { if (!CanBorrow) return false; Wallet.Borrow(); Save(); return true; }

        public static string Money(decimal v) { string s = v == Math.Floor(v) ? Math.Abs(v).ToString("#,0", System.Globalization.CultureInfo.InvariantCulture) : Math.Abs(v).ToString("#,0.00", System.Globalization.CultureInfo.InvariantCulture); return (v < 0 ? "-$" : "$") + s; }
    }

    /// <summary>The growing slot jackpots, shared by all players, kept between visits.</summary>
    public static class Jackpots
    {
        private static readonly JackpotBank _bank = new JackpotBank(); private static string _path; private static float _tick, _save;
        public static event Action<string, decimal, string> WonElsewhere;
        private static readonly string[] Names = { "Ruby", "Vance", "Marlene", "Slick", "Bishop", "Coco", "Duke", "Lola", "Ace", "Pearl" };
        public static void Open(string path)
        {
            _path = path; try { if (File.Exists(path)) { var d = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, decimal>>(File.ReadAllText(path)); if (d != null) _bank.Restore(d); } } catch (Exception e) { Debug.LogWarning("Jackpots start fresh: " + e.Message); }
        }
        public static void Tick(float dt)
        {
            _tick += dt; if (_tick < .15f) return;
            foreach (var m in SlotCatalog.All) { _bank.Accrue(m, _tick, Session.Rng); var w = _bank.TryAmbientWin(m, Session.Rng); if (w != null) WonElsewhere?.Invoke(m.Name, w.Amount, Names[Session.Rng.Next(0, Names.Length)]); }
            _save += _tick; _tick = 0; if (_save > 8) { _save = 0; Save(); }
        }
        public static decimal Amount(SlotMachine m) => _bank.Amount(m); public static decimal Amount(SlotMachine m, JackpotTier t) => _bank.Amount(m, t);
        public static JackpotWin TryWin(SlotMachine m, decimal bet, decimal denomination) => _bank.TryWin(m, bet, denomination, Session.Rng);
        public static JackpotWin Award(SlotMachine m, string tier) { var t = JackpotBank.TiersFor(m).FirstOrDefault(x => x.Name == tier); if (t == null) return null; decimal a = _bank.Amount(m, t); _bank.Reset(m, t); Save(); return new JackpotWin(JackpotBank.DisplayName(t), a); }
        public static void Save() { if (_path == null) return; SaveFile.Send(_path, System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, decimal>(_bank.Snapshot().ToDictionary(p => p.Key, p => p.Value)))); }
    }

    /// <summary>Sounds by file name in Resources/audio. A missing sound is silence, never an error.</summary>
    public static class Sound
    {
        private static readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>(); private static AudioSource[] _pool; private static int _next; private static Bed _music; private static GameObject _go; private static string _wanted;
        public static float Effects = .8f, Music = .45f, Room = .6f, Duck = 1;
        private static readonly Dictionary<string, Bed> _loops = new Dictionary<string, Bed>();
        /// <summary>A sound made in code (the lift).</summary>
        internal static void Known(string n, AudioClip c) => _clips[n] = c;
        /// <summary>Stops a loop at once.</summary>
        internal static void Cut(string n) { if (_loops.TryGetValue(n, out var b)) { b.Vol = 0; b.Tick(); } }
        public static AudioClip Clip(string n) { if (!_clips.TryGetValue(n, out var c)) _clips[n] = c = Resources.Load<AudioClip>("audio/" + n); return c; }
        /// <summary>Loads every sound while the house opens: unpacking one in the middle of a walk could stop the picture for a moment.</summary>
        public static void Warm() { Ready(); foreach (var c in Resources.LoadAll<AudioClip>("audio")) { _clips[c.name] = c; c.LoadAudioData(); } foreach (string n in _clips.Keys.ToList()) { var m = System.Text.RegularExpressions.Regex.Match(n, @"^(.*)_([2-9])$"); Take(m.Success ? m.Groups[1].Value : n); } _lastTake.Clear(); }
        private static readonly Dictionary<string, int> _takes = new Dictionary<string, int>(), _lastTake = new Dictionary<string, int>(); private static readonly System.Random _pick = new System.Random();
        /// <summary>One of the recordings name, name_2, name_3 and so on, never the same twice in a row.</summary>
        private static AudioClip Take(string n)
        {
            if (!_takes.TryGetValue(n, out int many)) { many = 1; while (many < 9 && Clip(n + "_" + (many + 1)) != null) many++; _takes[n] = many; } if (many == 1) return Clip(n);
            _lastTake.TryGetValue(n, out int last); int k = last == 0 ? _pick.Next(1, many + 1) : (last - 1 + _pick.Next(1, many)) % many + 1; _lastTake[n] = k; return Clip(k == 1 ? n : n + "_" + k);
        }
        private static void Ready()
        {
            if (_go != null) return; _go = new GameObject("Sound"); UnityEngine.Object.DontDestroyOnLoad(_go); _pool = new AudioSource[24]; for (int i = 0; i < _pool.Length; i++) { var g = new GameObject("s"); g.transform.SetParent(_go.transform); _pool[i] = g.AddComponent<AudioSource>(); _pool[i].playOnAwake = false; }
        }
        /// <summary>Plays a sound; with a place it comes from there.</summary>
        public static void Play(string name, Vector3? at = null, float volume = 1, float pitch = 1, float reach = 16)
        {
            var c = Take(name); if (c == null) return; Ready(); var s = _pool[_next++ % _pool.Length]; s.Stop(); s.clip = c; s.volume = volume * Effects * UnityEngine.Random.Range(.88f, 1); s.pitch = pitch * UnityEngine.Random.Range(.97f, 1.03f); s.spatialBlend = at.HasValue ? .85f : 0; if (at.HasValue) { s.transform.position = at.Value; s.minDistance = reach > 16 ? 4 : 1.2f; s.maxDistance = reach; s.rolloffMode = AudioRolloffMode.Linear; } s.Play();
        }
        /// <summary>Something that goes on: one recording after the other (name, name_2 ...), each once before one comes again, one fading into the next. With a single recording it simply goes round.</summary>
        private sealed class Bed
        {
            public string Name; public float Vol; public AudioSource A, B; private readonly List<int> _bag = new List<int>(); private int _last; private bool _fading; private const float Fade = 5;
            public Bed(string name) { Name = name; A = _go.AddComponent<AudioSource>(); B = _go.AddComponent<AudioSource>(); A.playOnAwake = B.playOnAwake = false; A.volume = B.volume = 0; A.clip = Next(); }
            private AudioClip Next() { Take(Name); int many = _takes[Name]; if (_bag.Count == 0) for (int i = 1; i <= many; i++) _bag.Add(i); int k = _bag[_pick.Next(_bag.Count)]; if (k == _last && _bag.Count > 1) k = _bag[(_bag.IndexOf(k) + 1) % _bag.Count]; _bag.Remove(k); _last = k; A.loop = B.loop = many == 1; return Clip(k == 1 ? Name : Name + "_" + k); }
            /// <summary>Another piece, faded in now.</summary>
            public void Change(string name) { Name = name; _bag.Clear(); _last = 0; var c = Next(); if (!A.isPlaying) { A.clip = c; return; } B.Stop(); B.clip = c; if (c != null) B.Play(); _fading = c != null; if (c == null) { A.Stop(); A.clip = null; } }
            public void Tick()
            {
                if (Vol <= .002f) { if (A.isPlaying) A.Pause(); if (B.isPlaying) B.Pause(); return; }
                if (A.clip == null) return; if (!A.isPlaying && !_fading) A.Play(); else if (_fading) { if (!A.isPlaying && A.time > 0 && A.time < A.clip.length - .1f) A.Play(); if (!B.isPlaying) B.Play(); }
                if (!_fading && !A.loop && A.clip.length - A.time < Fade) { B.clip = Next(); B.time = 0; B.Play(); _fading = true; }
                float k = _fading ? Mathf.Clamp01(B.time / Fade) : 0; A.volume = Vol * Mathf.Cos(k * Mathf.PI / 2); B.volume = Vol * Mathf.Sin(k * Mathf.PI / 2); if (k >= 1) { A.Stop(); (A, B) = (B, A); _fading = false; }
            }
        }
        public static void PlayMusic(string name) { if (_wanted == name) return; _wanted = name; Ready(); if (_music == null) _music = new Bed(name); else _music.Change(name); }
        /// <summary>Background sound with its own volume 0..1, e.g. by distance to the bar.</summary>
        public static void Loop(string name, float volume) { Ready(); if (!_loops.TryGetValue(name, out var b)) { if (Clip(name) == null) return; _loops[name] = b = new Bed(name); } b.Vol = Mathf.MoveTowards(b.Vol, volume * Room, Time.deltaTime * .5f); b.Tick(); }
        public static void Tick() { if (_music != null) { _music.Vol = Mathf.MoveTowards(_music.Vol, Music * Duck, Time.deltaTime * .4f); _music.Tick(); } }
        /// <summary>For tests: what the beds and the music play now.</summary>
        public static string Now => string.Join(" ", _loops.Values.Concat(new[] { _music }).Where(b => b != null && b.Vol > .002f).Select(b => b.A.clip?.name + "@" + b.A.time.ToString("0") + (b.B.isPlaying ? "+" + b.B.clip.name : "")));
    }
}
