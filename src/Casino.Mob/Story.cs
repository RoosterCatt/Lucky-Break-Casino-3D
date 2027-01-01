using Casino.Core;
using Casino.Core.Poker;

namespace Casino.Mob;

public sealed class CrewMember
{
    public string Id { get; internal set; } = "";
    /// <summary>0..100. Below 20 somebody leaves, and talks.</summary>
    public double Loyalty { get; internal set; } = 60;
    /// <summary>In the back room of the house until this evening, 0 if not.</summary>
    public int HeldUntil { get; internal set; }
    public ContactDef Who { get { foreach (var c in StoryBook.Contacts) if (c.Id == Id) return c; throw new InvalidOperationException(Id); } }
}

/// <summary>A job that is running: one phase after the other.</summary>
public sealed class JobState
{
    public string Id { get; internal set; } = "";
    public int Phase { get; internal set; }
    /// <summary>0..3. At 3 it is over.</summary>
    public int Trouble { get; internal set; }
    /// <summary>Who started it and answers for it.</summary>
    public int Player { get; internal set; }
    public string LastText { get; internal set; } = "";
    /// <summary>The job went wrong: somebody has to stay behind. Decide with LeaveBehind.</summary>
    public bool Blown { get; internal set; }
    public JobDef Def { get { foreach (var j in StoryBook.Jobs) if (j.Id == Id) return j; throw new InvalidOperationException(Id); } }
}

/// <summary>Heads-up five card draw without the draw, against Mr. Sunday. Real cards from a shuffled deck.</summary>
public sealed class BossTable
{
    public int Player { get; internal set; }
    public int YourChips { get; internal set; } = 10;
    public int HisChips { get; internal set; } = 16;
    public int Hand { get; internal set; }
    /// <summary>Card codes: rank * 4 + suit. Your five, and the one of his that lies open.</summary>
    public List<int> Yours { get; internal set; } = [];
    public int HisOpenCard { get; internal set; }
    public bool HeRaised { get; internal set; }
    /// <summary>What his face does.</summary>
    public string Tell { get; internal set; } = "";
    public string LastText { get; internal set; } = "";
    /// <summary>His cards after a hand that was shown, for the app.</summary>
    public List<int> HisShown { get; internal set; } = [];
    internal List<int> His { get; set; } = [];

    public static Card CardOf(int code) => new((Rank)(code / 4), (Suit)(code % 4));
    internal static int CodeOf(Card c) => (int)c.Rank * 4 + (int)c.Suit;
}

public sealed class StoryState
{
    public bool On { get; internal set; }
    public int Chapter { get; internal set; }
    /// <summary>The chosen way, -1 before the choice. It can be changed; what is done stays done.</summary>
    public int Way { get; internal set; } = -1;
    public bool Finished { get; internal set; }
    public string Ending { get; internal set; } = "";
    /// <summary>What has been done in this chapter, by step key.</summary>
    internal List<string> Keys { get; set; } = [];
    internal List<double> Values { get; set; } = [];
    public List<CrewMember> Crew { get; internal set; } = [];
    public JobState? Job { get; internal set; }
    public BossTable? Table { get; internal set; }
    public List<string> JobsDone { get; internal set; } = [];
    /// <summary>Evening from which a blown job can be tried again.</summary>
    internal List<string> JobRest { get; set; } = [];
    internal int Betrayer { get; set; } = -1;
    /// <summary>Clues found, in the order of finding.</summary>
    public List<string> Clues { get; internal set; } = [];
    internal List<int> ClueKinds { get; set; } = [];
    public List<int> WrongNames { get; internal set; } = [];
    /// <summary>Looks that have carried winnings out in this chapter.</summary>
    internal List<Appearance> FacesOut { get; set; } = [];
    internal List<int> SpotterWarned { get; set; } = [];
    /// <summary>0 a mattress, 1 a kitchen table, 2 a mirror, 3 a second door, 4 a view.</summary>
    public int Hideout { get; internal set; }
    public decimal Earned { get; internal set; }
    // ---- with floors: see GuestGame.Acts.cs ----
    /// <summary>1..6, 0 while there are no floors.</summary>
    public int Act { get; internal set; }
    /// <summary>A story from before the floors came in here; everything in the acts below counts as done.</summary>
    internal int FromAct { get; set; } = 1;
    /// <summary>It began before there were floors: its chapters follow each other as they always did and wait for no floor.</summary>
    internal bool Old { get; set; }
    public List<QuestState> Quests { get; internal set; } = [];
    /// <summary>People of the story who have been spoken to.</summary>
    public List<string> Met { get; internal set; } = [];
    /// <summary>The highest floor anybody has taken the lift to.</summary>
    public int Reached { get; internal set; } = 1;

    internal double Get(string key) { int i = Keys.IndexOf(key); return i < 0 ? 0 : Values[i]; }
    internal void Add(string key, double by) { int i = Keys.IndexOf(key); if (i < 0) { Keys.Add(key); Values.Add(by); } else Values[i] += by; }
    internal bool HasRole(string role) { foreach (var c in Crew) if (c.Who.Role == role && c.HeldUntil == 0) return true; return false; }
    internal int SkillOf(string role) { int s = 0; foreach (var c in Crew) if (c.Who.Role == role && c.HeldUntil == 0) s = Math.Max(s, c.Who.Skill); return s; }
}

public sealed partial class GuestGame
{
    public StoryState Story => _s.Story;
    /// <summary>The chapter that is open now, null in free play or after the end.</summary>
    public ChapterDef? Chapter => _s.Story is { On: true, Finished: false } s && s.Chapter < StoryBook.Chapters.Count && (!_s.FloorsOn || s.Old || ActBook.Find(StoryBook.Chapters[s.Chapter].Id)!.Act <= s.Act && Invited(s)) ? StoryBook.Chapters[s.Chapter] : null;
    /// <summary>In the Penthouse the chapter waits until the quests before it are done.</summary>
    private bool Invited(StoryState s) => s.Act < 6 || Array.TrueForAll(ActBook.Find(StoryBook.Chapters[s.Chapter].Id)!.After, a => ActBook.ChapterIndex(a) >= 0 || QuestDone(ActBook.Find(a)!));
    public static readonly string[] Hideouts = ["A mattress", "A kitchen table", "A good mirror", "A second door", "A view"];
    public static readonly decimal[] HideoutPrices = [0, 800, 2500, 6000, 15000];

    /// <summary>Starts the campaign (shared by all players). Without it everything else still works: free play.</summary>
    public Reply StartStory()
    {
        if (Far is not null) return Away("StartStory");
        if (_s.Temper == HouseTemper.Quiet) return Reply.No("The house is quiet. A story needs a little noise.");
        if (_s.Story.On) return Reply.No("It has already started. That is how these things are.");
        _s.Story.On = true;
        _s.Story.Betrayer = _rng.Next(0, StoryBook.Suspects.Count);
        if (_s.FloorsOn) _s.Story.Act = 1;
        Tell(0, Icon.Note, StoryBook.Chapters[0].Text);
        CheckLog(null);
        return Reply.Yes(StoryBook.Chapters[0].Title);
    }

    public Reply ChooseWay(int player, int way)
    {
        if (Far is not null) return Away("Way", way);
        if (Chapter is not { } c || way < 0 || way >= c.Ways.Length) return Reply.No("There is no such way.");
        _s.Story.Way = way;
        Tell(0, Icon.Note, $"{Player(player).Name}: \"{c.Ways[way].Name}.\" {c.Ways[way].Text}");
        CheckChapter();
        return Reply.Yes(c.Ways[way].Text);
    }

    /// <summary>How far a step of the open chapter is, 0..Needed.</summary>
    public double StepProgress(StepDef step) => step.Key.StartsWith("crew:", StringComparison.Ordinal) ? (_s.Story.HasRole(step.Key.Substring(5)) ? 1 : 0)
        : step.Key.StartsWith("fact:", StringComparison.Ordinal) && _s.Players.Exists(p => p.Knows(step.Key.Substring(5))) ? 1
        : _s.FloorsOn && step.Key.StartsWith("job:", StringComparison.Ordinal) && _s.Story.JobsDone.Contains(step.Key.Substring(4)) ? 1 : Math.Min(step.Needed, _s.Story.Get(step.Key));

    /// <summary>Something happened that a chapter may be waiting for.</summary>
    private void StoryFact(MobPlayer p, string key, double amount)
    {
        var s = _s.Story;
        if (key == "favour") Calm(12);
        if (!s.On) return;
        LogFact(p, key, amount);
        if (key.StartsWith("exit:", StringComparison.Ordinal) && key != "exit:main_door") LogFact(p, "backdoor", 1);
        if (key is "deed:SmallTalk" or "fact:gossip") LogFact(p, "gossipdeed", 1);
        if (s.Finished) return;
        s.Add(key, amount);
        if (key.StartsWith("exit:", StringComparison.Ordinal) && key != "exit:main_door") s.Add("backdoor", 1);
        if (key == "deed:StaffDoor") s.Add("kitchen", 1);
        if (key is "deed:SmallTalk" or "fact:gossip") s.Add("gossipdeed", 1);
        if (Chapter?.Id == "name")
        {
            if (key is "fact:gossip" or "fact:blue_car" or "escaped" or "favour") FindClue(p);
            else if (key == "deed:Questions" && _rng.Chance(0.5)) FindClue(p);
        }
        CheckChapter();
    }

    /// <summary>Money that came out of the door: what is more in the pocket than on the way in.</summary>
    private void StoryMoney(MobPlayer p)
    {
        decimal gain = p.Pocket - p.StartMoney;
        if (gain > 0 && p.Place is Place.CarPark or Place.Car)
        {
            StoryFact(p, "carried", (double)gain);
            if (gain >= 300 && _s.Story.On && !_s.Story.FacesOut.Exists(l => Disguises.Alike(l, p.Person.Look) > 0.8)) { _s.Story.FacesOut.Add(p.Person.Look.Copy()); StoryFact(p, "facetrip", 1); }
        }
        p.StartMoney = p.Pocket;
    }

    private void StoryHome(MobPlayer p) 
    {
        if (!_s.Story.On) return;
        StoryFact(p, "home", 1);
        if (StageOf(p.Number) == Stage.Nobody) LogFact(p, "cleanhome", 1);
    }

    private void StoryEvening()
    {
        var s = _s.Story;
        for (int i = s.Crew.Count - 1; i >= 0; i--)
        {
            var c = s.Crew[i];
            if (c.HeldUntil > 0 && _s.Evening >= c.HeldUntil) { c.HeldUntil = 0; c.Loyalty -= 15; Tell(0, Icon.Door, $"{c.Who.Name} is back. Nobody asks. Somebody makes tea."); }
            if (c.Loyalty < 20) { s.Crew.RemoveAt(i); Tell(0, Icon.Talk, c.Who.LeftLine); foreach (var p in _s.Players) if (_s.Eye.File(p.Person.DossierId) is { } d) _s.Eye.Remember(d, Math.Min(55, Math.Max(d.Memory, d.Memory + 10)), "Somebody who left you has talked about you."); }
        }
        s.SpotterWarned.Clear();
        if (Chapter?.Id == "name" && _s.Players.Count > 0) FindClue(_s.Players[0]);
        if (Chapter?.Id == "table" && s.Way >= 0 && PaymentDue > 0)
        {
            // Bad luck at the tables must not end the story: from the fourth evening on the chair costs a thousand less each time.
            s.Add("waited", 1);
            if (s.Get("waited") > 3) { double less = Math.Min(1000, (double)PaymentDue); s.Add("pay", less); Tell(0, Icon.Note, $"The card comes again. \"An empty chair earns nothing. {Tools.Money((decimal)less)} less. I am not sentimental.\""); }
        }
        Calm(5);
        if (s.On) { CheckChapter(); CheckLog(null); }
    }

    private void StoryTick(double dt)
    {
        var s = _s.Story;
        if (s.On) foreach (var p in _s.Players)
            if (p.Place == Place.Floor && s.Get("wear:waiter_jacket") < 1 && p.Person.Look.At(Part.Clothes)?.Id == "waiter_jacket") StoryFact(p, "wear:waiter_jacket", 1);
        if (Act is not null) LogClothes();
        if (!s.HasRole("Spotter")) return;
        // The spotter scratches an ear before a border is crossed.
        foreach (var p in _s.Players)
        {
            if (p.Place != Place.Floor || _s.Eye.File(p.Person.DossierId) is not { } d || d.Stage == Stage.Hunted) continue;
            int key = p.Number * 10 + (int)d.Stage;
            if (d.Danger < HouseEye.Borders[(int)d.Stage + 1] - 2 - s.SkillOf("Spotter") || s.SpotterWarned.Contains(key)) continue;
            s.SpotterWarned.Add(key);
            Tell(p.Number, Icon.Eye, d.Stage == Stage.Pressed ? "Both ears. Both. Your spotter is scratching both ears." : "Your spotter scratches an ear. It gets warmer.");
        }
    }

    private void CheckChapter()
    {
        var s = _s.Story;
        if (Chapter is not { } c || s.Way < 0) return;
        foreach (var step in c.Ways[s.Way].Steps) if (StepProgress(step) < step.Needed) return;
        Tell(0, Icon.Star, c.Done);
        s.Chapter++; s.Way = -1;
        s.Keys.Clear(); s.Values.Clear(); s.FacesOut.Clear();
        foreach (var m in s.Crew) m.Loyalty = Math.Min(100, m.Loyalty + 8);
        if (Chapter is { } next) OpenChapter(next);
        else if (s.Chapter >= StoryBook.Chapters.Count) Tell(0, Icon.Star, "It is done. There is only one question left, and nobody can answer it for you.");
    }

    private void OpenChapter(ChapterDef next)
    {
        var s = _s.Story;
        s.Keys.Clear(); s.Values.Clear(); s.FacesOut.Clear(); // with floors there may have been a wait
        Tell(0, Icon.Note, next.Text);
        if (next.Id == "table" && _s.Players.Exists(p => p.Knows("sunday_invites"))) { s.Add("pay", 2500); Tell(0, Icon.Note, "On the back of the card: \"Half price. You said something true once.\""); }
    }

    /// <summary>The next payment the chapter asks for, 0 if none.</summary>
    public decimal PaymentDue
    {
        get
        {
            if (Chapter is not { } c || _s.Story.Way < 0) return 0;
            foreach (var step in c.Ways[_s.Story.Way].Steps) if (step.Key == "pay" && StepProgress(step) < step.Needed) return (decimal)(step.Needed - StepProgress(step));
            return 0;
        }
    }

    /// <summary>Pays from the boot towards what the chapter asks for, in parts if you like.</summary>
    public Reply PayStory(int player, decimal amount)
    {
        if (Far is not null) return Away("Pay", amount);
        var p = Player(player);
        decimal due = PaymentDue;
        if (due <= 0) return Reply.No("Nobody is asking for money. Enjoy it.");
        amount = Math.Min(due, amount);
        if (amount <= 0 || p.Boot < amount) return Reply.No("There is not that much in the boot.");
        p.Boot -= amount;
        Tell(player, Icon.Envelope, $"{Tools.Money(amount)} from the boot.", -amount);
        StoryFact(p, "pay", (double)amount);
        if (Chapter?.Id == "name") while (_s.Story.Clues.Count < 3) FindClue(p);
        return Reply.Yes();
    }

    /// <summary>For a chapter that wants a favour done: ask the house for one without being caught first.</summary>
    public Reply AskForFavour(int player, string? id = null)
    {
        if (Far is not null) return Away("Favour", id ?? "");
        var p = Player(player);
        if (p.Favour is not null) return Reply.No("One at a time. They are strict about that.");
        bool asked = Chapter is { } c && _s.Story.Way >= 0 && Array.Exists(c.Ways[_s.Story.Way].Steps, x => x.Key == "favour");
        foreach (var x in OpenSteps()) asked |= x.Key == "favour";
        if (!asked) return Reply.No("Nobody has a job for a stranger.");
        TakeFavour(p, id);
        return Reply.Yes(p.Favour!.Text);
    }

    // ---- The one who said your name ----

    private void FindClue(MobPlayer p)
    {
        var s = _s.Story;
        if (s.Betrayer < 0 || s.ClueKinds.Count >= 4) return;
        int kind;
        do kind = _rng.Next(0, 4); while (s.ClueKinds.Contains(kind));
        s.ClueKinds.Add(kind);
        string text = StoryBook.Clues[kind][Trait(s.Betrayer, kind)];
        s.Clues.Add(text);
        s.Add("clue", 1);
        Tell(p.Number, Icon.Note, "A clue. " + text);
    }

    internal static int Trait(int suspect, int kind) { var x = StoryBook.Suspects[suspect]; return kind switch { 0 => x.Hand, 1 => x.Smoke, 2 => x.Shoes, _ => x.Hour }; }

    /// <summary>What is known about a suspect, for the notebook on screen.</summary>
    public static string SuspectText(int i)
    {
        var x = StoryBook.Suspects[i];
        return $"{x.Name}, {x.Job}. {(x.Hand == 1 ? "Left-handed" : "Right-handed")}, {(x.Smoke == 1 ? "cigars" : "peppermints")}, {(x.Shoes == 1 ? "white" : "brown")} shoes, {(x.Hour == 1 ? "in the house after midnight" : "gone by ten")}.";
    }

    public Reply Accuse(int player, int suspect)
    {
        if (Far is not null) return Away("Accuse", suspect);
        var s = _s.Story;
        if (Chapter?.Id != "name" || suspect < 0 || suspect >= StoryBook.Suspects.Count) return Reply.No("You are angry at nobody in particular.");
        if (s.Get("clue") < 3) return Reply.No("Three clues first. An apology costs more than a clue.");
        if (s.WrongNames.Contains(suspect)) return Reply.No("You have already had that conversation. You are not invited to the next one.");
        string name = StoryBook.Suspects[suspect].Name;
        if (suspect != s.Betrayer)
        {
            s.WrongNames.Add(suspect);
            foreach (var c in s.Crew) c.Loyalty -= 8;
            if (_s.Eye.File(Player(player).Person.DossierId) is { } d) _s.Eye.Remember(d, Math.Min(55, d.Memory + 8), "Somebody in there has described you quite well.");
            FindClue(Player(player));
            string wrong = $"{name} listens to the end, puts on a coat, and says: \"I had bought you a birthday present.\" It was not {name}. You have one more clue and one friend less.";
            Tell(player, Icon.Talk, wrong);
            return Reply.No(wrong);
        }
        string right = $"{name} does not say no. \"They asked who you were, and I was so pleased to know something.\" That is all. It was not even for money.";
        Tell(player, Icon.Talk, right);
        StoryFact(Player(player), "accuse", 1);
        return Reply.Yes(right);
    }

    // ---- Crew ----

    public Reply Hire(int player, string contact)
    {
        if (Far is not null) return Away("Hire", contact);
        var s = _s.Story;
        var p = Player(player);
        ContactDef? c = null;
        foreach (var x in StoryBook.Contacts) if (x.Id == contact) c = x;
        if (c is null) return Reply.No("That number is out of service.");
        if (s.Crew.Exists(m => m.Id == contact)) return Reply.No($"{c.Name} is already sitting at your table.");
        if (s.Crew.Count >= 4) return Reply.No("There are four chairs.");
        if (p.Boot < c.Price) return Reply.No($"{c.Name} wants {Tools.Money(c.Price)} from the boot, first.");
        p.Boot -= c.Price;
        s.Crew.Add(new CrewMember { Id = contact });
        Tell(player, Icon.Talk, c.HiredLine, -c.Price);
        CheckChapter();
        return Reply.Yes(c.HiredLine);
    }

    public Reply LetGo(int player, string contact)
    {
        if (Far is not null) return Away("LetGo", contact);
        int i = _s.Story.Crew.FindIndex(m => m.Id == contact);
        if (i < 0) return Reply.No("Nobody of that name.");
        string line = _s.Story.Crew[i].Who.LeftLine;
        _s.Story.Crew.RemoveAt(i);
        Tell(player, Icon.Talk, line);
        return Reply.Yes(line);
    }

    /// <summary>The next step of the hideout: people like you better in better chairs, and one more job helper gets tea.</summary>
    public Reply ImproveHideout(int player)
    {
        if (Far is not null) return Away("Hideout");
        var p = Player(player);
        int next = _s.Story.Hideout + 1;
        if (next >= Hideouts.Length) return Reply.No("There is nothing better than a view.");
        if (p.Boot < HideoutPrices[next]) return Reply.No($"{Hideouts[next]} costs {Tools.Money(HideoutPrices[next])}, from the boot.");
        p.Boot -= HideoutPrices[next];
        _s.Story.Hideout = next;
        foreach (var c in _s.Story.Crew) c.Loyalty = Math.Min(100, c.Loyalty + 12);
        return Reply.Yes($"{Hideouts[next]}. It is beginning to look as if somebody lived here.");
    }

    // ---- Jobs ----

    /// <summary>Jobs that can be started now: those of the chapter, and in free play or later on the others.</summary>
    public IReadOnlyList<JobDef> JobsOpen
    {
        get
        {
            var list = new List<JobDef>();
            foreach (var j in StoryBook.Jobs)
            {
                if (_s.Story.JobsDone.Contains(j.Id) && _s.Story.On || _s.Story.JobRest.Contains(j.Id + "@" + _s.Evening)) continue;
                bool own = j.Id is "portrait" or "fish" || !_s.Story.On && j.Id is "trolley" or "blackbook" || _s.Story.Finished && j.Id != "vault";
                if (Chapter is { } c && _s.Story.Way >= 0) foreach (var step in c.Ways[_s.Story.Way].Steps) if (step.Key == "job:" + j.Id && StepProgress(step) < 1) own = true;
                foreach (var step in OpenSteps()) if (step.Key == "job:" + j.Id) own = true;
                if (own) list.Add(j);
            }
            return list;
        }
    }

    public Reply StartJob(int player, string id)
    {
        if (Far is not null) return Away("StartJob", id);
        var s = _s.Story;
        if (s.Job is not null) return Reply.No("One job at a time.");
        JobDef? def = null;
        foreach (var j in JobsOpen) if (j.Id == id) def = j;
        if (def is null) return Reply.No("Not tonight.");
        if (Player(player).Talk is not null) return Reply.No("Finish the conversation first.");
        s.Job = new JobState { Id = id, Player = player, LastText = def.Text };
        return Reply.Yes(def.Text);
    }

    /// <summary>0..1 for one option of the phase that is on.</summary>
    public double JobChance(int option)
    {
        var s = _s.Story;
        if (s.Job is not { Blown: false } job) return 0;
        var o = job.Def.Phases[job.Phase].Options[option];
        double c = o.Base + 0.02 * s.Hideout - 0.05 * job.Trouble;
        if (o.Role.Length > 0) c += s.HasRole(o.Role) ? 0.06 * s.SkillOf(o.Role) : -0.30;
        c -= Danger(job.Player) / 500;
        return Tools.Clamp(c, 0.05, 0.95);
    }

    /// <summary>Any player may decide a phase; the news say who did.</summary>
    public Reply DoJob(int player, int option)
    {
        if (Far is not null) return Away("DoJob", option);
        var s = _s.Story;
        if (s.Job is not { Blown: false } job) return Reply.No("There is no job going on.");
        var phase = job.Def.Phases[job.Phase];
        if (option < 0 || option >= phase.Options.Length) return Reply.No("That is not part of the plan.");
        var o = phase.Options[option];
        if (_rng.Chance(JobChance(option)))
        {
            job.LastText = o.Works; job.Phase++;
        }
        else
        {
            job.LastText = o.Fails; job.Trouble++;
            if (job.Trouble < 3) job.Phase++; // it goes on, only warmer
        }
        Tell(0, Icon.Note, $"{Player(player).Name}: {o.Text}. {job.LastText}");
        if (job.Trouble >= 3 || job.Trouble == 2 && job.Phase >= job.Def.Phases.Length && job.Def.Phases.Length <= 2) { job.Blown = true; Tell(0, Icon.Eye, job.Def.Blown); return Reply.No(job.Def.Blown); }
        if (job.Phase < job.Def.Phases.Length) return Reply.Yes(job.LastText);
        double part = 1 - 0.25 * job.Trouble, cuts = 0;
        foreach (var c in s.Crew) { cuts += c.Who.Cut; c.Loyalty = Math.Min(100, c.Loyalty + 10); }
        decimal take = Tools.Say((double)job.Def.Take * part * (1 - cuts));
        var p = Player(job.Player);
        p.Boot += take; s.Earned += take;
        s.JobsDone.Add(job.Id); s.JobRest.Add(job.Id + "@" + _s.Evening);
        s.Job = null;
        Tell(0, Icon.Money, $"{job.Def.Done} Your share: {Tools.Money(take)}, straight into the boot.", take);
        StoryFact(p, "job:" + job.Id, 1);
        return Reply.Yes(job.Def.Done);
    }

    /// <summary>
    /// After a blown job: somebody stays behind so that the others get away. A member of the crew by id, or "" for yourself, and then
    /// you will be sitting on the chair with a history.
    /// </summary>
    public Reply LeaveBehind(int player, string contact)
    {
        if (Far is not null) return Away("LeaveBehind", contact);
        var s = _s.Story;
        if (s.Job is not { Blown: true } job) return Reply.No("Nobody has to stay.");
        s.JobRest.Add(job.Id + "@" + _s.Evening);
        s.Job = null;
        if (contact.Length == 0)
        {
            foreach (var c in s.Crew) c.Loyalty = Math.Min(100, c.Loyalty + 20);
            var p = Player(job.Player);
            if (p.Gone || _s.Temper == HouseTemper.Quiet) return Reply.Yes("You stay. By the time they have found the light switch, there is nobody there. Your crew will tell this story for you.");
            Catch(p);
            return Reply.Yes("You stay. The others look back once. They will remember that.");
        }
        var m = s.Crew.Find(x => x.Id == contact);
        if (m is null) return Reply.No("Nobody of that name is here.");
        m.HeldUntil = _s.Evening + 2; m.Loyalty -= 25;
        foreach (var c in s.Crew) if (c != m) c.Loyalty -= 8;
        return Reply.Yes($"{m.Who.Name} says: \"It is all right.\" It is not all right, and everybody in the car knows it.");
    }

    // ---- Mr. Sunday's table ----

    private static readonly string[] HonestTells = ["He turns his ring.", "He looks at the ceiling, as if it had asked something.", "He breathes in, slowly.", "He moves his glass one centimetre.", "Nothing moves in his face at all.", "He almost smiles."];
    private const string LyingTell = "His left ear moves.";

    public Reply SitAtBossTable(int player)
    {
        if (Far is not null) return Away("BossSit");
        var s = _s.Story;
        if (Chapter?.Id != "table" || s.Way < 0 || PaymentDue > 0) return Reply.No("There is no chair for you at that table. Not yet.");
        if (s.Table is not null) return Reply.No("You are sitting at it.");
        s.Table = new BossTable { Player = player };
        Deal(s.Table);
        return Reply.Yes("He shuffles himself. He does it badly, and enjoys it. You have ten chips. He has sixteen. \"It is my table,\" he says. \"It costs one chip, every third hand. The felt remembers people.\"");
    }

    private void Deal(BossTable t)
    {
        t.Hand++;
        var deck = new Deck();
        deck.Shuffle(_rng);
        t.Yours = []; t.His = []; // HisShown stays: it belongs to the hand before, and the app shows it now
        for (int i = 0; i < 5; i++) { t.Yours.Add(BossTable.CodeOf(deck.Deal())); t.His.Add(BossTable.CodeOf(deck.Deal())); }
        t.HisOpenCard = t.His[0];
        var v = Value(t.His);
        bool strong = v.Category > HandCategory.OnePair || v.Category == HandCategory.OnePair && v.Tiebreak[0] >= 9;
        bool bluff = !strong && _rng.Chance(0.42);
        // Now and then he lets a good hand sleep. You would, too, if it were your table.
        t.HeRaised = strong && !_rng.Chance(0.4) || bluff;
        t.Tell = _rng.Chance(bluff ? 0.88 : 0.08) ? LyingTell : _rng.Pick(HonestTells);
    }

    private static HandValue Value(List<int> cards) { var l = new List<Card>(); foreach (int c in cards) l.Add(BossTable.CardOf(c)); return HandEvaluator.Evaluate(l); }

    /// <summary>One hand: ante 1 chip each. He has raised by 2 or not. "fold" gives up the ante; "call" shows the cards; "raise" puts 2 more
    /// on top, and he folds when he was lying (mostly) or when he had nothing.</summary>
    public Reply PlayBossHand(int player, string move)
    {
        if (Far is not null) return Away("BossHand", move);
        var s = _s.Story;
        if (s.Table is not { } t || t.Player != player) return Reply.No("You are not sitting there.");
        int pot = t.HeRaised ? 3 : 1; t.HisShown = [];
        var his = Value(t.His);
        string text;
        int win; // chips that change sides, from him to you
        if (move == "leg")
        {
            // SPOILER: whoever knows how the leg was really broken may say so, once.
            var p = Player(player);
            if (!p.Knows("leg_story") || p.Knows("leg_said")) return Reply.No("What about it?");
            p.Facts.Add("leg_said");
            win = pot + 2; text = "\"How is the horse?\" you ask. \"The wooden one.\" He puts his cards down, open, and looks at the wall for a while. \"Lucky,\" he says. \"It was called Lucky.\"";
        }
        else if (move == "fold") { win = -1; text = "You fold. He collects one chip as if it were a crumb."; }
        else
        {
            bool raise = move == "raise";
            bool weak = his.Category == HandCategory.HighCard || his.Category == HandCategory.OnePair && his.Tiebreak[0] < 7;
            if (raise && weak && _rng.Chance(t.HeRaised ? 0.75 : 0.3)) { win = pot; text = "He lays his cards face down, very straight. \"Take it.\""; }
            else
            {
                if (raise) pot += 2;
                t.HisShown = [.. t.His];
                int cmp = Value(t.Yours).CompareTo(his);
                win = cmp > 0 ? pot : cmp < 0 ? -pot : 0;
                text = (cmp > 0 ? "Your cards are better." : cmp < 0 ? "His cards are better." : "The same cards. He dislikes that more than losing.") + $" He had {Words(his)}.";
            }
        }
        win = Math.Max(-t.YourChips, Math.Min(t.HisChips, win));
        t.YourChips += win; t.HisChips -= win;
        if (t.Hand % 3 == 0 && t.HisChips > 0 && t.YourChips > 0) { t.YourChips--; t.HisChips++; text += " One chip for the use of the table."; }
        t.LastText = text;
        if (t.YourChips <= 0)
        {
            s.Table = null;
            int at = s.Keys.IndexOf("pay"); if (at >= 0) s.Values[at] = 2500; // the next chair costs half
            text += " Your last chip goes. \"Come again,\" says Mr. Sunday. \"I mean it. Hardly anybody does.\"";
            Tell(player, Icon.Dice, text);
            return Reply.No(text);
        }
        if (t.HisChips <= 0)
        {
            s.Table = null;
            Player(player).Boot += 10000;
            Tell(player, Icon.Dice, text + " He has no chips left. He looks for one in his pocket, from habit.", 10000);
            StoryFact(Player(player), "boss", 1);
            return Reply.Yes(text);
        }
        Tell(player, Icon.Dice, text);
        Deal(t);
        return Reply.Yes(text);
    }

    private static string Words(HandValue v) => v.Category switch
    {
        HandCategory.HighCard => "nothing, and a high opinion of it", HandCategory.OnePair => "a pair", HandCategory.TwoPair => "two pairs", HandCategory.ThreeOfAKind => "three of a kind",
        HandCategory.Straight => "a straight", HandCategory.Flush => "a flush", HandCategory.FullHouse => "a full house", _ => "something that one frames",
    };

    // ---- The end ----

    /// <summary>The endings that are open once the last chapter is done.</summary>
    public IReadOnlyList<(string Id, string Name)> EndingsOpen
    {
        get
        {
            var list = new List<(string, string)>();
            if (_s.Story is { On: true, Finished: false } s)
                foreach (var e in StoryBook.Endings)
                    if (e.Needs.StartsWith("quest:", StringComparison.Ordinal) ? _s.FloorsOn && Of(e.Needs.Substring(6)) is { Done: true }
                        : s.Chapter >= StoryBook.Chapters.Count && (e.Needs.Length == 0 || _s.Players.Exists(p => p.Knows(e.Needs)))) list.Add((e.Id, e.Name));
            return list;
        }
    }

    /// <summary>Chooses the ending. "chair" also opens the other side: pass it on to <see cref="FamilyGame.New"/>.</summary>
    public Reply ChooseEnding(int player, string id)
    {
        if (Far is not null) return Away("Ending");
        foreach (var (open, _) in EndingsOpen)
            if (open == id)
                foreach (var e in StoryBook.Endings)
                    if (e.Id == id)
                    {
                        _s.Story.Ending = id; _s.Story.Finished = true;
                        if (id == "giveback") Player(player).Boot = Math.Max(0, Player(player).Boot - 40000);
                        Tell(0, Icon.Star, e.Text);
                        return Reply.Yes(e.Text);
                    }
        return Reply.No("That door is not open.");
    }
}
