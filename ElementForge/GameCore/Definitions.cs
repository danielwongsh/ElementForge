using System;
using System.Collections.Generic;
using System.Linq;

namespace GameCore
{
    public enum WeaponWeight
    {
        Heavy,
        Medium,
        Fast
    }

    /// <summary>Whether a weapon's skills can be cast while airborne (after a jump).</summary>
    public enum AirUse
    {
        /// <summary>Ground only.</summary>
        None,
        /// <summary>Usable in the air at normal damage.</summary>
        Air,
        /// <summary>Usable in the air and hits harder there (dives, aerial flurries).</summary>
        AirBonus
    }

    /// <summary>Startup (pre-cast), active (the hit) and recovery (post-cast), in seconds.</summary>
    public readonly struct CastPhases
    {
        public float Startup { get; }
        public float Active { get; }
        public float Recovery { get; }
        public float Total => Startup + Active + Recovery;

        public CastPhases(float startup, float active, float recovery)
        {
            Startup = startup;
            Active = active;
            Recovery = recovery;
        }
    }

    /// <summary>Everything that follows from a weapon's weight: budget coefficient, cast phases, stage curve.</summary>
    public sealed class WeightProfile
    {
        public WeaponWeight Weight { get; }
        public float Coeff { get; }
        public CastPhases Phases { get; }
        /// <summary>Stage 1/2/3 multipliers.</summary>
        public IReadOnlyList<float> StageCurve { get; }

        public WeightProfile(WeaponWeight weight, float coeff, CastPhases phases, params float[] stageCurve)
        {
            if (stageCurve.Length != 3) throw new ArgumentException("Stage curve needs 3 values.", nameof(stageCurve));
            Weight = weight;
            Coeff = coeff;
            Phases = phases;
            StageCurve = Array.AsReadOnly(stageCurve);
        }

        public float StageMultiplier(int stage) => StageCurve[stage - 1];

        public override string ToString() => Weight.ToString();
    }

    public sealed class WeaponDef
    {
        public string Id { get; }
        public string ClassId { get; }
        public WeightProfile Profile { get; }
        /// <summary>Per-weapon fine-tune on top of the weight class, set from simulator results.</summary>
        public float FineTune { get; }
        public string Shape { get; }
        /// <summary>Hits several enemies (arc, spin, circle, zone...).</summary>
        public bool IsAoE { get; }
        public bool IsSummon { get; }
        public AirUse Air { get; }

        public WeaponDef(string id, string classId, WeaponWeight weight, string shape,
                         bool isAoE = false, bool isSummon = false, float fineTune = 1f, AirUse air = AirUse.None)
        {
            Id = id;
            ClassId = classId;
            Profile = Balance.Profile(weight);
            Shape = shape;
            IsAoE = isAoE;
            IsSummon = isSummon;
            FineTune = fineTune;
            Air = air;
        }

        public bool CanUseInAir => Air != AirUse.None;
        public bool HasAirBonus => Air == AirUse.AirBonus;
        public WeaponWeight Weight => Profile.Weight;
        public float Coeff => FineTune * Profile.Coeff;
        public CastPhases Phases => Profile.Phases;

        /// <summary>Seconds per skill cast without cancels (startup + active + recovery).</summary>
        public float CastTime => Phases.Total;

        public override string ToString() => Id;
    }

    public sealed class ClassDef
    {
        public string Id { get; }
        public float CritChance { get; }
        public float CritDamage { get; }
        /// <summary>Multiplier on the direct-damage part of the budget (class affinity).</summary>
        public float DirectBias { get; }
        /// <summary>The class's unique rule (rage, heal conversion...).</summary>
        public ClassPassive Passive { get; }
        public IReadOnlyList<WeaponDef> Weapons { get; }

        public ClassDef(string id, float critChance, float critDamage, IReadOnlyList<WeaponDef> weapons,
                        ClassPassive passive = null, float directBias = 1f)
        {
            if (weapons.Any(w => w.ClassId != id))
                throw new ArgumentException($"Every weapon of {id} must have ClassId {id}.", nameof(weapons));
            Id = id;
            CritChance = critChance;
            CritDamage = critDamage;
            DirectBias = directBias;
            Passive = passive ?? ClassPassive.None;
            Weapons = weapons;
        }

        /// <summary>True for this class's own weapons (Sub slot); false for another class's (CrossSub).</summary>
        public bool Owns(WeaponDef weapon) => weapon.ClassId == Id;

        public float DamageMultiplier(AttackerStats attacker) => Passive.DamageMultiplier(attacker);

        /// <summary>Crit multiplier: expected value when rng is null (simulator), rolled otherwise (game).</summary>
        public float CritMultiplier(AttackerStats attacker, float extraChance = 0f, Random rng = null)
        {
            float chance = Balance.BaseCritChance + CritChance + attacker.BonusCritChance + extraChance;
            chance = Math.Min(Math.Max(chance, 0f), 1f);
            float damage = CritDamage + attacker.BonusCritDamage;
            return rng == null
                ? 1f + chance * (damage - 1f)
                : (rng.NextDouble() < chance ? damage : 1f);
        }

        public override string ToString() => Id;
    }
}
