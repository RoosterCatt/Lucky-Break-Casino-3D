namespace Casino.Mob;

// SPOILERS. The owner's side: cards in the same script format as the talks. A node without answers ends the card.
// Effects: cash, respect, law, stars, loyalty, rival, hidden, anger, flag x, later:card days, person Role.
internal static class FamilyTexts
{
    public const string Script = """
# welcome | Mr. Sunday, on the telephone
== open
You have the keys. I have the building. On the seventh day of every week there is an envelope, and I like it when it is a little too thick. Everything else I read in the newspaper. I do not like to read about us in the newspaper.
* [Polite] "It will be thick, Mr. Sunday." {respect +2} -> thick
* [Joke] "What if it does not fit through the letter box?" {respect +4} -> joke
* [Truth 60] "It will be fair." {flag fair} -> fair | thick
== thick
"They all say that," he says, and then there is the sound of a spoon in a cup, for quite a long time.
== joke
A pause. "Then buy a bigger letter box." You are fairly sure that you heard him smile. You are not sure that this is good.
== fair
"Fair," he says, as if he had found it in an old coat. "I knew somebody fair. He has a very nice view of the sand."

# nephew | Mr. Sunday, on the telephone
== open
My nephew Desmond needs something to do. His mother rings me every evening. I do not want her to ring me every evening. You need somebody.
* [Polite] "Send him over." {person Nephew; respect +5; flag desmond} -> yes
* [Offer 60] "Could he start in the kitchen?" {flag desmond; flag kitchen; person Nephew; respect +3} -> kitchen | yes
* [Truth] "I need people who can do something." {respect -10} -> no
== yes
He arrives with a briefcase. There is a sandwich in it, and a second briefcase.
== kitchen
"The kitchen," says Mr. Sunday slowly. "I have never thought of the kitchen." That evening the soup is the best soup that this house has ever had, and nobody knows why.
== no
"I will tell his mother that," says Mr. Sunday. "I will give her your number."

# accountant | Mr. Fenn, accountant
== open
Two copies of the books, as always. One for them, one for us. I have noticed that I am the only person who has read both. I noticed it last night, around three.
* [Pay] "You need a holiday, Mr. Fenn. A paid one." {cash -1200; loyalty +4} -> holiday
* [Rude] "Then stop reading at night." {later:fennwalks 5} -> stop
* [Offer] "You need a bigger office. With a door that locks from the inside." {cash -600; respect +1; flag fennsafe} -> office
== holiday
He sends a postcard: "It is lovely here. Everything adds up."
== stop
"Of course," he says, and closes the books, one after the other. He closes the second one more slowly.
== office
He cries a little. It is only a door, but it is his. He sleeps now. You have the feeling that he would do rather a lot for you.

# fennwalks | The night porter
== open
Mr. Fenn has not come to work. His chair is warm, his coat is gone, and the second copy of the books is not where the second copy of the books is.
* [Pay] Send somebody after him, with a train ticket and a kind word. {cash -2500; law +3} -> found
* [Rude] Send somebody after him. {respect +5; law +10; loyalty -8} -> quiet
* [Silent] Wait. He is a timid man. {law +18; anger 1} -> talks
== found
He was sitting on platform four. He had let three trains go. "I did not know which one," he says. The books are in his lunch box.
== quiet
The books come back the same night, in the rain. Nobody says anything about Mr. Fenn, and nobody sits down on his chair.
== talks
He was timid until page forty. Then somebody in a grey office gave him tea, and nobody had given him tea for years.

# senator | A man with a very good haircut
== open
The senator will be playing tonight. He does not wish to lose. He would never say that. That is why I am here, to say that he would never say it.
* [Offer] "The senator will have a lovely evening." {cash -3000; law -12; flag senator} -> wins
* [Truth] "The senator will have the same odds as everybody." {law +4; stars +0.05} -> fairplay
* [Joke 55] "Does he know that we are a casino?" {law -4} -> laugh | cold
== wins
He wins, and is surprised each time. He really has no idea. That is what makes him so good at his job.
== fairplay
He loses forty dollars, looks at his hand for a while, and says that he had almost forgotten what that was like. The man with the haircut does not say goodbye.
== laugh
"I have asked myself," says the haircut, and for one second there is a person under it.
== cold
"That was humorous," he says, and writes something down. It has the length of your name.

# rat | The switchboard
== open
Somebody in the house makes a call every Thursday at ten past four. It is short. Afterwards the police know things, for instance what we had for lunch.
* [Offer] Tell three people three different wrong things. {flag rathunt; later:ratcaught 2} -> trap
* [Rude] Shout at everybody. {loyalty -10; respect +2} -> shout
* [Pay] Have the telephone moved to Mr. Pym's office. {cash -300; law -4} -> phone
== trap
One of them hears about a party on Friday, one about a boat, one about a dentist. Now you wait and see who sends flowers to the dentist.
== shout
Everybody looks at the floor, including the ones who did it, including the ones who did not. It is a very well looked-at floor.
== phone
The calls stop. Mr. Pym says that the telephone is lonely, and that he understands it.

# ratcaught | A policeman, off duty
== open
We searched a dentist this morning. He was very surprised. He had only told one person about his new chair, he says, and nobody at all about any gold. So: whom did you tell about the dentist?
* [Rude] Fire the rat. Tonight. {flag ratout; law -8; respect +4} -> fired
* [Offer 65] Keep the rat, and choose carefully what it hears. {flag ratkept; law -15} -> kept | turned
* [Silent] Leave a cheese on the desk. {flag ratout; respect +6; law -5} -> cheese
== fired
There is a box, a plant and a very quiet lift. The plant leans towards the light as if nothing had happened.
== kept
From now on the police know everything about the wrong harbour. They get a boat for it. They seem happy.
== turned
! law +20
It works for a while. Then the police get tired of finding dentists, and come to look for themselves.
== cheese
A small one, on a saucer. By noon the desk is empty. The cheese is gone as well, which you find rather stylish.

# birthday | Mr. Pym
== open
It is Mr. Sunday's birthday on Friday. He does not celebrate it. He will be cross if somebody does it, and he will never forgive anybody who does not. I have been sick twice.
* [Pay] A cake, white icing, no speech. {cash -400; respect +7} -> cake
* [Joke 45] A wooden horse, with a bow. {respect +15; flag horse} -> horse | horsebad
* [Silent] Say nothing. Be somewhere else on Friday. {respect -4} -> nothing
== cake
He eats a slice, standing, with his back to the room. "Dry," he says. He takes the rest home. You have never seen anybody carry a cake like that.
== horse
He looks at it for so long that the waiters begin to breathe in turns. Then he asks who told you, then he says that he does not want to know. It stands in his office now. It is dusted daily.
== horsebad
! respect -10
"What," asks Mr. Sunday, "is that supposed to mean?" There is no good answer to this, and you have the time to see that.
== nothing
On Saturday there is a card on your desk: "Thank you for not coming."

# journalist | Someone from the Evening Post
== open
I am writing about luck. I have been watching for three evenings who has it here. Then I started to watch who does not have it any more, and where they go. That is the better story. Would you like to comment?
* [Polite 60] Give a tour. All the doors, even the boring ones. {law -3} -> tour | asks
* [Pay 50] "What does the Post charge for a full page? Every week?" {cash -1500} -> ads | insulted
* [Rude] Take the camera away. {law +10; stars -0.1; respect +3} -> camera
* [Truth] "Come back when you know what the question is." {later:story 4} -> later
== tour
Half a page: "Behind the Scenes: Laundry." It is a good article. For a week the guests ask to see the laundry.
== asks
! law +6
"And that door?" That is the one door you had not thought about. "Brooms," you say. "Thirty square metres of brooms?"
== ads
A full page every Saturday. The story about luck now appears in the gardening section, and it is about clover.
== insulted
Now there is a second story, and it begins with the words "Asked about it, the manager reached for a wallet."
== camera
There were no pictures in it. There were pictures in the other one.
== later
"I will," says the Post. You realise that this was a promise.

# story | The Evening Post, page one
== open
"WHERE LUCK GOES TO SLEEP." It has a drawing of sand. It does not name anybody. It names a street, a colour of car, and how many people have asked about it since spring.
* [Pay] A donation for the roof of the children's hospital. A large one. {cash -4000; law -10; stars +0.1} -> roof
* [Joke 50] Hang the article in the foyer, framed. {stars +0.15; law +4} -> framed | framedbad
* [Silent] Say nothing. {law +14; stars -0.15} -> silence
== roof
Page one again. You are holding a hammer. You are holding it at the wrong end, and people like you for it.
== framed
People take photos in front of it. For a while everybody wants to lose where it is dangerous.
== framedbad
! law +8
Two men in grey coats take photos in front of it, too. They keep theirs.
== silence
Silence is read out loud in many different voices.

# marina | A person from the Marina
== open
The Marina sends its regards and a fish. It is a fresh fish. The Marina would like to say that your street and our street are nearly the same street, and that streets like to belong to somebody.
* [Pay] "How much does a street cost not to?" {cash -2500; rival -25} -> truce
* [Joke 55] Send back a bigger fish. {rival -10; respect +5} -> bigger | smaller
* [Rude] Send back the person, wet. {rival +20; respect +8; law +4} -> wet
* [Offer] "Let us share. You take the odd numbers." {rival -15; respect -5; flag shared} -> shared
== truce
"The Marina thanks you," says the person, and leaves the fish. It was never about the fish. It was quite good, though.
== bigger
Three days later there is a crate on the step, with a tuna in it and a card: "All right."
== smaller
It looked bigger in the shop. The Marina answers with a very, very small one, in a very, very big box.
== wet
The fountain was the nearest thing. It is a strong picture. They will think of it for a long time, and so will the fish.
== shared
Now you own the even side. That is also the side with the bakery, so at least there is that.

# fire | The night porter, out of breath
== open
It burns in the car park! Not much. Somebody has set fire to one single car, and it is the sign painter's, and he was painting "Marina" on it. I do not understand it either.
* [Pay] Buy the man a new car. {cash -1800; stars +0.05; loyalty +5} -> car
* [Offer 55] Let him finish the sign. Hang it over your toilets. {rival +12; respect +6} -> toilets | toiletsbad
* [Silent] Have the ash swept up, and more light put in. {cash -400} -> light
== car
He paints something on it, unasked: "Drives thanks to the Lucky Break." There are cheaper ads, but none that are so grateful.
== toilets
Three weeks of quiet, and then a hand-written letter: "Very funny. Truly. Stop it."
== toiletsbad
! rival +10; cash -900
On Monday the toilets burn.
== light
It is so bright out there now that people sit in their cars and read.

# agent | A new guest who laughs a little late
== open
There is a man at the bar who orders "one of your alcoholic beverages". He asks people how they feel about crime. When he moves, something crackles.
* [Joke] Tell him everything about the soup. In detail. {law -6} -> soup
* [Offer 55] Let him hear a very sad conversation about taxes. {law -14} -> taxes | tapes
* [Rude] Show him the door. {law +6; respect +2} -> door
* [Pay 35] "What does he earn over there?" {cash -2000; law -10; flag agent} -> bought | tapes
== soup
Forty minutes. Leek, then stock, then the question of salt. In a van outside, somebody weeps.
== taxes
Mr. Pym was magnificent. "We pay them gladly," he said with a breaking voice, "gladly!" In the van they are thinking of sending flowers.
== tapes
! law +14
The tape has four hours, and on it, very clear, somebody says your name and then laughs.
== door
"I will be back in a moment as another person," he says. It crackles.
== bought
He turns out to be called Gerald. He crackles for you now. He is still bad at it, but with more feeling.

# strike | All the dealers, standing
== open
We have a list. The list has one point: the chair in the back room. Not what it is used for. We do not know what it is used for. But the noise it makes, when people get up from it too fast.
* [Pay] A new chair. And a raise for all. {cash -1500; loyalty +12} -> raise
* [Polite 60] Oil the chair yourself, in front of everybody. {loyalty +8; respect +2} -> oil | squeak
* [Rude] "The chair stays." {loyalty -14; respect +3} -> stays
== raise
The new chair is so comfortable that two suspects do not want to leave. One finds problems in every solution.
== oil
You kneel there with a little can, and nobody says anything. It is the kind of thing that gets told on.
== squeak
! loyalty -4
It squeaks more now. It squeaks when nobody is sitting on it.
== stays
They nod and go back to the tables. For a week, all of them deal as if every card were a little too heavy.

# monday | An elderly lady with forty dollars
== open
I am his sister. I only want to see where he sits all day. You have a kind face, for this work. He was a kind boy. What do you do with people who are kind, here?
* [Truth] "We give them the laundry." {respect +3; flag monday} -> laundry
* [Polite] Show her round. Let her sit in his chair. {respect +6; flag monday} -> chair
* [Lie] "We promote them." {respect -2} -> lie
== laundry
She laughs so much that she has to hold on to a slot machine. It pays out. She is furious.
== chair
Her feet do not reach the floor. "Neither did his," she says. That evening he rings you, and says nothing for a minute, and then: "Thank you." It is the longest minute of your life.
== lie
"Of course you do," she says, and pats your hand. She pats it the way one closes a drawer.

# painting | Two men with something flat
== open
This has to hang somewhere for a month. Not in a cellar, the cellar is where they look. It should hang where everybody sees it. Do not read the name in the corner.
* [Offer] Hang it in the foyer. {respect +6; law +5; later:paintingback 6} -> hang
* [Joke 60] Hang it in the foyer, upside down. {respect +8; law +2; later:paintingback 6} -> upside | hang
* [Truth] "No. I have read the name." {respect -6; law -3} -> no
== hang
On the first evening a professor stands before it for an hour. "An excellent copy," he says. You thank him from the bottom of your heart.
== upside
It is better like that. A critic writes that the house has taste. He was here for the shrimps.
== no
"Nobody reads any more," says one of the men sadly, and they carry it away, very carefully, like something that belongs to somebody.

# paintingback | The same two men
== open
We have come for it. The gentleman is very satisfied. He says, though, that this one has shrimp sauce in the corner, and his did not.
* [Pay] "That is the varnish." Pay for the cleaning. {cash -700; respect +2} -> varnish
* [Joke 55] "The value has gone up." {respect +4} -> up | varnish2
== varnish
They look at the varnish. They smell the varnish. They take the money.
== up
They ring somebody up. They nod. It has gone up.
== varnish2
! cash -500; respect -3
They ring somebody up. They do not nod. They take the painting and also a rather nice lamp.

# desmond2 | Desmond
== open
Can I ask something? I have an idea. We could have an evening where nobody gets frightened. Just one. Not even me. People would come, I think. My mother would come.
* [Offer] "Do it. You are in charge." {cash -800; stars +0.2; flag desmondtwo; loyalty +6} -> doit
* [Joke] "And what do we do with the chair?" {flag desmondtwo; stars +0.1} -> flowers
* [Rude] "Count the napkins, Desmond." {loyalty -4} -> napkins
== doit
There are lanterns. Somebody dances with Otis. The takings are the third-best of the year, and Mr. Pym has apologised to nobody for four hours.
== flowers
"I put a plant on it," says Desmond. "It looks happier." You go and look. The plant looks happier. The chair, too.
== napkins
"Four hundred and nine," says Desmond at once. He has counted them all already. He counts them when he is sad.

# desmond3 | Desmond, in a suit that fits
== open
My uncle asked me what I would change, if it were mine. I said the light in the corridor. He said nothing for a long time, and then he asked me which bulb. I think that I am supposed to tell you that. Are you angry?
* [Truth] "No. You have good light in you, Desmond. Take the corridor." {flag desmondthree; respect +4; loyalty +8} -> corridor
* [Joke] "Which bulb?" {flag desmondthree; loyalty +4} -> bulb
* [Rude] "This is my house." {respect -4} -> mine
== corridor
The bulb is warm white. Guests stop there, and do not know why. You begin to see who will be sitting in the big chair one day, and it is not at all the person whom everybody is watching.
== bulb
You spend an hour with him on a ladder. Afterwards it looks like a place where somebody is expected.
== mine
"It is my uncle's, really," says Desmond. He is quite friendly about it. That is new.

# lostnight | The count room
== open
We are eleven thousand too rich. We have counted three times. Nobody lost it, nobody misses it. There is a note in it: "Sorry. It was a good system, but I could not sleep."
* [Truth] Put it all into the envelope. {respect +10; flag honestfind} -> envelope
* [Silent] Put it into your drawer. {hidden 11000; anger 0} -> drawer
* [Offer] Share it with everybody who was there. {loyalty +18} -> share
== envelope
"Eleven thousand too much," says Mr. Sunday on the telephone. "Nobody has ever made a mistake in that direction." He seems worried about you.
== drawer
It fits exactly. It is as if the drawer had known. The note you keep as well. Sometimes you read it at about three.
== share
For a week nobody is ill. Somebody puts flowers in the count room. The count room has no window, so they are paper flowers, but still.

# cat | Mrs. Lavender
== open
The cat has had kittens in the vault, dear. Four. On the fives. The time lock does not open before Tuesday, and she has everything that she needs, except that she does not have a name.
* [Joke] "Interest." {stars +0.05; loyalty +5} -> interest
* [Polite] "Call her Lavender." {loyalty +4; flag lavender} -> lavender
* [Rude] "Get them out." {loyalty -8} -> out
== interest
And the kittens are called Four Per Cent, all of them. Guests ask for them. One lives at the cage now and has bitten a card counter.
== lavender
She does not say anything. She knits all night. In the morning there are five very small scarves.
== out
You are looked at. By Mrs. Lavender, by Otis, by a cat, on the longest walk from a vault to a door.

# bettor | The Marina's boss, on a paper napkin
== open
"One bet, between houses. The next guest who comes in through your door: does he sit down at the slots, or at a table? The loser says one friendly thing about the other, in public."
* [Offer 50] "Slots." -> won | lost
* [Offer 50] "A table." -> won | lost
* [Polite] "I do not gamble." {respect -2; rival -4} -> no
== won
! rival +4; respect +6
On Saturday there is an ad in the Post: "The Lucky Break has very clean ashtrays. The Marina." You can see what it cost them.
== lost
! respect -4; rival -6
You say on the radio that the Marina has a nice view. It has. It is turned towards you.
== no
The answer comes on a second napkin: "In THAT house?" You have to admit that it is a good point.
""";

    public static readonly IReadOnlyDictionary<string, TalkScript> Cards = TalkBook.Read(Script);

    /// <summary>Which cards may come by themselves, from which day, and which flag they need. The rest is called by other cards.</summary>
    public static readonly (string Id, int From, string Flag)[] Deck =
    [
        ("nephew", 2, ""), ("accountant", 4, ""), ("senator", 6, ""), ("rat", 5, ""), ("birthday", 8, ""), ("journalist", 7, ""), ("marina", 3, ""), ("fire", 11, ""),
        ("agent", 9, ""), ("strike", 10, ""), ("monday", 12, ""), ("painting", 8, ""), ("desmond2", 12, "desmond"), ("desmond3", 20, "desmondtwo"), ("lostnight", 15, ""), ("cat", 13, ""), ("bettor", 9, ""),
    ];

    // ---- Clues about people at the tables ----
    public static string[] Clues(VisitorKind k) => k switch
    {
        VisitorKind.Counter => ["Bets small, small, small, and then suddenly not.", "Has not touched the drink since nine. The ice has given up.", "Looks at the cards that are already gone.", "Went to the washroom exactly when the shoe was new."],
        VisitorKind.Crew => ["Someone behind the table folds the arms, and the bet goes up.", "Two people who do not know each other laugh at the same time.", "Never sits down at a cold table. How does one know that from the door?", "Touches an ear. Over there, somebody else touches a nose."],
        VisitorKind.PastPoster => ["The stack was four chips high. After the ball fell, it is six.", "Always spills something at the moment of the result.", "Long sleeves, in this heat, and very fast fingers.", "The dealer remembers a different bet. The dealer is usually right."],
        VisitorKind.ChipForger => ["The blue on two chips is a little too happy.", "Buys in for nothing, and cashes out for something.", "One chip rolls differently from the others.", "Pays only with chips, even at the bar, even for matches."],
        VisitorKind.BentDealer => ["The dealer and this guest never look at each other. At all.", "Wins only when the same dealer is there.", "The dealer pays out before the others have finished counting.", "They live in the same street. Both said 'what a coincidence'."],
        VisitorKind.Spy => ["Asks when the guards change, and says it is because of the parking.", "Plays with the Marina's matches on the table.", "Counts doors. Out loud, once, by mistake.", "Draws on a napkin. It is not a flower."],
        _ => ["Wins, says 'ooh', and looks for somebody to tell.", "Bets the birthday of the cat.", "Has asked twice what 'hit' means.", "Kisses every chip. The chips have stopped minding.", "Bets big when the song is good."],
    };
    /// <summary>What anybody may do, guilty or not.</summary>
    public static readonly string[] VagueClues =
    [
        "Does not like being looked at. Who does?", "Checks the clock a lot. There is no clock. Checks where one would be.", "Tips badly and says sorry for it.",
        "Has been here three nights in a row. So have the plants.", "Smiled at the camera.", "Left a jacket on the chair and came back in a different one.",
    ];

    public static readonly string[] FirstNames = ["Abel", "Bea", "Cass", "Dora", "Emil", "Flo", "Gus", "Hattie", "Ivo", "June", "Kit", "Lou", "Mabel", "Ned", "Olive", "Percy", "Quentin", "Ruth", "Sol", "Tilda", "Una", "Vic", "Wanda", "Yorick", "Zelda"];
    public static readonly string[] LastNames = ["Ash", "Bramble", "Crumb", "Dunn", "Elder", "Finch", "Grubb", "Hollow", "Inch", "Jolly", "Kettle", "Loam", "Marsh", "Nettle", "Oakes", "Pickle", "Quick", "Rook", "Sprat", "Thimble", "Underhill", "Vole", "Wick", "Yarrow"];

    /// <summary>Traits of people on the payroll: name, what one sees, loyalty, nerve and greed on top.</summary>
    public static readonly (string Name, string Text, int Loyalty, int Nerve, int Greed)[] Traits =
    [
        ("Loyal to a fault", "The fault is not asking questions.", 25, 0, -10), ("Expensive shoes", "On this pay. You noticed the shoes. You were supposed to.", -10, 5, 30), ("Baker's hands", "Very strong. Very careful with dough.", 15, 10, -15),
        ("Faints", "Only at needles. Mrs. Lavender has a great many needles.", 5, -30, 0), ("Never blinks", "It is a medical thing. Nobody has to know that.", 0, 30, 0), ("Knows everybody", "It works in both directions.", -5, 0, 5),
        ("Two phones", "One rings on Thursdays.", -20, 5, 15), ("Writes poems", "About work. They rhyme with 'sand' rather often.", 10, -10, -10), ("Has a system", "For horses. The horses have one, too.", -5, 0, 25),
        ("Somebody's cousin", "Nobody remembers whose, so nobody dares to ask.", 5, 0, 5), ("Sleeps standing up", "It looks exactly like being on guard.", 5, 10, 0), ("Wants your chair", "Says it with a laugh. The laugh ends a little too early.", -15, 20, 15),
    ];
}
