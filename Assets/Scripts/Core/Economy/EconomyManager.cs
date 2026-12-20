using System;

namespace Technomancer.Core
{
    public enum CreditSource
    {
        EnemyKill = 0,
        WaveCompletion = 1,
        EarlyWaveStart = 2,
        TowerSale = 3,
        Starting = 4,
    }

    public enum CreditSink
    {
        TowerConstruction = 0,
        TowerUpgrade = 1,
    }

    /// <summary>
    /// Owns the player's credits. Every change goes through validated Earn/TrySpend calls;
    /// the balance can never become negative and totals are tracked for auditing.
    /// </summary>
    public sealed class EconomyManager
    {
        public int Credits { get; private set; }
        public long TotalEarned { get; private set; }
        public long TotalSpent { get; private set; }
        public int TransactionCount { get; private set; }
        public int StartingCredits { get; }

        public event Action<int> CreditsChanged;

        public EconomyManager(int startingCredits)
        {
            if (startingCredits < 0) throw new ArgumentOutOfRangeException(nameof(startingCredits));
            StartingCredits = startingCredits;
            Credits = startingCredits;
        }

        public bool CanAfford(int amount) => amount >= 0 && Credits >= amount;

        public void Earn(int amount, CreditSource source)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount), "Cannot earn a negative amount");
            if (amount == 0) return;
            Credits = checked(Credits + amount);
            TotalEarned += amount;
            TransactionCount++;
            CreditsChanged?.Invoke(Credits);
        }

        public bool TrySpend(int amount, CreditSink sink)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount), "Cannot spend a negative amount");
            if (Credits < amount) return false;
            Credits -= amount;
            TotalSpent += amount;
            TransactionCount++;
            CreditsChanged?.Invoke(Credits);
            return true;
        }

        /// <summary>Invariant check: start + earned - spent == balance.</summary>
        public bool IsConsistent => StartingCredits + TotalEarned - TotalSpent == Credits && Credits >= 0;
    }
}
