using System;
using Casino.Mob;
using MobPlace = Casino.Mob.Place;

namespace Lbc
{
    /// <summary>Who may ride: with the mob Casino.Mob.GuestGame decides, in a quiet house money alone (a FloorBook of our own). The best amount of money ever is kept in both, so that switching the mob on or off closes no floor.</summary>
    public sealed partial class HouseRules : IFloorRules
    {
        /// <summary>Floors above this one are not built yet. (Only the story robot changes it.)</summary>
        public static int Built = 3;
        public const string Closed = "Closed for building";
        private readonly FloorBook _book = FloorBook.New(); private readonly string[] _why = new string[7]; private readonly float[] _asked = new float[7]; private static HouseRules _now;
        private static int Me => Mayhem.Local;
        public HouseRules(decimal best) { _book.Take(best); _now = this; for (int i = 0; i < _asked.Length; i++) _asked[i] = -9; Report(); }
        /// <summary>What belongs to the player: wallet and boot of the car without everything borrowed and without presents of friends.</summary>
        public static decimal OwnMoney { get { decimal has = Session.Balance + TeamPot.Mine + (GuestMob.On ? GuestMob.My.Boot : 0); return Math.Max(0, has - Session.Debt - Gifts.NotMine(has)); } }
        /// <summary>Tells the books what the player owns.</summary>
        internal void Report() { decimal own = OwnMoney; if (own > _book.Highest) for (int i = 0; i < _asked.Length; i++) _asked[i] = -9; _book.Own(Me, own); if (Friends.Remote) Floors.TellOwn(own); else if (GuestMob.On) GuestMob.Owns(own, _book.Highest); }
        /// <summary>The shared pot opens floors as long as it is there. Nobody's own record grows by it.</summary>
        internal static void PotIs(decimal worth) { if (_now != null) _now._book.Pot = worth; GuestMob.PotIs(worth); }
        internal static decimal Highest => _now?._book.Highest ?? 0; internal static void Changed() => _now?.Report();
        public decimal Best { get { Report(); return _book.Highest; } }
        public bool Open(int floor) { if (floor <= 1) return true; if (Friends.On) { Report(); return (Friends.Remote ? Floors.FarOpen : OpenNow) >= floor; } decimal own = OwnMoney; if (own > _book.Highest) Report(); return _book.Open >= floor; }
        public string Why(int floor)
        {
            if (floor > Built) return Closed; float t = UnityEngine.Time.unscaledTime; if (!GuestMob.Fast && t - _asked[floor] < .25f && t >= _asked[floor]) return _why[floor]; _asked[floor] = t; if (OwnMoney > _book.Highest) Report(); return _why[floor] = Ask(floor);
        }
        private string Ask(int floor)
        {
            if (floor == Floors.Now) return "";
            if (Guards.Busy) return "A guard wants a word first"; if (Encounters.Holds) return "Somebody is talking to you"; if (!Open(floor)) return "Opens at " + Session.Money(FloorBook.All[floor - 1].Price);
            if (Friends.Remote && !GuestMob.On) return ""; var r = GuestMob.On ? GuestMob.CanRide(floor) : _book.CanRide(Me, floor); return r.Ok ? "" : GuestMob.On && GuestMob.My.Talk != null ? "Somebody is talking to you" : floor > Floors.Now && Floors.Watched() ? "Open, but not while your bar says " + GuestMob.StageWord : r.Message.Length > 0 ? r.Message : "Not now";
        }
        /// <summary>A loaded game may begin upstairs: the floor is earned, and nobody waits outside or has shut the door.</summary>
        internal static bool MayStand => !Guards.Barred && !Friends.On && (!GuestMob.On || GuestMob.Where == MobPlace.Floor && !GuestMob.Hunted);
        /// <summary>The player stands on this floor now, by lift, by a saved game or because somebody brought him: every book hears of it.</summary>
        internal static void Arrived(int floor)
        {
            if (_now == null) return; int was = _now._book.FloorOf(Me).Number; if (was != floor && !_now._book.Ride(Me, floor).Ok) _now._book.Down(Me); for (int i = 0; i < 7; i++) _now._asked[i] = -9; if (GuestMob.On) GuestMob.Arrived(floor); Guards.OnFloor(floor);
        }
    }

    public static partial class GuestMob
    {
        /// <summary>The word beside the bar.</summary>
        internal static string StageWord => On ? GuestGame.StageName(Mob.StageOf(Me)) : "Nobody";
    }

    public static partial class Guards
    {
        /// <summary>A guard is on his way or talks: the lift is no way out of it.</summary>
        internal static bool Busy => _visit != null; internal static void OnFloor(int floor) { if (On) _book.OnFloor(Me, FloorBook.All[floor - 1]); }
        /// <summary>The nearest free guard, for somebody who has to be taken along.</summary>
        internal static Crowd.Member Free(UnityEngine.Vector3 at) => Guard(at); internal static void SetFree(Crowd.Member g) { if (Here(g)) { g.P.Speed = 1.15f; Crowd.Release(g, false); } }
        internal static bool Walk(Crowd.Member g, UnityEngine.Vector3 to) => Send(g, to, null); internal static void Look(Person p, UnityEngine.Vector3 at) => Turn(p, at);
    }
}
