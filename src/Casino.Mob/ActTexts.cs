namespace Casino.Mob;

// SPOILERS. The acts, one for each floor, their quests and the small jobs beside them.

/// <param name="After">Ids of quests that must be done before this one opens.</param>
/// <param name="Last">The way to the next floor: it ends the act.</param>
/// <param name="Side">A small job from somebody in the house. It comes back when all others were done.</param>
public sealed record QuestDef(ChapterDef Quest, int Act, string[] After, bool Last = false, bool Side = false, string From = "", decimal Reward = 0)
{
    /// <summary>A small job that needs no money.</summary>
    public bool Free => Side && Quest.Ways[0].Steps[0].Key is "deed:SmallTalk" or "deed:Drink" or "cleanhome" or "backdoor";
}
public sealed record ActDef(int Number, string Title, string Aim);

public static class ActBook
{
    public static readonly IReadOnlyList<ActDef> Acts =
    [
        new(1, "The man who owes for you", "Get rid of Vane, find out who is talking about you, and find the lift."),
        new(2, "The soft chairs", "Fetch your friend, lose a page, and be somebody whom the Gallery would like to look at."),
        new(3, "People who look at pictures", "Use the long night, and buy a little of what hangs behind the pictures."),
        new(4, "Members only", "Sit still in good company, and start to collect three small things."),
        new(5, "The floor without guests", "Learn how the house counts, and count along."),
        new(6, "The view", "Three ways out: own it, open it, or tell everybody."),
    ];

    private static ChapterDef Old(int i) => StoryBook.Chapters[i];
    private static StepDef Rich(int floor, string money) => new("rich:" + floor, (double)FloorBook.All[floor - 1].Price, $"Have {money} of your own", "Pocket and car boot, without what you have borrowed. It counts once, even if you lose it again.");
    private static StepDef Ride(int floor) => new("ride:" + floor, 1, $"Take the lift to {FloorBook.All[floor - 1].Name}", "The lift man only takes people whom nobody is watching. Let the bar cool down first.");
    private static StepDef Clean(int n) => new("cleanhome", n, n == 1 ? "Go home without looking suspicious" : $"Go home without looking suspicious {n} times", "The bar must be below \"Noticed\" when you leave.");
    private static StepDef Met(string id, string text, string tip = "Talk to them.") => new("met:" + id, 1, text, tip);
    private static WayDef Only(string name, string text, params StepDef[] steps) => new(name, text, steps);

    public static readonly IReadOnlyList<QuestDef> Quests =
    [
        // ---- 1: Main Hall ----
        new(Old(0), 1, []),
        new(new("suit", "Somebody respectable",
            "Vane looks at your jacket for a while. \"They lend money to a jacket like that,\" he says. \"They do not let it upstairs.\" There is an upstairs. Nobody had mentioned an upstairs.",
            [
                Only("Look the part", "A grey suit. It is what money wears on its day off.", new StepDef("wear:grey_suit", 1, "Walk into the hall in a grey suit", "The wardrobe in the car has one, for a price.")),
                Only("Behave the part", "Good manners are cheaper than a tailor, up to a point.", new StepDef("deed:Tip", 4, "Tip a guard or a floor boss four times", "Dealers remember hands, not jackets."), new StepDef("deed:SmallTalk", 3, "Chat with three people", "The weather is always a success. There are no windows.")),
            ],
            "The doorman calls you \"sir or madam\", which is his way of saying that he has stopped wondering."), 1, []),
        new(Old(1), 1, ["debt"]),
        new(new("interest", "Interest",
            "Vane is back. There is a word, he says, that he forgot to mention, and the word is \"interest\". He is sorry about it. He has written it down very neatly.",
            [
                Only("Pay it", "It is not much. That is how it gets in.", new StepDef("pay", 800, "Pay Vane $800 from your car", "He counts it twice again.")),
                Only("Let him watch", "He would call it even if he could see how it is done.", new StepDef("wins", 8, "Win eight rounds", "He breathes through his nose. Try to like it.")),
                Only("Find out whom he owes", "Everybody in this chain is frightened of the next one.", new StepDef("gossipdeed", 4, "Chat with staff or smokers four times", "Ask about the weather, then about Vane."), new StepDef("backdoor", 1, "Leave the casino, but not by the main door", "Vane waits at the main door.")),
            ],
            "\"Paid,\" writes Vane, and underlines it. For a moment he looks like a man who would like to be paid out himself. He says there is a lift behind the palm tree."), 1, ["debt"]),
        new(new("lift", "Behind the palm tree",
            "There is a lift. There is a man in it with a small cap, and he does not look at faces, he looks at sums. Ten thousand, he says, of your own. And somebody who says that you are all right.",
            [
                Only("Be recommended", "The house likes people who have done something for it.", Rich(2, "$10,000"), new StepDef("favour", 1, "Do a job for the house", "Ask for one at the bar. It is the only recommendation they read."), Ride(2)),
                Only("Be invited", "The lift man has a mother, a cap, and a price.", Rich(2, "$10,000"), new StepDef("pay", 1000, "Give the lift man $1,000 for his mother", "From the boot. She is said to be very well."), Ride(2)),
                Only("Be nobody", "The best guest is the one about whom there is nothing to say.", Rich(2, "$10,000"), Clean(2), Ride(2)),
            ],
            "The doors open on soft light and soft chairs. Somebody takes your coat and thanks you for it. Down in the hall, Vane is still looking at the palm tree."), 1, ["name", "interest", "suit"], Last: true),

        // ---- 2: The Velvet Lounge ----
        new(new("rope", "The other side of the rope",
            "A hostess stands at the rope. Her name is Verity Plum, and she has a list. You are on it, in pencil. \"Pencil is for people who might be a mistake,\" she says kindly.",
            [
                Only("Become ink", "Sit, play, and do not touch the curtains.", Met("verity", "Introduce yourself to Verity Plum", "She stands at the rope. She always has."), new StepDef("rounds:up", 15, "Play fifteen rounds in the lounge", "It does not matter whether you win. It matters how you look when you lose.")),
            ],
            "Verity goes over your name with a pen. She has spelled it wrong. It is safer that way, she says, and you are not sure for whom."), 2, []),
        new(Old(2), 2, []),
        new(Old(3), 2, ["friend"]),
        new(new("tune", "A tune for four hands",
            "Cosmo plays the piano in the lounge. He never plays the end of anything. \"People leave at the end,\" he says. He also sees who goes up to the Gallery, and he is prepared to hum about it.",
            [
                Only("Listen", "He tells it in pieces, between the pieces.", Met("cosmo", "Speak to Cosmo at the piano", "When he stops. He does not stop. Speak anyway."), new StepDef("deed:SmallTalk", 4, "Chat with four people about what he hums", "They all know the tune. They do not know that they know it.")),
                Only("Tip", "There is a glass on the piano. It is a clever glass.", Met("cosmo", "Speak to Cosmo at the piano", "Mind the glass."), new StepDef("deed:Tip", 5, "Tip a guard or a floor boss five times", "Musicians and dealers compare notes.")),
            ],
            "He hums it twice, so that you remember. It goes: whoever buys something small is offered something larger. It does not rhyme. It is true all the same."), 2, ["rope"]),
        new(new("paper", "A very small piece of the house",
            "The Lucky Break belongs to a great many people, most of whom have forgotten it. A few sell. You would not need to beat the house if you were the house. One does not say such things aloud. One buys two percent.",
            [
                Only("Buy", "Under a different name each time. Try to pick names you can spell.", new StepDef("shares", 2, "Own two percent of the Lucky Break, all together", "Agnes Thimble in lost property sells, and so does Cosmo. In person, from the boot, one piece an evening.")),
                Only("Earn it", "Somebody owes somebody a paper, and nobody wants to carry it.", new StepDef("favour", 1, "Do a job for the house", "Ask at the bar."), new StepDef("home", 2, "Drive home twice", "It is only paper. It rustles when you brake.")),
            ],
            "You own a very small piece of a very large lamp, half a stair, and the letter K. It is a beginning."), 2, ["tune"]),
        new(new("balcony", "Something for the wall",
            "Leopold Finch looks after the Gallery. He comes down once an evening, buys nothing, and looks at people as if they were hung badly. Fifty thousand of your own, and he will find a wall for you.",
            [
                Only("Buy a picture", "It is a picture of fog. It is very good fog.", Rich(3, "$50,000"), new StepDef("pay", 4000, "Pay $4,000 for the fog", "From the boot. It comes with a certificate, and the certificate is better."), Ride(3)),
                Only("Bring him a coat", "In the cloakroom hangs a coat that belongs to a painter. In the lining is the painting.", Rich(3, "$50,000"), new StepDef("job:coats", 1, "Do the job \"Number forty-two\"", "People who work in the house help here."), Ride(3)),
                Only("Be interesting", "Finch collects people of whom others speak well.", Rich(3, "$50,000"), new StepDef("deed:SmallTalk", 6, "Chat with six people", "He will hear of it. He hears everything, he says it is the acoustics."), Clean(2), Ride(3)),
            ],
            "Finch steps back, tilts his head, and moves you ten centimetres to the left. \"There,\" he says. \"Now you look intended.\""), 2, ["rope", "page", "paper"], Last: true),

        // ---- 3: The Gallery ----
        new(new("fog", "What do you see?", "In the Gallery everybody is asked what they see in the fog. There is no right answer. There are several wrong ones, and they are remembered.",
            [Only("Stand and look", "One plays here with one eye on the wall.", new StepDef("rounds:up", 20, "Play twenty rounds above the hall", "Nod now and then."), new StepDef("deed:SmallTalk", 3, "Chat with three people", "Say \"brave\". Everything here is brave."))],
            "\"Brave,\" you say. Finch closes his eyes. You have been accepted, or he is tired."), 3, []),
        new(Old(4), 3, []),
        new(new("ear", "The only honest picture", "A collector asks about the portrait in the foyer. Finch says that he has always found the ear unconvincing. He says it quietly and looks round first.",
            [
                Only("Fetch it", "Two metres high, and it follows you with its eyes.", new StepDef("job:portrait", 1, "Do the job \"The founder\"", "Bring somebody who can hold a ladder with authority.")),
                Only("Talk him out of it", "He really wants to be told that he has good taste.", new StepDef("deed:SmallTalk", 5, "Chat with five people about portraits", "All of them have been painted. None of them were pleased."), new StepDef("favour", 1, "Do a job for the house", "It calms the foyer.")),
            ], "The ear is discussed for a week. In the Gallery that counts as a revolution."), 3, ["fog"]),
        new(new("behind", "Behind the pictures", "Behind the fog there is an envelope, and in the envelope there is a corner of the Lucky Break. Finch calls it the permanent collection. It could be less permanent.",
            [Only("Collect", "Slowly. Collectors are noticed when they are in a hurry.", new StepDef("shares", 6, "Own six percent, all together", "Finch sells, and so do the people below him. Watch the attention upstairs: forgers and favours bring it down."))],
            "Six percent. Somewhere upstairs a man sharpens a pencil."), 3, ["fog"]),
        new(new("armchair", "The empty armchair", "In the Club an armchair has become free. Nobody says how. A hundred thousand of your own, a clean name, and somebody who does not mind you.",
            [
                Only("Pay the fee", "It is called a fee because \"price\" would be vulgar.", Rich(4, "$100,000"), new StepDef("pay", 8000, "Pay the $8,000 joining fee", "From the boot. There is a small badge."), Ride(4)),
                Only("Be unremarkable", "The highest praise in the Club.", Rich(4, "$100,000"), Clean(3), Ride(4)),
            ], "The armchair sighs when you sit down. The other members look up, all at once, and then, all at once, do not."), 3, ["night", "behind"], Last: true),

        // ---- 4: The Club ----
        new(new("quiet", "The rule", "The Club has one rule, and nobody will tell you what it is. Members who break it are very politely not there the next day.",
            [
                Only("Guess", "It cannot be worse than the other rules.", new StepDef("rounds:up", 20, "Play twenty rounds above the hall", "Do not cheer. Do not sigh. Breathe if you must."), Clean(1)),
                Only("Drink with the right people", "They tell you after the third, and deny it after the fourth.", new StepDef("deed:Drink", 3, "Take three drinks", "It is good brandy. It is somebody else's."), new StepDef("deed:SmallTalk", 3, "Chat with three people", "Softly.")),
            ], "The rule is that nobody asks. You had very nearly asked."), 4, []),
        new(Old(5), 4, []),
        new(new("guard", "The guardians", "A member once hid something in the fish tank and then went to the desert for his health. The Steward feeds the fish. He thinks that they would like to be rid of it.",
            [
                Only("Relieve them", "Eleven stones, of which some are stones.", new StepDef("job:fish", 1, "Do the job \"The fish tank\"", "Roll up a sleeve.")),
                Only("Leave them in peace", "The Steward would also be pleased about a little order.", new StepDef("favour", 1, "Do a job for the house", "Ask at the bar."), new StepDef("deed:Tip", 5, "Tip a guard or a floor boss five times", "For the fish, he says.")),
            ], "The big fish swims a circle that it has never swum before. The Steward has to sit down."), 4, ["quiet"]),
        new(new("fund", "The Armchair Fund", "Around you sit eight percent of the Lucky Break, asleep, with a newspaper over their faces. It would be a kindness not to wake them.",
            [Only("Buy quietly", "The Steward carries the papers on a tray, under the toast.", new StepDef("shares", 15, "Own fifteen percent, all together", "Every floor you know has pieces for sale."))],
            "Fifteen percent. You are now the third largest owner, after a bank and a mistake."), 4, ["quiet"]),
        new(new("corridor", "The door without a handle", "At the end of the Club there is a door without a handle. Behind it people count. Half a million of your own, and it is opened from the inside, by somebody who believes that you belong there.",
            [
                Only("As an auditor", "Nobody has ever stopped a tired person with a folder.", Rich(5, "$500,000"), new StepDef("crew:Forger", 1, "Hire a forger", "For the folder. The tiredness is your own."), Ride(5)),
                Only("As a sum", "They would like to see so much money from close by.", Rich(5, "$500,000"), new StepDef("pay", 25000, "Leave $25,000 \"for counting practice\"", "From the boot. They will find that it is all there."), Ride(5)),
                Only("As a habit", "Whoever is there every evening has always been there.", Rich(5, "$500,000"), Clean(3), Ride(5)),
            ], "The door closes behind you. On this side it has a handle. You try not to think about that."), 4, ["quiet", "fund"], Last: true),

        // ---- 5: The Counting Floor ----
        new(new("sums", "How the house counts", "Mr. Wick has counted money for thirty years and has never wanted any. He finds guests interesting. They come here with sums that are too large and leave with sums that are correct.",
            [Only("Learn", "It is all done with two columns and a straight face.", new StepDef("rounds:up", 25, "Play twenty-five rounds above the hall", "He keeps the score. He keeps every score."), Clean(1))],
            "\"You see,\" says Mr. Wick, \"it was never luck.\" He says it as a comfort."), 5, []),
        new(new("second", "The second set of books", "There are two sets of books. One is for the tax office. The other one is true. Mr. Wick has mentioned this in the way in which one mentions a painful knee.",
            [
                Only("Borrow the true one", "For one evening. Then it can go back and be true again.", new StepDef("job:ledger", 1, "Do the job \"The true book\"", "Forgers read it for pleasure.")),
                Only("Have it told to you", "He knows it by heart. It keeps him awake.", new StepDef("gossipdeed", 6, "Chat with staff or smokers six times", "Everybody has seen one line of it."), new StepDef("favour", 1, "Do a job for the house", "To be left alone with the shelf for a moment.")),
            ], "You have it all on eleven sheets of paper. On the last one somebody has written, very small: \"Sorry.\""), 5, ["sums"]),
        new(new("carried", "Carried forward", "In the books you find thirty names that own parts of the house and have never been seen. Sixteen percent of them are for sale. Mr. Wick calls them the quiet ones.",
            [Only("Add it up", "You begin to understand why he likes this.", new StepDef("shares", 25, "Own twenty-five percent, all together", "If somebody upstairs is asking questions, wait an evening or two."))],
            "A quarter. If the house were a cake, you would now be sent to bed for it."), 5, ["sums"]),
        new(new("top", "The button with no number", "In the lift there is one more button. It has no number, only a small worn place, from one thumb. A million of your own. And he has to want to see you.",
            [
                Only("Let him wonder", "Nothing makes him as curious as somebody who does nothing.", Rich(6, "$1,000,000"), Clean(3), Ride(6)),
                Only("Send him something", "Flowers would be wrong. He has a sister for that.", Rich(6, "$1,000,000"), new StepDef("pay", 50000, "Send up $50,000 with no card", "From the boot. He will know. He likes to know."), Ride(6)),
            ], "The lift takes longer than for any other floor. When the doors open, there is only a window, and a town, and a man with his back to you. \"Lucky,\" says Mr. Sunday, \"is only my name for the house.\""), 5, ["three", "second", "carried"], Last: true),

        // ---- 6: The Penthouse ----
        new(new("window", "Good evening", "He has a carpet that swallows steps, and one chair too many. It is not clear whether it was put there for you or whether somebody has just left it.",
            [Only("Stay for a while", "One does not come up here to leave.", new StepDef("rounds:up", 20, "Play twenty rounds above the hall", "One wrong move is enough up here. Make none."), Clean(1))],
            "He asks whether you like the view. You say yes. He writes it down. It is the first thing that he has ever written down himself."), 6, []),
        new(new("spare", "One chair too many", "There are three chairs at a table for two. He has never said why. Whoever asks is shown the lift. Whoever sits down is shown the lift faster. One has to become somebody for whom the chair has always stood there.",
            [
                Only("As furniture", "Be there. Be quiet. Do not wobble.", new StepDef("rounds:up", 40, "Play forty rounds above the hall", "He listens to the chips. He says that they gossip."), Clean(3)),
                Only("As a friend of the house", "Everybody up here knows one thing about him, and nobody knows two.", new StepDef("gossipdeed", 8, "Chat with staff or smokers eight times", "Collect them, one each."), new StepDef("favour", 1, "Do a job for the house", "It should reach him by itself."), Clean(2)),
            ], "One evening there is a card on the third chair. It says \"Reserved\". It does not say for whom, but it is your handwriting that he has copied."), 6, ["window"]),
        new(Old(6), 6, ["spare"]),
        new(Old(7), 6, ["table"]),
        new(new("majority", "Fifty-one", "There is a number at which a guest turns into a landlord. It is not a large number. It is only one more than half.",
            [Only("Own it", "The lady who comes on Mondays has twenty percent, tied with a ribbon.", new StepDef("shares", ShareList.Majority, "Own fifty-one percent, all together", "Pieces are for sale on every floor. It opens an end of the story, once his table is behind you."))],
            "You put the papers side by side on the kitchen table: The Late Umbrella Trust, Sundry, Instead of Flowers. Together they say \"Lucky Break\". All of them are you."), 6, ["table", "window"]),
        new(new("topple", "What everybody ought to read", "You have eleven sheets of paper. The house has a printing room, for the bingo cards. It would only need one evening, and a great deal of paper.",
            [Only("Tell everybody", "No noise, no smoke. Only arithmetic.", new StepDef("pay", 60000, "Pay $60,000 for paper, ink and good advice", "From the boot. Most of it is for the advice."), new StepDef("deed:SmallTalk", 6, "Chat with six people, so that they know where to look", "\"Have you seen the back of your bingo card?\""), Clean(2))],
            "In the morning there is a true book on the back of every bingo card. People read it between two numbers. By noon it is very quiet, and somebody calls \"House!\"."), 6, ["table", "window"]),

        // ---- Small jobs, Main Hall ----
        Side(1, "left_glove", "The left glove", "Dolly Marsh, cloakroom", 150, "Somebody has handed in forty left gloves. Dolly Marsh would like to know what the right hands are doing. Ask around, but gently.", new StepDef("deed:SmallTalk", 3, "Chat with three people", "Look at their hands."), "\"A club,\" says Dolly. \"I did not want to know that.\" She keeps the gloves by size."),
        Side(1, "nils_drink", "Something with a leaf in it", "Nils, barman", 120, "Nils has invented a drink. Two guests have asked for a chair. He needs somebody who can sit already.", new StepDef("deed:Drink", 2, "Take two drinks", "It is green. It is meant to be."), "\"It tastes of Tuesday,\" you say. He puts that on the card."),
        Side(1, "warm_wheel", "Company for the wheel", "The Major", 200, "The Major has played the same number for nineteen years and must go to the dentist. The wheel should not notice.", new StepDef("rounds:Roulette", 10, "Play ten rounds of roulette", "Any number but his. That would be familiar."), "His number has not come. The Major is relieved. He would hate to have missed it."),
        Side(1, "five_thanks", "Thank you, thank you", "Dealer in the pit", 250, "It is somebody's last evening behind the table after thirty years. The house has given her a pen. Guests could do better.", new StepDef("deed:Tip", 3, "Tip a guard or a floor boss three times", "From the heart, or from the pocket."), "She counts it at home. She lends the pen to the cat."),
        Side(1, "early_night", "One quiet evening", "Pearl, waitress", 200, "Pearl has bet a colleague that there is one guest in this house who can go home without any trouble. She thought of you. The odds were good.", Clean(1), "Pearl wins twenty dollars and a new respect for long odds."),
        Side(1, "lucky_cards", "The nephew's cards", "Father-in-law Fitch", 250, "Fitch has taught his nephew to deal. Now somebody has to sit there and be dealt to, and say nothing about the thumb.", new StepDef("rounds:Blackjack", 8, "Play eight rounds of blackjack", "Do not look at the thumb."), "\"Did you notice anything?\" asks Fitch. \"No,\" you say. It was a remarkable thumb."),
        Side(1, "bins", "The cat at the bins", "The cook", 180, "The cat by the side entrance has not been fed, because everybody thinks that somebody else did it. The cook gives you a parcel. It is better than the menu.", new StepDef("backdoor", 1, "Leave the casino, but not by the main door", "The cat knows all of them."), "The cat eats, looks at you, and tells nobody. You could learn from her."),
        // ---- Small jobs, The Velvet Lounge ----
        Side(2, "requests", "No requests", "Cosmo, pianist", 600, "Three guests want to hear \"the one that goes like this\". It is a different one each time. Cosmo asks you to find out how it goes.", new StepDef("deed:SmallTalk", 4, "Chat with four people", "Ask them to hum."), "It is the same tune after all. All of them have it wrong in the same place."),
        Side(2, "wet_ink", "Fifteen signatures", "Verity Plum, hostess", 900, "Verity's list must look busy, because an inspector of lists is coming. Sit at the tables. Be fifteen people, if you can.", new StepDef("rounds:up", 12, "Play twelve rounds in the lounge or above", "Change your posture now and then."), "The inspector praises the variety. \"All sorts,\" he says. You bow, once, for everybody."),
        Side(2, "golden_evening", "The jacket's evening out", "Rosa Tull, band leader", 1200, "The band's gold jacket has not been worn for a year, and Rosa says that it sulks. Take it for a walk. It does not matter where, as long as people look.", new StepDef("wear:gold_jacket", 1, "Walk into the hall in the gold jacket", "The wardrobe in the car can get one."), "It hangs quite differently now. Rosa says that it is humming."),
        Side(2, "velvet", "Which way the velvet lies", "The upholsterer", 700, "Somebody strokes the velvet the wrong way every evening. The upholsterer cannot sleep. If people had somebody to talk to, he thinks, they would leave the chairs alone.", new StepDef("deed:SmallTalk", 5, "Chat with five people", "He watches from behind a curtain."), "It was the upholsterer himself, in his sleep. Nobody tells him."),
        Side(2, "still_water", "Two evenings of nothing", "Verity Plum, hostess", 1500, "A shy old couple would like to come, but only if it is peaceful. Verity asks you to be an example of peace. Twice.", Clean(2), "They come, hold hands, win eleven dollars, and call it the wildest night of their lives."),
        Side(2, "bankers_tears", "A hand to hold", "A banker with a wet handkerchief", 1000, "He has lost at baccarat and does not understand how, as there is nothing to understand. He would like to see somebody else do it, calmly.", new StepDef("rounds:Baccarat", 10, "Play ten rounds of baccarat", "Look as if you were choosing."), "\"So it is not me,\" he says. You agree. It costs nothing and he pays for it."),
        Side(2, "six_good_things", "Six good things", "Mrs. Alder, guest of the house", 1300, "Mrs. Alder has a horse, a bad knee and a notebook, in which she writes good things that happened to others. The page for today is empty.", new StepDef("wins", 6, "Win six rounds", "Small ones count. She writes large."), "She shows you the page. It says \"six\", and beside it there is a drawing of the horse, smiling."),
        // The Club pays like a club: these fill the long way from $100,000 to $500,000
        Side(4, "wrong_chair", "Somebody sat in it", "The Steward", 15000, "A member has died, or resigned, or moved to the window. His chair is empty and nobody dares to ask. Let people talk until one of them says which it was.", new StepDef("deed:SmallTalk", 6, "Chat with six people", "Start with the weather. There is no weather in here."), "He had only gone to the washroom. He was gone for nine days. The club is relieved, and pays."),
        Side(4, "steady_hand", "An example to the members", "The Steward", 18000, "Three members have thrown a glass this week. He would like them to see somebody lose without a sound, for a whole evening.", new StepDef("rounds:up", 25, "Play 25 rounds upstairs", "Any table on any floor above the hall. No sounds."), "Nobody threw anything. One of them put his glass down so gently that it was mentioned in the minutes."),
        Side(4, "good_name", "Two evenings with a good name", "The treasurer", 20000, "The club may lend you its name, and wants to know first what you do with one. Take it home twice without a scratch.", new StepDef("cleanhome", 2, "Go home twice without looking suspicious", "Below \"Noticed\" on the way out, two evenings."), "He holds the name against the light. \"Hardly used,\" he says, and pays the deposit back three times over."),
        Side(4, "old_brandy", "Older than the house", "The barman of the Club", 14000, "There is a bottle that nobody will order, as nobody wants to be the first. After the third small glass at any bar people start to do what you do.", new StepDef("deed:Drink", 3, "Have three drinks at a bar", "Slowly. It was bottled slowly."), "By midnight the bottle is empty and four members are singing. The barman sends you half of the bill, in the other direction."),
        Side(4, "blind_shoe", "Is the shoe asleep?", "A judge, retired", 20000, "He is sure that the cards of the blackjack table are tired. He is no longer allowed to say such things. Sit there for a while and tell him that he is wrong.", new StepDef("rounds:Blackjack", 15, "Play 15 hands of blackjack", "Any floor. All cards are equally tired."), "He listens to your verdict, strikes it from the record, and pays the costs."),
        Side(4, "thank_all", "The forgotten envelopes", "The Steward", 17000, "At the end of the year the members forget the staff. It has been the end of the year for some time. Give in their name, and they will never know how nice they were.", new StepDef("deed:Tip", 8, "Tip a guard or a floor boss eight times", "Small ones do. It is the thought of somebody else that counts."), "The staff now say good evening to the members. The members are alarmed, and grateful, and pay double."),
        // The Counting Floor pays in round sums: from half a million to a whole one is a long way.
        Side(5, "one_cent", "The missing cent", "Mr. Wick", 30000, "The house is short of one cent. Eleven people have looked for it for eleven days, which has cost ninety thousand dollars. Ask around. Somebody has picked it up for luck.", new StepDef("deed:SmallTalk", 6, "Chat with six people", "Do not say \"cent\". They go pale."), "It lay under the leg of a table, to stop it from wobbling. The table wobbles again. The books do not."),
        Side(5, "sample_guest", "The average guest", "The statistics office", 33000, "On paper there is an average guest. He has 1.8 legs and stays for forty minutes. They would like to replace him by somebody real, for one evening.", new StepDef("rounds:up", 25, "Play 25 rounds upstairs", "Any table on any floor above the hall. Be ordinary."), "You are now the average guest. All plans of the house have been made for you. Nothing fits."),
        Side(5, "blind_spot", "A very dull film", "The camera room", 36000, "The night shift has watched you for weeks and has a request. For two evenings they would like to see nothing at all. One of them has a birthday.", new StepDef("cleanhome", 2, "Go home twice without looking suspicious", "Below \"Noticed\" on the way out, two evenings."), "They call it the best thing on forty screens. There was cake. You could see it, on screen nine."),
        Side(5, "petty_cash", "Petty cash", "The barman of the Petty Cash Bar", 28000, "The bar has a budget, and if it is not used up by Friday they take it away. Nobody up here drinks, as nobody up here could count afterwards.", new StepDef("deed:Drink", 3, "Have three drinks at a bar", "It is a sacrifice. Say so."), "The budget is saved and will be doubled. The barman is not sure that this was the plan."),
        Side(5, "red_or_black", "A second opinion", "Accounts", 33000, "According to the books red and black come equally often. Mr. Wick would like to have it seen by somebody from outside. He does not doubt it. He just cannot sleep.", new StepDef("rounds:Roulette", 15, "Play 15 rounds of roulette", "Any floor. Write nothing down. He will ask you."), "\"And?\" asks Mr. Wick. You tell him. He sleeps for the first time since March."),
        Side(5, "guards_count", "The guards count, too", "The head of the guards", 30000, "Upstairs a guard stands for eight hours beside forty million dollars and has a sandwich with him. A small sign of respect would be noticed. Please make it look like an accident.", new StepDef("deed:Tip", 8, "Tip a guard or a floor boss eight times", "Fold it small. They unfold it in the lift."), "They have added it up, divided it, and written you a receipt. It has two signatures and a stamp."),
        // The Penthouse: he never asks for anything. Others do it for him.
        Side(6, "his_shoes", "The other shoe", "Mr. Sunday's valet", 60000, "He takes his shoes off so as to feel the carpet. One of them has been missing since Monday. Ask, but do not say whose. People would sell it.", new StepDef("deed:SmallTalk", 6, "Chat with six people", "Look at their feet first."), "It was under the third chair. So that is what it is for."),
        Side(6, "quiet_carpet", "Somebody to hear nothing", "The carpet fitter", 65000, "The carpet swallows every step. He would like to know whether it also swallows a whole evening. Two would be a proof.", new StepDef("cleanhome", 2, "Go home twice without looking suspicious", "Below \"Noticed\" on the way out, two evenings."), "\"I did not hear you come back,\" he says, with tears in his eyes."),
        Side(6, "full_table", "Company for the tables", "The dealers upstairs", 70000, "Up here the tables wait. Some have waited since spring, and the dealers have begun to name the chips. Play a little, so that they do not get attached.", new StepDef("rounds:up", 25, "Play 25 rounds upstairs", "Any table on any floor above the hall."), "They have promised to stop naming them. One is still called Margaret."),
        Side(6, "last_drink", "One for the lift", "The barman of the Smallest Bar", 60000, "The lift takes forty seconds. Nobody has ever made a drink that lasts exactly as long. He is close, and he needs a patient person.", new StepDef("deed:Drink", 3, "Have three drinks at a bar", "Say when. He has a watch."), "Thirty-nine seconds. He lies down on the floor for a while. It is a good carpet."),
        Side(6, "tired_wheel", "The wheel with the view", "The lady who comes on Mondays", 70000, "\"My brother says that his wheel looks out of the window,\" she says. \"I think that it is bored. Somebody should talk to it. You talk to a wheel by playing.\"", new StepDef("rounds:Roulette", 15, "Play 15 rounds of roulette", "Any floor. Wheels tell each other."), "She listens to the wheel, with her head on one side. \"Better,\" she says, and pays you in envelopes with small flowers on them."),
        Side(6, "night_guard", "The guard who has never looked", "The head of the guards", 65000, "He has stood with his back to the best window in town for nine years. It is in the rules. Something in an envelope might make him turn round once.", new StepDef("deed:Tip", 8, "Tip a guard or a floor boss eight times", "On any floor. They all share."), "He looked. \"It is quite high,\" he said, and turned back. He has smiled ever since."),
    ];

    /// <summary>The small jobs of the first two floors, of the Club, of the Counting Floor and of the Penthouse.</summary>
    public static readonly IReadOnlyList<QuestDef> Sides = Small();
    private static List<QuestDef> Small() { var l = new List<QuestDef>(); foreach (var q in Quests) if (q.Side) l.Add(q); return l; }
    private static QuestDef Side(int floor, string id, string title, string from, decimal reward, string text, StepDef step, string done) => new(new ChapterDef(id, title, text, [new WayDef(title, text, [step])], done), floor, [], Side: true, From: from, Reward: reward);

    public static QuestDef? Find(string id) { foreach (var q in Quests) if (q.Quest.Id == id) return q; return null; }
    public static int ChapterIndex(string id) { for (int i = 0; i < StoryBook.Chapters.Count; i++) if (StoryBook.Chapters[i].Id == id) return i; return -1; }
}
