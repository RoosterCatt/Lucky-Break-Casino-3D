using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Casino.Core.Slots;
using UnityEngine;

namespace Lbc.Games
{
    /// <summary>
    /// The look of one kind of slot machine: symbols, background, colours and the pictures on sign, deck, wheel and resting
    /// screen. Shared by all cabinets of that kind.
    /// </summary>
    public sealed class SlotSkin
    {
        /// <summary>Size of the screen picture; all places on the screen are given in it.</summary>
        public const int W = 1280, H = 800; public const int Cell = 256;
        private static readonly Dictionary<string, SlotSkin> _all = new Dictionary<string, SlotSkin>();
        public static SlotSkin Of(SlotMachine m) { if (!_all.TryGetValue(m.Id, out var s) || s.Idle.Texture == null) _all[m.Id] = s = new SlotSkin(m); return s; }

        public readonly SlotMachine M; /// <summary>The machine whose jackpot stands on the sign.</summary>
        public SlotMachine Bank => Fortune ? FortuneRules.Bank : M; public bool Fortune => M.Id == FortuneRules.Id; public readonly Texture2D Atlas; public readonly Pad Idle = new Pad(W, H), Top = new Pad(800, 320), Deck = new Pad(900, 300); public Pad Wheel; public readonly Color Body, Glow, Glow2, Title, ReelTop, ReelLow, Rim, Dark, Ink2;
        private readonly Sprite[] _symbols; private readonly Sprite _scene, _sceneTop; private readonly Dictionary<string, int> _index = new Dictionary<string, int>(); private readonly string _name; private int _page = -1; private float _nextPage, _nextTop; private static int _paidFrame = -1; private int[] _rest;
        /// <summary>The window with the reels on the screen.</summary>
        public readonly Rect Window; public readonly float CellW, CellH, Gap = 6, Shift;

        private SlotSkin(SlotMachine m)
        {
            M = m; for (int i = 0; i < m.Symbols.Count; i++) _index[m.Symbols[i].Id] = i; _name = m.Name.ToUpperInvariant();
            CellW = m.ReelCount == 3 ? 236 : 216; CellH = m.RowCount == 1 ? 290 : 172; float w = CellW * m.ReelCount + Gap * (m.ReelCount - 1); Window = new Rect((W - w) / 2, 112, w, 516); Shift = (Window.height - CellH * m.RowCount) / 2;
            Color C(string s) => Pal.Hex(s); Rim = C("#2A1608"); Dark = new Color(.04f, .02f, .03f); Ink2 = C("#2A1608"); string scene;
            switch (m.Id)
            {
                case "lucky-sevens": Body = C("#A3121B"); Glow = C("#FF3B2E"); Glow2 = C("#FFC23A"); Title = C("#FFD24A"); ReelTop = C("#FFF8E6"); ReelLow = C("#F0DDB4"); scene = Rays("#7A0A12", "#C4161C", "#F0A020", 26, 80, 46); break;
                case "liberty-bell": Body = C("#16316E"); Glow = C("#FFB52E"); Glow2 = C("#FF4A3A"); Title = C("#FFE9B0"); ReelTop = C("#FFFBEF"); ReelLow = C("#E9DDC0"); scene = Liberty(); break;
                case "double-diamond": Body = C("#123F5C"); Glow = C("#56D8FF"); Glow2 = C("#F2FBFF"); Title = C("#D8F6FF"); ReelTop = C("#17395A"); ReelLow = C("#0A1C33"); Rim = C("#E6F8FF"); Ink2 = C("#CFEFFF"); scene = Facets(); break;
                case "pharaohs-fortune": Body = C("#8A5A14"); Glow = C("#FFC23A"); Glow2 = C("#28D0C0"); Title = C("#FFD968"); ReelTop = C("#FFF0C2"); ReelLow = C("#E3BE73"); scene = Egypt(); break;
                case "haunted-hollow": Body = C("#3B1159"); Glow = C("#FF7A1E"); Glow2 = C("#7CFF4A"); Title = C("#FF9A32"); ReelTop = C("#D9C6EE"); ReelLow = C("#9A7FC2"); Rim = C("#1C0A2C"); scene = Haunted(); break;
                case "gold-rush": Body = C("#6E3A12"); Glow = C("#FFA51E"); Glow2 = C("#FFE27A"); Title = C("#FFD35A"); ReelTop = C("#FBEBC6"); ReelLow = C("#D9B77C"); scene = Desert(); break;
                case "ocean-treasure": Body = C("#0A5C74"); Glow = C("#33E6E0"); Glow2 = C("#4A8CFF"); Title = C("#BDFBFF"); ReelTop = C("#D6F6FC"); ReelLow = C("#7FCBE0"); Rim = C("#06293A"); scene = Sea(); break;
                default: Body = C("#5A1596"); Glow = C("#FFAE2A"); Glow2 = C("#FFD06A"); Title = C("#FFD24A"); ReelTop = C("#FFFFFF"); ReelLow = C("#E9E4F2"); Rim = C("#2A0A4A"); scene = Rays("#1C2FA8", "#6A1CB4", "#FF4AB0", 24, 80, 60); break;
            }
            var paint = new Ink(640, 400, 4).Draw(scene); var t = paint.Picture(); _scene = Sprite.Create(t, new Rect(0, 0, 640, 400), Vector2.one / 2, 100, 0, SpriteMeshType.FullRect); _sceneTop = Sprite.Create(t, new Rect(0, 100, 640, 256), Vector2.one / 2, 100, 0, SpriteMeshType.FullRect);
            Atlas = new Texture2D(Cell * 4, Cell * 4, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 }; var px = new Color32[Cell * Cell * 16]; _symbols = new Sprite[m.Symbols.Count];
            for (int i = 0; i < _symbols.Length; i++)
            {
                var s = m.Symbols[i]; if (!Better.TryGetValue(m.Id + "." + s.Id, out string art)) art = SlotArtData.All[m.Id + "." + s.Id]; var box = Ink.Extent(art); float k = Mathf.Min(3.6f, 224 / Mathf.Max(box.width, box.height)); var ink = new Ink(Cell, Cell, k, Cell / 2 - box.center.x * k, Cell / 2 - 3 - box.center.y * k).Draw(art); if (s.IsWild) ink = ink.With(new Ink(Cell, Cell, 2.3f, 13, 10).Draw(WildTag)); ink.Gloss(Rim); ink.Into(px, Cell * 4, Cell * 4, i % 4 * Cell, i / 4 * Cell); ink.Smear(26).Into(px, Cell * 4, Cell * 4, i % 4 * Cell, (i / 4 + 2) * Cell); _symbols[i] = Sprite.Create(Atlas, new Rect(i % 4 * Cell, (3 - i / 4) * Cell, Cell, Cell), Vector2.one / 2, 100, 0, SpriteMeshType.FullRect);
            }
            Atlas.SetPixels32(px); Atlas.Apply(true, true); if (Fortune) { Wheel = new Pad(1024, 1024); PaintWheel(m.MinBet); } PaintTop(); PaintDeck(m.Denominations[0], 1, true, -1); Rest(true);
        }
        public int Index(SlotSymbol s) => _index[s.Id];
        public Rect CellAt(int row, int reel) => new Rect(Window.x + reel * (CellW + Gap), Window.y + Shift + row * CellH, CellW, CellH);

        /// <summary>Symbols drawn anew because the flat drawing of the 2D game is hard to recognise on a big screen.</summary>
        private static readonly Dictionary<string, string> Better = new Dictionary<string, string>
        {
            ["fortune-reels.wild"] = SlotArtData.All["double-diamond.diamond"], ["fortune-reels.seven"] = SlotArtData.All["lucky-sevens.seven"], ["fortune-reels.cherry"] = SlotArtData.All["lucky-sevens.cherry"], ["fortune-reels.lemon"] = SlotArtData.All["lucky-sevens.lemon"],
            ["fortune-reels.bar1"] = @"L0 0 0 1;#3A6BE0 0;#12287E 1|#F2CE72~2.2|M10 34L90 34L90 66L10 66Z
-|#FFFFFF~5.4|M27 41.0L27 59.0M27 41.0L34 41.0C41 41.0 41 49.7 34 49.7L27 49.7M34 49.7C42 49.7 42 59.0 34 59.0L27 59.0M45 59.0L51 41.0L57 59.0M47.3 53.2L54.7 53.2M63 59.0L63 41.0L69 41.0C77 41.0 77 50.3 69 50.3L63 50.3M69 50.3L76 59.0",
            ["fortune-reels.bar2"] = @"L0 0 0 1;#3A6BE0 0;#12287E 1|#F2CE72~2.2|M10 20L90 20L90 49L10 49Z
-|#FFFFFF~4.9|M27 26.4L27 42.6M27 26.4L34 26.4C41 26.4 41 34.2 34 34.2L27 34.2M34 34.2C42 34.2 42 42.6 34 42.6L27 42.6M45 42.6L51 26.4L57 42.6M47.3 37.4L54.7 37.4M63 42.6L63 26.4L69 26.4C77 26.4 77 34.8 69 34.8L63 34.8M69 34.8L76 42.6
L0 0 0 1;#3A6BE0 0;#12287E 1|#F2CE72~2.2|M10 52L90 52L90 81L10 81Z
-|#FFFFFF~4.9|M27 58.4L27 74.6M27 58.4L34 58.4C41 58.4 41 66.2 34 66.2L27 66.2M34 66.2C42 66.2 42 74.6 34 74.6L27 74.6M45 74.6L51 58.4L57 74.6M47.3 69.4L54.7 69.4M63 74.6L63 58.4L69 58.4C77 58.4 77 66.8 69 66.8L63 66.8M69 66.8L76 74.6",
            ["fortune-reels.bar3"] = @"L0 0 0 1;#3A6BE0 0;#12287E 1|#F2CE72~2.2|M10 8L90 8L90 35L10 35Z
-|#FFFFFF~4.6|M27 13.9L27 29.1M27 13.9L34 13.9C41 13.9 41 21.2 34 21.2L27 21.2M34 21.2C42 21.2 42 29.1 34 29.1L27 29.1M45 29.1L51 13.9L57 29.1M47.3 24.2L54.7 24.2M63 29.1L63 13.9L69 13.9C77 13.9 77 21.8 69 21.8L63 21.8M69 21.8L76 29.1
L0 0 0 1;#3A6BE0 0;#12287E 1|#F2CE72~2.2|M10 37L90 37L90 64L10 64Z
-|#FFFFFF~4.6|M27 42.9L27 58.1M27 42.9L34 42.9C41 42.9 41 50.2 34 50.2L27 50.2M34 50.2C42 50.2 42 58.1 34 58.1L27 58.1M45 58.1L51 42.9L57 58.1M47.3 53.2L54.7 53.2M63 58.1L63 42.9L69 42.9C77 42.9 77 50.8 69 50.8L63 50.8M69 50.8L76 58.1
L0 0 0 1;#3A6BE0 0;#12287E 1|#F2CE72~2.2|M10 66L90 66L90 93L10 93Z
-|#FFFFFF~4.6|M27 71.9L27 87.1M27 71.9L34 71.9C41 71.9 41 79.2 34 79.2L27 79.2M34 79.2C42 79.2 42 87.1 34 87.1L27 87.1M45 87.1L51 71.9L57 87.1M47.3 82.2L54.7 82.2M63 87.1L63 71.9L69 71.9C77 71.9 77 79.8 69 79.8L63 79.8M69 79.8L76 87.1",
            ["fortune-reels.turn"] = @"#F2C23A|#6E4C12~2|E50 50 46 46
#E3262E|-|M50 50L50.0 10.0L56.3 10.5L62.4 12.0L68.2 14.4L73.5 17.6L78.3 21.7Z
#FFD21E|-|M50 50L78.3 21.7L82.4 26.5L85.6 31.8L88.0 37.6L89.5 43.7L90.0 50.0Z
#1F6FE0|-|M50 50L90.0 50.0L89.5 56.3L88.0 62.4L85.6 68.2L82.4 73.5L78.3 78.3Z
#26A94A|-|M50 50L78.3 78.3L73.5 82.4L68.2 85.6L62.4 88.0L56.3 89.5L50.0 90.0Z
#FF7A14|-|M50 50L50.0 90.0L43.7 89.5L37.6 88.0L31.8 85.6L26.5 82.4L21.7 78.3Z
#8A2BC2|-|M50 50L21.7 78.3L17.6 73.5L14.4 68.2L12.0 62.4L10.5 56.3L10.0 50.0Z
#F0489A|-|M50 50L10.0 50.0L10.5 43.7L12.0 37.6L14.4 31.8L17.6 26.5L21.7 21.7Z
#18B4C4|-|M50 50L21.7 21.7L26.5 17.6L31.8 14.4L37.6 12.0L43.7 10.5L50.0 10.0Z
-|#FFFFFF~1.4|M50 50L50.0 10.0M50 50L78.3 21.7M50 50L90.0 50.0M50 50L78.3 78.3M50 50L50.0 90.0M50 50L21.7 78.3M50 50L10.0 50.0M50 50L21.7 21.7
#F2C23A|#6E4C12~1.6|E50 50 12 12
#FFF6D0|-|E50.0 7.0 2 2E71.5 12.8 2 2E87.2 28.5 2 2E93.0 50.0 2 2E87.2 71.5 2 2E71.5 87.2 2 2E50.0 93.0 2 2E28.5 87.2 2 2E12.8 71.5 2 2E7.0 50.0 2 2E12.8 28.5 2 2E28.5 12.8 2 2
#FFFFFF|#8A1020~2|M42 0L58 0L50 18Z",
        };

        // ---- backgrounds, on a field of 160 x 100

        private const string WildTag = "#5A0A0A|-|M8 78L92 74L94 95L10 99Z\nL0 0 0 1;#FF5A3A 0;#B5121A 1|#FFD86A~2|M9 77L91 73L93 93L11 97Z\n-|#FFF3C8~4.4|M20 81L24 92L29 83L34 91L37 80M46 79.5L46.8 90.5M55 79L55.8 90L64 89.6M70 78.3L70.8 89.3C82 89 82 77.6 70 78.3";
        private static string N(float v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        private static string Rays(string dark, string light, string heart, int n, float cx, float cy)
        {
            var s = new StringBuilder($"{dark}|-|B0 0 160 100\n"); for (int i = 0; i < n; i++) { float a = i * 2 * Mathf.PI / n, b = a + Mathf.PI / n; s.Append($"{light}|-|M{N(cx)} {N(cy)}L{N(cx + Mathf.Cos(a) * 200)} {N(cy + Mathf.Sin(a) * 200)}L{N(cx + Mathf.Cos(b) * 200)} {N(cy + Mathf.Sin(b) * 200)}Z\n"); }
            return s.Append($"R.5 .5 .5 .5;#FF{heart.Substring(1)} 0;#00{heart.Substring(1)} 1|-|E{N(cx)} {N(cy)} 95 62\n").ToString();
        }
        private static string Star(float x, float y, float r, string c, int points = 5, float inner = .42f, float turn = 0) { var s = new StringBuilder(c + "|-|M"); for (int i = 0; i < points * 2; i++) { float a = turn + i * Mathf.PI / points - Mathf.PI / 2, d = i % 2 == 0 ? r : r * inner; s.Append((i == 0 ? "" : "L") + N(x + Mathf.Cos(a) * d) + " " + N(y + Mathf.Sin(a) * d)); } return s.Append("Z\n").ToString(); }
        private static string Liberty()
        {
            var s = new StringBuilder("L0 0 0 1;#0A1C4C 0;#1D3F8C 1|-|B0 0 160 100\n"); for (int i = 0; i < 9; i++) { float y = 34 + i * 9; s.Append($"{(i % 2 == 0 ? "#B3202A" : "#F1E6CF")}|-|M0 {N(y)}C40 {N(y - 12)} 70 {N(y + 12)} 105 {N(y)}C130 {N(y - 9)} 150 {N(y - 6)} 160 {N(y - 2)}L160 {N(y + 8)}C150 {N(y + 3)} 130 {N(y)} 105 {N(y + 9)}C70 {N(y + 21)} 40 {N(y - 3)} 0 {N(y + 9)}Z\n"); }
            foreach (float x in new[] { 8f, 21f, 34f, 126f, 139f, 152f }) s.Append(Star(x, 7, 4.2f, "#FFE9B0")); return s.ToString();
        }
        private static string Facets()
        {
            var r = new System.Random(5); var s = new StringBuilder("#07182B|-|B0 0 160 100\n"); string[] c = { "#0D2C49", "#123E62", "#0A2238", "#1B5A84", "#0F3454", "#2A7FAE" }; var p = new Vector2[10, 7]; for (int i = 0; i < 10; i++) for (int j = 0; j < 7; j++) p[i, j] = new Vector2(i * 18 - 1 + (float)r.NextDouble() * 10 - 5, j * 17 - 1 + (float)r.NextDouble() * 9 - 4);
            string P(Vector2 v) => N(v.x) + " " + N(v.y); for (int i = 0; i < 9; i++) for (int j = 0; j < 6; j++) { s.Append($"{c[r.Next(6)]}|#40BFEFFF~.2|M{P(p[i, j])}L{P(p[i + 1, j])}L{P(p[i, j + 1])}Z\n{c[r.Next(6)]}|#40BFEFFF~.2|M{P(p[i + 1, j])}L{P(p[i + 1, j + 1])}L{P(p[i, j + 1])}Z\n"); }
            for (int i = 0; i < 16; i++) s.Append(Star((float)r.NextDouble() * 160, (float)r.NextDouble() * 100, 1.5f + (float)r.NextDouble() * 3, "#E8FBFF", 4, .16f)); return s.ToString();
        }
        private static string Egypt() => "L0 0 0 1;#3A1450 0;#B23A2A .45;#FF9A32 .72;#FFD46A 1|-|B0 0 160 100\nR.5 .5 .5 .5;#FFFFF0B0 0;#90FFC84A .5;#00FFB03A 1|-|E118 40 34 34\n#FFF3C0|-|E118 40 11 11\n" + Star(20, 8, 1, "#FFE9B0", 4, .3f) + Star(48, 14, 1.3f, "#FFE9B0", 4, .3f) + Star(78, 6, 1.1f, "#FFE9B0", 4, .3f) +
            "#8A4A1E|-|M-20 84L34 30L88 84Z\n#D98B32|-|M-20 84L34 30L44 84Z\n#6E3816|-|M66 86L104 50L144 86Z\n#BD7228|-|M66 86L104 50L110 86Z\n#5A2C12|-|M128 88L150 66L176 88Z\n#A4611F|-|M128 88L150 66L153 88Z\nL0 0 0 1;#E0A24A 0;#8A5218 1|-|M0 84C40 76 70 88 110 82C135 78 150 82 160 84L160 100L0 100Z\n#50FFE0A0|-|M0 90C50 82 90 95 160 89L160 91C90 97 50 84 0 92Z\n#2A1206|#2A1206~1.6|M8 90C10 74 9 66 13 56\n-|#1F3A12~2.2|M13 56C6 52 2 55 0 60M13 56C8 47 2 47 -2 50M13 56C20 50 25 52 28 58M13 56C18 46 25 46 29 49M13 56C12 48 14 44 17 41\n";
        private static string Haunted()
        {
            string bat = "", trees = ""; foreach (var (x, y, k) in new[] { (28f, 14f, 1f), (58f, 8f, .7f), (132f, 22f, .9f), (146f, 10f, .6f) }) bat += $"#0B0412|-|M{N(x)} {N(y)}C{N(x + 3 * k)} {N(y - 4 * k)} {N(x + 7 * k)} {N(y - 4 * k)} {N(x + 11 * k)} {N(y - 1 * k)}C{N(x + 8 * k)} {N(y - 1 * k)} {N(x + 7 * k)} {N(y + 1 * k)} {N(x + 6 * k)} {N(y + 3 * k)}C{N(x + 4 * k)} {N(y + 1 * k)} {N(x + 2 * k)} {N(y + 2 * k)} {N(x)} {N(y + 4 * k)}C{N(x - 2 * k)} {N(y + 2 * k)} {N(x - 4 * k)} {N(y + 1 * k)} {N(x - 6 * k)} {N(y + 3 * k)}C{N(x - 7 * k)} {N(y + 1 * k)} {N(x - 8 * k)} {N(y - 1 * k)} {N(x - 11 * k)} {N(y - 1 * k)}C{N(x - 7 * k)} {N(y - 4 * k)} {N(x - 3 * k)} {N(y - 4 * k)} {N(x)} {N(y)}Z\n";
            foreach (float x in new[] { 6f, 153f }) trees += $"-|#0E0518~2.4|M{N(x)} 100L{N(x)} 62L{N(x + 4)} 40M{N(x)} 66L{N(x - 9)} 48L{N(x - 10)} 36M{N(x)} 60L{N(x + 10)} 46L{N(x + 13)} 34M{N(x - 9)} 48L{N(x - 16)} 42\n";
            return "L0 0 0 1;#12062A 0;#3E1466 .5;#8A2E6E .85;#D8562A 1|-|B0 0 160 100\nR.5 .5 .5 .5;#FFFFF0C0 0;#80FFD88A .4;#00FFB060 1|-|E104 24 34 34\n#FFF1C6|-|E104 24 14 14\n#30C8A060|-|E100 20 3 3\n#30C8A060|-|E109 28 4 3\n" + bat + "#22093A|-|M0 78C30 62 50 74 80 70C110 66 130 78 160 68L160 100L0 100Z\n#14061F|-|M112 76L112 56L116 56L116 48L120 42L124 48L124 56L132 56L132 50L138 42L144 50L144 76Z\n#FFB03A|-|B118 50 3 4B115 61 4 6B125 61 4 6B136 53 4 5B136 64 4 6\n" + trees + "#12051C|-|M0 90C40 80 80 92 120 86C140 83 150 86 160 88L160 100L0 100Z\n#3A2A50|-|M36 90L36 82C36 77 44 77 44 82L44 90ZM52 92L52 86C52 82 58 82 58 86L58 92Z\n";
        }
        private static string Desert() => "L0 0 0 1;#3C5FA0 0;#F2A65A .5;#FFD98A .72;#E8A050 1|-|B0 0 160 100\nR.5 .5 .5 .5;#FFFFF6D0 0;#00FFE090 1|-|E40 44 32 32\n#FFF6D0|-|E40 44 9 9\n#B5562A|-|M0 78L0 46L10 44L14 36L34 35L38 46L46 48L52 78Z\n#8E3C1C|-|M100 80L106 50L112 48L114 38L136 37L140 47L150 49L160 46L160 80Z\n#70D98A4A|-|M0 52L38 50L39 53L0 56ZM106 54L140 51L160 52L160 55L106 58Z\nL0 0 0 1;#D98A3A 0;#7A4216 1|-|M0 76C40 70 100 80 160 74L160 100L0 100Z\n#3E6A2C|#24441A~.8|M12 94L12 62C12 57 18 57 18 62L18 74C22 74 22 72 22 66C22 62 27 62 27 66C27 78 26 80 18 80L18 94Z\n#3E6A2C|#24441A~.8|M146 96L146 66C146 61 152 61 152 66L152 96ZM146 82C138 82 137 80 137 72C137 68 142 68 142 72C142 76 142 77 146 77Z\n#5A3414|#2E1808~1|M52 98L56 84L104 84L108 98Z\n#FFD35A|#A86A10~.6|M56 86C60 78 66 80 70 77C76 73 82 79 88 77C94 75 100 82 104 86Z\n#FFF0A8|-|E66 82 2 1.4E78 80 2.4 1.6E92 82 2 1.4\n";
        private static string Sea()
        {
            var r = new System.Random(3); var s = new StringBuilder("L0 0 0 1;#36C6E0 0;#0F7FB4 .4;#0A3F78 .8;#06224A 1|-|B0 0 160 100\n"); foreach (float x in new[] { 14f, 46f, 80f, 112f, 140f }) s.Append($"L0 0 0 1;#50FFFFFF 0;#00FFFFFF 1|-|M{N(x)} 0L{N(x + 12)} 0L{N(x + 4)} 84L{N(x - 20)} 84Z\n");
            for (int i = 0; i < 26; i++) { float x = (float)r.NextDouble() * 160, y = (float)r.NextDouble() * 96, d = .8f + (float)r.NextDouble() * 2; s.Append($"#30FFFFFF|#90E8FFFF~.4|E{N(x)} {N(y)} {N(d)} {N(d)}\n"); }
            foreach (var (x, h, c) in new[] { (4f, 46f, "#1E8A5A"), (10f, 34f, "#2BAA6A"), (150f, 50f, "#1E8A5A"), (156f, 32f, "#2BAA6A") }) s.Append($"-|{c}~2.6|M{N(x)} 100C{N(x - 7)} {N(100 - h * .3f)} {N(x + 7)} {N(100 - h * .6f)} {N(x)} {N(100 - h)}\n");
            foreach (var (x, c) in new[] { (22f, "#FF6A6A"), (134f, "#FF9A4A") }) s.Append($"-|{c}~3|M{N(x)} 98L{N(x)} 84L{N(x - 7)} 74M{N(x)} 86L{N(x + 6)} 72M{N(x - 4)} 78L{N(x - 3)} 68\n");
            return s.Append("L0 0 0 1;#E8CE8E 0;#9A7A42 1|-|M0 94C40 86 90 97 160 91L160 100L0 100Z\n#6E3E14|#3A1E08~1|M62 97L62 86C62 80 98 80 98 86L98 97Z\n#FFD35A|#8A5A10~.7|M62 88L98 88L98 90L62 90ZM78 86L82 86L82 93L78 93Z\n#FFE48A|-|E60 96 2.2 1.6E101 95.5 2.2 1.6E106 97 2 1.4\n").ToString();
        }

        // ---- painting

        private static Sprite _fade, _roll;
        private static Sprite Strip(Func<float, float> alpha) { var t = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; for (int y = 0; y < 64; y++) t.SetPixel(0, y, new Color(1, 1, 1, alpha((y + .5f) / 64))); t.Apply(); return Sprite.Create(t, new Rect(0, 0, 1, 64), Vector2.one / 2, 100, 0, SpriteMeshType.FullRect); }
        /// <summary>White above, clear below.</summary>
        public static Sprite Fade => _fade != null ? _fade : _fade = Strip(v => v);
        /// <summary>Dense at the upper and lower edge: the roundness of a reel.</summary>
        public static Sprite Roll => _roll != null ? _roll : _roll = Strip(v => { float d = Mathf.Abs(v * 2 - 1); return d * d * d * .72f; });
        public void Symbol(Ui g, int i, float cx, float cy, float size, float alpha = 1) => g.Sprite(_symbols[i], cx - size / 2, cy - size / 2, size, size, new Color(1, 1, 1, alpha));
        private void Scene(Ui g, float dark) { g.Sprite(_scene, 0, 0, W, H, Color.white); if (dark > 0) g.Rect(0, 0, W, H, new Color(0, 0, 0, dark)); }
        /// <summary>Big letters with a dark edge and a light upper side.</summary>
        public static void Logo(Ui g, string s, float cx, float cy, float size, Color c, float max = 0, Face face = Face.Serif)
        {
            if (max > 0) { float w = Ui.Width(s, size, face); if (w > max) size *= max / w; } float d = Mathf.Max(2, size * .045f); var dark = new Color(.1f, .02f, .02f, .9f); g.Center(s, cx + d * 1.6f, cy + d * 2.4f, size, new Color(0, 0, 0, .55f), face); foreach (var (x, y) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1), (-1, -1), (1, 1), (1, -1), (-1, 1) }) g.Center(s, cx + x * d, cy + y * d, size, dark, face); g.Center(s, cx, cy + d * .5f, size, Color.Lerp(c, Color.black, .3f), face); g.Center(s, cx, cy, size, c, face);
        }
        public static string Cash(decimal v) => v < 1000 || v != Math.Floor(v) ? "$" + v.ToString("#,0.00", System.Globalization.CultureInfo.InvariantCulture) : Session.Money(v);
        public static string Coin(decimal d) => d < 1 ? (d * 100).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "¢" : Session.Money(d);

        /// <summary>Everything on the screen that does not move: background, reel beds, title and meters.</summary>
        public void Screen(Ui g, decimal denom, int level, string credit, string win, string message, decimal pot, bool lit)
        {
            Scene(g, 0); g.Sprite(Fade, 0, 0, W, 130, new Color(0, 0, 0, .7f)); g.Rect(0, 636, W, H - 636, new Color(.03f, .015f, .02f, .78f)); float t = 14; g.Round(Window.x - t - 6, Window.y - t - 6, Window.width + 2 * t + 12, Window.height + 2 * t + 12, 22, new Color(0, 0, 0, .55f)); g.Round(Window.x - t, Window.y - t, Window.width + 2 * t, Window.height + 2 * t, 18, Color.Lerp(Glow, Color.black, .35f)); g.Outline(Window.x - t, Window.y - t, Window.width + 2 * t, Window.height + 2 * t, 18, lit ? Color.white : Glow2); g.Rect(Window.x - 5, Window.y - 5, Window.width + 10, Window.height + 10, Dark);
            for (int r = 0; r < M.ReelCount; r++) { float x = Window.x + r * (CellW + Gap); g.Rect(x, Window.y, CellW, Window.height, ReelLow); g.Sprite(Fade, x, Window.y, CellW, Window.height, ReelTop); if (M.RowCount > 1) for (int i = 1; i < M.RowCount; i++) g.Rect(x + 10, Window.y + i * CellH - 1, CellW - 20, 2, Pal.A(Dark, .12f)); }
            if (M.RowCount == 1) { float y = Window.center.y; g.Rect(Window.x - t, y - 3, Window.width + 2 * t, 6, new Color(.8f, .05f, .05f, .55f)); }
            if (M.ReelCount == 3) Sides(g, denom, level);
            if (M.CashLink != null) { Logo(g, _name, 500, 52, 62, Title, 720); g.Round(900, 14, 360, 78, 16, Pal.Hex("#0C5A2C")); g.Outline(900, 14, 360, 78, 16, Pal.Hex("#9CFFB0")); g.Center("BIG MONEY", 985, 53, 30, Pal.Hex("#C8FFD0"), Face.Bold, 150); g.Center(Cash(pot * denom), 1158, 53, 46, Color.white, Face.Digits, 180); }
            else Logo(g, _name, W / 2, 52, 70, Title, 1000);
            g.Center(message, W / 2, 668, 34, Pal.Cream, Face.Bold, 1200); Meter(g, 24, 400, "CREDIT", credit, Pal.Cream); Meter(g, 440, 300, "BET", Cash(M.TotalBet(denom, level)), Pal.Cream); Meter(g, 756, 500, "WIN", win, Pal.Hex("#FFE14A"));
        }
        private void Meter(Ui g, float x, float w, string label, string value, Color c) { g.Round(x, 698, w, 90, 14, new Color(.01f, .01f, .015f, .95f)); g.Outline(x, 698, w, 90, 14, Color.Lerp(Glow, Color.black, .2f)); g.Text(label, x + 18, 706, 22, Glow2, 0, Face.Bold); g.Center(value, x + w / 2 + 20, 752, 60, c, Face.Digits, w - 60); }
        /// <summary>Three-reel machines have room beside the reels: what the best symbols pay.</summary>
        private void Sides(Ui g, decimal denom, int level)
        {
            decimal line = M.LineBet(denom, level); var best = M.Symbols.Select((s, i) => (i, pay: M.Multiplier(s.Id, 3))).Where(p => p.pay > 0).OrderByDescending(p => p.pay).ToList();
            void Panel(float x, List<(int i, decimal pay)> rows, string head) { g.Round(x, 100, 236, 530, 18, new Color(.03f, .02f, .03f, .82f)); g.Outline(x, 100, 236, 530, 18, Glow); g.Center(head, x + 118, 130, 28, Glow2, Face.Bold); for (int k = 0; k < rows.Count; k++) { float y = 160 + k * 154; for (int q = 0; q < 3; q++) Symbol(g, rows[k].i, x + 50 + q * 68, y + 38, 76); g.Center(Cash(rows[k].pay * line), x + 118, y + 104, 42, Pal.Cream, Face.Digits, 210); } }
            Panel(18, best.Take(3).Select(p => (p.i, p.pay)).ToList(), "TOP PAYS"); Panel(1026, best.Skip(3).Take(3).Select(p => (p.i, p.pay)).ToList(), M.LineCount == 1 ? "1 LINE" : M.LineCount + " LINES"); if (!Fortune) return;
            var (low, high) = FortuneRules.Range; decimal bet = M.TotalBet(denom, level); g.Round(1034, 456, 220, 166, 14, Pal.Hex("#2A0E6A")); g.Outline(1034, 456, 220, 166, 14, Glow2); Symbol(g, M.Symbols.Count - 1, 1144, 506, 96); g.Center("spins the big wheel", 1144, 566, 22, Pal.Cream, Face.Bold, 204); g.Center(Session.Money(low * bet) + " to " + Session.Money(high * bet), 1144, 596, 30, Glow2, Face.Digits, 204);
        }

        /// <summary>The resting screen: changes its page every few seconds. now = draw at once.</summary>
        public void Rest(bool now = false)
        {
            if (!now && (Time.time < _nextPage || _paidFrame == Time.frameCount)) return; _paidFrame = Time.frameCount; _nextPage = Time.time + 4.2f + _index.Count % 3 * .4f + (float)(M.Id.Length % 5) * .13f; _page = (_page + 1) % 3; var r = new System.Random(M.Id.Length + _page * 7); if (_page == 0) { _rest = new int[M.ReelCount]; for (int i = 0; i < _rest.Length; i++) _rest[i] = r.Next(M.Reels[i].Length); }
            Idle.Draw(Color.black, g =>
            {
                if (_page == 1) { Scene(g, .12f); g.Sprite(Shapes.Soft, 40, 60, 1200, 560, new Color(0, 0, 0, .55f)); Logo(g, _name, W / 2, 250, 170, Title, 1180); g.Center(M.Theme, W / 2, 380, 46, Pal.Cream, Face.Bold); int n = Mathf.Min(5, M.Symbols.Count); for (int i = 0; i < n; i++) Symbol(g, i, W / 2 + (i - (n - 1) / 2f) * 220, 540, 210); Press(g); return; }
                decimal d = M.Denominations[0]; Screen(g, d, 1, "PRESS SPIN", "", _page == 0 ? M.LineCount + (M.LineCount == 1 ? " line" : " lines") + ", from " + Cash(M.MinBet) + " a spin" : "Every spin can win the jackpot", M.CashLink?.BigMoneySeedCredits ?? 0, _page == 2);
                for (int reel = 0; reel < M.ReelCount; reel++) for (int row = 0; row < M.RowCount; row++) { var c = CellAt(row, reel).center; int s = _page == 2 && row == M.RowCount / 2 ? _index[M.Symbols.OrderByDescending(q => M.Multiplier(q.Id, M.ReelCount)).First().Id] : Index(M.Reels[reel].At(_rest[reel] + row)); Symbol(g, s, c.x, c.y, Mathf.Min(CellW, CellH) * 1.04f); }
                for (int reel = 0; reel < M.ReelCount; reel++) g.Sprite(Roll, Window.x + reel * (CellW + Gap), Window.y, CellW, Window.height, Dark); if (_page == 2) { g.Round(W / 2 - 330, 270, 660, 200, 40, new Color(.05f, 0, .02f, .82f)); g.Outline(W / 2 - 330, 270, 660, 200, 40, Glow2); Logo(g, "JACKPOT", W / 2, 325, 74, Title); g.Center(Cash(Jackpots.Amount(Bank)), W / 2, 412, 84, Color.white, Face.Digits, 600); }
            });
        }
        private void Press(Ui g) { g.Round(W / 2 - 230, 676, 460, 84, 42, Glow); g.Outline(W / 2 - 230, 676, 460, 84, 42, Color.white); g.Center("PLAY NOW", W / 2, 718, 52, Pal.Hex("#200808")); }

        /// <summary>Redraws the jackpot sign when it is time; near = the player can read it.</summary>
        public void TickTop(bool near) { if (Time.time < _nextTop || _paidFrame == Time.frameCount) return; _paidFrame = Time.frameCount; _nextTop = Time.time + (near ? .16f : 1.4f); PaintTop(); }
        private void PaintTop() => Top.Draw(Color.black, g =>
        {
            g.Sprite(_sceneTop, 0, 0, 800, 320, Color.white); g.Rect(0, 0, 800, 320, new Color(0, 0, 0, .25f)); var tiers = JackpotBank.TiersFor(M);
            if (tiers.Count == 1) { Logo(g, _name, 400, 50, 64, Title, 760); g.Round(36, 100, 728, 196, 30, new Color(.03f, 0, .01f, .88f)); g.Outline(36, 100, 728, 196, 30, Glow2); g.Center("JACKPOT", 400, 134, 42, Glow2, Face.Serif); g.Sprite(Shapes.Soft, 60, 130, 680, 180, Pal.A(Glow, .35f)); g.Center(Cash(Jackpots.Amount(Bank)), 400, 222, 122, Color.white, Face.Digits, 690); return; }
            Color[] c = { Pal.Hex("#FFD21E"), Pal.Hex("#FF5A4A"), Pal.Hex("#5AE06A"), Pal.Hex("#4AC8FF") }; for (int i = 0; i < tiers.Count; i++) { var t = tiers[tiers.Count - 1 - i]; float x = i % 2 == 0 ? 14 : 407, y = i / 2 == 0 ? 12 : 168, w = 379, h = 140; g.Round(x, y, w, h, 22, new Color(.04f, 0, .05f, .88f)); g.Outline(x, y, w, h, 22, c[i % 4]); g.Center(t.Name.ToUpperInvariant(), x + w / 2, y + 32, 40, c[i % 4], Face.Serif); g.Center(Cash(Jackpots.Amount(M, t)), x + w / 2, y + 92, 68, Color.white, Face.Digits, w - 30); }
        });

        // ---- the button panel

        public static readonly string[] Keys = { "PAYS", "COIN", "BET -", "MAX", "BET +", "SPIN" };
        public static readonly Rect[] KeyAt = { new Rect(24, 24, 170, 116), new Rect(24, 160, 170, 116), new Rect(218, 160, 126, 116), new Rect(354, 160, 126, 116), new Rect(490, 160, 126, 116), new Rect(650, 24, 230, 252) };
        public void PaintDeck(decimal denom, int level, bool ready, int hot, string label = null) => Deck.Draw(Pal.Hex("#0B0A0E"), g =>
        {
            g.Sprite(Fade, 0, 0, 900, 300, Pal.A(Body, .55f)); g.Round(218, 24, 398, 116, 14, new Color(0, 0, 0, .9f)); g.Outline(218, 24, 398, 116, 14, Glow); g.Text("BET x" + level, 238, 34, 28, Glow2, 0, Face.Bold); g.Text(Coin(denom), 596, 34, 28, Glow2, 1, Face.Bold); g.Center(Cash(M.TotalBet(denom, level)), 417, 98, 66, Pal.Cream, Face.Digits, 370);
            for (int i = 0; i < 5; i++) { var r = KeyAt[i]; bool on = hot == i; g.Round(r.x, r.y + 5, r.width, r.height, 18, Color.black); g.Round(r.x, r.y, r.width, r.height, 18, Color.Lerp(on ? Glow2 : Glow, Color.black, on ? 0 : ready ? .42f : .72f)); g.Sprite(Fade, r.x + 8, r.y + 6, r.width - 16, r.height * .45f, new Color(1, 1, 1, .22f)); g.Outline(r.x, r.y, r.width, r.height, 18, on ? Color.white : Color.Lerp(Glow, Color.white, .3f)); g.Center(Keys[i], r.center.x, r.center.y, 44, on ? Pal.Ink : Color.white, Face.Bold, r.width - 20); }
            var s = KeyAt[5]; float cx = s.center.x, cy = s.center.y; g.Circle(cx, cy, 122, new Color(.75f, .75f, .78f)); g.Circle(cx, cy, 112, Color.black); g.Circle(cx, cy, 106, hot == 5 ? Color.Lerp(Glow2, Color.white, .3f) : Color.Lerp(Pal.Hex("#E01818"), Color.black, ready ? 0 : .45f)); g.Sprite(Shapes.Soft, cx - 90, cy - 104, 180, 120, new Color(1, 1, 1, .45f)); g.Center(label ?? (ready ? "SPIN" : "STOP"), cx, cy + 4, 66, hot == 5 ? Pal.Ink : Color.white, Face.Bold, 190);
        });

        // ---- pay table

        public void Pays(Ui g, decimal denom, int level)
        {
            Scene(g, .72f); Logo(g, "WHAT WINS", W / 2, 44, 54, Title); decimal line = M.LineBet(denom, level), total = M.TotalBet(denom, level); int n = M.Symbols.Count, rows = (n + 1) / 2; float rh = M.LineCount > 5 ? 112 : 128;
            for (int i = 0; i < n; i++)
            {
                var s = M.Symbols[i]; float x = 24 + i / rows * 622, y = 84 + i % rows * (rh + 6); g.Round(x, y, 610, rh, 14, new Color(.02f, .01f, .03f, .8f)); g.Outline(x, y, 610, rh, 14, s.IsWild || s.IsScatter ? Glow2 : Color.Lerp(Glow, Color.black, .5f)); g.Round(x + 8, y + 8, rh - 16, rh - 16, 10, ReelTop); Symbol(g, i, x + rh / 2, y + rh / 2, rh - 12); string note = s.IsWild ? "  stands for every symbol" : s.IsScatter ? "  pays anywhere" : ""; g.Text(s.Name, x + rh + 10, y + 8, 28, Glow2, 0, Face.Bold); g.Text(note, x + rh + 10 + Ui.Width(s.Name, 28, Face.Bold), y + 12, 24, Pal.Cream);
                var pays = M.PayTable.Where(p => p.SymbolId == s.Id).OrderBy(p => p.Count).ToList(); for (int k = 0; k < pays.Count; k++) { float px = x + rh + 12 + k * 160; g.Text(pays[k].Count + "×", px, y + rh - 52, 28, Pal.Dim, 0, Face.Bold); g.Text(Cash(pays[k].Multiplier * (s.IsScatter ? total : line)), px + 38, y + rh - 54, 31, Pal.Cream, 0, Face.Digits); }
                if (pays.Count == 0) g.Text(Fortune ? "on reel 3: wheel, " + FortuneRules.Range.low + " to " + FortuneRules.Range.high + " × bet" : "pays nothing", x + rh + 12, y + rh - 52, 26, Pal.Dim);
            }
            float top = 84 + rows * (rh + 6) + 8; g.Center(Fortune ? "The wheel comes once in 30 games. Its pieces are not equally likely. The jackpot is on the wheel: higher bets, better chance." : "Matching symbols from the left on a line win. The jackpot can drop on every spin, more often with higher bets.", W / 2, top + 14, 25, Pal.Cream, Face.Text, 1220); if (M.CashLink != null) { g.Center("Two or more coins side by side pay. A chest collects all coins and the Big Money. The wheel and free games start by surprise.", W / 2, top + 44, 25, Pal.Hex("#FFE14A"), Face.Text, 1220); top += 26; }
            int per = 15; float cw = 78, q = 13; for (int i = 0; i < M.LineCount; i++) { int inRow = Mathf.Min(per, M.LineCount - i / per * per); float x = W / 2 - inRow * cw / 2 + i % per * cw + 5, y = top + 42 + i / per * 68; for (int r = 0; r < M.ReelCount; r++) for (int k = 0; k < M.RowCount; k++) g.Rect(x + r * q, y + k * q, q - 2, q - 2, M.Paylines[i][r] == k ? LineColor(i) : new Color(1, 1, 1, .14f)); g.Text((i + 1).ToString(), x + M.ReelCount * q / 2f - 1, y + M.RowCount * q, 17, Pal.Dim, .5f, Face.Bold); }
        }
        public static Color LineColor(int i) => Color.HSVToRGB(i * .137f % 1, .7f, 1);

        // ---- the big wheel: 24 equal pieces, clockwise from the top, with the prizes for the present bet

        private decimal _wheelBet = -1;
        public void PaintWheel(decimal bet)
        {
            if (!Fortune || bet == _wheelBet && Wheel.Texture != null) return; _wheelBet = bet; Color Ink = Pal.Hex("#14061F"), White = Color.white, Gold = Pal.Hex("#E0A02E"); Color[] turn = { Pal.Hex("#E3262E"), Pal.Hex("#FFD21E"), Pal.Hex("#1F6FE0"), Pal.Hex("#26A94A"), Pal.Hex("#FF7A14"), Pal.Hex("#8A2BC2"), Pal.Hex("#F0489A"), Pal.Hex("#18B4C4") }; const float c = 512;
            Wheel.Draw(Ink, g =>
            {
                g.Circle(c, c, 510, Gold); for (int i = 0; i < 24; i++)
                {
                    var p = FortuneRules.Wheel[i]; float from = i * 15, mid = from + 7.5f, m = mid * Mathf.Deg2Rad, a = from * Mathf.Deg2Rad; bool top = p.Kind == FortuneRules.Kind.Jackpot, again = p.Kind == FortuneRules.Kind.Again, rich = p.Times >= 50; int hue = i * 3 % 8; Color back = top ? Ink : again ? White : rich ? Pal.Hex("#E8ECF4") : turn[hue], ink = top ? Gold : again ? Pal.Hex("#C01428") : rich || hue == 1 ? Ink : White;
                    g.Wedge(c, c, 488, from, 15, back); g.Line(c + Mathf.Sin(a) * 150, c - Mathf.Cos(a) * 150, c + Mathf.Sin(a) * 488, c - Mathf.Cos(a) * 488, 6, White); string s = top ? "JACKPOT" : again ? "SPIN AGAIN ×2" : Session.Money(p.Times * bet);
                    float size = top ? 66 : again ? 43 : rich ? 94 : 84; if (ink == White) g.Center(s, c + Mathf.Sin(m) * 332 + 3, c - Mathf.Cos(m) * 332 + 4, size, new Color(0, 0, 0, .55f), Face.Bold, 272, mid - 90); g.Center(s, c + Mathf.Sin(m) * 332, c - Mathf.Cos(m) * 332, size, ink, Face.Bold, 272, mid - 90);
                }
                g.Circle(c, c, 176, Gold); g.Circle(c, c, 164, Pal.Hex("#5A1596")); for (int i = 0; i < 16; i += 2) g.Wedge(c, c, 160, i * 22.5f, 22.5f, Pal.Hex("#8A2BC2")); for (int i = 0; i < 24; i++) { float a = i * 15 * Mathf.Deg2Rad; g.Circle(c + Mathf.Sin(a) * 170, c - Mathf.Cos(a) * 170, 6, White); }
                g.Circle(c, c, 84, Gold);
            });
        }
    }
}
