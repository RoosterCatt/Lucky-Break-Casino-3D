namespace Casino.Manager;

/// <summary>Three small doors for the family (docs\mob-api.md): mood of one table, a chair that is taken by a person of another library, and a limit for one night.</summary>
public sealed partial class ManagerGame
{
    /// <summary>Everybody who sits at this game feels better or worse, in points of 100.</summary>
    public void ChangeMood(string plotId, MoodReason why, double by)
    {
        foreach (var g in _s.Guests) if (g.TargetPlotId == plotId && g.State == GuestState.Playing) Feel(g, why, by);
    }

    /// <summary>Keeps a free chair for somebody who is not a guest of this library. The same holder keeps the same chair. Returns the seat, or -1 when all are taken.
    /// The seat holds -holder (holder above 0), so it is in the save and no guest takes it.</summary>
    public int HoldSeat(string plotId, int holder)
    {
        if (holder <= 0 || Plot(plotId) is not { Owned: true } p) return -1;
        int seat = Array.IndexOf(p.Seats, -holder);
        if (seat < 0 && (seat = FreeSeat(p)) >= 0) p.Seats[seat] = -holder;
        return seat;
    }

    /// <summary>Gives the chair back.</summary>
    public void FreeSeat(int holder)
    {
        foreach (var p in _s.Plots) for (int i = 0; i < p.Seats.Length; i++) if (holder > 0 && p.Seats[i] == -holder) p.Seats[i] = 0;
    }

    /// <summary>Lowers the highest bet to a part of the usual one, never below the lowest bet. The old limit comes back by itself when the doors close, also after loading, or at once with factor 1.</summary>
    public CommandResult LimitForTonight(string plotId, double factor)
    {
        if (Plot(plotId) is not { } p) return NoPlot;
        if (!p.Owned) return NoGame;
        decimal usual = p.PrivateLimit ? p.UsualMaxBet : p.MaxBet;
        if (factor >= 1) { (p.MaxBet, p.PrivateLimit) = (usual, false); return Yes($"Bets up to {Money(usual)} again."); }
        if (_s.Phase != GamePhase.Open) return No("Only while the house is open.");
        (p.UsualMaxBet, p.PrivateLimit, p.MaxBet) = (usual, true, Math.Max(p.MinBet, Math.Floor(usual * (decimal)Math.Max(0, factor))));
        return Yes($"Bets up to {Money(p.MaxBet)} tonight.");
    }
}
