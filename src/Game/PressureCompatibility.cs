using System;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace Baiye.PressureFlow
{
    public static class PressureCompatibility
    {
        static Harmony owner;
        static bool warned;
        public static bool Apply(Harmony harmony)
        {
            owner=harmony;
            // Optional: never load or distribute a third-party assembly. Retry at Db
            // initialization after all enabled mod DLLs have loaded, regardless of order.
            var assembly=AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a=>a.GetName().Name=="RonivansLegacy_ChemicalProcessing");
            if(assembly==null)return false;
            var type=assembly.GetType("RonivansLegacy_ChemicalProcessing.Content.Scripts.HighPressureConduitRegistration");
            var target=type==null?null:AccessTools.Method(type,"GetMaxConduitCapacityAt",new[]{typeof(int),typeof(ConduitType),typeof(bool)});
            if(target==null||!target.IsStatic||target.ReturnType!=typeof(float)){
                if(!warned){warned=true;Debug.LogWarning("[BaiyePressureFlow] Ronivan pressure capacity API changed; compatibility hook unavailable.");}
                return false;
            }
            var hook=AccessTools.Method(typeof(PressureCompatibility),nameof(RonivanCapacity));
            if(Harmony.GetPatchInfo(target)?.Postfixes.Any(p=>p.owner==harmony.Id&&p.PatchMethod==hook)==true)return true;
            harmony.Patch(target,postfix:new HarmonyMethod(hook));
            Debug.Log("[BaiyePressureFlow] Ronivan pressure capacity compatibility enabled.");
            return true;
        }
        internal static void RetryLoadedMods(){if(owner!=null)Apply(owner);}
        static void RonivanCapacity(int __0,ConduitType __1,bool __2,ref float __result)
        {
            // The third argument selects bridge identity; a pipe on the same cell
            // must never lend its capacity to an unrelated crossing bridge.
            if(!__2&&PressureRegistry.IsHigh(__1,__0))__result=PressureRules.Capacity(__1==ConduitType.Gas,true);
        }
    }
}
