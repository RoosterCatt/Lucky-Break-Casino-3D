using System;
using Casino.Manager;
using UnityEngine;

namespace Lbc
{
    /// <summary>Where the hall (Place*.cs) and the phone (Phone*.cs) meet.</summary>
    public sealed partial class OwnerMode
    {
        partial void PlacingReady(ref bool yes) => yes = true;
        partial void PlaceGlue() => PhoneUp = () => _phone || _desktop || _offer;
        /// <summary>The Shop from above: build at once, without a crate.</summary>
        partial void BuildFromShop(string what, int variant, ref bool taken)
        {
            if (!_g.SecondVersion) return; int at = what.IndexOf(':'); string id = what.Substring(at + 1); if (what.StartsWith("game:") && Enum.TryParse<GameKind>(id, true, out var k)) { PlaceBuild(); _shelf = k == GameKind.Slot ? 1 : 0; FromShop(k, variant); _shopPick = k == GameKind.Slot ? "slot" + variant : KindName(k); taken = true; }
            else if (Goods.Find(id) is GoodInfo g && !g.IsSurface) { PlaceBuild(); _shelf = Shelf(g.Kind); FromShop(g); _shopPick = g.Id; taken = true; }
        }
        partial void PlaceTaken(ref bool taken) { if (_cardOpen) return; var to = DeskAt - _pos; to.y = 0; bool front = _pos.z > CounterIn - .9f && _pos.z < 20, back = _pos.z > 20.6f && _pos.z < CounterOut + .9f; taken = to.magnitude < 1.7f || Mathf.Abs(_pos.x) < 6.9f && Mathf.Abs(_pos.x) > 4.6f && (front || back); }
    }
}
