using System.Net;
using System.Net.Sockets;
using Casino.Net;

namespace Casino.Net.Tests;

public class JoinTests
{
    [Fact] public void Join_names_chat_places_and_leave()
    {
        using var h = new House(sockets: true); var a = h.Tcp("Ann\n\u202E"); h.AllIn(); var b = h.Tcp("ann", 50); h.AllIn();
        Assert.Equal(new[] { "Ann", "ann 2" }, a.Players.Select(p => p.Name).OrderBy(n => n.Length)); Assert.NotEqual(a.Id, b.Id); Assert.Equal(50, h.Host.AccountOf(b.Id)!.Balance); Assert.Equal("127.0.0.1", h.Host.AddressOf(a.Id));
        var heard = new List<string>(); b.Chatted += (who, t) => heard.Add(who + ":" + t); a.Chat("hi\u0007 there"); h.Until(() => heard.Count == 1); Assert.Equal(a.Id + ":hi there", heard[0]);
        string? no = null; b.Denied += t => no = t; a.Claim("slot-3"); h.Until(() => b.Places.TryGetValue("slot-3", out int o) && o == a.Id); b.Claim("slot-3"); h.Until(() => no != null); Assert.Equal(a.Id, h.Host.PlaceOwner("slot-3"));
        byte[]? wish = null, told = null; h.Host.Wished += (p, c, d) => { Assert.Equal((b.Id, 7), (p, c)); wish = d; }; a.Told += (c, d) => told = d; b.Wish(7, new byte[] { 1, 2 }); h.Until(() => wish != null); h.Host.Tell(a.Id, 9, new byte[] { 5 }); h.Until(() => told != null); Assert.Equal(new byte[] { 5 }, told);
        a.Leave(); h.All.Remove(a); h.Until(() => b.Players.Count == 1 && b.Places.Count == 0); Assert.Equal(Refusal.Left, a.Reason);
    }
    /// <summary>News of the host that nobody has read yet must not destroy the goodbye, or the host keeps the player for a minute as "away".</summary>
    [Fact] public void The_goodbye_arrives_although_news_are_unread()
    {
        for (int i = 0; i < 5; i++)
        {
            using var h = new House(sockets: true); var a = h.Tcp("Ann"); h.AllIn(); var gone = new List<Refusal>(); h.Host.Gone += (id, why) => gone.Add(why);
            for (int k = 0; k < 20; k++) h.Host.Tell(a.Id, 9, new byte[2000]); h.Host.Pump(h.Now); Thread.Sleep(20); a.Leave(); h.All.Remove(a); Thread.Sleep(20); h.Host.Tell(a.Id, 9, new byte[2000]); /* the host is just about to say something */
            for (int k = 0; k < 50 && gone.Count == 0; k++) { h.Step(); Thread.Sleep(1); } Assert.Equal(new[] { Refusal.Left }, gone);
        }
    }
    [Fact] public void Password()
    {
        using var h = new House(o: new HostOptions { Password = "royal flush" }, sockets: true); var good = h.Tcp("Good", password: "royal flush"); var bad = h.Tcp("Bad", password: "Royal flush"); var none = h.Tcp("None");
        h.Until(() => good.State == ClientState.In && bad.State == ClientState.Ended && none.State == ClientState.Ended); Assert.Equal(Refusal.WrongPassword, bad.Reason); Assert.Equal(Refusal.WrongPassword, none.Reason); Assert.Single(h.Host.Players);
    }
    [Fact] public void Password_is_never_on_the_wire_and_guessing_stops()
    {
        var o = new HostOptions { Password = "royal flush", WrongPasswords = 3 }; using var h = new House(o: o, sockets: true); var seen = new List<byte>(); var good = h.Tcp("Good", password: "royal flush"); h.Until(() => good.Line != null); good.Line!.Tap = (t, d) => seen.AddRange(d); h.AllIn();
        Assert.True(seen.Count > 60); Assert.DoesNotContain("royal", System.Text.Encoding.Latin1.GetString(seen.ToArray()));
        for (int i = 0; i < 3; i++) { var c = h.Tcp("x", password: "guess" + i); h.Until(() => c.State == ClientState.Ended); Assert.Equal(Refusal.WrongPassword, c.Reason); }
        var late = h.Tcp("x", password: "royal flush"); h.Until(() => late.State == ClientState.Ended); Assert.Equal(Refusal.TooMany, late.Reason);
    }
    [Fact] public void Wrong_version_says_which_one() { using var h = new House(o: new HostOptions { GameVersion = "0.7" }, sockets: true); var c = h.Tcp("Old", version: "0.6"); h.Until(() => c.State == ClientState.Ended); Assert.Equal(Refusal.WrongVersion, c.Reason); Assert.Contains("0.7", c.Message); }
    [Fact] public void Full_house()
    {
        using var h = new House(sockets: true); h.Here("Host"); for (int i = 1; i < 8; i++) h.Tcp("P" + i); h.AllIn(); var ninth = h.Tcp("Ninth"); h.Until(() => ninth.State == ClientState.Ended); Assert.Equal(Refusal.Full, ninth.Reason); Assert.Equal(8, h.Host.Players.Count);
    }
    [Fact] public void Nobody_there() { var l = new TcpListener(IPAddress.Loopback, 0); l.Start(); int port = ((IPEndPoint)l.LocalEndpoint).Port; l.Stop(); var c = new NetClient("127.0.0.1", port, new JoinInfo { Name = "A" }); for (int i = 0; i < 400 && c.State != ClientState.Ended; i++) { c.Pump(i * .05); Thread.Sleep(1); } Assert.Equal((Refusal.Unreachable, "Nobody answers at this address"), (c.Reason, c.Message)); }
    [Fact] public void Joining_by_name_and_by_ipv6()
    {
        using var h = new House(sockets: true); var a = new NetClient("localhost", h.Host.Port, new JoinInfo { Name = "ByName" }); h.All.Add(a); h.Until(() => a.State == ClientState.In); // tries ::1 first where the system knows it, then 127.0.0.1
        if (!Socket.OSSupportsIPv6) return; h.Host.StopListening(); h.Host.Listen(0, IPAddress.IPv6Loopback); var b = new NetClient("::1", h.Host.Port, new JoinInfo { Name = "Six" }); h.All.Add(b); h.Until(() => b.State == ClientState.In); Assert.Equal("::1", h.Host.AddressOf(b.Id));
    }
    [Fact] public void Kick_and_ban()
    {
        using var h = new House(sockets: true); var a = h.Tcp("A"); h.AllIn(); h.Host.Kick(a.Id, "Too loud", ban: true); h.Until(() => a.State == ClientState.Ended); Assert.Equal((Refusal.Kicked, "Too loud"), (a.Reason, a.Message)); Assert.Empty(h.Host.Players);
        var again = h.Tcp("B"); h.Until(() => again.State == ClientState.Ended); Assert.Equal(Refusal.Banned, again.Reason); h.Host.UnbanAll(); var c = h.Tcp("C"); h.Until(() => c.State == ClientState.In);
    }
    [Fact] public void Lost_connection_comes_back_into_the_same_place_with_every_round_booked_once()
    {
        using var h = new House(sockets: true); var t = h.Host.AddTable(new SharedRoulette("roulette-1") { SpinTime = 2, ResultTime = 1, BetTime = 3 }); var a = h.Tcp("A", 100); var b = h.Tcp("B", 100); h.AllIn(); int id = a.Id; decimal wallet = 100; int rounds = 0; a.Settled += s => { wallet += s.Net; rounds++; };
        a.Sit("roulette-1", 2); h.Until(() => a.StateOf("roulette-1") is { } s && a.MySeat(s) != null); a.Bet("roulette-1", 7 + 1, 0, 40); a.Bet("roulette-1", 0, 17, 5); h.Until(() => h.Host.AccountOf(id)!.OnTables == 45);
        a.Line!.Close("cable pulled"); h.All.Remove(a); h.Until(() => b.Players.Any(p => p.Id == id && p.Away), what: "away"); h.Until(() => t.Round == 1 && t.Phase == TablePhase.Waiting, .1, what: "round without A"); Assert.Equal(0, rounds); Assert.True(t.State(b.Id).Seats[2].Away);
        h.All.Insert(0, a); h.Until(() => a.State == ClientState.In && rounds == 1, what: "back"); Assert.Equal(id, a.Id); Assert.Equal(h.Host.AccountOf(id)!.Balance, wallet); Assert.Equal(wallet, a.Balance); h.Until(() => a.StateOf("roulette-1") is { } s && a.MySeat(s) is { Away: false }); Assert.Equal(2, h.Host.Players.Count);
        // and a second time, now without anything missed
        a.Line!.Close("again"); h.Until(() => a.State == ClientState.Lost); h.Until(() => a.State == ClientState.In); h.For(1); Assert.Equal(1, rounds); Assert.Equal(wallet, a.Balance);
    }
    [Fact] public void Not_back_after_a_minute_is_gone_and_a_stranger_cannot_take_the_place()
    {
        using var h = new House(sockets: true); var a = h.Tcp("A"); var b = h.Tcp("B"); h.AllIn(); a.Line!.Close("x"); h.All.Remove(a); h.Until(() => b.Players.Any(p => p.Away)); h.For(30, .5);
        Assert.Equal(2, h.Host.Players.Count); var c = h.Tcp("A"); h.Until(() => c.State == ClientState.In); Assert.NotEqual(a.Id, c.Id); h.For(35, .5); Assert.Equal(2, h.Host.Players.Count);
        h.All.Add(a); h.Until(() => a.State == ClientState.Ended, .1); Assert.Equal(Refusal.Lost, a.Reason); Assert.Equal(2, h.Host.Players.Count);
    }
    [Fact] public void Host_leaves() { var h = new House(sockets: true); var a = h.Tcp("A"); h.AllIn(); h.Host.Dispose(); for (int i = 0; i < 200 && a.State != ClientState.Ended; i++) { a.Pump(h.Now += .05); Thread.Sleep(1); } Assert.Equal(Refusal.HostLeft, a.Reason); }
    [Fact] public void Silent_host_is_noticed()
    {
        using var h = new House(sockets: true); var a = h.Tcp("A"); h.AllIn(); for (int i = 0; i < 30; i++) a.Pump(h.Now += .5); Assert.Equal(ClientState.Lost, a.State);
    }
    [Fact] public void Single_player_needs_no_network()
    {
        using var h = new House(); var t = h.Host.AddTable(new SharedMoneyWheel("wheel-1")); var me = h.Here("Me", 100); h.AllIn(); Assert.Equal(0, h.Host.Port); Assert.True(me.Players[0].Host); me.Sit("wheel-1", 0); h.For(.2); me.Bet("wheel-1", 0, 0, 10); h.For(.2); me.ReadyUp("wheel-1"); Settlement? s = null; me.Settled += x => s = x; h.Until(() => s != null); Assert.Equal(10, s!.Staked); Assert.Equal(100 + s.Net, me.Balance);
    }
    [Fact] public void Thirds_of_a_cent_are_the_same_on_both_sides()
    {
        using var h = new House(sockets: true); decimal wallet = 100m / 3; var me = h.Tcp("Me", wallet); h.AllIn(); Assert.Equal(wallet, me.Balance); for (int i = 0; i < 50; i++) { decimal m = (i % 7 - 2) / 3m; wallet += m; me.ReportMoney(m); } h.For(.5);
        Assert.Equal(wallet, me.Balance); Assert.Equal(wallet, h.Host.AccountOf(me.Id)!.Balance); me.Line!.Close("x"); h.Until(() => me.State == ClientState.Lost); me.ReportMoney(1 / 3m); wallet += 1 / 3m; h.Until(() => me.State == ClientState.In); h.For(.5); Assert.Equal(wallet, me.Balance); Assert.Equal(wallet, h.Host.AccountOf(me.Id)!.Balance);
    }
    [Fact] public void Money_from_other_games_counts()
    {
        using var h = new House(); var me = h.Here("Me", 100); h.AllIn(); me.ReportMoney(25.5m); me.ReportMoney(-200); h.For(.2); Assert.Equal(0, h.Host.AccountOf(me.Id)!.Balance);
    }
}
