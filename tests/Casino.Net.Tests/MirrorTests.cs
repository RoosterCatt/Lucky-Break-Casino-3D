using Casino.Net;
namespace Casino.Net.Tests;

public class MirrorTests
{
    [Fact]
    public void Differences_add_up_and_strangers_are_noticed()
    {
        var r = new Random(4); var host = new Dictionary<string, string>(); for (int i = 0; i < 1500; i++) host["name." + i] = r.Next().ToString(); var friend = Mirror.Add(null, 0, Mirror.Difference(null, host, 0, 1), out int n)!; Assert.Equal(host, friend); Assert.Equal(1, n);
        for (int step = 1; step < 60; step++)
        {
            var next = new Dictionary<string, string>(host); for (int k = 0; k < 20; k++) { next["name." + r.Next(1700)] = r.Next().ToString(); next.Remove("name." + r.Next(1700)); }
            var d = Mirror.Difference(host, next, step, step + 1); Assert.True(d.Length < 900); Assert.Null(Mirror.Add(friend, step - 1, d, out _)); friend = Mirror.Add(friend, step, d, out n)!; Assert.Equal(next, friend); Assert.Equal(step + 1, n); host = next;
        }
    }
    [Fact]
    public void Broken_bytes_throw_only_the_expected_error()
    {
        var good = Mirror.Difference(null, new Dictionary<string, string> { ["a"] = "b", ["c"] = new string('x', 9000) }, 0, 1); var r = new Random(1);
        for (int i = 0; i < 3000; i++) { var b = (byte[])good.Clone(); for (int k = 0; k < 3; k++) b[r.Next(b.Length)] = (byte)r.Next(256); try { Mirror.Add(null, 0, b, out _); } catch (InvalidDataException) { } }
    }
    [Fact]
    public void Pieces_are_whole() { var b = new byte[30000]; new Random(2).NextBytes(b); var p = Mirror.Pieces(b).ToList(); Assert.Equal(3, p.Count); Assert.Equal(new byte[] { 1, 1, 0 }, p.Select(x => x[0])); Assert.Equal(b, p.SelectMany(x => x.Skip(1))); }
    [Fact]
    public void Dues_wait_until_confirmed()
    {
        var d = new Dues(); var a = Dues.Read(d.New(-500, 500)); d.New(200, 300); Assert.Equal((1, -500m, 500m), a); Assert.Equal(-300, d.Waiting); Assert.Equal(2, d.Again().Count()); d.Confirmed(1); Assert.Equal(200, d.Waiting); d.Confirmed(2); Assert.Equal(0, d.Waiting);
    }
}

public class SettleTests
{
    [Fact]
    public void Money_taken_while_it_is_lost_is_neither_made_nor_lost()
    {
        var r = new System.Random(4); decimal wallet = 1000, missing = 0, given = 0, played = 0;
        for (int i = 0; i < 20000; i++)
        {
            if (r.Next(2) == 0) { decimal d = System.Math.Max(-wallet, r.Next(-900, 800)); wallet += d; played += d; }
            else { decimal c = r.Next(-900, 900); given += c; var (book, rest) = Dues.Settle(c, missing, wallet); wallet += book; missing = rest; }
            Assert.True(wallet >= 0 && missing >= 0); Assert.Equal(1000 + played + given, wallet - missing);
        }
    }
}
