namespace Casino.Core.Bingo;

/// <summary>
/// One paying row of the speed-bingo schedule: score the first BINGO on or before <see cref="MaxBall"/>
/// balls drawn and the ticket returns <see cref="PayForOne"/> "for 1".
/// </summary>
public readonly record struct BingoPayRow(int MaxBall, int PayForOne);

/// <summary>
/// The outcome of one played card: how many balls were drawn when the first line completed
/// (<see cref="BallsToFirstBingo"/>, 1-based; the free centre counts as already daubed), and the cell
/// indices of the winning line (row-major 0..24). A card ALWAYS completes some line within a full 75-ball
/// draw, so the pay schedule — not the completion — decides win or loss (a completion past the schedule's
/// last <see cref="BingoPayRow.MaxBall"/> pays nothing).
/// </summary>
public readonly record struct BingoResult(int BallsToFirstBingo, IReadOnlyList<int> WinningLine);

/// <summary>
/// A 75-ball American bingo card and the pure logic that scores it. This is a solo, house-banked
/// adaptation of hall bingo: the player buys ONE 5×5 card, the house draws balls one at a time, and the
/// payout scales with how FEW balls it took to score the first BINGO (any of the 12 lines — 5 rows, 5
/// columns, 2 diagonals; the free centre counts). Faster bingo pays more; a first bingo past the pay
/// schedule's last ball loses. This is the real "speed / must-hit-by" bingo mechanic, tunable to a fixed
/// house edge (see <c>BingoTests</c>, which measures the return by Monte-Carlo convergence and guards that a
/// wrong pay table breaks the band).
///
/// A card is a 5×5 grid stored row-major (index = row*5 + col). Column c (0..4) draws its five numbers from
/// the standard range [15c+1 .. 15c+15] — B 1–15, I 16–30, N 31–45, G 46–60, O 61–75 — and the centre cell
/// (index 12) is the FREE space, stored as 0. Draws are an unbiased partial Fisher–Yates over 1..75 via the
/// injected <see cref="IRng"/>, so every draw order is equally likely.
/// </summary>
public static class Bingo
{
    /// <summary>Balls on the board: 1..75.</summary>
    public const int BallCount = 75;

    /// <summary>Cells on a card (5×5) and the row-major index of the FREE centre.</summary>
    public const int CardCells = 25;
    public const int Columns = 5;
    public const int FreeIndex = 12;

    /// <summary>How many numbers each column ranges over (B 1–15, I 16–30, …).</summary>
    public const int PerColumn = 15;

    /// <summary>The 12 winning lines as row-major cell-index sets: 5 rows, 5 columns, 2 diagonals.</summary>
    public static readonly IReadOnlyList<int[]> Lines = BuildLines();

    private static int[][] BuildLines()
    {
        var lines = new List<int[]>();
        for (int r = 0; r < Columns; r++)                       // rows
            lines.Add(new[] { r * 5 + 0, r * 5 + 1, r * 5 + 2, r * 5 + 3, r * 5 + 4 });
        for (int c = 0; c < Columns; c++)                       // columns
            lines.Add(new[] { 0 * 5 + c, 1 * 5 + c, 2 * 5 + c, 3 * 5 + c, 4 * 5 + c });
        lines.Add(new[] { 0, 6, 12, 18, 24 });                  // top-left → bottom-right diagonal
        lines.Add(new[] { 4, 8, 12, 16, 20 });                  // top-right → bottom-left diagonal
        return lines.ToArray();
    }

    /// <summary>
    /// The speed-bingo pay schedule, ascending by ball cutoff: score the first bingo on or before a row's
    /// <see cref="BingoPayRow.MaxBall"/> and the ticket pays that row's "for 1". A first bingo past the last
    /// row's cutoff pays nothing. Tuned so the overall return lands in a real-casino band (see
    /// <c>BingoTests</c>). "For 1" means the payout already includes the stake — a losing ticket returns
    /// nothing since the stake bought the card.
    /// </summary>
    public static readonly IReadOnlyList<BingoPayRow> PaySchedule = new[]
    {
        new BingoPayRow(12, 100), // a lightning bingo — the rare showpiece
        new BingoPayRow(17,  15),
        new BingoPayRow(24,   4),
        new BingoPayRow(31,   2),
        new BingoPayRow(37,   1), // scraped in on the wire — stake back
    };

    /// <summary>The last ball on which a bingo still pays — beyond this the ticket loses.</summary>
    public static int LastPayingBall => PaySchedule[^1].MaxBall;

    /// <summary>The "for 1" payout for a first bingo scored on <paramref name="ballsToFirstBingo"/> balls
    /// (0 when it fell past the schedule, i.e. a loss).</summary>
    public static int PayFor(int ballsToFirstBingo)
    {
        foreach (var row in PaySchedule)
            if (ballsToFirstBingo <= row.MaxBall) return row.PayForOne;
        return 0;
    }

    /// <summary>
    /// Deal a random valid card. Each column draws five distinct numbers from its range (four for the
    /// centre column, whose middle cell is the FREE space stored as 0), placed row-major.
    /// </summary>
    public static int[] DealCard(IRng rng)
    {
        ArgumentNullException.ThrowIfNull(rng);
        var card = new int[CardCells];
        for (int c = 0; c < Columns; c++)
        {
            int lo = c * PerColumn + 1;                          // e.g. B → 1, I → 16, …
            var pool = new int[PerColumn];
            for (int i = 0; i < PerColumn; i++) pool[i] = lo + i;

            // Partial Fisher–Yates: take the first five (or four for the centre column) as distinct picks.
            int take = Columns; // five per column
            for (int i = 0; i < take; i++)
            {
                int j = rng.Next(i, PerColumn);
                (pool[i], pool[j]) = (pool[j], pool[i]);
            }

            for (int r = 0; r < Columns; r++)
            {
                int idx = r * 5 + c;
                if (idx == FreeIndex) { card[idx] = 0; continue; } // FREE centre
                // Each row takes its own shuffled pool slot; the centre column simply leaves pool[2]
                // unused, so its four filled cells still hold four distinct numbers from the column range.
                card[idx] = pool[r];
            }
        }
        return card;
    }

    /// <summary>Draw all 75 balls in a uniformly random order (unbiased partial Fisher–Yates over 1..75).
    /// The game reveals them one at a time until the first bingo (or the losing cutoff); scoring uses the
    /// order, so a full shuffle both decides the result and lets the UI stop early.</summary>
    public static int[] DrawOrder(IRng rng)
    {
        ArgumentNullException.ThrowIfNull(rng);
        var balls = new int[BallCount];
        for (int i = 0; i < BallCount; i++) balls[i] = i + 1;
        for (int i = 0; i < BallCount; i++)
        {
            int j = rng.Next(i, BallCount);
            (balls[i], balls[j]) = (balls[j], balls[i]);
        }
        return balls;
    }

    /// <summary>
    /// Play <paramref name="card"/> against the balls in <paramref name="drawOrder"/>: mark cells as their
    /// numbers are drawn (the free centre starts marked) and return the 1-based ball count at which the
    /// first of the 12 lines completes, with that line's cells. On the extraordinarily unlikely event that
    /// no line completes across the whole order, returns <see cref="int.MaxValue"/> with an empty line.
    /// </summary>
    public static BingoResult Play(IReadOnlyList<int> card, IReadOnlyList<int> drawOrder)
    {
        ArgumentNullException.ThrowIfNull(card);
        ArgumentNullException.ThrowIfNull(drawOrder);

        var marked = new bool[CardCells];
        marked[FreeIndex] = true;

        // Map each board number to the card cell it occupies (or -1), so marking a drawn ball is O(1).
        var numberToCell = new int[BallCount + 1];
        Array.Fill(numberToCell, -1);
        for (int i = 0; i < CardCells; i++)
            if (card[i] != 0) numberToCell[card[i]] = i;

        int balls = 0;
        foreach (int ball in drawOrder)
        {
            balls++;
            int cell = ball >= 1 && ball <= BallCount ? numberToCell[ball] : -1;
            if (cell >= 0)
            {
                marked[cell] = true;
                // Only a newly-marked cell can close a line — check the lines through it.
                foreach (var line in Lines)
                {
                    if (Array.IndexOf(line, cell) < 0) continue;
                    if (LineComplete(line, marked)) return new BingoResult(balls, line);
                }
            }
        }
        return new BingoResult(int.MaxValue, Array.Empty<int>());
    }

    private static bool LineComplete(int[] line, bool[] marked)
    {
        foreach (int idx in line) if (!marked[idx]) return false;
        return true;
    }

    /// <summary>How much a settled ticket returns: the stake times the "for 1" pay for the ball count at
    /// which the first bingo landed (zero when it fell past the pay schedule).</summary>
    public static decimal Returned(int ballsToFirstBingo, decimal stake)
    {
        if (stake < 0m) throw new ArgumentOutOfRangeException(nameof(stake));
        return stake * PayFor(ballsToFirstBingo);
    }
}
