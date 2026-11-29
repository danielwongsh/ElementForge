using System;
using System.Collections.Generic;
using System.Linq;
using GameCore;

namespace GameCore.Sim
{
    /// <summary>How well the simulated player plays.</summary>
    public sealed class PlayStyle
    {
        public string Name;
        public bool CancelsEnabled;
        public float PerfectTimingRate;
        public float PerfectCancelRate;

        /// <summary>Floor: no cancels, occasional perfect timing.</summary>
        public static readonly PlayStyle Simple = new PlayStyle { Name = "Simple", CancelsEnabled = false, PerfectTimingRate = 0.3f, PerfectCancelRate = 0f };
        /// <summary>Ceiling: combo and swap cancels, mostly perfect timing.</summary>
        public static readonly PlayStyle Expert = new PlayStyle { Name = "Expert", CancelsEnabled = true, PerfectTimingRate = 0.8f, PerfectCancelRate = 0.8f };
    }

    public sealed class SimConfig
    {
        public float Duration = 60f;
        public AttackerStats Attacker = new AttackerStats { Atk = 100f, MissingHpFraction = 0.3f };
    }

    public sealed class ScenarioResult
    {
        public float ValuePerSecond;
        public float TargetDps;
        public int Casts;
        public int SwapCombos;
        public int SwapCancels;
        public int PathsCompleted;
        public int Specials;
        public int Jumps;
        public int JumpCancels;
        public int AirCasts;
        public int AirBonusCasts;
        public int Dodges;
        public int HitsTaken;
    }

    /// <summary>
    /// One loadout, one scenario, one play style. Greedy rotation: cast a special whenever the button glows,
    /// otherwise the ready skill with the highest scenario value per second of time it costs
    /// (startup + active, plus recovery when cancels are off). Basic attack when nothing is ready.
    /// Jump: the player may jump and cast an air-capable skill in the air (scored including the jump time), and
    /// jumps to dodge a telegraphed ground attack when nothing else would leave them airborne or free to jump in time.
    /// Assumes the player equips the paths they complete. Deterministic: crits, timing and cancels use expected values.
    /// </summary>
    public static class ScenarioSimulator
    {
        public static ScenarioResult Run(ClassDef cls, WeaponDef main, WeaponDef sub, ElementSet picks,
                                         Scenario scenario, PlayStyle style, SimConfig cfg)
        {
            Slot subSlot = SkillGenerator.SubSlotFor(cls, sub);
            var subsets = picks.NonEmptySubsets().ToList();
            var skills = new List<SkillDef>(subsets.Count * 2);
            foreach (var e in subsets) skills.Add(SkillGenerator.Generate(cls, main, Slot.Main, e));
            foreach (var e in subsets) skills.Add(SkillGenerator.Generate(cls, sub, subSlot, e));

            var readyAt = new float[skills.Count];
            var tracker = new ComboTracker
            {
                CancelsEnabled = style.CancelsEnabled,
                PerfectTimingRate = style.PerfectTimingRate,
                PerfectCancelRate = style.PerfectCancelRate,
                TargetStaggerable = scenario.Staggerable
            };
            var gauge = new SpecialGauge();
            var specials = new Dictionary<string, SkillDef>();
            SkillDef glowingSpecial = null;

            var result = new ScenarioResult();
            float t = 0f, totalValue = 0f, targetDamage = 0f;
            float nextSlam = scenario.NextGroundAttack(0f);

            while (true)
            {
                float now = Math.Max(t, tracker.NextSkillTime);

                // 0. Resolve ground attacks that have landed: airborne = dodged, else knocked down.
                if (nextSlam <= now && nextSlam < cfg.Duration)
                {
                    if (tracker.IsAirborne(nextSlam)) result.Dodges++;
                    else
                    {
                        result.HitsTaken++;
                        tracker.Interrupt(nextSlam, scenario.KnockdownTime);
                        glowingSpecial = null;
                        t = Math.Max(t, nextSlam + scenario.KnockdownTime);
                    }
                    nextSlam = scenario.NextGroundAttack(nextSlam + 1e-3f);
                    continue;
                }
                if (now >= cfg.Duration) break;

                // 1. Special skill if the button is glowing (special cancel)
                if (glowingSpecial != null && gauge.CanUse(now))
                {
                    gauge.Use(now);
                    var hit = CapForBoss(DamageCalculator.Compute(glowingSpecial, cls, cfg.Attacker, scenario.TargetDef, default), scenario);
                    totalValue += Valuation.Value(hit, scenario);
                    targetDamage += hit.TargetDamage;
                    result.Specials++;
                    tracker.OnOtherAction(tracker.CurrentIsMain, now, glowingSpecial.CastTime);
                    t = now + glowingSpecial.CastTime;
                    glowingSpecial = null;
                    continue;
                }

                // 2. Best ready skill: cast now (ground, or air if airborne), or jump first and cast it in the air.
                //    A choice is "safe" if the player will be airborne when the next slam lands, or can still jump in time.
                bool airborne = tracker.IsAirborne(now);
                bool canJump = tracker.CanJump(now);

                // A jump is paid once per air combo: with cancels, the player chains the ready air skills (up to a full
                // 3-stage combo) before landing, so each pays a share of the jump. Without cancels: one air hit per jump.
                int airChain = 1;
                if (style.CancelsEnabled && !airborne && canJump)
                {
                    airChain = 0;
                    for (int i = 0; i < skills.Count; i++)
                        if (readyAt[i] <= now && skills[i].Weapon.CanUseInAir) airChain++;
                    airChain = Math.Max(1, Math.Min(airChain, 3));
                }
                int best = -1;
                bool bestJumps = false, bestSafe = false;
                float bestScore = float.MinValue;
                for (int i = 0; i < skills.Count; i++)
                {
                    if (readyAt[i] > now) continue;
                    var s = skills[i];
                    if (s.IsMain != tracker.CurrentIsMain && !tracker.CanSwap(now)) continue;

                    if (tracker.CanCast(s, now))
                    {
                        var preview = tracker.Evaluate(s, now);
                        float freeAt = now + preview.TimeToHit + (style.CancelsEnabled ? 0f : preview.Recovery);
                        float land = tracker.LandingAfter(preview, now);
                        bool safe = (preview.Airborne && tracker.AirFrom <= nextSlam && nextSlam < land)
                                    || Math.Max(freeAt, land) + Balance.JumpStartup <= nextSlam;
                        float timeCost = freeAt - now;
                        Consider(i, false, safe, Score(s, preview, timeCost));
                    }

                    if (!airborne && canJump && s.Weapon.CanUseInAir)
                    {
                        var sim = tracker.Clone();
                        sim.Jump(now);
                        float castAt = sim.AirFrom;
                        var preview = sim.Commit(s, castAt);
                        float freeAt = Math.Max(sim.NextSkillTime, sim.LandTime);
                        bool safe = (sim.AirFrom <= nextSlam && nextSlam < sim.LandTime)
                                    || freeAt + Balance.JumpStartup <= nextSlam;
                        float timeCost = (castAt - now) / airChain + preview.TimeToHit + (style.CancelsEnabled ? 0f : preview.Recovery);
                        Consider(i, true, safe, Score(s, preview, timeCost));
                    }
                }

                // 3. Slam coming and nothing safe to cast: jump (as late as still works) to dodge it.
                var activeWeapon = tracker.CurrentIsMain ? main : sub;
                float basicStart = Math.Max(t, tracker.IdleTime);
                float basicDuration = activeWeapon.CastTime * Balance.BasicAttackCastFraction;
                bool fallbackSafe = best >= 0
                    ? bestSafe
                    : airborne || basicStart + basicDuration + Balance.JumpStartup <= nextSlam;
                if (!fallbackSafe && !airborne && canJump && now + Balance.JumpStartup <= nextSlam)
                {
                    float jumpAt = Math.Max(now, nextSlam - Balance.JumpStartup - 0.5f * Balance.AirHangTime);
                    if (jumpAt > now + 1e-3f)
                    {
                        t = jumpAt; // wait for the telegraph
                        continue;
                    }
                    if (tracker.Jump(now)) result.JumpCancels++;
                    result.Jumps++;
                    t = now;
                    continue;
                }

                // 4. Nothing ready: in the air, wait to land; on the ground, finish the recovery, then basic attack
                if (best < 0)
                {
                    if (airborne)
                    {
                        t = tracker.LandTime;
                        continue;
                    }
                    float dmg = DamageCalculator.BasicAttack(activeWeapon, cls, cfg.Attacker, scenario.TargetDef);
                    totalValue += dmg;
                    targetDamage += dmg;
                    tracker.OnOtherAction(tracker.CurrentIsMain, basicStart, basicDuration);
                    t = basicStart + basicDuration;
                    continue;
                }

                var skill = skills[best];
                if (bestJumps)
                {
                    if (tracker.Jump(now)) result.JumpCancels++;
                    result.Jumps++;
                    now = tracker.AirFrom;
                }
                var outcome = tracker.Commit(skill, now);
                var final = DamageCalculator.Compute(skill, cls, cfg.Attacker, scenario.TargetDef, outcome);
                totalValue += Valuation.Value(final, scenario);
                targetDamage += final.TargetDamage;

                result.Casts++;
                if (outcome.IsSwapCombo) result.SwapCombos++;
                if (outcome.SwapCancel) result.SwapCancels++;
                if (outcome.Airborne) result.AirCasts++;
                if (outcome.AirBonus) result.AirBonusCasts++;

                gauge.OnCast(outcome, pathEquipped: true, now: now);
                if (outcome.CompletedPath != null)
                {
                    result.PathsCompleted++;
                    glowingSpecial = GetSpecial(specials, cls, outcome.CompletedPath);
                }

                readyAt[best] = now + skill.Cooldown;
                t = now;

                float Score(SkillDef s, CastOutcome preview, float timeCost) =>
                    Valuation.Value(DamageCalculator.Compute(s, cls, cfg.Attacker, scenario.TargetDef, preview), scenario) / timeCost;

                // Safe choices beat unsafe ones; then the higher value per second wins.
                void Consider(int index, bool jumps, bool safe, float score)
                {
                    if (best >= 0 && (bestSafe && !safe || bestSafe == safe && score <= bestScore)) return;
                    best = index;
                    bestJumps = jumps;
                    bestSafe = safe;
                    bestScore = score;
                }
            }

            result.ValuePerSecond = totalValue / cfg.Duration;
            result.TargetDps = targetDamage / cfg.Duration;
            return result;
        }

        private static SkillDef GetSpecial(Dictionary<string, SkillDef> cache, ClassDef cls, IReadOnlyList<SkillDef> path)
        {
            string key = string.Join("|", path.Select(s => s.Key));
            if (!cache.TryGetValue(key, out var special))
            {
                special = SpecialSkillGenerator.Generate(cls, path);
                cache[key] = special;
            }
            return special;
        }

        /// <summary>One special deals at most 15% of a boss's HP to the main target.</summary>
        private static HitResult CapForBoss(HitResult hit, Scenario scenario)
        {
            if (scenario.BossHp <= 0f) return hit;
            float cap = scenario.BossHp * Balance.SpecialBossHpCap;
            float dmg = hit.TargetDamage;
            if (dmg <= cap) return hit;

            float k = cap / dmg;
            hit.Direct *= k;
            hit.MultiHit *= k;
            hit.DamageOverTime *= k;
            return hit;
        }
    }
}
