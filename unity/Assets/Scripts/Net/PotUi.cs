using System;
using Casino.Mob;
using UnityEngine;

namespace Lbc
{
    /// <summary>The page "Shared money" and what the money display says about it. Drawn like the journal: dark ground, facts above, the list on the left, what can be done on the right.</summary>
    public static class PotUi
    {
        private static readonly Color Rule = new Color(1, .93f, .8f, .13f), Soft = Pal.Hex("#CFC3A8"); private static decimal _amount = -1; internal static decimal Wanted => _amount; private static string _said = ""; private static float _saidT; private static bool _good, _sure;
        private static readonly (string name, string text)[] Levels = { ("A little", "A tenth of what is yours."), ("Only what is mine", "The rest stays in the pot for the others."), ("Half of the whole pot", "Also money that the others have put in."), ("All that is free", "Everything that nobody else plays with now.") };
        private static string M(decimal d) => Session.Money(d);
        /// <summary>For the list: from 10,000 on without cents.</summary>
        private static string Big(decimal d) => M(d >= 10000 ? Math.Floor(d) : d);
        /// <summary>Smaller letters when the room is short; if that is not enough, the end is cut off.</summary>
        private static void Fit(Ui ui, string s, float x, float y, float size, float room, Color c, float align, Face face, string after = "")
        {
            float w = Ui.Width(s + after, size, face); if (w > room) { float small = Mathf.Max(size * .7f, size * room / w); y += (size - small) * .6f; size = small; string t = s; while (t.Length > 3 && Ui.Width(s + after, size, face) > room) { t = t.Substring(0, t.Length - 1); s = t.TrimEnd() + "..."; } } ui.Text(s + after, x, y, size, c, align, face);
        }
        internal static void Opened() { _amount = -1; _said = ""; _sure = false; }
        private static void Say(Reply r) { if (r.Message == "") return; _said = r.Message; _good = r.Ok; _saidT = Time.unscaledTime + 6; }

        /// <summary>True: the page wants to be closed.</summary>
        internal static bool Draw(Ui ui)
        {
            var p = TeamPot.Page; if (p == null) return true; ui.Navigate(); ui.Modal(0); float w = Mathf.Min(ui.W - 160, 1720), x = ui.W / 2 - w / 2, top = 44; ui.Rect(0, 0, ui.W, ui.H, new Color(.025f, .02f, .018f, .72f)); ui.Round(x - 48, top - 14, w + 96, 1010, 20, new Color(.055f, .046f, .04f, 1));
            ui.Text("Shared money", x, top + 11, 30, Pal.Gold, 0, Face.Bold); ui.Rect(x, top + 62, Ui.Width("Shared money", 30, Face.Bold), 4, Pal.Gold); float fx = x + w; void Fact(string what, string how, Color c) { ui.Text(how, fx, top + 14, 26, c, 1, Face.Digits); fx -= Ui.Width(how, 26, Face.Digits) + 10; ui.Text(what, fx, top + 17, 21, Pal.Dim, 1); fx -= Ui.Width(what, 21) + 34; }
            Fact("Your own wallet", M(Session.Balance), Pal.Cream); if (TeamPot.In) Fact("You play with", M(TeamPot.Hand), Pal.Gold); Fact("Shared money is", p.Closing ? "closing" : p.On ? "on" : "off", p.On ? Pal.Win : Pal.Dim); ui.Rect(x - 48, top + 66, w + 96, 1, Rule); float y = top + 100, lw = w * .56f, rx = x + lw + 60, rw = w - lw - 60; ui.Rect(x + lw + 30, y - 6, 1, 800, Rule);
            Left(ui, p, x, y, lw); Right(ui, p, rx, y, rw); ui.Rect(x - 48, 958, w + 96, 1, Rule); if (_said != "" && Time.unscaledTime < _saidT) ui.Text(_said, x, 978, 25, _good ? Pal.Win : Pal.Lose, 0, Face.Bold); return ui.Button(x + w - 210, 972, 210, 46, "Close", true, Act.Menu) || ui.Key(Act.Team);
        }

        private static void Left(Ui ui, PotPage p, float x, float y, float w)
        {
            if (!p.On)
            {
                ui.Text("One pot for all of you", x, y, 46, Pal.Gold, 0, Face.Serif); y += 84; y += ui.Paragraph("Now everybody plays with their own money. When the host switches the shared money on, this is how it goes:", x, y, w, 25, Pal.Cream) + 26;
                string[] t = { "Everybody puts in money from their own wallet, as much as they like. Without any money you can join too. You can also stay out of it.", "Then everybody can play with all of it, also with what the others have put in. Wins go into the pot, losses come out of it.", "The pot opens floors for everybody, for as long as it is there.", "Everybody has their own danger. Whoever is caught loses the chips in the hand. The rest of the pot is safe.", "At the end everybody gets their share of what is left. What you did not put in stays your own." };
                foreach (string s in t) { ui.Circle(x + 9, y + 17, 5, Pal.Gold); y += ui.Paragraph(s, x + 34, y, w - 40, 25, Soft) + 18; } return;
            }
            ui.Text("Belongs to all of you", x, y, 21, Pal.Dim); ui.Text(p.Worth >= 1000000 ? Big(p.Worth) : M(p.Worth), x, y + 24, 62, Pal.Gold, 0, Face.Digits); ui.Text("Free to take", x + w, y, 21, Pal.Dim, 1); Fit(ui, Big(p.Free), x + w, y + 24, 30, 180, Pal.Cream, 1, Face.Digits); ui.Text("In the hands of players", x + w - 200, y, 21, Pal.Dim, 1); Fit(ui, Big(p.Carried), x + w - 200, y + 24, 30, 180, Pal.Cream, 1, Face.Digits); y += 118;
            float[] at = { .43f, .57f, .785f, 1 }; string[] heads = { "Has put in", "Share", "Gets at the end", "Plays with now" }; ui.Text("Player", x + 18, y, 19, Pal.Dim); for (int i = 0; i < 4; i++) ui.Text(heads[i], x + w * at[i] - 18, y, 19, Pal.Dim, 1); y += 34; int me = Friends.Me?.Id ?? 0;
            foreach (var r in p.Rows)
            {
                ui.Round(x, y, w, 62, 10, r.Player == me ? new Color(.89f, .72f, .35f, .14f) : new Color(1, .93f, .8f, .035f)); ui.Circle(x + 26, y + 31, 8, Friends.ColourOf(r.Player)); string put = Big(r.PutIn); Fit(ui, r.Name, x + 46, y + 14, 27, w * at[0] - 18 - Ui.Width(put, 25, Face.Digits) - 14 - 46, r.Away ? Pal.Dim : Pal.Cream, 0, Face.Bold, r.Away ? "  (away)" : r.Player == me ? "  (you)" : "");
                ui.Text(put, x + w * at[0] - 18, y + 17, 25, Pal.Dim, 1, Face.Digits); ui.Text(r.Percent.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " %", x + w * at[1] - 18, y + 17, 25, Pal.Cream, 1, Face.Digits); ui.Text(Big(r.Part), x + w * at[2] - 18, y + 14, 28, Pal.Gold, 1, Face.Digits); ui.Text(Big(r.Carries), x + w * at[3] - 18, y + 17, 25, Pal.Cream, 1, Face.Digits); y += 70;
            }
            if (p.Of(me) is PotRow my)
            {
                y += 10; decimal others = p.Worth - my.Part; y += ui.Paragraph("You put in " + M(my.PutIn) + ". The pot now has " + M(p.Worth) + (others >= .01m && p.Rows.Count > 1 ? ", and " + M(others) + " of it comes from the others." : "."), x, y, w, 23, Pal.Cream) + 4;
                y += ui.Paragraph(TeamPot.Leaving ? "" : p.Free >= 1 ? "You play with " + M(TeamPot.Hand) + " now. Another " + M(p.Free) + " lies free in the pot: choose on the right to take more of it." : "You play with " + M(TeamPot.Hand) + " now. Nothing lies free in the pot." + (TeamPot.Hand < 1 && p.Worth >= 1 ? " The others carry all of it. Ask them to take less on this page." : ""), x, y, w, 23, Pal.Gold) + 8;
            }
            if (p.Rows.Count == 0) { ui.Text("Nobody has put anything in yet.", x, y + 6, 27, Pal.Cream); y += 50; } string outside = ""; if (Friends.Me != null) foreach (var q in Friends.Me.Players) if (p.Of(q.Id) == null) outside += (outside == "" ? "" : ", ") + q.Name; if (outside != "") ui.Paragraph("Not in the pot, with their own money: " + outside, x, y + 12, w, 23, Pal.Dim);
        }

        private static void Right(Ui ui, PotPage p, float x, float y, float w)
        {
            bool host = Friends.Hosting; string wait = TeamPot.Wait; bool can = wait == "";
            if (!p.On)
            {
                if (host) { ui.Text("YOU ARE THE HOST", x, y, 19, Pal.Dim, 0, Face.Bold); if (ui.Choice(1, x, y + 36, w, 72, "Switch shared money on", true, true)) Say(TeamPot.Switch(true)); ui.Paragraph("It can be switched only while nobody has a bet on a table.", x, y + 128, w, 22, Pal.Dim); }
                else { ui.Text("ONLY THE HOST CAN SWITCH IT ON", x, y, 19, Pal.Dim, 0, Face.Bold); ui.Paragraph("Then you can put money in on this page.", x, y + 36, w, 25, Pal.Cream); } return;
            }
            if (p.Closing) { ui.Text("THE POT IS BEING SHARED OUT", x, y, 19, Pal.Dim, 0, Face.Bold); string who = "", away = ""; foreach (var r in p.Rows) if (r.Away) away += (away == "" ? "" : ", ") + r.Name; else if (r.Carries > 0) who += (who == "" ? "" : ", ") + r.Name; ui.Paragraph(away != "" ? "Waiting for " + away + ": the connection is lost. That takes a minute at most, then everybody is paid." : GuestMob.On && GuestMob.Hunted && TeamPot.Hand > 0 ? "Your chips go back as soon as nobody is after you. Then everybody is paid." : who == "" ? "One moment." : "Waiting for the chips of " + who + ". Then everybody is paid.", x, y + 36, w, 25, Pal.Cream); return; }
            if (!TeamPot.In && TeamPot.Most < 1)
            {
                ui.Text("YOUR OWN WALLET IS EMPTY", x, y, 19, Pal.Dim, 0, Face.Bold); if (ui.Choice(1, x, y + 36, w, 72, "Join without money", can, true) && TeamPot.Join(0)) { Sound.Play("chip_slide"); Say(Reply.Yes("You are in. You play with what lies free in the pot.")); }
                y += 128; y += ui.Paragraph(!can ? wait + "." : "You play with the money of the others. What you win goes into the pot. Your own share is nothing until you put in money.", x, y, w, 22, can ? Pal.Dim : Pal.Lose) + 30; if (host) Off(ui, x, y, w, 2); return;
            }
            if (!TeamPot.In)
            {
                ui.Text("FIRST: PUT IN SOME OF YOUR OWN WALLET", x, y, 19, Pal.Dim, 0, Face.Bold); y = Amount(ui, x, y + 50, w, can, 1); y += ui.Paragraph(!can ? wait + "." : "Even $1 is enough. Then you choose here how much of the whole pot" + (p.Worth >= 1 ? " (" + M(p.Worth) + ")" : "") + " you play with. The rest of your wallet stays yours.", x, y, w, 22, can ? Pal.Dim : Pal.Lose) + 30;
                if (host && Off(ui, x, y, w, 4)) return; return;
            }
            if (TeamPot.Leaving) { ui.Text("YOU ARE LEAVING THE POT", x, y, 19, Pal.Dim, 0, Face.Bold); ui.Paragraph("Your part is paid as soon as the others have put their chips back.", x, y + 36, w, 25, Pal.Cream); return; }
            ui.Text("TAKE CHIPS OUT OF THE POT TO PLAY WITH", x, y, 19, Pal.Dim, 0, Face.Bold); y += 34; for (int i = 0; i < 4; i++)
            {
                bool on = TeamPot.Level == i; if (ui.Area(x, y, w, 70, Levels[i].name, on, Act.Answer1 + i)) TeamPot.Carry(i); ui.Text(Levels[i].name, x + 24, y + 8, 26, on ? Pal.Gold : Pal.Cream, 0, Face.Bold); ui.Text(Levels[i].text, x + 24, y + 40, 20, Pal.Dim); ui.Text(Keys.Name(Act.Answer1 + i), x + w - 22, y + 22, 22, on ? Pal.Gold : Pal.Cream, 1, Face.Bold); ui.Text(Big(TeamPot.Would(i)), x + w - 58, y + 18, 28, on ? Pal.Gold : Pal.Cream, 1, Face.Digits); y += 78;
            }
            y += 6; y += ui.Paragraph("If a guard catches you, these chips are lost.", x, y, w, 22, Pal.Gold) + 28; ui.Text("PUT IN MORE OF YOUR OWN WALLET", x, y, 19, Pal.Dim, 0, Face.Bold); y = Amount(ui, x, y + 50, w, can, 0); if (!can) { ui.Text(wait + ".", x, y - 6, 22, Pal.Lose); y += 28; }
            if (ui.Button(x, y, w, 58, "Leave the pot", can, Act.None, false, "your share goes into your own wallet")) { TeamPot.Leave(); return; } y += 72; if (host) Off(ui, x, y, w, 0);
        }
        private static bool Off(Ui ui, float x, float y, float w, int number) { bool hit = number > 0 ? ui.Choice(number, x, y, w, 58, _sure ? "Really switch it off?" : "Switch shared money off") : ui.Button(x, y, w, 58, _sure ? "Really switch it off?" : "Switch shared money off", true, Act.None, false, "everybody gets their share"); if (!hit) return false; if (!_sure) { _sure = true; return true; } _sure = false; Say(TeamPot.Switch(false)); return true; }
        /// <summary>How much: a slider, the half, everything. first: number of the first key, 0 = no numbers.</summary>
        private static float Amount(Ui ui, float x, float y, float w, bool can, int first)
        {
            decimal most = TeamPot.Most, whole = Math.Floor(most); if (whole < 1) { ui.Text("Your own wallet is empty.", x, y - 6, 25, Pal.Cream); return y + 44; } if (_amount < 0) _amount = Math.Min(whole, Math.Max(1, Nice(whole / 4))); _amount = Math.Min(_amount, most);
            float was = (float)(_amount / most), now = ui.Slider(x, y + 14, w, was, "Amount", M(_amount)); if (Mathf.Abs(now - was) > .0001f) { decimal old = _amount; _amount = now >= .999f ? most : Math.Max(1, Nice((decimal)now * whole)); if (_amount == old && Mathf.Abs(now - was) > .045f) _amount = now > was ? Math.Min(most, Math.Floor(old) + 1) : Math.Max(1, Math.Ceiling(old) - 1); /* one step of the arrow keys always moves it */ } y += 48;
            bool Pick(int n, float bx, float bw, string t, bool main) => first > 0 ? ui.Choice(first + n, bx, y, bw, 58, t, can, main) : ui.Button(bx, y, bw, 58, t, can, Act.None, main); float third = (w - 20) / 4;
            if (Pick(0, x, third * 2, "Put in " + M(_amount), true)) { if (TeamPot.Join(_amount)) { Sound.Play("chip_slide"); Say(Reply.Yes(M(_amount) + " put into the pot.")); _amount = -1; } } else if (Pick(1, x + third * 2 + 10, third, "Half", false)) _amount = Math.Max(1, Math.Floor(most / 2)); else if (Pick(2, x + third * 3 + 20, third, "All", false)) _amount = most; return y + 78;
        }
        private static decimal Nice(decimal d) { decimal step = d >= 20000 ? 1000 : d >= 2000 ? 100 : d >= 200 ? 10 : 1; return Math.Floor(d / step) * step; }

        /// <summary>The second line of the money box while I play from the pot.</summary>
        internal static void UnderMoney(Ui ui, float x, float y, float w) { var p = TeamPot.Page; ui.Text("Team chips", x + 24, y + 66, 21, Pal.Gold, 0, Face.Bold); string pot = "pot " + M(p.Worth >= 10000 ? Math.Floor(p.Worth) : p.Worth); float room = w - 56 - Ui.Width("Team chips", 21, Face.Bold); ui.Text(pot, x + w - 18, y + 66, 21 * Mathf.Min(1, room / Ui.Width(pot, 21)), Pal.Dim, 1); ui.Text("Your own wallet", x + 24, y + 92, 19, Pal.Dim); ui.Text(M(Session.Balance), x + w - 18, y + 92, 19, Pal.Dim, 1); }
    }
}
