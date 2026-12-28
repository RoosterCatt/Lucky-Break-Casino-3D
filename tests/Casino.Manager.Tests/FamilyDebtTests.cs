using Casino.Core;
using Casino.Mob;
using System.Globalization;
using System.Text.Json;

namespace Casino.Manager.Tests;

/// <summary>Debts given to the family (FamilyHouse.CollectDebts): how often the money comes, how much, and that the book is right.</summary>
public class FamilyDebtTests
{
    private const int Count = 1500;
    private static FloorPlan Plan => FloorPlan.FromWorldJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "world.json")));

    /// <summary>A house with many people who owe $1,000 each. Everybody whose file number is even was given to the family.</summary>
    private static ManagerGame House()
    {
        var flat = JsonSerializer.Deserialize<Dictionary<string, string>>(ManagerGame.New(Plan, new SeededRng(3), Difficulty.Normal, true).Save())!;
        foreach (string k in flat.Keys.Where(k => k.StartsWith(".Debtors")).ToList()) flat.Remove(k);
        flat[".Debtors"] = Count.ToString();
        for (int i = 0; i < Count; i++) { string p = ".Debtors." + i + "."; flat[".Debtors." + i] = flat[p + "Heard"] = flat[p + "Last"] = flat[p + "Archetype"] = ""; flat[p + "Id"] = (100000 + i).ToString(); flat[p + "Name"] = "Guest " + i; flat[p + "Amount"] = "1000"; flat[p + "SinceDay"] = "1"; flat[p + "WithFamily"] = i % 2 == 0 ? "True" : "False"; }
        return ManagerGame.Load(JsonSerializer.Serialize(flat), Plan);
    }
    private static FamilyGame Family(ManagerGame g, int skill)
    {
        var f = FamilyGame.New(new SeededRng(3), new Lbc.FamilyHouse(g), fromChair: true);
        foreach (var p in f.People) typeof(Soldier).GetProperty("Skill")!.SetValue(p, skill);
        return f;
    }

    [Theory]
    [InlineData(1, .52)]
    [InlineData(3, .66)]
    [InlineData(5, .80)]
    public void TheMoneyComesAsOftenAsItShould(int skill, double all)
    {
        int paid = 0, part = 0, gone = 0, n = 0; decimal least = 1000, most = 0;
        for (int day = 0; day < 4; day++)
        {
            var g = House(); if (day > 0) { var flat = JsonSerializer.Deserialize<Dictionary<string, string>>(g.Save())!; flat[".Day"] = (1 + day).ToString(); g = ManagerGame.Load(JsonSerializer.Serialize(flat), Plan); }
            var f = Family(g, skill); Assert.Equal(skill, f.People.Max(p => p.Skill)); Assert.Equal(Count, g.Debts.Count);
            decimal safe = g.Finance.Cash, owed = g.Debts.Sum(d => d.Amount), came = 0; int told = Lbc.FamilyHouse.CollectDebts(g, f).Count; Assert.Equal(Count / 2, told);
            for (int i = 0; i < Count; i++)
            {
                var d = g.FindDebt(100000 + i); if (i % 2 == 1) { Assert.Equal(1000, d!.Amount); continue; } n++;
                if (d is null) continue;
                Assert.False(d.File.WithFamily); part++; decimal p = 1000 - d.Amount; came += p; least = Math.Min(least, p); most = Math.Max(most, p); Assert.Equal(p, d.File.PaidBack);
            }
            decimal full = g.Finance.Cash - safe - came; Assert.Equal(0, full % 1000); paid += (int)(full / 1000);
        }
        gone = n - paid - part; double off = 4 * Math.Sqrt(.25 / n); // four times the usual spread
        Assert.InRange(paid / (double)n, all - off, all + off); Assert.InRange(gone / (double)n, .15 - off, .15 + off); Assert.InRange(part / (double)n, .85 - all - off, .85 - all + off);
        Assert.InRange(least, 300, 330); Assert.InRange(most, 670, 700);
    }

    [Fact]
    public void ALoadedHouseTellsTheSameStory()
    {
        var g = House(); string text = g.Save(); var a = Lbc.FamilyHouse.CollectDebts(g, Family(g, 3)); Assert.Equal(Count / 2, a.Count); var h = ManagerGame.Load(text, Plan); Assert.Equal(a, Lbc.FamilyHouse.CollectDebts(h, Family(h, 3)));
        Assert.Equal(g.Finance.Cash, h.Finance.Cash); Assert.Empty(Lbc.FamilyHouse.CollectDebts(h, Family(h, 3))); // nothing is asked for twice
    }
}
