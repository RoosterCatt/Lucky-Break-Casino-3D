namespace Casino.Manager;

// The tales themselves, part 2.
public sealed partial class ManagerGame
{
    private string LostChild(Story s, int pick)
    {
        switch (s.Step)
        {
            case 0 when pick < 0:
                Show(IncidentKind.LostChild, IncidentPlace.Door, 60, "A child with a yellow rucksack");
                return Card(s, "At the front door", "A child with a yellow rucksack stands at the front door and asks politely whether somebody inside is winning yet. It knows the rules and stays on the mat.",
                    O("Hot chocolate, and find the family ($5)", "The right thing. Somebody at a table will turn red."),
                    O("Let the staff at the door keep it company", "The child is fine. Work at the door is not."),
                    O("Call the police", "They will find the family, and look around on the way.", 0, 1));
            case 0:
            {
                EndIncident(IncidentKind.LostChild);
                if (pick == 1) { CheerAll(3); Home(FindGuest(s.GuestId), "It is that late? Oh no."); return $"It beats two of your people at draughts. Then {s.Name} comes running."; }
                if (pick == 2) { Home(FindGuest(s.GuestId), "You could have just told me."); Days(s, 3, 3); return $"The officer finds {s.Name} at {At(s.PlotId)} in four minutes. Nobody is proud."; }
                Spend(EntryKind.Comps, 5);
                Soon(s, 1, 20);
                return "With cream. The child says your house smells like grandfather's coat.";
            }
            case 1 when pick < 0:
                if (FindGuest(s.GuestId) is { } here && here.State is not (GuestState.Leaving or GuestState.ThrownOut)) here.Thought = "I only wanted ten minutes.";
                else s.GuestId = 0;
                return Card(s, "Ten minutes", $"It is {s.Name}, who only wanted to stay ten minutes, and that was hours ago. The rent went into the game as well.",
                    O("A taxi and part of the money back ($80)", "It costs you a little. You will sleep well."),
                    O("A taxi, and no more play this month ($20)", "Hard and fair. The town would agree."),
                    O("It is not your business", "By law, it is not."));
            case 1:
            {
                var g = FindGuest(s.GuestId);
                if (pick < 2) Spend(EntryKind.Comps, pick == 0 ? 80 : 20);
                if (g is not null) Feel(g, MoodReason.Service, pick == 0 ? 25 : pick == 1 ? 5 : -5);
                Home(g, pick == 0 ? "I do not know what to say." : "Come on, we are going home.");
                s.Choice = pick;
                Days(s, pick == 2 ? 3 : 2, 4);
                return pick switch { 0 => "The child shakes your hand. Very formal, with chocolate.", 1 => $"{s.Name} signs the list alone. That takes something.", _ => "The yellow rucksack goes down the steps, one at a time." };
            }
            case 2:
                Town(1.06, 3);
                ChangeStars(0.02);
                CheerAll(6);
                Tell(NewsKind.Guest, "A drawing has come by post: your casino, a very large cup of chocolate, and you, with three arms. It hangs in the staff room.");
                return "";
            default:
                Town(0.96, 2);
                Tell(NewsKind.Guest, "In the Evening Lantern there is a small story about a yellow rucksack. It does not name your house. It does not have to.");
                return "";
        }
    }

    private string HotMachine(Story s, int pick)
    {
        var p = Plot(s.PlotId!)!;
        switch (s.Step)
        {
            case 0 when pick < 0:
                Show(IncidentKind.HotMachine, IncidentPlace.Plot, 180, $"{NameOf(p)}: people touch it for luck", s.PlotId);
                return Card(s, "Hands on the glass", $"{NameOf(p)} has paid out {Money(-p.Today.Win)} more than it took today. People stand in line just to touch it.",
                    O("Put a spotlight on it", "The odds have not changed, and a winning machine is the best advert."),
                    O($"Switch it off and have it checked ({Money(s.Amount)})", "Safe and dull. The line will boo."),
                    O("Leave it alone", "In the long run it takes everything back. The run may be long."));
            case 0:
                if (pick == 1)
                {
                    Spend(EntryKind.Repairs, s.Amount);
                    StopGame(p.Id, "Being checked", 120);
                    EndIncident(IncidentKind.HotMachine);
                    MoodOfAll(MoodReason.Trouble, -1);
                    return "Two hours, nine screws, and nothing wrong. It was simply in a good mood.";
                }
                if (pick == 0) { MoodOfAll(MoodReason.Fun, 3); Town(1.06, 2); }
                Days(s, 1, 1);
                return pick == 0 ? "Somebody has already lit a candle in front of it." : "You walk past it and nod, one professional to another.";
            case 1 when pick < 0:
                NewPerson(s);
                s.Amount = Fit(90);
                return Card(s, "Just the stool", $"{s.Name} offers you {Money(s.Amount)} for the stool in front of {NameOf(p)}. Not the machine, just the stool.",
                    O("Sold", "You have eleven more like it in the cellar."),
                    O("Rent it out by the hour", "Half the money, twice the quarrels, and a very good story."),
                    O("The stool stays", "The stool is part of the family now."));
            default:
                if (pick == 2) return $"{s.Name} bows to the stool and leaves.";
                Earn(pick == 0 ? s.Amount : Math.Round(s.Amount / 2));
                if (pick == 1) { MoodOfAll(MoodReason.Fun, 2); return "There is a list, there is a referee, there is a man who sells cushions."; }
                return $"{s.Name} carries it out in both arms, like a bride.";
        }
    }

    private string FakeBill(Story s, int pick)
    {
        switch (s.Step)
        {
            case 0 when pick < 0:
                return Card(s, "A beautiful fifty", "The clerk holds a fifty against the light. It is false, and it is beautiful work: the president looks rested.",
                    O("Tear it up ($50)", "You lose fifty dollars and a small work of art."),
                    O("Give it to the next winner", "It is only fifty. It is also a crime.", 1, 2),
                    O("Take it to the police ($50)", "The right thing. They will be grateful, in their way.", -1, -2));
            case 0:
                if (pick != 1) Spend(EntryKind.FinesAndTrouble, 50);
                s.Choice = pick;
                Days(s, 1, 2);
                return pick switch { 0 => "The clerk keeps one half, for study.", 1 => "It goes across the counter with a smile. Not yours.", _ => "The officer holds it against the light and says \"oh\"." };
            case 1 when pick < 0:
                NewPerson(s);
                if (Visit(s.Name, s.Look, Archetype.Retiree, "I do hope the paper was right.") is { } artist) s.GuestId = artist.Id;
                s.Amount = Fit(120);
                return Card(s, "The artist", $"{s.Name}, a retired art teacher, is here and admits it at once. The bills paid for the roof of an animal home, and the president's smile took nine days.",
                    O($"Order a portrait of yourself ({Money(s.Amount)})", "Honest work for gifted hands. The hall gets a picture."),
                    O("Introduce the artist to the Boss", "The family has been looking for such hands.", 3, 2),
                    O("Say: never again, and mean it", "An old teacher knows that tone."));
            default:
            {
                var g = FindGuest(s.GuestId);
                if (g is not null) Feel(g, MoodReason.Service, pick == 0 ? 20 : 5);
                if (pick == 0) { Spend(EntryKind.Upkeep, s.Amount); ChangeStars(0.03); Town(1.05, 2); return "It hangs in the foyer. From close up one sees the watermark."; }
                Home(g, pick == 1 ? "A car? For me? How kind." : "Never again. I promise. Almost.");
                if (pick == 1) { decimal thanks = Fit(140); Earn(thanks); return $"A long car, a polite driver, and an envelope with {Money(thanks)} for you. You check it against the light. It is real."; }
                return "The animal home gets a real cheque a week later. Nobody asks from whom.";
            }
        }
    }

    private string BankManager(Story s, int pick)
    {
        var f = _s.Finance;
        switch (s.Step)
        {
            case 0 when pick < 0:
                Show(IncidentKind.VipGuest, IncidentPlace.Door, 180, "Mrs. Dunmore from the bank", guests: [s.GuestId]);
                return Card(s, "Mrs. Dunmore", $"Mrs. Dunmore from your bank, the one with your {Money(f.Loan)}, has come in with a small purse and a large hat. She says she is only here to learn.",
                    O($"Dinner and a personal tour ({Money(s.Amount)})", "Bankers have hearts. Some of them show it in the interest."),
                    O("Have a photo taken, just for the album", "She will be very polite from now on, or very angry.", 1, 1),
                    O("Treat her like everybody else", "She may respect that. She may lose her hat."));
            case 0:
                if (pick == 0) Spend(EntryKind.Comps, s.Amount);
                if (FindGuest(s.GuestId) is { } her) Feel(her, MoodReason.Service, pick == 0 ? 20 : pick == 1 ? -15 : 0);
                s.Choice = pick;
                Days(s, 1, 1);
                return pick switch { 0 => "She asks good questions, and bets on black.", 1 => "Click. She holds the hat a second too late.", _ => "She waits for a seat like a grown-up." };
            default:
                if (pick < 0)
                {
                    bool well = s.Truth < (s.Choice == 0 ? 0.75 : s.Choice == 1 ? 0.5 : 0.35);
                    if (!well && s.Choice != 1) { Tell(NewsKind.Money, "The bank writes: \"Our manager enjoyed the evening. Your rate stays as it is.\" The word \"enjoyed\" is underlined."); return ""; }
                    (s.Choice, s.Amount) = (well ? 1 : 0, Fit(120));
                    return well
                        ? Card(s, "A call from the bank", "Mrs. Dunmore calls and has found a mistake in your favour. You may have a lower rate, or a gift for new customers, though you are not one.",
                            O("The lower rate", "A little less interest every night, for as long as you owe."),
                            O($"The gift ({Money(s.Amount)})", "Money now. The bank likes people who take money now."),
                            O("A toaster", "Every bank has toasters."))
                        : Card(s, "A call from the bank", "Mrs. Dunmore calls. She has thought about the photo, and about your interest rate, in this order.",
                            O("Send her the photo and the negative", "Peace. The rate stays where it is."),
                            O("Send her a copy, in a nice frame", "The family would do that. The rate may go up all the same.", 2, 1),
                            O("What photo?", "She will not be fooled, but she likes the tone."));
                }
                if (s.Choice == 1)
                {
                    if (pick == 0) { f.LoanRate = Math.Max(0.002m, f.LoanRate - 0.0005m); return "Two signatures and a cup of weak coffee."; }
                    if (pick == 1) { Earn(s.Amount); return "It comes with a calendar full of kittens."; }
                    CheerAll(5);
                    return "The staff room has toast now. You would not believe the difference.";
                }
                if (pick == 1 && s.Truth < 0.8) { f.LoanRate = Math.Min(0.006m, f.LoanRate + 0.0005m); return "The frame comes back. The new rate comes with it."; }
                return pick == 0 ? "\"Thank you\", she says. \"It is not a good photo of either of us.\"" : "There is a pause, then something like a laugh.";
        }
    }

    private string CardSystem(Story s, int pick)
    {
        switch (s.Step)
        {
            case 0 when pick < 0:
                Show(IncidentKind.NameMixUp, IncidentPlace.Cage, 120, "Everybody is called Brenda");
                return Card(s, "Good evening, Brenda", "The guest card system has crashed and calls everybody Brenda. The high rollers are Brenda, the cleaner is Brenda, you are Brenda.",
                    O("Paper and pencils until it works", "Slow, but it works, and the staff complains in full sentences."),
                    O("Free drinks for all Brendas ($2 a guest)", "The room will love it. Word gets around."),
                    O("Pull the plug and put it back", "Everything dark for ten minutes. Then it knows your name again."));
            case 0:
                if (pick == 0) { CheerAll(-2); return "Somebody finds a pencil sharpener from the war. It is passed around like a jewel."; }
                if (pick == 2) { _s.BlackoutMinutes = 10; EndIncident(IncidentKind.NameMixUp); return "Click. In the dark a voice says: \"Brenda?\""; }
                Spend(EntryKind.Comps, 2 * _s.Guests.Count);
                foreach (var g in _s.Guests) g.Thirst = Math.Min(g.Thirst, 15);
                MoodOfAll(MoodReason.Drinks, 5);
                Days(s, 1, 1);
                return $"{_s.Guests.Count} people lift a glass to Brenda.";
            case 1 when pick < 0:
                s.Number = 7;
                for (int i = 0; i < s.Number; i++) if (Visit($"Brenda {(char)('A' + _rng.Next(0, 26))}.", _rng.Next(1, int.MaxValue), i % 2 == 0 ? Archetype.Tourist : Archetype.Retiree, "I heard there is a drink for me.") is { } b) b.Thirst = 60;
                Show(IncidentKind.NameMixUp, IncidentPlace.Bar, 120, "Seven people called Brenda");
                return Card(s, "The real ones", $"{s.Number} people stand at the bar with their papers in hand. Every one of them is really called Brenda.",
                    O("A round for the Brendas ($30)", "A promise is a promise, even one made by a computer."),
                    O("Make it Brenda Day, every year ($90)", "Posters, a cake, a small crown. Cheap for what it brings."),
                    O("Explain about the computer", "Seven Brendas, one explanation. Good luck."));
            default:
                if (pick == 2) { MoodOfAll(MoodReason.Trouble, -1.5); return "The first Brenda nods, the second asks a question, the seventh wants to speak to Brenda."; }
                Spend(pick == 0 ? EntryKind.Comps : EntryKind.Marketing, pick == 0 ? 30 : 90);
                foreach (var g in _s.Guests) if (g.Name.StartsWith("Brenda", StringComparison.Ordinal)) { g.Thirst = 5; Feel(g, MoodReason.Service, 15); }
                if (pick == 1) { Town(1.08, 3); return "The mayor's wife calls to ask what one has to do to be a Brenda."; }
                return "To Brenda. All of them.";
        }
    }

    private string Birthday(Story s, int pick)
    {
        switch (s.Step)
        {
            case 0 when pick < 0:
                Show(IncidentKind.Birthday, IncidentPlace.Plot, 120, $"{s.Name} turns {s.Number} today", s.PlotId, [s.GuestId]);
                return Card(s, "Nobody knows", $"{s.Name} at {At(s.PlotId)} turns {s.Number} today and has told nobody. Your clerk saw it on the card.",
                    O($"A cake, a candle, the whole staff ({Money(s.Amount)})", "It costs you a cake. It may be the only one."),
                    O("Sit down there for five minutes", "Free of charge. You will hear a story."),
                    O("If they say nothing, you say nothing", "Discreet. A little sad."));
            case 0:
            {
                var g = FindGuest(s.GuestId)!;
                if (pick == 2) return $"{s.Name} plays on, and hums something.";
                Feel(g, MoodReason.Service, pick == 0 ? 35 : 20);
                if (pick == 0) { Spend(EntryKind.Comps, s.Amount); MoodOfAll(MoodReason.Fun, 3); CheerAll(3); }
                if (pick == 0 || s.Truth < 0.6) Days(s, 1, 4);
                return pick == 0 ? $"The whole room sings, in four different keys. {s.Name} needs a moment." : $"You hear how {s.Name} danced here once, before the walls were moved.";
            }
            default:
                Visit(s.Name, s.Look, Archetype.Regular, "I brought something for the house.");
                ChangeStars(0.02);
                if (_s.Marks.Contains("key"))
                {
                    decimal tip = Fit(40);
                    Earn(tip);
                    Tell(NewsKind.Guest, $"{s.Name} is back with an envelope for the staff: {Money(tip)}, \"for the candles\".");
                }
                else
                {
                    _s.Marks.Add("key");
                    Tell(NewsKind.Guest, $"{s.Name} brings you a small brass key. \"I found it here in 1961. It fits nothing, but it wants to come home.\"");
                }
                return "";
        }
    }

    private string AnonymousLetter(Story s, int pick)
    {
        switch (s.Step)
        {
            case 0 when pick < 0:
                return Card(s, "A letter without a name", "On your desk lies a letter, glued together from newspaper: \"Do not trust the one who smiles.\" In this house everybody is paid to smile.",
                    O("Put it into the drawer", "If it matters, there will be another one."),
                    O($"Have the glue looked at ({Money(s.Amount)})", "The family knows a man for glue. You may be a step ahead.", 1),
                    O("Forbid smiling for tonight", "Safe is safe. The guests may wonder."));
            case 0:
                if (pick == 1) { Spend(EntryKind.FinesAndTrouble, s.Amount); s.Choice = 1; }
                if (pick == 2) { MoodOfAll(MoodReason.Service, -2); CheerAll(2); }
                Days(s, 1, 2);
                return pick switch { 0 => "The drawer is quite full of such things.", 1 => "\"Children's glue\", says the man for glue. \"With glitter.\"", _ => "It is like being served by a museum. The staff has never laughed so much, later." };
            case 1 when pick < 0:
                return Card(s, "The second letter", $"\"Tonight. The back door. Come alone.\" {(s.Choice == 1 ? "There is glitter on this one too." : "The S is from a shoe advert.")}",
                    O("Go there alone", "Brave. It could be anything, and it will be something."),
                    O("Go there with company", HasOnDuty(StaffRole.Guard) ? "Your guard is bigger than most surprises." : "You have no guard. You take the bartender and a mop."),
                    O("Stay where you are", "Then you will never know. Perhaps that is better."));
            default:
            {
                if (pick == 2) { if (s.Truth < 0.55) { CheerAll(-3); return "Next morning there is half a cake in the staff room. Nobody explains it."; } return "The night passes. Somebody has moved the bins."; }
                if (s.Truth < 0.55)
                {
                    CheerAll(8);
                    return $"The door opens, and there stands your whole staff with a cake. {s.Name} had the idea, and glitter up to the elbows.";
                }
                if (s.Truth < 0.8)
                {
                    decimal back = Fit(150);
                    Earn(back);
                    return $"The drinks driver is loading your bottles, in the wrong direction. He pays {Money(back)} and leaves the bottles, too.";
                }
                if (pick == 1) return "Two shadows see you coming and remember another appointment.";
                decimal gone = Fit(110);
                Spend(EntryKind.FinesAndTrouble, gone);
                return $"Nobody there. At the front, meanwhile, {Money(gone)} walks out of the tip jar. Neat work.";
            }
        }
    }

    private string HouseCat(Story s, int pick)
    {
        switch (s.Step)
        {
            case 0 when pick < 0:
                Show(IncidentKind.Cat, IncidentPlace.Plot, 8 * Catalog.DayMinutes, "A grey cat called Zero", s.PlotId, lasting: true);
                return Card(s, "Zero", $"A grey cat has moved in under {At(s.PlotId)}, where the floor is warm. The dealer already calls it Zero.",
                    O("It stays ($30 for food and a basket)", "Guests smile, staff smile. Inspectors less."),
                    O("Find it a home", "Somebody in the staff room is already raising a hand."),
                    O("It is a casino, not a farm", "The cat will not write a letter. Others might."));
            case 0:
                if (pick == 0)
                {
                    Spend(EntryKind.Upkeep, s.Amount);
                    _s.Marks.Add("cat");
                    MoodOfAll(MoodReason.Comfort, 2);
                    CheerAll(4);
                    Days(s, 1, 2);
                    return "Zero looks at the basket, then at you, and goes back under the table.";
                }
                EndIncident(IncidentKind.Cat);
                CheerAll(pick == 1 ? 4 : -5);
                return pick == 1 ? "Zero leaves in a hat box. Three people wave." : "Zero crosses the hall slowly, tail up, like somebody who will buy the place one day.";
            case 1 when pick < 0:
            {
                bool wheel = Plot(s.PlotId!)!.Kind == GameKind.Roulette;
                return Card(s, "The cat has a system", wheel ? $"Zero now sleeps on the red field of {At(s.PlotId)}. Everybody bets on red, and nobody dares to move the cat."
                        : $"Zero now sits on the felt of {At(s.PlotId)} and looks at the cards. The guests bet when the tail moves.",
                    O("Never disturb a working cat", "The odds do not care about cats. The guests do."),
                    O("Print it on the chips ($100)", "Zero gets famous. Fame is not always restful."),
                    O("Off the table", "Rules are rules. You will need gloves."));
            }
            case 1:
                if (pick == 1) { Spend(EntryKind.Marketing, 100); Town(1.09, 3); }
                if (pick == 0) MoodOfAll(MoodReason.Fun, 3);
                if (pick == 2) MoodOfAll(MoodReason.Fun, -1);
                Days(s, s.Truth < 0.6 ? 2 : 3, 4);
                return pick switch { 0 => "Red comes, black comes. The cat stays.", 1 => "The sculptor needs eleven tries for the left ear.", _ => "You have a scratch, and no friends for an hour." };
            case 2 when pick < 0:
                Show(IncidentKind.Kittens, IncidentPlace.Bar, 3 * Catalog.DayMinutes, "Five kittens in a drawer", lasting: true);
                s.Amount = Fit(130);
                return Card(s, "Five more", "Zero was a mother all along: five kittens lie in the drawer with the spare cards. The bartender serves around them.",
                    O("One for each who asks nicely", "Five of your people go home very happy."),
                    O("A raffle for the animal home", "The town will like it, and the drawer gets free."),
                    O("Sell them as lucky cats", $"About {Money(s.Amount)}. Even the family finds that cold.", -1));
            case 2:
                EndIncident(IncidentKind.Kittens);
                _s.Marks.Remove("cat");
                EndIncident(IncidentKind.Cat);
                if (pick == 0) { CheerAll(8); return "One is called Jackpot, one Black, one Red, one Croupier, and one Steve. Zero moves in with the bartender."; }
                if (pick == 1) { ChangeStars(0.04); return "The winner is a very large man who cries. Zero goes along to look after him."; }
                Earn(s.Amount);
                CheerAll(-6);
                return "Five boxes, five receipts. Zero is gone the next morning.";
            default:
                EndIncident(IncidentKind.Cat);
                _s.Marks.Remove("cat");
                Tell(NewsKind.Info, "Zero has not come tonight. The street says there is a new cat at the Golden Goose, and that it sits on black. Some guests move with it, some say: good riddance to a bad system.");
                CheerAll(-2);
                return "";
        }
    }

    private string GhostRumour(Story s, int pick)
    {
        var witness = FindStaff(s.StaffId)!;
        switch (s.Step)
        {
            case 0 when pick < 0:
                Show(IncidentKind.Ghost, IncidentPlace.Plot, 45, "Somebody in a white suit, or nobody", s.PlotId);
                return Card(s, "The white suit", $"{s.Name} has seen a figure in a white suit walk past {At(s.PlotId)} and through a wall. It left a tip.",
                    O("Midnight tours, with candles ($80)", "People pay to be afraid. Some of them play afterwards."),
                    O($"Give {s.Name} the evening off", "Kind. It does not explain the tip."),
                    O("There are no ghosts", "And if there are, they do not work here."));
            case 0:
                if (pick == 0) { Spend(EntryKind.Marketing, 80); Town(1.1, 2); }
                Cheer(witness, pick == 1 ? 12 : pick == 2 ? -6 : 3);
                Days(s, 1, 2);
                return pick switch { 0 => "The guide has never seen a ghost, but he was once married, he says.", 1 => $"{s.Name} takes the tip along. It is real money, from 1961.", _ => "At that moment a door closes, somewhere." };
            case 1 when pick < 0:
                Show(IncidentKind.Ghost, IncidentPlace.Bar, 60, "Somebody in a white suit, or nobody");
                return Card(s, "It is hungry", "Now things are missing from the kitchen: a roast chicken, two pillows and the crossword. A ghost that does crosswords is a new one, even here.",
                    O("Leave out a plate and a pencil", "Kindness catches more than a trap does."),
                    O("Wait for it in the dark", HasOnDuty(StaffRole.Guard) ? "You and your guard. One of you is not afraid." : "You, a torch and a bad feeling.", 1),
                    O("Lock the kitchen", "The chicken is safe. The mystery too."));
            case 1:
                if (pick == 2) { if (s.Truth < 0.5) Days(s, 3, 3); return "That night somebody finishes the crossword on the locked door."; }
                Soon(s, 2, 120);
                return pick == 0 ? "You leave out soup, a pencil and an easy one for nine across." : "It is very dark. Something sneezes.";
            case 2 when pick < 0:
                NewPerson(s);
                return Card(s, "Eleven days", $"The ghost is {s.Name}, who has lived behind the stage for eleven days, in the only suit that was left. The breakfast is poor, {s.Name} says, but the music is good.",
                    O("Offer a job and a proper bed", "Knows every corner of the house by now. Wages as usual."),
                    O("Say goodbye, with a coat and $50", "Fair to everybody."),
                    O("Outside, now", "It is a cold night for a white suit."));
            case 2:
                EndIncident(IncidentKind.Ghost);
                if (pick == 0) { Join(s.Name, s.Look, StaffRole.Cleaner, 3); CheerAll(3); return $"{s.Name} starts at once, and still walks very quietly."; }
                if (pick == 1) { Spend(EntryKind.Comps, 50); return $"{s.Name} bows, and this time uses the door."; }
                CheerAll(-4);
                ChangeStars(-0.01);
                return "Nobody says anything. That is the worst part.";
            default:
                Tell(NewsKind.Info, "Behind the stage they have found two pillows, chicken bones and forty finished crosswords. The white suit is hanging there, ironed.");
                return "";
        }
    }

    private string StrikeThreat(Story s, int pick)
    {
        switch (s.Step)
        {
            case 0 when pick < 0:
                return Card(s, "The list", $"{s.Name} reads you a list from the staff: a new coffee machine, chairs with four legs, and less singing from you. The singing is underlined.",
                    O("The coffee machine, and you sing less ($150)", "They wanted three things and hoped for one."),
                    O($"Sign the whole list ({Money(s.Amount)})", "Happy people for weeks. They will write longer lists.", -1),
                    O("No lists", "The family approves. Your staff will think of something.", 1));
            case 0:
                if (pick == 2) { CheerAll(-6); Days(s, 1, 1); return "They fold the list very carefully."; }
                Spend(EntryKind.Wages, pick == 0 ? 150 : s.Amount);
                CheerAll(pick == 0 ? 8 : 15);
                return pick == 0 ? "The machine makes a noise like a small train. Everybody loves it." : "Even the chairs look grateful. You hum, very quietly, at home.";
            case 1 when pick < 0:
                Show(IncidentKind.Strike, IncidentPlace.Bar, 90, "The dealers sit at the bar, arms crossed");
                foreach (var m in _s.Staff) if (m is { Role: StaffRole.Dealer, State: StaffState.Working }) m.Energy = Math.Min(m.Energy, 8);
                AssignDealers();
                return Card(s, "Arms crossed", "All dealers have sat down at the bar at the same moment, each wearing one black sock on the hand. The tables stand still.",
                    O($"Sit down with them and talk ({Money(s.Amount)})", "It costs what the list cost. They start again at once."),
                    O("Deal the cards yourself", "You drop some, you pay a wrong hand or two. They cannot look at it for long.", 1),
                    O("Wait", "In an hour they need a rest from resting. The guests need one from you."));
            default:
                if (pick == 2) { MoodOfAll(MoodReason.Waiting, -4); CheerAll(-3); return "An hour is long when a whole crew whistles."; }
                EndIncident(IncidentKind.Strike);
                foreach (var m in _s.Staff) if (m.Role == StaffRole.Dealer) { m.Energy = Math.Max(m.Energy, 55); if (m.State == StaffState.Break) m.State = StaffState.Idle; }
                AssignDealers();
                if (pick == 0) { Spend(EntryKind.Wages, s.Amount); CheerAll(16); return "Socks off, cards out. You did not sing once."; }
                decimal wrong = Fit(110);
                Spend(EntryKind.FinesAndTrouble, wrong);
                CheerAll(5);
                MoodOfAll(MoodReason.Fun, 3);
                return $"After {Money(wrong)} in wrong payouts they push you out of the chair, laughing.";
        }
    }

    private string LotteryTicket(Story s, int pick)
    {
        var finder = FindStaff(s.StaffId)!;
        switch (s.Step)
        {
            case 0 when pick < 0:
                Show(IncidentKind.FoundTicket, IncidentPlace.Plot, 60, $"{s.Name} with a ticket in a rubber glove", s.PlotId, staff: [s.StaffId]);
                return Card(s, "Under the table", $"{s.Name} has found a lottery ticket under {At(s.PlotId)} and checked the numbers twice. It is worth {Money(s.Amount)}.",
                    O("Look for the owner", "The town will hear of it, and so will everybody who ever lost anything."),
                    O($"Half for you, half for {s.Name}", "A happy cleaner, a full pocket, and perhaps a visitor later.", 1, 1),
                    O("It lay in your house, so it is yours", $"{s.Name} saw you take it.", 1, 1));
            case 0:
                if (pick == 0) { Days(s, 1, 1); return "You put a sign on the door: found, one piece of paper."; }
                Earn(pick == 1 ? Math.Round(s.Amount / 2) : s.Amount);
                Cheer(finder, pick == 1 ? 25 : -25);
                if (s.Truth < 0.6) Days(s, 2, 2);
                return pick == 1 ? $"{s.Name} sits down on the bucket and laughs for a while." : $"{s.Name} looks at the glove, then at you.";
            case 1 when pick < 0:
                NewPerson(s);
                s.Name2 = Names.Guest(_rng);
                return Card(s, "Two owners", $"{s.Name} and {s.Name2} both say the ticket is theirs, and both have tears in their eyes. One pair of eyes is very good at it.",
                    O("Tear it in half, one for each", "An old trick, about four thousand years old. Watch the faces."),
                    O("Ask for the numbers", "One time in two somebody has learned them by heart, from your sign."),
                    O("Throw a coin", "Fair, in a stupid way."));
            case 1:
            {
                bool right = pick == 0 || s.Truth < 0.5;
                if (!right) return $"{s.Name2} goes off with it, whistling. {s.Name} is still standing there when you close.";
                decimal thanks = Fit(70);
                Earn(thanks);
                ChangeStars(0.05);
                return pick == 0 ? $"\"Stop!\", cries {s.Name}. \"Then let the other one have it.\" So now you know, and get {Money(thanks)} as thanks." : $"It is {s.Name}'s. You get {Money(thanks)} and a hug you did not ask for.";
            }
            case 2 when pick < 0:
                NewPerson(s);
                s.Amount = Math.Round(Math.Min(s.Amount, Math.Max(100, _s.Finance.Cash * 0.06m)));
                return Card(s, "A photo of a ticket", $"{s.Name} is at the desk with a photo of the ticket, taken on your own bar. The question is asked very politely.",
                    O($"Pay it all back ({Money(s.Amount)})", "Expensive honesty, two days late."),
                    O("Offer half", "One time in two that is enough."),
                    O("What ticket?", "A photo is a photo. The Evening Lantern likes photos.", 1, 1));
            default:
                if (pick == 0 || pick == 1 && s.Truth < 0.3) { decimal paid = pick == 0 ? s.Amount : Math.Round(s.Amount / 2); Spend(EntryKind.FinesAndTrouble, paid); if (pick == 0) ChangeStars(0.02); return $"{Money(paid)}, a handshake, and a long look."; }
                Town(0.93, 2);
                ChangeStars(-0.03);
                return "The next day your bar is on page three. It is a good photo.";
        }
    }

    private string Magician(Story s, int pick)
    {
        switch (s.Step)
        {
            case 0 when pick < 0:
                Show(IncidentKind.Magician, IncidentPlace.Bar, 180, "The Great Marvo and a rabbit");
                return Card(s, "The Great Marvo", "The Great Marvo offers to perform at your bar tonight. His rabbit has already taken a room.",
                    O($"Book him ({Money(s.Amount)})", "The bar will be full. With magicians, count the spoons."),
                    O("He may play for drinks", "Cheap. A thirsty magician makes mistakes, some of them funny."),
                    O("Not in this house", "The rabbit leaves first."));
            case 0:
                if (pick == 2) { EndIncident(IncidentKind.Magician); return "He bows and is gone. So is your pen."; }
                if (pick == 0) Spend(EntryKind.Comps, s.Amount);
                MoodOfAll(MoodReason.Fun, pick == 0 ? 6 : s.Truth < 0.5 ? 4 : -1);
                Soon(s, 1, 60);
                return pick == 0 ? "He pulls eleven metres of scarf out of a high roller." : s.Truth < 0.5 ? "The third card is not theirs either. They love him." : "He saws a table in half. It was not part of the show.";
            case 1 when pick < 0:
                s.Amount = Fit(170);
                return Card(s, "The last trick", $"Marvo has made the tip box disappear, with {Money(s.Amount)} in it. He is now looking for it as well.",
                    O("Give him ten minutes", "Two times in three he remembers how it goes."),
                    O("Ask the rabbit", "It sounds silly. It has worked before."),
                    O("Lock the doors and count", "You find it for sure. The guests do not like locked doors."));
            default:
                EndIncident(IncidentKind.Magician);
                if (pick == 2) { MoodOfAll(MoodReason.Trouble, -3); return "It is in the piano. It has always been in the piano, says Marvo."; }
                if (pick == 1 ? s.Truth < 0.8 : _rng.Chance(0.67))
                {
                    MoodOfAll(MoodReason.Fun, 4);
                    if (pick == 1) { decimal more = Fit(60); Earn(more); return $"The rabbit is sitting on it. There is {Money(more)} more in it than before, and nobody wants to know why."; }
                    return "It comes out of your own jacket. The applause goes on and on.";
                }
                Spend(EntryKind.FinesAndTrouble, s.Amount);
                CheerAll(2);
                return $"It stays gone. You fill the box again with {Money(s.Amount)}, and Marvo writes to you every Christmas.";
        }
    }

    private string Nephew(Story s, int pick)
    {
        switch (s.Step)
        {
            case 0 when pick < 0:
                Show(IncidentKind.Nephew, IncidentPlace.Door, 60, $"{s.Name}, the Boss's nephew, with a whistle");
                return Card(s, "The nephew", $"The Boss has sent you his nephew {s.Name}, who is to learn the business. {s.Name} has brought a whistle.",
                    O("Teach him to deal", "One more dealer on the payroll, for better or worse.", 1),
                    O("Head of the Front Door", "An important title far away from the money.", 1),
                    O("Send him home with a kind letter", "Nobody has ever sent a nephew back. Not twice.", -3));
            case 0:
                EndIncident(IncidentKind.Nephew);
                if (pick == 2) return "The answer from the Boss is one word: \"Noted.\"";
                s.StaffId = Join($"{s.Name} (nephew)", s.Look, pick == 0 ? StaffRole.Dealer : StaffRole.Guard, 1).Id;
                Days(s, 1, 2);
                return pick == 0 ? "He holds the cards like a bird that might fly off." : "He salutes. Nobody showed him that.";
            case 1 when pick < 0:
                return Card(s, "The whistle", $"{s.Name} has blown his whistle at a high roller, at the piano and at you. The staff wants the whistle to have an accident.",
                    O("Let it fall into the ice machine", "Peace at last. He will look for it for days."),
                    O("Give him a bell instead", "You have clearly never thought about bells.", 1),
                    O("Let him whistle", "He is the Boss's nephew. Buy cotton wool.", 1));
            case 1:
                CheerAll(pick == 0 ? 6 : -3);
                MoodOfAll(pick == 0 ? MoodReason.Service : MoodReason.Noise, pick == 0 ? 1 : -1.5);
                s.Choice = pick;
                Days(s, 2, 4);
                return pick switch { 0 => "The next ice cube whistles in somebody's drink.", 1 => "Ding. Ding. Ding.", _ => "One gets used to it. No, one does not." };
            default:
                if (pick < 0)
                {
                    bool gifted = s.Truth < 0.6;
                    s.Amount = Fit(220);
                    if (!gifted) { RemoveStaff(FindStaff(s.StaffId)!); Tell(NewsKind.Staff, $"{s.Name} has found his calling and becomes a referee. The Boss sends flowers, the staff sends the whistle."); return ""; }
                    return Card(s, "Two and two", $"{s.Name} has read your books, for fun, and found {Money(s.Amount)} that a supplier charged twice. He asks if that was wrong of him.",
                        O("Shake his hand and give him a raise", "He may be the best thing the family ever sent you.", 1),
                        O("Tell the Boss how good he is", "The family will be proud. They may want him back.", 3),
                        O("Pocket it and say well done", "He will learn from that, too."));
                }
                Earn(s.Amount);
                var m = FindStaff(s.StaffId)!;
                if (pick == 0) { m.Wage = Math.Ceiling(m.Wage * 1.1m); m.Skill = Math.Min(5, m.Skill + 2); Cheer(m, 30); return $"{s.Name} goes red up to the ears. {Money(s.Amount)} comes back, with an apology."; }
                if (pick == 1) { RemoveStaff(m); CheerAll(2); return $"A car fetches {s.Name} to count bigger things. {Money(s.Amount)} stays with you."; }
                Cheer(m, -10);
                return $"{Money(s.Amount)}. {s.Name} writes something into a small book of his own.";
        }
    }

    private string FlowerVan(Story s, int pick)
    {
        switch (s.Step)
        {
            case 0 when pick < 0:
                Show(IncidentKind.FlowerVan, IncidentPlace.Outside, 2 * Catalog.DayMinutes, "A van: Happy Flowers", lasting: true);
                return Card(s, "Happy Flowers", "A van with \"Happy Flowers\" on its side has been parked across the street for two days. Nobody has seen a flower.",
                    O($"Order forty roses ({Money(s.Amount)})", "If they are florists, you get roses. If not, you get a good evening.", 2, -1),
                    O("Bring them coffee and cake ($15)", "It is a long shift in a small van. Manners cost little.", 0, -2),
                    O("Ignore it", "They have time. They have headphones, too.", 0, 1));
            case 0:
                s.Choice = pick;
                if (pick < 2) Spend(EntryKind.Comps, pick == 0 ? s.Amount : 15);
                Days(s, pick == 0 ? 1 : 2, 1);
                return pick switch { 0 => "A long silence inside the van. Then: \"What colour?\"", 1 => "A hand comes out, takes the tray, and says thank you.", _ => "The van does not move. It moves a little when you sing." };
            case 1 when pick < 0:
                Show(IncidentKind.Roses, IncidentPlace.Bar, 180, "Forty roses, tied with wire");
                return Card(s, "Forty roses", "The roses have come, carried by two men with very short hair who had to ask what a vase is. The bunch is tied with microphone cable.",
                    O("One rose for every table", "The house has not smelled this good for years."),
                    O("Give the cable back, rolled up nicely", "So that everybody knows that everybody knows.", 2, -1),
                    O("Send the roses to Dolly Drake", "Let her wonder. The van may wonder too.", 1));
            case 1:
                EndIncident(IncidentKind.FlowerVan);
                if (pick == 0) { MoodOfAll(MoodReason.Comfort, 5); return "By midnight every second guest has one behind the ear. The van is gone."; }
                if (pick == 1) { CheerAll(3); return "The two men look at the cable, at you, at the cable. The van leaves without lights."; }
                Town(1.04, 1);
                return "She sends back one white feather. The van now stands in front of the Golden Goose.";
            default:
                EndIncident(IncidentKind.FlowerVan);
                if (s.Choice == 1) Tell(NewsKind.Info, "The van is gone. On the kerb stands your tray, washed, with a note: \"The cake was very good. We were never here.\"");
                else
                {
                    s.Amount = Fit(70);
                    Spend(EntryKind.FinesAndTrouble, s.Amount);
                    Tell(NewsKind.Trouble, $"The van is gone. The next morning you get a fine of {Money(s.Amount)} for \"singing of a disturbing kind after midnight\". They were listening.");
                }
                return "";
        }
    }

    private string Goose(Story s, int pick)
    {
        bool cat = _s.Marks.Contains("cat");
        switch (s.Step)
        {
            case 0 when pick < 0:
                Show(IncidentKind.Goose, IncidentPlace.Plot, 240, "A goose with a golden ribbon", s.PlotId);
                return Card(s, "A visitor", $"A live goose with a golden ribbon walks through your hall and has just bitten a man at {At(s.PlotId)}. The ribbon says \"With love, D. Drake\".",
                    O("A salad and a private table ($20)", "A fed goose is a calm goose."),
                    O("Everybody after the goose!", cat ? "Loud, wild, and the cat has its own opinion." : "Loud, wild, and the goose is faster than it looks."),
                    O("Wait until it leaves", "Geese are not known for leaving."));
            case 0:
                if (pick == 0) { Spend(EntryKind.Comps, 20); MoodOfAll(MoodReason.Fun, 4); Soon(s, 1, 120); return "It eats, looks around, and sits down next to a retiree. Both seem pleased."; }
                if (pick == 1)
                {
                    EndIncident(IncidentKind.Goose);
                    MoodOfAll(MoodReason.Fun, 3);
                    if (cat) { ChangeStars(0.01); return "Zero crosses the hall, sits down in front of the goose and yawns. The goose asks for the exit."; }
                    Spend(EntryKind.Repairs, s.Amount);
                    return $"Six people, one goose, two lamps. {Money(s.Amount)} for the lamps, and the goose walks out by itself.";
                }
                MoodOfAll(MoodReason.Trouble, -3);
                Soon(s, 1, 150);
                return "It bites two more, then takes the best seat at the bar.";
            case 1 when pick < 0:
                s.Amount = Fit(60);
                return Card(s, "She wants it back", "Dolly Drake is on the phone and wants her goose back, it was a loan. The goose is asleep on a high roller's coat.",
                    O("Send it home in a taxi, with a bill for the salad", "Correct down to the lettuce.", 1),
                    O($"Ask for {Money(s.Amount)} ransom", "She would do the same. She did, once, with a pig.", 1, 1),
                    O("The goose has decided to stay", "The coat is lost anyway."));
            default:
                EndIncident(IncidentKind.Goose);
                if (pick == 0) { Earn(20); ChangeStars(0.01); return "The driver says it was his quietest fare this week."; }
                if (pick == 1) { if (s.Truth < 0.67) { Earn(s.Amount); return $"She pays {Money(s.Amount)}, in an envelope full of feathers."; } return "\"Keep it\", she says. In the morning it is gone, and so is the coat."; }
                Town(1.04, 2);
                Spend(EntryKind.Upkeep, 20);
                return "It guards the car park now. Nobody has parked badly since.";
        }
    }

    private string Poaching(Story s, int pick)
    {
        var m = FindStaff(s.StaffId)!;
        switch (s.Step)
        {
            case 0 when pick < 0:
                return Card(s, "An offer from next door", $"The Golden Goose offers {s.Name} more pay and a parking place. {s.Name} tells you before you hear it from somebody else.",
                    O($"Pay {Money(s.Amount)} a day from now on", "One good person kept. Parking not included."),
                    O($"Let {s.Name} go there for a while, and listen", "Dolly Drake pays the wages, you get the gossip.", 2),
                    O("Reward the honesty with a handshake", "Some stay for a handshake. More than you think, fewer than you hope."));
            case 0:
                if (pick == 0) { m.Wage = Math.Max(m.Wage, s.Amount); Cheer(m, 18); return $"{s.Name} tears up the letter and asks where to park."; }
                if (pick == 1)
                {
                    s.Number = m.Skill;
                    s.Choice = (int)m.Role;
                    s.StaffId = 0;
                    RemoveStaff(m);
                    Days(s, 1, 3);
                    return $"{s.Name} leaves with a box, loud words and a wink.";
                }
                if (s.Truth < 0.5) { Cheer(m, 6); return $"{s.Name} stays. \"They have no windows over there\", says {s.Name}. You have none either."; }
                RemoveStaff(m);
                return $"{s.Name} goes, and cries a little, and goes.";
            case 1 when pick < 0:
                s.Amount = Fit(130);
                return Card(s, "News from the Goose", $"{s.Name} is back at your side door, with a Golden Goose cap and a list. Dolly Drake plans a big weekend, and her cheese comes from the same man as yours.",
                    O("Have your weekend first", "You take the wind out of her feathers for three days.", 1),
                    O("Sell the list back to her", $"About {Money(s.Amount)}, and a new respect between enemies.", 1, 1),
                    O($"Thank {s.Name} and forget the list", "Fair play. It is rare in this street."));
            default:
            {
                var back = Join(s.Name, s.Look, (StaffRole)s.Choice, s.Number);
                Cheer(back, 10);
                if (pick == 0) { Town(1.12, 3); _s.LastAsked[(int)DecisionKind.RivalAds] = _s.Day; return $"Her posters say \"next week\", yours say \"now\". {s.Name} is back at work."; }
                if (pick == 1) { Earn(s.Amount); return $"She pays without a word. {s.Name} is back at work and keeps the cap."; }
                ChangeStars(0.01);
                return $"{s.Name} is back at work. The list makes a good paper plane.";
            }
        }
    }

    private string OldChip(Story s, int pick)
    {
        switch (s.Step)
        {
            case 0 when pick < 0:
                return Card(s, "Five dollars, 1961", $"{s.Name} puts a worn chip on your desk, from this very house, 1961. \"I was going to come back the next evening\", says {s.Name}. \"Is it still good?\"",
                    O("Pay the five dollars and shake hands ($5)", "A house that pays its debts, even the old ones."),
                    O("A frame for the chip, dinner for the guest ($40)", "It gets the best place in the hall."),
                    O("It has expired", "Read the small print. There is none."));
            case 0:
            {
                var g = FindGuest(s.GuestId)!;
                if (pick == 2) { Feel(g, MoodReason.Service, -15); return $"{s.Name} takes it back and polishes it on a sleeve."; }
                Spend(EntryKind.Comps, pick == 0 ? 5 : 40);
                Feel(g, MoodReason.Service, 30);
                if (pick == 1) { MoodOfAll(MoodReason.Comfort, 2); ChangeStars(0.01); }
                s.Choice = pick;
                Days(s, 1, 3);
                return pick == 0 ? $"{s.Name} puts the five dollars on seventeen. Of course." : $"{s.Name} tells the waiter who sat where. Some of the names make the waiter go quiet.";
            }
            case 1 when pick < 0:
                s.Name2 = Names.Guest(_rng);
                return Card(s, "The collector", $"{s.Name2} collects old chips and offers {Money(s.Amount)} for the one from 1961. There were only twelve, and eleven are at the bottom of a lake.",
                    O("Sell it", "Good money for a small round thing."),
                    O($"Call {s.Name} and share", "Half the money, twice the pleasure."),
                    O("It stays in the house", "And you do not ask about the lake.", 1));
            default:
                if (pick == 2) { MoodOfAll(MoodReason.Comfort, 1); return "The collector looks at it for a long time, then at the exits."; }
                Earn(pick == 0 ? s.Amount : Math.Round(s.Amount / 2));
                if (pick == 1) { ChangeStars(0.03); Visit(s.Name, s.Look, Archetype.Regular, "Half of it? For me?"); }
                return pick == 0 ? "The collector carries it out in a box lined with velvet." : $"{s.Name} comes in the good coat and buys everybody at the bar a lemonade.";
        }
    }

    private string SilentMinute(Story s, int pick)
    {
        switch (s.Step)
        {
            case 0 when pick < 0:
                Show(IncidentKind.Silence, IncidentPlace.Door, 5, "For a moment nobody says a word");
                return Card(s, $"{Clock}", "The whole floor has just fallen silent, for one second, as if somebody had walked in. Then everybody talked on, a bit too loudly.",
                    O("Talk on, too", "That is what one does."),
                    O($"Ask {s.Name}", $"{s.Name} has worked in such houses before."),
                    O("Look into the book at the door", "It says who came, and when. Usually."));
            case 0:
                Days(s, 1, 1);
                return pick switch { 0 => "\"Nice weather\", you say. The hall has no windows.", 1 => $"\"What silence?\", says {s.Name}, and dries the same glass again.", _ => "Every page is there but one." };
            case 1 when pick < 0:
                return Card(s, "The hat", "On your desk lies a grey hat. Your door was locked, the window too, and it is exactly your size.",
                    O("Hang it on the hook by the door", "Whoever left it will see that you are polite.", 2),
                    O("Wear it tonight", "It fits. People step aside, and nobody says why.", 1, 1),
                    O("Send it to the lost and found", "Where it belongs, if things belong.", -1));
            case 1:
                if (pick == 1) MoodOfAll(MoodReason.Trouble, 2);
                s.Choice = pick;
                Days(s, 2, 3);
                return pick switch { 0 => "It looks as if it had always hung there.", 1 => "Three people call you by a name that is not yours. All of them wish you a long life.", _ => "The next morning it is back on the desk. You hang it on the hook." };
            default:
                decimal gift = Fit(90);
                Earn(gift);
                Tell(NewsKind.Info, $"The grey hat is gone from the hook. In its place hangs an envelope with {Money(gift)} and a card: \"You keep a good house.\" No name.");
                return "";
        }
    }
}