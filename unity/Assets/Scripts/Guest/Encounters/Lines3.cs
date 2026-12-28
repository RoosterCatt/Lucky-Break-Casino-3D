namespace Lbc.Meet
{
    internal static partial class Lines
    {
        internal const string House = @"
=== trick.pocket | Tricks | scene | walk+!broke | A=new:archie | w2.6 story
start:
  *come A
  *shake 1
  *sound chip_slide
  A: Oh! So sorry! My fault entirely! What a lovely coat! Good evening!
  *steal m gone from your pocket
  *leave A
  *wait 2.5
  P: Wait. My pocket.
  > Rude | Stop! Thief! -> shout
  > Polite | (Walk after him, quietly.) -> chase
  > Lie | (Tell a guard.) -> guard
  ~ later
shout:
  *crowd look
  A: Who? Where? Terrible! You can trust nobody!
  *call G guard
  G: A thief. In OUR house. That is very brave of him. Or very new.
  -> caught
guard:
  *call G guard
  G: Describe the hand.
  > Polite | Fast. Polite. Smelled of peppermint. -> caught
  > Joke | It was in my pocket. We were not introduced. -> caught
  ~ caught
caught:
  *gain m your money is back
  *exit A
  G: Here is your {m}. He will wash glasses for us until he has learned whose pockets these are.
  > Polite | Go easy on him. -> easy
  > Rude | Good. Hot water. -> hot2
  ~ hot2
easy:
  *like A 3
  *warmth 1
  G: Easy. That is a funny word. I will pass it on.
  -> end
hot2:
  *like A -3
  G: The hottest.
  -> end
chase:
  *come A
  A: Ah. You are quick. Most people need until the taxi.
  > Threaten | My money. Now. -> give
  > Joke | You forgot my watch. -> joke
  > Bribe | Half, and you teach me that. -> teach
  ~ give
give:
  *gain m your money is back
  A: Take it, take it. No hard feelings. It is a beautiful coat, I meant that.
  *suspect threat 2
  *like A 1
  -> end
joke:
  A: I looked at the watch. I left you the watch out of pity. ... Here. I cannot rob somebody I like.
  *gain m your money is back
  *like A 3
  -> end
teach:
  *gain s half of it back
  A: Lesson one: be sorry first. People check their feelings, never their pockets.
  *suspect cheat 4
  *flag pocket
  *like A 3
  -> end
later:
  *flag robbed
  *later 330 trick.pocket2 A
  -> end
away:
  *later 330 trick.pocket2 A
  -> end

=== trick.pocket2 | Tricks | scene | never | A=near | story
start:
  *come A
  A: I believe we have met. You had more money then.
  > Threaten | You have ten seconds. -> give
  > Joke | And you had less. -> joke
  > Polite | I hope it helped. -> shame
  ~ shame
give:
  *gain m your money is back
  A: Nine more than I need. Here.
  -> end
joke:
  A: Ha! I tried to spend it, you know. It lost at once. Your money has no talent. Here is what is left.
  *gain s what is left
  *like A 2
  -> end
shame:
  *mood A slump
  A: Oh, do not do that. Do not be NICE. Take it. Take it all. And my peppermints.
  *gain m your money is back
  *gain s and some more
  *like A 3
  -> end

=== trick.wallet | Tricks | scene | walk | | w2.8 story
start:
  *item wallet taken left 28 A wallet lies on the floor
taken:
  P: Heavy. There is {l} in here, and a photo of a boat. / {l}. And a card that says: if found, please be kind.
  > Polite | (Look for the owner.) -> owner
  > Lie | (Put it in your pocket.) -> keep
  > Polite | (Give it to a guard.) -> guard
  ~ owner
owner:
  *call A walk
  A: My wallet! You have my wallet! I was already practising how to tell my wife!
  > Polite | It is all there. -> honest
  > Joke | I gave the boat a kiss. -> honest
  > Bribe | I believe there is a finder's fee. -> fee
  ~ honest
honest:
  *gain s a finder's thanks
  *like A 4
  *warmth 1
  A: All of it? In HERE? Take this, please. And do not tell anybody you are honest. They will use it.
  -> end
fee:
  *gain m a finder's fee
  *like A 1
  A: There is always a fee. Fine. It is cheaper than my wife.
  -> end
guard:
  *call G guard
  G: You hand in a full wallet. In a casino. Are you ill?
  *warmth 2
  *suspect honest 1
  > Joke | Only on weekends. -> gjoke
  > Polite | It is not mine. -> gpol
  ~ gpol
gjoke:
  G: Get well slowly.
  -> end
gpol:
  G: That never stopped anybody upstairs. Thank you.
  -> end
keep:
  *gain l a found wallet
  *flag wallet
  *suspect theft 7
  *later 200 trick.wallet2
  -> end
left:
  *call A walk
  A: There it is! Nobody took it! What kind of casino IS this?
  -> end

=== trick.wallet2 | Tricks | scene | never | A=walk:m G=guard | story
start:
  *come A
  *come G
  A: That is the one! That one was near my wallet!
  G: The gentleman misses {l} and a boat. You see how I ask you nicely.
  > Polite [pay l] | I was about to hand it in. -> back
  > Lie | A wallet? What does it look like? -> lie
  > Joke | I only have a very small boat. -> lie
  > Bribe [pay m] | (Slip the guard {m}.) -> bribe
  ~ lie
back:
  G: About to. Those are my two favourite words.
  *warmth -1
  *like A -1
  A: My boat! ... You bent my boat.
  -> end
lie:
  *suspect lie 6
  ? cold -> found
  % 45 -> found
  G: Leather. Full. Guilty. ... My mistake, then. I have a very good memory for my mistakes.
  *like A -3
  *warmth -1
  -> end
found:
  *pay l the wallet goes back
  G: Then what is this in your left pocket? A miracle? We do not do miracles here.
  *warmth -3
  *like A -4
  -> end
bribe:
  *suspect bribe 4
  G: The gentleman must have lost it in a taxi.
  A: I came on FOOT!
  *like A -4
  -> end

=== trick.bag | Tricks | scene | walk+foyer, walk+corridor, walk+cage, walk+late | A=walk | w2 story
start:
  *prop A bag
  *come A
  A: Could you hold this for one minute? One. Do not open it. Do not shake it. Do not sing near it.
  > Polite | One minute. -> hold
  > Joke | Does it bite? -> bite
  > Rude | Hold your own problem. -> no
  ~ no
bite:
  A: Not since the operation.
  > Polite | ... Fine. One minute. -> hold
  > Rude | No. -> no
  ~ no
hold:
  *prop A none
  *leave A
  *wait 3
  P: It is warm. Why is it warm?
  *sound blip
  > Joke | (Sing, very quietly.) -> sing
  > Rude | (Open it.) -> open
  > Polite | (Wait.) -> wait2
  > Lie | (Put it behind a plant and look innocent.) -> plant
  ~ wait2
sing:
  *wait 1
  P: ... It hums along.
  -> wait2
open:
  P: A cake. With candles. And it says: SORRY ABOUT THE KNEES, UNCLE.
  *suspect questions 3
  -> wait2
plant:
  *call G guard
  G: Is that your bag behind our plant? It smells of vanilla. The last bag that smelled of vanilla cost us a window.
  > Polite | It belongs to somebody who is coming right back. -> wait2
  > Lie | What bag? -> what
  ~ wait2
what:
  *suspect lie 4
  G: I see. Then it is my bag now. Thank you. My shift just got better.
  *exit G
  -> end
wait2:
  *come A
  A: You are still here! Nobody is ever still here! It is my uncle's birthday, and everybody I asked before you ran away with it.
  *gain s for holding a cake
  *like A 3
  > Joke | It knows a song now. -> fin
  > Polite | Happy birthday to your uncle. -> fin
  ~ fin
fin:
  A: He will be moved. He is not moved often. He owns the place, more or less.
  *warmth 1
  -> end
no:
  A: That is what the other nine said.
  -> end
away:
  A: My minute! That was not a minute!
  -> end

=== trick.phone | Tricks | scene | walk+late | A=walk | w1.8 story
start:
  *sound phone_ring
  *item phone answer left 16 A phone rings somewhere near your feet
answer:
  P: Hello? / Yes?
  P: It says: is it done? A voice like gravel in a sock.
  > Lie | It is done. -> done
  > Joke | Medium rare, please. -> joke
  > Polite | Wrong person. I found this phone. -> wrong
  ~ silent3
done:
  *suspect cheat 4
  P: It says: good. The money is under the plant by the door. ... And it hung up.
  *gain m under a plant
  *later 280 trick.phone2
  -> end
joke:
  P: It is laughing. Now it is not laughing.
  *later 280 trick.phone2
  -> end
wrong:
  P: It says: then forget the number. I did not even see the number.
  -> end
silent3:
  P: It says: good. Silence. You are learning. ... Click.
  -> end
left:
  *come A
  A: Is that mine? It is mine. Did anybody answer? Tell me nobody answered.
  -> end

=== trick.phone2 | Tricks | scene | never | A=walk:m | story
start:
  *come A
  A: Somebody answered my phone tonight. Somebody with your exact voice.
  > Polite [pay m] | Here. This was under the plant. -> pay
  > Lie | I have a very common voice. -> lie
  > Joke | Is it done, though? -> joke
  ~ lie
pay:
  A: That was for the florist. You nearly ruined a wedding. ... Thank you.
  *like A 2
  -> end
lie:
  ? nosy -> nosy2
  A: Hm. Yes. Now that I hear it. Very common.
  -> end
nosy2:
  A: Say: medium rare.
  *wait 1.2
  A: ... I knew it.
  *like A -3
  -> end
joke:
  ? angry -> bad
  A: The flowers? Yes. They are lovely. Eleven hundred lilies. Why, what did YOU think it was?
  *like A 1
  -> end
bad:
  A: You are lucky I am in flowers.
  -> end

=== love.couple | Love and family | scene | walk | A=walk:f B=walk:m | w2.6 story
start:
  *come A
  *come B
  A: You there. You look neutral. Whose idea was this?
  B: Hers.
  A: His! He said: one evening. One! That was on Monday.
  > Joke | I think it was the carpet's idea. -> carpet
  > Polite | What did you want to do instead? -> instead
  > Rude | You two deserve each other. -> each
  > Lie | Your husband is right. -> he
  ~ each
carpet:
  B: See, dear? Somebody finally says it.
  A: That carpet has been looking at me all week.
  *like A 2
  *like B 2
  -> end
instead:
  A: The mountains.
  B: The sea.
  *wait .7
  A: ... You never told me you wanted the sea.
  B: You never asked. You had already packed the ropes.
  *mood A talk
  *mood B talk
  A: Come on. We are leaving. There is a lake. That is both.
  *exit A
  *exit B
  *flag lake
  -> end
each:
  B: That is what the judge said.
  A: Which one?
  B: All three.
  *mood A clap
  -> end
he:
  *heat A 1
  A: He paid you! Horace, did you PAY this person?
  B: I have no money. That is the whole point of this conversation.
  *like A -2
  *like B 3
  -> end
away:
  A: Look. Now you scared the judge.
  -> end

=== love.groom | Love and family | scene | walk+late, walk+foyer, walk+bar | A=new:toby | w2.4 story
start:
  *come A
  A: Have you seen a groom? About this tall, white as a plate, one shoe.
  > Polite | When did you lose him? -> when
  > Joke | Have you tried the lost and found? -> lost
  > Rude | Congratulations to him. He got out. -> rude
  ~ when
lost:
  A: They gave me two other grooms. Neither fits.
  -> when
when:
  A: Between the toast and the second toast. The wedding is at ten. Tomorrow. Or it was. What day is it?
  > Polite | I will keep my eyes open. -> eyes
  > Lie | He went to the bar. -> bar
  ~ eyes
eyes:
  *flag groom
  *like A 2
  *leave A
  *later 150 love.groom2
  -> end
bar:
  A: The BAR! Of course! Nobody ever looks at the bar!
  *flag groom
  *leave A
  *later 150 love.groom2
  -> end
rude:
  A: That is what his father said. Between us, that is also what the bride said.
  *later 150 love.groom2
  -> end
away:
  A: One shoe! Remember! ONE!
  -> end

=== love.groom2 | Love and family | scene | never | A=new:elliot | story
start:
  *come A
  A: Hide me. Just until noon tomorrow.
  > Polite | You are the groom. -> groom
  > Joke | Where is your other shoe? -> shoe
  > Rude | Your best man is right over there. -> shout
  ~ groom
shoe:
  A: I bet it. I lost it. Then I thought: if I bet a shoe, what else would I bet?
  -> groom
groom:
  A: I love her. That is not it. I just did the sums. Forty thousand breakfasts.
  > Polite | With somebody you like. That is a lucky streak. -> streak
  > Joke | Deal her the first one. It gets easier. -> streak
  > Lie | Run. Take the kitchen door. -> run
  > Rude | Then count them alone. -> streak
  ~ streak
streak:
  *wait 1
  A: A streak. Forty thousand in a row. Nobody in this whole building has that.
  *call B new:toby
  B: ELLIOT! There you are! Where is your SHOE?
  A: Never mind the shoe. What time is it? I am getting married!
  *mood A cheer
  *mood B cheer
  *crowd clap
  *like A 5
  *like B 3
  *exit A
  *exit B
  -> end
shout:
  A: Traitor!
  *call B new:toby
  B: Got you! Hold still! Your mother is crying on my jacket!
  *exit A
  *exit B
  *like A -2
  *like B 3
  -> end
run:
  A: The kitchen. Yes. ... Tell her I will send a letter. Tell her it will be a GOOD letter.
  *exit A
  *flag ran
  *like A 2
  -> end

=== love.birthday | Love and family | scene | walk+lounge, walk+slots, walk+bar | A=walk:f B=mate:f | w1.5 story
start:
  *come A
  A: Quick, be tall. It is my sister's birthday, and I told her a famous singer would come.
  > Joke | I only know the one about the goat. -> goat
  > Polite | I cannot sing. -> cannot
  > Rude | Then you lied. -> rude
  ~ cannot
goat:
  *face B
  B: Is that THE singer?
  *press 3 won2 lost2 Hold the high note
won2:
  *crowd clap
  *mood B cheer
  B: I have no idea who you are, and I am weeping!
  *gain s for a song
  *like A 3
  -> end
lost2:
  *crowd gasp
  B: ... Is the goat all right?
  A: Best birthday ever. Look at her. She has not laughed since the dentist.
  *like A 2
  -> end
cannot:
  A: Neither can the famous ones. Just stand there and look tired.
  *mood B clap
  B: Oh! Exactly as tired as on the posters!
  *like A 1
  -> end
rude:
  A: It is called planning a party.
  *like A -1
  -> end
away:
  A: And gone! So shy! They are all so shy!
  -> end

=== staff.drink | Staff | scene | walk+winning, walk+warm, walk+stage2 | A=waitress | w3 pause900 again
start:
  *come A
  A: Compliments of the house. Something cold. Somebody up there likes how you play.
  > Polite [pay s] | Thank you. And this is for you. -> tip
  > Joke | Does somebody up there like it when I drink? -> joke
  > Rude | I am thirsty, not stupid. -> rude
  ~ joke
tip:
  *warmth 1
  A: You are kind. Then, just between us: the second glass is stronger than the first. The third one is a nap.
  -> end
joke:
  ? dry -> wink
  A: Very much. Slow players are happy players. Happy players stay.
  -> end
wink:
  A: I only carry them. I do not mix them. I would not drink them either.
  *suspect questions 1
  -> end
rude:
  A: I will tell them you said thank you. It is healthier.
  -> end
away:
  A: I will leave it here for the plant, then.
  -> end

=== staff.tray | Staff | scene | bump+p-waitress | A=waitress | w30 pause300 again
start:
  *sound glass_break
  *shake 1
  *crowd gasp
  A: Eleven glasses! ELEVEN! And you had the whole room to walk in!
  > Polite [pay m] | I am so sorry. Take this for the glasses. -> pay
  > Joke | On the bright side, less to carry. -> joke
  > Polite | Let me help you pick it up. -> help
  > Rude | You should have a bell. -> rude
  ~ rude
pay:
  *warmth 1
  A: ... That covers it. And my evening. You may bump into me on Thursday, too.
  -> end
joke:
  A: I would laugh, but I carry the laughs separately.
  -> end
help:
  *gesture A 1
  *warmth 1
  A: Careful. No, not with your hands. ... You are the first one ever who bent down. Everybody else claps.
  -> end
rude:
  *warmth -2
  A: A bell. I will tell the kitchen that you like a bell. They remember people like you. Especially in the soup.
  -> end
away:
  A: Yes, just step over it! Everybody does!
  *warmth -1
  -> end

=== staff.guard | Staff | small | bump+p-guard | A=guard | w30 pause120 again
start:
  *look A
  A: Careful. I am the soft part of this building. / You walked into me. That is all right. It is when I walk into you that you worry. / Again, please, but round me.
  *warmth -1
  -> end

=== staff.boss | Staff | small | bump+p-boss | A=boss | w30 pause120 again
start:
  *look A
  A: You have something on your shoulder. My attention. / One moment, I will write down that this was an accident. It was an accident, yes?
  *suspect clumsy 1
  -> end

=== staff.cage | Staff | small | walk+cage | A=cashier | w1.5 pause500 again
start:
  *look A
  A: We lend with a smile. The smile is also only lent. / I have seen people run from this window. The carpet is new there. / Everybody asks me for luck. I only have receipts.
  -> end

=== staff.host | Staff | scene | walk+rich, walk+warm+back | A=boss | w2 pause1800
start:
  *come A
  A: Good evening. We have not been introduced, but I know what you drink.
  > Polite | That is flattering. -> flat
  > Joke | I hope you also know who pays. -> joke
  > Rude | That is creepy. -> creepy
  ~ flat
flat:
  A: Whatever you need, you ask for me. A table, a room, a quiet corner, somebody who stops coughing. This house is a family. Some guests become cousins.
  *warmth 1
  -> end
joke:
  A: You do. Everybody does, in the end. But we make it feel like a gift.
  -> end
creepy:
  A: It is. It took years to get it this friendly.
  *suspect rude 1
  -> end

=== mob.follow | The house | scene | walk+cold, walk+hot, walk+stage3 | A=guard | w3 pause700 again
start:
  *come A
  *follow A
  *wait 6
  *look A
  *wait 5
  > Rude | Are you following me? -> ask
  > Joke | If you are lost, it is this way. -> joke
  > Polite | Good evening. Can I help you? -> pol
  ~ quiet
ask:
  A: No. We are both walking. You are just doing it first.
  *stay A
  -> end
joke:
  A: I am never lost. I know where everything in here is buried. Buried. Hidden. My words are tired tonight.
  *stay A
  -> end
pol:
  A: You are already helping. You are very easy to see.
  *stay A
  *warmth 1
  -> end
quiet:
  A: Good. Quiet guests get old in this town.
  *stay A
  -> end

=== mob.finch | The house | scene | walk+winning, walk+stage2, walk+stage3, walk+rich+late | A=new:finch | w3 story
start:
  *come A
  ? flag:finch -> second
  *flag finch
  A: Forgive me for interrupting. Finch. I do errands. My employer admires your evening.
  > Polite | Please thank your employer. -> thank
  > Joke | Does your employer have a name? -> name
  > Rude | Then he should send money, not errands. -> rude
  ~ thank
thank:
  A: I will. He also says that the weather is changing, and that people with full pockets should think about when they go home.
  > Polite | That is good advice. -> good
  > Joke | I brought an umbrella. -> umb
  > Rude | Is that a threat? -> threat
  ~ good
name:
  A: Several. People mostly call him sir. The ones who called him something else have moved.
  *suspect questions 3
  -> thank
rude:
  A: He does send money. He sends it away, and then he likes to see it come back.
  -> thank
good:
  A: I only ever carry good advice. The other things are carried by my colleague.
  *warmth 1
  *later 600 mob.finch2 A
  -> end
umb:
  A: Charming. My colleague collects umbrellas.
  *later 600 mob.finch2 A
  -> end
threat:
  A: Goodness, no. If it were, I would have brought flowers.
  *suspect rude 2
  *later 600 mob.finch2 A
  -> end
second:
  A: Finch again. I hope I am not becoming a habit. My employer hates habits. In others.
  > Joke | You have a very soft voice for this job. -> soft
  > Polite | What can I do for him? -> what
  ~ what
soft:
  A: People lean in to hear it. That is the whole idea.
  -> end
what:
  A: Tonight? Smile. Lose a little. It relaxes him so.
  -> end
away:
  A: I will simply wait by your next thought.
  -> end

=== mob.finch2 | The house | scene | never | A=near | story
start:
  *come A
  *prop A envelope
  A: An envelope fell out of the evening. It has your description on it, but no name. A small favour is inside.
  > Polite | What favour? -> what
  > Joke | Is it a cake? -> cake
  > Rude | Put it back in the evening. -> no
  ~ no
cake:
  A: It was a cake once. That was a sad story.
  -> what
what:
  A: You see the gentleman by the plants? You walk past him, and you say: the ducks are early. That is all. {m}.
  > Joke | The ducks are early. Got it. -> do
  > Polite | And what happens to him? -> happens
  > Rude | Say it yourself. -> no
  ~ no
happens:
  A: He buys bread. Or he leaves town. It depends on how he feels about ducks.
  > Joke | Fine. Ducks. -> do
  > Rude | I am not a duck person. -> no
  ~ no
do:
  *gain m a small favour
  *suspect family 2
  *prop A none
  *leave A
  *call B walk:m
  P: The ducks are early.
  B: ... Early? How early? EARLY early?
  > Joke | They are practically soup. -> soup
  > Polite | I am sorry. I only carry the ducks. -> soup
  > Lie | False alarm. They are on time. -> ontime
  ~ soup
soup:
  *exit B
  B: Tell them I said thank you! Tell them I was never here! I have never BEEN anywhere!
  *flag ducks
  -> end
ontime:
  *like B 3
  B: Oh, thank heaven. You have no idea. I have a boat, but it is a very small boat.
  *flag ducks
  *warmth -1
  -> end
no:
  *prop A none
  A: Of course. A free choice. It is so nice when people still think of those.
  -> end

=== mob.widow | The house | scene | walk+late, walk+bar+back | A=new:vale | w1.7 story
start:
  *come A
  A: You are sitting in his light. My husband's. He always stood exactly there, before he went on his long holiday.
  > Polite | I am sorry for your loss. -> sorry
  > Joke | Somewhere sunny, I hope. -> sunny
  > Rude | People leave. It happens. -> rude
  ~ sorry
sorry:
  A: Loss? He sends postcards. The handwriting changes every year. It gets better, actually.
  -> card
sunny:
  A: Somewhere sandy.
  -> card
card:
  > Polite | Who sends them? -> who
  > Joke | What does he write? -> writes
  > Lie | I think I met him once. -> lie
  ~ who
who:
  *suspect questions 4
  *look A
  A: Ask that a little louder, dear, and we can be neighbours.
  -> end
writes:
  A: Wish you were here. Every single time. I have decided not to take it as an invitation.
  *like A 2
  -> end
lie:
  A: Then you are the only one who admits it. How brave. How very, very brave. Good night.
  *suspect lie 3
  *leave A
  -> end
rude:
  A: Yes. That is almost word for word what the man said who brought back his hat.
  -> end

=== mob.asks | The house | scene | walk+late+!hot | A=new:dex | w1.8 story
start:
  *come A
  A: Lovely place. Who owns it? Just curious. I am curious for a living. I mean, as a hobby.
  > Joke | A very large, very shy man. -> shy
  > Polite | I would not ask that so loudly. -> warn
  > Rude | Who wants to know? -> who
  > Lie | I do. -> ido
  ~ warn
shy:
  A: How do you spell very?
  *suspect questions 3
  -> end
who:
  A: Nobody! A reader. A writer. A gardener. Which one sounds best?
  *suspect questions 2
  -> warn2
warn2:
  P: The gardener. Go with the gardener.
  *like A 1
  -> end
warn:
  *call G boss
  G: Is this person bothering you with questions?
  > Lie | We were talking about roses. -> roses
  > Polite | Yes, a little. -> yes2
  > Joke | We were both asking where the toilets are. -> roses
  ~ roses
roses:
  *suspect lie 3
  G: Roses. My favourite. They need so much digging.
  *leave G
  A: ... I owe you a drink. I think I owe you several years of drinks.
  *like A 5
  *later 420 mob.asks2 A
  -> end
yes2:
  *warmth 2
  G: Then we will answer them together. In the office. With the door closed. Come along.
  *exit A
  A: It is for the GARDEN! It is all for the garden!
  *like A -5
  -> end
ido:
  *crowd look
  A: YOU? Can I quote that?
  *suspect trick 5
  > Joke | Only on my headstone. -> stone
  > Polite | Please do not. -> stone
  ~ stone
stone:
  A: Ha. ... Why is that guard laughing? He never laughs.
  -> end

=== mob.asks2 | The house | scene | never | A=near | story
start:
  *come A
  A: I am leaving tonight. By bus, then by another bus. But I saw the list they keep. They write people down by their habits, not by their faces.
  > Polite | What is my habit? -> habit
  > Joke | Am I at least written neatly? -> habit
  ~ habit
habit:
  A: Always leaves right after winning. So sit a little longer next time. Lose a small one. Yawn. They love a yawn.
  *like A 1
  *flag habit
  *exit A
  -> end
";
        internal const string Rare = @"
=== big.brawl | Big evenings | big | walk+pit, walk+slots, walk+bar, walk+late | A=walk:m B=walk:m | w3 story
start:
  *come A
  *come B
  *crowd look
  *arms A hip
  A: That was my card! You took MY card!
  B: It had no name on it! It never does!
  *arms B hip
  A: Say that to my fist! Its name is Karen!
  *fightshow A B
  *sound glass_break
  *crowd gasp
  *wait 2
  B: You! You there! You saw it! Whose card was it?
  > Joke | It was Karen's. -> karen
  > Polite | Gentlemen, it is a card. Just a card. -> peace
  > Rude | His. And he is right, too. -> side
  > Ignore | (Take one slow step back.) -> back2
  ~ back2
karen:
  *wait 1
  A: ... That is funny. That is actually funny.
  B: I had an aunt Karen. She would have hated this.
  *mood A talk
  *mood B talk
  *like A 3
  *like B 2
  *crowd clap
  *warmth 2
  -> end
peace:
  *press 3 calm hit Talk them down
calm:
  A: ... Just a card.
  B: I do not even like cards.
  *crowd clap
  *warmth 3
  *call G guard
  G: You did my job. Prettier than I do it. The next drinks know your name.
  *gain s from the house
  -> end
hit:
  A: Stay out of it!
  *shake 3
  A: Oh. Oh no. That was meant for him. Are you all right?
  > Polite | I have had worse from a door. -> oops
  > Threaten | My turn. -> turn
  ~ oops
oops:
  *like A 3
  *gain s for the ear
  A: Here. Buy the ear something nice.
  -> end
turn:
  *began
  *fight A
side:
  *like B -3
  *like A 2
  B: Oh, you are with HIM? Then you can have some as well!
  > Polite | I am with nobody! Nobody! -> back2
  > Threaten | Come and get it. -> second
  ~ back2
second:
  *swap A B
  A: Two against one? I love maths!
  *fight A
back2:
  *call G guard
  G: Gentlemen. Your table is ready. The one downstairs.
  *exit A
  *exit B
  G: And you saw nothing. That is not a question.
  -> end

=== big.dark | Big evenings | big | walk+late, walk+pit, walk+slots | A=walk B=mate | w3 story
start:
  *hush 24
  *dark 24
  *sound power_down
  *loose
  *wait 2
  A: Hello? Did somebody win the lamp? / Nobody move. My chips are on the floor. My chips are EVERYWHERE.
  B: Whoever is holding my hand: I am not complaining, I would just like a name.
  *come A
  A: Psst. You. In the dark, everybody is honest. Tell me one true thing.
  > Polite | I am a little afraid of losing. -> true1
  > Joke | I think it is my hand. -> joke
  > Lie | I have never lied. -> lie
  > Rude | True thing: step back. -> rude
  ~ quiet
true1:
  A: Me too. I count the steps to the door. Every time. It is sixty-one.
  *like A 3
  -> lights
joke:
  A: Then you have lovely, small, cold hands. ... Wait. Both of mine are here.
  -> lights
lie:
  A: And here we are, in the dark, with the truth running for its life.
  -> lights
rude:
  A: I have not moved. That is not me behind you.
  -> lights
quiet:
  A: That may be the truest thing I heard all year.
  -> lights
lights:
  *wait 2
  *dark 0
  *hush 0
  *crowd clap
  *call G boss
  G: Ladies and gentlemen, a fuse. Only a fuse. Please check your pockets, and then please do not tell us.
  % 40 -> pocket
  -> end
pocket:
  *gain s found in your pocket in the dark
  P: There was a chip in my pocket. I did not put it there.
  -> end

=== big.proposal | Big evenings | big | walk+pit, walk+late, walk+foyer | A=walk:m B=walk:f | w2.6 story
start:
  *come A
  *prop A ring
  A: I need a witness. Tonight, at the money wheel. If it stops on anything at all, I am going to ask her. How is my breath?
  > Polite | You will be wonderful. -> brave
  > Joke | It is asking me to marry you. -> laugh
  > Lie | Ask somebody else. She looked at the exit. -> doubt
  ~ brave
laugh:
  A: Ha! Do not make me laugh, I will drop it. It cost me a kitchen.
  -> brave
doubt:
  A: She ... she likes exits. Architecturally. I am doing it.
  *like A -1
  -> brave
brave:
  *come B
  *crowd look
  *hush 6
  A: Gwendolyn. You are the only bet I ever made with my eyes open.
  *wait 1.6
  % 70 -> yes
  B: Bernard. Is that the ring from the claw machine?
  A: ... It took me nineteen tries.
  *wait 1
  B: Nineteen?
  % 50 -> yes2
  B: I need some air. And a year.
  *exit B
  *mood A slump
  *crowd gasp
  A: She said a year. That is not a no. Is that a no?
  > Polite | That is a maybe with a calendar. -> maybe
  > Joke | You have a ring and a free evening. -> maybe
  > Rude | That is a no. -> isno
  ~ maybe
maybe:
  *like A 4
  A: A calendar! I will buy a calendar!
  *flag bernard
  -> end
isno:
  A: Yes. I heard it as well. It just needed somebody to say it. Thank you. I hate you. Thank you.
  -> end
yes2:
  *mood B cheer
  B: Nobody ever tried anything nineteen times for me. Yes, you fool. YES.
  -> party
yes:
  *mood B cheer
  B: Yes! I said yes on Sunday! You were asleep!
  -> party
party:
  *mood A cheer
  *crowd cheer
  *confetti
  *sound win_big
  A: SHE SAID YES! TWICE! Drinks for the witness!
  *gain s wedding luck
  *like A 5
  *like B 4
  *flag bernardyes
  -> end

=== big.cheat | Big evenings | big | felt+pause, walk+pit+late | A=walk:m G=guard B=boss | w2.6 seat story
start:
  *come G
  *come B
  B: Nobody gets up, please. Somebody at this table has five aces and a very warm sleeve.
  *crowd look
  *come A
  A: It is a medical sleeve.
  G: And this is a medical ace.
  B: He says he does not know you. He says it three times without being asked. Do you know him?
  > Polite | Never seen him before. -> never
  > Lie | He is my dentist. -> dentist
  > Joke | I only know four of the aces. -> four
  > Rude | Do your job without me. -> rude
  ~ never
never:
  A: See? Nobody knows me! My own mother is not sure!
  -> walk
dentist:
  *suspect cheat 7
  B: Your dentist. Then he will understand that this can hurt a little, and only for a moment.
  A: You did not have to do that. Nobody ever did that. ... Floss.
  *like A 5
  -> walk
four:
  *warmth 1
  B: A comedian. Good. We are short of those. They keep leaving.
  -> walk
rude:
  *suspect rude 3
  B: We are doing it. You are watching. That is also a job.
  -> walk
walk:
  *exit A
  G: This way, doctor. Mind the step. There is no step. Mind it anyway.
  *wait 2
  B: Please enjoy your evening. The cards have been replaced. All of them. And the table. And the lamp.
  -> end

=== big.alarm | Big evenings | big | walk+slots, walk+pit, walk+lounge, walk+late | A=walk B=walk | w2.2 story
start:
  *alarm 14
  *loose
  *wait 2.5
  A: Is that the fire alarm or a jackpot?
  B: If it is a fire, it can wait. I have three cherries.
  *call G guard
  G: Ladies and gentlemen, this is a real alarm. Please walk to the exit. ... Please? ... Anybody?
  *wait 1
  A: Is there a line? I am not leaving my chair for a line.
  > Joke | (Shout: free buffet outside!) -> buffet
  > Polite | (Walk to the exit like a good example.) -> good
  > Rude | Turn it off, some of us are losing! -> rude
  > Ignore | (Do what everybody does. Nothing.) -> none
  ~ none
buffet:
  *crowd cheer
  *alarm 0
  G: ... Forty years of training, and it was the word buffet. I will write that down. That is going into the manual.
  *warmth 3
  *gain s from the fire officer
  -> end
good:
  *alarm 0
  G: One. ONE person. I am putting you on the wall. With a frame.
  *warmth 2
  -> end
rude:
  *crowd clap
  *alarm 0
  G: It was the toaster. It is always the toaster. In an office with a safe, why is there a toaster?
  *warmth -1
  -> end
none:
  *alarm 0
  G: It was the toaster. For your information, you would all be toast. ... That was not a joke. I do not make them.
  -> end

=== big.double | Big evenings | big | walk+late, walk+back, walk+foyer | G=guard A=walk | w2 story
start:
  *come G
  G: You. Out. Again. I threw you out ten minutes ago, and you were wearing the same face.
  > Polite | That was not me. -> not
  > Joke | Was I good? -> good
  > Lie | My evil twin. It is always him. -> twin
  > Rude | Look again, and use both eyes. -> look2
  ~ not
good:
  G: You sang. On the roulette table. In socks.
  -> not
twin:
  G: Everybody has an evil twin until I meet the good one.
  -> not
look2:
  *suspect rude 2
  -> not
not:
  *come A
  A: There! THAT is the one! That one owes me a dance and an ashtray!
  *crowd look
  > Joke | (Offer a hand.) One dance, then. -> dance
  > Polite | Madam, sir, look at my socks. I am wearing shoes. -> socks
  > Bribe [pay s] | {s} for the ashtray, and it was the other one. -> ash
  ~ socks
dance:
  *mood A clap
  *music party
  A: ... No. The other one had rhythm. This is somebody else. I am so sorry.
  *like A 2
  -> guard2
socks:
  G: Hm. The other one had a duck on the left sock.
  -> guard2
ash:
  A: Deal. It was a very ugly ashtray. I only miss the dance.
  -> guard2
guard2:
  G: My apologies. The face is still on our list, though. You may want to stand differently.
  *suspect lookalike 3
  *flag double
  -> end

=== big.dead | Big evenings | big | walk+late, walk+bar, walk+poker | A=new:quill | w2 story
start:
  *come A
  A: Do not be alarmed. I have been dead since March.
  > Joke | You look well for it. -> well
  > Polite | My condolences. To whom do I send them? -> cond
  > Rude | Then lie down. -> lie2
  ~ cond
well:
  A: It is the rest. No bills, no calls, no cousins. I recommend it, but only on paper.
  -> story
cond:
  A: To my wife. She held a lovely speech. I stood at the back with a moustache. I cried like a tap.
  -> story
lie2:
  A: That is what everybody tells me. Nobody says where.
  -> story
story:
  A: There was a boat, a debt and a very friendly cook. Now a certain gentleman upstairs thinks I am fish food. You are not going to spoil that, are you?
  > Polite | Never met you, sir. -> keep
  > Bribe | What is it worth to you? -> worth
  > Joke | Does fish food buy drinks? -> drink
  > Rude | Guard! There is a dead man here! -> tell
  ~ keep
keep:
  *like A 5
  A: And I never met you, either. That is the nicest conversation I have not had all year.
  *later 480 big.dead2 A
  -> end
drink:
  *like A 3
  *gain s from a dead man
  A: It does. Drink to me. Quietly. And from a glass, not from the bottle, I am still mourned.
  *later 480 big.dead2 A
  -> end
worth:
  *suspect blackmail 3
  *like A -2
  *gain m from a dead man
  A: This much. And a small piece of advice: people who sell a dead man are usually asked how they knew he was alive.
  -> end
tell:
  *call G guard
  *exit A
  G: Mister Quill! We sent flowers! Come. Somebody wants to hear about the boat.
  A: I hope you never need a moustache, my friend!
  *warmth 3
  *like A -5
  -> end
away:
  A: You were never here! Neither was I!
  -> end

=== big.dead2 | Big evenings | scene | never | A=near | story
start:
  *come A
  A: Me again. Still dead. I left something in the coat-check for whoever never met me.
  *gain l from the estate
  A: And if anybody ever asks you to go on a boat with a friendly cook: get seasick on land.
  *exit A
  -> end

=== big.bird | Big evenings | big | walk+pit, walk+slots, walk+foyer, walk+lounge | A=walk:f G=guard | w2.4 story
start:
  *bird 30
  *loose
  *crowd look
  *wait 2
  A: There is a pigeon! It took my cherry! / A bird! A bird has my earring! Bernard, DO something!
  *come G
  G: That is Frederick. He gets in with the bread. Officially, he does not exist.
  A: Officially, he is on the chandelier!
  > Joke | {s} on Frederick. -> bet
  > Polite | I could try to lure him down. -> lure
  > Rude | Shoot it down with a chip. -> shoot
  ~ watch
bet:
  G: I have twenty on the plant by the door. He likes the plant.
  % 50 -> plant
  *wait 2
  G: No. The craps table. He is standing on the hard eight. ... It paid. Nobody knows what to do now.
  *gain s Frederick rolled an eight
  *crowd cheer
  -> end
plant:
  *wait 2
  G: The plant. I know my bird.
  *crowd clap
  -> end
lure:
  *press 3 got gone Hold out a crumb, very calm
got:
  *bird 0
  *crowd clap
  *warmth 2
  G: He came to YOU. He does not even come to the owner. The owner cried about it once. You did not hear that.
  *flag frederick
  -> end
gone:
  *shake 1
  *crowd gasp
  G: And now he has your crumb and your pride. Same as everybody.
  -> end
shoot:
  *warmth -1
  G: The last man who threw something at Frederick was asked to leave. The state.
  -> end
watch:
  *bird 0
  G: And there he goes. Out through the kitchen. Like all the good ones.
  -> end

=== big.film | Big evenings | big | walk+pit, walk+bar, walk+foyer | A=new:margot B=walk:m | w2 story
start:
  *come A
  *prop A camera
  A: CUT! No, do not cut, that was beautiful! You! The way you just stood there! Such despair!
  > Polite | That is just how I stand. -> stand
  > Joke | It is my resting wallet face. -> stand
  > Rude | Turn that thing off. -> off
  ~ stand
stand:
  A: I need you for one line. My actor is in the toilet with nerves. You say: I am all in, Veronica. And you mean it.
  > Joke | I am all in, Veronica! -> ham
  > Polite | ... I am all in, Veronica. -> soft
  > Rude | I am out, Veronica. -> out
  > Lie | My agent never lets me talk. -> agent
  ~ out
ham:
  *film
  *crowd clap
  A: Too big. MUCH too big. The camera wet itself. We take it.
  *gain m for a film role
  -> star
soft:
  *film
  *hush 4
  *wait 1
  B: ... I believed that. I do not even know Veronica, and I am furious with her.
  *gain m for a film role
  -> star
out:
  *film
  A: OUT! Veronica is OUT! That changes the whole second half! Nobody move, I have to rewrite the divorce!
  *gain m for a film role
  -> star
star:
  *flag film
  *like A 3
  *suspect famous 2
  A: You will be in cinemas in the spring. Small ones. In very cold towns.
  -> end
agent:
  A: Of course. The good ones never talk. Look at that. Not talking. Magnificent.
  *film
  -> star
off:
  *call G boss
  G: No cameras. We have our own cameras. Hundreds. Give us your best side, madam, and then give us the film.
  A: You cannot censor a comedy!
  G: It is only a comedy because nobody has fallen down any stairs yet.
  *warmth 1
  *exit A
  -> end

=== big.silence | Big evenings | big | walk+late | A=walk B=mate | w1.4 story
start:
  *loose
  *hush 7
  *freeze 7
  *wait 7.5
  *look A
  P: Did you notice that? Just now?
  A: Notice what?
  > Polite | Everything stopped. For a moment. -> stop
  > Joke | My luck moved. I heard it. -> joke
  > Ignore | (Say nothing more.) -> nothing
  ~ nothing
stop:
  *look B
  B: We do not talk about that.
  A: Talk about what, dear?
  B: Exactly.
  *leave A
  *flag silence
  -> end
joke:
  A: Ha ha. Yes. ... Do not go and look at the chandelier.
  *leave A
  *flag silence
  -> end
nothing:
  A: Good. You will do well here.
  *flag silence
  -> end

=== big.envelope | Big evenings | big | walk+stage2+late, walk+stage3, walk+winning+late, walk+rich+late | A=boss B=guard | w2 story
start:
  *come A
  *come B
  A: The owner would like you to have this chair. For five minutes. He had it carried down. He does not like people to stand while he thinks about them.
  B: It is a good chair.
  > Polite | I am honoured. -> sit
  > Joke | Does it come with a trapdoor? -> trap
  > Rude | I will stand. -> stand
  ~ sit
trap:
  B: That is the other chair.
  -> sit
stand:
  *suspect rude 3
  A: He said you would say that. He said it with a smile. It is a rare thing, his smile. It has a waiting list.
  -> sit
sit:
  A: He asks one question. Only one. If you found a purse of his, in the street, at night, with nobody there: what would you do?
  > Polite | Bring it back. All of it. -> back2
  > Joke | Ask who is brave enough to lose it. -> brave
  > Lie | I would not even see it. -> blind
  > Rude | Keep it. So would he. -> keep
  ~ blind
back2:
  *warmth 2
  A: He will like that. He will not believe it. But he will like it.
  -> gift
brave:
  *warmth 3
  *wait 1
  B: ... Ha.
  A: He laughed. BRUCE laughed. Write down the time.
  -> gift
blind:
  *warmth 1
  A: The best guests are a little blind. You may go far. Or at least home.
  -> gift
keep:
  *suspect bold 5
  A: He says: at last, an honest thief. He also says: do not find any purses.
  -> gift
gift:
  *gain m with compliments
  A: With his compliments. You may keep the money. The chair goes back upstairs.
  -> end
";
        internal const string Chat = @"
=== talk.guest | Small talk | small | talk | A=near | w3 again
start:
  *turn A
  *mood A talk
  ? enemy -> enemy
  ? friend -> friend
  ? newfaced -> face
  ? drunk -> drunk
  ? hot -> hot
  ? funny -> funny
  ? nosy -> nosy
  A: Evening. Winning? Me neither. / I only come for the air conditioning. / Third time this week. My chair misses me. / You get used to the carpet. Then the carpet gets used to you. / I had a plan. It was a good plan. It is over there, under the chips of that man.
  -> end
enemy:
  A: I have nothing to say to you, and I have said it. / Talk to the plant. It has forgiven more people.
  -> end
friend:
  A: There you are! I told them you would be back. / Good to see you. Stay away from the blackjack tonight, the shoe is in a mood. / For you I would even stand up. In a minute.
  -> end
face:
  A: Do we know each other? You have a voice I once owed something. / Funny. I know that walk. I just do not know the rest of you.
  -> end
drunk:
  A: You are my best friend. Who are you? / I have had three. Or this is the third evening. / Shhh. The floor is sleeping.
  -> end
hot:
  A: Not now. I am in the middle of being angry. / Is this about money? No? Then it is about nothing. / Do I look like an information desk?
  -> end
funny:
  A: I doubled my money tonight. I folded it. / The doctor told me to avoid excitement, so I play the penny machine. / I am on a diet. The house eats everything. / They call it Slot Alley because dead end was taken.
  -> end
nosy:
  A: So, how much did you bring? No? A hint? Warm or cold? / You came in alone. I noticed. I notice everything, it is a curse and a hobby. / That man over there has lost three times and changed seats twice. I give him ten minutes.
  -> end

=== talk.long | Small talk | scene | talk | A=near | w2 pause240 again
start:
  *turn A
  *mood A talk
  A: You look like somebody with a minute. Settle something for me. / Can I ask you something? You have a face like an open window.
  % 33 -> dog
  % 50 -> ship
  A: Would you rather be lucky or clever?
  > Joke | Lucky enough not to need the other. -> lucky
  > Polite | Clever. -> clever
  > Rude | Alone. -> alone
  ~ alone
lucky:
  A: Correct! I am clever, and look at me!
  *like A 1
  -> end
clever:
  A: Then what are you doing HERE?
  *like A 1
  -> end
alone:
  A: That was not one of the options, but I respect it.
  -> end
dog:
  A: My dog can count to seven. Is that enough for blackjack?
  > Joke | He should stand on seventeen. -> dog1
  > Polite | He would do better than most. -> dog1
  > Rude | Bring the dog. Leave yourself at home. -> dog2
  ~ dog1
dog1:
  A: He stands on everything. That is why we are not allowed in the buffet.
  *like A 1
  -> end
dog2:
  A: He said the same. He is a very honest dog.
  -> end
ship:
  A: If you had to leave tonight, with one suitcase, what is in it?
  > Joke | A smaller suitcase. -> ship1
  > Polite | My people. If they fit. -> ship2
  > Lie | Nothing. I travel light. -> ship3
  ~ ship3
ship1:
  A: Oh, that is wise. And inside that one? No, do not tell me. I want to lie awake.
  *like A 1
  -> end
ship2:
  A: ... Well. Now I have to call my daughter.
  *like A 3
  -> end
ship3:
  A: People who pack nothing have usually packed already.
  -> end
away:
  A: No, no, go. I will ask the plant. It has time.
  -> end

=== talk.staff | Small talk | small | talk+p-staff | A=near | w3 again
start:
  *look A
  ? cold -> cold
  ? warm -> warm
  A: Enjoy your evening. That is not a suggestion. / The exits are clearly marked. So are most of the guests. / I am only here so that nothing happens. It is going very well. / Please do not lean on the wall. It is listening. / We are one big family here. Some of us are even related.
  -> end
warm:
  A: Good to see you. If anybody bothers you, look at me and scratch your nose. / You are good company. The house has a soft spot. It is small, but you are standing on it.
  -> end
cold:
  A: Keep it short. I am paid to look at you, not to listen. / I remember you. You do not want me to say from where.
  -> end

=== floor.gossip | On the floor | small | walk | A=walk | w3 pause90 again
start:
  *look A
  *mood A talk
  A: Did you hear? Somebody won so much last week that they had to go on holiday. Nobody knows where. / They say the owner has never placed a bet in his life. / See that guard? He used to be two guards. / Do not sit under a camera that is not moving. It is thinking. / The plants are real. The smiles, I am not sure. / My aunt cleaned here. She found a piano in a cupboard. She does not talk about the pianist. / They water the drinks and they water the plants. The plants look better.
  -> end

=== floor.passing | On the floor | small | walk | A=walk | w2.6 pause80 again
start:
  *look A
  A: Nice shoes. Do not bet them. / You have the look of a person who parked badly. / Is it still today? / If you see my husband, you did not see me. / Seven. It is going to be seven. Remember who told you. / You are going the wrong way. Everybody is. / Somebody is wearing far too much perfume, and I am afraid it is me.
  -> end

=== floor.pair | On the floor | small | walk | A=walk B=mate | w3 pause70 again
start:
  *look A B
  *look B A
  *mood A talk
  % 17 -> b
  % 20 -> c
  % 25 -> d
  % 33 -> e
  % 50 -> f
  A: I had it. I had it in my hand.
  B: You had a sandwich in your hand.
  -> end
b:
  A: What is the minimum here?
  B: For the table or for the shame?
  -> end
c:
  A: We said nine o'clock.
  B: It IS nine o'clock. It just is not the same day.
  -> end
d:
  A: Do I look lucky to you?
  B: You look like the before picture.
  -> end
e:
  A: If I win, I am going to buy the whole bar a drink.
  B: You said that in the spring. The bar has been waiting ever since.
  -> end
f:
  A: Who is the one in the good suit?
  B: Do not point. The last person who pointed works in the kitchen now.
  -> end

=== floor.phone | On the floor | small | walk | A=walk | w2 pause140 again
start:
  *arms A phone
  A: No, mother, I am at the library. ... That was a very loud book. / Sell the boat. No, the other boat. The one that floats. / I am on my way. Yes. The long way. / Tell the children I love them, and tell the bank I moved. / I cannot talk now, I am in a meeting. ... That was the meeting. It has cherries. / Yes, I will stop. No, not now. In general.
  *arms A hang
  -> end

=== floor.slots | On the floor | small | walk+slots | A=walk | w4 pause110 again
start:
  *look A
  A: That one by the pillar is hungry. I can hear it. / Never kick them. They tell each other. / My machine said good evening to me by name. I am going to sit somewhere else. / Two bells and a lemon. It is always the lemon. I cannot even drink tea any more. / I put my birthday in and got nothing. Same as every year.
  -> end

=== floor.bar | On the floor | small | walk+bar | A=walk | w4 pause110 again
start:
  *look A
  A: The bartender knows everything, and he wipes glasses about it. / I ordered a water. They asked me who died. / At this bar I have met two wives and a very good plumber. / The peanuts are free. That should worry you. / Last call has been going on since eighty-nine.
  -> end

=== floor.foyer | On the floor | small | walk+foyer | A=walk | w4 pause110 again
start:
  *look A
  A: Going in or coming out? It is hard to tell from the face. / Do not look back. That is how they get you to play one more. / I only came in to use the telephone. In June. / Is there a clock in here? No. There never is. / They took my coat and gave me a number. The coat has better odds.
  -> end

=== floor.cards | On the floor | small | walk+poker | A=walk | w4 pause110 again
start:
  *look A
  A: Quiet in here, please. Someone is lying. / I can read everybody at that table. It says: run. / Folding is also a sport. I train every night. / He raised with nothing, I called with nothing, and nothing won. / If you cannot spot the fool, buy him a drink. He is wearing your shoes.
  -> end

=== floor.enter | On the floor | small | enter | A=guard | w3 again
start:
  *look A
  ? newfaced -> face
  ? cold -> cold
  ? warm -> warm
  ? back -> back1
  A: Welcome to the Lucky Break. Leave your troubles at the door. We have fresh ones inside. / First time? Wonderful. They all say that is the cheapest one.
  -> end
back1:
  A: Back again. The carpet kept your footprints. / Good evening. Same pockets as last time?
  -> end
warm:
  A: Welcome back! Your corner has been dusted. / There is the face we like. Come in, come in.
  -> end
cold:
  A: You. Behave tonight. I have a new suit, and I would hate to work in it. / In you go. Slowly. I like to see hands.
  -> end
face:
  A: New here? ... Yes. Of course you are. Have a pleasant evening, whoever you are tonight.
  *suspect walk 2
  -> end

=== foe.back | Old faces | scene | walk+foe | A=foe | w5 pause900
start:
  *come A
  *arms A hip
  A: Well. If it is not the stain on my last good evening. / I hoped you had moved. Or been moved.
  > Polite | I was out of line back then. I am sorry. -> sorry
  > Joke | You kept a place for me in your heart. -> joke
  > Bribe [pay m] | Let me make it right. {m}. -> bribe
  > Threaten | Do you want a second helping? -> threat
  ~ glare
sorry:
  ? hot -> sorryhot
  *like A 4
  A: ... I had a whole list. You just took the pen out of my hand. Fine. Clean table.
  -> end
sorryhot:
  *like A 2
  A: Keep going. I want to hear the word IDIOT somewhere in that sentence.
  > Polite | I was an idiot. -> idiot
  > Rude | You were an idiot. -> threat
  ~ glare
idiot:
  *like A 3
  *mood A cheer
  A: AH. That was better than winning.
  -> end
joke:
  ? funny -> jokeok
  *heat A 1
  A: I kept a place for you in my nightmares. Between the teeth and the stairs.
  -> end
jokeok:
  *like A 3
  A: Ha! Damn it. I had promised myself not to laugh.
  -> end
bribe:
  *like A 4
  A: You cannot buy my forgiveness. ... You can rent it. This covers until spring.
  -> end
threat:
  *heat A 2
  A: Second? I never finished the first!
  *began
  *film
  *fight A
glare:
  *like A -1
  A: That is right. Look at the floor. You know each other.
  -> end
away:
  A: I know where you sit! Everybody always sits in the same place!
  -> end

=== pal.steps | Old faces | scene | bump | A=near B=pal | w6 pause1200
start:
  *turn A
  *arms A hip
  *heat A 2
  A: That was the LAST time somebody walks into me tonight!
  *come B
  B: Easy, easy. This one is with me.
  A: And who are you?
  B: Somebody who has had a very boring evening, and who would love it to end differently.
  *wait 1
  A: ... I think I hear my table.
  *leave A
  > Polite | Thank you. I owe you one. -> owe
  > Joke | I had him exactly where he wanted me. -> joke
  ~ owe
owe:
  *like B 1
  B: You were decent to me once. I keep a very short list, and you are on it.
  -> end
joke:
  *like B 1
  B: You did. Beautiful footwork. Mostly backwards.
  -> end

=== pal.gift | Old faces | scene | walk+pal, walk+pal+broke | A=pal | w4 pause1500
start:
  *come A
  *mood A cheer
  A: There you are! I was hoping you would turn up.
  ? broke -> broke2
  A: I won something, and I had nobody to brag to. Can I brag? It will take one minute.
  > Polite | Brag away. -> brag
  > Joke | I charge for listening. -> charge
  > Rude | Not tonight. -> not
  ~ brag
brag:
  *mood A talk
  A: Five in a row. FIVE. I was so good that I got scared and went to eat soup.
  *like A 1
  -> end
charge:
  *gain s for listening
  *like A 1
  A: Worth it! Five in a row! There, that was the whole brag. I practised it longer.
  -> end
not:
  *like A -1
  A: Oh. Sure. I will tell the soup.
  -> end
broke2:
  A: Oh no. I know that look. Here, take this. Do not argue. Do not thank me. Do not put it on red.
  *gain m from a friend
  > Polite | I will pay you back. -> pb
  > Joke | What about black? -> pb
  ~ pb
pb:
  *like A 1
  A: You already did. You just do not remember what for.
  -> end

=== ghost.face | Old faces | scene | walk+newface | A=ghost | w5 pause900
start:
  *come A
  *look A
  A: Excuse me. Have we met? There is something about the way you stand.
  > Lie | No. I would remember you. -> lie
  > Joke | I have one of those spines. -> joke
  > Polite | (Whisper) Yes. Please, not so loud. -> trust
  > Rude | You have the wrong stranger. -> rude
  ~ lie
lie:
  ? nosy -> nosy2
  A: Hm. My mistake. You remind me of somebody I have an opinion about.
  -> end
nosy2:
  *suspect recognised 6
  A: Now you even LIE like them. ... Do not worry. I am only going to think about it. Loudly.
  -> end
joke:
  A: Ha. So had they. ... Good evening, then. Whoever you are not.
  *suspect recognised 2
  -> end
trust:
  % 65 -> fine2
  *suspect recognised 8
  A: I KNEW it! Everybody, I KNEW it! ... Oh. Not so loud. You did say that.
  -> end
fine2:
  *like A 2
  A: ... I see nothing. I see a complete stranger with a terrible taste in friends. Go on.
  -> end
rude:
  *suspect recognised 3
  A: The wrong stranger. That is exactly what the right one would say.
  -> end
";
    }
}
