namespace GameCore
{
    public enum Element
    {
        Fire,
        Water,
        Wind,
        Earth,
        Light,
        Dark,
        Electric,
        Venom
    }

    /// <summary>What the non-direct part of an element's budget turns into.</summary>
    public enum EffectType
    {
        Burn,       // Fire: fast DoT that spreads
        Poison,     // Venom: slow stacking DoT
        Slow,       // Water
        Shield,     // Earth
        CritBoost,  // Light (valued through crit chance, not on its own)
        Lifesteal,  // Dark
        Chain,      // Electric: damage jumping to nearby enemies
        MultiHit,   // Wind: extra hits on the same target
        Heal        // Priest heal conversion
    }

    /// <summary>Per-element tuning: how much of its share is direct damage, and what the rest becomes.</summary>
    public static class ElementInfo
    {
        public const int Count = 8;

        // Index = (int)Element
        private static readonly float[] DirectFractions =
        {
            0.6f, // Fire
            0.5f, // Water
            0.8f, // Wind
            0.5f, // Earth
            0.6f, // Light
            0.6f, // Dark
            0.6f, // Electric
            0.4f  // Venom
        };

        private static readonly EffectType[] Effects =
        {
            EffectType.Burn,
            EffectType.Slow,
            EffectType.MultiHit,
            EffectType.Shield,
            EffectType.CritBoost,
            EffectType.Lifesteal,
            EffectType.Chain,
            EffectType.Poison
        };

        public static float DirectFraction(Element e) => DirectFractions[(int)e];
        public static EffectType Effect(Element e) => Effects[(int)e];
    }
}
