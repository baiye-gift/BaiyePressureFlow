using System;
namespace Baiye.PressureFlow
{
    public readonly struct ThermostatRange
    {
        public readonly float Minimum,Maximum;
        public ThermostatRange(float minimum,float maximum){Minimum=minimum;Maximum=maximum;}
    }
    public static class ThermostatRules
    {
        public const float DefaultTarget=298.15f,MinimumTarget=1f,MaximumTarget=10000f,PhaseMargin=1f,Tolerance=.05f;
        static bool Finite(float value)=>!float.IsNaN(value)&&!float.IsInfinity(value);
        public static float ClampTarget(float kelvin)=>Finite(kelvin)?Math.Max(MinimumTarget,Math.Min(MaximumTarget,kelvin)):DefaultTarget;
        public static float ClampWatts(float value,float fallback)=>Finite(value)?Math.Max(0,Math.Min(10000,value)):fallback;
        public static bool TargetAllowed(float target,float low,float high)=>Finite(target)&&target>=MinimumTarget&&target<=MaximumTarget&&!float.IsNaN(low)&&!float.IsNaN(high)&&target>=low+PhaseMargin&&target<=high-PhaseMargin;
        public static bool NeedsConditioning(float actual,float target)=>!Finite(actual)||!Finite(target)||Math.Abs(actual-target)>Tolerance;
        public static ThermostatRange DisplayRange(float low,float high)
        {
            float minimum=Math.Max(MinimumTarget,low+PhaseMargin),maximum=Math.Min(MaximumTarget,high-PhaseMargin);
            return !float.IsNaN(minimum)&&!float.IsNaN(maximum)&&minimum<maximum?new ThermostatRange(minimum,maximum):new ThermostatRange(223.15f,473.15f);
        }
    }
}
