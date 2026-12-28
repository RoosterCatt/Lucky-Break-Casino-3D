using System.Collections.Generic;
using UnityEngine;

namespace Lbc
{
    public static partial class GuestMob
    {
        /// <summary>The thing in the wall that belongs to a place of the mob: middle on the floor, the way it looks, and its sign ("" = something the room already has).</summary>
        private static readonly Dictionary<string, (float x, float z, float yaw, string sign)> _doors = new Dictionary<string, (float, float, float, string)>
        {
            ["washroom"] = (8.1f, 14, 180, "Washroom"), ["kitchen"] = (17.9f, 14, 180, "Kitchen"), ["laundry"] = (24, -18.2f, 270, "Laundry"), // it stood in front of the lift and covered its words
        };
        /// <summary>The player stands at such a door: the name of the room does not cover its sign.</summary>
        internal static bool AtDoor => On && _atDoor; private static bool _atDoor;
        /// <summary>The player looks at the door of this place (or at the place itself, where there is no door).</summary>
        private static bool LooksAt(string id)
        {
            var to = (_doors.TryGetValue(id, out var d) ? new Vector3(d.x, 0, d.z) : Spots[id]) - _mode.Place; to.y = 0; return to.sqrMagnitude < .25f || Mathf.Abs(Mathf.DeltaAngle(_mode.Yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg)) < 40;
        }
        private static Material Paint(string colour, float rough, float metal = 0) { var m = new Material(Kit.Shader); m.SetColor("_BaseColor", Pal.Hex(colour)); m.SetFloat("_Roughness", rough); m.SetFloat("_Metallic", metal); return m; }
        /// <summary>Doors the hall was not built with: a frame, a leaf with two panels, a brass plate and a sign.</summary>
        private static void Doors()
        {
            Material wood = Paint("#4A2716", .45f), dark = Paint("#2A150C", .5f), brass = Paint("#C79A45", .28f, 1);
            foreach (var d in _doors.Values)
            {
                if (d.sign == "") continue; var t = new GameObject("door " + d.sign).transform; t.SetParent(_things.transform, false); t.localPosition = new Vector3(d.x, 0, d.z); t.localRotation = Quaternion.Euler(0, d.yaw, 0);
                void Box(Material m, float x, float y, float z, float w, float h, float deep) => Bit(PrimitiveType.Cube, t, new Vector3(x, y, z), new Vector3(w, h, deep), m);
                Box(dark, -.54f, 1.09f, .08f, .12f, 2.18f, .18f); Box(dark, .54f, 1.09f, .08f, .12f, 2.18f, .18f); Box(dark, 0, 2.21f, .08f, 1.24f, .14f, .2f); // frame
                Box(wood, 0, 1.06f, .06f, .98f, 2.12f, .12f); foreach (float y in new[] { .55f, 1.52f }) { Box(dark, 0, y, .122f, .7f, .78f, .006f); Box(wood, 0, y, .127f, .62f, .7f, .012f); }
                Box(brass, .4f, 1.05f, .125f, .06f, .26f, .014f); Bit(PrimitiveType.Sphere, t, new Vector3(.4f, 1.05f, .165f), Vector3.one * .055f, brass); Box(brass, 0, .1f, .124f, .9f, .16f, .008f);
                Box(dark, 0, 2.42f, .06f, .92f, .22f, .06f); var s = Kit.Sign(t, d.sign, new Vector3(0, 2.42f, .095f), .13f, Pal.Gold, Face.Serif, 1.3f); s.transform.localRotation = Quaternion.Euler(0, 180, 0);
            }
        }
    }
}
