using StudioClock.Data;

namespace StudioClock.Audio
{
    /// <summary>Classic adult-male formant triple for one vowel.</summary>
    public readonly struct FormantTarget
    {
        public FormantTarget(float f1Hz, float f2Hz, float f3Hz)
        {
            F1Hz = f1Hz;
            F2Hz = f2Hz;
            F3Hz = f3Hz;
        }

        public float F1Hz { get; }
        public float F2Hz { get; }
        public float F3Hz { get; }
    }

    /// <summary>
    /// Shared speech acoustics. One table keeps every character consistent; profiles only scale it.
    /// </summary>
    public static class VowelFormantTable
    {
        public const float F1Q = 7f;
        public const float F2Q = 11f;
        public const float F3Q = 14f;
        public const float F1Gain = 1f;
        public const float F2Gain = 0.5f;
        public const float F3Gain = 0.28f;

        public static FormantTarget Get(MumbleVowel vowel)
        {
            return vowel switch
            {
                MumbleVowel.A => new FormantTarget(730f, 1090f, 2440f),
                MumbleVowel.E => new FormantTarget(530f, 1840f, 2480f),
                MumbleVowel.EE => new FormantTarget(270f, 2290f, 3010f),
                MumbleVowel.O => new FormantTarget(570f, 840f, 2410f),
                MumbleVowel.OO => new FormantTarget(300f, 870f, 2240f),
                _ => new FormantTarget(640f, 1190f, 2390f)
            };
        }
    }
}
