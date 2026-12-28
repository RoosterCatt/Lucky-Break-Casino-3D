using System.Reflection;
using Casino.Mob;
namespace Casino.Mob.Tests;

/// <summary>Saves are written on a second thread while the game goes on: the list of properties behind them must stand being filled by several at once.</summary>
public class SaveThreadTests
{
    [Fact]
    public void Several_threads_write_the_first_save_at_once()
    {
        var g = House.Open(5); House.Enter(g, 1); string good = g.Save(); int bad = 0; string first = "";
        var field = typeof(GuestGame).Assembly.GetTypes().Single(t => t.Name == "SaveText").GetField("Known", BindingFlags.NonPublic | BindingFlags.Static)!;
        for (int round = 0; round < 300; round++)
        {
            field.FieldType.GetMethod("Clear")!.Invoke(field.GetValue(null), null); using var gate = new Barrier(6);
            var all = Enumerable.Range(0, 6).Select(_ => new Thread(() => { gate.SignalAndWait(); try { GuestGame.Load(good); } catch (Exception e) { if (Interlocked.Increment(ref bad) == 1) first = e.ToString(); } })).ToList(); all.ForEach(t => t.Start()); all.ForEach(t => t.Join());
        }
        Assert.True(bad == 0, $"{bad} of 1800 went wrong, the first: {first}");
    }
}
