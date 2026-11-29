using System.Linq;

namespace GameCore
{
    /// <summary>Build tags shown in the crafting window so players see a direction.</summary>
    public enum BuildDirection
    {
        Rhythm,     // pure element, consistent, no swaps
        CrossBurst, // heavy main, late swaps, big finishers and specials
        Weaver,     // triple element, many swap cancels, highest ceiling
        Warden,     // Earth/Water/Light, early swaps, survival and control
        Hybrid      // mixed element on a medium/fast main: no single strength yet
    }

    public static class BuildDirections
    {
        /// <summary>
        /// First match wins: Warden (Priest, or 2+ of Earth/Water/Light), Rhythm (one element),
        /// Weaver (three elements), Cross burst (heavy main), else Hybrid.
        /// </summary>
        public static BuildDirection Classify(ClassDef owner, WeaponDef main, ElementSet picks)
        {
            int defensive = picks.Distinct.Count(e => e == Element.Earth || e == Element.Water || e == Element.Light);
            int distinct = picks.Distinct.Count();

            if (owner.Passive.DirectionOverride is BuildDirection fixedDirection) return fixedDirection;
            if (defensive >= 2) return BuildDirection.Warden;
            if (distinct == 1) return BuildDirection.Rhythm;
            if (distinct == 3) return BuildDirection.Weaver;
            if (main.Weight == WeaponWeight.Heavy) return BuildDirection.CrossBurst;
            return BuildDirection.Hybrid;
        }
    }
}
