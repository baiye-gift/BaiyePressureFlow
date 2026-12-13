using UnityEngine;
using Manager = UtilityNetworkManager<FlowUtilityNetwork,Vent>;

namespace Baiye.PressureFlow
{
    public sealed class PressureBuilding : KMonoBehaviour
    {
        public bool Gas;
        public PressureKind Kind;
        ConduitType Type => Gas ? ConduitType.Gas : ConduitType.Liquid;
        int cell = -1, high = -1, low = -1;
        bool registered,barrierRegistered;
        Operational operational;
        Building building;
        ConduitFlow flow;
        KSelectable selectable;
        int linkState = -1;
        static StatusItem missingConnection;
        static readonly Operational.Flag ConnectionFlag = new Operational.Flag("BaiyePressureConnection",Operational.Flag.Type.Requirement);
        protected override void OnSpawn()
        {
            base.OnSpawn();
            // Old serialized markers must not authorize a direct HP/LP edge.
            // PressureAdapter now owns the barrier and directional endpoints.
            if(Kind==PressureKind.Adapter)return;
            building = GetComponent<Building>(); operational = GetComponent<Operational>();
            selectable = GetComponent<KSelectable>();
            flow = Conduit.GetFlowManager(Type);
            PressureRegistry.Bind(Type,(Manager)Conduit.GetNetworkManager(Type));
            cell = Grid.PosToCell(this);
            if (Kind == PressureKind.Pipe) EarlyRegisterPipe();
            else if (Kind == PressureKind.Adapter)
            {
                high = Grid.OffsetCell(cell,building.GetRotatedOffset(new CellOffset(0,0)));
                low = Grid.OffsetCell(cell,building.GetRotatedOffset(new CellOffset(1,0)));
                PressureRegistry.RegisterAdapter(Type,high,low); registered = true;
            }
            else
            {
                if(Kind==PressureKind.Valve||Kind==PressureKind.Shutoff){high=building.GetUtilityInputCell();low=building.GetUtilityOutputCell();PressureRegistry.RegisterBarrier(Type,high,low);barrierRegistered=true;}
                PressureDevices.Register(gameObject);
            }
            if (Kind != PressureKind.Pipe) { flow.onConduitsRebuilt += RefreshPorts; RefreshPorts(); }
        }
        public void EarlyRegisterPipe()
        {
            if (registered || Kind != PressureKind.Pipe) return;
            PressureRegistry.Bind(Type,(Manager)Conduit.GetNetworkManager(Type));
            cell=Grid.PosToCell(this); PressureRegistry.RegisterPipe(Type,cell); registered=true;
        }
        void RefreshPorts()
        {
            bool valid = true;
            int state = 0;
            if (Kind == PressureKind.Adapter)
            {
                bool highOK=flow.HasConduit(high)&&PressureRegistry.IsHigh(Type,high);
                bool lowOK=flow.HasConduit(low)&&!PressureRegistry.IsHigh(Type,low);
                valid=highOK&&lowOK; state=!highOK?1:!lowOK?2:0;
            }
            else
            {
                if (Kind != PressureKind.Pump) valid = flow.HasConduit(building.GetUtilityInputCell()) && PressureRegistry.IsHigh(Type,building.GetUtilityInputCell());
                if (Kind != PressureKind.Vent) valid &= flow.HasConduit(building.GetUtilityOutputCell()) && PressureRegistry.IsHigh(Type,building.GetUtilityOutputCell());
                state=valid?0:1;
            }
            operational?.SetFlag(ConnectionFlag,valid);
            if (state==linkState) return;
            linkState=state;
            if (missingConnection==null)
            {
                missingConnection=new StatusItem("BaiyePressureConnection","{NAME}","{DETAIL}","",StatusItem.IconType.Info,NotificationType.Neutral,false,OverlayModes.None.ID);
                missingConnection.resolveStringCallback=(text,data)=>{var owner=data as PressureBuilding;return text.Replace("{NAME}",owner?.LinkName??"").Replace("{DETAIL}",owner?.LinkDetail??"");};
            }
            selectable?.ToggleStatusItem(missingConnection,state!=0,this);
        }
        string LinkName => linkState==2?PressureText.T("需要普通管道","Standard pipe required"):PressureText.T("需要高压管道","Pressure pipe required");
        string LinkDetail => linkState==2?PressureText.T("将普通管接到标有LP的端口。","Connect a standard pipe to the LP port."):Kind==PressureKind.Adapter?PressureText.T("将高压管接到标有HP的端口。","Connect a pressure pipe to the HP port."):PressureText.T("本建筑的管道接口仅接收同介质的高压管。普通管必须经过转接头。","These ports accept matching pressure pipes. Use an adapter for standard pipes.");
        protected override void OnCleanUp()
        {
            if (flow != null) flow.onConduitsRebuilt -= RefreshPorts;
            if(barrierRegistered)PressureRegistry.UnregisterBarrier(Type,high,low);
            if (registered)
            {
                if (Kind == PressureKind.Pipe) PressureRegistry.UnregisterPipe(Type,cell);
                else if (Kind == PressureKind.Adapter) PressureRegistry.UnregisterAdapter(Type,high,low);
            }
            else PressureDevices.Unregister(gameObject);
            base.OnCleanUp();
        }
    }
}
