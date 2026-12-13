using HarmonyLib;
using PeterHan.PLib.Core;
using PeterHan.PLib.Options;

namespace Baiye.PressureFlow
{
    public sealed class PressureMod : KMod.UserMod2
    {
        public override void OnLoad(Harmony harmony)
        {
            base.OnLoad(harmony);
            PressureText.Register(); PUtil.InitLibrary();
            new POptions().RegisterOptions(this,typeof(PressureOptions)); PressureOptions.Load();
            try { PressurePatches.Apply(harmony); PressureDeviceGuards.Apply(harmony); PressureSidebarBinding.Apply(harmony); PressureCompatibility.Apply(harmony); }
            catch { harmony.UnpatchAll(harmony.Id); throw; }
        }
    }
    [HarmonyPatch(typeof(Db),nameof(Db.Initialize))]
    internal static class PressureRegistration
    {
        static void Prefix()=>PressureCompatibility.RetryLoadedMods();
        static void Postfix()
        {
            PressureText.Register();
            foreach (var spec in PressureCatalog.All)
            {
                ModUtil.AddBuildingToPlanScreen((HashedString)spec.Category,spec.Id);
                var tech=Db.Get().Techs.TryGetTechForTechItem(spec.Gas ? GasValveConfig.ID : LiquidValveConfig.ID);
                if (tech!=null&&!tech.unlockedItemIDs.Contains(spec.Id)) tech.unlockedItemIDs.Add(spec.Id);
            }
        }
    }
    [HarmonyPatch(typeof(Game),"OnCleanUp")]
    internal static class PressureGameCleanup
    {
        static void Postfix() { PressureRegistry.Clear(); PressureDevices.Clear(); }
    }
    [HarmonyPatch(typeof(Conduit),"OnSpawn")]
    internal static class PressurePipeEarlyRegistration
    {
        static void Prefix(Conduit __instance) => __instance.GetComponent<PressureBuilding>()?.EarlyRegisterPipe();
    }
}
