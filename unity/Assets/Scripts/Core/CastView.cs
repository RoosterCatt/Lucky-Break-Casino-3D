using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Lbc
{
    /// <summary>Test pictures of people close up: "cast:first-count:pose:turn[:height:distance]", pose = Stand, Walk, Sit, Deal, Reach (sitting, hand far out), turn 180 = facing the camera.</summary>
    public static class CastView
    {
        private static readonly List<Person> _here = new List<Person>();
        public static readonly string[] Everybody = Person.Guests.Concat(new[] { "person_dealer", "person_dealer2", "person_bartender", "person_cashier", "person_guard", "person_pitboss", "person_waitress" }).ToArray();
        public static void Clear() { foreach (var p in _here) p.Remove(); _here.Clear(); }
        public static float[] Show(string[] v)
        {
            Clear(); var part = v[1].Split('-').Select(int.Parse).ToArray(); int n = Mathf.Min(part[1], Everybody.Length - part[0]); float turn = float.Parse(v[3]), high = v.Length > 4 ? float.Parse(v[4], System.Globalization.CultureInfo.InvariantCulture) : 1.15f, far = v.Length > 5 ? float.Parse(v[5], System.Globalization.CultureInfo.InvariantCulture) : 2.6f; var mid = new Vector3(0, 0, -15);
            for (int i = 0; i < n; i++)
            {
                var p = Person.Make(Everybody[part[0] + i], null, mid + Vector3.right * ((i - (n - 1) / 2f) * .82f), turn, 11 + part[0] + i); p.Pose = v[2] == "Reach" ? Pose.Sit : (Pose)Enum.Parse(typeof(Pose), v[2]); _here.Add(p);
            }
            return new[] { mid.x, high, mid.z - far, 0, 6 };
        }
        public static void Frame(string pose, float dt) { foreach (var p in _here) { if (pose == "Reach" && p.GestureNow < 0) p.Gesture(3); p.Tick(dt); } }
    }
}
