namespace Technomancer.Core
{
    public enum TowerType
    {
        Railgun = 0,
        MachineGun = 1,
        Burst = 2,
        Thumper = 3,
        Laser = 4,
        Sniper = 5,
    }

    public enum EnemyType
    {
        Standard = 0,
        Scout = 1,
        Tank = 2,
        Armored = 3,
    }

    public enum AttackMode
    {
        /// <summary>Fires projectiles (single shots or bursts).</summary>
        Projectile = 0,
        /// <summary>Radial area pulse centred on the tower.</summary>
        Pulse = 1,
        /// <summary>Sustained piercing beam.</summary>
        Beam = 2,
    }

    public enum Specialization
    {
        None = 0,
        PathA = 1,
        PathB = 2,
    }

    public enum TargetPriority
    {
        First = 0,
        Last = 1,
        Strongest = 2,
        Weakest = 3,
        Closest = 4,
    }

    public static class EnumMeta
    {
        public const int TowerTypeCount = 6;
        public const int EnemyTypeCount = 4;
        public const int TargetPriorityCount = 5;

        public static string PriorityName(TargetPriority p)
        {
            switch (p)
            {
                case TargetPriority.First: return "First";
                case TargetPriority.Last: return "Last";
                case TargetPriority.Strongest: return "Strongest";
                case TargetPriority.Weakest: return "Weakest";
                default: return "Closest";
            }
        }
    }
}
