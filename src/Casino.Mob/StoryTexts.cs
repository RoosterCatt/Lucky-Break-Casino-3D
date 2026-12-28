namespace Casino.Mob;

// SPOILERS. Chapters, contacts, jobs and endings of the campaign against the mob.

/// <param name="Key">What fills it: see docs\mob-api.md.</param>
public sealed record StepDef(string Key, double Needed, string Text, string Tip);
public sealed record WayDef(string Name, string Text, StepDef[] Steps);
public sealed record ChapterDef(string Id, string Title, string Text, WayDef[] Ways, string Done);
public sealed record ContactDef(string Id, string Name, string Role, int Skill, decimal Price, double Cut, string Text, string HiredLine, string LeftLine);
public sealed record JobOption(string Text, string Role, double Base, string Works, string Fails);
public sealed record JobPhase(string Text, JobOption[] Options);
/// <summary>A job with a plan: phases, each with several ways to do it.</summary>
public sealed record JobDef(string Id, string Title, string Text, decimal Take, JobPhase[] Phases, string Done, string Blown);

public static class StoryBook
{
    public static readonly IReadOnlyList<ChapterDef> Chapters =
    [
        new("debt", "A small debt",
            "You owe $2,000 to a man called Vane. Vane owes it to somebody, who owes it to the Lucky Break. So the house is owed money by the house's own guest, who means to win it from the house. Vane finds that funny. Vane is the only one.",
            [
                new("Win it and pay", "Honest money, more or less.", [new("carried", 2000, "Win $2,000 and carry it out of the casino", "It counts when you reach the car park. It does not have to be one evening."), new("pay", 2000, "Pay Vane $2,000 from your car", "Vane takes cash and gives no receipts.")]),
                new("Work it off", "Vane would take knowledge instead. He is writing a book, he says. He is not writing a book.", [new("deed:SmallTalk", 5, "Chat with five people in the house", "Small talk. Everybody knows something, nobody knows that they do."), new("backdoor", 1, "Leave the casino, but not by the main door", "Every exit has a face. Some have a ladle.")]),
            ],
            "Vane counts twice, moves his lips, and tears up the paper. \"You are good at this,\" he says. \"That is not a compliment. It is a forecast.\" Then he gives you a phone number of somebody who watches things for a living."),
        new("name", "Somebody said your name",
            "On your second visit the doorman wished you a pleasant evening, by name. You never told anybody your name. One of six people sold your name to the house. Find out who it was.",
            [
                new("Ask around", "Clues come from the smoker outside, from questions (they warm the bar), from getting away with things, and one from every evening.", [new("clue", 3, "Collect three clues", "The more you ask, the more they ask."), new("accuse", 1, "Find the person who gave your name away", "Think first. A wrong name costs a friend.")]),
                new("Pay for it", "A person in the post room reads everything twice.", [new("pay", 1200, "Pay the post room $1,200", "From the boot."), new("accuse", 1, "Find the person who gave your name away", "The post room is sure about the clues. It is not sure about people.")]),
            ],
            "So that was that. You sit in the car for a while. The radio plays something cheerful, which is the worst thing it could have done."),
        new("friend", "A friend in the back room",
            "Benny Quick is not quick. They have him downstairs on the chair with a history, and he is telling them jokes, and he only knows four. You have until he runs out.",
            [
                new("Buy him back", "Benny has a price. It hurts him that it is not higher.", [new("pay", 4000, "Pay $4,000 for Benny", "From the boot. Mr. Pym wraps the receipt around a biscuit.")]),
                new("Fetch him", "Nobody looks at a waiter with a tray.", [new("wear:waiter_jacket", 1, "Walk into the hall in a waiter's jacket", "The man in the car park sells one. It is even clean."), new("kitchen", 1, "Get into the kitchen", "Staff only. Tonight you are staff."), new("backdoor", 1, "Get out with Benny, not by the main door", "Benny will want to say goodbye to people. Do not let him.")]),
                new("Trade a favour", "They always need somebody who owes them.", [new("favour", 1, "Do a job for the house", "Ask for one at the bar, in the book of the campaign, or be caught and talk well.")]),
            ],
            "Benny lies on your back seat under the blanket and laughs at his own fourth joke. \"They have a book,\" he says. \"You are in it. Page nineteen. You look terrible.\""),
        new("page", "Page nineteen",
            "The black book lives in Mrs. Lavender's office, under the wool. As long as page nineteen is in it, every new face is only a delay. The page has to go, or it has to get worse.",
            [
                new("Take the page", "A job for you and whoever you trust.", [new("job:blackbook", 1, "Do the job \"Page nineteen\"", "Forgers and insiders like this one.")]),
                new("Improve the page", "With the right pen, anybody can become a potato.", [new("crew:Forger", 1, "Hire a forger", "There are two in town. One of them is really two people."), new("pay", 2500, "Pay $2,500 for ink and nerves", "From the boot.")]),
                new("Somebody on your back seat", "It is possible that this problem comes to you. It would sit behind you and eat your sandwich.", [new("fact:page_torn", 1, "Make a deal with the man in your car", "Get yourself into the black book, then look into the mirror in the car.")]),
            ],
            "On page nineteen there is now a very good drawing of a vase. Mrs. Lavender will look for that vase for eleven days."),
        new("night", "The long night",
            "The house has new carpets, new cameras and an insurance man. For a few evenings nobody up there will know which of the new faces are guests. It will never be this easy again, and it is not easy.",
            [
                new("Three faces", "Each time out of the door as somebody else.", [new("facetrip", 3, "Carry out $300 of winnings in three different disguises", "Wash, change, win, walk. It counts per face."), new("carried", 2500, "Win $2,500 in all and carry it out", "Every trip counts.")]),
                new("The cashier's round", "At ten past one, a trolley goes from the cage to the lift. It squeaks.", [new("job:trolley", 1, "Do the job \"The trolley\"", "Bring somebody loud.")]),
            ],
            "The insurance man writes: \"Losses within the usual range.\" He has a new watch. Everybody does well out of confusion, for a while."),
        new("three", "Three small things",
            "The vault has a door with three problems: nobody knows how it opens, nobody has the key, and nobody knows when it is alone. Taken one at a time those are small problems. That is how one takes them.",
            [
                new("One by one", "In any order.", [new("job:wool", 1, "The plan: do the job \"Mrs. Lavender's bag\"", "It is not only wool."), new("job:keys", 1, "The key: do the job \"Mr. Pym's keys\"", "He apologises to doors. He will apologise to you."), new("gossipdeed", 4, "The hour: chat with staff or smokers four times", "Somebody always knows when somebody goes to lunch.")]),
            ],
            "On your kitchen table lie a plan, a key and a time. They look very small together. The table looks nervous."),
        new("table", "Mr. Sunday's table",
            "He knows. Of course he knows. There is no knock and no car, only a card: \"Upstairs. Bring what you are worth.\" If you win, the vault is only a door. If you stay away, it is a door with him in front of it.",
            [
                new("Sit down", "Heads up, five cards, his table, his shuffle. He has never lost here. He has also never been caught lying, and those two are related.", [new("pay", 5000, "Pay the $5,000 buy-in", "From the boot. If you lose, the next chair costs half."), new("boss", 1, "Beat Mr. Sunday at his own table", "Watch his face. One part of it cannot lie. His sister knows which.")]),
            ],
            "He looks at his cards for a long time, as if they might apologise. \"Well,\" says Mr. Sunday. He stands up, on the left leg, and for once it does not limp. \"Now you know what it is like, to be the house.\""),
        new("vault", "The door at the end",
            "Everything is where it should be, which has never happened to you. Behind the door is every last chip that people left here because they wanted one more hand. Go and get it.",
            [
                new("Open it", "All of them, all together, once.", [new("job:vault", 1, "Do the job \"The vault\"", "It is the only job that counts. Rest first. Eat something.")]),
            ],
            "It is open. It is really open. For a moment nobody says anything, and then Benny tells the fourth joke, and it is the first time that anybody laughs at it."),
    ];

    /// <summary>What to do with a vault. One of them only opens for people who listened to Otis.</summary>
    public static readonly IReadOnlyList<(string Id, string Name, string Needs, string Text)> Endings =
    [
        ("sea", "Drive until there is no more road", "", "You drive until the road stops being interested. There is a small hotel there, with a small bar and, in the corner, one slot machine. You look at it for a whole evening. You put in one coin. It pays out. You leave by the kitchen, from habit."),
        ("chair", "Sit down in his chair", "", "The chair is still warm. It is also too high, and you see that you will never change it, because then they would know. Mr. Pym brings coffee. \"What do we call you?\" he asks. You look at the calendar. It is a Monday. That one is taken."),
        ("giveback", "Give it back at the door", "", "You stand by the main door and give everybody who comes out what they lost. It takes until noon. Most of them go straight back in. One old man looks at the notes, looks at you, and says: \"But I had a lovely evening.\" You think about that for years."),
        ("bakery", "Buy an oven", "otis_bakery", "It is a small shop with a bell on the door. Nobody says \"sit down\", people just come in. In the mornings a very quiet man puts bread in the window, and it has had its ten more minutes. Barbara has her own shelf. Now and then somebody in a good suit comes by, buys a loaf, and leaves a much too large note. Nobody ever says what for."),
        // SPOILER: these two need the floors.
        ("house", "Change the name on the door", "quest:majority", "There is a meeting. All the owners are invited, and only you come. You vote on it, and it is unanimous. Mr. Sunday puts his ring on the table, takes his coat, and at the door he hesitates. Then he buys twenty dollars in chips. \"I have always wanted to know,\" he says."),
        ("topple", "Turn off the big lamp", "quest:topple", "There is no fight and no chase. People simply finish their drinks. Mr. Pym puts his keys on the counter, all thirty-one, and apologises to the last door. The big lamp stays on until somebody remembers that lamps have switches. It is yours to press. In the dark, Benny starts the fourth joke."),
    ];

    public static readonly IReadOnlyList<(string Name, string Job, int Hand, int Smoke, int Shoes, int Hour)> Suspects =
    [
        // left-handed 1 | mints 0, cigars 1 | brown shoes 0, white 1 | early 0, late 1
        ("Vane", "lender", 0, 1, 0, 1), ("Dolly Marsh", "cloakroom", 1, 0, 1, 1), ("Father-in-law Fitch", "retired dealer", 1, 1, 0, 0),
        ("Rosa Tull", "band leader", 0, 0, 1, 0), ("Nils", "barman", 1, 0, 0, 1), ("The Major", "regular at the roulette", 0, 1, 1, 0),
    ];
    public static readonly string[][] Clues =
    [
        ["The note was written with the right hand: the ink is dry on both sides.", "The note was written with the left hand. The ink is smudged, all the way along."],
        ["The envelope smells of peppermint.", "The envelope smells of cigar. A good one."],
        ["There was mud on the stairs, from a brown shoe.", "There was a mark on the stairs, from a white shoe."],
        ["It was handed in before ten. The day porter took it.", "It was handed in after midnight. The day porter had gone."],
    ];

    public static readonly IReadOnlyList<ContactDef> Contacts =
    [
        new("ida", "Ida Pence", "Spotter", 4, 600, 0.10, "Sits. Looks. Has knitted a whole blanket in this casino without anybody asking how she can afford it.", "\"I will scratch my ear when it gets warm, dear. If I scratch both, run.\"", "Ida folds her blanket. \"You are too exciting for me.\""),
        new("miles", "Miles", "Spotter", 2, 250, 0.08, "Cheap, keen, and whispers louder than most people talk.", "\"GOT IT,\" whispers Miles. Three people look round.", "Miles leaves, whispering why. Everybody now knows why."),
        new("gwen", "Gwen Carter", "Driver", 5, 900, 0.14, "Once drove a wedding car through a car wash with the couple in it. They were on time.", "\"Rule one: seat belt. Rule two: no crying on the seats.\"", "Gwen takes the car keys. They were your keys."),
        new("tom", "Slow Tom", "Driver", 2, 300, 0.08, "Has never been stopped, because nobody has ever noticed that he was moving.", "\"No hurry,\" says Tom. It is his whole plan.", "Tom drives off. You could still catch up with him on foot."),
        new("quill", "The Quills", "Forger", 5, 1100, 0.15, "One of them writes, the other one worries. Nobody has ever hired only one.", "\"We are in,\" says one. \"Are we?\" says the other.", "Your contract with the Quills turns out never to have existed. It is beautiful work."),
        new("hodge", "Hodge", "Forger", 3, 500, 0.10, "Signs everything with the same signature. It is a very convincing signature.", "He signs the contract. The name on it is yours.", "Hodge leaves a note, in your handwriting."),
        new("coco", "Coco Duval", "Distraction", 5, 800, 0.13, "Has fainted in eleven countries. In one of them they named a square after it.", "\"Do you want 'who is that' or 'somebody call somebody'?\"", "Coco leaves. It takes twenty minutes, and there is applause."),
        new("bert", "Bert and the parrot", "Distraction", 3, 350, 0.09, "Bert is quiet. The parrot worked in a bingo hall.", "\"Two little ducks,\" says the parrot. You take that as a yes.", "The parrot says something about you that you will remember in the shower."),
        new("lena", "Lena from the cloakroom", "Insider", 4, 900, 0.13, "Knows which coat belongs to whom, and what is in it, and what should not be.", "\"I have never met you,\" she says, and gives you number forty-two.", "Your coat is back on the hook. The lining has been opened. There is a note in it: \"No.\""),
        new("mervyn", "Mervyn, fuses", "Insider", 3, 550, 0.10, "Looks after the electricity. The electricity could tell you stories, too.", "\"Red is on, green is off,\" says Mervyn. \"Or it was, before I did it.\"", "At home, all your bulbs have been unscrewed by a quarter turn."),
    ];

    public static readonly IReadOnlyList<JobDef> Jobs =
    [
        new("blackbook", "Page nineteen", "Mrs. Lavender's office, her tea break, fourteen minutes. The book is under the wool. The wool is counted.", 1500,
        [
            new("The corridor. A guard, a plant, a clock that is loud on purpose.", [new("Let somebody faint", "Distraction", 0.55, "He carries her to the sofa. He will talk about it for years.", "He has done a first-aid course. It is over in a minute."), new("Walk past as if late for a meeting", "", 0.50, "\"They have started,\" he says. You walk faster.", "\"Which meeting?\" There is no meeting. There has never been a meeting."), new("Use the cloakroom stairs", "Insider", 0.60, "Eleven steps, and one of them creaks. She told you which.", "She told you which one creaks. It has moved.")]),
            new("The office. Wool everywhere. It is a system.", [new("Copy the knots exactly", "Forger", 0.55, "Left, left, over. Even the mistake is right.", "You now have nine metres of evidence."), new("Lift it all in one piece", "", 0.45, "Like a cake. Like a very soft cake.", "It is attached to something. It is attached to the cat."), new("Have somebody watch the door", "Spotter", 0.55, "Two scratches. Behind the curtain. She only came for her glasses.", "One scratch, or two? It was two.")]),
            new("The page. It is a good drawing. For a second you want to keep it.", [new("Swap it for a vase", "Forger", 0.60, "It is a lovely vase. There is something of you around the handles.", "The ink is still wet. It is on page eighteen now, too."), new("Tear it out", "", 0.65, "One clean sound. Then none at all.", "It was glued. Mrs. Lavender thinks of everything."), new("Take the whole book, bring it back later", "Driver", 0.45, "Twelve minutes. The book has never been out before. It enjoyed the drive.", "The bridge is closed.")]),
        ], "You burn page nineteen in the ashtray of the car. The smoke has your nose.", "Mrs. Lavender is standing in the door with her tea. She does not say anything. She finishes her row."),

        new("trolley", "The trolley", "Ten past one. From the cage to the lift, forty metres, one squeaking wheel, two tired men. The squeak is the alarm: when it stops, they look.", 9000,
        [
            new("Forty metres is a long way.", [new("A conga line crosses the lobby", "Distraction", 0.60, "They wait. They clap along. One of them joins for a moment.", "The conga line stops to let them through. Such polite people."), new("Somebody takes over the pushing", "Insider", 0.50, "\"Your break.\" \"I have a break?\" He has a break.", "\"Your break.\" \"I had my break.\" There was a list."), new("Walk beside it with a clipboard", "", 0.45, "People with clipboards own everything they look at.", "He would like to see the clipboard. It is a menu.")]),
            new("The squeak must go on.", [new("Squeak", "", 0.45, "You did not know that you could do that. Nobody will ever believe it.", "It was a good squeak. It was the wrong rhythm."), new("The parrot, or something like it", "Distraction", 0.60, "It squeaks. Then it says \"legs eleven\". They laugh, and look away.", "It says the word \"trolley\". Clearly. Twice."), new("Bring your own squeaking trolley", "Driver", 0.55, "Two trolleys go round the corner, and one comes back.", "Now there are two squeaks. It sounds like a conversation.")]),
            new("The lift. Four seconds with the door closed.", [new("Swap the bags", "", 0.55, "Four seconds. You used three and a half and said thank you.", "The bags have numbers. Yours says \"gym\"."), new("Stop it between two floors", "Insider", 0.60, "\"It does that,\" says somebody from below. It does now.", "It stops. With the wrong people in it, who now have time to think."), new("Have the papers say that it is yours", "Forger", 0.55, "Stamp, signature, second stamp. He holds the door for you.", "It is the right form. It is last year's form.")]),
        ], "The trolley reaches the lift on time, full of telephone books, squeaking.", "The squeak stops. In the silence, everybody turns round very slowly."),

        new("wool", "Mrs. Lavender's bag", "She takes the side door at ten to one, with a bag. Everybody knows that it is wool. Nobody has ever asked why one needs that much.", 800,
        [
            new("She walks fast for somebody with an early bus.", [new("Offer to carry it", "", 0.50, "\"Such manners,\" she says, and lets you have the heavier half.", "\"I have carried it for forty-one years, dear. Let go.\""), new("Be the bus", "Driver", 0.60, "She sits down behind you and pays the fare. You give change.", "She looks at the number. \"This is not the nine,\" she says. She is right."), new("Know which bench she rests on", "Spotter", 0.60, "Third bench, left side, four minutes, a mint.", "She rests on a different one today. On yours.")]),
            new("Under the wool there is paper, and under the paper there is a pair of eyes: she is looking at you.", [new("Copy it while she tells you about her nephew", "Forger", 0.55, "She has eleven nephews. You had time to do it twice.", "This nephew has a short story."), new("Drop the bag. Help to pick everything up", "", 0.45, "One sheet goes the wrong way, into your sleeve.", "She counts while you pick. She counts out loud."), new("Ask her for it", "", 0.30, "She looks at you for a long time. \"Nobody has ever asked,\" she says. She gives it to you.", "\"No,\" says Mrs. Lavender, and writes something down, on her hand.")]),
        ], "It is the plan of the vault, drawn on knitting paper. Two plain, two purl, a wall, a wall, a door.", "She has taken the bus. You have a ball of wool. The other end is still in her bag, and it is running out."),

        new("keys", "Mr. Pym's keys", "Mr. Pym has thirty-one keys on a ring and apologises to every door. The one you need is the only one without a label, which is the label.", 800,
        [
            new("He must take them off for once.", [new("Spill the soup", "Distraction", 0.60, "\"My fault,\" he says. It was not. The jacket goes on a chair.", "He steps aside. He has had soup spilled at him by experts."), new("Invite him to the steam room", "Insider", 0.50, "He folds everything. He apologises to the hook.", "He comes in his suit. He says that it is his lighter one."), new("Hug him", "", 0.40, "He has not been hugged since spring. It takes a while. You have time for all thirty-one.", "He pats your back, very kindly, with the hand that has the keys in it.")]),
            new("One minute, with a piece of soap.", [new("Press it well", "Forger", 0.60, "Both sides, and the number. The soap smells of lavender, which seems unfair.", "It was not soap. It was cheese. It was next to the soap."), new("Take the key and hang a different one there", "", 0.45, "It opens your cellar. He may keep it.", "He counts them. He says good night to each of them."), new("Have somebody call him to the telephone", "Spotter", 0.55, "\"Hello?\" says Mr. Pym to nobody, politely, for two minutes.", "It rings. He takes the keys along. He takes them everywhere.")]),
        ], "The key is small and rather plain. It looks like something for a bicycle. That is the idea.", "\"I am so sorry,\" says Mr. Pym. \"I believe that you have your hand in my pocket.\""),

        new("vault", "The vault", "Plan, key, hour. Nineteen minutes between the last count and the first coffee. One door, one lift, one road. If anything goes wrong, somebody has to be left behind, so nothing goes wrong.", 60000,
        [
            new("The cameras: nine of them, and one plant.", [new("Turn them all by a finger's width", "Insider", 0.60, "Nine cameras film the plant. It has never had so much attention.", "Eight of them turn. The ninth turns back."), new("Yesterday's film", "Forger", 0.55, "Upstairs they watch yesterday. It was a quiet day. They nod.", "Yesterday there was a birthday party in the corridor. Upstairs they wonder about the balloons."), new("Walk where they do not look", "Spotter", 0.55, "Four steps, wait, two steps, wait. It is almost a dance.", "Four steps, wait, three steps. It was two.")]),
            new("The guards: two, and a card game.", [new("Give them a reason to run upstairs", "Distraction", 0.65, "Whatever it was, it had glass in it, and a high note.", "They run upstairs. One comes back for the cards."), new("Join the game", "", 0.45, "You lose on purpose for six minutes. It costs $40 and your pride.", "You win. You cannot help it. Now they will not let you go."), new("Let the lift be stuck", "Insider", 0.60, "They sit in it with the cards. They will not even mind.", "They take the stairs. It is their year of taking the stairs.")]),
            new("The door. The key is in. It does not turn.", [new("Two plain, two purl", "", 0.60, "You turn it like knitting. It opens as if it had been waiting for somebody who listens.", "Purl was the other way. It always is."), new("The second signature", "Forger", 0.60, "The door wants to be signed for. The Quills would weep. It opens.", "It wants a third signature. Who has a door with three signatures?"), new("Lean on it, and say please", "", 0.35, "Mr. Pym was right about doors.", "It is a door. It does not know you.")]),
            new("The road. Behind you, a coffee machine starts up. Then a voice. Then many.", [new("Drive as if it were any night", "Driver", 0.65, "Thirty all the way. A police car overtakes. He waves.", "Thirty all the way. So is everybody behind you."), new("Change cars under the bridge", "Spotter", 0.55, "Three cars go in, three come out. Nobody is in the right one, and that is right.", "Three cars go in, and four come out."), new("Leave with the flower van", "", 0.50, "You are a wreath. You have been a wreath before.", "The wreath has a name on it. Somebody was expecting you.")]),
        ], "Nineteen minutes. In the rear mirror every light of the Lucky Break goes on, floor by floor, like somebody slowly understanding a joke.", "The light goes on. Mr. Pym is there in a dressing gown. \"Oh dear,\" he says. \"I did so hope that it would not be you.\""),

        new("portrait", "The founder", "In the foyer hangs a portrait of Mr. Sunday. A collector would like to have it. He says that it is the only honest picture of that ear.", 5000,
        [
            new("It is two metres high. People notice two metres.", [new("Close the foyer for cleaning", "Insider", 0.60, "A yellow sign. No power on earth is stronger.", "The cleaners come. They have a sign, too. It is a real one."), new("Take it down as the restorer", "Forger", 0.55, "\"The varnish,\" you say. Everybody nods. Everybody is worried about the varnish.", "He asks which varnish. You did not know that there are several."), new("At four in the morning, on a chair", "", 0.45, "It is lighter than he is.", "He looks at you all the time. You put him back.")]),
            new("Something has to hang there tomorrow.", [new("A copy", "Forger", 0.65, "The copy looks kinder. The staff will be confused for weeks.", "The copy has the ear on the wrong side. That is how they notice."), new("Coco, holding still", "Distraction", 0.45, "Four hours. She does not blink. The critics are divided.", "She sneezes. The founder has never sneezed before."), new("A sign: 'Being cleaned'", "", 0.55, "It will hang there for two years.", "Mr. Sunday comes by and reads the sign. He has not ordered it.")]),
        ], "The collector hangs it opposite his bed. After a week he asks whether you could take it back.", "The portrait falls. It lands standing. It looks at you, at eye level."),

        new("fish", "The fish tank", "At the bottom of the fish tank, among the gravel, are eleven stones that are not gravel. Somebody hid them there and then went to the desert. The fish have been guarding them since.", 7000,
        [
            new("The fish are looked after by a man who loves them.", [new("Be the new man from the zoo", "Forger", 0.55, "\"The big one looks sad,\" you say. He weeps. You are left alone with them.", "He asks you what the big one is called in Latin."), new("At night, with a sieve", "", 0.50, "Your arm is wet up to the shoulder and rich up to the elbow.", "The big one has teeth. Nobody had mentioned the teeth."), new("Mervyn cleans the pump", "Insider", 0.60, "The pump has never been so clean. Neither has the gravel.", "The pump goes backwards. The foyer is a small sea.")]),
            new("Eleven stones, one wet sleeve, and forty people in the way.", [new("In a glass, as ice", "", 0.50, "You drink very carefully all the way to the door.", "Somebody orders the same."), new("Inside the parrot's cage", "Distraction", 0.60, "\"Diamonds,\" says the parrot. Everybody laughs.", "\"Diamonds,\" says the parrot, and says in which glass."), new("Straight out, straight home", "Driver", 0.60, "Wet footprints as far as the kerb, and then no more.", "You slip on your own sleeve.")]),
        ], "Ten are glass. The eleventh is not. The big one looks after you through the window as if it had known.", "The fire alarm for fish exists, it turns out."),

        new("coats", "Number forty-two", "A coat, a painter, a lining. The painter is in the lounge and will not need the coat before midnight. He never notices the weather.", 1200,
        [
            new("The cloakroom. Four hundred coats, one lady, one bell.", [new("Know the number", "Insider", 0.60, "\"Forty-two,\" she says, before you do.", "\"Forty-two is a fur,\" she says. \"Are you a fur?\""), new("Describe the coat with feeling", "", 0.55, "You nearly weep. She gives you two, to be sure.", "She weeps. Now there is a queue.")]),
            new("The lining. Somebody has sewn it with great care and blue thread.", [new("Unpick it and sew it up again", "Forger", 0.60, "The new seam is better. You hope that he will not notice.", "You have sewn it to your own sleeve."), new("Put the coat on and walk", "", 0.50, "It fits. For forty steps you are a painter.", "Somebody asks what you are working on. For a long time.")]),
        ], "In the lining there is a very small picture of a very large fog. Finch holds it upside down. \"At last,\" he says.", "The painter stands behind you. \"Keep the coat,\" he says. \"But that is my arm.\""),

        new("ledger", "The true book", "It stands between the telephone books, because nobody reads those either. It has to be back by the first coffee. Mr. Wick has turned his chair to the window. He is looking at the window very hard.", 12000,
        [
            new("The corridor of the offices. Eleven doors, all of them half open.", [new("Carry a folder and sigh", "Forger", 0.65, "Somebody sighs back. You are colleagues now.", "Somebody asks whether that is the Friday folder. It is not Friday."), new("Go when they are changing the bulbs", "Insider", 0.60, "Eleven people sit in the dark and wait for each other to say something.", "The bulbs are changed. It has never been so bright.")]),
            new("The shelf. The true book has no title. That is how you know it.", [new("Read it to somebody by telephone", "Spotter", 0.55, "On the other end somebody types like rain.", "On the other end somebody says: \"Accounts, good evening?\""), new("Copy it by hand", "", 0.50, "Eleven sheets. Your hand will be a claw until Thursday.", "You have copied the telephone book. It was well written.")]),
            new("It has to stand exactly as it stood.", [new("Put the dust back", "Forger", 0.60, "Two pinches, from the shelf above. It looks as if nothing had ever happened.", "You sneeze. The dust is now evenly spread."), new("Drop all the telephone books", "Distraction", 0.60, "Everybody helps. Everybody puts them back wrong. It was perfect.", "Everybody helps. One of them can read.")]),
        ], "Eleven sheets of paper. They weigh nothing. The house weighs a little less, too.", "\"You will find that page nine is missing,\" says Mr. Wick to the window. \"So will they, now.\""),
    ];
}
