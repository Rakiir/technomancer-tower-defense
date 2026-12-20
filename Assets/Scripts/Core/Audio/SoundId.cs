namespace Technomancer.Core
{
    public enum SoundId
    {
        Railgun = 0,
        MachineGun = 1,
        Burst = 2,
        Thumper = 3,
        Laser = 4,
        Sniper = 5,
        EnemyDestroyed = 6,
        TowerBuilt = 7,
        TowerUpgraded = 8,
        EnemyEscaped = 9,
        WaveStart = 10,
        GameOver = 11,
        UiClick = 12,
        TowerSold = 13,
        Invalid = 14,
        Explosion = 15,
        WaveComplete = 16,
    }

    public static class SoundInfo
    {
        public const int Count = 17;

        public static SoundId ForTower(TowerType t)
        {
            switch (t)
            {
                case TowerType.Railgun: return SoundId.Railgun;
                case TowerType.MachineGun: return SoundId.MachineGun;
                case TowerType.Burst: return SoundId.Burst;
                case TowerType.Thumper: return SoundId.Thumper;
                case TowerType.Laser: return SoundId.Laser;
                default: return SoundId.Sniper;
            }
        }

        /// <summary>Minimum seconds between two plays of the same sound (prevents clutter).</summary>
        public static float MinInterval(SoundId id)
        {
            switch (id)
            {
                case SoundId.MachineGun: return 0.07f;
                case SoundId.EnemyDestroyed: return 0.05f;
                case SoundId.Explosion: return 0.08f;
                case SoundId.Burst: return 0.06f;
                case SoundId.Sniper: return 0.06f;
                case SoundId.Thumper: return 0.12f;
                case SoundId.UiClick: return 0.03f;
                default: return 0.04f;
            }
        }

        /// <summary>Maximum simultaneous voices of the same sound.</summary>
        public static int MaxVoices(SoundId id)
        {
            switch (id)
            {
                case SoundId.MachineGun: return 3;
                case SoundId.EnemyDestroyed: return 4;
                case SoundId.Explosion: return 3;
                case SoundId.GameOver:
                case SoundId.WaveStart:
                case SoundId.WaveComplete: return 1;
                default: return 2;
            }
        }

        public static float Volume(SoundId id)
        {
            switch (id)
            {
                case SoundId.MachineGun: return 0.35f;
                case SoundId.EnemyDestroyed: return 0.5f;
                case SoundId.UiClick: return 0.45f;
                case SoundId.Laser: return 0.55f;
                case SoundId.Thumper: return 0.7f;
                default: return 0.75f;
            }
        }
    }
}
