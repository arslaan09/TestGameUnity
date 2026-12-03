using UnityEngine;

namespace StandingWave.Core
{
    [CreateAssetMenu(menuName = "StandingWave/WaveConfig", fileName = "WaveConfig")]
    public sealed class WaveConfig : ScriptableObject
    {
        [Min(8)] public int cells = 96;
        [Min(1f)] public float arenaSize = 48f;
        [Min(0.1f)] public float waveSpeed = 9f;
        [Min(0f)] public float damping = 0.45f;
        [Min(0.1f)] public float heightClamp = 3.5f;
        [Min(0.1f)] public float maxInjectedAmplitude = 3f;

        public WaveParams ToParams() => new WaveParams
        {
            Cells = cells,
            ArenaSize = arenaSize,
            WaveSpeed = waveSpeed,
            Damping = damping,
            HeightClamp = heightClamp,
            MaxInjectedAmplitude = maxInjectedAmplitude,
        };
    }

    public struct WaveParams
    {
        public int Cells;
        public float ArenaSize;
        public float WaveSpeed;
        public float Damping;
        public float HeightClamp;
        public float MaxInjectedAmplitude;

        public static WaveParams Default => new WaveParams
        {
            Cells = 96, ArenaSize = 48f, WaveSpeed = 9f, Damping = 0.45f,
            HeightClamp = 3.5f, MaxInjectedAmplitude = 3f,
        };
    }
}
