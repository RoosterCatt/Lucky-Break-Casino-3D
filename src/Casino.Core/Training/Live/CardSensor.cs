using Casino.Core.Poker;

namespace Casino.Core.Training.Live;

/// <summary>
/// One card the live feed believes it saw. Counting needs only the <see cref="Rank"/>; a camera usually
/// cannot read the <see cref="Suit"/> reliably, so it may be <see langword="null"/>. <see cref="Confidence"/>
/// is the recogniser's 0..1 certainty (1 for a hand-entered card) — the UI can hold a low-confidence read
/// for the player to confirm before it feeds the count.
/// </summary>
public readonly record struct ObservedCard(Rank Rank, Suit? Suit, double Confidence)
{
    /// <summary>A fully-certain card with no suit (the common camera / manual case).</summary>
    public ObservedCard(Rank rank, double confidence = 1.0) : this(rank, null, confidence) { }

    /// <summary>A certain observation of a known card.</summary>
    public ObservedCard(Card card, double confidence = 1.0) : this(card.Rank, card.Suit, confidence) { }
}

/// <summary>The lifecycle of a live card sensor. A camera sensor walks Idle → RequestingAccess →
/// (AccessDenied | Starting → Running) and ends at Stopped or Error; a manual sensor is simply Running.</summary>
public enum CardSensorStatus
{
    /// <summary>Created but not started.</summary>
    Idle,
    /// <summary>Asking the operating system / user for camera permission.</summary>
    RequestingAccess,
    /// <summary>Camera permission was refused — the feature cannot run.</summary>
    AccessDenied,
    /// <summary>Permission granted; opening the camera and loading the recogniser.</summary>
    Starting,
    /// <summary>Actively watching and emitting cards.</summary>
    Running,
    /// <summary>Stopped cleanly at the caller's request.</summary>
    Stopped,
    /// <summary>Faulted (camera lost, recogniser failed). <see cref="ICardSensor"/> carries the message.</summary>
    Error,
}

/// <summary>
/// The seam between "something that sees cards" and the pure <see cref="LiveCountSession"/>. A sensor is a
/// source of <see cref="ObservedCard"/>s: the webcam recogniser is one implementation, <see cref="PushCardSensor"/>
/// (manual entry / tests) is another. The session never depends on this interface — the host wires
/// <see cref="CardObserved"/> to <see cref="LiveCountSession.Observe(ObservedCard)"/> — so the camera can be
/// built and swapped in without touching the counting spine.
/// </summary>
public interface ICardSensor : IDisposable
{
    /// <summary>The current lifecycle state.</summary>
    CardSensorStatus Status { get; }

    /// <summary>A human-readable detail for the current state (e.g. an error message), or empty.</summary>
    string StatusDetail { get; }

    /// <summary>Raised on every recognised card.</summary>
    event EventHandler<ObservedCard>? CardObserved;

    /// <summary>Raised whenever <see cref="Status"/> changes.</summary>
    event EventHandler<CardSensorStatus>? StatusChanged;

    /// <summary>Request access if needed and begin watching. Idempotent while running.</summary>
    Task StartAsync(CancellationToken cancellationToken = default);

    /// <summary>Stop watching and release the device.</summary>
    Task StopAsync();
}

/// <summary>
/// A sensor with no device behind it: the host (or a test) calls <see cref="Push(ObservedCard)"/> to feed
/// cards, exactly as a recogniser would. This is the manual "deal real cards and tap what you see" input
/// and the fixture the session's end-to-end tests drive — proving the seam works before any camera exists.
/// </summary>
public sealed class PushCardSensor : ICardSensor
{
    private CardSensorStatus _status = CardSensorStatus.Idle;

    public CardSensorStatus Status => _status;
    public string StatusDetail { get; private set; } = string.Empty;

    public event EventHandler<ObservedCard>? CardObserved;
    public event EventHandler<CardSensorStatus>? StatusChanged;

    public Task StartAsync(CancellationToken cancellationToken = default)
    {
        SetStatus(CardSensorStatus.Running);
        return Task.CompletedTask;
    }

    public Task StopAsync()
    {
        SetStatus(CardSensorStatus.Stopped);
        return Task.CompletedTask;
    }

    /// <summary>Emit a card as if it had just been recognised. No-op unless the sensor is running.</summary>
    public void Push(ObservedCard card)
    {
        if (_status != CardSensorStatus.Running) return;
        CardObserved?.Invoke(this, card);
    }

    /// <summary>Convenience: push a certain, suitless card of the given rank.</summary>
    public void Push(Rank rank) => Push(new ObservedCard(rank));

    private void SetStatus(CardSensorStatus status, string detail = "")
    {
        if (_status == status) return;
        _status = status;
        StatusDetail = detail;
        StatusChanged?.Invoke(this, status);
    }

    public void Dispose() { }
}
