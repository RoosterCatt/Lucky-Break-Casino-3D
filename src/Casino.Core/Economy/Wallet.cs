using System.Text.Json.Serialization;

namespace Casino.Core.Economy;

/// <summary>
/// The player's money for a single profile: cash balance, outstanding casino debt,
/// and lifetime win/loss tracking. All money mutations go through here so the debt
/// and interest rules live in exactly one place.
/// </summary>
public sealed class Wallet
{
    public decimal Balance { get; private set; }
    public decimal Debt { get; private set; }
    public decimal LifetimeWon { get; private set; }
    public decimal LifetimeLost { get; private set; }
    public int RoundsPlayed { get; private set; }

    /// <summary>The bankroll this wallet was seeded with and returns to on <see cref="Reset"/>.
    /// Persisted so a High Roller ($1,000) restarts to $1,000, not the global $100. Older save
    /// files that predate this field deserialize to the default <see cref="CasinoRules.StartingBalance"/>.</summary>
    public decimal StartingBalance { get; private set; }

    /// <summary>New wallet at the standard starting balance, debt-free.</summary>
    public Wallet() : this(CasinoRules.StartingBalance) { }

    /// <summary>New wallet at a chosen starting balance (e.g. the High Roller's $1,000), debt-free.
    /// That amount is remembered as the wallet's restart floor.</summary>
    public Wallet(decimal startingBalance)
    {
        StartingBalance = startingBalance;
        Balance = startingBalance;
    }

    [JsonConstructor]
    public Wallet(decimal balance, decimal debt, decimal lifetimeWon, decimal lifetimeLost, int roundsPlayed,
        decimal startingBalance = CasinoRules.StartingBalance)
    {
        Balance = balance;
        Debt = debt;
        LifetimeWon = lifetimeWon;
        LifetimeLost = lifetimeLost;
        RoundsPlayed = roundsPlayed;
        StartingBalance = startingBalance;
    }

    /// <summary>
    /// True when the player can't cover even the smallest possible bet, so a loan is the only
    /// way to keep playing. This includes exactly $0 and any stranded sub-minimum balance (e.g.
    /// a legacy $0.74 save) — otherwise such a player would be dead-ended: unable to bet AND
    /// unable to borrow. (Relaxed 2026-09-10 from the old "exactly $0" rule.)
    /// </summary>
    [JsonIgnore]
    public bool CanBorrow => Balance < CasinoRules.SmallestChip;

    /// <summary>Can the player currently cover this stake from cash on hand?</summary>
    public bool CanAfford(decimal amount) => amount > 0m && amount <= Balance;

    /// <summary>
    /// Take a casino loan. Allowed only when the player can't cover the smallest bet (see
    /// <see cref="CanBorrow"/>). Adds the loan to both cash and debt (re-borrowing stacks it).
    /// </summary>
    public void Borrow()
    {
        if (!CanBorrow)
            throw new InvalidOperationException("You can only borrow from the casino when you can't cover the minimum bet.");
        Balance += CasinoRules.LoanAmount;
        Debt += CasinoRules.LoanAmount;
    }

    /// <summary>
    /// Apply the result of one completed betting round. The caller supplies the total
    /// staked and the total returned by settlement. Winnings are NOT applied to the debt
    /// here — while the player owes the casino, everything returned stays in the balance,
    /// which acts as a "debt pot" they keep betting with inside the same game (see
    /// <see cref="SettleDebtOnLeave"/>). Interest still accrues here, on the FULL outstanding
    /// debt, so every completed round ticks the debt exactly once while it goes unpaid.
    /// (Debt-free play is unchanged: with no debt there is nothing for winnings to divert.)
    /// </summary>
    public void ApplyRound(decimal totalStaked, decimal totalReturned)
    {
        if (totalStaked < 0m) throw new ArgumentOutOfRangeException(nameof(totalStaked));
        if (totalReturned < 0m) throw new ArgumentOutOfRangeException(nameof(totalReturned));
        if (totalStaked > Balance)
            throw new InvalidOperationException("Total stake exceeds available balance.");

        Balance -= totalStaked;
        decimal net = totalReturned - totalStaked;

        if (net > 0m) LifetimeWon += net;
        else if (net < 0m) LifetimeLost += -net;

        Balance += totalReturned;   // stake back + any winnings, all into the pot — debt untouched

        RoundsPlayed++;
        AccrueInterest();
    }

    /// <summary>
    /// Settle the "debt pot" when the player leaves a game. While in debt, winnings aren't
    /// applied to the debt round-by-round (<see cref="ApplyRound"/>) — they stay in the balance
    /// so the player can keep betting them at the same table. Leaving the game crystallises that
    /// pot against the debt: the balance pays the debt down as far as it can, and any surplus is
    /// kept as real cash (the player is "in the green"). Returns the amount paid toward debt.
    /// No-op when debt-free or broke. Idempotent — a second call with no debt left does nothing.
    /// </summary>
    public decimal SettleDebtOnLeave()
    {
        if (Debt <= 0m || Balance <= 0m) return 0m;
        decimal paid = Math.Min(Debt, Balance);
        Debt -= paid;
        Balance -= paid;
        return paid;
    }

    /// <summary>How much the balance (the debt pot) would pay toward the debt if the player left
    /// the game right now — i.e. exactly what <see cref="SettleDebtOnLeave"/> would apply. Zero
    /// when debt-free. Used by the UI to preview the settlement.</summary>
    [JsonIgnore]
    public decimal DebtPaidIfLeavingNow => Debt <= 0m ? 0m : Math.Min(Debt, Balance);

    /// <summary>
    /// Add one round's interest to any outstanding debt. The rate scales with the current
    /// debt (see <see cref="CasinoRules.InterestRateFor"/>), so a larger balance is charged
    /// more and paying it down lowers the rate on the next round.
    /// </summary>
    public void AccrueInterest()
    {
        if (Debt <= 0m) return;
        decimal rate = CasinoRules.InterestRateFor(Debt);
        Debt += Math.Round(Debt * rate, 2, MidpointRounding.AwayFromZero);
    }

    /// <summary>Reset this wallet to a fresh start (its <see cref="StartingBalance"/>, no debt,
    /// cleared stats). A High Roller returns to $1,000; everyone else to $100.</summary>
    public void Reset()
    {
        Balance = StartingBalance;
        Debt = 0m;
        LifetimeWon = 0m;
        LifetimeLost = 0m;
        RoundsPlayed = 0;
    }
}
