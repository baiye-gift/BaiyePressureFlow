using HarmonyLib;
using Manager=UtilityNetworkManager<FlowUtilityNetwork,Vent>;

namespace Baiye.PressureFlow
{
    public sealed class PressurePipePreview:KMonoBehaviour
    {
        public bool Gas;
        int cell=-1;
        bool refreshing;
        static readonly CellOffset[] Neighbors={new CellOffset(-1,0),new CellOffset(1,0),new CellOffset(0,-1),new CellOffset(0,1)};
        ConduitType Type=>Gas?ConduitType.Gas:ConduitType.Liquid;
        ObjectLayer Layer=>Gas?ObjectLayer.GasConduitTile:ObjectLayer.LiquidConduitTile;
        ObjectLayer Replacement=>Gas?ObjectLayer.ReplacementGasConduit:ObjectLayer.ReplacementLiquidConduit;
        protected override void OnSpawn(){base.OnSpawn();Sync(false);}
        public void Sync(bool refresh=true)
        {
            if(refreshing)return;
            int next=Grid.PosToCell(this);if(next==cell)return;
            PressureRegistry.Bind(Type,(Manager)Conduit.GetNetworkManager(Type));
            int old=cell;if(old>=0)PressureRegistry.UnregisterPreview(Type,old);
            cell=next;PressureRegistry.RegisterPreview(Type,cell);
            if(refresh){refreshing=true;try{RefreshArea(old);RefreshArea(cell);}finally{refreshing=false;}}
        }
        void RefreshArea(int center)
        {
            if(!Grid.IsValidCell(center))return;
            TileVisualizer.RefreshCell(center,Layer,Replacement);
            foreach(var offset in Neighbors){
                int neighbor=Grid.OffsetCell(center,offset);if(Grid.IsValidCell(neighbor))TileVisualizer.RefreshCell(neighbor,Layer,Replacement);
            }
        }
        protected override void OnCleanUp(){int old=cell;cell=-1;PressureRegistry.UnregisterPreview(Type,old);refreshing=true;RefreshArea(old);base.OnCleanUp();}
    }
    // All work is attached to existing placement/visualizer events; no per-frame component.
    [HarmonyPatch(typeof(KAnimGraphTileVisualizer),"OnSpawn")]
    internal static class PressurePreviewSpawn
    {
        static void Prefix(KAnimGraphTileVisualizer __instance,bool ___isPhysicalBuilding){if(!___isPhysicalBuilding)__instance.GetComponent<PressurePipePreview>()?.Sync(false);}
    }
    [HarmonyPatch(typeof(KAnimGraphTileVisualizer),"Refresh")]
    internal static class PressurePreviewRefresh
    {
        static void Prefix(KAnimGraphTileVisualizer __instance,bool ___isPhysicalBuilding){if(!___isPhysicalBuilding)__instance.GetComponent<PressurePipePreview>()?.Sync();}
    }
    [HarmonyPatch(typeof(KAnimGraphTileVisualizer),"UpdateConnections")]
    internal static class PressurePreviewConnections
    {
        static void Prefix(KAnimGraphTileVisualizer __instance,bool ___isPhysicalBuilding){if(!___isPhysicalBuilding)__instance.GetComponent<PressurePipePreview>()?.Sync();}
    }
}
