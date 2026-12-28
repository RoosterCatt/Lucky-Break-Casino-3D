using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Lbc
{
    /// <summary>The plan file of an upper floor (assets/floor2.json): written like world.json around 0, moved to its place when it is read.</summary>
    [Serializable] public class UpperFloor
    {
        public int floor, price; public decimal MaxBet => maxBet; public int maxBet; public string name, music, chairs = "#16284A"; /* how many people are up here; what green and blue cloth turn into (hue) */ public int people = 60; public float[] cloth = { .635f, .74f }; public Point spawn, lift, bar, piano; public Zone[] zones; public Solid[] solids; public Place[] seats, stands; public Plot[] plots; public RoomLight[] lights;
        [NonSerialized] public bool[] Walls; [NonSerialized] public bool Seen; [NonSerialized] public GameObject Model; [NonSerialized] public Transform Lamps; [NonSerialized] public readonly List<Station> Tables = new List<Station>();
    }

    /// <summary>Several floors in one world: floor n stands 150 m further west than the one before, beyond everything the camera sees.</summary>
    public static partial class World
    {
        public const float Apart = 150; private const int MaxFloors = 6; private static readonly bool[] _used = { true, false, false, false, false, false };
        /// <summary>0 for the hall, 1 for the first floor above it.</summary>
        public static int FloorOf(float x) => x > -Apart / 2 ? 0 : Mathf.Min(MaxFloors - 1, (int)(-x / Apart + .5f));

        public static UpperFloor ReadFloor(string text)
        {
            var f = JsonUtility.FromJson<UpperFloor>(text); float dx = -(f.floor - 1) * Apart; foreach (var p in new[] { f.spawn, f.lift, f.bar, f.piano }.Where(p => p != null)) { p.x += dx; if (p.clerk != null && p.clerk.Length > 0) p.clerk[0] += dx; }
            foreach (var z in f.zones) { z.rect[0] += dx; z.rect[2] += dx; z.Area = Turn(z.rect); } foreach (var s in f.solids) { s.rect[0] += dx; s.rect[2] += dx; s.Area = Turn(s.rect); } foreach (var l in f.lights) l.pos[0] += dx;
            foreach (var p in f.seats.Concat(f.stands)) { p.x += dx; p.Pos = new Vector3(p.x, 0, -p.z); p.Rot = Quaternion.Euler(0, -p.yaw, 0); } foreach (var p in f.plots) { p.x += dx; p.Pos = new Vector3(p.x, 0, -p.z); p.Rot = Quaternion.Euler(0, -p.yaw, 0); } return f;
        }
        /// <summary>Works out where a body cannot stand. Touches nothing of the engine, so it may run beside the game.</summary>
        public static void WorkOut(UpperFloor f) => f.Walls = Walls(.27f, f.floor - 1, f.zones, f.solids);

        public static void Add(UpperFloor f)
        {
            Zones = Zones.Concat(f.zones).ToArray(); Solids = Solids.Concat(f.solids).ToArray(); Seats = Seats.Concat(f.seats).ToArray(); Stands = Stands.Concat(f.stands).ToArray(); Plots = Plots.Concat(f.plots).ToArray();
            _used[f.floor - 1] = true; Paste(_walls, f.Walls, f.floor - 1); _wallsOf = Solids;
        }
        public static void Remove(UpperFloor f)
        {
            Zones = Zones.Except(f.zones).ToArray(); Solids = Solids.Except(f.solids).ToArray(); Seats = Seats.Except(f.seats).ToArray(); Stands = Stands.Except(f.stands).ToArray(); Plots = Plots.Except(f.plots).ToArray();
            _used[f.floor - 1] = false; Paste(_walls, null, f.floor - 1); _wallsOf = Solids;
        }
        /// <summary>Puts the squares of one floor into the grid of all; null = nobody can stand there.</summary>
        private static void Paste(bool[] all, bool[] one, int floor) { for (int j = 0; j < NZ; j++) for (int i = 0; i < NF; i++) all[j * NX + floor * NF + i] = one == null || one[j * NF + i]; }
    }
}
