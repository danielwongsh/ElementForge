using System.Collections.Generic;
using System.Linq;

namespace GameCore
{
    public static class SkillGenerator
    {
        /// <summary>
        /// Budget = 100 x WeaponCoeff x SlotTier
        /// EffectValue(element) = Budget x Share x StackPower(count), split into direct damage and the element's effect.
        /// </summary>
        public static SkillDef Generate(ClassDef owner, WeaponDef weapon, Slot slot, ElementSet elements)
        {
            float budget = Balance.BaseBudget * weapon.Coeff * Balance.SlotTier(slot);
            var (direct, effects) = Split(owner, budget, elements.Counts.Select(c => (c.element, elements.Share(c.element), Balance.StackPower(c.count))));

            float cooldown = Balance.BaseCooldown * (1f + Balance.CooldownPerExtraElement * (elements.Total - 1));
            return new SkillDef(weapon, slot, elements, budget, direct, effects, Reactions.BestWithin(elements),
                                cooldown, weapon.CastTime, isSpecial: false, key: $"{weapon.Id}/{slot}/{elements}");
        }

        /// <summary>Slot for a sub weapon depends on whether it belongs to the owner's class.</summary>
        public static Slot SubSlotFor(ClassDef owner, WeaponDef sub) =>
            owner.Owns(sub) ? Slot.Sub : Slot.CrossSub;

        /// <summary>Shared split used by normal and special skills, including class affinity.</summary>
        internal static (float direct, Dictionary<EffectType, float> effects) Split(
            ClassDef owner, float budget, IEnumerable<(Element element, float share, float power)> parts)
        {
            float direct = 0f;
            var effects = new Dictionary<EffectType, float>();

            foreach (var (element, share, power) in parts)
            {
                float value = budget * share * power;
                float directPart = value * ElementInfo.DirectFraction(element);
                direct += directPart;
                AddEffect(effects, ElementInfo.Effect(element), value - directPart);
            }

            direct *= owner.DirectBias;
            owner.Passive.ModifySkillSplit(ref direct, effects);
            return (direct, effects);
        }

        internal static void AddEffect(IDictionary<EffectType, float> effects, EffectType type, float value)
        {
            if (value <= 0f) return;
            effects.TryGetValue(type, out var existing);
            effects[type] = existing + value;
        }
    }
}
