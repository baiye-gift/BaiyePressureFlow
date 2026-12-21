using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Manager = UtilityNetworkManager<FlowUtilityNetwork, Vent>;

namespace Baiye.PressureFlow
{
    public static class PressurePatches
    {
        public static event System.Action<ConduitFlow> DirectionsSolved;
        static void DirectionsPostfix(ConduitFlow __instance) {PressureVisualRefresh.Flush(__instance);DirectionsSolved?.Invoke(__instance);}
        static HarmonyMethod Hook(string name)=>new HarmonyMethod(typeof(PressurePatches),name);
        public static void Apply(Harmony harmony)
        {
            try {
                harmony.Patch(Require(typeof(ConduitFlow),"OnUtilityNetworksRebuilt"),postfix:Hook(nameof(DirectionsPostfix)));
                foreach(string n in new[]{"AddElement","IsConduitFull","UpdateConduit","OnDeserialized","FreezeConduitContents","MeltConduitContents"})
                    harmony.Patch(Require(typeof(ConduitFlow),n),transpiler:Hook(nameof(CapacityPatch)));

                // Unity's Mono shares one native body between every reference-type instantiation of
                // UtilityNetworkManager<NetworkType,ItemType>. Patching Update or RebuildNetworks on the
                // closed <FlowUtilityNetwork,Vent> type therefore detours that shared body for the electrical,
                // logic and solid managers too. The detoured body still constructs a FlowUtilityNetwork and
                // calls FlowUtilityNetwork.AddItem on their items, so their networks lists fill with the wrong
                // type and every later GetNetworks()/cast throws InvalidCastException. Only bodies whose IL
                // never touches NetworkType/ItemType may be patched here.
                harmony.Patch(Require(typeof(Manager),"SetConnections"),prefix:Hook(nameof(IntentPrefix)));
                harmony.Patch(Require(typeof(Manager),"AddConnection"),prefix:Hook(nameof(AddPrefix)),postfix:Hook(nameof(LocalPostfix)));
                harmony.Patch(Require(typeof(Manager),"Reconnect"),postfix:Hook(nameof(LocalPostfix)));
                harmony.Patch(Require(typeof(Manager),"GetConnections"),postfix:Hook(nameof(MaskPostfix)));
                harmony.Patch(Require(typeof(Manager),"GetDisplayConnections"),postfix:Hook(nameof(DisplayPostfix)));
                // Pre-rebuild sanitize: marking is O(1) and the shared generic ForceRebuildNetworks body
                // only sets the dirty flag, so this stays safe for foreign managers. The actual scan is
                // flushed once by the FlowUtilityNetwork constructor, before a rebuild assembles the graph.
                harmony.Patch(Require(typeof(Manager),"ForceRebuildNetworks"),postfix:Hook(nameof(RebuildMark)));
                harmony.Patch(RequireCtor(typeof(FlowUtilityNetwork)),prefix:Hook(nameof(FlushBeforeRebuild)));
                harmony.Patch(Require(typeof(KAnimGraphTileVisualizer),"Refresh"),transpiler:Hook(nameof(VisualizerStoragePatch)));
            } catch(Exception e) {harmony.UnpatchAll(harmony.Id);throw new InvalidOperationException("Pressure Flow: unsupported conduit IL; all patches for this owner removed.",e);}
        }
        static MethodInfo Require(Type t,string n)=>AccessTools.Method(t,n)??throw new MissingMethodException(t.FullName,n);
        static MethodBase RequireCtor(Type t)=>AccessTools.Constructor(t)??throw new MissingMethodException(t.FullName,".ctor");
        public static UtilityConnections StoredConnections(IUtilityNetworkMgr manager,int cell,bool physical)
        {
            var mask=manager.GetConnections(cell,physical);
            return physical&&manager is Manager conduit?PressureRegistry.RestoreRequestedMask(conduit,cell,mask):mask;
        }
        // Native overbuild reads GetConnections(false) back into both tiles. Keep
        // requested branches there and filter only the graph used for drawing.
        public static string TileAnimation(IUtilityNetworkMgr manager,int cell,KAnimGraphTileVisualizer tile)
        {
            if(!tile.isPhysicalBuilding || !(manager is Manager conduit))
                return manager.GetVisualizerString(cell);
            // A replacement blueprint can have a different pressure class from
            // the running pipe beneath it. Keep every live branch on that pipe.
            var live=manager.GetConnections(cell,true);
            return manager.GetVisualizerString(live | conduit.GetDisplayConnections(cell));
        }
        public static IEnumerable<CodeInstruction> VisualizerStoragePatch(IEnumerable<CodeInstruction> instructions)
        {
            var codes=new List<CodeInstruction>(instructions);var read=Require(typeof(IUtilityNetworkMgr),"GetConnections");
            var matches=codes.Where(c=>Equals(c.operand,read)).ToArray();
            if(matches.Length!=1)throw new InvalidOperationException("Unexpected visualizer connection storage boundary");
            matches[0].opcode=OpCodes.Call;matches[0].operand=Require(typeof(PressurePatches),nameof(StoredConnections));
            var draw=AccessTools.Method(typeof(IUtilityNetworkMgr),"GetVisualizerString",new[]{typeof(int)});
            int at=codes.FindIndex(c=>Equals(c.operand,draw));
            if(at<0)throw new InvalidOperationException("Unexpected tile animation boundary");
            codes[at].opcode=OpCodes.Call;codes[at].operand=Require(typeof(PressurePatches),nameof(TileAnimation));
            codes.Insert(at,new CodeInstruction(OpCodes.Ldarg_0));
            return codes;
        }
        static bool Local(CodeInstruction c,OpCode op,int index)=>c.opcode==op && (c.operand is LocalBuilder l?l.LocalIndex:Convert.ToInt32(c.operand))==index;
        public static IEnumerable<CodeInstruction> CapacityPatch(IEnumerable<CodeInstruction> instructions,MethodBase __originalMethod)
        {
            var codes=new List<CodeInstruction>(instructions);var max=AccessTools.Field(typeof(ConduitFlow),"MaxMass");
            int[] matches=codes.Select((c,i)=>new{c,i}).Where(x=>x.c.opcode==OpCodes.Ldfld&&Equals(x.c.operand,max)).Select(x=>x.i).ToArray();
            if(matches.Length!=1)throw new InvalidOperationException(__originalMethod.Name+": expected exactly one MaxMass load, found "+matches.Length);
            int at=matches[0];if(codes[at-1].opcode!=OpCodes.Ldarg_0)throw new InvalidOperationException("Unexpected MaxMass receiver");
            string n=__originalMethod.Name;
            if(n=="OnDeserialized") { // Preserve saved positive mass until building identities exist. No silent truncation of old/unknown data.
                codes[at].opcode=OpCodes.Pop;codes[at].operand=null;codes.Insert(at+1,new CodeInstruction(OpCodes.Ldc_R4,float.PositiveInfinity));
            } else {
                codes[at].opcode=n=="UpdateConduit"?OpCodes.Ldloc_S:OpCodes.Ldarg_1;codes[at].operand=n=="UpdateConduit"?(object)(byte)13:null;
                codes.Insert(at+1,new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(PressureRegistry),n=="FreezeConduitContents"||n=="MeltConduitContents"?"CapacityAtIndex":"Capacity")));
            }
            if(n=="UpdateConduit") {
                var locals=__originalMethod.GetMethodBody().LocalVariables;
                if(locals.Count<=22||locals[1].LocalType!=typeof(int)||locals[13].LocalType!=typeof(int)||locals[2].LocalType!=typeof(ConduitFlow.GridNode)||locals[18].LocalType!=typeof(int)||locals[21].LocalType!=typeof(int))throw new InvalidOperationException("Unexpected UpdateConduit local layout");
                int pos=codes.FindIndex(c=>Local(c,OpCodes.Stloc_S,21));
                if(pos<1||!GermConversion(codes[pos-1])||codes.Count(c=>Local(c,OpCodes.Stloc_S,21))!=1)throw new InvalidOperationException("Unexpected germ remainder pattern");
                codes.InsertRange(pos,new[]{new CodeInstruction(OpCodes.Ldarg_0),new CodeInstruction(OpCodes.Ldloc_1),new CodeInstruction(OpCodes.Ldloc_S,(byte)13),new CodeInstruction(OpCodes.Ldloc_2),new CodeInstruction(OpCodes.Ldfld,AccessTools.Field(typeof(ConduitFlow.GridNode),"contents")),new CodeInstruction(OpCodes.Ldfld,AccessTools.Field(typeof(ConduitFlow.ConduitContents),"diseaseCount")),new CodeInstruction(OpCodes.Ldloc_S,(byte)18),new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(PressureRegistry),"RemainingGerms"))});
            }
            return codes;
        }
        static bool GermConversion(CodeInstruction instruction)
        {
            if(instruction.opcode==OpCodes.Conv_I4)return true;
            // Moono replaces float conv.i4 with this call to preserve Mono's overflow semantics.
            // Leave the conversion itself intact; only recognize its equivalent stack boundary.
            if(instruction.opcode!=OpCodes.Call||!(instruction.operand is MethodInfo method))return false;
            var parameters=method.GetParameters();
            return method.IsStatic&&method.Name=="ToInt32"&&method.ReturnType==typeof(int)
                &&method.DeclaringType?.FullName=="OniMoono.Host.MonoConversions"
                &&method.DeclaringType.Assembly.GetName().Name=="OniMoono"
                &&parameters.Length==1&&parameters[0].ParameterType==typeof(double);
        }
        static void IntentPrefix(Manager __instance,int cell,bool is_physical_building,UtilityConnections connections) {if(!is_physical_building)return;PressureRegistry.RecordPhysicalIntent(__instance,cell,connections,false);PressureRegistry.MarkPending(__instance);}
        static void AddPrefix(Manager __instance,int cell,bool is_physical_building,ref UtilityConnections new_connection) {if(is_physical_building){PressureRegistry.RecordPhysicalIntent(__instance,cell,new_connection,true);new_connection=PressureRegistry.Filter(__instance,cell,new_connection);PressureRegistry.MarkPending(__instance);} }
        static void LocalPostfix(Manager __instance,int cell)=>PressureRegistry.NormalizeLocal(__instance,cell);
        // O(1) request marker; the scan runs once in FlushBeforeRebuild, so bulk topology changes stay linear.
        static void RebuildMark(Manager __instance)=>PressureRegistry.MarkPending(__instance);
        static void FlushBeforeRebuild()=>PressureRegistry.FlushPending();
        static void MaskPostfix(Manager __instance,int cell,bool is_physical_building,ref UtilityConnections __result)=>__result=is_physical_building?PressureRegistry.Filter(__instance,cell,__result):PressureRegistry.RestoreRequestedMask(__instance,cell,__result);
        static void DisplayPostfix(Manager __instance,int cell,ref UtilityConnections __result)=>__result=PressureRegistry.FilterVisual(__instance,cell,PressureRegistry.RestoreRequestedMask(__instance,cell,__result));
    }
}
