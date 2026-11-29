using System.Collections.Generic;

namespace GameCore
{
    public enum ReactionCategory
    {
        None,
        Amplify,  // x1.4–1.5, burst only
        Area,     // x1.2–1.4, hits multiple targets
        Debuff,   // x1.2–1.3, weakens the enemy
        Control,  // x1.1–1.2, crowd control
        Sustain   // x1.0, heal or shield
    }

    public sealed class ReactionRule
    {
        public Element A { get; }
        public Element B { get; }
        public string Name { get; }
        public ReactionCategory Category { get; }
        public float DamageBonus { get; }
        public string Effect { get; }

        public ReactionRule(Element a, Element b, string name, ReactionCategory category, float damageBonus, string effect)
        {
            A = a;
            B = b;
            Name = name;
            Category = category;
            DamageBonus = damageBonus;
            Effect = effect;
        }

        public static readonly ReactionRule None =
            new ReactionRule(Element.Fire, Element.Fire, "None", ReactionCategory.None, 1f, "");
    }

    /// <summary>Full 8x8 reaction table (28 pairs) from the design doc.</summary>
    public static class Reactions
    {
        private static readonly Dictionary<(Element, Element), ReactionRule> Table =
            new Dictionary<(Element, Element), ReactionRule>();

        public static IEnumerable<ReactionRule> All => Table.Values;

        static Reactions()
        {
            const Element F = Element.Fire, Wa = Element.Water, Wi = Element.Wind, E = Element.Earth,
                          L = Element.Light, D = Element.Dark, El = Element.Electric, V = Element.Venom;
            const ReactionCategory Amp = ReactionCategory.Amplify, Area = ReactionCategory.Area,
                                   Deb = ReactionCategory.Debuff, Ctl = ReactionCategory.Control,
                                   Sus = ReactionCategory.Sustain;

            Add(F, Wa, "Steam", Ctl, 1.2f, "Blinding cloud, enemies miss");
            Add(F, Wi, "Firestorm", Area, 1.4f, "Burn spreads");
            Add(F, E, "Magma", Area, 1.3f, "Lava pool zone");
            Add(F, L, "Solar Flare", Area, 1.3f, "Blinding burst");
            Add(F, D, "Hellfire", Deb, 1.3f, "Burn ignores shields");
            Add(F, El, "Overload", Amp, 1.5f, "Explosion, knockback");
            Add(F, V, "Toxic Blast", Amp, 1.5f, "Detonates poison stacks");
            Add(Wa, Wi, "Blizzard", Ctl, 1.1f, "Brief freeze");
            Add(Wa, E, "Mire", Ctl, 1.1f, "Root");
            Add(Wa, L, "Holy Water", Sus, 1.0f, "Heals allies, cleanses");
            Add(Wa, D, "Abyss", Ctl, 1.1f, "Vortex pull");
            Add(Wa, El, "Conductive", Area, 1.4f, "Chain range x2");
            Add(Wa, V, "Contaminate", Area, 1.2f, "Poison spreads to wet enemies");
            Add(Wi, E, "Sandstorm", Deb, 1.2f, "Blind, armour shred");
            Add(Wi, L, "Radiant Gale", Sus, 1.1f, "Piercing shots, ally speed boost");
            Add(Wi, D, "Shadow Step", Deb, 1.2f, "Dash leaves lifesteal marks");
            Add(Wi, El, "Thunderstorm", Area, 1.4f, "Random strikes in an area");
            Add(Wi, V, "Poison Cloud", Area, 1.3f, "Lingering poison area");
            Add(E, L, "Bastion", Sus, 1.0f, "Large ally shield");
            Add(E, D, "Gravity Well", Ctl, 1.1f, "Heavy slow and pull");
            Add(E, El, "Magnetise", Ctl, 1.2f, "Pulls enemies together");
            Add(E, V, "Corrosion", Deb, 1.2f, "DEF shred");
            Add(L, D, "Eclipse", Amp, 1.5f, "Ignores defence");
            Add(L, El, "Judgment", Amp, 1.4f, "Smites the highest-HP enemy, stun");
            Add(L, V, "Purify", Sus, 1.0f, "Converts poison into healing");
            Add(D, El, "Void Shock", Ctl, 1.2f, "Silences enemy skills");
            Add(D, V, "Plague", Deb, 1.3f, "Spreads on death, heal reduction");
            Add(El, V, "Neurotoxin", Ctl, 1.2f, "Stun lengthens with poison stacks");
        }

        private static void Add(Element a, Element b, string name, ReactionCategory cat, float bonus, string effect)
        {
            Table[Key(a, b)] = new ReactionRule(a, b, name, cat, bonus, effect);
        }

        private static (Element, Element) Key(Element a, Element b) => a <= b ? (a, b) : (b, a);

        public static ReactionRule Find(Element a, Element b)
        {
            if (a == b) return null;
            return Table.TryGetValue(Key(a, b), out var rule) ? rule : null;
        }

        /// <summary>Best reaction between distinct elements inside one skill (highest bonus).</summary>
        public static ReactionRule BestWithin(ElementSet set) => BestBetween(set, set);

        /// <summary>Best reaction between any element of A and any element of B (highest bonus). None if no pair reacts.</summary>
        public static ReactionRule BestBetween(ElementSet a, ElementSet b)
        {
            ReactionRule best = ReactionRule.None;
            foreach (var x in a.Distinct)
                foreach (var y in b.Distinct)
                {
                    var r = Find(x, y);
                    if (r != null && (best == ReactionRule.None || r.DamageBonus > best.DamageBonus)) best = r;
                }
            return best;
        }
    }
}
