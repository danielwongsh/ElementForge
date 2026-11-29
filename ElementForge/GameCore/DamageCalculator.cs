using System;

namespace GameCore
{
    public struct AttackerStats
    {
        public float Atk;
        public float BonusCritChance;
        public float BonusCritDamage;
        /// <summary>0..1, used by Barbarian rage.</summary>
        public float MissingHpFraction;
    }

    /// <summary>
    /// One hit broken down by kind, before scenario valuation.
    /// Damage kinds are already mitigated; defensive kinds are in budget points x ATK/100.
    /// </summary>
    public struct HitResult
    {
        public float Direct;
        public float MultiHit;
        public float DamageOverTime;
        public float Chain;      // damage to each extra target
        public float Shield;
        public float Heal;
        public float Lifesteal;
        public float Slow;
        public ReactionCategory ReactionCategory;
        public bool WeaponIsAoE;

        /// <summary>Damage dealt to the main target.</summary>
        public float TargetDamage => Direct + MultiHit + DamageOverTime;
    }

    /// <summary>
    /// Damage = ATK x (DirectValue/100) x StageMult x ReactionBonus x ClassModifier x SwapBonus x Mitigation x Crit
    /// (Budget and StackPower are already folded into DirectValue by the generator.)
    /// </summary>
    public static class DamageCalculator
    {
        public static float Mitigation(float def) => 1f - def / (def + Balance.DefenseK);

        public static HitResult Compute(SkillDef skill, ClassDef owner, AttackerStats attacker, float targetDef,
                                        CastOutcome combo, Random rng = null)
        {
            float atkScale = attacker.Atk / 100f;
            float mitigation = Mitigation(targetDef);
            float classMod = owner.DamageMultiplier(attacker);
            float comboMult = skill.IsSpecial ? 1f : combo.TotalMultiplier;

            // Effects, including borrowed ones (Sub -> Main swap)
            float Effect(EffectType t)
            {
                float v = skill.Effect(t) * comboMult;
                if (combo.Borrowed != null) v += combo.Borrowed.Effect(t) * combo.BorrowFraction;
                return v;
            }

            float critMult = owner.CritMultiplier(attacker, Effect(EffectType.CritBoost) * Balance.CritBoostToChance, rng);

            float damageScale = atkScale * classMod * mitigation;

            return new HitResult
            {
                Direct = damageScale * skill.DirectValue * skill.ReactionBonus * comboMult * critMult,
                MultiHit = damageScale * Effect(EffectType.MultiHit) * critMult,
                DamageOverTime = damageScale * (Effect(EffectType.Burn) + Effect(EffectType.Poison)), // DoT never crits
                Chain = damageScale * Effect(EffectType.Chain),
                Shield = atkScale * Effect(EffectType.Shield),
                Heal = atkScale * Effect(EffectType.Heal),
                Lifesteal = atkScale * Effect(EffectType.Lifesteal),
                Slow = atkScale * Effect(EffectType.Slow),
                ReactionCategory = skill.Reaction.Category,
                WeaponIsAoE = skill.Weapon.IsAoE
            };
        }

        public static float BasicAttack(WeaponDef weapon, ClassDef owner, AttackerStats attacker, float targetDef)
        {
            float critMult = owner.CritMultiplier(attacker);
            float classMod = owner.DamageMultiplier(attacker);
            return attacker.Atk * Balance.BasicAttackCoeff * weapon.Coeff * classMod * Mitigation(targetDef) * critMult;
        }
    }
}
