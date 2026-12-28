namespace Casino.Mob;

// SPOILERS for anybody who wants to play. Five people who may ask you to sit down, a dinner, and a drive.
internal static class BackRoomTexts
{
    public const string Script = """
# pym | Mr. Pym | likes Polite 15, Beg -5, Rude -25, Joke 0, Pay 5, Truth 10
== open
Do sit down. Not that chair, that chair has a history. Coffee? Now, {alias}. You leave with {money} and I am left with a feeling. May we talk about the feeling?
~ Thank you for coming. I know you were not asked, not in words. I am the manager, I apologise for the room, and I would like to understand {money}.
~ Mind the step. People always miss the step. I have here a list of your evening. It is a very good evening. It is almost too well written.
* [Polite 50] "I was lucky. I would like to stay lucky." {belief +5} -> luck | notluck
* [Lie 45] "It is my cousin's money. She trusts me with it." -> cousin | hole
* [Joke 40] "Is this about the towels?" -> towels | nojoke
* [Pay] "How much does a feeling cost?" {if money 100} -> price
* [Truth] "I am good at this. That is all it is." {belief +10} -> honest
* [Silent] Look at the chair with the history. {patience -10} -> chair
== luck
! belief +10
Luck. I believe in luck, I have seen it. It usually comes in with a hat on and leaves without one. You came in with a plan.
* [Polite 60] "If I had a plan, would I be sitting here?" {belief +10} -> soft | notluck
* [Pay] "Let me buy the house a new chair." {if money 100} -> price
* [Offer 45] "Put me to use, then. I notice things." -> useful | nouse
== notluck
! patience -15
I would so like to say yes to that. Look, I have even moved my hand as if to say yes. And the hand stopped.
~ That was a nice sentence. I had one just like it from the gentleman before you. He is not here any more. He took a taxi. Probably.
* [Beg 45] "Please. I have work in the morning." {belief +5} -> soft | cold
* [Pay] "What would move the hand?" {if money 100} -> price
* [Name 45] "Watch the one at the end of the bar instead." -> namer | cold
* [Run 25] Knock over the coffee and go. {patience -30} -> ranout | caughtagain
* [Silent] Drink the coffee. It is very good coffee. {patience +5} -> last
== cousin
! belief +15
A cousin. Good. I have one of those. Mine is not allowed near the money. What does yours do?
* [Lie 60] "She fixes pianos." -> soft | hole
* [Lie 40] "She works for the tax office." -> tax | hole
* [Truth] "She does not exist, Mr. Pym." {belief +15} -> honest
== tax
! belief +20
Does she. How lovely. Two sugars for our guest. I think there has been a misunderstanding, and I think it was entirely in this room.
* [Polite] "These things happen." -> letgo
* [Joke 55] "She says you owe her a letter." -> letgo | hole
== hole
! patience -20; belief -10
You said that very fast. True things are slower, they have to come from further away. Shall we start again?
* [Truth] "Yes. No cousin. Just me and the cards." {belief +15} -> honest
* [Lie 30] "It is the truth. Ring her." -> soft | cold
* [Pay] "Let us start with money." {if money 100} -> price
* [Beg 40] "I panicked. You are very frightening when you are kind." {belief +5} -> soft | cold
== towels
! belief +10; patience +10
Ha. No. Though I did wonder who takes a bath in a casino. You are funny. It is harder to be cross with funny people. I am managing it, but it is harder.
* [Joke 55] "Then let me go before I run out of jokes." -> soft | nojoke
* [Polite 60] "I am sorry about the evening. I enjoyed it." -> soft | notluck
* [Pay] "What does a joke cost?" {if money 100} -> price
== nojoke
! patience -15
I waited a moment, in case it was the kind of joke that needs time. It was not. Let us be two serious people now.
* [Truth] "All right. I play well, and I pushed it." {belief +15} -> honest
* [Pay] "Serious people talk about money." {if money 100} -> price
* [Name 40] "Seriously: your dealer at the next table is the problem." -> namer | cold
* [Silent] Be serious. -> last
== chair
The chair? One of its legs is new. The last guest leaned back too far in his story. You see, I am an open book. And you are a wallet that will not open.
* [Pay] Open the wallet. {if money 100} -> price
* [Truth] "I win because I pay attention. That is the story." {belief +15} -> honest
* [Offer 45] "I could be on your side of the table." -> useful | nouse
* [Lie 40] "I have a weak heart. The doctor says no chairs." -> soft | hole
== honest
! belief +15
There. That did not hurt, and you do not know how unusual that is for this room. You understand that I cannot have it. If everybody paid attention we would have to sell sandwiches.
* [Polite 65] "Then tell me what you can have." -> soft | cold
* [Offer 60] "Let me pay attention for you." -> useful | nouse
* [Pay] "Take a share, and I take my hat." {if money 100} -> price
* [Rude 25] "You could try fair odds." {patience -20} -> letgo | cold
== price
Now we speak the same language, and nobody has raised a voice. Half of what is on you, for the flowers. We have a lot of flowers.
* [Pay] "Flowers it is." Hand over {half}. {pay 50%} -> paid
* [Polite 50] "A quarter. They are carnations." -> quarter | cold
* [Pay 65] "All of it, and you never saw me." {pay 100%} -> unseen | paid
* [Rude 25] "I hope they die." {patience -25} -> soft | cold
== quarter
! pay 25%
Carnations. I will have to tell her. A quarter. You are hard to dislike, and I have had training.
* [Polite] "Thank you, Mr. Pym." -> !paid
== paid
Thank you. You will find your coat brushed. We do that. I would not come back this week in that face, if you see what I mean. I say it as a friend. I say it to everybody as a friend.
* [Polite] Take the coat. -> !paid
== unseen
! heat -30
All of it! I am touched. Nobody has ever been here tonight, least of all you. The back door sticks a little, do push.
* [Polite] Push. -> !free
== soft
! belief +5
I am going to do something I tell the others never to do. I am going to like you. It will be over by the morning, so be quick.
* [Polite 70] "Then good night, Mr. Pym." -> letgo | terms
* [Offer 55] "If you ever need somebody..." -> useful | terms
* [Joke 45] "Do I get a biscuit for the road?" -> biscuit | terms
== biscuit
You do. You get two. One is for whoever asks where you have been. You were eating a biscuit.
* [Joke] Take two biscuits. -> !free
== terms
Terms, then. You go home, your face goes in the book, and your luck goes for a long walk. If I see all three in here together, I shall have to be sad at you.
* [Polite] "That is fair." -> !marked
* [Pay 70] "And if my face stayed out of the book?" {if money 400; pay 40%} -> !chance | !marked
== letgo
! belief +10
Go. Go on. Through the front, with your head up, like a guest. If somebody asks, we talked about towels.
* [Polite] Go like a guest. -> !free
== useful
! belief +5
You know, that is not the silliest thing anybody has said in that chair. There is a small matter. Not illegal. Illegal is such a big word for such a small matter.
* [Offer] "I like small matters." -> !favour
* [Polite 45] "On second thoughts, I would rather pay." {if money 100; pay 35%} -> paid | offended
* [Joke] "How small?" -> small
== small
You could carry it in one hand. You are not to ask what it is. You will want to. That is the interesting part of the job.
* [Offer] Shake the hand. -> !favour
* [Polite] "No, thank you. Put me in the book." -> !marked
== nouse
! patience -10
You would be wonderful, and I would never sleep again. No.
* [Pay] "Then money." {if money 100} -> price
* [Beg 45] "Then let me go. I will be somebody else's problem." -> soft | cold
* [Silent] Say nothing, nicely. -> last
== offended
! patience -25
First yes, then no. It is a very small room for that much turning round.
* [Offer] "Yes, then. Final yes." -> !favour
* [Rude 20] "No. Final no." -> letgo | cold
== namer
! belief +5; fact named_someone
That one. Hm. I have wondered about that shirt. You understand that I will ask, and that he will be asked by somebody with less coffee.
* [Name] "I understand." {heat -10} -> letgo
* [Truth 65] "No. Leave him. I made it up." {belief +20} -> soft | cold
== cold
! patience -20
There goes the sun. I am still smiling, but if you look closely, it is only the lower half.
~ I am putting the lid on the sugar. It is a small thing. In this room it means a lot.
* [Pay] "Everything on me. Here." {if money 1; pay 100%} -> paid
* [Beg 40] "What do you want me to say?" -> last | last
* [Run 25] The door has a handle. Use it. -> ranout | caughtagain
* [Silent] Look at the sugar. -> last
== last
This is the part where I ask once more, and I do not like the next part, there is driving in it. So: why should you walk out of here?
* [Truth 60] "Because dead people do not lose money. I will be back to lose it." {belief +10} -> terms | drivenode
* [Offer 60] "Because you need somebody nobody has seen before." -> useful | drivenode
* [Polite 50] "Because you would feel bad about it, Mr. Pym. You really would." -> terms | drivenode
* [Pay] "Because of this." All of it, on the table. {if money 300; pay 100%} -> terms
* [Rude 10] "Because you do not have the nerve." -> letgo | drivenode
== enough
I am so sorry. I have run out. It is not you, I started the day with very little. Somebody get the door for our guest, and the other door, and the car.
* [Beg 25] "Wait." -> terms | drivenode
* [Pay] Put everything on the table. {if money 200; pay 100%} -> terms
* [Silent] Finish the coffee. -> drivenode
== drivenode
Otis will drive you. He is a careful driver. You will like the stars out there, everybody says so. Well. Nobody has said otherwise.
* [Silent] Get up. -> !drive
* [Joke] "Do I need a jacket?" -> !drive
== ranout
The coffee is on Mr. Pym, the door is behind you, and somebody shouts "Excuse me!" which is the politest hunt you were ever in.
* [Run] Run. -> !fled
== caughtagain
! patience -20; belief -10
Otis was in the doorway. Otis is always in the doorway. In some ways Otis is the doorway. Please, sit. We will need another cup.
* [Polite 45] "It was the coffee. It makes me quick." -> soft | last
* [Pay] "Let me pay for the cup." {if money 100} -> price
* [Silent] Sit. -> last

# lavender | Mrs. Lavender | likes Truth 20, Lie -20, Polite 5, Joke -5, Pay 10, Beg -15, Rude -10
== open
Name? No, I have it. {alias}. I do the books here. Forty-one years. Do not mind the knitting, it is for a nephew. You are a number that will not lie flat, dear.
~ Sit where I can see your hands. I am going to read out some sums, and you are going to tell me where they come from. It is like school, but with a lock.
* [Truth] "The sums are right. I won them." {belief +15} -> sums
* [Lie 40] "There must be a mistake in your adding." -> mistake | nomistake
* [Pay] "Which sum would make it lie flat?" {if money 100} -> flat
* [Joke 45] "What are you knitting?" -> knit | noknit
* [Beg 40] "I need that money." -> need | noneed
== sums
You won {won} tonight. The chance of that is {odds}. I do not say it cannot be. I say that I have never met one, and I have met everybody.
* [Truth 60] "I follow the cards. I do not touch them." {belief +10} -> respect | nomistake
* [Lie 35] "Somebody has to be the one." -> respect | nomistake
* [Pay] "What do you do with odd numbers?" {if money 100} -> flat
* [Offer 55] "You need somebody who can add as fast as you." -> job | nojob
== mistake
! belief +10
...Well, I never. The seven is a one. Forty-one years. If you tell anybody, I shall have to knit you something you cannot take off.
* [Polite] "What seven?" {heat -15} -> letgo
* [Offer 60] "I will not say a word. You could owe me one." {fact lavender_owes} -> letgo | nomistake
== nomistake
! patience -20
There is no mistake in my adding. There was one in 1987, and he does not work here any more.
* [Truth] "Then you know that I did not cheat. I was only good." {belief +15} -> respect
* [Pay] "Take off what you need." {if money 100} -> flat
* [Beg 30] "Please, Mrs. Lavender." -> need | noneed
* [Silent] Watch the needles. -> last
== knit
! belief +10; patience +15
A scarf. It was a scarf. It is now about nine metres. I do not like to stop in the middle of a row, and there is always a row. Hold this wool.
* [Polite] Hold the wool. {belief +15} -> wool
* [Joke 50] "Is it for a giraffe?" -> wool | noknit
== wool
! belief +10
You hold it well. No hurry in the hands. The people who cheat have busy hands. ...What am I going to do with you?
* [Truth 70] "Let me go. I will win less, somewhere else." -> letgo | terms
* [Pay 75] "Take a tenth, for wool." {if money 100; pay 10%} -> letgo | terms
* [Offer 60] "I hear things that do not reach the books." -> job | nojob
== noknit
! patience -15
Evidence, if you go on like that. Back to the sums.
* [Truth] "Back to the sums. They are right." {belief +10} -> sums
* [Pay] "How much makes them wrong?" {if money 100} -> flat
* [Silent] Put your hands on the table. -> last
== need
! belief +5
Everybody needs it, dear. That is what it is for. What do you need it for? Careful. I collect the answers.
* [Truth 60] "I owe it to people who are less polite than you." -> respect | terms
* [Lie 30] "An operation. My aunt. Her knee." -> knee | nomistake
* [Joke 40] "A scarf of nine metres." -> wool | noneed
== knee
Which knee?
* [Lie 50] "The left." -> kneeok | kneebad
* [Lie 50] "The right." -> kneeok | kneebad
* [Truth] "There is no knee." {belief +20} -> respect
== kneeok
! belief +15
Hm. You did not blink. Either there is a knee or you are wasted at the tables. Take your coat, before I ask about the hip.
* [Polite] Take the coat. -> letgo
== kneebad
! patience -20
The aunt before you had it in the same knee. That knee has cost this house eleven thousand dollars.
* [Truth] "I am sorry about the knee." {belief +10} -> last
* [Pay] "Then let me pay for the knee." {if money 100} -> flat
== noneed
! patience -15
No tears on the ledger, please, it runs. I had a man here who cried so well that I wrote down the time. He does theatre now. Small roles.
* [Pay] Money, then. {if money 100} -> flat
* [Truth 55] "Fine. I play better than your dealers." -> respect | last
* [Name 40] "Look at the cashier, not at me." -> cashier | last
* [Silent] Wipe your nose. -> last
== cashier
! belief +10; fact named_someone
The cashier. I have a small cross beside that name already. In pencil. You have just made it ink, dear. How does that feel?
* [Name] "Accurate." {heat -10} -> letgo
* [Truth 60] "Rub it out. I do not know anything about the cashier." {belief +20} -> respect | last
== flat
Let me see. What you should have, by the odds, is less than nothing. I am not a monster. We will say that you did well, and that the house did a little better. {most}, please. I give receipts.
* [Pay] Pay {most}. {pay 60%} -> receipt
* [Truth 55] "Thirty per cent. Because the sums were right." -> thirty | last
* [Rude 20] "Do you sleep well?" {patience -20} -> sleep | last
== thirty
! pay 30%
Thirty, because the sums were right. I will put it under "weather".
* [Polite] "Thank you. Nice scarf." -> !paid
== receipt
One receipt. "Received with thanks, for nothing in particular." Keep it. If somebody from the family stops you, show it. It works once.
* [Polite] Keep the receipt. {fact receipt} -> !paid
== sleep
! belief +10; patience +20
Like a stone, dear. ...No. No, I do not. How funny that nobody ever asks. Go home. Sleep for both of us.
* [Polite] "Good night, Mrs. Lavender." -> !free
== respect
! belief +15
That was a true sentence. I know the sound. We do not get many, they are not used to the light down here.
* [Truth 70] "Then let the true person go." -> letgo | terms
* [Offer 60] "I could bring you more of them. For a small fee." -> job | terms
* [Pay 80] "A small share, for the peace?" {if money 100; pay 20%} -> !chance | terms
== job
I have a cousin at the fish market who can add. I do not need another adder. I need somebody who can carry, or lose, or look. Can you lose, dear? Properly, on purpose, with a straight face?
* [Offer] "It will be a new experience." -> !favour
* [Polite] "No. Write me down, then." -> !marked
== nojob
! patience -10
A volunteer. The last one also had a nice voice. No.
* [Truth 55] "Then I am only a guest who had a good night." -> respect | last
* [Pay] "Then let us look at the sums again." {if money 100} -> flat
* [Silent] Say nothing. -> last
== terms
I close the page like this. Your face stays in it, pressed, like a flower. Come back in it, and I open the page again, and then we both have work.
* [Polite] "Goodbye, page." -> !marked
* [Offer 60] "I would rather be useful than pressed." -> job | !marked
== letgo
You were never a number tonight. You were a gap between two numbers. Mind the step.
* [Polite] Be a gap. -> !free
== last
One more row, and then I put this down, and when I put it down I need an answer that I can write in ink. Who are you, dear, in one line?
* [Truth 65] "A guest who can count and who will stop." {belief +10} -> terms | off
* [Offer 60] "Somebody who owes you." -> job | off
* [Lie 25] "An inspector." -> letgo | off
* [Pay] "Somebody with empty pockets." Empty them. {if money 200; pay 100%} -> terms
* [Beg 25] "Somebody who is sorry." -> terms | off
== enough
No. The row is finished. I am an old woman, I have an early bus, and you have used up a whole ball of wool.
* [Pay] Everything you have. {if money 200; pay 100%} -> terms
* [Truth 35] "The seven in your third line is a one." -> mistake | off
* [Silent] Give back the wool. -> off
== off
I shall enter it as "depreciation". Otis, dear, the car. And take the long scarf, it is cold where you are going.
* [Silent] Go with the scarf. -> !drive
* [Joke] "Nine metres should reach." -> !drive

# otis | Otis | likes Joke 10, Polite 10, Truth 10, Rude -10, Pay -15, Beg 5, Offer 10
== open
Hey. They told me to talk to you. I am not really the talking one. I am the one behind the talking one. You want some bread? I baked it. Be honest about the bread.
~ Sit down, okay? I have to look like this until you say something. It is my face, it does it alone. That is bread, there, on the table. It is new. It has walnuts.
* [Truth 65] Eat. "The crust is good. The middle needs ten more minutes." -> breadtrue | breadhurt
* [Lie 50] Eat. "This is the best bread of my life." -> breadlie | breadcaught
* [Rude] "I am not eating anything in this room." {patience -10} -> nobread
* [Pay] "How about I pay, and you eat the bread?" {if money 100} -> nopay
* [Silent] Look at the bread. Look at Otis. Look at the bread. -> looks
== breadtrue
! belief +20; patience +15
TEN MINUTES. That is what I said! I said it to Pym and he said it was fine. "Fine." Do you know what that does to a person? ...Okay. So. They say you are winning too much.
* [Joke 65] "I needed ten more minutes, too." -> laugh | serious
* [Truth 70] "I was. I should have left before the cheese course." -> okay | serious
* [Offer 65] "Come with me. Open a bakery. I know a street." -> bakery | serious
== breadhurt
! patience -10
Okay. No, that is okay. I asked. Okay. ...It is the oven. It is not my oven. So, the money.
* [Polite 65] "It is a bad oven and a good baker." {belief +10} -> okay | serious
* [Truth 55] "I play well. It is not against the rules on the wall." -> okay | serious
* [Run 25] He is looking at the bread. Go. -> ranout | caughtagain
== breadlie
! belief +10
Yeah? The best? ...You have a crumb. Here. People are not nice to you in this chair, usually, I mean, they are not nice from this chair. So, the money. They want it back.
* [Joke 55] "Could they take it in bread?" -> laugh | serious
* [Pay 90] "Give them a third. Say that I cried." {if money 100; pay 33%} -> third | serious
* [Truth 65] "I won it. I will not come back in this face." -> okay | serious
== breadcaught
! belief -15; patience -10
You did not chew. You said it and you did not chew. That is how I know that people lie, they do not chew.
* [Truth] "It is raw in the middle, Otis." {belief +20} -> breadtrue
* [Beg 50] "I was frightened. You are very... you." -> large | serious
* [Joke 45] Chew. For a long time. -> laugh | serious
== nobread
More for me. That was a joke. It is not, I made nine loaves. Listen, there is a list of questions. Question one: "Who do you work for?"
* [Truth 65] "Me. And I am a terrible boss." -> laugh | serious
* [Lie 35] "The food inspector." -> inspector | serious
* [Name 45] "Ask the one with the gold watch at table four." -> namer | serious
* [Silent] Take some bread after all. -> breadagain
== breadagain
! belief +10
See? See. It is just bread. Everybody thinks everything is something in here. ...You go first. Tell me what I tell them.
* [Joke 60] "Tell them that I choked." -> laugh | serious
* [Polite 65] "Tell them it was luck, and that it is over." -> okay | serious
* [Offer 60] "Tell them I can run an errand." -> errand | serious
== nopay
! patience -10
Everybody does that. Everybody takes out money and looks at my hands. They are just hands. I make dough with them.
* [Polite 60] "Sorry. Tell me about the dough." -> laugh | serious
* [Pay 45] "Buy yourself a real oven." Put half on the table. {pay 50%} -> oven | serious
* [Silent] Put the money away. -> looks
== oven
! belief +30
...Nobody has ever. I mean. That is a deck oven. With steam. ...You went out while I was looking for the light switch. That is what happened, okay? I look for it for a long time.
* [Polite] Leave Otis with the light switch. -> !free
== inspector
! belief +25
FOOD? Oh no. Oh no no no. The walnuts are in a separate box, I swear it. Do you want to see the box?
* [Lie 60] "I have seen enough. Two stars. Keep going." -> !free | serious
* [Truth 75] "No, Otis. I am not an inspector." -> laugh | serious
== looks
It is a sourdough. She is called Barbara. The starter, not the loaf. The loaf does not have a name, that would be strange.
* [Joke 60] "How old is Barbara?" -> laugh | serious
* [Truth] Eat a slice. {belief +10} -> breadtrue
* [Name 40] "Pym said it tasted like a sponge." {fact named_someone} -> pymsaid | serious
== pymsaid
! patience -5; belief +10
Pym. Said. ...Sponge? Stay here. No. Do not stay here. I need to go and see Pym now, and I cannot watch you and see Pym.
* [Silent] Do not stay there. -> !fled
== laugh
! belief +15; patience +10
Ha! Okay. Okay, do not tell them that I laughed. There is a rule about it. ...I like you. That makes it worse, I would like you to know that. It is easier with the rude ones.
* [Polite 75] "Then do not make it worse. Open the door." -> okay | serious
* [Offer 65] "Is there something I can do for you?" -> errand | serious
* [Joke 55] "Would Barbara let me go?" -> barbara | serious
== barbara
Barbara would let you go. Barbara lets everything go, that is how she got so big. ...All right. All right! But you change your hat, and you owe me an opinion about the rye.
* [Joke] "It is a deal. Regards to Barbara." -> !free
== large
! belief +10
I know. People cross the street. I once held a door for a man and he gave me his watch. ...You want to know a thing? I do not like the drives. The others think that I like the drives.
* [Polite 70] "Then let us not have one tonight." -> okay | serious
* [Truth 65] "What do you like, Otis?" -> bakery | serious
== bakery
! belief +20
A small one. With a bell on the door. And nobody says "sit down" to anybody, they just come in. ...I have to think about that. You should not be here while I think.
* [Offer] "Keep the walnuts. I mean it about the street." {fact otis_bakery} -> !free
* [Polite] Leave quietly. -> !free
== okay
Okay. I will say that you were nobody. I am going to put you in the book, because there is a book, but I draw badly. Everybody I draw looks like a potato.
* [Joke] "Make it a handsome potato." -> !chance
* [Polite 60] "Could you lose the page?" -> !free | !marked
== errand
! belief +5
There is a thing. It has to be somewhere at a time. I was going to do it, but I have dough. You cannot leave dough.
* [Offer] "Nobody should have to leave dough." -> !favour
* [Polite] "I would rather go in the book." -> !marked
== namer
! belief +5; fact named_someone
Him? He tips. He tipped me once. Twenty dollars and he said "buy yourself a personality". ...Yes. I will go and talk to him.
* [Silent] Let him go and talk. {heat -10} -> !free
* [Truth 65] "No. He is only rude. That is not a crime." {belief +15} -> okay | serious
== third
A third. And you cried. I will say that you cried a lot, do you mind? It helps.
* [Beg] "I cried like a tap." -> !paid
* [Joke] "I was brave about it." -> !paid
== serious
! patience -20
I have to do the face again now. I am sorry. This is the face. ...They are listening at the door, so say something that I can use.
~ No. Okay. I have to hit the table now. Not hard, there is bread on it.
* [Pay 85] "Here is half. Tell them I begged." {if money 100; pay 50%} -> third | last
* [Beg 55] Beg. Loudly. Wink with the eye that the door cannot see. -> okay | last
* [Offer 55] "I will do a job for them! A job!" -> errand | last
* [Run 25] The window is small. So are you, tonight. -> ranout | caughtagain
* [Silent] Say nothing that he can use. -> last
== last
That was the last thing on the list. After the list there is only the car. Come on. Give me something. Anything. I really do not want to drive tonight.
* [Truth 65] "Otis. You decide what you are. Not the list." {belief +10} -> okay | drivenode
* [Offer 65] "Give me the errand." -> errand | drivenode
* [Pay] Everything in your pockets. {if money 200; pay 100%} -> third
* [Joke 45] "The bread was the scariest thing in this room." -> laugh | drivenode
* [Rude 10] "Then drive, you oaf." -> okay | drivenode
== enough
They knocked. That means that it took too long. I am sorry. I am really bad at the talking part.
* [Beg 35] "Say that I got away." -> !fled | drivenode
* [Pay] Give him everything for the door. {if money 200; pay 100%} -> third
* [Silent] Take the bread. -> drivenode
== drivenode
Bring a jacket. It gets cold out there, people never think of that. You can choose the music. Not the radio. I have a tape.
* [Silent] Bring a jacket. -> !drive
* [Joke] "What is on the tape?" -> !drive
== ranout
You are through the window. Behind you a deep voice says "Okay" and then, "Wait", and then, to nobody, "I should have started with the wait."
* [Run] Run. -> !fled
== caughtagain
! patience -15
The door goes inwards. Everybody pushes. ...Do you need a minute? Take a minute.
* [Joke 60] "I wanted to see if it was baked through." -> laugh | last
* [Truth 55] "I had to try." -> okay | last
* [Silent] Take a minute. -> last

# desmond | Desmond, the nephew | likes Rude 10, Joke 5, Beg 10, Lie 15, Polite 5, Truth -5, Offer 5, Pay 5
== open
Sit! ...I said sit. No, you, you can sit there, or there. I am Desmond. The Boss is my uncle, which you will not mention. I have cards. Card one. "We have ways." ...That is the whole card.
~ So! We meet at last. This is my first one. My first one TODAY. The light is supposed to swing, but Pym says it gives him headaches. Imagine the light swinging.
* [Polite 65] "Take your time. Read the next card." -> cardtwo | shout
* [Rude 50] "Does your uncle know that you are in here?" -> uncle | shout
* [Beg 60] "Oh no. Not Desmond." -> feared | shout
* [Lie 60] "I am the examiner. How do you think it is going?" -> examiner | shout
* [Pay] "How much, Desmond?" {if money 100} -> howmuch
== cardtwo
! belief +10; patience +10
Card two. "You have been a very..." It is smudged. A very something person. Lucky? Lumpy? It was in my shirt pocket. It was hot.
* [Joke 60] "I have been a very lumpy person, and I am sorry." -> confess | shout
* [Polite 65] "Lucky. And it is allowed." -> lucky | shout
* [Offer 60] "I have a clear hand. Shall I write you new ones?" -> writer | shout
== uncle
! belief +5
Yes! ...He knows that I am in the building. He thinks I am counting the napkins. I HAVE counted the napkins. Listen, this has to go well.
* [Offer 70] "Then let us make it go well, the two of us." -> deal | shout
* [Lie 60] "He asked me to see how you do." -> examiner | shout
* [Rude 45] "Four hundred and six napkins. Now open the door." -> letgo | shout
== feared
! belief +15
You have heard of me? What have you heard? Was it the thing with the boat? Because that boat was already on fire.
* [Lie 70] "They say you never blink." -> blink | shout
* [Lie 60] "They say you once let a man go, and he was never the same." -> letgo | shout
* [Truth 50] "I have heard nothing at all. It was the tie." -> shout | shout
== blink
! belief +10
...
...
...I did not blink. You saw that. My eyes are on fire. What were we doing?
* [Lie 75] "You were letting me go." -> letgo | shout
* [Polite 60] "You were about to offer me a job." -> job | shout
* [Pay] "I was paying a small fine." {if money 100} -> howmuch
== examiner
! belief +15
The... nobody told me. Of course nobody told me, that is the test. Did you see how I did the "sit"? I practised the "sit".
* [Lie 65] "The sit was strong. Now show me how you release somebody." -> release | shout
* [Rude 50] "I have failed people for less than that tie." -> release | shout
* [Truth 50] "I am not an examiner, Desmond. You are just nervous." -> confess | shout
== release
Release. Okay. Release. "You are free to go. FOR NOW." And then I turn my chair round and look at the wall. Is the chair good?
* [Lie] "The chair is very good. Stay like that for ten minutes." -> !free
* [Joke 70] "Do the wall again. With more wall." -> !free | shout
== confess
! belief +10
Can I say something? I do not know what I am doing. My mother said "ask your uncle for a job", and I thought, the kitchen. I like kitchens.
* [Truth 70] "Tell him that. He may surprise you." {fact desmond_kitchen} -> letgo | shout
* [Offer 65] "I will say that you were terrifying. You let me go." -> deal | shout
* [Rude 40] "Then get up and let me sit there." -> swap | shout
== swap
You... in my chair? It is quite comfortable. The other one is awful, is it not? It is awful on purpose. ...What do I do now?
* [Joke 65] "You have been a very lumpy person, Desmond." -> letgo | shout
* [Lie 70] "Go and fetch Mr. Pym. Slowly." -> !fled | shout
== lucky
It is allowed. That is what I thought, too! I said, uncle, if they are allowed to win, why do we... and he looked at me for a while. The soup went cold.
* [Offer 60] "Then let me go, and we both say that you frightened me." -> deal | shout
* [Pay 85] "Take a third, so that there is something on the tray." {if money 100; pay 33%} -> tray | shout
== writer
! belief +10
You would? "I am a patient man." No, "I WAS a patient man." Ooh. What comes then?
* [Joke 70] "'And then I became Desmond.'" -> deal | shout
* [Offer] "Come to think of it, do you have work for somebody with a clear hand?" -> job
== howmuch
How much? There is a card for... no. Let us say. A thousand. Or what you have. Or half. What is normal? What do people normally do?
* [Lie 65] "It is always a tenth. Everybody knows that." {if money 100; pay 10%} -> tray | shout
* [Pay] "Half is normal." Hand over {half}. {pay 50%} -> tray
* [Rude 45] "Normally they say sorry for the inconvenience." -> letgo | shout
== tray
Great. Good. Great. Do you need a... we do not do receipts. Mrs. Lavender does receipts. Please do not tell Mrs. Lavender that there is a thing without a receipt.
* [Polite] "I was never here, and it was never without a receipt." -> !paid
== deal
! belief +10
So I come out, and I do this with my hands, like dusting them, and I say "that one will not be back". And you are not back. In that hat. Okay?
* [Offer] "That one will not be back." -> !chance
* [Joke 70] "Scream when I go. No, I scream. You just look tired." -> !free | shout
== job
A job! I can do that! I have a list from my uncle of things that I should do, and I would really, really like it to be you.
* [Offer] "Give me the list, Desmond." -> !favour
* [Polite] "I am a little afraid of the list." -> !marked
== shout
! patience -20
STOP it! No. This is... you are doing a thing with your voice. Pym said that there would be somebody who does a thing. Card five! "NOBODY LEAVES." It is underlined.
~ Right! Now I am angry! This is what I look like! ...Is something funny?
* [Beg 65] "No! Please, Desmond, not the angry one!" -> feared | last
* [Offer 55] "You need a good result. Let me be the good result." -> deal | last
* [Pay] "Fine. Money. You win." {if money 100} -> howmuch
* [Run 40] He is looking for card six. Go. -> ranout | caughtagain
* [Silent] Wait for card six. -> last
== last
I am going to get Otis. I mean it. When I get Otis there is a car and I am not allowed to come along because I get sick on the back roads. So this is really the last question. Give me ONE reason.
* [Beg 60] "Because you are the only nice one here." -> letgo | otis
* [Lie 55] "Because I know what happened to the boat." -> letgo | otis
* [Offer 65] "Because I can do your list." -> job | otis
* [Pay] "Because you can tell him this." Empty your pockets. {if money 200; pay 100%} -> tray
* [Rude 25] "Because you do not have the cards for it." -> letgo | otis
== enough
OTIS! ...He is coming. I am sorry. It got away from me. Everybody was talking and it got away from me.
* [Beg 40] "Tell him it is all right, quickly." -> letgo | otis
* [Pay] "Here, all of it, quickly." {if money 200; pay 100%} -> tray
* [Silent] Straighten his tie for him. -> otis
== otis
Otis says get your jacket. He has a tape in the car. I am so sorry. For what it is worth, you were my first one. Today.
* [Silent] Get the jacket. -> !drive
* [Joke] "You were very frightening." -> !drive
== letgo
! belief +5
You can go. You can go! That is what I decided. I decided it. Go before I decide something else. I am very unpredictable.
* [Polite] "Thank you, Desmond." -> !free
== ranout
Card six was "Lock the door first." You hear him read it out loud, to himself, slowly, as you turn the corner.
* [Run] Run. -> !fled
== caughtagain
! patience -10
Ha! It is a cupboard! Everybody thinks that is the door! I thought it was the door!
* [Joke 65] "Two of us, then." -> confess | last
* [Polite 60] "It is a very good cupboard. Shall we start again?" -> cardtwo | last
* [Silent] Come out of the cupboard. -> last

# sunday | Mr. Sunday | likes Truth 15, Polite 5, Joke 5, Beg -25, Lie -25, Rude 0, Pay -10, Offer 10, Silent 10
== open
They call me Mr. Sunday because nobody has ever wanted to meet me at the end of the week. Sit. You have been in this room before with other people. They are fond of you. That is a problem for them.
~ I do not come down here often. The stairs, my knee. You should be flattered. People are, for the first minute.
* [Truth 60] "I should be, and I am not. What do you want?" -> want | thin
* [Silent] Wait. He is the kind who likes to hear himself think. {belief +10} -> quiet
* [Joke 45] "I had hoped for Monday." -> monday | thin
* [Pay] "I came to pay." {if money 100} -> nomoney
* [Beg 40] "Mr. Sunday, please." -> thin | thin
== quiet
! belief +10; patience +10
...Good. Most of them fill it up with words, like a boat. I built this place on a broken leg, did they tell you? It was my leg. A man said "break a leg", and somebody took it as an order. The insurance bought the first table. That is the lucky break.
* [Truth 65] "And now somebody else is lucky, and it hurts again." -> hurts | thin
* [Polite 60] "It is a good house. I would not come if it were not." -> want | thin
* [Joke 50] "Which leg?" -> leg | thin
== leg
The left. I tell people the right, and see who watches me limp. You looked at the left before you asked. You see too much. What does one do with a person who sees too much?
* [Offer 70] "One pays for the eyes." -> eyes | thin
* [Truth 60] "One plays cards with them, and stops being bored." {fact sunday_invites} -> game | thin
* [Polite 50] "One lets him look somewhere else." -> elsewhere | thin
== monday
! belief +5
Monday is my sister. You do not want to meet Monday. ...I laughed there, inside. It is dark in there, but there is a chair.
* [Truth 65] "I know why I am here. Tell me what it costs." -> want | thin
* [Offer 65] "Let me work it off." -> eyes | thin
* [Silent] Let him have the last word. {belief +10} -> quiet
== want
What I want. I wanted a quiet house where people lose a little and go home happy. You take the little, and they notice that it can be taken. It is not the money. It is the example.
* [Truth 65] "Then let me be a better example. I leave, and people see me leave." -> elsewhere | thin
* [Offer 65] "Then let the example work for you." -> eyes | thin
* [Joke 45] "You could give me a plaque." -> plaque | thin
* [Rude 35] "You take it from them every night. I only took it from you." -> hurts | thin
== hurts
! belief +15
Nobody has said a thing like that to me since my wife, and she was holding the car keys. ...Go on. You have about one more of those.
* [Truth 65] "You miss being on my side of the table." {fact sunday_invites} -> game | thin
* [Polite 55] "I have said it. The rest is up to you." -> elsewhere | thin
* [Offer 60] "I can be useful, and I will still say things like that." -> eyes | thin
== nomoney
! patience -10
Put it away. If I wanted it, it would be mine while you were asleep. Money is what the others take. I take time.
* [Truth 60] "Then take less of it and tell me what you want." -> want | thin
* [Offer 60] "You can have some of mine. A favour's worth." -> eyes | thin
* [Silent] Put it away. {belief +5} -> quiet
== plaque
"Here sat somebody who did not know when." ...I have a mason. He does good work. He does mostly one kind of work.
* [Truth 55] "I know when. It is now. I would like to go." -> elsewhere | thin
* [Joke 40] "With two L's in 'fell', please." -> monday | thin
* [Silent] Stop smiling. -> quiet
== game
There is a table upstairs with my name on it. Nobody has got up from it with more than they brought. Bring something worth taking, and we will see which of us is the house. Until then you breathe because I am curious.
* [Truth] "I will bring everything." -> !chance
* [Polite] "I will think of you when I shuffle." -> !chance
== eyes
! belief +5
One thing, then, and you do it well, and you do not tell me how. I do not want to hear how. I sleep badly enough. If you do it badly, you will not have to tell me either.
* [Offer] "One thing." -> !favour
* [Truth 45] "No. I would be bad at it. I am honest about that." {belief +15} -> elsewhere | thin
== elsewhere
! belief +5
You walk out. You leave what is on you. I do not count it, I only like the sound it makes. And that face never sees my ceiling again. That is not a threat. It is a floor plan.
* [Pay] Leave the money. {pay 100%} -> !marked
* [Truth 45] "The money I won. The face you can keep." -> keeps | thin
== keeps
...You argue. In the good chair, in the bad room, at this hour. Take it and go. If anybody asks, I was not in, and you were not brave.
* [Silent] Go. Do not be brave twice. -> !marked
== thin
! patience -30
I am looking at the wall behind you now. That is where my eyes go when somebody has stopped being there.
~ That was an answer for Pym. I pay Pym to like those.
* [Truth 55] "Then look here. I won. I would do it again. I am not sorry, only stupid." {belief +15} -> hurts | last
* [Offer 55] "Use me before you lose me." -> eyes | last
* [Silent] Do not move. {belief +5} -> last
== last
My knee tells me that it is late. You have one sentence. I have heard about forty of them in this room, so take a new one.
* [Truth 55] "Play me for it." {fact sunday_invites} -> game | off
* [Offer 55] "Somebody in this house steals from you, and I know how to look." -> eyes | off
* [Joke 35] "Mine is longer than a sentence, it has a second act." -> monday | off
* [Truth 45] "I would rather lose to you than win against anybody else." -> elsewhere | off
* [Silent 40] No sentence at all. -> elsewhere | off
== enough
Pym will show you out. It is a different out. He is upset about it, look at him. Be kind to Pym.
* [Truth 35] "You will be bored tomorrow, Mr. Sunday." {fact sunday_invites} -> game | off
* [Silent] Be kind to Pym. -> off
== off
Otis. The good car. ...I do not enjoy this, you know. I do not enjoy anything much. That is rather the point of me.
* [Silent] Walk to the good car. -> !drive
* [Polite] "Good night, Mr. Sunday." -> !drive

# drive | Otis, driving | likes Joke 10, Truth 10, Polite 10, Beg 5, Offer 10, Pay -15, Rude -10
== open
Forty minutes, if the bridge is open. The tape is whales. People expect something else. ...You can say something. Or not. Most people talk about the money first, and later about a dog.
~ Seat belt. I know. But seat belt. ...That is the last street lamp. After this one it is only the headlights. And the whales.
* [Truth 35] "I had a dog." -> dog | dogno
* [Offer 35] "You could turn round. Nobody counts the kilometres." -> turn | turnno
* [Joke 35] "Are the whales on our side?" -> whales | whalesno
* [Pay 20] "What do you earn? I will double it." {if money 500} -> turn | payno
* [Silent] Listen to the whales. -> sand
== dog
What was he called? ...No, do not tell me. I knew it. I KNEW there would be a dog. ...What was he called?
* [Truth 45] "Biscuit." -> stop | sand
* [Joke 40] "Otis." -> stop | sand
== dogno
Do not. Please. The last one had a dog, and I had to stop the car for me.
* [Silent] Do not. -> sand
== turn
They do count them. Mrs. Lavender reads the meter. ...But she does not read the ditch. If somebody rolled out at the bend, slowly, I would have to look for them for a very long time. In the wrong direction.
* [Run 75] Roll out at the bend. -> bend | sand
* [Polite] "I will not forget this." -> bend
== turnno
Mrs. Lavender counts the kilometres. She counts the whales, too, I think.
* [Silent] Look out of the window. -> sand
== whales
Whales are on nobody's side. That is what I like. ...You are the first one who asked. The others ask me to turn it off.
* [Truth 45] "Turn it up. And turn round." -> stop | sand
* [Silent] Listen. {belief +10} -> sand
== whalesno
I do not know. I never thought about sides, with whales. Now I will have to think about it on the way back. Alone. Thanks.
* [Silent] Sorry about the whales. -> sand
== payno
Everybody doubles it. If all of them had really doubled it, I would have a bakery in Paris.
* [Silent] Think about Paris. -> sand
== stop
! belief +20
Okay. OKAY. I am stopping the car, and I am going to look at the engine, and it will take me as long as this song. It is a long song. It is a whale. When I come back I will be so surprised.
* [Run] Be a surprise. -> bend
== bend
! fact otis_let_go
The car door closes softly behind you. Sand, stars, a very long walk home. Far away somebody says, not very loud: "Oh no. Nobody here."
* [Run] Start walking. -> !fled
== sand
Here. It is a good place, you can see the town. All the lights. From here it looks like somebody dropped something. ...The shovel is only leaning there. It is always leaning there. Do you want to say anything? I remember them. I do not write them down, but I remember them.
* [Joke] "Tell Pym that the coffee was too weak." {words 1} -> dark
* [Truth] "I would have won it back." {words 2} -> dark
* [Polite] "It was a lovely evening. All of it, nearly." {words 3} -> dark
* [Rude] "Tell him that I will be back in a better hat." {words 4} -> dark
* [Truth] "One more hand. That was the mistake. One more hand." {words 5} -> dark
* [Truth 12] "Your bread needs ten more minutes, Otis. It was going to be great." {words 6} -> stop | dark
* [Silent] Look at the lights. {words 7} -> dark
== dark
The headlights go out, one after the other. The whales go on for a while.
* [Silent] ... -> !buried

# dinner | Mr. Pym, at the corner table | likes Polite 15, Joke 10, Rude -20, Truth 5, Lie 0
== open
I am so pleased that you came. Try the soup. I invite our most interesting guests, and you have become interesting very quickly. How do you do it? I ask as a friend with a notebook.
~ This table is the quietest in the house. You can say anything here. It is wonderful what people say here. The soup is leek.
* [Polite 65] "I set myself a limit, and tonight it has not found me yet." -> warm | cool
* [Joke 60] "I ask the soup." -> warm | cool
* [Lie 50] "My first time in a casino. Is that a card?" -> warm | hole
* [Truth 55] "I pay attention, Mr. Pym. You should try the salad." -> respect | cool
* [Rude 30] "Are you going to eat that notebook?" -> warm | cold
== warm
! heat -12; belief +15
How delightful. You know, there are people who come here to work. You can tell them by the fork, they hold it as if it were on the clock. You hold yours like a guest.
* [Polite 70] "It is a good fork." -> dessert | cool
* [Joke 60] "May I keep it?" -> dessert | cool
* [Offer 50] "If I hear of somebody working, shall I tell you?" -> friend | cool
== respect
! heat -8; belief +10
Honest, and right about the salad. I will be honest too: I would like you to play a little smaller, or a little worse. It would mean so much to a small group of nervous people.
* [Polite] "I will play worse. I have a talent for it." {heat -10} -> dessert
* [Rude 35] "And if I play as I like?" -> cool | cold
== cool
! belief -5
I see. I have written "I see". There. Shall we have the pudding, or shall we have the truth? The pudding is lighter.
* [Polite 65] "The pudding, please." -> dessert | cold
* [Truth 55] "The truth is that I was about to go home." {heat -8} -> homely | cold
* [Pay] "Let me take the bill. For everybody." {if money 200; pay 200} -> dessert
== hole
You asked for "a stiff six" at half past nine, dear guest. That is not a drink. I looked it up again to be sure.
* [Joke 60] "It should be. Rum, and disappointment." -> warm | cold
* [Truth 60] "All right. My second time." -> respect | cold
* [Polite] "Goodness. Look at the time." -> cold
== friend
! heat -10; fact friend_of_pym
Would you? Just a word, now and then, over soup. We never use the word that begins with "in" and ends with "former". We say "regular".
* [Polite] "I would love to be a regular." -> !over
* [Joke] "Is there a badge?" -> !over
== homely
What a beautiful sentence. I wish more people would say it, with their coats on. Good night. I mean that in the good sense.
* [Polite] Go home, or at least to the door. -> !over
== dessert
! heat -8
The pudding is on the house. So is the photo, if you do not mind? We put them on the wall. It is a wall that people look at.
* [Polite] Smile. {photo} -> !over
* [Joke 60] "Only from my good side. It is at home." -> !over | cold
* [Polite 60] "I blink on photos. Always. It is medical." -> !over | cold
== cold
! heat +8
Ah. ...The waiter will take your plate now. No, he will take it now. It was lovely. I hope that you have a quick way home.
* [Silent] Leave the spoon. -> !over
""";
}
