using UnityEngine;

namespace Lbc
{
    /// <summary>Who may go up. The real rules come from Casino.Mob later; the lift asks only this.</summary>
    public interface IFloorRules
    {
        /// <summary>The floor has been earned: that never goes away again.</summary>
        bool Open(int floor);
        /// <summary>Empty when the lift takes this guest there now, otherwise what the doorman says.</summary>
        string Why(int floor);
        /// <summary>Highest own money so far (without what is borrowed).</summary>
        decimal Best { get; }
    }

    /// <summary>Stand-in: highest own money ever reached opens a floor; the eye on the guest must be below "Watched". Without the mob money alone counts.</summary>
    public sealed class PlainFloorRules : IFloorRules
    {
        public static readonly int[] Price = { 0, 0, 10000, 50000, 100000, 500000, 1000000 }; public static readonly string[] Names = { "", "Main Hall", "The Velvet Lounge", "The Gallery", "The Club", "The Counting Floor", "The Penthouse" };
        private decimal _best; private readonly System.Func<bool> _watched; public decimal Best { get { decimal own = Session.Balance - Session.Debt; if (own > _best) _best = own; return _best; } }
        public PlainFloorRules(decimal best, System.Func<bool> watched) { _best = best; _watched = watched; }
        public bool Open(int floor) => floor <= 1 || Best >= Price[floor];
        public string Why(int floor) => floor == 1 ? "" : !Open(floor) ? "Opens at " + Session.Money(Price[floor]) : _watched() ? "Not while they are watching you" : "";
    }
}
