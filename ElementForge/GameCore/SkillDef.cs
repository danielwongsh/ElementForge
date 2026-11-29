using System.Collections.Generic;

namespace GameCore
{
    /// <summary>
    /// A generated skill (or special skill). Never stored per combination: created on demand.
    /// </summary>
    public sealed class SkillDef
    {
        public WeaponDef Weapon { get; }
        public Slot Slot { get; }
        public ElementSet Elements { get; }
        public float Budget { get; }
        /// <summary>Budget points spent on direct damage (after class affinity).</summary>
        public float DirectValue { get; }
        public IReadOnlyDictionary<EffectType, float> Effects { get; }
        public ReactionRule Reaction { get; }
        public float Cooldown { get; }
        public float CastTime { get; }
        public bool IsSpecial { get; }
        public string Key { get; }

        public bool IsMain => Slot == Slot.Main;
        public float ReactionBonus => Reaction.DamageBonus;

        public SkillDef(WeaponDef weapon, Slot slot, ElementSet elements, float budget, float directValue,
                        IReadOnlyDictionary<EffectType, float> effects, ReactionRule reaction,
                        float cooldown, float castTime, bool isSpecial, string key)
        {
            Weapon = weapon;
            Slot = slot;
            Elements = elements;
            Budget = budget;
            DirectValue = directValue;
            Effects = effects;
            Reaction = reaction ?? ReactionRule.None;
            Cooldown = cooldown;
            CastTime = castTime;
            IsSpecial = isSpecial;
            Key = key;
        }

        public float Effect(EffectType t) => Effects.TryGetValue(t, out var v) ? v : 0f;

        public override string ToString() => Key;
    }
}
