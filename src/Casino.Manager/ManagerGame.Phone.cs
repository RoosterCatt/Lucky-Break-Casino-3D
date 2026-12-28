namespace Casino.Manager;

// The phone: messages with answers, and how many things wait in each app.
public sealed partial class ManagerGame
{
    public event Action<PhoneMessage>? MessageAdded;
    /// <summary>The last 80 messages, oldest first.</summary>
    public IReadOnlyList<PhoneMessage> Messages => _s.Messages;

    private PhoneMessage Write(PhoneApp app, string from, string title, string text, IReadOnlyList<MessageOption>? options = null, int guestId = 0, int debtorId = 0)
    {
        var m = new PhoneMessage { Id = _s.NextId++, Day = _s.Day, Minute = _s.Minute, App = app, From = from, Title = title, Text = OneDot(text), Options = options ?? [], GuestId = guestId, DebtorId = debtorId };
        _s.Messages.Add(m);
        if (_s.Messages.Count > 80) _s.Messages.RemoveAt(Math.Max(0, _s.Messages.FindIndex(x => !x.Open)));
        MessageAdded?.Invoke(m);
        return m;
    }

    /// <summary>For a library on top: a message of its own. Answers with options are not passed on; use cards for that.</summary>
    public void SendMessage(PhoneApp app, string from, string title, string text) => Write(app, from, title, text);

    /// <summary>Takes the red number away. Also for messages without an answer.</summary>
    public void ReadMessage(int id) { if (_s.Messages.Find(m => m.Id == id) is { } m) m.Read = true; }

    /// <summary>Chooses an answer. If it cannot be done now, the message stays open and the result says why.</summary>
    public CommandResult AnswerMessage(int id, int option, string? who = null) => Act(who, () =>
    {
        if (_s.Messages.Find(m => m.Id == id) is not { } m) return No("There is no such message.");
        if (!m.Open) return No(m.Reply.Length > 0 ? m.Reply : "It is answered already.");
        if (option < 0 || option >= m.Options.Count) return No("There is no such answer.");
        var o = m.Options[option];
        var result = o.Does switch
        {
            "borrow" => BorrowNow(_s.Finance.LoanLimit > _s.Finance.Loan ? Math.Min(o.Amount, _s.Finance.LoanLimit - _s.Finance.Loan) : o.Amount),
            "sell" => Sell(o.What),
            "delay" => DelayBills(),
            "pay" => PayBill(int.Parse(o.What, Plain)),
            "payall" => PayAllBills(),
            "debt" => DealWithDebtor(m.DebtorId, (DebtAction)(int)o.Amount),
            "manage" => WillManage(),
            _ => Yes("All right."),
        };
        m.Read = true;
        if (result.Ok) (m.Answer, m.Reply, m.AnsweredBy) = (option, result.Message, _by);
        return result;
    });

    /// <summary>The red number on an app: how many things wait for the owner.</summary>
    public int Waiting(PhoneApp app)
    {
        int n = 0;
        switch (app)
        {
            case PhoneApp.Shop:
                foreach (var p in _s.Plots) if (p is { Owned: true, Stored: true } && HasArrived(p)) n++;
                foreach (var g in _s.Goods) if (g.Stored && HasArrived(g)) n++;
                return n;
            case PhoneApp.Bills:
                foreach (var b in _s.Bills) if (b.DueDay <= _s.Day && !_s.AutoPay || DaysLate(b) > 0) n++;
                return n;
            case PhoneApp.Staff:
                foreach (var m in _s.Staff) if (m.Mood < 35) n++;
                return n + Math.Max(0, Tables() - _s.Staff.Count(m => m.Role == StaffRole.Dealer));
            case PhoneApp.Money: return ShortOfMoney ? 1 : 0;
            case PhoneApp.Guests: return _s.Decision is { GuestId: not 0 } ? 1 : 0;
            case PhoneApp.Debts:
                foreach (var g in _s.Guests) if (g.File is { Visits: > 0 } f && f.LastTalkDay != _s.Day && g.State is not (GuestState.Leaving or GuestState.ThrownOut)) n++;
                return n;
            case PhoneApp.Goals: return Math.Max(0, Level - _s.GoalsSeenLevel);
            case PhoneApp.Marketing:
                foreach (var m in _s.Messages) if (m.App == PhoneApp.Marketing && !m.Read) n++;
                return n;
            default:
                foreach (var m in _s.Messages) if (!m.Read || m.Open) n++;
                return n;
        }
    }

    /// <summary>The app was opened: news in it are no longer new.</summary>
    public void Seen(PhoneApp app)
    {
        if (app == PhoneApp.Goals) _s.GoalsSeenLevel = Level;
        foreach (var m in _s.Messages) if (m.App == app || app == PhoneApp.Messages) m.Read = true;
    }

    /// <summary>Letters that have lost their point need no answer any more.</summary>
    private void Over(string does, string reply, string? what = null)
    {
        foreach (var m in _s.Messages) if (m.Open) foreach (var o in m.Options) if (o.Does == does && (what is null || o.What == what)) { (m.Reply, m.Read) = (reply, true); break; }
    }

    /// <summary>A message about a guest who has gone cannot be answered any more.</summary>
    private void TooLate(int guestId)
    {
        foreach (var m in _s.Messages) if (m.GuestId == guestId && m.Open) m.Reply = "Too late, the guest has gone. See the Debts app.";
    }
}
