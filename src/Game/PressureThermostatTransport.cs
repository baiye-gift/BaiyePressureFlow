using System;
namespace Baiye.PressureFlow
{
    public enum ThermostatState {Off,MissingPipe,MixedPorts,Empty,WrongMedium,PhaseRange,OutletBusy,Blocked,Heating,Cooling,Passthrough,EndpointBusy}
    public readonly struct ThermostatStep
    {
        public ThermostatState State {get;} public float Mass {get;}
        public bool Active=>Mass>0&&(State==ThermostatState.Heating||State==ThermostatState.Cooling);
        public ThermostatStep(ThermostatState state,float mass=0){State=state;Mass=mass;}
    }
    public static class PressureThermostatTransport
    {
        public static ThermostatStep Step(ConduitFlow flow,int input,int output,float target,bool powered,bool correctMedium,float low,float high,float dt)
        {
            if(!flow.HasConduit(input)||!flow.HasConduit(output))return new ThermostatStep(ThermostatState.MissingPipe);
            if(PressureRegistry.IsHigh(PressureRegistry.TypeOf(flow),input)!=PressureRegistry.IsHigh(PressureRegistry.TypeOf(flow),output))return new ThermostatStep(ThermostatState.MixedPorts);
            if(!powered)return new ThermostatStep(ThermostatState.Off);
            var source=flow.GetContents(input);if(source.mass<=0)return new ThermostatStep(ThermostatState.Empty);
            if(!correctMedium)return new ThermostatStep(ThermostatState.WrongMedium);
            if(!ThermostatRules.TargetAllowed(target,low,high))return new ThermostatStep(ThermostatState.PhaseRange);
            var dest=flow.GetContents(output);
            if(dest.mass>0&&ThermostatRules.NeedsConditioning(dest.temperature,target))return new ThermostatStep(ThermostatState.OutletBusy);
            float rate=PressureRegistry.Capacity(flow,input);float moved=PressureRegistry.TransferConditioned(flow,input,output,rate*Math.Max(0,dt),target);
            if(moved<=0)return new ThermostatStep(ThermostatState.Blocked);
            return new ThermostatStep(!ThermostatRules.NeedsConditioning(source.temperature,target)?ThermostatState.Passthrough:source.temperature<target?ThermostatState.Heating:ThermostatState.Cooling,moved);
        }
    }
}
