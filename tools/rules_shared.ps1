# Two rule files get small openings for shared tables (src\Casino.Net). Made fresh from the 2D source, which stays as it is.
# Nothing changes for one player: blackjack with one or two boxes and Pazaak against the house run the same lines as before.
$root = Split-Path $PSScriptRoot; $from = "$root\src\Casino.Core"; $to = "$root\src\Casino.Core.Linked\Changed"
function Change([string]$text, [string]$old, [string]$new) { if (($text.Split($old).Count - 1) -ne 1) { throw "Not found exactly once, the 2D rules look different: $old" }; $text.Replace($old, $new) }
New-Item -ItemType Directory -Force $to | Out-Null
$b = [IO.File]::ReadAllText("$from\Blackjack\BlackjackGame.cs")
$b = Change $b 'boxBets.Count is < 1 or > 2)' 'boxBets.Count is < 1 or > 7)'
[IO.File]::WriteAllText("$to\BlackjackGame.cs", $b)
$p = [IO.File]::ReadAllText("$from\Pazaak\PazaakGame.cs")
$p = Change $p 'public IReadOnlyList<PazaakCard> PlayerHand => _playerHand;' "public IReadOnlyList<PazaakCard> PlayerHand => _playerHand;
    /// <summary>Shared table: the second seat is a person too, and PlayHandCard, EndTurn and Stand act for <see cref=`"Active`"/>.</summary>
    public bool TwoPlayers { get; set; }
    public IReadOnlyList<PazaakCard> SecondHand => _dealerHand;
    public PazaakSeat Active => _active;
    private PazaakSide ActiveSide => _active == PazaakSeat.Player ? Player : Dealer;
    private List<PazaakCard> ActiveHand => _active == PazaakSeat.Player ? _playerHand : _dealerHand;"
$p = Change $p 'public void StartMatch(IReadOnlyList<PazaakCard> playerSideDeck)' 'public void StartMatch(IReadOnlyList<PazaakCard> playerSideDeck, IReadOnlyList<PazaakCard>? secondSideDeck = null)'
$p = Change $p '_dealerHand = DealHand(PazaakLibrary.DealerDeck());' '_dealerHand = DealHand(secondSideDeck is not null && PazaakLibrary.IsLegalDeck(secondSideDeck) ? secondSideDeck.ToList() : PazaakLibrary.DealerDeck());'
$p = Change $p '!_playerPlayedThisTurn && _playerHand.Count > 0;' '!_playerPlayedThisTurn && ActiveHand.Count > 0;'
$p = Change $p 'handIndex >= _playerHand.Count) return;' 'handIndex >= ActiveHand.Count) return;'
$p = Change $p 'ApplyHandCard(Player, _playerHand, handIndex, positive, value);' 'ApplyHandCard(ActiveSide, ActiveHand, handIndex, positive, value);'
$p = $p.Replace('if (Player.Busted) { SetWinner(PazaakSeat.Dealer); return; }', 'if (ActiveSide.Busted) { SetWinner(Other(_active)); return; }')
$p = Change $p 'Player.Stood = true;' 'ActiveSide.Stood = true;'
$p = Change $p '_active = PazaakSeat.Dealer;' '_active = Other(_active);'
$p = Change $p 'if (side.Seat == PazaakSeat.Player)' 'if (side.Seat == PazaakSeat.Player || TwoPlayers)'
$p = Change $p 'BeginTurn(Player);' 'BeginTurn(side);'
[IO.File]::WriteAllText("$to\PazaakGame.cs", $p)
