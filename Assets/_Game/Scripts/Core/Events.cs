using System;

namespace StandingWave.Core
{
    public enum EnemyKind { Skitter, Bulwark, Siren }

    public struct ImpactEvent { public float X, Z, Energy; }
    public struct EnemyKilled { public EnemyKind Kind; public bool Elite; public float X, Z; }
    public struct PerfectHit { public int Streak; public int Multiplier; }
    public struct MovementCleared { public int Index; }

    /// <summary>Static gameplay event bus. Systems subscribe on enable and call Clear on scene teardown.</summary>
    public static class EventBus
    {
        public static event Action<ImpactEvent> Impact;
        public static event Action<EnemyKilled> EnemyKilled;
        public static event Action<PerfectHit> PerfectHit;
        public static event Action<MovementCleared> MovementCleared;

        public static void Raise(ImpactEvent e) => Impact?.Invoke(e);
        public static void Raise(EnemyKilled e) => EnemyKilled?.Invoke(e);
        public static void Raise(PerfectHit e) => PerfectHit?.Invoke(e);
        public static void Raise(MovementCleared e) => MovementCleared?.Invoke(e);

        public static void Clear()
        {
            Impact = null; EnemyKilled = null; PerfectHit = null; MovementCleared = null;
        }
    }
}
