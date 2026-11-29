using System;
using System.Collections.Generic;
using System.Linq;

namespace GameCore
{
    /// <summary>Everything a cast gets from the combo system.</summary>
    public struct CastOutcome
    {
        public int Stage;                 // 1..3
        /// <summary>Weight curve x rhythm x perfect cancel x rear hand x pure chain x stagger payoff.</summary>
        public float StageMultiplier;
        public bool IsSwapCombo;
        /// <summary>Relation x tier boost, capped. 1 if no swap combo.</summary>
        public float SwapMultiplier;
        /// <summary>Early swap (stage 1 -> 2): the previous skill whose effects are borrowed.</summary>
        public SkillDef Borrowed;
        public float BorrowFraction;
        public bool StaggerPayoff;
        public bool EarlySwap;
        public bool LateSwap;
        public bool PureChain;
        /// <summary>Cast while airborne (after a jump).</summary>
        public bool Airborne;
        /// <summary>Airborne with an AirBonus weapon: StageMultiplier includes the air bonus.</summary>
        public bool AirBonus;

        /// <summary>This cast cancelled the previous move's recovery (combo or swap cancel).</summary>
        public bool CancelledRecovery;
        public bool SwapCancel;

        public float Startup;
        public float Active;
        public float Recovery;

        /// <summary>The 3 skills of a completed path (stage 3 only), else null.</summary>
        public IReadOnlyList<SkillDef> CompletedPath;

        public float TotalMultiplier => StageMultiplier * SwapMultiplier;
        public float TimeToHit => Startup + Active;
    }

    /// <summary>
    /// Tracks the 3-stage combo chain, cast phases and cancels, swap marks and flow rules.
    /// Every cast advances the stage 1 -> 2 -> 3 (then resets); swapping keeps the stage.
    /// With cancels enabled, the next skill may start as soon as the previous active phase ends.
    /// Jumping keeps the stage, so a chain can move from the ground into the air; while airborne only
    /// air-capable weapons can be cast, and each air hit keeps the player up a little longer.
    /// </summary>
    public sealed class ComboTracker
    {
        private const float Epsilon = 1e-4f;

        private readonly List<SkillDef> _chain;
        private float _activeEnd = float.NegativeInfinity;
        private float _recoveryEnd = float.NegativeInfinity;
        private float _lastSwapTime = float.NegativeInfinity;
        private SkillDef _mark;
        private float _markTime = float.NegativeInfinity;
        private float _staggeredUntil = float.NegativeInfinity;

        // Airborne from _airFrom (inclusive) to _landAt (exclusive); air combos cannot extend past _airCap.
        private float _airFrom = float.NegativeInfinity;
        private float _landAt = float.NegativeInfinity;
        private float _airCap = float.NegativeInfinity;

        public ComboTracker() => _chain = new List<SkillDef>(3);

        private ComboTracker(ComboTracker other)
        {
            _chain = new List<SkillDef>(other._chain);
            _activeEnd = other._activeEnd;
            _recoveryEnd = other._recoveryEnd;
            _lastSwapTime = other._lastSwapTime;
            _mark = other._mark;
            _markTime = other._markTime;
            _staggeredUntil = other._staggeredUntil;
            _airFrom = other._airFrom;
            _landAt = other._landAt;
            _airCap = other._airCap;
            CancelsEnabled = other.CancelsEnabled;
            PerfectTimingRate = other.PerfectTimingRate;
            PerfectCancelRate = other.PerfectCancelRate;
            TargetStaggerable = other.TargetStaggerable;
            CurrentIsMain = other.CurrentIsMain;
        }

        /// <summary>An independent copy, for previewing a sequence (e.g. jump then air skill) without changing this one.</summary>
        public ComboTracker Clone() => new ComboTracker(this);

        /// <summary>Combo and swap cancels allowed (expert play). Off = every move plays its full recovery.</summary>
        public bool CancelsEnabled { get; set; } = true;
        /// <summary>Chance the player hits the perfect-timing window (expected-value simulation).</summary>
        public float PerfectTimingRate { get; set; } = 0.5f;
        /// <summary>Chance a cancel lands in the first 0.1 s of recovery.</summary>
        public float PerfectCancelRate { get; set; } = 0.5f;
        /// <summary>False for bosses with super armour.</summary>
        public bool TargetStaggerable { get; set; } = true;

        public bool CurrentIsMain { get; private set; } = true;
        public int CurrentStage => _chain.Count;

        /// <summary>Earliest time the next skill can start.</summary>
        public float NextSkillTime => CancelsEnabled ? _activeEnd : _recoveryEnd;
        /// <summary>When the current move fully ends (basic attacks wait for this).</summary>
        public float IdleTime => _recoveryEnd;

        public bool CanSwap(float now) => now - _lastSwapTime >= Balance.SwapCooldown;

        // --- Air ---

        public bool IsAirborne(float t) => t >= _airFrom && t < _landAt;
        /// <summary>When the player leaves the ground after the last jump.</summary>
        public float AirFrom => _airFrom;
        /// <summary>When the player lands (in the past if grounded).</summary>
        public float LandTime => _landAt;

        /// <summary>
        /// On the ground and free to act. With cancels on, a jump may cancel recovery (jump cancel);
        /// with cancels off it waits for the recovery to end. No double jump.
        /// </summary>
        public bool CanJump(float now) => now >= _landAt && now >= NextSkillTime - Epsilon;

        /// <summary>Ground skills cannot be cast in the air.</summary>
        public bool CanCast(SkillDef skill, float now) => !IsAirborne(now) || skill.Weapon.CanUseInAir;

        /// <summary>
        /// Jump at <paramref name="now"/>: airborne after <see cref="Balance.JumpStartup"/>. Keeps the combo stage,
        /// and the combo window counts from take-off. Returns true if the jump cancelled a recovery.
        /// </summary>
        public bool Jump(float now)
        {
            if (!CanJump(now)) throw new InvalidOperationException("Cannot jump: airborne or the previous move is not cancellable yet.");
            bool cancelled = now < _recoveryEnd - Epsilon;
            _airFrom = now + Balance.JumpStartup;
            _landAt = _airFrom + Balance.AirHangTime;
            _airCap = _airFrom + Balance.AirMaxTime;
            _activeEnd = _recoveryEnd = _airFrom;
            return cancelled;
        }

        /// <summary>Landing time if this outcome is committed at <paramref name="now"/>: air hits keep the player up.</summary>
        public float LandingAfter(CastOutcome outcome, float now) =>
            outcome.Airborne ? Math.Min(Math.Max(_landAt, now + outcome.TimeToHit + Balance.AirFallTime), _airCap) : _landAt;

        /// <summary>Knocked down (e.g. hit by a boss slam): lands, loses the combo and the mark, cannot act for a while.</summary>
        public void Interrupt(float now, float duration)
        {
            _chain.Clear();
            _mark = null;
            if (_landAt > now) _landAt = now;
            _activeEnd = _recoveryEnd = now + duration;
        }

        /// <summary>Preview the outcome of casting this skill at <paramref name="now"/>, without changing state.</summary>
        public CastOutcome Evaluate(SkillDef skill, float now)
        {
            bool continues = _chain.Count > 0 && _chain.Count < 3 && now - _recoveryEnd <= Balance.ComboWindow;
            int stage = continues ? _chain.Count + 1 : 1;
            bool swapping = skill.IsMain != CurrentIsMain;
            bool cancelled = CancelsEnabled && now < _recoveryEnd - Epsilon;

            float stageMult = skill.Weapon.Profile.StageMultiplier(stage);
            if (stage > 1) stageMult *= 1f + PerfectTimingRate * Balance.RhythmBonus;
            if (cancelled) stageMult *= 1f + PerfectCancelRate * Balance.PerfectCancelBonus;

            bool airborne = IsAirborne(now);
            bool airBonus = airborne && skill.Weapon.HasAirBonus;
            if (airBonus) stageMult *= Balance.AirSkillBonus;

            float startupMult = 1f;
            bool payoff = false, pureChain = false;
            if (stage == 3)
            {
                bool allSameSlot = _chain[0].IsMain == skill.IsMain && _chain[1].IsMain == skill.IsMain;
                startupMult = allSameSlot ? Balance.FlowSlowStartup : Balance.FlowFastStartup;

                if (_chain[1].IsMain != skill.IsMain) stageMult *= Balance.RearHandBonus;

                if (allSameSlot)
                {
                    int distinct = _chain.Concat(new[] { skill }).SelectMany(s => s.Elements.Distinct).Distinct().Count();
                    if (distinct == 1)
                    {
                        pureChain = true;
                        stageMult *= Balance.PureChainBonus;
                    }
                }

                if (now <= _staggeredUntil)
                {
                    payoff = true;
                    stageMult *= Balance.StaggerPayoffBonus;
                }
            }

            bool swapCancel = cancelled && swapping;
            if (swapCancel) startupMult *= Balance.SwapCancelStartupFactor;

            var phases = skill.Weapon.Phases;
            var outcome = new CastOutcome
            {
                Stage = stage,
                StageMultiplier = stageMult,
                SwapMultiplier = 1f,
                StaggerPayoff = payoff,
                PureChain = pureChain,
                Airborne = airborne,
                AirBonus = airBonus,
                EarlySwap = swapping && stage == 2,
                LateSwap = swapping && stage == 3,
                CancelledRecovery = cancelled,
                SwapCancel = swapCancel,
                Startup = phases.Startup * startupMult,
                Active = phases.Active,
                Recovery = phases.Recovery
            };

            // Swap bonus: consume the previous skill's mark from the other slot.
            if (_mark != null && swapping && now - _markTime <= Balance.MarkDuration
                && _mark.IsMain != skill.IsMain && _mark.Key != skill.Key)
            {
                float tierBoost = 1f;
                if (!skill.IsMain)
                {
                    float tier = Balance.SlotTier(skill.Slot);
                    float boosted = skill.Slot == Slot.Sub ? Balance.SwapSubTier : tier + Balance.SwapCrossSubTierAdd;
                    tierBoost = boosted / tier;
                }
                if (outcome.EarlySwap)
                {
                    outcome.Borrowed = _mark;
                    outcome.BorrowFraction = Balance.SwapBorrowFraction;
                }
                outcome.IsSwapCombo = true;
                outcome.SwapMultiplier = Math.Min(Relation(_mark.Elements, skill.Elements) * tierBoost, Balance.SwapBonusCap);
            }

            if (stage == 3)
                outcome.CompletedPath = new[] { _chain[0], _chain[1], skill };

            return outcome;
        }

        /// <summary>Cast the skill at <paramref name="now"/>: returns its outcome and updates stage, phases, marks and stagger.</summary>
        public CastOutcome Commit(SkillDef skill, float now)
        {
            if (now < NextSkillTime - Epsilon)
                throw new InvalidOperationException("The previous move has not finished its active phase (or recovery, with cancels off).");
            if (skill.IsMain != CurrentIsMain && !CanSwap(now))
                throw new InvalidOperationException("Swap is on cooldown.");
            if (!CanCast(skill, now))
                throw new InvalidOperationException($"{skill.Weapon.Id} cannot be used in the air.");

            var outcome = Evaluate(skill, now);
            _landAt = LandingAfter(outcome, now);

            if (skill.IsMain != CurrentIsMain)
            {
                _lastSwapTime = now;
                CurrentIsMain = skill.IsMain;
            }

            if (outcome.Stage == 1) _chain.Clear();
            _chain.Add(skill);
            if (outcome.Stage == 3) _chain.Clear();

            _activeEnd = now + outcome.Startup + outcome.Active;
            _recoveryEnd = _activeEnd + outcome.Recovery;

            if (outcome.Stage == 2 && TargetStaggerable)
                _staggeredUntil = _activeEnd + Balance.StaggerDuration;

            _mark = skill;
            _markTime = now;
            return outcome;
        }

        /// <summary>
        /// Basic attacks and specials use time but neither advance nor reset the stage; only the window does.
        /// Specials may cancel any phase; basic attacks should start after <see cref="IdleTime"/>.
        /// </summary>
        public void OnOtherAction(bool isMain, float now, float duration)
        {
            if (isMain != CurrentIsMain)
            {
                if (!CanSwap(now)) throw new InvalidOperationException("Swap is on cooldown.");
                _lastSwapTime = now;
                CurrentIsMain = isMain;
            }
            _activeEnd = _recoveryEnd = now + duration;
        }

        public static float Relation(ElementSet a, ElementSet b)
        {
            int shared = a.SharedDistinctCount(b);
            if (shared > 0) return 1f + Balance.SharedElementBonus * shared;
            if (Reactions.BestBetween(a, b) != ReactionRule.None) return Balance.CrossReactionBonus;
            return Balance.NoRelationBonus;
        }
    }
}
