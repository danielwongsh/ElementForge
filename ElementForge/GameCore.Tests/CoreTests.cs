using System;
using System.Linq;
using GameCore;
using Xunit;

namespace GameCore.Tests
{
    public class ElementSetTests
    {
        [Theory]
        [InlineData(new[] { Element.Fire, Element.Fire, Element.Fire }, 3)]   // Pure
        [InlineData(new[] { Element.Fire, Element.Fire, Element.Wind }, 5)]   // Mixed
        [InlineData(new[] { Element.Fire, Element.Water, Element.Wind }, 7)]  // Triple
        public void Skills_per_weapon_match_design(Element[] picks, int expected)
        {
            Assert.Equal(expected, new ElementSet(picks).NonEmptySubsets().Count());
        }

        [Theory]
        [InlineData(6, 56)]
        [InlineData(8, 120)]
        public void Element_pick_counts_match_design(int elementCount, int expected)
        {
            Assert.Equal(expected, ElementSet.AllSets(3, elementCount).Count());
        }

        [Fact]
        public void Rejects_more_than_three_elements()
        {
            Assert.Throws<ArgumentException>(() =>
                new ElementSet(Element.Fire, Element.Fire, Element.Fire, Element.Fire));
        }
    }

    public class ReactionTests
    {
        [Fact]
        public void Table_has_all_28_pairs()
        {
            Assert.Equal(28, Reactions.All.Count());
            var values = Enum.GetValues(typeof(Element)).Cast<Element>().ToList();
            foreach (var a in values)
                foreach (var b in values.Where(b => b != a))
                    Assert.NotNull(Reactions.Find(a, b));
        }

        [Fact]
        public void Lookup_is_order_independent()
        {
            Assert.Same(Reactions.Find(Element.Fire, Element.Venom), Reactions.Find(Element.Venom, Element.Fire));
            Assert.Equal(1.5f, Reactions.Find(Element.Light, Element.Dark).DamageBonus, 3); // Eclipse lowered from 1.8
        }

        [Fact]
        public void Bonuses_stay_inside_their_category_range()
        {
            foreach (var r in Reactions.All)
            {
                var (lo, hi) = r.Category switch
                {
                    ReactionCategory.Amplify => (1.4f, 1.5f),
                    ReactionCategory.Area => (1.2f, 1.4f),
                    ReactionCategory.Debuff => (1.2f, 1.3f),
                    ReactionCategory.Control => (1.1f, 1.2f),
                    _ => (1.0f, 1.1f) // Sustain (Radiant Gale is 1.1)
                };
                Assert.InRange(r.DamageBonus, lo - 1e-4f, hi + 1e-4f);
            }
        }
    }

    public class SkillGeneratorTests
    {
        private static ClassDef Warrior => GameData.Class("Warrior");

        [Fact]
        public void Weapon_weights_set_coeff_and_cast_time()
        {
            var heavy = GameData.Weapon("Greatsword");
            var fast = GameData.Weapon("Knuckles");
            Assert.Equal(1.4f, heavy.Coeff, 3);
            Assert.Equal(1.0f, heavy.CastTime, 3);
            Assert.Equal(0.7f, fast.Coeff, 3);
            Assert.Equal(0.5f, fast.CastTime, 3);
        }

        [Fact]
        public void Main_slot_budget_and_split()
        {
            var s = SkillGenerator.Generate(Warrior, GameData.Weapon("Greatsword"), Slot.Main, new ElementSet(Element.Fire));
            Assert.Equal(140f, s.Budget, 3);
            Assert.Equal(84f, s.DirectValue, 3);
            Assert.Equal(56f, s.Effect(EffectType.Burn), 3);
        }

        [Fact]
        public void Sub_and_cross_sub_tiers()
        {
            Assert.Equal(91f, SkillGenerator.Generate(Warrior, GameData.Weapon("Greatsword"), Slot.Sub, new ElementSet(Element.Fire)).Budget, 3);
            var wand = GameData.Weapon("Wand");
            Assert.Equal(Slot.CrossSub, SkillGenerator.SubSlotFor(Warrior, wand));
            Assert.Equal(35f, SkillGenerator.Generate(Warrior, wand, Slot.CrossSub, new ElementSet(Element.Fire)).Budget, 3);
        }

        [Fact]
        public void Priest_converts_damage_to_healing()
        {
            var s = SkillGenerator.Generate(GameData.Class("Priest"), GameData.Weapon("HolyStaff"), Slot.Main, new ElementSet(Element.Fire));
            Assert.Equal(42f, s.DirectValue, 3);
            Assert.Equal(18f, s.Effect(EffectType.Heal), 3);
        }
    }

    public class ComboStageTests
    {
        private static readonly ClassDef Barb = GameData.Class("Barbarian");
        private static readonly WeaponDef Lead = GameData.Weapon("Knuckles");   // fast: 0.15 / 0.10 / 0.25
        private static readonly WeaponDef Rear = GameData.Weapon("TwinAxes");   // fast: 0.15 / 0.10 / 0.25

        private static SkillDef M(params Element[] e) => SkillGenerator.Generate(Barb, Lead, Slot.Main, new ElementSet(e));
        private static SkillDef S(params Element[] e) => SkillGenerator.Generate(Barb, Rear, Slot.Sub, new ElementSet(e));

        /// <summary>No rhythm or perfect-cancel bonuses, no stagger, so multipliers are exact.</summary>
        private static ComboTracker Tracker(bool cancels = true) => new ComboTracker
        {
            CancelsEnabled = cancels,
            PerfectTimingRate = 0f,
            PerfectCancelRate = 0f,
            TargetStaggerable = false
        };

        [Fact]
        public void Stages_advance_and_reset()
        {
            var t = Tracker();
            Assert.Equal(1, t.Commit(M(Element.Fire), 0f).Stage);
            Assert.Equal(2, t.Commit(M(Element.Fire), 0.5f).Stage);
            Assert.Equal(3, t.Commit(S(Element.Electric), 1.0f).Stage);
            Assert.Equal(1, t.Commit(S(Element.Fire), 1.6f).Stage);
        }

        [Fact]
        public void Swapping_keeps_the_stage()
        {
            var t = Tracker();
            t.Commit(M(Element.Fire), 0f);
            Assert.Equal(2, t.Commit(S(Element.Fire), 0.5f).Stage);
        }

        [Fact]
        public void Missing_the_window_resets_to_stage_one()
        {
            var t = Tracker();
            t.Commit(M(Element.Fire), 0f);                           // move ends at 0.5
            Assert.Equal(1, t.Commit(M(Element.Water), 1.6f).Stage); // gap 1.1 > 1.0
        }

        [Fact]
        public void Stage_curves_differ_by_weight()
        {
            Assert.Equal(new[] { 0.7f, 0.9f, 1.9f }, Balance.StageCurve(WeaponWeight.Heavy));
            Assert.Equal(new[] { 0.8f, 1.0f, 1.5f }, Balance.StageCurve(WeaponWeight.Medium));
            Assert.Equal(new[] { 0.9f, 1.0f, 1.2f }, Balance.StageCurve(WeaponWeight.Fast));

            var t = Tracker();
            Assert.Equal(0.9f, t.Commit(M(Element.Fire), 0f).StageMultiplier, 3);
            Assert.Equal(1.0f, t.Commit(M(Element.Water), 0.5f).StageMultiplier, 3);
        }

        [Fact]
        public void Cast_phases_sum_to_cast_time()
        {
            Assert.Equal(1.0f, GameData.Weapon("Greatsword").CastTime, 3);
            Assert.Equal(0.7f, GameData.Weapon("Katana").CastTime, 3);
            Assert.Equal(0.5f, GameData.Weapon("Knuckles").CastTime, 3);
        }

        [Fact]
        public void Jab_jab_cross_flows_faster_and_hits_harder()
        {
            var t = Tracker();
            t.Commit(M(Element.Fire), 0f);
            t.Commit(M(Element.Fire), 0.5f);
            var cross = t.Commit(S(Element.Electric), 1.0f);

            Assert.True(cross.LateSwap);
            Assert.Equal(0.15f * Balance.FlowFastStartup, cross.Startup, 3);
            Assert.Equal(1.2f * Balance.RearHandBonus, cross.StageMultiplier, 3);
            Assert.NotNull(cross.CompletedPath);
        }

        [Fact]
        public void Same_slot_three_times_is_slow()
        {
            var t = Tracker();
            t.Commit(M(Element.Fire), 0f);
            t.Commit(M(Element.Water), 0.5f);
            var third = t.Commit(M(Element.Fire, Element.Water), 1.0f);

            Assert.Equal(0.15f * Balance.FlowSlowStartup, third.Startup, 3);
            Assert.Equal(1.2f, third.StageMultiplier, 3);
            Assert.False(third.PureChain);
        }

        [Fact]
        public void Pure_chain_without_swaps_gets_bonus()
        {
            var t = Tracker();
            t.Commit(M(Element.Fire), 0f);
            t.Commit(M(Element.Fire), 0.5f);
            var third = t.Commit(M(Element.Fire), 1.0f);

            Assert.True(third.PureChain);
            Assert.Equal(1.2f * Balance.PureChainBonus, third.StageMultiplier, 3);
        }

        [Fact]
        public void Stage_three_on_staggered_target_gets_payoff()
        {
            var t = Tracker();
            t.TargetStaggerable = true;
            t.Commit(M(Element.Fire), 0f);
            t.Commit(M(Element.Water), 0.5f);   // stage 2 staggers
            Assert.True(t.Commit(M(Element.Fire, Element.Water), 1.0f).StaggerPayoff);
        }

        [Fact]
        public void Rhythm_adds_expected_bonus_after_stage_one()
        {
            var t = Tracker();
            t.PerfectTimingRate = 1f;
            Assert.Equal(0.9f, t.Commit(M(Element.Fire), 0f).StageMultiplier, 3);
            Assert.Equal(1.0f * (1f + Balance.RhythmBonus), t.Commit(M(Element.Water), 0.5f).StageMultiplier, 3);
        }

        [Fact]
        public void Combo_cancel_skips_recovery()
        {
            var t = Tracker();
            t.Commit(M(Element.Fire), 0f);                 // active ends 0.25, recovery ends 0.5
            Assert.Equal(0.25f, t.NextSkillTime, 3);
            var next = t.Commit(M(Element.Water), 0.25f);
            Assert.True(next.CancelledRecovery);
            Assert.False(next.SwapCancel);
        }

        [Fact]
        public void Without_cancels_recovery_must_finish()
        {
            var t = Tracker(cancels: false);
            t.Commit(M(Element.Fire), 0f);
            Assert.Equal(0.5f, t.NextSkillTime, 3);
            Assert.Throws<InvalidOperationException>(() => t.Commit(M(Element.Water), 0.25f));
        }

        [Fact]
        public void Swap_cancel_halves_the_next_startup()
        {
            var t = Tracker();
            t.Commit(M(Element.Fire), 0f);
            var swap = t.Commit(S(Element.Fire), 0.25f);
            Assert.True(swap.SwapCancel);
            Assert.Equal(0.15f * Balance.SwapCancelStartupFactor, swap.Startup, 3);
        }

        [Fact]
        public void Perfect_cancel_adds_expected_bonus()
        {
            var t = Tracker();
            t.PerfectCancelRate = 1f;
            t.Commit(M(Element.Fire), 0f);
            var next = t.Commit(M(Element.Water), 0.25f);
            Assert.Equal(1.0f * (1f + Balance.PerfectCancelBonus), next.StageMultiplier, 3);
        }

        [Fact]
        public void Swap_bonus_main_to_sub()
        {
            var t = Tracker();
            t.Commit(M(Element.Fire), 0f);
            var o = t.Commit(S(Element.Fire), 0.5f);
            Assert.True(o.IsSwapCombo);
            Assert.Equal(1.2f * (0.9f / 0.65f), o.SwapMultiplier, 3);
        }

        [Fact]
        public void Early_swap_borrows_late_swap_does_not()
        {
            var t = Tracker();
            var earth = M(Element.Earth);
            t.Commit(earth, 0f);
            var early = t.Commit(S(Element.Fire), 0.5f);
            Assert.True(early.EarlySwap);
            Assert.Same(earth, early.Borrowed);

            var late = t.Commit(M(Element.Wind), 1.0f);
            Assert.True(late.LateSwap);
            Assert.Null(late.Borrowed);
        }

        [Fact]
        public void Swap_cooldown_blocks_fast_swaps()
        {
            var t = Tracker();
            t.Commit(M(Element.Fire), 0f);
            t.Commit(S(Element.Fire), 0.5f);
            Assert.False(t.CanSwap(0.8f));
            Assert.Throws<InvalidOperationException>(() => t.Commit(M(Element.Water), 0.8f));
        }

        [Fact]
        public void Swap_bonus_is_capped()
        {
            var t = Tracker();
            var all = new[] { Element.Fire, Element.Water, Element.Wind };
            t.Commit(M(all), 0f);
            Assert.True(t.Commit(S(all), 0.5f).SwapMultiplier <= Balance.SwapBonusCap + 1e-4f);
        }
    }

    public class BuildDirectionTests
    {
        [Theory]
        [InlineData("Barbarian", "Knuckles", new[] { Element.Fire, Element.Fire, Element.Fire }, BuildDirection.Rhythm)]
        [InlineData("Warrior", "Greatsword", new[] { Element.Fire, Element.Fire, Element.Electric }, BuildDirection.CrossBurst)]
        [InlineData("Assassin", "Katana", new[] { Element.Fire, Element.Wind, Element.Electric }, BuildDirection.Weaver)]
        [InlineData("Warrior", "Axe", new[] { Element.Earth, Element.Water, Element.Fire }, BuildDirection.Warden)]
        [InlineData("Priest", "Mace", new[] { Element.Fire, Element.Fire, Element.Fire }, BuildDirection.Warden)]
        [InlineData("Ranger", "Javelin", new[] { Element.Fire, Element.Fire, Element.Wind }, BuildDirection.Hybrid)]
        public void Classifies_builds(string cls, string main, Element[] picks, BuildDirection expected)
        {
            Assert.Equal(expected, BuildDirections.Classify(GameData.Class(cls), GameData.Weapon(main), new ElementSet(picks)));
        }
    }

    public class AirComboTests
    {
        private static readonly ClassDef Barb = GameData.Class(ClassIds.Barbarian);
        private static readonly WeaponDef Knuckles = GameData.Weapon("Knuckles"); // fast, AirBonus: 0.15 / 0.10 / 0.25
        private static readonly WeaponDef Axes = GameData.Weapon("TwinAxes");     // fast, ground only

        private static SkillDef M(params Element[] e) => SkillGenerator.Generate(Barb, Knuckles, Slot.Main, new ElementSet(e));
        private static SkillDef S(params Element[] e) => SkillGenerator.Generate(Barb, Axes, Slot.Sub, new ElementSet(e));

        private static ComboTracker Tracker(bool cancels = true) => new ComboTracker
        {
            CancelsEnabled = cancels,
            PerfectTimingRate = 0f,
            PerfectCancelRate = 0f,
            TargetStaggerable = false
        };

        [Fact]
        public void Every_class_has_an_air_weapon()
        {
            foreach (var c in GameData.Classes)
                Assert.True(c.Weapons.Any(w => w.CanUseInAir), $"{c.Id} has no air weapon");
        }

        [Fact]
        public void Jump_cancel_keeps_the_stage_and_air_bonus_applies()
        {
            var t = Tracker();
            t.Commit(M(Element.Fire), 0f);               // active ends 0.25, recovery to 0.5
            Assert.True(t.Jump(0.25f));                  // jump cancel
            Assert.Equal(0.25f + Balance.JumpStartup, t.AirFrom, 3);

            var air = t.Commit(M(Element.Fire), t.AirFrom);
            Assert.Equal(2, air.Stage);
            Assert.True(air.Airborne);
            Assert.True(air.AirBonus);
            Assert.Equal(1.0f * Balance.AirSkillBonus, air.StageMultiplier, 3);
        }

        [Fact]
        public void Air_capable_skill_on_the_ground_gets_no_air_bonus()
        {
            var o = Tracker().Commit(M(Element.Fire), 0f);
            Assert.False(o.Airborne);
            Assert.Equal(0.9f, o.StageMultiplier, 3);
        }

        [Fact]
        public void Ground_skills_cannot_be_cast_in_the_air()
        {
            var t = Tracker();
            t.Jump(0f);
            Assert.False(t.CanCast(S(Element.Fire), t.AirFrom));
            Assert.Throws<InvalidOperationException>(() => t.Commit(S(Element.Fire), t.AirFrom));
            Assert.True(t.CanCast(S(Element.Fire), t.LandTime)); // fine again after landing
        }

        [Fact]
        public void Air_hits_extend_hang_time_up_to_the_cap()
        {
            var t = Tracker();
            t.Jump(0f);
            float plainLanding = t.LandTime;
            Assert.Equal(Balance.JumpStartup + Balance.AirHangTime, plainLanding, 3);

            for (int i = 0; i < 20 && t.IsAirborne(t.NextSkillTime); i++)
                t.Commit(M(Element.Fire), t.NextSkillTime);

            Assert.True(t.LandTime > plainLanding);
            Assert.Equal(t.AirFrom + Balance.AirMaxTime, t.LandTime, 3);
        }

        [Fact]
        public void Without_cancels_jump_waits_for_recovery_and_no_double_jump()
        {
            var t = Tracker(cancels: false);
            t.Commit(M(Element.Fire), 0f);
            Assert.False(t.CanJump(0.25f));
            Assert.True(t.CanJump(0.5f));
            Assert.False(t.Jump(0.5f)); // not a cancel
            Assert.False(t.CanJump(t.AirFrom));
        }

        [Fact]
        public void Knockdown_lands_and_resets_the_combo()
        {
            var t = Tracker();
            t.Jump(0f);
            t.Commit(M(Element.Fire), t.AirFrom);
            t.Interrupt(0.3f, 1.5f);
            Assert.False(t.IsAirborne(0.31f));
            Assert.Equal(1.8f, t.NextSkillTime, 3);
            Assert.Equal(1, t.Commit(M(Element.Fire), 1.8f).Stage);
        }

        [Fact]
        public void Boss_telegraphs_ground_attacks_on_a_timer()
        {
            Assert.Equal(6f, Scenario.Boss.NextGroundAttack(0f), 3);
            Assert.Equal(6f, Scenario.Boss.NextGroundAttack(6f), 3);
            Assert.Equal(16f, Scenario.Boss.NextGroundAttack(6.01f), 3);
            Assert.True(float.IsPositiveInfinity(Scenario.Pack.NextGroundAttack(0f)));
        }
    }

    public class PathAndSpecialTests
    {
        private static readonly ClassDef Barb = GameData.Class("Barbarian");

        [Theory]
        [InlineData(new[] { Element.Fire, Element.Fire, Element.Fire }, 8)]
        [InlineData(new[] { Element.Fire, Element.Fire, Element.Wind }, 64)]
        [InlineData(new[] { Element.Fire, Element.Water, Element.Wind }, 216)]
        public void Paths_per_player_match_design(Element[] picks, int expected)
        {
            Assert.Equal(expected, PathRecipe.AllFor(new ElementSet(picks)).Count());
        }

        [Fact]
        public void Recipe_matches_skills_containing_the_element()
        {
            var recipe = new PathRecipe(new PathStep(true, Element.Fire), new PathStep(true, Element.Fire), new PathStep(false, Element.Electric));
            var knuckles = GameData.Weapon("Knuckles");
            var axes = GameData.Weapon("TwinAxes");
            var casts = new[]
            {
                SkillGenerator.Generate(Barb, knuckles, Slot.Main, new ElementSet(Element.Fire)),
                SkillGenerator.Generate(Barb, knuckles, Slot.Main, new ElementSet(Element.Fire, Element.Wind)),
                SkillGenerator.Generate(Barb, axes, Slot.Sub, new ElementSet(Element.Electric))
            };
            Assert.True(recipe.Matches(casts));
        }

        [Fact]
        public void Special_uses_stage_three_weapon_and_step_reactions()
        {
            var knuckles = GameData.Weapon("Knuckles");
            var axes = GameData.Weapon("TwinAxes");
            var path = new[]
            {
                SkillGenerator.Generate(Barb, knuckles, Slot.Main, new ElementSet(Element.Fire)),
                SkillGenerator.Generate(Barb, knuckles, Slot.Main, new ElementSet(Element.Fire)),
                SkillGenerator.Generate(Barb, axes, Slot.Sub, new ElementSet(Element.Electric))
            };
            var special = SpecialSkillGenerator.Generate(Barb, path);

            Assert.True(special.IsSpecial);
            Assert.Same(axes, special.Weapon);
            Assert.Equal("Overload", special.Reaction.Name);
            Assert.Equal(Balance.SpecialBudgetMultiplier * path.Average(s => s.Budget), special.Budget, 2);
        }

        [Fact]
        public void Pure_path_special_gets_bonus()
        {
            var k = GameData.Weapon("Knuckles");
            var fire = SkillGenerator.Generate(Barb, k, Slot.Main, new ElementSet(Element.Fire));
            var special = SpecialSkillGenerator.Generate(Barb, new[] { fire, fire, fire });
            Assert.Equal(Balance.SpecialBudgetMultiplier * fire.Budget * Balance.PureSpecialBonus, special.Budget, 2);
        }

        [Fact]
        public void Gauge_charges_glows_and_limits()
        {
            var g = new SpecialGauge();
            var combo = new CastOutcome { IsSwapCombo = true };
            for (int i = 0; i < 5; i++) g.OnCast(combo, pathEquipped: true, now: 0f); // 5 x 20 = 1 charge
            Assert.Equal(1, g.Charges);
            Assert.False(g.CanUse(0f)); // no path completed yet -> not glowing

            var path = new CastOutcome { CompletedPath = new SkillDef[3] };
            g.OnCast(path, pathEquipped: true, now: 1f);
            Assert.True(g.CanUse(2f));
            Assert.False(g.CanUse(4.5f)); // glow lasts 3 s

            g.Use(2f);
            Assert.Equal(0, g.Charges);
            Assert.Equal(1, g.UsesThisFight);
        }
    }

    public class ValuationTests
    {
        [Fact]
        public void Mitigation_formula()
        {
            Assert.Equal(0.75f, DamageCalculator.Mitigation(100f), 4);
        }

        [Fact]
        public void Pack_multiplies_aoe_and_chain_boss_does_not()
        {
            var hit = new HitResult { Direct = 100f, Chain = 10f, WeaponIsAoE = true };
            Assert.Equal(100f, Valuation.Value(hit, Scenario.Boss), 3);
            Assert.Equal(100f * Scenario.Pack.AoEHits + 10f * Scenario.Pack.ChainExtraTargets, Valuation.Value(hit, Scenario.Pack), 3);
        }

        [Fact]
        public void Aoe_weapon_plus_area_reaction_hits_all_targets()
        {
            var hit = new HitResult { Direct = 100f, WeaponIsAoE = true, ReactionCategory = ReactionCategory.Area };
            Assert.Equal(100f * Scenario.Pack.Targets, Valuation.Value(hit, Scenario.Pack), 3);
        }

        [Fact]
        public void Defensive_utility_counts_most_in_survival()
        {
            var hit = new HitResult { Shield = 100f, Lifesteal = 100f };
            float boss = Valuation.Value(hit, Scenario.Boss);
            float survival = Valuation.Value(hit, Scenario.Survival);
            Assert.Equal((100f * Balance.RateShield + 100f * Balance.RateLifesteal) * 1.0f, survival, 3);
            Assert.True(survival > boss);
        }

        [Fact]
        public void Dot_is_valued_below_direct()
        {
            var direct = new HitResult { Direct = 100f };
            var dot = new HitResult { DamageOverTime = 100f };
            Assert.True(Valuation.Value(dot, Scenario.Boss) < Valuation.Value(direct, Scenario.Boss));
        }
    }
}
