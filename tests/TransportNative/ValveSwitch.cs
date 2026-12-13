using System;
using HarmonyLib;
using Baiye.PressureFlow;

static partial class Program
{
 static void ValveSwitchTests()
 {
  Test("manual valve close stops native high flow and reopen retains the configured rate in both media",()=>{
   var type=typeof(PressureMod).Assembly.GetType("Baiye.PressureFlow.PressureValveControl");Assert(type!=null,"valve switch missing");
   var host=new Harmony("Baiye.PressureFlow.ValveSwitchHost");host.Patch(AccessTools.PropertyGetter(typeof(Game),"Instance"),prefix:new HarmonyMethod(typeof(Program),nameof(HostGame)));
   PressureDeviceGuards.Apply(host);
   try{foreach(bool gas in new[]{false,true}){
    PressureRegistry.Clear();PressureDevices.Clear();var medium=gas?ConduitType.Gas:ConduitType.Liquid;var f=Flow(42,43);Set(f,"conduitType",medium);Set(f,"MaxMass",gas?1f:10f);float cap=gas?20:200,rate=gas?7:77;
    hostGame=(Game)Empty(typeof(Game));hostGame.accumulators=new Accumulators();Set(hostGame,gas?"gasConduitFlow":"liquidConduitFlow",f);
    PressureRegistry.RegisterPipe(medium,42);PressureRegistry.RegisterPipe(medium,43);f.SetContents(42,new ConduitFlow.ConduitContents(gas?SimHashes.Oxygen:SimHashes.Water,cap,300,0,101));
    var valve=(FeedbackValve)Empty(typeof(FeedbackValve));Set(valve,"conduitType",medium);Set(valve,"inputCell",42);Set(valve,"outputCell",43);Set(valve,"flowAccumulator",hostGame.accumulators.Add("switch",null));valve.CurrentFlow=rate;PressureDevices.RegisterDevice(valve);
    var control=Empty(type);AccessTools.Field(type,"isOpen").SetValue(control,true);AccessTools.Method(typeof(PressureDevices),"RegisterValveControl").Invoke(null,new[]{(object)valve,control});
    AccessTools.Method(type,"SetOpen").Invoke(control,new object[]{false});Call(valve,"ConduitUpdate",1f);Eq(cap,f.GetContents(42).mass,"closed source changed");Eq(0,f.GetContents(43).mass,"closed valve leaked");Eq(rate,valve.CurrentFlow,"closing lost flow setpoint");
    AccessTools.Method(type,"SetOpen").Invoke(control,new object[]{true});Call(valve,"ConduitUpdate",1f);Eq(rate,f.GetContents(43).mass,"reopen did not resume selected rate");Eq(cap-rate,f.GetContents(42).mass,"reopen source accounting");
    PressureDevices.UnregisterDevice(valve);Assert((bool)AccessTools.Method(typeof(PressureDevices),"ValveIsOpen").Invoke(null,new object[]{valve}),"removed valve retained manual state");
   }}catch(Exception e){Console.WriteLine(e);throw;}finally{host.UnpatchAll(host.Id);hostGame=null;PressureDevices.Clear();}
  });
 }
}
