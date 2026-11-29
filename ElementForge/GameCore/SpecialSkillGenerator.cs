using System.Collections.Generic;
using System.Linq;

namespace GameCore
{
    /// <summary>
    /// Builds a path's special skill from the 3 skills actually cast:
    /// shape = stage-3 weapon, effects = path elements weighted by how often they appear,
    /// reaction = best reaction between each step and the next.
    /// </summary>
    public static class SpecialSkillGenerator
    {
        public static SkillDef Generate(ClassDef owner, IReadOnlyList<SkillDef> path)
        {
            var finisher = path[path.Count - 1];

            var counts = new Dictionary<Element, int>();
            foreach (var skill in path)
                foreach (var (element, count) in skill.Elements.Counts)
                {
                    counts.TryGetValue(element, out var c);
                    counts[element] = c + count;
                }
            int total = counts.Values.Sum();

            float budget = Balance.SpecialBudgetMultiplier * path.Average(s => s.Budget);
            if (counts.Count == 1) budget *= Balance.PureSpecialBonus;

            var (direct, effects) = SkillGenerator.Split(owner, budget,
                counts.Select(kv => (kv.Key, (float)kv.Value / total, 1f)));

            var reaction = ReactionRule.None;
            for (int i = 0; i + 1 < path.Count; i++)
            {
                var r = Reactions.BestBetween(path[i].Elements, path[i + 1].Elements);
                if (r.DamageBonus > reaction.DamageBonus) reaction = r;
            }

            var key = "Special[" + string.Join(" > ", path.Select(s => $"{(s.IsMain ? "M" : "S")}:{s.Elements}")) + "]";
            var allElements = new ElementSet(counts.Keys.Take(ElementSet.MaxElements));

            return new SkillDef(finisher.Weapon, finisher.Slot, allElements, budget, direct, effects, reaction,
                                Balance.SpecialCooldown, Balance.SpecialCastTime, isSpecial: true, key: key);
        }
    }
}
