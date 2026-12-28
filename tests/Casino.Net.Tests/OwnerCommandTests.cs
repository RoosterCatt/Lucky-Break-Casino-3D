using Casino.Net;

namespace Casino.Net.Tests;

/// <summary>The commands of the second version on their way to the host.</summary>
public class OwnerCommandTests
{
    private sealed class Ear : IOwnerGame { public readonly List<OwnerCommand> Heard = new(); public (bool, string) Run(int p, OwnerCommand c) { Heard.Add(c); return (true, c.Op.ToString()); } public byte[] Snapshot() => new byte[4]; public byte[]? Changes() => null; }
    private static object[] All(OwnerCommand c) => new object[] { c.Op, c.Plot, c.Id, c.Choice, c.Amount, c.Most, c.Text, c.Units, c.Size, c.X, c.Z, c.Yaw };

    [Fact] public void Every_command_arrives_as_it_was_sent()
    {
        using var h = new House(sockets: true); var ear = new Ear(); h.Host.SetOwnerGame(ear); h.Here("Host"); var friend = h.Tcp("Friend"); h.AllIn(); h.Host.SetOwner(friend.Id, true); h.For(.5); var r = new Random(4); OwnerAnswer? told = null; friend.OwnerAnswered += a => told = a;
        foreach (OwnerOp op in Enum.GetValues(typeof(OwnerOp)))
        {
            var c = new OwnerCommand { Op = op, Plot = "g" + r.Next(9999), Id = r.Next(), Choice = r.Next(65536), Amount = r.Next(1000000) / 100m, Most = r.Next(1000000) / 100m, Text = "Rosé & Söhne " + r.Next(99), Units = r.Next(256), Size = r.Next(256), X = r.NextDouble() * 60 - 30, Z = r.NextDouble() * 60 - 30, Yaw = r.NextDouble() * 1000 - 500 }; c.Round();
            told = null; int had = ear.Heard.Count; friend.Owner(c); h.Until(() => told != null); Assert.Equal(had + 1, ear.Heard.Count); Assert.Equal(All(c), All(ear.Heard[^1])); Assert.Equal(All(c), All(told!.Command)); Assert.Equal((friend.Id, true, op.ToString()), (told.Player, told.Ok, told.Message));
        }
        Assert.Equal(Enum.GetValues(typeof(OwnerOp)).Length, ear.Heard.Count);
    }

    [Fact] public void A_place_loses_less_than_a_millimetre_and_turns_stay_in_the_circle()
    {
        foreach (double yaw in new[] { 0, 359.96, -.04, -90, 720, 359.94 }) { var c = new OwnerCommand { Op = OwnerOp.Place, X = 12.34567, Z = -OwnerCommand.Farthest, Yaw = yaw }; var p = new Pack(); p.Write(); c.Io(p); var q = new Pack(); var bytes = p.ToArray(); q.Read(bytes, 0, bytes.Length); var d = new OwnerCommand(); d.Io(q); Assert.False(q.Bad); Assert.Equal(12.346, d.X); Assert.Equal(-OwnerCommand.Farthest, d.Z); Assert.InRange(d.Yaw, 0, 359.9); double off = Math.Abs((d.Yaw - yaw) % 360); Assert.True(Math.Min(off, 360 - off) < .051, yaw + " became " + d.Yaw); }
        foreach (double bad in new[] { double.NaN, double.PositiveInfinity, 1e300, 200.1, -200.1 }) { var p = new Pack(); p.Write(); Assert.Throws<ArgumentException>(() => new OwnerCommand { X = bad }.Io(p)); }
        foreach (double bad in new[] { double.NaN, double.PositiveInfinity }) { var p = new Pack(); p.Write(); Assert.Throws<ArgumentException>(() => new OwnerCommand { Yaw = bad }.Io(p)); }
    }

    /// <summary>Broken bytes give a command inside the limits or none.</summary>
    [Fact] public void Noise_never_gets_through()
    {
        var r = new Random(5); int good = 0;
        for (int i = 0; i < 20000; i++) { var p = new Pack(); p.Write(); new OwnerCommand { Op = OwnerOp.BuildGood, Text = "plant", X = 1, Z = 2, Yaw = 90 }.Io(p); var b = p.ToArray(); for (int k = r.Next(1, 5); k > 0; k--) b[r.Next(b.Length)] = (byte)r.Next(256); if (r.Next(4) == 0) b = b.Take(r.Next(b.Length)).ToArray(); var q = new Pack(); q.Read(b, 0, b.Length); var c = new OwnerCommand(); c.Io(q); if (q.Bad) continue; good++; Assert.True(Enum.IsDefined(typeof(OwnerOp), c.Op) && c.Text.Length <= 32 && Math.Abs(c.X) <= OwnerCommand.Farthest && Math.Abs(c.Z) <= OwnerCommand.Farthest && c.Yaw >= 0 && c.Yaw < 360 && c.Units is >= 0 and <= 255 && c.Size is >= 0 and <= 255); }
        Assert.True(good > 1000);
    }
}
