using System;
using System.Collections.Generic;
using System.Linq;
using Casino.Core.Slots;
using Casino.Manager;
using UnityEngine;

namespace Lbc
{
    /// <summary>Build mode from above: a bar with everything the shop has; choose, click on the floor, done. No crates. Prices and reasons come from the rules.</summary>
    public sealed partial class OwnerMode
    {
        private sealed class ShopItem { public string Key, Name; public decimal Price; public GameKind Kind; public int Variant; public GoodInfo Good; }
        private static readonly string[] Shelves = { "Tables", "Slots", "Seats", "Plants", "Decor", "Useful", "Rooms" }; private static List<ShopItem>[] _shop; private bool _build; private int _shelf; private float _shopAt; private string _shopPick;

        /// <summary>Starts build mode; from the floor the view goes up first.</summary>
        public void PlaceBuild() { if (!_g.SecondVersion) return; /* an old house keeps its fixed places */ if (_walk) ToggleWalk(); HoldEnd(); CardClose(); _tab = Tab.None; _build = true; _shopPick = null; }
        private static List<ShopItem>[] Stock()
        {
            if (_shop != null) return _shop; _shop = Shelves.Select(_ => new List<ShopItem>()).ToArray(); foreach (var g in Catalog.Games.OrderBy(g => Levels.Of(g.Kind))) if (g.Kind != GameKind.Slot) _shop[0].Add(new ShopItem { Key = KindName(g.Kind), Name = g.Name, Price = g.Price, Kind = g.Kind }); else for (int i = 0; i < SlotCatalog.All.Count; i++) _shop[1].Add(new ShopItem { Key = "slot" + i, Name = SlotCatalog.All[i].Name, Price = g.Price, Kind = g.Kind, Variant = i });
            foreach (var g in Goods.All) if (!g.IsSurface) _shop[Shelf(g.Kind)].Add(new ShopItem { Key = g.Id, Name = g.Name, Price = g.Price, Good = g }); return _shop;
        }
        private static int Shelf(GoodKind k) => k switch { GoodKind.Furniture or GoodKind.Bench => 2, GoodKind.Plant => 3, GoodKind.Bin or GoodKind.Sign or GoodKind.Screen => 5, _ => 4 };
        private CommandResult MayBuy(ShopItem i) => i.Good != null ? _g.CanOrderGood(i.Good.Id) : _g.CanBuyGame(i.Kind);

        private void BuildBar(Ui ui)
        {
            float w = Mathf.Min(1360, ui.W - 330), x = Mathf.Max(170, ui.W / 2 - w / 2), h = 146, y = ui.H - h - 12; ui.Panel(x, y, w, h); float tw = (w - 24 - 96) / Shelves.Length; for (int i = 0; i < Shelves.Length; i++) if (ui.Button(x + 12 + i * tw, y + 10, tw - 6, 38, Shelves[i], true, Act.None, _shelf == i)) { _shelf = i; _shopAt = 0; HoldEnd(); _shopPick = null; _paint = i == Shelves.Length - 1 ? World.ZoneAt(_focus)?.id ?? "pit" : null; } if (ui.Button(x + w - 100, y + 10, 88, 38, "Done")) { HoldEnd(); _build = false; _paint = null; return; }
            if (_shelf == Shelves.Length - 1) { float zw = (w - 24) / World.Zones.Length; for (int i = 0; i < World.Zones.Length; i++) { var z = World.Zones[i]; if (ui.Button(x + 12 + i * zw, y + 58, zw - 6, 74, "Style " + _g.RoomOf(z.id).Style, true, Act.None, _paint == z.id, Short(z.name))) { _paint = z.id; _focus = new Vector3(z.Area.center.x, 0, z.Area.center.y); } } return; }
            var items = Stock()[_shelf]; float iw = 176; int fit = Mathf.Max(1, (int)((w - 120) / iw)); int first = Mathf.Clamp((int)_shopAt, 0, Mathf.Max(0, items.Count - fit)); if (ui.Button(x + 12, y + 58, 44, 74, "<", first > 0)) _shopAt = Mathf.Max(0, first - fit); if (ui.Button(x + w - 56, y + 58, 44, 74, ">", first + fit < items.Count)) _shopAt = first + fit; float gap = (w - 120) / fit;
            for (int k = 0; k < fit && first + k < items.Count; k++)
            {
                var it = items[first + k]; var may = MayBuy(it); float bx = x + 62 + k * gap; if (ui.Button(bx, y + 58, gap - 6, 74, it.Name.Length > 17 ? it.Name.Substring(0, 16) + "." : it.Name, may.Ok, Act.None, _shopPick == it.Key, may.Ok ? Session.Money(it.Price) : may.Message.Length < 24 ? may.Message : Session.Money(it.Price))) { _shopPick = it.Key; _pick = null; _pickGuest = 0; if (it.Good != null) FromShop(it.Good); else FromShop(it.Kind, it.Variant); }
                if (ui.Hover(bx, y + 58, gap - 6, 74)) { string t = !may.Ok ? may.Message : it.Good != null ? it.Good.Text : Catalog.Game(it.Kind).Blurb; float tw2 = Mathf.Min(w, Ui.Width(t, 20) + 30); ui.Round(x + w / 2 - tw2 / 2, y - 44, tw2, 36, 10, Pal.Glass); ui.Center(t, x + w / 2, y - 26, 20, may.Ok ? Pal.Cream : Pal.Lose, Face.Text, tw2 - 20); }
            }
        }
        private static string Short(string name) => name.Length <= 13 ? name : name.Split(' ').Last();
    }
}
