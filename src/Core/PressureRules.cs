using System;

namespace Baiye.PressureFlow
{
    /// <summary>Shared finite bounds; no simulation or UI dependencies.</summary>
    public static class PressureRules
    {
        public static float BaseMass(bool gas) => gas ? 1f : 10f;
        public static float Capacity(bool gas, bool high) => BaseMass(gas) * (high ? 20f : 1f);
        public static float ClampMultiplier(float value) => Finite(value) ? Math.Max(1f, Math.Min(20f, value)) : 1f;
        public static float ClampPower(float value) => Finite(value) ? Math.Max(1f, Math.Min(20f, value)) : 5f;
        public static float WholeMultiplier(float value) => (float)Math.Round(ClampMultiplier(value), MidpointRounding.AwayFromZero);
        public static float PumpRate(bool gas, float multiplier) => (gas ? .5f : 10f) * ClampMultiplier(multiplier);
        public static float Power(float multiplier, float maximumPowerMultiplier)
            => 240f * (1f + (ClampMultiplier(multiplier) - 1f) * (ClampPower(maximumPowerMultiplier) - 1f) / 19f);
        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
