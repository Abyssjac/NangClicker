using System;
using System.Collections.Generic;

namespace NangClicker.HexWave
{
    /// <summary>Run-local money and ownership. Reservations cannot be spent by another purchase mid-chant.</summary>
    public sealed class HexWallet
    {
        private readonly HashSet<Key_HexBuildablePP> unlocked = new HashSet<Key_HexBuildablePP>();
        private long reserved;
        public long Balance { get; private set; }
        public long Available => Balance - reserved;
        public bool Infinite { get; set; }
        public HexWallet(int initial, IEnumerable<Key_HexBuildablePP> owned)
        {
            Balance = Math.Max(0, initial);
            if (owned != null) foreach (var key in owned) if (key != Key_HexBuildablePP.None) unlocked.Add(key);
        }
        public bool IsUnlocked(Key_HexBuildablePP key) => unlocked.Contains(key);
        public void Grant(long amount) { if (amount > 0) Balance += Math.Min(amount, long.MaxValue - Balance); }
        public bool CanAfford(int price) => price >= 0 && (Infinite || Available >= price);
        public bool TryUnlock(Key_HexBuildablePP key, int price)
        {
            if (key == Key_HexBuildablePP.None || IsUnlocked(key) || !CanAfford(price)) return false;
            if (!Infinite) Balance -= price;
            unlocked.Add(key);
            return true;
        }
        public Reservation Reserve(int price)
        {
            if (!CanAfford(price)) return null;
            int held = Infinite ? 0 : price;
            reserved += held;
            return new Reservation(this, held);
        }
        public sealed class Reservation : IDisposable
        {
            private HexWallet wallet;
            private readonly int held;
            internal Reservation(HexWallet wallet, int held) { this.wallet = wallet; this.held = held; }
            public bool Commit()
            {
                if (wallet == null) return false;
                wallet.Balance -= held;
                Dispose();
                return true;
            }
            public void Dispose()
            {
                if (wallet == null) return;
                wallet.reserved -= held;
                wallet = null;
            }
        }
    }
}
