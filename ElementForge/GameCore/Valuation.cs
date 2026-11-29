using System;

namespace GameCore
{
    /// <summary>A test fight. Utility is worth different amounts in each.</summary>
    public sealed class Scenario
    {
        public string Name { get; }
        public float TargetDef { get; }
        public bool Staggerable { get; }
        public int Targets { get; }
        /// <summary>Enemies hit by an AoE weapon or an Area reaction (all Targets when both apply).</summary>
        public int AoEHits { get; }
        /// <summary>Extra targets reached by Chain effects.</summary>
        public int ChainExtraTargets { get; }
        /// <summary>How much defensive utility (shield, heal, lifesteal, slow) counts here.</summary>
        public float DefensiveWeight { get; }
        public float BossHp { get; }
        /// <summary>Seconds between telegraphed ground attacks (0 = none). Airborne players dodge them.</summary>
        public float GroundAttackInterval { get; }
        /// <summary>Time of the first ground attack.</summary>
        public float GroundAttackFirst { get; }
        /// <summary>Seconds a player hit by a ground attack is knocked down (combo lost).</summary>
        public float KnockdownTime { get; }

        public bool HasGroundAttacks => GroundAttackInterval > 0f;

        public Scenario(string name, float targetDef, bool staggerable, int targets, int aoeHits,
                        int chainExtraTargets, float defensiveWeight, float bossHp = 0f,
                        float groundAttackInterval = 0f, float groundAttackFirst = 0f, float knockdownTime = 0f)
        {
            Name = name;
            TargetDef = targetDef;
            Staggerable = staggerable;
            Targets = targets;
            AoEHits = aoeHits;
            ChainExtraTargets = chainExtraTargets;
            DefensiveWeight = defensiveWeight;
            BossHp = bossHp;
            GroundAttackInterval = groundAttackInterval;
            GroundAttackFirst = groundAttackFirst;
            KnockdownTime = knockdownTime;
        }

        /// <summary>First ground attack at or after <paramref name="t"/>; +infinity if the scenario has none.</summary>
        public float NextGroundAttack(float t)
        {
            if (!HasGroundAttacks) return float.PositiveInfinity;
            if (t <= GroundAttackFirst) return GroundAttackFirst;
            return GroundAttackFirst + (float)Math.Ceiling((t - GroundAttackFirst) / GroundAttackInterval) * GroundAttackInterval;
        }

        // TUNING: scenario parameters are not in the design doc yet.
        public static readonly Scenario Boss = new Scenario("Boss", 150f, staggerable: false, targets: 1, aoeHits: 1,
            chainExtraTargets: 0, defensiveWeight: 0.25f, bossHp: 20000f,
            groundAttackInterval: 10f, groundAttackFirst: 6f, knockdownTime: 1.5f);
        public static readonly Scenario Pack = new Scenario("Pack", 50f, staggerable: true, targets: 5, aoeHits: 3,
            chainExtraTargets: 2, defensiveWeight: 0.5f);
        public static readonly Scenario Survival = new Scenario("Survival", 100f, staggerable: true, targets: 1, aoeHits: 1,
            chainExtraTargets: 0, defensiveWeight: 1.0f);

        public static readonly Scenario[] All = { Boss, Pack, Survival };
    }

    /// <summary>
    /// TotalValue = Damage + sum(Utility x Rate), with targets and defensive weight set by the scenario.
    /// </summary>
    public static class Valuation
    {
        public static float Value(HitResult hit, Scenario scenario)
        {
            bool areaReaction = hit.ReactionCategory == ReactionCategory.Area;
            int hits = hit.WeaponIsAoE && areaReaction ? scenario.Targets
                     : hit.WeaponIsAoE || areaReaction ? scenario.AoEHits
                     : 1;

            float damage = (hit.Direct + hit.MultiHit) * hits
                         + hit.DamageOverTime * Balance.RateDamageOverTime * hits
                         + hit.Chain * Balance.RateChainPerTarget * scenario.ChainExtraTargets;

            float defensive = hit.Shield * Balance.RateShield
                            + hit.Heal * Balance.RateHeal
                            + hit.Lifesteal * Balance.RateLifesteal
                            + hit.Slow * Balance.RateSlow;

            return damage + defensive * scenario.DefensiveWeight;
        }
    }
}
