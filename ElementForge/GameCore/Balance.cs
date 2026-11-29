using System.Collections.Generic;

namespace GameCore
{
    public enum Slot
    {
        Main,
        Sub,       // sub weapon from the player's own class
        CrossSub   // sub weapon from another class
    }

    /// <summary>
    /// Every tuning number in one place. Change these, rerun the simulator, compare.
    /// Values match the design doc unless marked TUNING (not yet in the doc).
    /// </summary>
    public static class Balance
    {
        // --- Skill budget ---
        public const float BaseBudget = 100f;

        public static float SlotTier(Slot slot) => slot switch
        {
            Slot.Main => 1.0f,
            Slot.Sub => 0.65f,
            Slot.CrossSub => 0.5f,
            _ => 1.0f
        };

        /// <summary>Stack power for 1, 2, 3 copies of an element in one skill.</summary>
        public static float StackPower(int copies) => copies switch
        {
            1 => 1.0f,
            2 => 1.7f,
            3 => 2.2f,
            _ => 1.0f
        };

        // --- Weapon weights: budget per second of casting roughly equal ---
        // coeff, cast phases (startup, active, recovery; total 1.0 / 0.7 / 0.5 s), stage 1/2/3 curve
        public static readonly WeightProfile Heavy =
            new WeightProfile(WeaponWeight.Heavy, 1.4f, new CastPhases(0.35f, 0.15f, 0.50f), 0.7f, 0.9f, 1.9f);
        public static readonly WeightProfile Medium =
            new WeightProfile(WeaponWeight.Medium, 1.0f, new CastPhases(0.25f, 0.10f, 0.35f), 0.8f, 1.0f, 1.5f);
        public static readonly WeightProfile Fast =
            new WeightProfile(WeaponWeight.Fast, 0.7f, new CastPhases(0.15f, 0.10f, 0.25f), 0.9f, 1.0f, 1.2f);

        public static WeightProfile Profile(WeaponWeight weight) => weight switch
        {
            WeaponWeight.Heavy => Heavy,
            WeaponWeight.Fast => Fast,
            _ => Medium
        };

        public static CastPhases Phases(WeaponWeight weight) => Profile(weight).Phases;
        public static IReadOnlyList<float> StageCurve(WeaponWeight weight) => Profile(weight).StageCurve;

        // --- Cancels ---
        public const float SwapCancelStartupFactor = 0.5f; // swap cancel halves the next startup
        public const float PerfectCancelBonus = 0.05f;     // +5% on the next move
        public const float PerfectCancelWindow = 0.1f;     // first 0.1 s of recovery (input timing; expected rate in the sim)

        // --- Cooldowns (TUNING) ---
        public const float BaseCooldown = 4f;
        public const float CooldownPerExtraElement = 0.5f; // 1 elem = 4s, 2 = 6s, 3 = 8s

        // --- Mitigation ---
        public const float DefenseK = 300f; // Mitigation = 1 - DEF/(DEF+K)

        // --- Crit ---
        public const float BaseCritChance = 0.05f;
        public const float CritBoostToChance = 1f / 200f; // 40 CritBoost -> +20% crit chance

        // --- Combo stages ---
        public const float ComboWindow = 1.0f;        // max gap between the end of one move and the next cast

        // --- Flow rules (combat realism) ---
        public const float FlowFastStartup = 0.7f;    // stage 3 startup when the chain contained a swap (TUNING)
        public const float FlowSlowStartup = 1.4f;    // stage 3 startup when all three casts used the same slot (TUNING)
        public const float RearHandBonus = 1.15f;     // late swap: stage 3 from the other slot than stage 2 (TUNING)
        public const float PureChainBonus = 1.2f;     // no swap, same slot x3, one element across the path
        public const float RhythmBonus = 0.10f;       // perfect timing in the final 0.2s of the window
        public const float StaggerDuration = 1.0f;    // stage 2 staggers/launches for this long
        public const float StaggerPayoffBonus = 1.2f; // stage 3 on a staggered target (TUNING)

        // --- Jump and air combos (TUNING) ---
        public const float JumpStartup = 0.15f;   // jump press -> airborne; air skills can start from then
        public const float AirHangTime = 0.6f;    // time in the air after a plain jump
        public const float AirFallTime = 0.35f;   // each air hit keeps you up until this long after it lands
        public const float AirMaxTime = 2.0f;     // longest possible air combo, from leaving the ground
        public const float AirSkillBonus = 1.2f;  // AirBonus weapons cast while airborne

        // --- Swap bonus ---
        public const float MarkDuration = 1.0f;
        public const float SwapCooldown = 0.5f;
        public const float SharedElementBonus = 0.2f;   // x(1 + 0.2 per shared element)
        public const float CrossReactionBonus = 1.5f;
        public const float NoRelationBonus = 1.1f;
        public const float SwapBonusCap = 2.0f;
        public const float SwapSubTier = 0.9f;          // Main -> Sub raises a same-class sub to this tier
        public const float SwapCrossSubTierAdd = 0.25f; // ...or adds this to a cross-class sub
        public const float SwapBorrowFraction = 0.5f;   // Sub -> Main borrows this share of the sub skill's effects

        // --- Special skills ---
        public const float SpecialBudgetMultiplier = 3.0f; // x mean budget of the 3 path skills (TUNING)
        public const float PureSpecialBonus = 1.25f;       // paths with one distinct element (TUNING)
        public const float SpecialCastTime = 1.0f;         // (TUNING)
        public const float SpecialGlowWindow = 3.0f;
        public const float SpecialCooldown = 30f;
        public const int SpecialMaxCharges = 2;
        public const int SpecialMaxUsesPerFight = 3;
        public const float GaugePerSwapCombo = 20f;        // (TUNING)
        public const float GaugePerCompletedPath = 10f;    // (TUNING)
        public const float GaugePerCharge = 100f;
        public const float SpecialBossHpCap = 0.15f;       // one special deals at most 15% of boss HP

        // --- Utility valuation rates ---
        public const float RateDamageOverTime = 0.8f;
        public const float RateChainPerTarget = 1.0f;
        public const float RateShield = 1.0f;
        public const float RateHeal = 1.0f;
        public const float RateLifesteal = 0.7f;
        public const float RateSlow = 0.8f;

        // --- Basic attack (TUNING) ---
        public const float BasicAttackCoeff = 0.3f;
        public const float BasicAttackCastFraction = 0.5f;
    }
}
