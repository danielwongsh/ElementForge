using System.Collections.Generic;

namespace GameCore
{
    /// <summary>
    /// A class's unique rule. Generic code (damage, skill generation, build tags) calls these hooks
    /// and never checks which class it is dealing with. New class mechanic = new subclass.
    /// </summary>
    public abstract class ClassPassive
    {
        /// <summary>A class with no special rule.</summary>
        public static readonly ClassPassive None = new NoPassive();

        /// <summary>Multiplier on all damage the class deals (skills and basic attacks).</summary>
        public virtual float DamageMultiplier(AttackerStats attacker) => 1f;

        /// <summary>Adjusts a generated skill after the direct/effect split and class affinity.</summary>
        public virtual void ModifySkillSplit(ref float direct, IDictionary<EffectType, float> effects) { }

        /// <summary>Build direction this class always shows, or null to classify by weapon and elements.</summary>
        public virtual BuildDirection? DirectionOverride => null;

        private sealed class NoPassive : ClassPassive { }
    }

    /// <summary>Barbarian: Damage x (1 + Factor x missing HP fraction).</summary>
    public sealed class RagePassive : ClassPassive
    {
        public float Factor { get; }

        public RagePassive(float factor) => Factor = factor;

        public override float DamageMultiplier(AttackerStats attacker) =>
            1f + Factor * attacker.MissingHpFraction;
    }

    /// <summary>Priest: converts a share of each skill's direct damage into healing. Always a Warden.</summary>
    public sealed class HealConversionPassive : ClassPassive
    {
        public float Fraction { get; }

        public HealConversionPassive(float fraction) => Fraction = fraction;

        public override void ModifySkillSplit(ref float direct, IDictionary<EffectType, float> effects)
        {
            float healed = direct * Fraction;
            direct -= healed;
            SkillGenerator.AddEffect(effects, EffectType.Heal, healed);
        }

        public override BuildDirection? DirectionOverride => BuildDirection.Warden;
    }
}
