using System;
using HarmonyLib;

namespace Baiye.PressureFlow
{
    // Native SetTarget writes the displayed, range-clipped value back to the control.
    // Binding a sidebar must preserve the saved target; later user edits still apply.
    public static class PressureSidebarBinding
    {
        public static void Apply(Harmony harmony)
        {
            var target=AccessTools.Method(typeof(SliderSet),"SetTarget",new[]{typeof(ISliderControl),typeof(int)});
            if(target==null)throw new MissingMethodException("SliderSet.SetTarget(ISliderControl,int)");
            harmony.Patch(target,
                prefix:new HarmonyMethod(typeof(PressureSidebarBinding),nameof(Prefix)),
                postfix:new HarmonyMethod(typeof(PressureSidebarBinding),nameof(Postfix)),
                finalizer:new HarmonyMethod(typeof(PressureSidebarBinding),nameof(Finalizer)));
        }
        static void Prefix(ISliderControl __0,out PressureThermostat __state)
        {
            __state=__0 as PressureThermostat;__state?.BeginSidebarBinding();
        }
        static void Postfix(PressureThermostat __state)=>__state?.EndSidebarBinding();
        static Exception Finalizer(Exception __exception,PressureThermostat __state)
        {
            if(__exception!=null)__state?.EndSidebarBinding();
            return __exception;
        }
    }
}
