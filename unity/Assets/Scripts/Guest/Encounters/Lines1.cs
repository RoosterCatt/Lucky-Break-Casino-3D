namespace Lbc.Meet
{
    // How to write an encounter
    //   === id | theme | small, scene or big | when | cast | options
    //   when     words joined by + must all hold, commas separate the alternatives. Things the player does: bump hover stare block between queue seat stool enter
    //            talk bigwin jackpot. States: walk table felt slot round pause winning losing fresh broke rich warm cold back hot foe pal newface late, zone ids, !not
    //   cast     A=near (the person it is about), mate, walk, walk:f, walk:m, guard, boss, waitress, dealer, bartender, cashier, seat, foe, pal, ghost, new:<regular>
    //   options  w2 weight, pause300 seconds before it may come again, seat (at a table), again (more than once an evening), story
    //   name:                         a node; the first one starts
    //   A: text / other wording       A speaks (P = the player). {A} name, {s} {m} {l} small, middle, large sum, {won} last win
    //   ? cond -> node   % 30 -> node   -> node   end = over
    //   *word args                    stage direction, see Engine.Act and Show.cs
    //   > Tone [if cond] [pay m] | text / other wording -> node        an answer, up to four
    //   ~ node                        no answer in time (else "silent"); the node "away" is played when the player walks off
    internal static partial class Lines
    {
        internal const string Common = @"
=== common | Shared | small | never | |
won:
  *crowd gasp
  A: Fine. The floor and I needed to talk anyway. / I am not down. I am resting. / Tell nobody it was one punch. Tell them nine.
  *call G guard
  ? began -> wonbad
  G: We saw it. You only finished it. Neatly, too. / Relax. The whole room watched it start, and it was not you.
  *warmth 1
  G: Have something at the bar. It is taken care of. In this house most things are.
  -> end
wonbad:
  G: That was a guest. You broke a guest. / Impressive. Also not allowed.
  -> trouble
lost:
  *shake 3
  *crowd gasp
  A: And stay humble! / Anybody else want a refund? / That is for my mother. She does not know you, but still.
  *call G guard
  ? began -> trouble
  G: Up you come. Slowly. That one is leaving through the kitchen. / Still got your teeth? Good. We only insure the carpet.
  *exit A
  *gain s for the shock
  G: Here is {s} for the shock. You slipped. We agree that you slipped.
  -> end
guards:
  *call G guard
  G: Enough. Both of you. Look at me. Now look at the floor. / That is long enough. People are trying to lose money here.
  A: They started it! / I was winning that.
  -> trouble
ran:
  A: Yeah, run! Good shoes! / Come back! I was just warming up! / That is what I thought!
  *mood A cheer
  *warmth -1
  -> end
hands:
  A: What, already? I took my watch off for this. / Hands up? This is not a bank.
  *call G guard
  G: Smart hands. Keep them where they are clean.
  ? began -> trouble
  *like A 1
  -> end
trouble:
  ? house -> warned
  G: Second time tonight. The furniture fund thanks you for {m}. / We talked about this. It is {m} now. Next time I will not be the one who comes.
  *pay m for the damage
  *guard fight
  *warmth -2
  -> end
warned:
  G: This is the friendly talk. We only have one of those. / The people who own this place love quiet evenings. Let us give them one.
  *guard fight
  *warmth -1
  -> end
";
        internal const string Floor = @"
=== bump.plain | Bumps | small | bump+!run | A=near | w5 pause8 again
start:
  ? again -> twice
  ? enemy -> foe
  ? friend -> pal
  *turn A
  *gesture A 0
  ? drunk -> tipsy
  ? mild -> mild
  ? proud -> proud
  A: Watch it. / Hey! Eyes front. / There is a whole floor, you know. / Excuse you. / Did I order a shoulder? / I was standing here. Since Tuesday. / Pick a lane.
  -> end
mild:
  A: Oh! Sorry. Wait, why am I sorry? / No harm done. I bounce. / Careful, love, I am mostly soup. / Oops. Shall we dance?
  -> end
proud:
  A: Do you know what this jacket costs? More than your evening. / How dare you. In front of people. / One apologises. That is how one does it.
  -> end
tipsy:
  A: Whoa. Did you move, or was that me? / There are two of you, and both are rude. / Easy! I only just got the floor to hold still.
  -> end
twice:
  *heat A 1
  A: You again? / That is twice now. I keep count, you know. / Are you collecting me? / Once is clumsy. Twice is a hobby.
  -> end
foe:
  *heat A 1
  A: Of course it is you. / Touch me again and we both miss dinner.
  -> end
pal:
  A: Ha! Careful, partner. / For you, I am furniture. Go on.
  -> end

=== bump.drink | Bumps | scene | bump | A=near | w3.2 pause1500 again
start:
  *turn A
  *sound glass_clink
  *arms A hip
  A: My drink! That was half a drink, and now it is a shirt. / Wonderful. I am wearing a sour cherry. / How dare you! This was a full glass and a clean evening!
  > Polite [pay s] | I am so sorry. The next one is on me. / My fault. Let me pay for that. -> paid
  > Joke | It suits you. Brings out the ice. / On the bright side, your shirt is lucky now. -> joke
  > Rude | Then do not park it in the aisle. / You were holding it like a trophy. -> rude
  > Ignore | (Walk on as if nothing happened.) -> ignore
  ~ ignore
paid:
  ? hot -> paidhot
  A: Well. That is decent. People usually blame the carpet. / Oh. An adult. I did not expect that in here.
  *like A 2
  *mood A talk
  -> end
paidhot:
  A: Fine. But I am going to complain to my friends about you anyway.
  -> end
joke:
  ? angry -> jokebad
  A: Ha! All right. That was worth a cherry. / You idiot. Go on, before I start liking you.
  *like A 1
  -> end
jokebad:
  A: Are you laughing? With my drink on my shoes?
  > Polite | No. Sorry. It was a bad joke. -> cool
  > Bribe [pay m] | Here. For the shirt, the shoes and the memory. -> bought
  > Threaten | I can laugh louder. Want to hear? -> square
  ~ ignore
rude:
  *heat A 1
  ? boil -> square
  A: In the aisle? I was breathing in the aisle! Say sorry. Now.
  > Polite | You are right. Sorry. -> cool
  > Bribe [pay s] | Here is {s}. Buy a bigger glass. -> bought
  > Rude | Sorry you are so wide awake. -> square
  > Threaten | Or what? -> square
  ~ ignore
cool:
  A: Good. See? That cost you nothing. / Apology taken. Stain stays.
  *heat A -2
  -> end
bought:
  A: I should be insulted. Give me a second. No, I am fine. / Money dries faster than cotton. Deal.
  *like A 1
  -> end
square:
  *arms A hang
  *film
  A: Hold my ice. / That is it. You and me, right here on the ugly carpet.
  *began
  *fight A
ignore:
  *heat A 1
  A: Hello? I am dripping! / Unbelievable. A ghost with elbows.
  *like A -1
  -> end
away:
  A: Walk faster, coward! I know your shoes now! / And off it goes. Did everybody see that?
  *like A -1
  -> end

=== bump.run | Bumps | small | bump+run | A=near | w6 pause20 again
start:
  *turn A
  *step A back
  A: No running! This is a casino, not a fire drill! / Where is the race? / Whoever you are running from, tell them I helped! / Slow down! The money is not going anywhere. Well, yours is. / Somebody won? Somebody died? What is it? / Mind my hip! It is the good one!
  *heat A 1
  ? hot -> hot
  -> end
hot:
  A: Next time I leave a foot out.
  -> end

=== bump.two | Bumps | scene | bump | A=near B=mate | w1.3 pause900
start:
  *turn A
  *turn B
  A: Did you see that? Straight into me!
  B: I saw it. On purpose, that was. / I saw nothing. You were in the way, dear.
  A: What do you say to that?
  > Polite | I am sorry. To both of you, to be safe. -> sorry
  > Joke | Your friend is right. Whichever of you is right. -> split
  > Rude | I say you two make a fine speed bump. -> rude
  > Lie | Somebody pushed me. The one over there. -> lie
  ~ split
sorry:
  B: Oh, that was nice. Why do you never apologise like that?
  A: Because I am never wrong. We covered this.
  -> end
split:
  A: Which one? You said I was right!
  B: I said nothing of the kind. I never do. You would write it down.
  *mood A talk
  *mood B talk
  A: Forty years. Forty years of this.
  -> end
rude:
  A: Speed bump!
  B: Well. It did slow down a little.
  *mood B clap
  *like A -1
  -> end
lie:
  ? nosy -> caught
  A: Which one? The one in the hat? I knew it. Hats.
  *leave A
  B: Now there will be a scene. You have no idea what you started.
  -> end
caught:
  A: There is nobody there. That is a plant.
  B: Blaming a plant. I like this one.
  -> end

=== hover.look | Slot manners | scene | hover | A=near | w4 pause200 again
start:
  *look A
  ? friend -> friend
  ? known -> known
  *wait 1.6
  *look A
  *arms A hip
  A: Can I help you? / Do you mind? / You are breathing on my luck. / Is there a queue I do not know about? / I can feel you reading over my shoulder.
  > Polite | Sorry. I only wanted to see how it runs. -> polite
  > Joke | I am the draught. Ignore me. / I come with the machine. -> joke
  > Rude | It is a free floor. / I am waiting until you are broke. -> rude
  > Ignore | (Stay right where you are.) -> stay
  ~ stay
friend:
  A: Oh, it is you. Come closer, it only pays when somebody watches.
  *mood A talk
  -> end
known:
  A: You again. Do I have a sign on my back?
  > Joke | It says: please stare. -> joke
  > Polite | Just saying hello. -> polite
  > Rude | It says: loses a lot. -> rude
  ~ stay
polite:
  ? hot -> politehot
  A: It runs like all of them. Downhill. But sit, if you like. / It eats a dollar, it sings a song. That is the whole mystery.
  *like A 1
  -> end
politehot:
  A: You have seen it. Now see something else.
  -> end
joke:
  ? angry -> cover
  A: Ha. Then blow on the seven, will you? / A draught with opinions. All right, one spin, then off you go.
  *gesture A 4
  *wait 1.5
  % 35 -> lucky
  A: Nothing. You are a very bad draught.
  -> end
lucky:
  A: It paid! Did you see? You stay exactly where you are! / Two cherries and a bell! What are you doing tomorrow?
  *mood A cheer
  *like A 2
  -> end
cover:
  *gesture A 1
  A: There. Now I am covering the screen. Enjoy my hand.
  *like A -1
  -> end
rude:
  *heat A 1
  ? boil -> up
  A: Listen, vulture. This machine and I have history. Go and circle somewhere else. / I have four hundred in this thing. If I leave, I leave with the lever.
  > Polite | All right, all right. I am leaving. -> leaving
  > Joke | Four hundred? You could have bought a nicer machine. -> up
  > Threaten | Move, before I move you. -> up
  > Bribe [pay s] | {s} for the seat. -> sell
  ~ stay2
stay:
  *look A
  *wait 1.5
  A: Still there. You are bad luck with a coat on. / I am going to lose this spin, and it will be your fault. / Do you also watch people eat?
  *heat A 1
  > Polite | Point taken. Good luck. -> leaving
  > Joke | I never miss a sad film. -> up
  > Ignore | (Say nothing. Lean closer.) -> stay2
  ~ stay2
stay2:
  A: Miss! Can somebody take this one away? It is haunting me! / Attendant! There is a person on my neck!
  *crowd look
  *call G guard
  G: Good evening. The owners like their guests relaxed. You are making this one less relaxed.
  > Polite | Of course. No trouble. -> gpolite
  > Lie | We are old friends. Tell him! -> glie
  > Rude | Do the owners pay you to talk like that? -> grude
  ~ gpolite
gpolite:
  G: Thank you. Two steps back is a very healthy distance here.
  -> end
glie:
  A: I have never seen this person in my life, and I would like to keep it that way.
  *suspect lie 2
  G: Old friends. Lovely. Now be friends from over there.
  -> end
grude:
  G: No. That part I do for pleasure.
  *suspect rude 2
  *warmth -1
  -> end
leaving:
  A: Thank you. See? We can all be civilised. / Good. And take the cold air with you.
  *heat A -1
  -> end
sell:
  ? proud -> nosell
  A: For {s}? It is all yours. It never loved me. / Done. Between us, it is empty. I mean, full. Very full.
  *leave A
  -> end
nosell:
  A: Keep it. I will not be bought off a stool for {s}. Well. Not for {s}.
  -> end
up:
  *film
  A: Right. Now I am standing up. You made me stand up. I hate standing up.
  > Polite | Sit down, please. I am sorry. -> down
  > Joke | Look at that. Legs. -> square
  > Threaten | Good. Closer to the floor I will put you on. -> square
  > Ignore | (Hold up both hands and step back.) -> down
  ~ square
down:
  A: That is what I thought. Now I have lost my rhythm. / Good. My knees thank you. I do not.
  *like A -1
  -> end
square:
  A: Nobody stands behind me. Not my boss, not my dentist, not you!
  *began
  *fight A
away:
  A: And stay away! I have eyes in my neck now! / Finally. Air.
  -> end

=== hover.charm | Slot manners | scene | hover | A=near | w2 pause600
start:
  *look A
  *mood A cheer
  A: Do not move! I won twice since you came. / Stay! Whatever you are, it is working. / You! You are my rabbit's foot. Do not even blink.
  > Joke | My fee is half. -> half
  > Polite | Happy to help. One more spin. -> spin
  > Rude | I am nobody's rabbit. -> rude
  > Ignore | (Step to the left, slowly.) -> left
  ~ spin
half:
  ? funny -> halfok
  A: Half? Rabbits get carrots. / Half! You are a mob with one member.
  -> spin
halfok:
  A: Ten per cent and my undying respect. Now hush, it is thinking.
  -> spin
spin:
  *gesture A 4
  *wait 2
  % 45 -> hit
  A: Nothing. What did you do? You did something with your face. / Gone. You are used up. Next!
  -> end
hit:
  *mood A cheer
  *sound slot_win_small
  A: THREE BELLS! Here, take this, take it, it is your cut! / It paid again! I am keeping you! Here, buy yourself a carrot!
  *gain s for luck
  *like A 3
  -> end
rude:
  A: See? Now it is offended. You offended the machine.
  -> end
left:
  A: The LEFT side is worse! Come back! No! Too late. It noticed.
  *mood A slump
  -> end
away:
  A: Do not leave me! It was going so well with us!
  -> end

=== hover.teach | Slot manners | scene | hover | A=near | w1.6 pause900
start:
  *look A
  A: You are watching because you want to know the trick. Do not deny it.
  > Polite | Is there one? -> trick
  > Joke | The trick is owning the machine. -> own
  > Rude | The trick is leaving. Try it. -> rude
  ~ trick
trick:
  *mood A talk
  A: You tap the glass twice. Then you say: evening, sweetheart. Then you lose, but politely.
  % 40 -> knows
  A: I have done it for nine years. I am down one house.
  -> end
knows:
  A: My cousin does it louder. He is down two.
  -> end
own:
  A: Ha! You did not hear this from me, but the ones who own it have never pulled that lever. Not once.
  *suspect questions 1
  *like A 1
  -> end
rude:
  A: Leaving. I tried that in the spring. It did not take.
  -> end
away:
  A: Two taps! Remember the taps!
  -> end

=== stool.mine | Slot manners | scene | stool | A=near | w3 pause60 seat again
start:
  *turn A
  A: Excuse me. That was my chair. It is still warm. That warmth is mine. / I get up for one second and somebody moves in. / I was just warming that one up. Four hours I was warming it up!
  > Polite [pay s] | Let me give you {s} for the warm-up. -> pay
  > Joke | It asked for somebody new. -> joke
  > Rude | Get up, lose your spot. House rule. -> rude
  > Ignore | (Face the game.) -> ignore
  ~ ignore
pay:
  A: Hm. That is more than the machine ever gave me. Good luck in there.
  *like A 1
  -> end
joke:
  ? funny -> jokeok
  A: It says that to everybody. Fine. Enjoy the next hour of nothing.
  -> end
jokeok:
  A: They always do. Seven years, and not even a goodbye.
  -> end
rude:
  *heat A 1
  A: If that thing pays you in the next ten minutes, I will scream. I am telling you now, so you are ready.
  *later 100 stool.scream A
  -> end
ignore:
  A: Fine. Do not look at me. The chair knows.
  *like A -1
  -> end

=== stool.scream | Slot manners | small | never | A=near | seat
start:
  ? fresh -> paid
  A: Still nothing? Good. I feel better than I have all week.
  -> end
paid:
  *mood A slump
  A: AAAAAH! I said I would scream! That was MY money! It has my fingerprints on it!
  *crowd look
  -> end

=== stare.who | Manners | scene | stare | A=near | w3 pause260 again
start:
  *turn A
  A: What? Is there something on my face? / Yes? No? Take a picture, it lasts longer. / Do I owe you money? Because if I do, I am somebody else.
  > Polite | Sorry. I was lost in thought. -> polite
  > Joke | I was admiring the wall behind you. -> joke
  > Rude | I have seen better faces on a dollar. -> rude
  > Lie | You look exactly like my cousin. -> cousin
  ~ quiet
polite:
  A: Happens to me at the buffet. Carry on. / Then think in another direction, please.
  -> end
joke:
  ? funny -> jokeok
  A: It is a good wall. It does not stare back.
  -> end
jokeok:
  A: The wall says you are not its type either.
  *like A 1
  -> end
rude:
  *heat A 1
  ? hot -> hot
  A: And yet you cannot stop looking. / My mother picked this face. Take it up with her.
  -> end
hot:
  *step A closer
  A: Say that again, but slower, so I can enjoy what comes after.
  > Polite | I take it back. All of it. -> back
  > Rude | On. A. Dollar. -> square
  > Joke | A big dollar. A good one. -> back
  ~ back
back:
  A: Yes, you do. Now shoo.
  -> end
square:
  A: Here comes the change!
  *began
  *fight A
cousin:
  ? drunk -> cousindrunk
  A: Which one? The handsome one or the one in prison?
  > Joke | Both. It is one cousin. -> jokeok2
  > Polite | The handsome one, of course. -> polite2
  ~ polite2
jokeok2:
  A: Ha! Then we ARE related.
  *like A 1
  -> end
polite2:
  A: Correct answer.
  -> end
cousindrunk:
  A: COUSIN! Look at you! You got a new head!
  *mood A cheer
  *like A 2
  -> end
quiet:
  A: Great. A mime.
  -> end
away:
  A: Yes, go and stare at a wheel!
  -> end

=== stare.actor | Manners | scene | stare, walk+foyer | A=near | w1.1 story
start:
  *turn A
  *come A
  *mood A cheer
  A: No. NO. It is you! From the film! With the boat!
  > Polite | I think you mean somebody else. -> modest
  > Lie | Guilty. But keep it down, please. -> lie
  > Joke | Which film? I did all my own drowning. -> lie
  > Rude | Go away. -> star
  ~ modest
modest:
  A: Modest! They are always modest! I read that about you!
  > Lie | All right. It is me. -> lie
  > Polite | Honestly. I sell carpets. -> carpets
  ~ carpets
star:
  A: That voice! That is exactly how you said it to the captain!
  -> sign
lie:
  *crowd look
  A: I knew it! I cried when the boat went down. Not the people. The boat.
  -> sign
sign:
  A: Sign something! Anything! Sign this chip!
  > Polite | To my biggest fan. There. -> signed
  > Lie | My manager only allows napkins. -> napkin
  > Rude | Autographs cost {s}. -> sold
  ~ napkin
signed:
  *mood A cheer
  A: I am never playing this chip! Never!
  *later 260 stare.actor2 A
  *like A 2
  -> end
napkin:
  A: Of course. The napkin years. I understand. Say no more.
  *later 260 stare.actor2 A
  -> end
sold:
  A: Only {s}? For the boat? Here!
  *gain s for an autograph
  *suspect trick 1
  *later 260 stare.actor2 A
  -> end
carpets:
  A: Carpets. So you are preparing for a role. Say nothing. My lips are sealed.
  *leave A
  -> end
away:
  A: And no stunt double for the walking!
  -> end

=== stare.actor2 | Manners | scene | never | A=near | story
start:
  *come A
  A: Quick question. My sister just called. She says you drowned in that film. For good.
  > Joke | It took weeks to dry. -> funny2
  > Polite | I told you, I am not that person. -> truth
  > Lie | Movie magic. They glued me back together. -> funny2
  > Bribe [pay s] | Here is {s}. We never met. -> hush
  ~ truth
funny2:
  A: That is what I told her! She never understood art.
  *like A 1
  -> end
truth:
  A: So I have the signature of a stranger. On my last chip.
  *mood A slump
  A: You know what? I am going to play it. If it wins, you ARE famous.
  -> end
hush:
  A: Oh, NOW I believe you. Only the real ones pay.
  -> end
away:
  A: Even walks like him. Remarkable.
  -> end

=== block.way | Manners | small | block | A=near | w3 pause150 again
start:
  *turn A
  A: Are you a door? Because you are not opening. / You are standing in the traffic, friend. / Is this a guided tour or can we pass? / Some of us are trying to lose money over there. / Excuse me, are you part of the furniture? Then somebody should polish you.
  -> end

=== between.talk | Manners | scene | between | A=near B=mate | w3 pause400 again
start:
  *turn A
  *turn B
  A: And then she said, and you will not believe this... Hello? / So the doctor looks at it, and he goes pale, and... can I help you?
  B: There is somebody in our conversation.
  > Polite | Excuse me. Just passing through. -> pass
  > Joke | Go on. What did she say? -> go
  > Rude | I have heard better stories from a slot machine. -> rude
  > Ignore | (Nod slowly, as if it made sense.) -> nod
  ~ nod
pass:
  B: They all just pass through.
  A: Where was I? The doctor. No, wait. The dog.
  -> end
go:
  ? dry -> private
  A: She said: that is not a horse, that is my husband.
  *mood B clap
  B: Every time! I die every time!
  *like A 1
  -> end
private:
  A: It is a family matter. You are not on the list.
  -> end
rude:
  A: Then go and stand between two of those.
  *like A -1
  -> end
nod:
  B: Who is that?
  A: No idea. I think it is with the house. Talk about the weather.
  B: Lovely ceiling we are having.
  -> end
away:
  -> end

=== queue.push | Manners | scene | queue | A=near | w3 pause500 again
start:
  *turn A
  *arms A hip
  A: The line starts back there. Behind the plant. / Oh, are we inventing a new line? / I have been here since my card still had money on it.
  > Polite | Sorry, I did not see it. After you. -> polite
  > Joke | I only want to borrow. That is a different kind of sad. -> joke
  > Bribe [pay s] | {s} for your place. -> buy
  > Rude | You looked like you were decoration. -> rude
  ~ rude
polite:
  A: Thank you. A person with a spine and ears. Rare.
  -> end
joke:
  A: Ha. No. We are all here for the same kind of sad. Back of the line.
  -> end
buy:
  A: Sold. I was only standing here for the company.
  *step A back
  -> end
rude:
  *heat A 1
  A: Everybody! This one thinks they are first!
  *crowd look
  ? boil -> square
  A: See that? That is eleven people hating you. It will feel warm in a minute.
  *like A -1
  -> end
square:
  A: Behind the plant, or INTO the plant!
  *began
  *fight A
away:
  A: And THAT is how a line works.
  -> end
";
    }
}
