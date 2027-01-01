namespace Lbc
{
    /// <summary>What is said about chairs, warnings and people who are shown out. The talks with answers are encounters, see Lines1.cs for the way they are written.</summary>
    internal static class Lines4
    {
        /// <summary>The first thing somebody says who was pushed off a machine.</summary>
        internal static readonly string[] Angry = {
            "Hey! I was sitting there!", "Excuse me? That chair had a person on it. Me.", "What do you think you are doing?", "Did you just push me off my own machine?", "I had a coin in there!", "Unbelievable. In broad lamplight.", "Hands off! I am a customer!", "That was my seat and you know it.",
            "Were you raised in a car park?", "Two hours I fed that thing. Two hours!", "There are forty empty chairs. Forty!", "Ow! My elbow! My lucky elbow!", "Do I look like a cushion to you?", "You could have asked. People ask.", "Oh, very nice. Very classy.", "I was one spin away. One!", "Get your own warm chair!", "Nobody has ever pushed me off anything. Until you.", "My drink, my chair, my evening. Thank you very much." };
        internal static readonly string[] Threat = { "That is it. I am telling security.", "We will see what the guard thinks of that!", "Stay right there. I am fetching somebody large.", "Security! Where is security?", "I am going to report you. In detail." };
        internal static readonly string[] Report = { "That one over there threw me off my chair!", "I want to report a theft. Of a seat.", "There, that person. Pushed me. Just like that!", "I was playing, and then I was standing. Ask that one why.", "You see that face? That face took my machine.", "I have been shoved. In a respectable house!" };
        internal static readonly string[] Heard = { "I see. Leave it with me.", "That one? All right.", "Thank you. I will have a word.", "Again? Fine. I am on my way." };
        internal static readonly string[] Call = { "You there. One moment.", "Excuse me. Yes, you.", "A word, please.", "Stay where you are, please.", "Hold on a second, friend." };
        internal static readonly string[] Stop = { "No running! Stop there.", "Hey! Walk!", "Slow down and wait for me.", "You with the fast shoes. Stop." };

        internal static readonly string[] Way = { "Step aside, please.", "Mind the way, please.", "Let us through.", "You are standing in our work." };
        internal static readonly string[] Meddled = { "I asked nicely. That is a warning.", "Do not get between us and the door. Consider yourself warned.", "You want to join in? No? Then that is a warning." };
        internal static readonly string[] Gossip = { "Did you see that?", "I knew it. Nobody wins that often.", "And I sat right next to that one!", "Do not look. All right, look.", "They never take the front door by themselves, do they?", "I am holding my chips a little tighter now.", "That sleeve was far too heavy.", "Best show in the house, and it is free." };
        internal static readonly string[] Bats = { "Are those baseball bats?", "I do not think they came to play.", "Step back. Step back!", "Somebody should not have said no." };

        // the scenes: G the guard, C the one who is caught
        internal static readonly string[] AskG = { "Evening. What is in the pocket?", "You look at our cameras a lot. Why?", "Could you turn out your sleeves for me?" }, AskC = { "A sandwich. Would you like half?", "I admire the ceiling. Is that a crime?", "It is only my hand. I always bring it." }, AskEnd = { "All right. Enjoy your evening.", "Fine. Look at the ceiling somewhere else.", "Very well. Keep the hand where I can see it." }, AskOff = { "Well! I have never been so asked.", "I shall write to somebody about this.", "Honest people should not have to sweat this much." };
        internal static readonly string[] ComeG = { "Cards down. You are coming with us.", "That was the fifth ace. Up you get.", "The game is over. Walk with us, please.", "We counted your chips. We got a smaller number." }, ComeC = { "I can explain the magnet.", "Fine. No scene. I know the way.", "It was a good evening while it lasted.", "May I finish my drink? No? No." };
        internal static readonly string[] SleeveG = { "What just fell out of your sleeve?", "Two queens of hearts. In one hand. Explain.", "Your cousin at the next table has told us everything." }, SleeveC = { "I have never seen that sleeve before!", "My lawyer will hear of this! And my mother!", "I am innocent! Mostly! Let go of my arm!" }, SleeveOn = { "This is a mistake! Tell them, everybody!", "I have a card for ten free spins!", "Not the arm! That is my dealing arm!" };
        internal static readonly string[] NoG = { "You are leaving now.", "Put the chips back and come along.", "Last time I ask with my hands empty." }, NoC = { "No. Make me.", "I like it here. Go away.", "You and what army?" }, BatG = { "You asked for this one.", "This is the army.", "We brought something to help you decide." }, BatC = { "Come on, then!", "You would not dare. Not in here.", "Two against one? Cheap!" }, HitG = { "Down you go.", "That is a no, then.", "Thank you for your cooperation." }, UpG = { "Up. The door is that way.", "Take an arm each.", "On your feet. Mind the carpet." }, UpC = { "All right, all right! I am going!", "I am fine. The floor is quite soft.", "I want my hat." };
        internal static readonly string[] RunG = { "Stop that one!", "Runner! Close the door!", "Hey! Come back with that!" }, RunC = { "You never saw me!", "Excuse me! Coming through!", "Wrong person! Wrong person!" }, GotG = { "Got you. Fast, but not very clever.", "End of the race. Second place.", "The door is locked from the inside, genius." }, GotC = { "I was only stretching my legs.", "Worth a try.", "I have a weak heart! And weak shoes!" };
        internal static readonly string[] CutG = { "Going somewhere?", "Not this way. Not any way.", "Say hello to my little plank." }, CutC = { "Hands up! Look! Hands!", "I give up. I give up twice.", "Easy! I bruise like a peach!" };

        internal const string Talks = @"
=== guard.talk | Security | scene | never | A=near | seat again
start:
  *turn A
  *arms A hip
  ? sec:words -> words
  ? sec:report -> report
  ? sec:running -> running
  ? sec:table -> table
  ? sec:bumping -> bumping
  ? sec:meddling -> meddling
  -> walkedoff
report:
  A: Somebody tells me you threw them off their chair. / We have a complaint about you. It is about a chair, and it is loud. / A guest says you took a seat with the guest still on it. / I have just heard a long story about you and a machine. / You removed a customer. That is normally my job.
  -> count
words:
  A: Somebody has told me what you were talking about. / We have a complaint about your conversation. It is a short one, and I did not like it. / There is one thing nobody talks about in here. You have found it. / The walls have ears in this house. So do my colleagues.
  -> count
running:
  A: We walk in this house. Running makes people check their pockets. / What is the hurry? The money is not going anywhere. Ours, I mean. / No running. The carpet is old and so are the guests. / People who run in a casino make me curious. You do not want me curious.
  -> count
table:
  A: That is a table. It is for cards. It is not for shoes. / Do you know what that felt costs? I do. I had to learn it by heart. / Down is the correct place for feet.
  -> count
bumping:
  A: That is the third person you have walked into. They are not doors. / You are knocking my guests over like pins. Stop it. / Eyes forward. We have had three spilled drinks and one poem of complaint.
  -> count
meddling:
  A: When we are working, you stand somewhere else. / You got in our way back there. Do not make it a hobby.
  -> count
walkedoff:
  A: When I say wait, it is not a suggestion. / I do not enjoy walking after people. My knees keep a list.
  -> count
count:
  ? sec:n4 -> four
  ? sec:n3 -> three
  ? sec:n2 -> two
  A: This is the friendly version. Is that understood? / Let us call this one advice, written down. Clear?
  -> ask
two:
  A: And it is not our first talk, is it? / Second time. I am starting to know your shoes.
  -> ask
three:
  A: Listen carefully, because this is the last talk. After this there is only the door. / Three times. I do not like three. Nobody upstairs likes three.
  -> ask
four:
  A: No more talks. I said what comes after three. / We are done here. You need some fresh air.
  > Polite | I understand. I will go. / Fair enough. No fuss. -> outgood
  > Joke | Is the air outside free? / Can I keep the chair? -> outbad
  > Rude | You will miss me. / This place smells anyway. -> outbad
  ~ outplain
ask:
  > Polite | I am sorry. It will not happen again. / You are right. My mistake. -> sorry
  > Lie | It was somebody who looks like me. / I was pushed. By the light, I think. -> excuse
  > Rude | Do you practise that face? / Are you finished? I am busy losing. -> cheeky
  > Bribe [pay m] | Perhaps {m} makes you forget my face. -> bribe
  ~ silent
sorry:
  A: Good. That is all I wanted to hear. / Thank you. You would be surprised how rare that is.
  *guard sorry
  *warmth 1
  -> end
excuse:
  % 35 -> believed
  A: I have heard that one. It was better the last time. / Of course. And I am the pianist.
  *guard plain
  -> end
believed:
  A: Hm. The light in here is terrible. Watch yourself all the same.
  *guard sorry
  -> end
cheeky:
  *gesture A 4
  A: Funny. I will write that down, right next to your name. / Go on. I have a very long list and a very short temper.
  *guard cheeky
  *warmth -1
  -> end
bribe:
  ? sec:taken -> taken
  A: Put that away. Now I have to write two things. / I am insulted. Not by the idea. By the sum.
  *gain m he gives it back
  *guard cheeky
  -> end
taken:
  A: What face? / I seem to have lost my pen. Good evening.
  *guard none
  -> end
silent:
  A: Nothing to say? Then I will say it for you. That is a warning.
  *guard plain
  -> end
away:
  A: I was not finished! That goes on the list, too!
  *guard left
  -> end
outgood:
  A: A pity. You are polite about it. Take a few minutes. / This way. We can talk about it again when you have cooled down.
  *guard sorry
  -> end
outbad:
  A: Hilarious. This way. / Tell it to the car park.
  *guard cheeky
  -> end
outplain:
  A: This way, please. The please is a habit.
  *guard plain
  -> end

=== guard.sorry | Security | scene | never | A=near | again
start:
  *turn A
  A: You again! I am on my way to tell on you. / What now? Do you want my shoes as well? / Make it quick. The guard is right over there.
  > Polite [pay s] | I am sorry. Here is {s} for the trouble. / That was rude of me. Take {s}, please. -> paid
  > Polite | I am sorry. Take the chair back. -> maybe
  > Joke | I was keeping it warm for you. -> joke
  > Threaten | Say one word and we both regret it. -> threat
  ~ go
paid:
  A: Hm. Well. I did not like that machine anyway. / Fine. You are a pig with manners.
  *guard calm
  *like A 1
  -> end
maybe:
  ? proud -> go
  A: That is all I wanted. A sorry and a chair. / Good. My knees forgive you.
  *guard calm
  -> end
joke:
  ? funny -> laughs
  -> go
laughs:
  A: Ha! All right. Warm it is. Go on, before I remember that I am angry.
  *guard calm
  -> end
threat:
  ? mild -> scared
  A: Oh, that goes into the report as well!
  *heat A 1
  *like A -1
  -> end
scared:
  A: I saw nothing. I sat nowhere.
  *guard calm
  *like A -2
  -> end
go:
  A: No. Some things need a uniform. / Tell it to the guard.
  -> end
away:
  -> end

=== guard.where | Security | small | never | A=near | again
start:
  *turn A
  A: Did you see somebody run past? Bad shoes, full pockets? / One of our guests is in a hurry. Which way? / Quick. The runner. Where?
  > Polite | That way. Behind the machines. -> thanks
  > Lie | Out of the window, I think. -> wrong
  > Ignore | I only look at my cards. -> shrug
  ~ shrug
thanks:
  A: Much obliged. The house remembers that. / Good eyes. Thank you.
  *guard helped
  *warmth 1
  -> end
wrong:
  A: We do not have windows. / A window. In a casino.
  *guard misled
  *warmth -1
  -> end
shrug:
  A: Of course you do. / Nobody ever sees anything here.
  *guard shrug
  -> end
away:
  -> shrug
";
    }
}
