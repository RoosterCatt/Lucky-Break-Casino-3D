using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Casino.Core;
using Casino.Core.Economy;
using Casino.Core.Profiles;
using UnityEngine;

namespace Lbc
{
    /// <summary>
    /// One saved file: names and texts, a kind and a version. Written to a new file first and then swapped; the version before stays as .old.
    /// A damaged file is put aside under its own name and told to the player, never overwritten. The disk is written by a helper thread, so that no picture waits for it.
    /// </summary>
    public sealed class SaveFile : Dictionary<string, string>
    {
        public const int Version = 1; private static readonly CultureInfo Plain = CultureInfo.InvariantCulture;
        /// <summary>What went wrong with files, in words for the player. The menu shows and empties it.</summary>
        public static readonly List<string> Notes = new List<string>(); private static readonly HashSet<string> _shut = new HashSet<string>();
        public SaveFile(string kind) { this["Kind"] = kind; this["Version"] = Version.ToString(); } private SaveFile(Dictionary<string, string> d) : base(d) { }

        public string Get(string key, string otherwise = "") => TryGetValue(key, out var s) ? s : otherwise;
        public decimal Money(string key) => decimal.Parse(Get(key, "0"), NumberStyles.Number, Plain); public int Int(string key, int otherwise = 0) => int.TryParse(Get(key), NumberStyles.Integer, Plain, out int v) ? v : otherwise; public double Real(string key) => double.TryParse(Get(key), NumberStyles.Float, Plain, out double v) ? v : 0;
        public void Put(string key, decimal v) => this[key] = v.ToString(Plain); public void Put(string key, double v) => this[key] = v.ToString("R", Plain);

        /// <summary>The file, or the one before it when it is damaged or gone; null when there is nothing to read.</summary>
        public static SaveFile Read(string path)
        {
            Flush(); bool there = File.Exists(path); if (there) { var f = Parse(path, out string why); if (f != null) return f; if (why == "newer") { _shut.Add(path); Notes.Add(Short(path) + " was made by a newer version of the game. It is left alone."); return null; } SetAside(path); }
            foreach (string end in new[] { ".new", ".old" }) if (File.Exists(path + end) && (end == ".old" || !there)) { var f = Parse(path + end, out _); if (f != null) { if (there) Notes.Add("The copy before it was used."); return f; } }
            return null;
        }
        private static SaveFile Parse(string path, out string why)
        {
            why = "damaged"; try { var d = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path)); if (d == null || !d.TryGetValue("Version", out string v) || !int.TryParse(v, out int n) || !d.ContainsKey("Kind") || d.Values.Any(x => x == null)) return null; if (n > Version) { why = "newer"; return null; } why = ""; return new SaveFile(d); } catch { return null; }
        }
        private static void SetAside(string path)
        {
            string to = path; for (int i = 1; File.Exists(to); i++) to = Path.Combine(Path.GetDirectoryName(path), Path.GetFileNameWithoutExtension(path) + ".damaged" + i + ".json"); try { File.Move(path, to); Notes.Add("A saved file was damaged: " + Short(to) + ". It was kept."); } catch (Exception e) { _shut.Add(path); Notes.Add(Short(path) + " can not be read: " + e.Message); }
        }
        private static string Short(string path) => Session.Folder != null && path.StartsWith(Session.Folder) ? "Saves" + path.Substring(Session.Folder.Length) : Path.GetFileName(path);

        // ---- writing

        private static readonly object _lock = new object(); private static readonly Dictionary<string, string> _todo = new Dictionary<string, string>(); private static readonly List<string> _order = new List<string>(); private static bool _busy; private static string _failed;
        public void Write(string path) { if (_shut.Contains(path)) return; Send(path, System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, string>(this))); }
        /// <summary>Any text, written the same safe way.</summary>
        /// <summary>Writes and reads once while the house loads. The first time brings a lot of code from the disk; eight seconds into the game that stopped the picture, on a cold disk for a second.</summary>
        public static void Warm() { var a = new Dictionary<string, string> { ["Version"] = "1" }; System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(System.Text.Json.JsonSerializer.Serialize(a)); System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, decimal> { ["a"] = 1.5m }); Jackpots.Save(); }
        public static void Send(string path, string text) { lock (_lock) { if (!_todo.ContainsKey(path)) _order.Add(path); _todo[path] = text; if (_busy) return; _busy = true; } ThreadPool.QueueUserWorkItem(_ => Work()); }
        private static void Work()
        {
            while (true)
            {
                string path, text; lock (_lock) { if (_order.Count == 0) { _busy = false; Monitor.PulseAll(_lock); return; } path = _order[0]; _order.RemoveAt(0); text = _todo[path]; _todo.Remove(path); }
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path)); string fresh = path + ".new"; using (var s = new FileStream(fresh, FileMode.Create, FileAccess.Write)) { var b = new UTF8Encoding(false).GetBytes(text); s.Write(b, 0, b.Length); s.Flush(true); }
                    if (File.Exists(path)) File.Replace(fresh, path, path + ".old"); else File.Move(fresh, path);
                }
                catch (Exception e) { lock (_lock) _failed = "Saving failed: " + e.Message; }
            }
        }
        /// <summary>Waits until everything is on the disk.</summary>
        public static void Flush() { lock (_lock) while (_busy) Monitor.Wait(_lock); }
        /// <summary>Once a frame: tells the player when the disk refused.</summary>
        public static void Tick() { if (_failed == null) return; string f; lock (_lock) { f = _failed; _failed = null; } Debug.LogWarning(f); Hud.Toast(f, Pal.Lose, 6); }
    }

    /// <summary>One player profile or one house, with everything that belongs to it.</summary>
    public sealed class SaveSlot
    {
        public string Kind; public int Id; public string Name = "", Color = Colours[0]; public DateTime Last; public double Minutes;
        /// <summary>Only the automatic save: no way back.</summary>
        public bool OneLife;
        /// <summary>full, light or quiet.</summary>
        public string Mob = "full";
        /// <summary>Room for other parts of the game, saved as it is: "mob" = GuestGame.Save(), "family" = FamilyGame.Save(), "house" = ManagerGame.Save() ...</summary>
        public Dictionary<string, string> State = new Dictionary<string, string>();
        // guest
        public Profile P; /* stake of the round that is running, 0 = none */ public decimal Open;
        // house, for the list
        public string Level = "Normal", Owned = ""; public int Day = 1; public decimal Cash; public double Stars; public bool Over;

        public bool IsGuest => Kind == "guest"; public static readonly string[] Colours = { "#C0392B", "#2E6FB5", "#27AE60", "#E5B21A", "#8E44AD", "#E07B2E", "#17A2B8", "#D64C8F" };
        public string Folder => Path.Combine(Session.Folder, IsGuest ? "guests" : "houses", Id.ToString()); public string PathOf(string key) => Path.Combine(Folder, key + ".json");
        /// <summary>One line for lists.</summary>
        public string Line => IsGuest ? Session.Money(P.Wallet.Balance) + (P.Wallet.Debt > 0 ? ", owes " + Session.Money(P.Wallet.Debt) : "") : "Day " + Day + ", " + Session.Money(Math.Round(Cash));

        public SaveFile Pack(string label = null)
        {
            var c = CultureInfo.InvariantCulture; var f = new SaveFile(Kind); f["Name"] = Name; f["Color"] = Color; f["Saved"] = DateTime.UtcNow.ToString("o", c); f.Put("Minutes", Minutes); f["OneLife"] = OneLife ? "yes" : ""; f["Mob"] = Mob; if (label != null) f["Label"] = label;
            if (IsGuest) { var w = P.Wallet; f.Put("Balance", w.Balance); f.Put("Debt", w.Debt); f.Put("Won", w.LifetimeWon); f.Put("Lost", w.LifetimeLost); f["Rounds"] = w.RoundsPlayed.ToString(c); f.Put("Start", w.StartingBalance); f.Put("Open", Open); foreach (var p in P.CashLinkPots) f.Put("Pot." + p.Key, p.Value); }
            else { f["Level"] = Level; f["Day"] = Day.ToString(c); f.Put("Cash", Cash); f.Put("Stars", Stars); f["Owned"] = Owned; f["Over"] = Over ? "yes" : ""; }
            foreach (var s in State) f["State." + s.Key] = s.Value; return f;
        }
        public void Unpack(SaveFile f)
        {
            Name = f.Get("Name"); Color = f.Get("Color", Colours[0]); Last = DateTime.TryParse(f.Get("Saved"), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var t) ? t : default; Minutes = f.Real("Minutes"); OneLife = f.Get("OneLife") == "yes"; Mob = f.Get("Mob", "full"); State = f.Where(p => p.Key.StartsWith("State.")).ToDictionary(p => p.Key.Substring(6), p => p.Value);
            if (IsGuest) { Open = f.Money("Open"); P = new Profile(Id, Name, new Wallet(f.Money("Balance"), f.Money("Debt"), f.Money("Won"), f.Money("Lost"), f.Int("Rounds"), f.Money("Start"))) { ChipColor = Color }; foreach (var p in f) if (p.Key.StartsWith("Pot.")) P.CashLinkPots[p.Key.Substring(4)] = f.Money(p.Key); }
            else { Level = f.Get("Level", "Normal"); Day = f.Int("Day", 1); Cash = f.Money("Cash"); Stars = f.Real("Stars"); Owned = f.Get("Owned"); Over = f.Get("Over") == "yes"; }
        }
    }

    /// <summary>All profiles and houses and their saves: automatic, quick, up to five by hand, and the state before the last loading.</summary>
    public static class Saves
    {
        public const int Most = 8, Hands = 5; public static readonly List<SaveSlot> Guests = new List<SaveSlot>(), Houses = new List<SaveSlot>();
        /// <summary>The house that is being played, null in all other modes.</summary>
        public static SaveSlot House;
        /// <summary>Reasons against going back in time, e.g. a hunt or friends in the game: "" or null = none.</summary>
        public static readonly List<Func<string>> NoWayBack = new List<Func<string>>();
        /// <summary>Called before a slot is written: put what belongs to it into State.</summary>
        public static event Action<SaveSlot> Saving; /// <summary>Called after an older save of the running slot was loaded.</summary>
        public static event Action<SaveSlot> Loaded;
        public sealed class Entry { public string Key, Label; public DateTime Time; public SaveSlot What; }

        public static List<SaveSlot> Of(string kind) => kind == "guest" ? Guests : Houses;
        /// <summary>The slot played last, guest or house; null when there is none.</summary>
        public static SaveSlot Latest { get { var f = Session.Folder == null ? null : SaveFile.Read(Path.Combine(Session.Folder, "last.json")); return f == null ? null : Of(f.Get("Side")).FirstOrDefault(s => s.Id == f.Int("Id")); } }
        public static void Playing(SaveSlot s) { var f = new SaveFile("last"); f["Side"] = s.Kind; f["Id"] = s.Id.ToString(); f.Write(Path.Combine(Session.Folder, "last.json")); }

        public static void Open()
        {
            Guests.Clear(); Houses.Clear(); House = null; bool first = !File.Exists(Path.Combine(Session.Folder, "saves.json")); bool taken = !first || Import();
            foreach (string kind in new[] { "guest", "house" }) { string dir = Path.Combine(Session.Folder, kind + "s"); if (!Directory.Exists(dir)) continue; foreach (string d in Directory.GetDirectories(dir)) if (int.TryParse(Path.GetFileName(d), out int id)) { var s = Find(kind, id); if (s != null) Of(kind).Add(s); } Of(kind).Sort((a, b) => a.Id.CompareTo(b.Id)); }
            if (first) { if (Guests.Count == 0) foreach (var p in ProfileStore.CreateDefaults()) Write(From(p)); if (taken) new SaveFile("saves").Write(Path.Combine(Session.Folder, "saves.json")); SaveFile.Flush(); }
        }
        private static SaveSlot Find(string kind, int id)
        {
            var s = new SaveSlot { Kind = kind, Id = id }; foreach (string key in Keys) { try { var f = SaveFile.Read(s.PathOf(key)); if (f == null || f.Get("Kind") != kind) continue; s.Unpack(f); } catch (Exception e) { Debug.LogWarning("Not a save: " + s.PathOf(key) + " " + e.Message); continue; } if (key != "auto") SaveFile.Notes.Add(s.Name + ": the save \"" + Title(key) + "\" is used."); Settle(s); return s; }
            return null;
        }
        /// <summary>The game ended in the middle of a round: the stake that was on the table is lost, otherwise pulling the plug would save every bad hand.</summary>
        private static void Settle(SaveSlot s) { TeamPot.Land(s); if (!s.IsGuest || s.Open <= 0) return; decimal lost = Math.Min(s.Open, s.P.Wallet.Balance); s.Open = 0; s.P.Wallet.ApplyRound(lost, 0); s.Pack().Write(s.PathOf("auto")); SaveFile.Notes.Add(s.Name + " left in the middle of a round. The stake of " + Session.Money(lost) + " is lost."); }
        private static readonly string[] Keys = new[] { "auto", "quick" }.Concat(Enumerable.Range(1, Hands).Select(i => "hand" + i)).Concat(new[] { "before" }).ToArray();
        public static string Title(string key) => key == "auto" ? "Automatic" : key == "quick" ? "Quick save" : key == "before" ? "Before loading" : "Save " + key.Substring(4);

        // ---- profiles and houses

        private static SaveSlot From(Profile p) => new SaveSlot { Kind = "guest", Id = p.Id, P = p, Name = p.Name, Color = /* nobody chose one yet */ p.ChipColor == SaveSlot.Colours[0] ? SaveSlot.Colours[(p.Id - 1) % 8] : p.ChipColor, Last = DateTime.UtcNow };
        private static SaveSlot Write(SaveSlot s) { s.Last = DateTime.UtcNow; s.Pack().Write(s.PathOf("auto")); var list = Of(s.Kind); if (!list.Contains(s)) { list.Add(s); list.Sort((a, b) => a.Id.CompareTo(b.Id)); } return s; }
        private static int Free(string kind) { for (int i = 1; i < 1000; i++) if (Of(kind).All(s => s.Id != i) && !Directory.Exists(Path.Combine(Session.Folder, kind + "s", i.ToString()))) return i; return 0; }
        public static bool Room(string kind) => Of(kind).Count < Most;
        public static string Clean(string name, string otherwise) { name = new string((name ?? "").Where(c => !char.IsControl(c)).ToArray()).Trim(); if (name.Length > 18) name = name.Substring(0, 18); return name.Length == 0 ? otherwise : name; }

        public static SaveSlot NewGuest(string name, string color, bool highRoller, bool oneLife = false, string mob = "full")
        {
            if (!Room("guest")) return null; int id = Free("guest"); name = Clean(name, "Player " + id); return Write(new SaveSlot { Kind = "guest", Id = id, Name = name, Color = color, OneLife = oneLife, Mob = mob, P = new Profile(id, name, new Wallet(highRoller ? CasinoRules.StartingBalanceFor(CasinoRules.HighRollerProfileId) : CasinoRules.StartingBalance)) { ChipColor = color } });
        }
        public static SaveSlot NewHouse(string name, string level, string mob, bool oneLife = false) { if (!Room("house")) return null; int id = Free("house"); return Write(new SaveSlot { Kind = "house", Id = id, Name = Clean(name, "House " + id), Level = level, Mob = mob, OneLife = oneLife, Cash = 60000, Stars = 1.4 }); }
        public static void Rename(SaveSlot s, string name) { s.Name = Clean(name, s.Name); if (s.IsGuest) s.P.Name = s.Name; Write(s); }
        public static void Paint(SaveSlot s, string color) { s.Color = color; if (s.IsGuest) s.P.ChipColor = color; Write(s); }
        public static SaveSlot Copy(SaveSlot s) { if (!Room(s.Kind) || s.OneLife) return null; var n = new SaveSlot { Kind = s.Kind, Id = Free(s.Kind) }; n.Unpack(s.Pack()); n.Name = Clean(s.Name.Length > 13 ? s.Name.Substring(0, 13) + " copy" : s.Name + " copy", s.Name); if (n.IsGuest) n.P.Name = n.Name; return Write(n); }
        /// <summary>Money, debt and story back to the beginning; the state before is kept as "before loading".</summary>
        public static void Restart(SaveSlot s) { if (!s.OneLife) s.Pack().Write(s.PathOf("before")); s.State.Clear(); s.Open = 0; s.Minutes = 0; if (s.IsGuest) { s.P.Wallet.Reset(); s.P.CashLinkPots.Clear(); } else { s.Day = 1; s.Cash = 60000; s.Stars = 1.4; s.Owned = ""; s.Over = false; } Write(s); }
        /// <summary>Takes it out of the game. The folder is moved to Saves\deleted, so that a mistake can be undone by hand.</summary>
        public static bool Delete(SaveSlot s)
        {
            SaveFile.Flush(); string to = Path.Combine(Session.Folder, "deleted"); Directory.CreateDirectory(to); string name = new string(s.Name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c).ToArray()).TrimEnd('.', ' '), at = Path.Combine(to, s.Kind + " " + name + " " + DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss")); for (int i = 2; Directory.Exists(at); i++) at = at.Split('~')[0] + "~" + i;
            try { if (Directory.Exists(s.Folder)) Directory.Move(s.Folder, at); } catch (Exception e) { Hud.Toast("Not deleted: " + e.Message, Pal.Lose, 5); return false; } Of(s.Kind).Remove(s); if (Session.Slot == s) Session.Forget(); if (House == s) House = null; return true;
        }

        // ---- saves of one slot

        public static void Auto(SaveSlot s) { Saving?.Invoke(s); Write(s); }
        /// <summary>Quick save or save by hand (key quick, hand1 to hand5). Returns "" or why not.</summary>
        public static string Save(SaveSlot s, string key, string label = null) { if (s.OneLife) return "This is a \"One life\" game: only the automatic save"; if (s.Open > 0) return "Finish the round first"; Auto(s); s.Pack(label).Write(s.PathOf(key)); return ""; }
        public static List<Entry> List(SaveSlot s) { var l = new List<Entry>(); foreach (string key in Keys) { if (!File.Exists(s.PathOf(key)) && !File.Exists(s.PathOf(key) + ".old") || s.OneLife && key != "auto") continue; try { var f = SaveFile.Read(s.PathOf(key)); if (f == null || f.Get("Kind") != s.Kind) continue; var w = new SaveSlot { Kind = s.Kind, Id = s.Id }; w.Unpack(f); l.Add(new Entry { Key = key, Label = f.Get("Label", Title(key)), Time = w.Last.ToLocalTime(), What = w }); } catch (Exception e) { Debug.LogWarning(e.Message); } } return l; }
        public static bool Has(SaveSlot s, string key) => File.Exists(s.PathOf(key));
        public static string WhyNoWayBack(SaveSlot s) => s.OneLife ? "\"One life\": there is no way back" : s.Open > 0 ? "Finish the round first" : NoWayBack.Select(f => f()).FirstOrDefault(x => !string.IsNullOrEmpty(x)) ?? "";
        /// <summary>Goes back to a save. The present state is kept as "before loading". Name, colour and settings of the profile stay. Returns "" or why not.</summary>
        public static string Load(SaveSlot s, string key)
        {
            string no = WhyNoWayBack(s); if (no != "") return no; var f = SaveFile.Read(s.PathOf(key)); if (f == null || f.Get("Kind") != s.Kind) return "This save can not be opened"; var test = new SaveSlot { Kind = s.Kind, Id = s.Id }; try { test.Unpack(f); } catch { return "This save can not be opened"; }
            Saving?.Invoke(s); s.Pack().Write(s.PathOf("before")); string name = s.Name, color = s.Color, mob = s.Mob; s.Unpack(f); s.Open = 0; s.Mob = mob; s.Name = name; s.Color = color; if (s.IsGuest) { s.P.Name = name; s.P.ChipColor = color; } Write(s); Loaded?.Invoke(s); return "";
        }

        // ---- the saves of the first version: profiles.json, owner.json

        private static bool Import()
        {
            string dir = Session.Folder, keep = Path.Combine(dir, "before_update"), players = Path.Combine(dir, "profiles.json"), owner = Path.Combine(dir, "owner.json"); if (!File.Exists(players) && !File.Exists(owner)) return true;
            try { Directory.CreateDirectory(keep); foreach (string f in Directory.GetFiles(dir)) { string to = Path.Combine(keep, Path.GetFileName(f)); if (!File.Exists(to)) File.Copy(f, to); } } catch (Exception e) { SaveFile.Notes.Add("The old saves could not be copied: " + e.Message); return false; }
            bool good = true;
            if (File.Exists(players)) try { var old = System.Text.Json.JsonSerializer.Deserialize<List<Profile>>(File.ReadAllText(players)); foreach (var p in old) { var s = From(p); s.Pack().Write(s.PathOf("auto")); SaveFile.Flush(); var back = new SaveSlot { Kind = "guest", Id = p.Id }; back.Unpack(SaveFile.Read(s.PathOf("auto"))); var a = p.Wallet; var b = back.P.Wallet; if (a.Balance != b.Balance || a.Debt != b.Debt || a.LifetimeWon != b.LifetimeWon || a.LifetimeLost != b.LifetimeLost || a.RoundsPlayed != b.RoundsPlayed || a.StartingBalance != b.StartingBalance || p.CashLinkPots.Count != back.P.CashLinkPots.Count || p.CashLinkPots.Any(x => back.P.CashLinkPots[x.Key] != x.Value)) throw new Exception("numbers of " + p.Name + " differ"); } File.Delete(players); }
                catch (Exception e) { good = false; SaveFile.Notes.Add("The old players could not be read (" + e.Message + "). The file is kept: Saves\\before_update\\profiles.json"); }
            if (File.Exists(owner)) try { string text = File.ReadAllText(owner); var d = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(text); var s = new SaveSlot { Kind = "house", Id = 1, Name = "My casino" }; s.State["house"] = text; Peek(s, d); s.Pack().Write(s.PathOf("auto")); SaveFile.Flush(); if (SaveFile.Read(s.PathOf("auto"))?.Get("State.house") != text) throw new Exception("the copy differs"); File.Delete(owner); }
                catch (Exception e) { good = false; SaveFile.Notes.Add("The old casino could not be read (" + e.Message + "). The file is kept: Saves\\before_update\\owner.json"); }
            if (good) SaveFile.Notes.Add("Your saved games were taken over. The old files are kept in Saves\\before_update."); return true;
        }
        /// <summary>Day, cash and so on from the text of ManagerGame.Save().</summary>
        private static void Peek(SaveSlot s, Dictionary<string, string> d)
        {
            d = d.ToDictionary(p => p.Key.TrimStart('.'), p => p.Value); /* the library writes ".Day", ".Finance.Cash" */ var f = new SaveFile("x"); foreach (var p in d) f[p.Key] = p.Value; s.Day = f.Int("Day", 1); s.Cash = f.Money("Finance.Cash"); s.Stars = f.Real("Stars"); s.Level = f.Get("Difficulty", "Normal"); s.Owned = string.Join(",", d.Where(p => p.Key.StartsWith("Plots.") && p.Key.EndsWith(".Owned") && p.Value == "True").Select(p => d.TryGetValue(p.Key.Substring(0, p.Key.Length - 5) + "Id", out var id) ? id : "")); if (!d.ContainsKey("Finance.Cash")) throw new Exception("not a casino");
        }
    }
}
