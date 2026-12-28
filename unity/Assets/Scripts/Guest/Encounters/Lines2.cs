namespace Lbc.Meet
{
    internal static partial class Lines
    {
        internal const string Money = @"
=== win.smack | Winners | scene | walk+winning, walk+fresh+rich, bigwin+walk | A=walk | w4 pause900
start:
  *come A
  *arms A hip
  A: So you are the genius. / Look who it is. The wallet with legs. / Enjoying yourself? I can hear your chips from the bar.
  A: You know that is not skill, right? I have seen potted plants with better instincts. / People like you win once and then talk about it until the funeral. / Everybody in here is losing, and you are smiling. Read the room.
  > Polite | Just a lucky evening. Yours will come. -> polite
  > Joke | Stand closer. Some of it might rub off. -> joke
  > Rude | You sound expensive. How much are you down? -> rude
  > Threaten | Walk away while your legs still take orders. -> threat
  ~ silent2
polite:
  ? hot -> politehot
  A: Hm. I had a whole speech ready for somebody worse. / That is annoying. I came here to hate you.
  A: Fine. Keep your head down, though. In this house they count what you carry out.
  *like A 1
  -> end
politehot:
  A: Mine will come? Mine has been coming since April!
  > Joke | Maybe it took the bus. -> joke2
  > Polite | Let me get you a drink. You look like April. -> drink
  > Rude | Then it saw you and turned round. -> square
  ~ silent2
joke2:
  ? angry -> square
  A: The bus! ... That bus goes past my house, too.
  -> end
drink:
  A: ... A double. And I still do not like you.
  *pay s a double
  *like A 2
  -> end
joke:
  ? funny -> rub
  A: I have been standing next to money all my life. It never rubs.
  *like A -1
  -> end
rub:
  *step A closer
  A: Like this? Closer? Do I look rich yet?
  > Joke | A little. Around the ears. -> ears
  > Rude | You look like my shadow with a grudge. -> rude
  ~ ears
ears:
  A: Ha! All right, all right. Buy yourself some bigger pockets.
  *like A 2
  -> end
rude:
  *heat A 1
  A: That is none of your business! / ... Three hundred. And the car. Why am I telling you this?
  ? boil -> square
  A: I hope the next card you see is a parking ticket.
  *like A -2
  *later 400 win.smack2 A
  -> end
threat:
  ? mild -> scared
  *film
  A: Ooooh. Did everybody hear that? The plant has thorns!
  > Joke | I am mostly leaves, really. -> ears
  > Threaten | One more word. -> square
  > Polite | Forget it. Long night. -> polite
  ~ silent2
scared:
  A: Legs. Right. They are taking orders. They are going.
  *leave A
  *suspect threat 3
  -> end
square:
  A: You know what else is free tonight? THIS!
  *fight A
silent2:
  A: Nothing to say? Of course not. Money talks for you. / Rich and rude. The full set.
  *like A -1
  -> end
away:
  A: That is right, take your victory lap! / Run along! The money will find somebody smarter!
  *like A -1
  -> end

=== win.smack2 | Winners | scene | never | A=near | story
start:
  *come A
  ? winning -> still
  A: Well, well. How is the genius now? Lighter, I see.
  > Polite | You called it. -> called
  > Joke | I am letting it rest outside. -> called
  > Rude | Still richer than you. -> bitter
  ~ called
called:
  A: It gives me no pleasure. That is a lie. It gives me a lot of pleasure. Drink?
  *like A 2
  -> end
still:
  A: STILL? Still winning? What did you do, marry the dealer?
  > Joke | We are keeping it quiet until spring. -> called2
  > Rude | Watch and learn. -> bitter
  > Bribe [pay s] | Here is {s}. Go and win something yourself. -> gift
  ~ bitter
called2:
  A: I hate that I laughed at that.
  *like A 1
  -> end
gift:
  A: I do not need your... is that real? Fine. It is a loan. From you, to my dignity.
  *like A 3
  -> end
bitter:
  A: I am going to go home and tell the dog about you. It will be on my side.
  -> end

=== win.crowd | Winners | small | bigwin, jackpot | A=walk B=mate? | w3 pause200 seat again
start:
  *crowd clap
  *mood A cheer
  A: Would you look at that! / That is a mortgage! That is a whole mortgage! / Ladies and gentlemen, the drinks are on that one!
  B: They let anybody win in here. / I sat there yesterday. That is my money. / Beginner. Look at the shoes. Beginner.
  -> end

=== win.friend | Winners | scene | walk+fresh, jackpot+walk | A=walk | w2.4 pause1200
start:
  *come A
  *mood A cheer
  A: There you are! My oldest friend! / Hey! It is me! We grew up together, starting now!
  > Joke | Of course! You still owe me a bicycle. -> bike
  > Polite | Do I know you? -> know
  > Rude | We met? When I was poorer? -> rude
  > Bribe [pay s] | Here is {s}. Be somebody else's friend. -> paid
  ~ know
bike:
  ? funny -> bikeok
  A: Bicycle. Yes. That is exactly why I came. If you lend me {m}, I can finally buy it back.
  > Joke [pay m] | For the bicycle. -> lent
  > Rude | Nice try, stranger. -> rude
  ~ rude
bikeok:
  A: The red one! With the bell! See, I KNEW we had something.
  *like A 2
  A: Honestly, I just wanted to stand next to it for a minute. It is warm here.
  -> end
know:
  A: Not yet! That is the beautiful part. A small thing among friends: {m}. By Friday you have it back.
  > Polite [pay m] | All right. Friday. -> lent
  > Joke | Which Friday? -> which
  > Rude | No. -> rude
  ~ rude
which:
  A: That is a very cold question for a friend.
  *leave A
  -> end
lent:
  A: You are a saint! They will put you on a window!
  *leave A
  % 45 -> back1
  *like A 1
  -> end
back1:
  *later 330 win.friend2 A
  -> end
rude:
  A: Success has changed you. / I liked you better a minute ago, when I did not know you.
  *like A -1
  -> end
paid:
  A: Best friendship I ever had.
  *leave A
  -> end
away:
  A: I will call you! I will find out your name and I will call you!
  -> end

=== win.friend2 | Winners | scene | never | A=near | story
start:
  *come A
  A: Friday! It is not Friday, I know. But I hit one, and here: double. {2m}. Count it.
  *gain 2m a loan came back
  > Polite | I did not expect to see you again. -> nice
  > Joke | So, about that bicycle. -> nice
  ~ nice
nice:
  A: Neither did I. That is why I ran here. Before I thought about it.
  *like A 3
  *mood A cheer
  -> end

=== win.sleeve | Winners | scene | walk+winning, walk+fresh | A=walk:f | w1.6 pause900
start:
  *come A
  A: Do not be alarmed. I only need your sleeve for a second.
  > Polite | My sleeve? Go ahead. -> touch
  > Joke | That one is empty. The good one is on the left. -> left
  > Rude | No touching the merchandise. -> no
  ~ touch
touch:
  *gesture A 0
  *wait 1.2
  A: Thank you. That is six sleeves tonight. Yours is the first one that hummed.
  *later 170 win.sleeve2 A
  *like A 1
  -> end
left:
  A: See, the others never tell you that!
  *gesture A 0
  *later 170 win.sleeve2 A
  *like A 1
  -> end
no:
  A: Then I will just think about it. You cannot stop me thinking about your sleeve.
  -> end
away:
  A: Come back! It is a small sleeve! I mean a small request!
  -> end

=== win.sleeve2 | Winners | scene | never | A=near | story
start:
  *come A
  % 50 -> won2
  A: It was not the sleeve. I touched the wrong half of you.
  *mood A slump
  -> end
won2:
  *mood A cheer
  A: Black thirteen! Three times! With the sleeve hand! Here, this is the sleeve's share.
  *gain s the sleeve's share
  > Joke | The other sleeve wants to talk to you. -> ha
  > Polite | I will tell it. -> ha
  ~ ha
ha:
  A: Never wash it.
  *like A 2
  -> end

=== win.low | Winners | small | walk+winning | A=boss | w2 pause800
start:
  *look A
  A: Lovely evening you are having. We noticed. / Good run. The office asked me how to spell your name. / Someone upstairs drinks to your health tonight. I would drink slowly, too.
  -> end

=== lose.wise | Losers | scene | walk+losing, walk+broke | A=walk | w2.6 pause900
start:
  *come A
  *mood A talk
  A: I saw your face at that table. I know that face. I shave it every morning. / May I give you some advice? It is worth exactly what you pay for it.
  > Polite | Please. -> advice
  > Joke | Is it double or nothing? -> joke
  > Rude | Did I ask? -> rude
  ~ advice
advice:
  A: When you are down, you buy a sandwich. Nobody ever lost a house on a sandwich.
  % 40 -> sandwich
  A: And never borrow from the window with the nice lady. She is nice because she can wait.
  *like A 1
  -> end
sandwich:
  *gain s for a sandwich
  A: Here. {s}. That is for the sandwich, and I will check.
  *later 240 lose.sandwich A
  *like A 1
  -> end
joke:
  A: That is what my brother said. He lives in the car now. Nice car, though.
  -> end
rude:
  A: No. Neither did I, twenty years ago. Good luck, then.
  *like A -1
  -> end
away:
  A: It was going to be about a sandwich!
  -> end

=== lose.sandwich | Losers | scene | never | A=near | story
start:
  *come A
  A: So. How was the sandwich?
  > Lie | Delicious. Cheese. -> lie
  > Polite | It turned into a bet. I am sorry. -> truth
  > Joke | It asked to be a sandwich on red. -> joke
  ~ truth
lie:
  ? nosy -> caught
  A: Good. Cheese is honest.
  *like A 1
  -> end
caught:
  A: The kitchen has been closed since six. ... Cheese.
  *like A -2
  -> end
truth:
  A: I know. I did the same with mine. Come on, I am buying. One you can chew.
  *like A 2
  -> end
joke:
  A: Did it come in?
  P: No. / Not even close.
  A: They never do. Not with mustard, either.
  *like A 1
  -> end

=== lose.mock | Losers | scene | walk+losing | A=walk | w2 pause900
start:
  *come A
  A: Ouch. I watched that. I had to look away twice. / Are you doing that on purpose? It is almost an art.
  > Joke | I am training them to feel safe. -> joke
  > Polite | Bad night. It happens. -> polite
  > Rude | Go and lose your own money. -> rude
  > Threaten | Say art again. -> threat
  ~ polite
joke:
  A: Then they must feel like babies in a blanket.
  *like A 1
  -> end
polite:
  A: ... Now I feel bad. I hate it when they are nice about it.
  -> end
rude:
  A: I did! That is why I am watching yours!
  -> end
threat:
  ? mild -> scared
  A: Aaaart. There. I put extra letters in.
  > Joke | You are lucky I respect artists. -> joke
  > Threaten | (Roll up your sleeves.) -> square
  ~ polite
square:
  *began
  *film
  A: Finally you are betting on something you can see!
  *fight A
scared:
  A: Craft! I meant craft!
  *leave A
  -> end
away:
  A: And now the conversation is lost as well!
  -> end

=== lose.toast | Losers | small | walk+losing, walk+broke | A=walk | w1.4 pause700
start:
  *look A
  A: Chin up. They have to leave you the shoes. It is a rule. / I lost my watch in here. Now I have all the time in the world. / First night? No? Oh dear.
  -> end

=== table.next | At the table | small | table+pause+winning, table+pause+fresh | A=seat | w3 pause120 seat again
start:
  *look A
  A: You are doing something. I do not know what, but keep doing it. / Save some for the rest of us. / If you win the next one, I am moving to your side of the table. / I bet against you once tonight. Never again. / Whisper your numbers to me. I am a grave. / Sit still. You have the good chair. Do not let the chair know. / If I had your luck and my brains, I would be dangerous. / Would you mind being unlucky for five minutes? Just to be polite.
  -> end

=== table.moan | At the table | small | table+pause+losing, table+pause | A=seat | w2 pause150 seat again
start:
  *look A
  A: I had that feeling. Then I ignored the feeling. Story of my life. / They changed the carpet. It was luckier before the carpet. / One more, then I go home. You are my witness. / At home they think I am at choir. / I do not gamble. I invest very quickly. / If I stand up now, it wins. If I stay, it does not. Explain that. / Do you smell coffee, or is that hope? / I have a feeling in my knee. It is never about money. / My lucky number moved. It did not leave an address. / They should put a bell on that dealer. / I told myself: one hour. I am a terrible listener. / That was my rent. It looked so small, lying there. / I brought a book in case I get bored. It is about somebody who goes home. / You ever win so little that it feels like losing? No? Sit with me a while.
  -> end

=== table.dealer | At the table | small | felt+pause | A=dealer | w3 pause170 seat again
start:
  *look A
  A: Take your time. I am paid by the hour and by the sigh. / Somebody asked me tonight if the cards are real. I said: more real than your plan. / Nine hours on these feet. They have started to talk back. / Good luck. I say it to everyone. I mean it about twice a night. / The gentleman before you talked to his chips. They did not listen either. / I dealt to a judge once. The words he used, I had to look up. / My mother wanted a doctor in the family. I said: I cut every day. / If you hear a click, that is my back. It is not the shoe. / We are not allowed to wish. We are allowed to nod. Watch me nod. / Somebody left their teeth here on Sunday. We dealt around them. / I see your cards last, and I still worry first.
  -> end

=== table.dealerwin | At the table | small | felt+pause+winning | A=dealer | w3 pause200 seat again
start:
  *look A
  A: You are making me look bad. Do it a little slower. / Nicely played. Do not turn round, but somebody just wrote that down. / Colour up now and then. Tall towers make people upstairs nervous.
  -> end

=== table.tip | At the table | scene | felt+pause | A=dealer | w2 seat
start:
  *look A
  ? winning -> winning
  A: Long shift. You are the first tonight who did not sneeze on the felt.
  > Polite [pay s] | This is for you. -> tip
  > Joke | The night is young. -> young
  > Rude | Less talk, more aces. -> rude
  ~ end
winning:
  A: The cards like you tonight. They have not even called me in a week.
  > Polite [pay m] | You did the work. Here. -> tipbig
  > Polite [pay s] | For your trouble. -> tip
  > Joke | I will put in a word with them. -> young
  ~ end
tip:
  *warmth 1
  A: Thank you. That is a kindness, and I remember faces. / Very decent. My feet thank you, both of them.
  -> end
tipbig:
  *warmth 2
  A: ... You are going to make me sing. Thank you.
  -> end
young:
  A: Ha. I will hold the tissues ready.
  -> end
rude:
  *warmth -1
  A: Of course. Aces. Let me look under my shoe.
  -> end

=== table.hide | At the table | scene | felt+pause | A=walk | w1.4 seat story
start:
  *come A
  A: Do not look up. I am your cousin. I have been here all evening.
  > Joke | Then you owe me for dinner, cousin. -> yes
  > Polite | Who are we hiding from? -> who
  > Rude | Find another family. -> no
  ~ yes
who:
  A: A tall person with a small notebook. I owe the notebook.
  > Polite | Stand behind me. -> yes
  > Bribe [pay s] | Here is {s}. Hide in a taxi. -> taxi
  > Rude | Not my notebook. -> no
  ~ yes
yes:
  *call B boss
  B: Good evening. I am looking for somebody. Nervous. Bad shoes.
  > Lie | Nobody here but my cousin and me. -> lie
  > Polite | (Look very slowly at the shoes.) -> tell
  > Joke | That is every guest in the house. -> lie
  ~ lie
lie:
  *suspect lie 4
  B: Your cousin. How nice. Family is everything. We say that upstairs, too.
  *leave B
  *wait 1.5
  A: You saved my evening. Possibly my knees. I will not forget it.
  *like A 4
  *later 420 table.hide2 A
  -> end
tell:
  B: Ah. Thank you. The house will remember who helps the house.
  *warmth 2
  *exit A
  A: COUSIN! How could you!
  *like A -4
  -> end
taxi:
  A: You are an angel with bad timing. Goodbye, table. Goodbye, coat.
  *exit A
  *like A 2
  -> end
no:
  A: Cold. Even for a cousin.
  *leave A
  *like A -1
  -> end

=== table.hide2 | At the table | scene | never | A=near | story
start:
  *come A
  A: Cousin! I paid the notebook. All of it. The boss of the notebook even shook my hand. I counted my fingers afterwards.
  *gain m a debt of thanks
  A: That is for you. For being family when it was inconvenient.
  > Joke | Same time next week? -> no2
  > Polite | Stay out of notebooks. -> no2
  ~ no2
no2:
  A: Never again. Until Thursday.
  *like A 1
  -> end
";
        internal const string People = @"
=== who.dolores | Characters | scene | walk, back+walk | A=new:dolores | w3 story
start:
  *come A
  ? flag:dolores -> again2
  *flag dolores
  A: You. Young thing. Hold my purse, I need both hands to swear.
  > Polite | Of course, madam. -> hold
  > Joke | Is it loaded? -> loaded
  > Rude | I am not a coat rack. -> rude
  ~ hold
hold:
  *mood A talk
  A: That bloody, thieving, tin-hearted son of a lawnmower took my last forty!
  *crowd look
  A: Better. Thank you. I am eighty-one. The doctor says I must let it out.
  *like A 2
  -> bet
loaded:
  A: With peppermints and one hammer. You learn, at my age.
  *like A 2
  -> bet
rude:
  A: No. A coat rack has manners. My grandson said that once, too. Now he drives me.
  > Polite | Forgive me. Give me the purse. -> hold
  > Rude | Poor boy. -> cold
  ~ cold
cold:
  A: Remember my face, sugar. I will certainly remember yours.
  *like A -3
  -> end
bet:
  A: Now. {s} says I can tell you what you do wrong at the tables. In one sentence.
  > Joke [pay s] | You are on. -> tellbet
  > Polite | I would rather not know. -> soft
  ~ soft
tellbet:
  A: You look at the money instead of at the door.
  > Polite | ... Keep the {s}. -> keeps
  > Joke | That is two sentences if you cough. -> keeps
  ~ keeps
keeps:
  A: I always do. My Harold owned a tenth of this place, once. Then he stopped looking at the door.
  *suspect questions 1
  *like A 1
  *later 500 who.dolores2 A
  -> end
soft:
  A: Nobody ever does. Give me my purse. And count your fingers.
  *later 500 who.dolores2 A
  -> end
again2:
  ? enemy -> enemy2
  A: Still alive, sugar? Good. I put money on it.
  > Joke | What were the odds? -> odds
  > Polite | You look wonderful, madam. -> flat
  ~ flat
odds:
  A: Bad. That is why I am rich tonight. Here, your part.
  *gain s she bet on you
  -> end
flat:
  A: I look like a boiled glove, and I have never felt better.
  -> end
enemy2:
  A: There is the coat rack.
  *crowd look
  A: Listen, everybody! This one is rude to old ladies!
  *warmth -1
  > Polite | You were right. I am sorry. -> peace
  > Rude | Only to loud ones. -> cold
  ~ cold
peace:
  A: Took you long enough. Hold my purse.
  *like A 6
  -> end

=== who.dolores2 | Characters | scene | never | A=near | story
start:
  *come A
  A: Quick. My ride is here. I have a system for the slots, and I am too old to carry it home.
  > Polite | I am listening. -> sys
  > Joke | Is it the hammer? -> sys
  ~ sys
sys:
  A: When you are ahead, you put half of it in the shoe. And you never, ever tell them which shoe.
  *exit A
  A: Forty years, sugar. They never asked about the shoe.
  *like A 1
  -> end

=== who.wendell | Characters | scene | walk+pit, walk+slots | A=new:wendell | w2.6 story
start:
  *prop A book
  *come A
  ? flag:wendell -> later2
  *flag wendell
  A: Eleven, seventeen, red, sigh, cherry. It repeats. It ALL repeats. Do you want to see the pattern?
  > Polite | Show me. -> show
  > Joke | Does it repeat that you are broke? -> joke
  > Rude | Get your notebook out of my face. -> rude
  ~ show
show:
  *mood A talk
  A: Every ninth waitress turns left. After that, the wheel is nervous. The book is {m}. The first page is free.
  > Bribe [pay m] | Fine. Give me the book. -> bought
  > Joke | What is on the first page? -> page
  > Rude | It is a shopping list. -> list
  ~ page
page:
  A: Eggs. ... No, wait. Other way round.
  > Rude | It IS a shopping list. -> list
  > Polite [pay s] | Here is {s} for the eggs. -> eggs
  ~ list
list:
  A: That is what THEY want you to think! Eggs is a code!
  > Joke | What is milk, then? -> milk
  > Polite | Good luck with it, Wendell. -> bye
  ~ bye
milk:
  A: ... Milk is the baccarat table. How did you know? Who ARE you?
  *step A back
  *leave A
  -> end
bought:
  *prop A none
  A: You will not regret it. Do not open it near a camera. Or near water. Or on Tuesdays.
  *flag pattern
  *suspect system 5
  *like A 2
  *later 300 who.wendell2 A
  -> end
eggs:
  A: That is the kindest thing the system never predicted.
  *like A 3
  -> end
joke:
  A: That does repeat, yes. But at growing intervals! Which is progress!
  *like A 1
  -> end
rude:
  A: You were on page forty, you know. Angry person, by the lamp. I had you as a Wednesday.
  -> end
bye:
  A: Luck. Did you hear that? Luck. Amateurs.
  -> end
later2:
  ? enemy -> rude
  A: Nineteen, black, sneeze. Hello. You are early. You are not due until the sneeze.
  > Joke | Achoo. -> achoo
  > Polite | How is the pattern? -> how
  ~ how
achoo:
  *mood A cheer
  A: IT WORKS!
  *like A 2
  -> end
how:
  A: It has a second pattern inside. Smaller. It says hello.
  -> end
away:
  A: You will be back at eleven past! I have it in writing!
  -> end

=== who.wendell2 | Characters | scene | never | A=near | story
start:
  *come A
  A: I need the book back. I found a mistake. Page nine. Page nine changes everything.
  > Polite | Take it. Keep the money, too. -> give
  > Joke | I already followed page nine. -> nine
  > Bribe | For double, it is yours again. -> double
  ~ give
give:
  *prop A book
  *like A 3
  A: You are listed as a friend from now on. In ink.
  -> end
nine:
  A: And? AND? Was it the waitress? It was the waitress, was it not?
  -> give
double:
  % 60 -> pays
  A: That is robbery! ... It says here you would say that. Here is what I have.
  *gain s for page nine
  -> end
pays:
  A: Page twelve says I pay it. So I pay it.
  *gain 2m for the book of patterns
  *prop A book
  -> end

=== who.marvin | Characters | scene | walk+bar, walk+foyer, walk | A=new:marvin B=mate | w2.2 story
start:
  *come A
  A: Marvin the Magnificent! Retired by popular demand! I need one volunteer and one of your chips.
  B: Do not do it.
  > Polite [pay s] | Here is {s}. Amaze me. -> trick
  > Joke | Do I get the chip back, or the volunteer? -> joke
  > Rude | I make money disappear myself, thanks. -> rude
  ~ rude
joke:
  A: Statistically, both. Come on. {s}. For art.
  > Polite [pay s] | For art. -> trick
  > Rude | Art is closed. -> rude
  ~ rude
trick:
  *gesture A 1
  A: I put it here. I close the hand. I breathe on it. I think of my mother.
  *crowd look
  *wait 1
  A: And it is... wait. No. That is not supposed to be empty.
  B: It is always empty.
  > Joke | Best trick I ever paid for. -> applause
  > Rude | My chip, Marvin. -> chip
  > Polite | Take your time. -> chip
  ~ chip
chip:
  A: Do not panic! Check your left pocket!
  *wait 1.2
  % 60 -> found
  A: The other left? ... Oh dear. Somebody in this room is having a lovely surprise.
  *later 150 who.marvin2 B
  -> end
found:
  *gain 2s chips out of thin air
  *mood B clap
  A: TWO chips! Ha! It has never done that before! Where did the second one come from?
  B: ... That one is mine.
  *like A 2
  -> end
applause:
  *mood A cheer
  A: You see, Doris? SOMEBODY understands the work!
  B: My name is not Doris.
  *like A 2
  -> end
rude:
  A: Everybody is a magician, and nobody has a rabbit.
  -> end
away:
  A: And the volunteer... vanishes! Thank you! Thank you!
  -> end

=== who.marvin2 | Characters | small | never | A=near | story
start:
  *come A
  A: Excuse me. I just sneezed, and this fell out of my ear. Is it yours?
  *gain 2s out of an ear
  *wait 0.6
  A: Please tell your friend to stop.
  -> end

=== who.sunny | Characters | scene | walk+!pit | A=new:sunny | w2.2 story
start:
  *come A
  ? flag:watch -> watch2
  A: Psst. You look like somebody who does not know what time it is.
  > Polite | What do you have? -> open
  > Joke | Late, judging by your coat. -> open
  > Rude | Time for you to go. -> rude
  ~ open
open:
  *arms A hip
  A: Forty watches, eleven of them running. For you: {m}. It belonged to a sea captain. He is fine, do not ask.
  > Bribe [pay m] | I will take the captain's. -> buy
  > Joke | Which eleven? -> which
  > Rude | It says MADE WITH LOVE BY BRENDA. -> brenda
  ~ which
which:
  A: That changes during the day. {s}, last offer, and you never saw the coat.
  > Bribe [pay s] | Deal. -> buy
  > Polite | No, thank you. -> no
  ~ no
brenda:
  A: Captain Brenda. A hard woman. A hard sea.
  > Bribe [pay s] | {s}, for Captain Brenda. -> buy
  > Joke | I salute her. No. -> no
  ~ no
buy:
  *flag watch
  A: Pleasure. If it stops, shake it. If it starts to smoke, it is waterproof.
  *suspect fence 3
  *later 260 who.sunny2 A
  *leave A
  -> end
no:
  A: You will be late for something one day, and you will think of me.
  -> end
rude:
  A: Fine! But when you hear ticking tonight, that was me.
  -> end
watch2:
  A: How is the captain's watch?
  > Joke | It runs. Mostly away. -> jk
  > Rude | It is a compass. -> comp
  ~ jk
jk:
  A: Then it is one of the good ones!
  -> end
comp:
  A: And were you lost? No! You are welcome!
  *like A 1
  -> end
away:
  A: Tick tock, my friend! Tick tock!
  -> end

=== who.sunny2 | Characters | scene | never | B=boss | story
start:
  *come B
  B: Forgive me. That is a very unusual watch. My uncle lost one just like it. In this house. Off this wrist.
  > Polite | Then it is his. Take it. -> give
  > Lie | It was my grandmother's. Captain Brenda. -> lie
  > Joke | It is a compass. Your uncle must be north. -> joke
  > Bribe [pay m] | Let me buy your uncle a new one. -> bribe
  ~ give
give:
  B: You are a thoughtful person. My uncle likes thoughtful persons. He sends you this for your trouble.
  *gain 2m from the uncle
  *warmth 2
  -> end
lie:
  *suspect lie 5
  B: Brenda. Yes. That is my aunt.
  *wait 1
  B: Enjoy the watch. It is later than you think.
  -> end
joke:
  *warmth -1
  B: He is. Very far north. And very quiet.
  -> end
bribe:
  *suspect bribe 3
  B: ... That is generous. And quick. Interesting how quick.
  -> end

=== who.gil | Characters | scene | walk+bar, walk+pit, walk+poker | A=new:gil | w1.8 story
start:
  *come A
  *gesture A 5
  A: Place your... Sorry. I am off duty. I cannot stop. I dealt my wife the breakfast this morning.
  > Joke | Hit me. -> hit
  > Polite | You should sleep, friend. -> sleep
  > Rude | Then deal yourself out of my way. -> rude
  ~ sleep
hit:
  *gesture A 0
  A: Toast. Eggs. ... Bust. You had too many eggs.
  *mood A cheer
  *like A 2
  -> gossip
sleep:
  A: I count sheep in decks. Fifty-two, shuffle, fifty-two, shuffle. No more bets, no more sheep.
  -> gossip
gossip:
  *step A closer
  A: Listen. When a new dealer comes in early, it is not because the old one is tired. It is because of you. You did not hear it from me.
  *suspect questions 2
  *like A 1
  -> end
rude:
  A: No insurance on that attitude, I see.
  -> end
away:
  A: Colour change! Player walks!
  -> end

=== who.oskar | Bets with people | scene | walk+bar, walk+lounge, walk+foyer | A=new:oskar | w2.2 story
start:
  *come A
  *prop A toy
  A: This is Gertrude. That is Lightning. They are wind-up ducks, and they race. {s}, and you choose.
  > Joke [pay s] | Gertrude. I trust the hips. -> race
  > Bribe [pay s] | Lightning. Obviously. -> race
  > Rude | Those are ducks. -> ducks
  > Polite | Not tonight, thank you. -> no
  ~ no
ducks:
  A: And that is a casino. We are all choosing to believe in something.
  > Polite [pay s] | Fair. Gertrude. -> race
  > Rude | I believe in walking on. -> no
  ~ no
race:
  *crowd look
  A: You wind yours. Let go at the right moment!
  *press 3 won2 lost2 Wind the duck
won2:
  *mood A cheer
  *crowd cheer
  A: By a beak! By one single beak! Take it, take it, she earned it!
  *gain 2s a duck race
  *like A 2
  > Joke | Double or nothing? -> double
  > Polite | Give her some bread from me. -> bread
  ~ bread
double:
  A: Never. The ducks have a union.
  -> end
bread:
  A: She will be impossible at home now.
  -> end
lost2:
  A: She stopped halfway. She does that. She thinks about things.
  > Joke | I know the feeling. -> bread2
  > Rude | Your duck is rigged! -> rigged
  ~ bread2
bread2:
  A: That is why people love her. Nobody ever loved Lightning.
  *like A 1
  -> end
rigged:
  *mood A slump
  A: In front of the ducks. You said that in front of the ducks.
  *like A -2
  -> end
no:
  A: They heard you, you know.
  -> end
away:
  A: And there goes the crowd favourite!
  -> end

=== who.bruno | Bets with people | scene | walk+bar, walk+poker, winning+walk | A=new:bruno | w2.2 story
start:
  *come A
  ? flag:arm -> rematch
  A: You have the arms of a librarian. {m} says I put your hand on that bar in five seconds.
  > Joke [pay m] | Librarians lift books all day. -> go
  > Rude [pay m] | Put your money where your sleeve is. -> go
  > Polite | I bruise easily. No. -> no
  > Bribe [pay s] | {s}, and we tell everybody I won. -> act
  ~ no
go:
  *flag arm
  *crowd look
  A: Elbow down. Eyes on me. Do not cry on the wood.
  *press 5 won2 lost2 Hold against him
won2:
  *crowd cheer
  *shake 1
  A: WHAT? The bar moved! Who moved the bar?
  *gain 2m arm wrestling
  > Joke | Quiet, please. This is a library. -> lib
  > Polite | You nearly had me. -> pol
  ~ pol
lib:
  A: Ha HA! I am going to read a book! I am going to read ALL of them!
  *like A 3
  -> end
pol:
  A: That is a lie, and I love you for it.
  *like A 3
  -> end
lost2:
  *shake 2
  *crowd gasp
  A: Four seconds. The fifth one was a gift.
  > Joke | I let you, because of your mother. -> mum
  > Rude | You lifted your elbow. -> elbow
  ~ mum
mum:
  A: She is here tonight! She will be so happy!
  *like A 1
  -> end
elbow:
  *heat A 2
  A: My elbow has never told a lie in its life!
  > Polite | My mistake. Good match. -> mum
  > Threaten | It is telling one now. -> square
  ~ mum
square:
  *began
  A: Then talk to the elbow!
  *fight A
act:
  *crowd look
  A: OH NO! SUCH STRENGTH! MY ARM! WHO IS THIS PERSON?
  *crowd clap
  *mood A slump
  *wait 1
  A: Was that good? I did some theatre.
  *like A 2
  -> end
no:
  A: Honest arms. Weak, but honest.
  -> end
rematch:
  A: The library is open again? {m}. Same bar.
  > Joke [pay m] | Same bar. -> go
  > Polite | The library is closed. -> no
  ~ no
away:
  A: Run, little book!
  -> end

=== who.coin | Bets with people | scene | walk+bar | A=walk | w2.4 pause1500
start:
  *come A
  A: {s} says the bartender serves me before you. I am charming. You are, well, here.
  > Joke [pay s] | My wallet is charming. -> go
  > Polite | You win. I am not thirsty. -> no
  > Rude | He serves water to plants, too. -> rude
  ~ no
go:
  *press 3 won2 lost2 Catch his eye
won2:
  A: He looked right through me. Like a window. Like a cheap window.
  *gain 2s first at the bar
  *like A 1
  -> end
lost2:
  A: And that, my friend, is what eyebrows are for.
  -> end
no:
  A: Everybody is thirsty in here. That is why the light is like this.
  -> end
rude:
  *heat A 1
  A: He does what? ... I will be over there, being charming at somebody else.
  *like A -1
  -> end

=== who.stare | Bets with people | scene | walk, stare | A=walk | w1.6 pause1500
start:
  *come A
  A: Staring contest. {s}. First one to blink is a tourist.
  > Joke [pay s] | My eyes have been dry since the last bill. -> go
  > Polite | I blink for a living. No. -> no
  > Rude | I have seen enough of you already. -> rude
  ~ go2
go2:
  A: Oh, you have started already! Respect!
  -> no
go:
  *wait 1
  *press 4 won2 lost2 Do not blink
won2:
  A: AH! There was a fly! There was a... all right. There was no fly.
  *gain 2s a staring contest
  *like A 1
  -> end
lost2:
  A: Tourist. Welcome! The gift shop is by the door.
  -> end
no:
  A: Shame. You have good lids.
  -> end
rude:
  A: That counted as a blink.
  -> end
";
    }
}
