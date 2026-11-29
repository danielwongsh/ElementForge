using System;

namespace GameCore
{
    /// <summary>
    /// Craft gauge for special skills: filled by swap combos and completed paths.
    /// One charge per full gauge (max 2), 30 s cooldown, max 3 uses per fight,
    /// and the Special button glows for 3 s after an equipped path completes.
    /// </summary>
    public sealed class SpecialGauge
    {
        private float _gauge;
        private float _readyAt;
        private float _glowUntil = float.NegativeInfinity;

        public int Charges { get; private set; }
        public int UsesThisFight { get; private set; }
        public float Gauge => _gauge;

        public void OnCast(CastOutcome outcome, bool pathEquipped, float now)
        {
            if (outcome.IsSwapCombo) Add(Balance.GaugePerSwapCombo);
            if (outcome.CompletedPath != null)
            {
                Add(Balance.GaugePerCompletedPath);
                if (pathEquipped) _glowUntil = now + Balance.SpecialGlowWindow;
            }
        }

        public bool CanUse(float now) =>
            Charges > 0
            && now >= _readyAt
            && now <= _glowUntil
            && UsesThisFight < Balance.SpecialMaxUsesPerFight;

        public void Use(float now)
        {
            if (!CanUse(now)) throw new InvalidOperationException("Special skill is not available.");
            Charges--;
            UsesThisFight++;
            _readyAt = now + Balance.SpecialCooldown;
            _glowUntil = float.NegativeInfinity;
        }

        private void Add(float amount)
        {
            if (Charges >= Balance.SpecialMaxCharges) return;
            _gauge += amount;
            while (_gauge >= Balance.GaugePerCharge && Charges < Balance.SpecialMaxCharges)
            {
                _gauge -= Balance.GaugePerCharge;
                Charges++;
            }
            if (Charges >= Balance.SpecialMaxCharges) _gauge = 0f;
        }
    }
}
