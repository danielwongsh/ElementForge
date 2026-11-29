using System;
using System.Collections.Generic;
using System.Linq;

namespace GameCore
{
    /// <summary>One step of a path recipe: slot + element, e.g. Main+Fire.</summary>
    public readonly struct PathStep : IEquatable<PathStep>
    {
        public bool IsMain { get; }
        public Element Element { get; }

        public PathStep(bool isMain, Element element)
        {
            IsMain = isMain;
            Element = element;
        }

        /// <summary>A cast skill matches if it is from this slot and contains this element.</summary>
        public bool Matches(SkillDef skill) => skill.IsMain == IsMain && skill.Elements.Count(Element) > 0;

        public bool Equals(PathStep other) => IsMain == other.IsMain && Element == other.Element;
        public override bool Equals(object obj) => obj is PathStep s && Equals(s);
        public override int GetHashCode() => (IsMain ? 100 : 0) + (int)Element;
        public override string ToString() => $"{(IsMain ? "Main" : "Sub")}+{Element}";
    }

    /// <summary>A 3-step recipe the player equips in the crafting window, e.g. Main+Fire -> Main+Fire -> Sub+Electric.</summary>
    public sealed class PathRecipe : IEquatable<PathRecipe>
    {
        public const int Length = 3;
        public IReadOnlyList<PathStep> Steps { get; }

        public PathRecipe(params PathStep[] steps)
        {
            if (steps.Length != Length) throw new ArgumentException($"A path has exactly {Length} steps.");
            Steps = steps;
        }

        public bool Matches(IReadOnlyList<SkillDef> casts) =>
            casts.Count == Length && Steps.Select((s, i) => s.Matches(casts[i])).All(m => m);

        /// <summary>All paths available to a player with these element picks: (2 slots x distinct elements)^3.</summary>
        public static IEnumerable<PathRecipe> AllFor(ElementSet picks)
        {
            var options = new List<PathStep>();
            foreach (var isMain in new[] { true, false })
                foreach (var e in picks.Distinct)
                    options.Add(new PathStep(isMain, e));

            foreach (var a in options)
                foreach (var b in options)
                    foreach (var c in options)
                        yield return new PathRecipe(a, b, c);
        }

        public bool Equals(PathRecipe other) => other != null && Steps.SequenceEqual(other.Steps);
        public override bool Equals(object obj) => Equals(obj as PathRecipe);
        public override int GetHashCode() => Steps.Aggregate(17, (h, s) => h * 31 + s.GetHashCode());
        public override string ToString() => string.Join(" -> ", Steps);
    }
}
