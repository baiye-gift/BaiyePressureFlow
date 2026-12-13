using System;
using KSerialization;
using UnityEngine;
using Manager=UtilityNetworkManager<FlowUtilityNetwork,Vent>;

namespace Baiye.PressureFlow
{
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class PressureThermostat:KMonoBehaviour,ISingleSliderControl
    {
        [Serialize] float targetKelvin=ThermostatRules.DefaultTarget;
        public bool Gas;
        public float TargetKelvin=>ThermostatRules.ClampTarget(targetKelvin);
        ConduitType Type=>Gas?ConduitType.Gas:ConduitType.Liquid;
        ConduitFlow flow;Manager manager;Operational operational;EnergyConsumer energy;KBatchedAnimController anim;KSelectable selectable;
        FlowUtilityNetwork.NetworkItem inputItem,outputItem;
        int input=-1,output=-1;bool barrier,ownsPorts,highOwner;
        Action<float> updater;
        bool refreshingSlider;int sidebarBindingDepth;
        Element material;SimHashes lastElement;
        ThermostatState state=(ThermostatState)(-1);string detail="";HashedString currentClip;
        static StatusItem status;
        static readonly Operational.Flag Ports=new Operational.Flag("BaiyeThermostatPorts",Operational.Flag.Type.Requirement);
        protected override void OnSpawn()
        {
            base.OnSpawn();targetKelvin=TargetKelvin;
            var building=GetComponent<Building>();operational=GetComponent<Operational>();energy=GetComponent<EnergyConsumer>();anim=GetComponent<KBatchedAnimController>();selectable=GetComponent<KSelectable>();
            energy.BaseWattageRating=Gas?PressureOptions.GasThermostatPower:PressureOptions.LiquidThermostatPower;
            flow=Conduit.GetFlowManager(Type);manager=(Manager)Conduit.GetNetworkManager(Type);PressureRegistry.Bind(Type,manager);
            input=building.GetUtilityInputCell();output=building.GetUtilityOutputCell();
            inputItem=new FlowUtilityNetwork.NetworkItem(Type,Endpoint.Sink,input,gameObject);outputItem=new FlowUtilityNetwork.NetworkItem(Type,Endpoint.Source,output,gameObject);
            PressureRegistry.RegisterBarrier(Type,input,output);barrier=true;
            flow.onConduitsRebuilt+=RefreshPorts;Subscribe((int)GameHashes.CopySettings,Copy);Subscribe((int)GameHashes.OperationalChanged,OperationalChanged);
            updater=ConduitUpdate;flow.AddConduitUpdater(updater);RefreshPorts();
        }
        void ReleasePorts()
        {
            if(manager==null)return;
            if(!ReferenceEquals(inputItem,null)&&ReferenceEquals(manager.GetEndpoint(input),inputItem))manager.RemoveFromNetworks(input,inputItem,true);
            if(!ReferenceEquals(outputItem,null)&&ReferenceEquals(manager.GetEndpoint(output),outputItem))manager.RemoveFromNetworks(output,outputItem,true);
            ownsPorts=false;
        }
        void RefreshPorts()
        {
            bool present=flow.HasConduit(input)&&flow.HasConduit(output),high=PressureRegistry.IsHigh(Type,input);
            bool same=high==PressureRegistry.IsHigh(Type,output);
            bool owned=ReferenceEquals(manager.GetEndpoint(input),inputItem)&&ReferenceEquals(manager.GetEndpoint(output),outputItem);
            if(present&&same&&ownsPorts&&owned&&high==highOwner){operational.SetFlag(Ports,true);return;}
            ReleasePorts();PressureDevices.UnregisterDevice(gameObject);highOwner=high;
            bool free=ReferenceEquals(manager.GetEndpoint(input),null)&&ReferenceEquals(manager.GetEndpoint(output),null);
            if(present&&same&&free){if(high)PressureDevices.RegisterDevice(gameObject);manager.AddToNetworks(input,inputItem,true);manager.AddToNetworks(output,outputItem,true);ownsPorts=true;}
            operational.SetFlag(Ports,ownsPorts);
            SetState(new ThermostatStep(!present?ThermostatState.MissingPipe:!same?ThermostatState.MixedPorts:!free?ThermostatState.EndpointBusy:ThermostatState.Empty));
        }
        void ConduitUpdate(float dt)
        {
            if(!ownsPorts||!ReferenceEquals(manager.GetEndpoint(input),inputItem)||!ReferenceEquals(manager.GetEndpoint(output),outputItem))RefreshPorts();
            if(!ownsPorts){if(UpdateMaterial(ConduitFlow.ConduitContents.Empty))RefreshSelectedRange();return;}
            var source=flow.GetContents(input);
            bool changed=UpdateMaterial(source);
            if(changed&&state==ThermostatState.PhaseRange)state=(ThermostatState)(-1);
            bool correct=material!=null&&(Gas?material.IsGas:material.IsLiquid);
            SetState(PressureThermostatTransport.Step(flow,input,output,TargetKelvin,operational.IsOperational,correct,material?.lowTemp??0,material?.highTemp??0,dt));
            if(changed)RefreshSelectedRange();
        }
        bool UpdateMaterial(ConduitFlow.ConduitContents source)
        {
            if(source.mass<=0){bool changed=material!=null;material=null;lastElement=default;return changed;}
            if(material!=null&&lastElement==source.element)return false;
            lastElement=source.element;material=ElementLoader.FindElementByHash(lastElement);return true;
        }
        internal void BeginSidebarBinding()=>sidebarBindingDepth++;
        internal void EndSidebarBinding(){if(sidebarBindingDepth>0)sidebarBindingDepth--;}
        ThermostatRange SliderRange=>ThermostatRules.DisplayRange(material?.lowTemp??float.NaN,material?.highTemp??float.NaN);
        void RefreshSelectedRange()
        {
            var screen=DetailsScreen.Instance;
            if(screen==null||!ReferenceEquals(screen.target,gameObject))return;
            refreshingSlider=true;try{screen.Refresh(gameObject);}finally{refreshingSlider=false;}
        }
        void SetState(ThermostatStep result)
        {
            operational?.SetActive(result.Active);
            if(result.State==state)return;state=result.State;
            switch(state){
                case ThermostatState.MissingPipe:detail=PressureText.T("入口和出口都需要管道。","Both inlet and outlet require pipes.");break;
                case ThermostatState.MixedPorts:detail=PressureText.T("两端需同为普通管或同为高压管；跨规格请用转接头。","Both ports must use standard pipes or pressure pipes. Use an adapter across classes.");break;
                case ThermostatState.EndpointBusy:detail=PressureText.T("端口已被其他设备占用。","A port is occupied by another device.");break;
                case ThermostatState.PhaseRange:detail=PressureText.T("目标超出当前物质原态范围，已暂停。可用范围：","Target outside the material's original phase. Allowed range: ")+Format(Math.Max(ThermostatRules.MinimumTarget,material.lowTemp+1))+" ~ "+Format(Math.Min(ThermostatRules.MaximumTarget,material.highTemp-1));break;
                case ThermostatState.OutletBusy:detail=PressureText.T("等待出口原有温度的流体排空。","Waiting for the previous-temperature outlet packet to drain.");break;
                case ThermostatState.Blocked:detail=PressureText.T("出口已满或物质不兼容。","Outlet full or containing another material.");break;
                case ThermostatState.WrongMedium:detail=PressureText.T("流体状态与本设备介质不匹配。","Fluid phase does not match this device.");break;
                case ThermostatState.Heating:detail=PressureText.T("正在加热。","Heating.");break;
                case ThermostatState.Cooling:detail=PressureText.T("正在制冷。","Cooling.");break;
                case ThermostatState.Passthrough:detail=PressureText.T("原温直通，无调温工作功耗。","Target-temperature pass-through; no active conditioning draw.");break;
                default:detail=PressureText.T("等待流体或供电、启用和自动化条件。","Waiting for fluid or power, enable and automation conditions.");break;
            }
            if(status==null){status=new StatusItem("BaiyeThermostatState","{DETAIL}","{DETAIL}","",StatusItem.IconType.Info,NotificationType.Neutral,false,OverlayModes.None.ID);status.resolveStringCallback=(text,data)=>text.Replace("{DETAIL}",(data as PressureThermostat)?.detail??"");}
            selectable?.ToggleStatusItem(status,true,this);
            HashedString clip=state==ThermostatState.Heating?"heating":state==ThermostatState.Cooling?"cooling":state==ThermostatState.Passthrough?"passthrough":state==ThermostatState.Empty?"on":state==ThermostatState.Off?"off":"blocked";
            if(clip!=currentClip){currentClip=clip;anim?.Play(clip);}
        }
        void OperationalChanged(object data){if(operational!=null&&!operational.IsOperational)SetState(new ThermostatStep(ThermostatState.Off));}
        void Copy(object data){var other=(data as GameObject)?.GetComponent<PressureThermostat>();if(other!=null)SetTarget(other.TargetKelvin);}
        void SetTarget(float value){targetKelvin=ThermostatRules.ClampTarget(value);if(state==ThermostatState.PhaseRange)state=(ThermostatState)(-1);}
        static string Format(float kelvin)=>GameUtil.GetConvertedTemperature(kelvin).ToString("0.0")+GameUtil.GetTemperatureUnitSuffix();
        public string SliderTitleKey=>"STRINGS.BAIYEPRESSURE.TEMPERATURE.NAME";
        public string SliderUnits=>GameUtil.GetTemperatureUnitSuffix();
        public int SliderDecimalPlaces(int index)=>1;
        public float GetSliderMin(int index)=>GameUtil.GetConvertedTemperature(SliderRange.Minimum);
        public float GetSliderMax(int index)=>GameUtil.GetConvertedTemperature(SliderRange.Maximum);
        public float GetSliderValue(int index)=>GameUtil.GetConvertedTemperature(TargetKelvin);
        public void SetSliderValue(float value,int index){if(!refreshingSlider&&sidebarBindingDepth==0)SetTarget(GameUtil.GetTemperatureConvertedToKelvin(value));}
        public string GetSliderTooltipKey(int index)=>"STRINGS.BAIYEPRESSURE.TEMPERATURE.TOOLTIP";
        string PortTemperature(int cell)
        {
            if(flow==null||!flow.HasConduit(cell))return PressureText.T("未连接","Disconnected");
            var contents=flow.GetContents(cell);return contents.mass>0?Format(contents.temperature):PressureText.T("无流体","Empty");
        }
        public string GetSliderTooltip(int index)=>PressureText.T("目标出口：","Target outlet: ")+Format(TargetKelvin)+"\n"+PressureText.T("入口：","Inlet: ")+PortTemperature(input)+"\n"+PressureText.T("出口：","Outlet: ")+PortTemperature(output)+"\n"+(material==null?PressureText.T("等待流体；当前显示常用范围：","Waiting for fluid; showing common range: "):PressureText.T("当前物质物态范围：","Current material phase range: "))+Format(SliderRange.Minimum)+" ~ "+Format(SliderRange.Maximum)+"\n"+detail+"\n"+PressureText.T("调温功率：","Conditioning power: ")+(Gas?PressureOptions.GasThermostatPower:PressureOptions.LiquidThermostatPower).ToString("0")+" W";
        protected override void OnCleanUp()
        {
            if(flow!=null){flow.onConduitsRebuilt-=RefreshPorts;if(updater!=null)flow.RemoveConduitUpdater(updater);}
            Unsubscribe((int)GameHashes.CopySettings,Copy);Unsubscribe((int)GameHashes.OperationalChanged,OperationalChanged);
            operational?.SetActive(false);ReleasePorts();PressureDevices.UnregisterDevice(gameObject);
            if(barrier)PressureRegistry.UnregisterBarrier(Type,input,output);
            base.OnCleanUp();
        }
    }
}
