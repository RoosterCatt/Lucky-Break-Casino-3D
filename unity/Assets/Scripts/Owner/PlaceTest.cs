using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Casino.Core;
using Casino.Manager;
using UnityEngine;

namespace Lbc
{
    /// <summary>-robot "place:600": the fixed places fit where they are, dragging is quick, and for so many seconds things are bought, carried, placed, moved, packed up, painted and sold at random, with saving and loading in between.</summary>
    internal static class PlaceTest
    {
        public static int Bad; public static IEnumerator Run(string seconds) { Bad = 0; GameRoot.Go("OwnerMode"); yield return null; yield return ((OwnerMode)GameRoot.Mode).PlaceRobot(float.Parse(seconds)); }
        public static void Fail(string s) { Bad++; Debug.LogError("SOAK PLACE FAILED: " + s); }
    }

    public sealed partial class OwnerMode
    {
        /// <summary>A rich house of the second version with most games, for pictures and tests.</summary>
        private void PlaceHouse() { Demo("busy"); if (_g.Phase == GamePhase.Closed) _g.StartNextDay(); Unhook(); var g = _g; g.StartSecondVersion(); foreach (var f in _figs.Values) f.P.Remove(); _figs.Clear(); foreach (var m in _signs.Values) UnityEngine.Object.Destroy(m); _signs.Clear(); Begin(g); _tab = Tab.None; _g.Borrow(20000); }
        private void View(float x, float z, float yaw, float pitch) { if (!_walk) ToggleWalk(); _pos = new Vector3(x, 0, z); _yaw = yaw; _pitch = pitch; }

        private void PlaceDemo(string what)
        {
            _testLook = null; if (what == "old") { Demo("busy"); View(-6.5f, -18, 0, 4); return; } PlaceHouse(); GameRoot.Ui.ClearToasts(); if (what == "above") { _dist = 26; return; } if (what.StartsWith("moved")) { foreach (var (k, x, z, yaw) in new[] { (GameKind.Blackjack, 0d, 5d, 30d), (GameKind.Roulette, -5d, -1d, 90d) }) { var p = _g.Plots.First(q => q.Owned && q.Kind == k); Tell(_g.Place(p.Id, x, z, yaw)); } for (int i = 0; i < 160; i++) { if (_g.PendingDecision != null) _g.Decide(0); foreach (var q in _g.Guests.ToList()) if (!q.Arrived) _g.Arrived(q.Id); _g.Tick(.25); } if (what == "moved") View(1.5f, -11, -12, 6); else { _focus = new Vector3(-2, 0, -3); _dist = 15; } return; } if (what == "paintall") { foreach (var (a, i) in new[] { ("pit", "wall-night"), ("pit", "floor-red"), ("pit", "neon-blue"), ("slots", "wall-cream") }) Tell(_g.Paint(a, i)); View(0, -17, 0, 2); return; }
            if (what == "paint" || what == "paintfoot") { _focus = new Vector3(0, 0, -4); if (what == "paint") { PlaceBuild(); _shelf = Shelves.Length - 1; } else View(-9, -8, -60, 5); PlacePaint("pit"); return; }
            string game = _g.OrderGame(GameKind.Roulette).Id, small = null; foreach (var good in new[] { "plant-fern", "bin-steel", "bench-wood", "picture-ship", "sofa-green", "stool-red" }) small = _g.OrderGood(good).Id ?? small; _g.DeliverNow(); PlaceSync(); GameRoot.Ui.ClearToasts(); if (what == "door") { View(18.2f, 13, 88, 10); return; } if (what == "carry") { View(14, 13, -90, 14); Carry(small); return; } if (what == "trolley") { View(8, 13, -100, 16); if (game != null) Carry(game); return; }
            if (what == "ghost" || what == "red") { if (what == "red") View(-3, -9, -150, 24); else View(0, 5.5f, 180, 26); if (game != null) { Carry(game); OpenIt(); } return; } if (what == "card") { View(-6.2f, -6.2f, 0, 20); _pick = _g.Plots.First(p => p.Owned && p.Kind == GameKind.Blackjack).Id; return; } if (what == "build") { PlaceBuild(); _focus = new Vector3(0, 0, -2); _dist = 17; FromShop(GameKind.Blackjack, 0); _shopPick = "blackjack"; _aimTest = new Vector3(-5, 0, 2); return; }
            if (what.StartsWith("look+")) { var l = what.Substring(5).Split('+'); _testLook = k => k == GoodKind.Wallpaper ? l[0] : k == GoodKind.Floor ? l[1] : k == GoodKind.Ceiling && l.Length > 2 ? l[2] : k == GoodKind.Neon && l.Length > 3 ? l[3] : null; LookAll(); View(l.Length > 4 ? 14 : -3, l.Length > 4 ? 12 : -9, l.Length > 4 ? -90 : 20, 0); return; }
            if (what.StartsWith("goods")) { int i = 0; foreach (var g in Goods.All.Where(g => !g.IsSurface)) { var m = PlaceModels.Good(g, _own); m.transform.SetPositionAndRotation(new Vector3(-9 + i % 9 * 2.4f, g.OnWall ? .2f : 0, 11 - i / 9 * 2.6f), Quaternion.Euler(0, 0, 0)); i++; } foreach (var s in GameRoot.Stations) if (s.Root.position.z > -1 && s.Root.position.z < 13 && Mathf.Abs(s.Root.position.x) < 12) s.Root.gameObject.SetActive(false); _focus = new Vector3(0, 0, 6.5f); _dist = 17; if (what.Length > 5) { int n = what[5] - '0'; View(new[] { -5.5f, 5.5f, -5.5f, 5.5f }[n], n < 2 ? 8.2f : 3, 0, 10); } Debug.Log("SOAK PLACE stand-ins: " + string.Join(", ", PlaceModels.Plain)); }
        }

        /// <summary>For tools\peek.ps1 ("mode:OwnerMode:place-first"): the very first game and good of a new house, step by step, each picture above 15 ms with its own work.</summary>
        internal bool CloseOnly; internal IEnumerator PlaceFirst()
        {
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; MakeTold = true; FamilyEnd(); _invite = false; Begin(ManagerGame.New(_plan, new Casino.Core.SeededRng(5), Difficulty.Normal, true)); _ask = false; _tab = Tab.None; View(0, -17, 0, 6); OwnerTest.Tune(); yield return new WaitForSecondsRealtime(4); double all = 0; int slows = 0;
            IEnumerator Step(string name, Action act, int frames = 90)
            {
                var w = System.Diagnostics.Stopwatch.StartNew(); act(); double own = w.Elapsed.TotalMilliseconds, last = Time.realtimeSinceStartupAsDouble, worst = 0; string slow = ""; for (int i = 0; i < frames; i++) { double work = OwnerTest.Work(); yield return null; double now = Time.realtimeSinceStartupAsDouble, ms = (now - last) * 1000 + (i == 0 ? own : 0); last = now; worst = Math.Max(worst, ms); if (ms > 15) { slows++; slow += $" [{ms:0} ms in picture {i}, own work {OwnerTest.Work() - work:0}]"; } }
                all = Math.Max(all, worst); Debug.Log($"PEEK FIRST {name}: command {own:0.0} ms, worst picture {worst:0.0};{slow}");
            }
            yield return Step("nothing", () => { }); yield return Step("phone up", () => { _phone = true; _app = App.None; }); yield return Step("shop", () => Launch(App.Shop)); yield return Step("things", () => _apps.Sub(App.Shop, 1)); yield return Step("rooms", () => _apps.Sub(App.Shop, 2)); yield return Step("games", () => _apps.Sub(App.Shop, 0));
            if (CloseOnly)
            {
                PhoneClose(); _paused = true; for (int day = 1; day <= 3; day++)
                {
                    _g.OpenDoors(); yield return Step($"day {day} open", () => { }, 60); while (_g.Phase == GamePhase.Open && _g.Minute < 1000) { if (_g.PendingDecision != null) _g.Decide(0); foreach (var q in _g.Guests.ToList()) if (!q.Arrived) _g.Arrived(q.Id); _g.Tick(.5); } yield return Step($"day {day} late", () => { }, 200);
                    while (_g.Phase == GamePhase.Open) { double worst = 0; string at = ""; yield return Step($"day {day} last minutes", () => { for (int i = 0; i < 20 && _g.Phase == GamePhase.Open; i++) { if (_g.PendingDecision != null) _g.Decide(0); foreach (var q in _g.Guests.ToList()) if (!q.Arrived) _g.Arrived(q.Id); var w = System.Diagnostics.Stopwatch.StartNew(); _g.Tick(.1); if (w.Elapsed.TotalMilliseconds > worst) { worst = w.Elapsed.TotalMilliseconds; at = _g.Phase + " at minute " + _g.Minute.ToString("0.0"); } } }, 1); if (worst > 3) Debug.Log($"PEEK FIRST slowest tick {worst:0.0} ms, {at}"); }
                    yield return Step($"day {day} report", () => { }, 120); yield return Step($"day {day} next day", () => Tell(_g.StartNextDay()), 60); yield return Step($"day {day} saved", () => Save(), 60);
                }
                Debug.Log($"PEEK FIRST finished: worst {all:0.0} ms, {slows} pictures above 15 ms"); yield break;
            }
            foreach (GameKind k in Enum.GetValues(typeof(GameKind)))
            {
                if (!_g.CanBuyGame(k).Ok) continue; string id = null; yield return Step("order " + k, () => id = _g.OrderGame(k).Id); if (id == null) continue; PhoneClose(); yield return Step("deliver " + k, () => _g.DeliverNow()); yield return Step("carry " + k, () => Carry(id)); yield return Step("open " + k, () => OpenIt()); var i = _plan.Plots.First(p => p.Kind == k); yield return Step("put " + k, () => { HoldEnd(); _g.Place(id, i.X, i.Z, i.Yaw); }); yield return Step("shop again", () => { _phone = true; Launch(App.Shop); _apps.Sub(App.Shop, 0); });
            }
            // everything unlocked and money without end: four more of each kind, so that no spare model is left
            var st = _g.GetType().GetProperty("StateForTest", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(_g); void Put(object o, string f, object v) => o.GetType().GetProperty(f).GetSetMethod(true).Invoke(o, new[] { v }); Put(st, "Points", 1e7); Put(st, "Stars", 5d); Put(_g.Finance, "Cash", 9000000m); PhoneClose();
            foreach (GameKind k in Enum.GetValues(typeof(GameKind))) { for (int n = 1; n <= 4; n++) { string id = null; yield return Step($"{k} no. {n} ordered", () => id = _g.OrderGame(k).Id, 20); if (id == null) { Debug.Log("PEEK FIRST not sold: " + k + " " + _g.CanBuyGame(k).Message); break; } yield return Step($"{k} no. {n} arrives", () => _g.DeliverNow(), 140); } yield return Step($"{k} from the shop, seen from above", () => FromShop(k, 0), 30); HoldEnd(); yield return null; }
            foreach (var g in Goods.All) if (!g.IsSurface) { yield return Step("good " + g.Id, () => FromShop(g), 6); HoldEnd(); yield return null; }
            string good = null; yield return Step("order a plant", () => good = _g.OrderGood("plant-fern").Id); PhoneClose(); yield return Step("deliver it", () => _g.DeliverNow()); yield return Step("paint", () => _g.Paint("pit", "wall-cream")); yield return Step("hire", () => _g.Hire(_g.Candidates.First(c => c.Role == StaffRole.Dealer).Id)); yield return Step("open the doors", () => OpenUp(), 600);
            Debug.Log($"PEEK FIRST finished: worst {all:0.0} ms, {slows} pictures above 15 ms");
        }

        /// <summary>For tools\peek.ps1 in the real window: how long the pictures take while a thing is dragged, put down, packed up, bought and painted.</summary>
        internal IEnumerator PlacePace()
        {
            int sync = QualitySettings.vSyncCount, target = Application.targetFrameRate; QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; _speed = 1; View(0, -17, 0, 20); GameRoot.Ui.ClearToasts(); yield return new WaitForSecondsRealtime(3); var r = new System.Random(3); var goods = new[] { "plant-fern", "bench-wood", "sofa-green", "bin-steel" }; string table = _g.Plots.First(p => p.Kind == GameKind.Blackjack && p.Owned).Id, slot = _g.Plots.First(p => p.Kind == GameKind.Slot && p.Owned).Id, last = null;
            var steps = new (string name, float len, float every, Action act)[]
            {
                ("walk only", 6, 99, () => { }), ("drag a table", 8, 99, () => MoveThing(table)), ("put a table down", 12, .8f, () => { if (_hold == null) MoveThing(table); else PutDown(); }), ("put a slot down", 10, .8f, () => { if (_hold == null) MoveThing(slot); else PutDown(); }), ("pack up, carry, open", 8, .8f, () => { if (_g.Plot(table).Stored) { if (_hold == null) Carry(table); else if (!_hold.Open) OpenIt(); else PutDown(); } else if (_hold != null) HoldEnd(); else _g.PickUp(table); }),
                ("buy goods", 8, .5f, () => { var x = _g.OrderGood(goods[r.Next(4)]); if (x.Ok) last = x.Id; _g.DeliverNow(); }), ("put goods down", 8, .5f, () => { if (_hold == null) { var g = _g.OwnGoods.FirstOrDefault(q => q.Stored); if (g != null) { Carry(g.Key); OpenIt(); } } else PutDown(); }), ("buy games", 6, 2, () => { _g.OrderGame(_g.Plots.Count % 2 == 0 ? GameKind.MoneyWheel : GameKind.Roulette); _g.DeliverNow(); }), ("paint", 8, 1, () => _g.Paint("pit", new[] { "wall-cream", "wall-night", "floor-red", "neon-blue", "wall-leaves" }[r.Next(5)])), ("above and back", 6, 1.5f, ToggleWalk)
            };
            foreach (var (name, len, every, act) in steps)
            {
                HoldEnd(); CardClose(); if (!_walk) ToggleWalk(); act(); yield return null; yield return null; var all = new List<float>(); string slow = ""; int gc = GC.CollectionCount(0), people = _figs.Count; float t = 0, next = every; int n = 0, did = -9; double worstAct = 0; while (t < len) { float dt = Time.unscaledDeltaTime; t += dt; all.Add(dt * 1000); if (dt > .025f) slow += $" {dt * 1000:0}" + (GC.CollectionCount(0) != gc ? "(memory)" : "") + (_figs.Count != people ? "(guest)" : "") + (Time.frameCount - did < 4 ? "(act " + n + ")" : ""); if (_walk) { _yaw = Mathf.Sin(t * .5f) * 60; _pitch = 24; _pos = new Vector3(Mathf.Sin(t * .7f) * 2, 0, -17 + 8 * Mathf.PingPong(t, 4) / 4); } if (t > next) { next += every; n++; did = Time.frameCount; double a = Time.realtimeSinceStartupAsDouble; act(); worstAct = Math.Max(worstAct, (Time.realtimeSinceStartupAsDouble - a) * 1000); } gc = GC.CollectionCount(0); people = _figs.Count; yield return null; }
                all.Sort(); Debug.Log($"PEEK PLACE {name} {UnityEngine.Screen.width}x{UnityEngine.Screen.height}: {all.Average():0.0} ms, 1 in 100 above {all[(int)(all.Count * .99f)]:0.0}, worst {all[all.Count - 1]:0.0}, {all.Count(x => x > 33.4f)} of {all.Count} above 33.4; {n} acts, slowest {worstAct:0.0} ms; above 25:{slow}");
            }
            HoldEnd(); QualitySettings.vSyncCount = sync; Application.targetFrameRate = target; if (last != null) View(0, -17, 0, 10);
        }

        internal IEnumerator PlaceRobot(float seconds)
        {
            var r = new System.Random(GameRoot.Seed); Demo("busy"); foreach (var p in _g.Plots.Where(p => !p.Owned).ToList()) _g.BuyGame(p.Id); PlaceSync(); yield return null; int off = 0; foreach (var i in _plan.Plots) { if (!_g.Plot(i.Id).Owned) continue; var c = _g.CanPlace(i.Id, i.X, i.Z, i.Yaw); if (!c.Ok) { off++; Debug.Log("SOAK PLACE own spot refused: " + i.Id + ": " + c.Message); } } Debug.Log($"SOAK PLACE {_g.Plots.Count(p => p.Owned)} fixed places, {off} would not fit again"); if (off > 0) PlaceTest.Fail("fixed places");
            PlaceHouse(); yield return null; View(0, -17, 0, 25); GameRoot.Ui.ClearToasts(); string first = _g.Plots.First(p => p.Kind == GameKind.Blackjack && p.Owned).Id; MoveThing(first); PlaceWays.Asked = 0; PlaceWays.Sum = PlaceWays.Longest = 0; var watch = new System.Diagnostics.Stopwatch(); double all = 0, worst = 0; int green = 0; const int frames = 900; for (int f = 0; f < frames; f++) { _pos = new Vector3(Mathf.Sin(f * .01f) * 9, 0, -17 + f * .03f); _yaw = f * .6f; watch.Restart(); Stage.Cam.transform.SetPositionAndRotation(_pos + Vector3.up * 1.68f, Quaternion.Euler(25, _yaw, 0)); Holding(GameRoot.Ui, 1 / 60f); double ms = watch.Elapsed.TotalMilliseconds; if (f > 5) { all += ms; worst = Math.Max(worst, ms); } if (_hold != null && _hold.Fits) green++; if (f % 20 == 0) yield return null; } HoldEnd();
            Debug.Log($"SOAK PLACE drag: {all / frames:0.00} ms a picture, worst {worst:0.0}; way check {PlaceWays.Sum / Math.Max(1, PlaceWays.Asked):0.00} ms, longest {PlaceWays.Longest:0.0}, {PlaceWays.Asked} times; green {green} of {frames}"); if (all / frames > 1) PlaceTest.Fail("dragging is slow"); if (green == 0 || green == frames) PlaceTest.Fail("always the same answer");
            int bought = 0, placed = 0, moved = 0, packed = 0, sold = 0, painted = 0, refused = 0, loads = 0, stuck = 0, swapped = 0; double slow = 0; var since = new Dictionary<int, float>(); foreach (var k in new[] { StaffRole.Dealer, StaffRole.Dealer }) if (_g.Candidates.FirstOrDefault(c => c.Role == k) is StaffMember m) _g.Hire(m.Id);
            for (int f = 0; f < seconds * 30; f++)
            {
                if (_g.Phase == GamePhase.Preparing) _g.OpenDoors(); if (_g.Phase == GamePhase.Closed) _g.StartNextDay(); if (_g.Phase == GamePhase.Lost) { Debug.Log("SOAK PLACE the house was lost, a new one"); PlaceHouse(); since.Clear(); } if (_g.PendingDecision != null) _g.Decide(0); _speed = 2; _paused = false; _tab = Tab.None;
                foreach (var q in _g.Guests) if (!q.Arrived) { since.TryGetValue(q.Id, out float t); since[q.Id] = t + 1 / 30f; if (t > 60 && t < 60.04f) { stuck++; Debug.Log($"SOAK PLACE on the way for a minute: guest {q.Id} to {q.Target} {q.TargetPlotId} at {(_figs.TryGetValue(q.Id, out var fig) ? fig.P.T.position.ToString() : "nowhere")}"); } } else since.Remove(q.Id);
                if (f % 12 == 0)
                {
                    decimal cash = _g.Finance.Cash, want = cash; watch.Restart(); CommandResult res = default; int act = r.Next(20); var plots = _g.Plots.Where(p => p.Owned).ToList(); var goods = _g.OwnGoods.ToList(); string any = plots.Count + goods.Count == 0 ? null : r.Next(2) == 0 && goods.Count > 0 ? goods[r.Next(goods.Count)].Key : plots.Count > 0 ? plots[r.Next(plots.Count)].Id : goods[0].Key; bool stored = any != null && (_g.Plot(any)?.Stored ?? _g.FindGood(any).Stored); double X() => r.NextDouble() * 40 - 20; double Z() => r.NextDouble() * 48 - 28; double Yaw() => r.Next(24) * 15;
                    if (act < 3) { var i = Goods.All[r.Next(Goods.All.Count)]; if (!i.IsSurface) { res = _g.OrderGood(i.Id); if (res.Ok) { want -= i.Price; bought++; } } }
                    else if (act == 3) { var k = Catalog.Games[r.Next(Catalog.Games.Count)]; res = _g.OrderGame(k.Kind, r.Next(4)); if (res.Ok) { want -= k.Price; bought++; } }
                    else if (act < 12 && any != null) { if (_walk && stored && r.Next(2) == 0) { Carry(any); OpenIt(); HoldEnd(); } for (int t = 0; t < 12; t++) { double x = X(), z = Z(), yaw = Yaw(); if (Goods.Find(_g.FindGood(any)?.Good ?? "")?.OnWall == true) { var s = World.Solids[r.Next(World.Solids.Length)]; if (s.height < 5) continue; x = s.Area.center.x; z = -s.Area.yMax + 0; z = -(s.Area.yMin - .06); yaw = 180; if (r.Next(2) == 0) { z = -(s.Area.yMax + .06); yaw = 0; } } res = _g.Place(any, x, z, yaw); if (res.Ok) { if (stored) placed++; else moved++; break; } refused++; } }
                    else if (act < 14 && any != null) { res = _g.PickUp(any); if (res.Ok) packed++; } else if (act == 14 && any != null && _g.Plots.Count(p => p.Owned) > 8) { want += _g.PriceIfSold(any); res = _g.Sell(any); if (res.Ok) { sold++; PlaceSync(); /* the game does it one picture later */ } else want = cash; }
                    else if (act == 15) { var i = Goods.All.Where(g => g.IsSurface).ElementAt(r.Next(Goods.All.Count(g => g.IsSurface))); string a = World.Zones[r.Next(World.Zones.Length)].id; var w = (Wall)r.Next(5); decimal price = _g.PaintPrice(a, i.Id, w); res = _g.Paint(a, i.Id, w); if (res.Ok) { want -= price; painted++; } } else if (act == 16) ToggleWalk(); else if (act == 17 && plots.FirstOrDefault(p => p.Kind == GameKind.Slot) != null) { var slots = plots.Where(p => p.Kind == GameKind.Slot).ToList(); res = _g.SetMachine(slots[r.Next(slots.Count)].Id, r.Next(Machines)); if (res.Ok) swapped++; PlaceSync(); }
                    double took = watch.Elapsed.TotalMilliseconds; slow = Math.Max(slow, took); if (took > 33) Debug.Log($"SOAK PLACE slow: act {act} {any} {took:0} ms, {res.Message}"); if (_g.Finance.Cash != want) PlaceTest.Fail($"money: act {act} {any}: {_g.Finance.Cash} instead of {want}: {res.Message}");
                    foreach (var p in _g.Plots) if (p.Owned && !p.Stored) { if (!_standing.TryGetValue(p.Id, out var s) || s.Plot.id != p.Id || !s.Root.gameObject.activeSelf || p.Kind == GameKind.Slot && s.Plot.variant % Machines != p.Variant % Machines || (s.Root.position - Pos(p.X, p.Z)).sqrMagnitude > .0001f) PlaceTest.Fail("model of " + p.Id + " is not where the rules have it after act " + act + " " + any); } int seen = GameRoot.Stations.Count(s => s.Root.gameObject.activeSelf); if (_hold == null && seen != _g.Plots.Count(p => p.Owned && !p.Stored)) PlaceTest.Fail($"{seen} games to be seen, {_g.Plots.Count(p => p.Owned && !p.Stored)} owned after act {act} {any}: " + string.Join(", ", GameRoot.Stations.Where(x => x.Root.gameObject.activeSelf && (!_standing.TryGetValue(x.Plot.id, out var y) || y != x || !Stands(x.Plot.id))).Select(x => x.Root.name + " as " + x.Plot.id + " made " + _made.Contains(x) + " stands " + Stands(x.Plot.id))) + " " + res.Message);
                }
                if (f % 1800 == 1799) { string text = _g.Save(); string Where(ManagerGame g) => string.Join(";", g.Plots.Where(p => p.Owned).Select(p => $"{p.Id} {p.X:0.000} {p.Z:0.000} {p.Yaw} {p.Stored}").Concat(g.OwnGoods.Select(x => $"{x.Key} {x.X:0.000} {x.Z:0.000} {x.Stored}"))); string was = Where(_g); decimal money = _g.Finance.Cash; Unhook(); foreach (var x in _figs.Values) x.P.Remove(); _figs.Clear(); since.Clear(); Begin(ManagerGame.Load(text, _plan)); loads++; if (Where(_g) != was || _g.Finance.Cash != money) PlaceTest.Fail("another house after loading"); }
                yield return null;
            }
            if (_walk) ToggleWalk(); HoldEnd(); int stations = GameRoot.Stations.Count; GameRoot.Go("GuestMode"); yield return null; if (GameRoot.Stations.Count != _home.Count || _home.Any(h => h.Key.Plot != h.Value || (h.Key.Root.position - new Vector3(h.Value.x, 0, -h.Value.z)).sqrMagnitude > .0001f)) PlaceTest.Fail("guest mode does not have the building's own places back");
            Debug.Log($"SOAK PLACE {seconds} s: bought {bought}, placed {placed}, moved {moved}, packed {packed}, sold {sold}, painted {painted}, refused {refused}, machines changed {swapped}, loaded {loads}, on the way too long {stuck}, slowest command {slow:0} ms, {_made.Count} models built new or ahead, {PlaceTest.Bad} failures"); if (stuck > 3) PlaceTest.Fail("people get stuck");
        }
    }
}
