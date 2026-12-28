namespace Casino.Mob;

// SPOILERS for anybody who wants to play. Small talks that come to the player: in the car, at the table, in the washroom.
internal static class EncounterTexts
{
    public const string Script = """
# passenger | The woman on your back seat | likes Truth 10, Polite 5, Rude -10
== open
Do not turn round, I am quite comfortable. You should lock this car. I work for the people in there, and they do not know that I am out here. That makes two of us with a secret, and one of us with your sandwich.
* [Polite 70] "What can I do for you?" -> wants | leaves
* [Joke 60] "Is the sandwich good?" -> wants | leaves
* [Rude 40] "Out." -> leaves | leaves
* [Silent] Adjust the mirror until you can see her. {belief +10} -> wants
== wants
They have a drawing of you. It is on page nineteen. For {small} it could be on page nothing. I would do it for free, but then you would wonder why.
* [Pay] "Page nothing, please." {if money 300; pay 300; fact page_torn} -> done
* [Truth 50] "I wonder why anyway." -> why | leaves
* [Polite] "No, thank you. I like to be read." -> leaves
== why
...Because on page twenty is somebody whom I liked. Fine. You can have it for a promise. If I ever knock on your window, you drive.
* [Offer] "I will drive." {fact page_torn; fact owes_passenger} -> done
* [Polite] "I do not promise things in the dark." -> leaves
== done
! heat -25
Good. Wait two minutes before you go back in. And buy better mustard.
* [Silent] Wait two minutes. -> !over
== leaves
As you like. I was never here. The sandwich was never here, either.
* [Silent] Look at the empty paper. -> !over

# scoutprice | The guest two seats away | likes Pay 15, Joke 5, Rude -15
== open
Do not look at me. Look at your cards. I am paid to sit here and to watch you, and I have been doing it for an hour, and frankly you deserve better than what they pay me.
* [Pay 85] "What does boredom cost?" {if money 200; pay 200} -> bored | caughtout
* [Joke 60] "Do I at least look good from there?" -> friendly | official
* [Rude 30] "Louder. The dealer did not hear you." -> friendly | official
* [Silent] Look at your cards. -> silentn
== bored
! heat -14; fact scout_bought
You are the dullest guest I have ever had. I am going to write that down. "Dull." With a line under it.
* [Polite] "I do my best." -> !over
== caughtout
! heat +10
Ah. You see, that was the question. The answer was "what are you talking about". It is always "what are you talking about".
* [Silent] Say nothing. You have no idea what he means. -> !over
== friendly
! heat -5
From the left. Listen: the camera over the bar has been looking at the same plant since Tuesday. I did not say anything. The plant did not say anything.
* [Polite] "Thank the plant." {fact dead_camera} -> !over
== official
! heat +4
Right. Then I was never friendly, and I start again from the top. Eighteen past. Subject makes remark.
* [Silent] Stop making remarks. -> !over
== silentn
Good. That is exactly what somebody would do who has nothing to hide. Or everything. You are really hard to write about.
* [Silent] Look as dull as you can. -> !over

# napkin | A waitress, very quietly | likes Polite 15, Joke 5, Rude -20
== open
Your drink. And your napkin. Read the napkin, please. I cannot say what is on the napkin, so I wrote it on the napkin.
* [Polite] Read it. -> read
* [Joke] "Is it a poem?" -> read
* [Rude] "I did not order a napkin." -> pity
== read
It says: "They change shifts at ten past. For three minutes nobody looks at the kitchen door. Tip your waitress."
* [Pay] Tip your waitress. {if money 20; pay 20; fact kitchen_gap; heat -3} -> thanks
* [Polite] "Thank you. Why?" {fact kitchen_gap} -> why
* [Lie] Eat the napkin. {fact kitchen_gap} -> eaten
== why
Because you said thank you. Do you know how far that puts you ahead in here? You are in second place this month. First place was a child.
* [Polite] "Thank you again." -> !over
== eaten
...That was not necessary, but it was committed. I am going to tell the kitchen about you.
* [Silent] Swallow. -> !over
== thanks
That is what I like. A reader.
* [Polite] Fold the napkin. -> !over
== pity
Then no napkin. Pity. It was a good one.
* [Silent] Watch the good napkin go. -> !over

# double | Mr. Pym, holding the wrong man | likes Truth 20, Lie 0, Polite 10
== open
Good evening. We have just found somebody we were looking for, and now that I see you beside him, I am less happy than I was. He says his name is Neville. He says that he sells curtains. You do look alike. Do you know him?
* [Silent] Say nothing. Let Neville explain. {heat -25; fact neville_taken} -> gone
* [Lie 65] "Never seen him. But he does look guilty." {fact neville_taken} -> gone2 | doubt
* [Truth 60] "Let him go. You want me." {fact neville_saved} -> brave | brave2
* [Joke 60] "He sold me curtains. They are awful, but it is no crime." {fact neville_saved} -> curtains | doubt
== gone
Neville looks at you over his shoulder the whole way to the door. He has very sad eyes. He really does look like you.
* [Silent] Look at the floor. -> !over
== gone2
! heat -30
Yes. Yes, he does, does he not. Come along, Neville. Bring the samples.
* [Silent] Try to forget the name Neville. -> !over
== brave
! heat -20
...How extraordinary. In twenty years nobody has said that in here. Neville, you may go. And you: enjoy the evening. I need to sit down and think about people.
* [Polite] "Good night, Neville." -> !over
== brave2
! heat +12
I see. That is very decent. It is also very useful to know. Good night, Neville. And good evening, you.
* [Silent] Wave to Neville. -> !over
== curtains
! heat -15
Do you know, I have a pair of those. Release the man. No, release the curtains as well.
* [Polite] Never buy curtains again. -> !over
== doubt
! heat +10
You said that quickly, and he said nothing quickly. We will let him go, and we will keep an eye on the pair of you. That is a great deal of eye for one evening.
* [Silent] Walk in the other direction from Neville. -> !over

# smoker | The smoker by the ashtray | likes Joke 10, Polite 5, Pay 15, Rude -10
== open
Cold, eh? I have been going to stop since the lamp post over there was new. You go in, or come out? It matters. The ones who come out pay better for the news.
* [Pay 90] "What is the news worth?" {if money 40; pay 40} -> news | rumour
* [Joke 60] "I am the lamp post." -> news | rumour
* [Polite 55] "Just the air, thank you." -> free | rumour
* [Silent] Stand beside him and say nothing. -> free
== news
! fact gossip
They have two in good suits tonight, and one of them has new shoes. He will not run in new shoes. If you have to choose who runs after you, choose the shoes.
~ The fat envelope goes out on Sundays. When the envelope is thin, they are all in a bad temper by six. Look at Pym's tie. Straight tie, thin envelope.
~ There is a chute for the laundry on the second floor. I am told that it is quicker than the stairs and softer than Otis.
~ Mrs. Lavender leaves by the side door at ten to one, with a bag. Do not even think about it. The bag is wool. The last one who thought about it is still picking it off.
~ The camera by the fountain sees everything except the fountain. Somebody up there likes the fish, and turns it so that it does not film them sleeping.
* [Polite] "Thank you. And stop smoking." -> !over
* [Joke] "See you tomorrow, lamp post." -> !over
== rumour
They say that the Boss was seen laughing. I do not believe it either. Go in, you are letting the cold out.
* [Silent] Go. -> !over
== free
You do not talk much. I like that. I talk, you see, so it fits. ...That blue car has been there since eight, with somebody in it. Is that yours? No? Then it is about you.
* [Polite] "Which blue car?" {fact blue_car} -> bluecar
* [Silent] Do not look at the blue car. {fact blue_car} -> bluecar
== bluecar
See, now you know something, and I have not said anything. That is the whole art. I could have been a diplomat, but it was too warm there.
* [Polite] "Good night." -> !over

# lookalike | Somebody at your elbow | likes Truth 5, Joke 10, Rude -10, Pay 10
== open
Excuse me, you are going to laugh. That false beard. Is it the "Commodore"? I have the same one at home. I have, in fact, the same one ON.
* [Joke 65] "Then one of us must go. I was here first." -> pact | awkward
* [Polite 65] "It suits you. Are you also...?" -> pact | awkward
* [Rude 40] "Walk away from me. Slowly. In a different walk." -> pact | awkward
* [Silent] Stroke your beard and wait. -> pact
== pact
I am working the left side of the room. You take the right. If they catch one of us, he says that he is the other one. They will need a week to sort it out.
* [Offer] "It is a plan, Commodore." {heat -8; fact commodore} -> !over
* [Joke] Salute with two fingers. {heat -4; fact commodore} -> !over
== awkward
! heat +6
Now two people are looking at two beards. This was not my best idea. I had better ones, but without the beard.
* [Silent] Go left. Then quickly right. -> !over

# monday | An elderly lady at the slot machines | likes Truth 20, Lie -20, Polite 10, Rude 5, Joke 10
== open
You have good hands. Sit. I come once a year and I lose exactly forty dollars, so that my brother can say that his sister loses here like everybody. What do people say about him?
* [Truth 75] "That he is frightening, and that he is lonely." -> true | false
* [Polite 60] "That he runs a clean house." -> false | false
* [Joke 65] "That he was named after the worst day of the week." -> name | false
* [Silent] Put a coin in her machine for her. -> coin
== true
! heat -15; fact monday_likes
Yes. He was a soft little boy, he cried when the ice cream fell. Do not tell him that I told you. Or do, and look at his left ear when you do it. It moves.
* [Polite] "Which ear?" {fact boss_tell} -> !over
== false
Hm. That was an answer for my brother. I am the other one. Off you go, I have eleven dollars left to lose.
* [Polite] Go. -> !over
== name
! heat -8
The worst? You have not met mine. I am Monday, dear. Mother had seven of us planned, and then she met us.
* [Truth] "I have heard of you." {fact monday_likes} -> true
* [Polite] Get up and offer her your chair. -> !over
== coin
! fact monday_likes; heat -10
Three cherries. Oh, how annoying. Now I have won, and I shall have to stay until it is gone. ...You did that on purpose. My brother's left ear moves when he lies. That is for the coin.
* [Polite] "Good luck losing." {fact boss_tell} -> !over

# bag | Otis, with a brown bag | likes Joke 5, Polite 10
== open
This is the bag. You take it from here to there. You do not open it. I also did not open it. It is a bit warm on one side. I noticed that without opening it.
* [Polite] Take the bag. Do not open it. {fact bag_closed} -> go
* [Truth 60] Open it a little. {fact bag_opened} -> cake | seen
* [Joke] Hold it to your ear. -> ear
== ear
It does not tick. I checked, for the ticking. ...It does smell of vanilla.
* [Polite] Take the bag. {fact bag_closed} -> go
* [Truth 60] Open it a little. {fact bag_opened} -> cake | seen
== cake
A cake. White icing. "Happy birthday, little ice cream." Below it, folded twice, an order for eleven silver spoons and somebody's address. You were not supposed to know any of this, and now you know which part is the secret.
* [Silent] Close it as if nobody had opened it. -> go
== seen
Hey. HEY. I said not to open it. Now I have to say that you did not, and I am bad at that. Go. Go before I practise it.
* [Polite] Go. {heat +5} -> !over
== go
Good. Straight. Like a tray. If anybody stops you, you are a caterer.
* [Joke] Be a caterer. -> !over

# window | Somebody knocks on your car window | likes Polite 10, Truth 10
== open
You promised. Drive. Not fast. Do not look at the two gentlemen behind the hedge, and do not ask me about the hat box.
* [Offer] Drive. {fact drove_passenger; heat -10} -> road
* [Rude] "Not tonight." -> no
* [Joke] "What is in the hat box?" -> hat
== hat
A hat. And page twenty. Drive, please.
* [Offer] Drive. {fact drove_passenger; heat -10} -> road
== road
Left here. ...I was Mr. Sunday's bookkeeper before Mrs. Lavender. He has a second set of books. I am sitting on them, and they are not comfortable. If you ever want to frighten him: ask how the leg was REALLY broken.
* [Truth] "How was it really broken?" {fact leg_story} -> leg
* [Silent] Keep your eyes on the road. {fact leg_story} -> leg
== leg
He fell off a carousel. A wooden horse called Lucky. Everything after that, the whole house, the whole name, is so that nobody will ever ask. Stop here. Thank you. Keep the mustard.
* [Silent] Look at the mustard. -> !over
== no
I see. Page twenty also said that. Good night.
* [Silent] Watch her walk away. -> !over
""";
}

/// <summary>Short lines the house and the evening say. Every pool is used up before a line comes again.</summary>
internal static class Lines
{
    public static readonly string[] Noticed =
    [
        "The pit boss writes something down. It is a short word.", "Somebody asks a colleague a question and does not point at you, very carefully.",
        "A waiter you have not met knows what you drink.", "A man straightens a picture that was straight.", "Your dealer says 'good luck' as if checking a spelling.",
    ];
    public static readonly string[] Drinks =
    [
        "A free drink arrives. It is larger than the ones other people get.", "\"With compliments.\" Whose, she does not say.", "Another glass. There was an umbrella in it, but it left.",
        "A drink you did not order, made the way you like it. That is the worrying part.", "\"The house insists.\" The glass insists as well.",
    ];
    public static readonly string[] Cameras =
    [
        "A camera turns its head. Not towards the plant.", "Two cameras look the same way. They agree about something.", "The little red light over the bar has found a hobby. You.",
    ];
    public static readonly string[] Scouts =
    [
        "Somebody sits down two seats away and plays without looking at the cards.", "A new guest bets the minimum and laughs at nothing. He looks at your hands.",
        "The person beside you has been reading the same menu for ten minutes. It is a drinks menu.",
    ];
    public static readonly string[] Shuffles =
    [
        "The dealer shuffles. There was half a shoe left.", "\"A fresh shoe,\" says the dealer, to a shoe that had plans.", "The cards are changed. \"Dust,\" says the dealer.",
    ];
    public static readonly string[] Limits =
    [
        "A new sign is put on your table. The number on it is smaller.", "\"Half the usual maximum from now on.\" Nobody else at the table had asked.", "The limit is half of what it was. It is a very personal sort of limit.",
    ];
    public static readonly string[] Invites =
    [
        "\"The manager would like to buy you dinner.\" It sounds like a question. Only the words do.", "A card on a small tray: \"Dinner? Now? Yours, Pym.\"", "\"Mr. Pym keeps a table free for you.\" You are standing in the middle of the word 'keeps'.",
    ];
    public static readonly string[] Doors =
    [
        "A man takes up a position beside the door, as if he had been delivered there.", "The doorman no longer looks outside.", "Somebody big has begun to like the exit.",
    ];
    public static readonly string[] Pressed =
    [
        "The staff have stopped smiling, all at the same moment. It gets colder.", "The next table goes quiet, one after the other.", "Your dealer looks at your chips, then at you, then sadly at your chips.",
    ];
    public static readonly string[] Hunted =
    [
        "Two men in good suits come towards you. They do not run. They have never had to.", "Two good suits, one direction. People step aside without knowing why.", "\"A moment of your time,\" says somebody at the other end of the room. You can read it on his lips.",
    ];
    public static readonly string[] Searching =
    [
        "They have lost you. They open doors now, politely, one after the other.", "One of them stands still and lets the room walk past him.", "They look under a tablecloth. They apologise to the tablecloth.",
    ];
    public static readonly string[] Lost =
    [
        "They shake hands with the doorman and give up for now. That face had better stay away.", "The two suits have gone back to the bar. One of them is drawing you on a napkin.", "It is quiet again. Somebody turns a page in the black book.",
    ];
    public static readonly string[] Caught =
    [
        "A hand on your shoulder. Clean nails, no hurry. \"Would you come with us? It is about your evening.\"", "\"There you are,\" says somebody, as if you were late for your own party.", "Two people are suddenly walking beside you, in step. It feels almost like being important.",
    ];
    public static readonly string[] Epitaphs =
    [
        "Knew when to stop. It was earlier.", "Here for the free drinks.", "One more hand.", "Up {0}. Down six feet.", "The odds caught up.", "Never asked why the chair was new.",
        "Left while winning, as advised.", "Beloved guest of the house.", "Good evening. All of it, nearly.", "Did not see the other man. There is always another man.",
        "Reserved for a friend of Mr. Pym.", "The beard survived.",
    ];
    /// <summary>Epitaphs that need a reason: money, disguise, first evening, long career, silence.</summary>
    public static readonly string[] RichEpitaphs = ["Up {0}. Down six feet.", "Won {0}. Could not carry it this far.", "It was only money. {0} of it."];
    public static readonly string[] MaskEpitaphs = ["So many faces. This one ran out.", "Nobody knows who lies here. That was the plan.", "The beard survived."];
    public static readonly string[] ShortEpitaphs = ["Beginner's luck.", "First evening. Loved the carpet.", "Only came in to ask the way."];
    public static readonly string[] LongEpitaphs = ["{1} evenings. Knew every waiter by name. None of them saw anything.", "A regular.", "The stool was kept free for a week."];
    public static readonly string[] LastWords =
    [
        "", "Tell Pym that the coffee was too weak.", "I would have won it back.", "It was a lovely evening. All of it, nearly.", "I will be back in a better hat.", "One more hand.", "Your bread needs ten more minutes.", "(Looked at the lights.)",
    ];
}
