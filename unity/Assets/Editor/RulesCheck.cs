using System.Linq;
using UnityEngine;

/// <summary>Proves inside Unity that the 2D game's rules load and behave: run with -executeMethod RulesCheck.Run</summary>
public static class RulesCheck
{
    public static void Run()
    {
        var rng = new Casino.Core.SeededRng(7);
        var w = new Casino.Core.Economy.Wallet();
        decimal staked = 0, back = 0;
        for (int i = 0; i < 200000; i++)
        {
            var bets = new[] { Casino.Core.Roulette.RouletteBet.Red(1m) };
            var s = Casino.Core.Roulette.RouletteTable.Settle(bets, Casino.Core.Roulette.RouletteWheel.Spin(rng));
            staked += s.TotalStaked; back += s.TotalReturned;
        }
        Debug.Log($"RULESCHECK wallet {w.Balance}, slots {Casino.Core.Slots.SlotCatalog.All.Count}, roulette returns {back / staked:P2} (expected 94.74 %)");
        string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "lbc3d-check-" + System.Guid.NewGuid() + ".json");
        var store = new Casino.Core.Profiles.ProfileStore(path);
        var p = Casino.Core.Profiles.ProfileStore.CreateDefaults(); p[0].Wallet.ApplyRound(100, 37.25m); p[0].Wallet.ApplyRound(37.25m, 0); p[0].Wallet.Borrow(); p[1].CashLinkPots["wof"] = 12.5m; p[2].Name = "Quote \" and \\ ä";
        store.Save(p); store.Save(p);
        var q = store.Load(); System.IO.File.Delete(path);
        Debug.Log($"RULESCHECK saved and loaded: {q.Count} players, {q[0].Wallet.Balance}/{q[0].Wallet.Debt}/{q[0].Wallet.RoundsPlayed}, high roller {q[3].Wallet.Balance}, pot {q[1].CashLinkPots["wof"]}, name {q[2].Name}");
    }
}