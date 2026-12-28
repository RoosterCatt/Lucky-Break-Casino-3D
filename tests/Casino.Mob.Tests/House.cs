using Casino.Core;

namespace Casino.Mob.Tests;

/// <summary>A house with the usual staff around one table, for tests and simulated evenings.</summary>
internal static class House
{
    public static GuestGame Open(int seed, HouseTemper temper = HouseTemper.Normal, bool oneLife = false)
    {
        var g = GuestGame.New(new SeededRng(seed), temper, oneLife);
        g.AddObserver(EyeKind.Dealer, "Dealer Ann", 0.55, 0, -1, 0, "bj");
        g.AddObserver(EyeKind.PitBoss, "Mr. Hale", 0.75, 3, -4, 330);
        g.AddObserver(EyeKind.Camera, "Camera 4", 0.7, -5, -5, 45);
        g.AddObserver(EyeKind.Camera, "Camera 7", 0.7, 6, 5, 230);
        g.AddObserver(EyeKind.Camera, "Camera 9", 0.6, 20, 5, 230);
        g.AddObserver(EyeKind.Guard, "Guard One", 0.5, 8, 8, 200);
        g.AddObserver(EyeKind.Guard, "Guard Two", 0.6, -8, 8, 160);
        g.AddObserver(EyeKind.Scout, "Scout Bell", 0.7, 4, 3, 220);
        g.AddObserver(EyeKind.Waiter, "Pearl", 0.4, 2, 5, 180);
        return g;
    }

    public static MobPlayer Enter(GuestGame g, int number = 1, decimal pocket = 1000, decimal boot = 1000)
    {
        var p = g.AddPlayer(number, "Player " + number, pocket, boot);
        g.Go(number, Place.Floor);
        g.Move(number, 0, 0.6);
        return p;
    }
}
