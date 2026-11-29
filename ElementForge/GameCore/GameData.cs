using System;
using System.Collections.Generic;
using System.Linq;

namespace GameCore
{
    /// <summary>Class ids, so code and tests never spell them as loose strings.</summary>
    public static class ClassIds
    {
        public const string Warrior = "Warrior";
        public const string Barbarian = "Barbarian";
        public const string Mage = "Mage";
        public const string Ranger = "Ranger";
        public const string Assassin = "Assassin";
        public const string Priest = "Priest";
        public const string Mechanic = "Mechanic";
    }

    /// <summary>
    /// 7 classes x 5 weapons with weight, shape, AoE flag and air use (every class has at least one air weapon).
    /// AirBonus sits on fast/medium weapons so air play lifts the lighter mains; heavy air weapons get no bonus.
    /// Move this into JSON/ScriptableObjects once the numbers settle.
    /// </summary>
    public static class GameData
    {
        public static readonly IReadOnlyList<ClassDef> Classes = Build();

        private static readonly Dictionary<string, ClassDef> ClassById = Classes.ToDictionary(c => c.Id);
        private static readonly Dictionary<string, WeaponDef> WeaponById =
            Classes.SelectMany(c => c.Weapons).ToDictionary(w => w.Id);

        public static IEnumerable<WeaponDef> AllWeapons => Classes.SelectMany(c => c.Weapons);

        public static ClassDef Class(string id) =>
            ClassById.TryGetValue(id, out var c) ? c : throw new KeyNotFoundException($"Unknown class '{id}'.");

        public static WeaponDef Weapon(string id) =>
            WeaponById.TryGetValue(id, out var w) ? w : throw new KeyNotFoundException($"Unknown weapon '{id}'.");

        private static List<ClassDef> Build()
        {
            const bool AoE = true;
            const AirUse Air = AirUse.Air, AirBonus = AirUse.AirBonus;

            return new List<ClassDef>
            {
                Define(ClassIds.Warrior, 0.05f, 1.5f, ClassPassive.None, w => new[]
                {
                    w.Heavy("Greatsword", "wide arc / plunging slam", AoE, air: Air),
                    w.Medium("LongswordShield", "arc + block counter"),
                    w.Medium("Axe", "spin", AoE),
                    w.Heavy("Hammer", "shockwave", AoE),
                    w.Medium("Halberd", "long sweep / vaulting spin", AoE, air: AirBonus)
                }),
                Define(ClassIds.Barbarian, 0.05f, 1.5f, new RagePassive(0.5f), w => new[]
                {
                    w.Fast("TwinAxes", "frenzy"),
                    w.Heavy("GreatClub", "smash / leaping smash", AoE, air: Air),
                    w.Medium("TowerShield", "taunt / absorb"),
                    w.Medium("ChainFlail", "pull / spin", AoE),
                    w.Fast("Knuckles", "jab / cross / rising uppercut", air: AirBonus)
                }),
                Define(ClassIds.Mage, 0.05f, 1.5f, ClassPassive.None, w => new[]
                {
                    w.Heavy("Staff", "target circle / falling star", AoE, air: Air),
                    w.Fast("Wand", "fast bolts / raining bolts", air: AirBonus),
                    w.Medium("Orb", "orbiting projectiles", AoE),
                    w.Medium("Tome", "glyph traps", AoE),
                    w.Medium("Scepter", "channelled beam")
                }),
                Define(ClassIds.Ranger, 0.10f, 1.5f, ClassPassive.None, w => new[]
                {
                    w.Heavy("Longbow", "charged pierce / sky shot", air: Air),
                    w.Heavy("Rifle", "sniper, weak point"),
                    w.Fast("TwinPistols", "fire while moving / aerial gun spin", air: AirBonus),
                    w.Medium("Javelin", "line + zone", AoE),
                    w.Medium("Chakram", "bounce / return", AoE)
                }),
                Define(ClassIds.Assassin, 0.25f, 1.8f, ClassPassive.None, w => new[]
                {
                    w.Fast("DualDaggers", "multi-hit / aerial flurry", air: AirBonus),
                    w.Medium("Katana", "dash slash / air dash", air: Air),
                    w.Fast("Claws", "lifesteal flurry"),
                    w.Fast("ThrowingKnives", "fan", AoE),
                    w.Heavy("Scythe", "execute arc", AoE)
                }),
                Define(ClassIds.Priest, 0.05f, 1.5f, new HealConversionPassive(0.3f), w => new[]
                {
                    w.Medium("HolyStaff", "heal / damage circle / descending light", AoE, air: Air),
                    w.Medium("Mace", "melee + ally buff / judgement drop", air: AirBonus),
                    w.Medium("Censer", "aura cloud", AoE),
                    w.Medium("Bell", "cleanse / stun pulse", AoE),
                    w.Medium("Relic", "summoned spirit", summon: true)
                }),
                Define(ClassIds.Mechanic, 0.05f, 1.5f, ClassPassive.None, w => new[]
                {
                    w.Fast("Wrench", "repair / overcharge"),
                    w.Medium("TurretKit", "turret", summon: true),
                    w.Medium("DroneRemote", "follow drone", summon: true),
                    w.Heavy("ArmCannon", "charged blast / aerial blast", air: Air),
                    w.Medium("Shotgun", "close spread / recoil hop", AoE, air: AirBonus)
                })
            };
        }

        private static ClassDef Define(string id, float critChance, float critDamage, ClassPassive passive,
                                       Func<WeaponFactory, WeaponDef[]> weapons) =>
            new ClassDef(id, critChance, critDamage, weapons(new WeaponFactory(id)), passive);

        /// <summary>Creates weapons already tagged with their class.</summary>
        private sealed class WeaponFactory
        {
            private readonly string _classId;

            public WeaponFactory(string classId) => _classId = classId;

            public WeaponDef Heavy(string id, string shape, bool aoe = false, bool summon = false, AirUse air = AirUse.None) =>
                new WeaponDef(id, _classId, WeaponWeight.Heavy, shape, aoe, summon, air: air);

            public WeaponDef Medium(string id, string shape, bool aoe = false, bool summon = false, AirUse air = AirUse.None) =>
                new WeaponDef(id, _classId, WeaponWeight.Medium, shape, aoe, summon, air: air);

            public WeaponDef Fast(string id, string shape, bool aoe = false, bool summon = false, AirUse air = AirUse.None) =>
                new WeaponDef(id, _classId, WeaponWeight.Fast, shape, aoe, summon, air: air);
        }
    }
}
