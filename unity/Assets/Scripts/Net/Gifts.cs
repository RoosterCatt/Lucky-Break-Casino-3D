using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Casino.Net;
using UnityEngine;

namespace Lbc
{
    /// <summary>
    /// Money from one player to another. The giver asks; the host looks whether the money is there and the receiver answers with the mark of the own profile; only then the giver pays.
    /// From that moment the gift is written down in the save of the giver, with a number of its own, and is offered again and again until the receiver says "I have it", also on another evening.
    /// The receiver writes down the number together with the money and never takes the same one twice. So a gift can wait, but it is never doubled and never lost, wherever the line breaks. The host only passes the words on.
    /// Borrowed money can not be given away, and a gift opens no floor: see Can and NotMine.
    /// </summary>
    public static class Gifts
    {
        private const int WGift = 46, TGift = 46; private const string Kept = "gifts", Mark = "giftmark", Sent = "giftsent", Had = "gifthad";
        private sealed class Way { public string N, To, Name; public decimal A; }
        private static NetClient _me; private static NetHost _host; private static int _state, _to; private static string _n; private static decimal _sum; private static float _t, _since, _again, _slow; private static List<Way> _way; private static SaveSlot _of;
        /// <summary>What the page shows.</summary>
        public static string Said = ""; public static bool Good; public static bool Busy => _state != 0;
        private static string S(decimal d) => d.ToString(CultureInfo.InvariantCulture); private static decimal D(string s) => decimal.Parse(s, NumberStyles.Number, CultureInfo.InvariantCulture); private static int I(string s) => int.Parse(s, CultureInfo.InvariantCulture);

        internal static void Begin(NetClient me, NetHost host) { _me = me; _host = host; _state = 0; _again = 0; _slow = 1; Said = ""; if (host == null) me.Told += Told; else host.Wished += Wished; }
        internal static void End() { if (_me == null) return; if (_host == null) _me.Told -= Told; else _host.Wished -= Wished; _me = null; _host = null; _state = 0; }

        // ---- what the save remembers

        private static string New() => Guid.NewGuid().ToString("N").Substring(0, 12);
        /// <summary>The mark of this profile, so that a gift finds the same player on another evening.</summary>
        private static string MyMark { get { var s = Session.Slot.State; if (!s.TryGetValue(Mark, out var m)) { s[Mark] = m = New(); Session.Save(); } return m; } }
        /// <summary>Gifts that are paid and not yet confirmed by the receiver.</summary>
        private static List<Way> OnTheWay
        {
            get { if (_way == null || _of != Session.Slot) { _of = Session.Slot; _way = new List<Way>(); if (_of != null && _of.State.TryGetValue(Sent, out var t)) foreach (string x in t.Split('|')) { var f = x.Split('~'); if (f.Length == 4) _way.Add(new Way { N = f[0], To = f[1], A = D(f[2]), Name = f[3] }); } } return _way; }
        }
        private static void KeepWay() { if (_way.Count == 0) _of.State.Remove(Sent); else _of.State[Sent] = string.Join("|", _way.Select(w => w.N + "~" + w.To + "~" + S(w.A) + "~" + w.Name.Replace('|', ' ').Replace('~', ' '))); }

        // ---- the rules

        /// <summary>The most that can be given: the own wallet without what the house has lent.</summary>
        public static decimal Can => Math.Max(0, Purse.Balance - Session.Debt);
        /// <summary>Presents that are still here. They do not count as own money for the floors, or two friends could open them for each other with the same dollars. Whoever loses the money has none of it left. Below 0 = given away more than got: money that comes back is the own again.</summary>
        internal static decimal NotMine(decimal has)
        {
            var s = Session.Slot; if (s == null || !s.State.TryGetValue(Kept, out var t) || !decimal.TryParse(t, NumberStyles.Number, CultureInfo.InvariantCulture, out var d)) return 0; if (d < 0) return 0; has = Math.Max(0, has); if (d > has) Keep(d = has); return d;
        }
        private static void Keep(decimal d) { if (d != 0) Session.Slot.State[Kept] = S(d); else Session.Slot.State.Remove(Kept); }
        private static decimal Now => Session.Slot.State.TryGetValue(Kept, out var t) && decimal.TryParse(t, NumberStyles.Number, CultureInfo.InvariantCulture, out var d) ? d : 0;

        // ---- the giver and the receiver

        /// <summary>Why nothing can be given now; "" = it can.</summary>
        public static string Wait => _me == null ? "Only while you play with friends" : Busy ? "One moment" : TeamPot.Wait != "" ? TeamPot.Wait : Can < 1 ? Session.Debt > 0 && Purse.Balance >= 1 ? "Borrowed money can not be given away" : "Your own wallet is empty" : "";
        public static bool Give(int to, decimal amount) { amount = Math.Floor(amount * 100) / 100; if (Wait != "" || amount <= 0 || amount > Can) return false; _n = New(); _to = to; _sum = amount; _state = 1; _since = 0; Said = ""; Ask(); return true; }
        private static void Ask() { _t = 1; Tell("a|" + _n + "|" + _to + "|" + S(_sum)); }
        private static void Offer() { foreach (var w in OnTheWay.ToList()) Tell("c|" + w.N + "|" + w.To + "|" + S(w.A)); }
        private static void Tell(string m) { if (Cut != null && Cut(">" + m[0])) return; if (_host != null) At(_me.Id, m); else if (_me.State == ClientState.In) _me.Wish(WGift, Encoding.UTF8.GetBytes(m)); Cut?.Invoke("+" + m[0]); }
        private static void Say(string s, bool good) { Said = s; Good = good; Hud.Toast(s, good ? Pal.Gold : Pal.Lose, 5); }
        private static void Told(int code, byte[] d) { if (code != TGift) return; try { Hear(Encoding.UTF8.GetString(d)); } catch (Exception e) { Debug.LogWarning("Strange gift message of the host: " + e.Message); } }
        private static void Hear(string text)
        {
            var p = text.Split('|'); string n = p[1]; if (Session.Slot == null || Cut != null && Cut("<" + p[0])) return; switch (p[0])
            {
                case "r": Tell("r|" + n + "|" + p[2] + "|" + MyMark); break;
                case "y": // the only place where the giver pays: money and note go into the same save, before the offer goes out
                    if (_state != 1 || n != _n) return; _state = 0; if (_sum > Can || TeamPot.Wait != "") { Say(_sum > Can ? "You do not have that much any more" : "Nothing was given. Try again in a moment", false); return; }
                    OnTheWay.Add(new Way { N = n, To = p[2], A = _sum, Name = Friends.NameOf(_to) }); KeepWay(); Keep(Now - _sum); Said = ""; Purse.Move(-_sum, "gift", false); _again = 0; _slow = 1; break;
                case "x": if (_state == 1 && n == _n) { _state = 0; Say(p[2], false); } break;
                case "k": { var w = OnTheWay.Find(x => x.N == n); if (w == null) return; _way.Remove(w); KeepWay(); Session.Save(); Say("You gave " + Session.Money(w.A) + " to " + w.Name, true); Sound.Play("chip_slide"); break; }
                case "g": // the only place where the receiver is paid
                    {
                        if (p[2] != MyMark) return; var had = Session.Slot.State.TryGetValue(Had, out var h) ? h.Split('|').ToList() : new List<string>(); if (!had.Contains(n))
                        {
                            decimal a = D(p[3]); if (a <= 0) return; int from = I(p[4]); had.Add(n); if (had.Count > 300) had.RemoveAt(0); Session.Slot.State[Had] = string.Join("|", had); Keep(Now + a); Purse.Move(a, "gift", false);
                            Hud.Toast(Friends.NameOf(from) + " gave you " + Session.Money(a), Pal.Gold, 6); FriendsUi.Tell(Friends.NameOf(from), "gave you " + Session.Money(a)); Sound.Play("register");
                        }
                        Tell("k|" + n); break;
                    }
            }
            Cut?.Invoke("=" + p[0]);
        }
        internal static void Tick(float dt)
        {
            if (_me == null || Session.Slot == null) return; if (_state == 1) { _since += dt; if ((_t -= dt) < 0) Ask(); if (_state == 1 && _since > 6) { _state = 0; Say("No answer. Nothing was given.", false); } }
            if ((_again -= dt) < 0 && OnTheWay.Count > 0 && _me.State == ClientState.In) { _again = _slow; _slow = Math.Min(8, _slow * 1.5f); Offer(); } // seldom, when the friend is not here this evening
        }

        // ---- the host only passes on

        private static void Wished(int id, int code, byte[] d) { if (code != WGift) return; try { At(id, Encoding.UTF8.GetString(d)); } catch (Exception e) { Debug.LogWarning("Strange gift message of a friend: " + e.Message); } }
        private static void To(int id, string m) { if (id == _me.Id) Hear(m); else _host.Tell(id, TGift, Encoding.UTF8.GetBytes(m)); }
        private static void At(int id, string text)
        {
            var p = text.Split('|'); string n = p[1]; var all = _host.Players; switch (p[0])
            {
                case "a":
                    int to = I(p[2]); decimal a = D(p[3]), has = id == _me.Id ? Can : TeamPot.OwnOf(id) ?? _host.AccountOf(id)?.Free ?? 0; var friend = all.FirstOrDefault(x => x.Id == to);
                    string no = friend == null || to == id ? "This friend is not here any more" : friend.Away ? friend.Name + " has lost the connection" : a <= 0 || a != Math.Floor(a * 100) / 100 || a > has ? "The host sees less money in your wallet. Try again." : ""; if (no != "") To(id, "x|" + n + "|" + no); else To(to, "r|" + n + "|" + id); break;
                case "r": To(I(p[2]), "y|" + n + "|" + p[3]); break;
                case "c": foreach (var x in all) if (x.Id != id && !x.Away) To(x.Id, "g|" + n + "|" + p[2] + "|" + p[3] + "|" + id); break;
                case "k": foreach (var x in all) if (x.Id != id && !x.Away) To(x.Id, "k|" + n); break;
            }
        }

        // ---- the page: under the list of players in the menu

        private static int _pick; private static decimal _amount = 20;
        internal static void Draw(Ui ui, float x, float y, float w)
        {
            if (_me == null) return; if (OnTheWay.Count > 0) { ui.Panel(x, y, w, 84); ui.Paragraph("On the way: " + Session.Money(_way.Sum(g => g.A)) + " for " + string.Join(", ", _way.Select(g => g.Name).Distinct()) + ". It arrives as soon as you are both here.", x + 22, y + 16, w - 44, 21, Pal.Gold); y += 94; } var others = _me.Players.Where(p => p.Id != _me.Id).ToList(); if (others.Count == 0) return; var who = others[_pick % others.Count]; string wait = Wait; ui.Panel(x, y, w, wait != "" && !Busy ? 104 : 200); ui.Text("Give money to", x + 22, y + 16, 26, Pal.Gold, 0, Face.Serif);
            float nx = x + 30 + Ui.Width("Give money to", 26, Face.Serif); if (others.Count > 1) { if (ui.Button(nx + 4, y + 12, w - (nx + 4 - x) - 22, 42, who.Name + "   (next)")) _pick = (_pick + 1) % others.Count; } else ui.Text(who.Name, nx + 4, y + 17, 25, Friends.ColourOf(who.Id), 0, Face.Bold);
            if (wait != "" && !Busy) { ui.Text(wait + ".", x + 22, y + 62, 21, Pal.Dim); return; }
            decimal most = Can, whole = Math.Floor(most); _amount = Math.Max(1, Math.Min(_amount, whole)); float now = ui.Slider(x + 22, y + 92, w - 44, whole <= 1 ? 1 : (float)((_amount - 1) / (whole - 1)), "From your own wallet", Session.Money(_amount)); if (whole > 1) { decimal v = 1 + Math.Round((decimal)now * (whole - 1)); decimal step = v >= 2000 ? 100 : v >= 200 ? 10 : v >= 50 ? 5 : 1; if (Mathf.Abs(now - (float)((_amount - 1) / (whole - 1))) > .0001f) _amount = now >= .999f ? whole : Math.Max(1, Math.Floor(v / step) * step); }
            if (ui.Button(x + 22, y + 138, 230, 48, Busy ? "One moment" : "Give " + Session.Money(_amount), !Busy, KeyCode.None, true)) Give(who.Id, _amount); if (Said != "") ui.Text(Said, x + 268, y + 150, 20 * Mathf.Min(1, (w - 284) / Ui.Width(Said, 20)), Good ? Pal.Win : Pal.Lose);
        }
        /// <summary>For the tests: nothing is on the way.</summary>
        internal static bool Quiet => _state == 0 && OnTheWay.Count == 0; internal static decimal Waiting => OnTheWay.Sum(w => w.A);
        /// <summary>For the tests: called with every word at every step (&gt; before it is said, + after, &lt; before it is heard, = after). True = the word is lost.</summary>
        internal static Func<string, bool> Cut;
    }
}
