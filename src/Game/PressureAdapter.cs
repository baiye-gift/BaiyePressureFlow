using System;
using KSerialization;
using UnityEngine;
using Manager=UtilityNetworkManager<FlowUtilityNetwork,Vent>;

namespace Baiye.PressureFlow
{
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class PressureAdapter:KMonoBehaviour,ISidescreenButtonControl
    {
        [Serialize] bool highToLow=true;
        public bool Gas;
        public bool HighToLow=>highToLow;
        public static CellOffset InputOffset(bool highToLow)=>new CellOffset(highToLow?0:1,0);
        public static CellOffset OutputOffset(bool highToLow)=>new CellOffset(highToLow?1:0,0);
        ConduitType Type=>Gas?ConduitType.Gas:ConduitType.Liquid;
        ConduitFlow flow;Manager manager;GameObject owner;
        KBatchedAnimController anim;KSelectable selectable;
        FlowUtilityNetwork.NetworkItem inputItem,outputItem;
        int high=-1,low=-1,input=-1,output=-1;
        bool barrier,ownsPorts;
        Action<float> updater;
        enum State { Empty,Flowing,MissingPipe,WrongPipe,EndpointBusy,Blocked }
        State state=(State)(-1);string detail="";
        static StatusItem status;
        protected override void OnSpawn()
        {
            base.OnSpawn();owner=gameObject;
            var building=GetComponent<Building>();anim=GetComponent<KBatchedAnimController>();selectable=GetComponent<KSelectable>();
            int cell=Grid.PosToCell(this);
            high=Grid.OffsetCell(cell,building.GetRotatedOffset(new CellOffset(0,0)));
            low=Grid.OffsetCell(cell,building.GetRotatedOffset(new CellOffset(1,0)));
            flow=Conduit.GetFlowManager(Type);manager=(Manager)Conduit.GetNetworkManager(Type);PressureRegistry.Bind(Type,manager);
            PressureRegistry.RegisterBarrier(Type,high,low);barrier=true;
            flow.onConduitsRebuilt+=RefreshPorts;
            updater=ConduitUpdate;flow.AddConduitUpdater(updater);
            RefreshAnimation();RefreshPorts();
        }
        public void SetDirection(bool value)
        {
            if(highToLow==value)return;
            ReleasePorts();highToLow=value;state=(State)(-1);
            RefreshAnimation();RefreshPorts();
        }
        void RefreshAnimation()
        {
            // Only change the needle when the transfer state or direction changes.
            bool blocked=state==State.Blocked || state==State.EndpointBusy;
            if(highToLow) anim?.Play(state==State.Flowing?"arrow_ltr_flow":blocked?"arrow_ltr_blocked":"arrow_ltr");
            else anim?.Play(state==State.Flowing?"arrow_rtl_flow":blocked?"arrow_rtl_blocked":"arrow_rtl");
        }
        void ReleasePorts()
        {
            if(manager!=null){
                if(!ReferenceEquals(inputItem,null)&&ReferenceEquals(manager.GetEndpoint(input),inputItem))manager.RemoveFromNetworks(input,inputItem,true);
                if(!ReferenceEquals(outputItem,null)&&ReferenceEquals(manager.GetEndpoint(output),outputItem))manager.RemoveFromNetworks(output,outputItem,true);
            }
            PressureDevices.UnregisterAdapterEndpoint(inputItem);PressureDevices.UnregisterAdapterEndpoint(outputItem);
            inputItem=null;outputItem=null;ownsPorts=false;
        }
        void RefreshPorts()
        {
            if(flow==null||manager==null)return;
            bool present=flow.HasConduit(high)&&flow.HasConduit(low);
            bool correct=PressureRegistry.IsHigh(Type,high)&&!PressureRegistry.IsHigh(Type,low);
            bool owned=ownsPorts&&ReferenceEquals(manager.GetEndpoint(input),inputItem)&&ReferenceEquals(manager.GetEndpoint(output),outputItem);
            if(present&&correct&&owned)return;
            ReleasePorts();input=highToLow?high:low;output=highToLow?low:high;
            bool free=ReferenceEquals(manager.GetEndpoint(input),null)&&ReferenceEquals(manager.GetEndpoint(output),null);
            if(present&&correct&&free){
                inputItem=new FlowUtilityNetwork.NetworkItem(Type,Endpoint.Sink,input,owner);
                outputItem=new FlowUtilityNetwork.NetworkItem(Type,Endpoint.Source,output,owner);
                PressureDevices.RegisterAdapterEndpoint(inputItem,highToLow);PressureDevices.RegisterAdapterEndpoint(outputItem,!highToLow);
                manager.AddToNetworks(input,inputItem,true);manager.AddToNetworks(output,outputItem,true);
                ownsPorts=ReferenceEquals(manager.GetEndpoint(input),inputItem)&&ReferenceEquals(manager.GetEndpoint(output),outputItem);
                if(!ownsPorts){ReleasePorts();free=false;}
            }
            SetState(!present?State.MissingPipe:!correct?State.WrongPipe:!free?State.EndpointBusy:State.Empty);
        }
        void ConduitUpdate(float dt)
        {
            if(flow==null||manager==null||dt<=0)return;
            if(!ownsPorts||!ReferenceEquals(manager.GetEndpoint(input),inputItem)||!ReferenceEquals(manager.GetEndpoint(output),outputItem)||
                !flow.HasConduit(high)||!flow.HasConduit(low)||!PressureRegistry.IsHigh(Type,high)||PressureRegistry.IsHigh(Type,low))RefreshPorts();
            if(!ownsPorts)return;
            var source=flow.GetContents(input);
            if(source.mass<=0){SetState(State.Empty);return;}
            float moved=PressureRegistry.TransferAcrossAdapter(flow,input,output,source.mass);
            SetState(moved>0?State.Flowing:State.Blocked);
        }
        string DirectionText=>highToLow?"HP → LP":"LP → HP";
        void SetState(State value)
        {
            if(state==value)return;state=value;RefreshAnimation();
            // Status strings and selectable updates occur only at state/direction changes.
            if(ReferenceEquals(selectable,null))return;
            detail=DirectionText+"\n"+StateText;
            if(status==null){status=new StatusItem("BaiyeAdapterState","{DETAIL}","{DETAIL}","",StatusItem.IconType.Info,NotificationType.Neutral,false,OverlayModes.None.ID);status.resolveStringCallback=(text,data)=>text.Replace("{DETAIL}",(data as PressureAdapter)?.detail??"");}
            selectable.ToggleStatusItem(status,true,this);
        }
        string StateText {
            get {switch(state){
                case State.MissingPipe:return PressureText.T("HP 与 LP 两端都需要管道。","Both HP and LP ports require pipes.");
                case State.WrongPipe:return PressureText.T("HP 端需高压管，LP 端需普通管。","HP requires a pressure pipe; LP requires a standard pipe.");
                case State.EndpointBusy:return PressureText.T("端口已被其他设备占用，已暂停。","A port is occupied by another device; transfer paused.");
                case State.Blocked:return PressureText.T("出口已满或物质不兼容，已暂停。","Outlet full or containing another material; transfer paused.");
                case State.Flowing:return PressureText.T("按设定方向分包输送，无耗电、无内部储存。","Transferring packets in the selected direction; no power or internal storage.");
                default:return PressureText.T("等待入口流体。","Waiting for inlet fluid.");
            }}
        }
        public string SidescreenTitle=>PressureText.T("转接方向","Adapter direction");
        public string SidescreenButtonText=>PressureText.T("切换为 ","Switch to ")+(highToLow?"LP → HP":"HP → LP");
        public string SidescreenButtonTooltip=>PressureText.T("当前方向：","Current direction: ")+DirectionText+"\n"+StateText+"\n"+PressureText.T("切向不会改动管中流体。HP/LP 端规格与建筑旋转后的位置固定。","Changing direction preserves pipe contents. HP/LP port classes remain fixed when the building rotates.");
        public bool SidescreenEnabled()=>true;
        public bool SidescreenButtonInteractable()=>true;
        public void OnSidescreenButtonPressed()=>SetDirection(!highToLow);
        public void SetButtonTextOverride(ButtonMenuTextOverride textOverride){}
        public int HorizontalGroupID()=>-1;
        public int ButtonSideScreenSortOrder()=>0;
        protected override void OnCleanUp()
        {
            if(flow!=null){flow.onConduitsRebuilt-=RefreshPorts;if(updater!=null)flow.RemoveConduitUpdater(updater);}
            ReleasePorts();if(barrier)PressureRegistry.UnregisterBarrier(Type,high,low);
            base.OnCleanUp();
        }
    }
}
