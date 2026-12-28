using System;

namespace Casino.Net
{
    /// <summary>The commands of ManagerGame, same names. Which fields count is in docs\net-api.md.</summary>
    public enum OwnerOp { OpenDoors, StartNextDay, BuyGame, SellGame, UpgradeGame, RepairGame, SetLimits, SetHouseRule, Hire, Fire, Train, Raise, AssignDealer, StartCampaign, BuyUpgrade, SetCreditPolicy, Borrow, Repay, Decide, Arrived, SetSpeed,
        // the second version of the rules
        StartSecondVersion, OrderGame, OrderGood, BuildGame, BuildGood, Place, PickUp, Sell, Paint, PayBill, PayAllBills, SetAutoPay, SetWinCover, AnswerMessage, ReadMessage, Seen, SetClubCard, DealWithDebtor, AskAround, PutOnBlackList, TakeOffBlackList, SendAway, SetHouseName, SetSecondName, SetHighLimitRoom }

    /// <summary>One wish of an owner. Only plain values with limits travel; the binding turns them into a call.</summary>
    public sealed class OwnerCommand
    {
        public OwnerOp Op; public string Plot = ""; public int Id, Choice; public decimal Amount, Most;
        /// <summary>The name of a good, or a text the owner wrote.</summary>
        public string Text = "";
        /// <summary>Weeks and vouchers of a campaign.</summary>
        public int Units, Size;
        /// <summary>A place on the floor in metres and degrees. Travels in whole millimetres and tenths of a degree: Round() first, so that the look-ahead of the sender asks about the same place.</summary>
        public double X, Z, Yaw;
        public const double Farthest = 200;
        public void Round() { X = Math.Round(X, 3); Z = Math.Round(Z, 3); Yaw = Math.Round((Yaw % 360 + 360) % 360, 1) % 360; }
        internal void Io(Pack p) { p.Enum(ref Op, (int)OwnerOp.SetHighLimitRoom); p.Str(ref Plot, NetRules.PlaceLength); p.Int(ref Id, 0, int.MaxValue); p.Int(ref Choice, 0, 65535); p.Money(ref Amount); p.Money(ref Most);
            p.Str(ref Text, NetRules.PlaceLength); p.Int(ref Units, 0, 255); p.Int(ref Size, 0, 255); Metres(p, ref X); Metres(p, ref Z); if (p.Writing) Round(); int turn = p.Writing ? Whole(Yaw * 10) : 0; p.Int(ref turn, 0, 3599); Yaw = turn / 10.0;
        }
        private static int Whole(double v) => double.IsNaN(v) || Math.Abs(v) > 1e6 ? int.MinValue : (int)Math.Round(v);
        private static void Metres(Pack p, ref double v) { const int most = (int)(Farthest * 1000); int mm = p.Writing ? Whole(v * 1000) : 0; p.Int(ref mm, -most, most); v = mm / 1000.0; }
    }

    /// <summary>To be written around ManagerGame in a later order. Called on the host only, inside NetHost.Pump.</summary>
    public interface IOwnerGame
    {
        /// <summary>Carries out a command of a player who is an owner. The message is shown to that player.</summary>
        (bool ok, string message) Run(int player, OwnerCommand command);
        /// <summary>The whole casino as data, up to 4 MB (sent in parts to an owner who joins).</summary>
        byte[] Snapshot();
        /// <summary>What changed since the last call, or null. Called at most <see cref="NetHost.OwnerRate"/> times a second. Up to 48 KB.</summary>
        byte[]? Changes();
    }

    /// <summary>The answer to a command, and for the others: who decided what.</summary>
    public sealed class OwnerAnswer
    {
        public int Player; public OwnerCommand Command = new OwnerCommand(); public bool Ok; public string Message = "";
        internal void Io(Pack p) { p.Int(ref Player, 1, 255); Command.Io(p); p.Bool(ref Ok); p.Str(ref Message, 300); }
    }
}
