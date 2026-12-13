using System;
using HarmonyLib;
using Baiye.PressureFlow;

static partial class Program
{
 static Endpoint AdapterEndpoint(object item) => ((FlowUtilityNetwork.NetworkItem)item).EndpointType;
 static float AdapterMove(ConduitFlow flow,int source,int destination,float mass)
 {
  var method=AccessTools.Method(Registry,"TransferAcrossAdapter");Assert(method!=null,"directional adapter transfer missing");
  return (float)method.Invoke(null,new object[]{flow,source,destination,mass});
 }
 static void DirectionalAdapterTests()
 {
  Test("directional adapter splits high packets into native low capacity in gas and liquid at every rotation",()=>{
   foreach(bool gas in new[]{false,true})foreach(int low in new[]{41,43,22,62}){
    PressureRegistry.Clear();var medium=gas?ConduitType.Gas:ConduitType.Liquid;var f=Flow(42,low);Set(f,"conduitType",medium);Set(f,"MaxMass",gas?1f:10f);
    float high=gas?20:200,cap=gas?1:10;PressureRegistry.RegisterPipe(medium,42);PressureRegistry.RegisterBarrier(medium,42,low);
    f.SetContents(42,new ConduitFlow.ConduitContents(gas?SimHashes.Oxygen:SimHashes.Water,high,317,0,101));
    Eq(cap,AdapterMove(f,42,low,high),"downstream native packet limit");Eq(high-cap,f.GetContents(42).mass,"upstream remainder");Eq(317,f.GetContents(low).temperature,"temperature changed");
    Eq(101,f.GetContents(42).diseaseCount+f.GetContents(low).diseaseCount,"germs changed");Eq(high,f.GetContents(42).mass+f.GetContents(low).mass,"mass changed");
    Eq(0,AdapterMove(f,42,low,high),"full low outlet accepted");
   }
  });
  Test("directional adapter reverses packet delivery and preserves full high outlet remainder in both media",()=>{
   foreach(bool gas in new[]{false,true})foreach(int low in new[]{41,43,22,62}){
    PressureRegistry.Clear();var medium=gas?ConduitType.Gas:ConduitType.Liquid;var f=Flow(42,low);Set(f,"conduitType",medium);Set(f,"MaxMass",gas?1f:10f);float high=gas?20:200,packet=gas?1:10;
    PressureRegistry.RegisterPipe(medium,42);PressureRegistry.RegisterBarrier(medium,42,low);
    f.SetContents(low,new ConduitFlow.ConduitContents(gas?SimHashes.Oxygen:SimHashes.Water,packet,317,0,101));
    f.SetContents(42,new ConduitFlow.ConduitContents(gas?SimHashes.Oxygen:SimHashes.Water,high-packet/2,317,0,9));
    Eq(packet/2,AdapterMove(f,low,42,packet),"partial high capacity");Eq(packet/2,f.GetContents(low).mass,"low remainder");Eq(high,f.GetContents(42).mass,"high capacity");Eq(110,f.GetContents(low).diseaseCount+f.GetContents(42).diseaseCount,"partial germs");
   }
  });
  Test("directional adapter refuses absent local barrier same class missing pipes and incompatible material",()=>{
   foreach(bool gas in new[]{false,true}){
    PressureRegistry.Clear();var medium=gas?ConduitType.Gas:ConduitType.Liquid;var f=Flow(42,43);Set(f,"conduitType",medium);Set(f,"MaxMass",gas?1f:10f);
    var element=gas?SimHashes.Oxygen:SimHashes.Water;f.SetContents(42,new ConduitFlow.ConduitContents(element,gas?20:200,300,0,101));PressureRegistry.RegisterPipe(medium,42);
    Eq(0,AdapterMove(f,42,43,1),"unregistered barrier");PressureRegistry.RegisterBarrier(medium,42,43);PressureRegistry.RegisterPipe(medium,43);Eq(0,AdapterMove(f,42,43,1),"same high class");PressureRegistry.UnregisterPipe(medium,42);PressureRegistry.UnregisterPipe(medium,43);Eq(0,AdapterMove(f,42,43,1),"same low class");PressureRegistry.RegisterPipe(medium,42);
    Eq(0,AdapterMove(f,42,44,1),"missing outlet");Eq(0,AdapterMove(f,42,42,1),"self transfer");Eq(0,AdapterMove(f,42,43,float.NaN),"NaN transfer");Eq(0,AdapterMove(f,42,43,-1),"negative transfer");
    f.SetContents(43,new ConduitFlow.ConduitContents(gas?SimHashes.Hydrogen:SimHashes.Petroleum,.25f,280,255,0));Eq(0,AdapterMove(f,42,43,1),"different element mixed");Eq(101,f.GetContents(42).diseaseCount,"rejected germs changed");
   }
  });
  Test("directional adapter barrier leaves independent native graphs and removes only its own requested edge lock",()=>{
   foreach(int low in new[]{41,43,22,62}){
    PressureRegistry.Clear();var m=ManagerFixture(42,low);m.SetConnections((UtilityConnections)15,42,true);m.SetConnections((UtilityConnections)15,low,true);PressureRegistry.RegisterPipe(ConduitType.Liquid,42);PressureRegistry.RegisterBarrier(ConduitType.Liquid,42,low);
    Assert(!PressureRegistry.CanConnect(ConduitType.Liquid,42,low),"direct bypass");Rebuild(m);Assert(!ReferenceEquals(m.GetNetworkForCell(42),m.GetNetworkForCell(low)),"joined adapter networks");
    PressureRegistry.RegisterBarrier(ConduitType.Liquid,42,low);PressureRegistry.UnregisterBarrier(ConduitType.Liquid,42,low);Assert(!PressureRegistry.CanConnect(ConduitType.Liquid,42,low),"removed another barrier owner");PressureRegistry.UnregisterBarrier(ConduitType.Liquid,42,low);Assert(!PressureRegistry.CanConnect(ConduitType.Liquid,42,low),"removal authorized mixed class edge");
    PressureRegistry.UnregisterPipe(ConduitType.Liquid,42);Rebuild(m);Assert(ReferenceEquals(m.GetNetworkForCell(42),m.GetNetworkForCell(low)),"original requested mask lost");
   }
  });
  Test("directional adapter publishes reversible inlet outlet offsets with fixed pressure identity",()=>{
   var type=typeof(PressureRules).Assembly.GetType("Baiye.PressureFlow.PressureAdapter");Assert(type!=null,"directional adapter component missing");
   foreach(bool highToLow in new[]{false,true}){
    var input=(CellOffset)AccessTools.Method(type,"InputOffset").Invoke(null,new object[]{highToLow});var output=(CellOffset)AccessTools.Method(type,"OutputOffset").Invoke(null,new object[]{highToLow});
    Eq(highToLow?0:1,input.x,"inlet pressure identity");Eq(highToLow?1:0,output.x,"outlet pressure identity");Eq(0,input.y,"inlet row");Eq(0,output.y,"outlet row");
   }
  });
  Test("direction switch owns exact native endpoints preserves packets and never steals foreign devices",()=>{
   var type=typeof(PressureRules).Assembly.GetType("Baiye.PressureFlow.PressureAdapter");Assert(AccessTools.Method(type,"SetDirection")!=null,"direction switch missing");
   PressureDevices.Clear();var m=ManagerFixture(42,43);var f=Flow(42,43);PressureRegistry.RegisterPipe(ConduitType.Liquid,42);PressureRegistry.RegisterBarrier(ConduitType.Liquid,42,43);
   f.SetContents(42,new ConduitFlow.ConduitContents(SimHashes.Water,199,317,0,77));f.SetContents(43,new ConduitFlow.ConduitContents(SimHashes.Water,10,317,0,24));
   var adapter=Empty(type);Set(adapter,"flow",f);Set(adapter,"manager",m);Set(adapter,"high",42);Set(adapter,"low",43);Set(adapter,"highToLow",true);Call(adapter,"RefreshPorts");
   var oldInput=(FlowUtilityNetwork.NetworkItem)Get(adapter,"inputItem");var oldOutput=(FlowUtilityNetwork.NetworkItem)Get(adapter,"outputItem");
   Assert(ReferenceEquals(m.GetEndpoint(42),oldInput)&&ReferenceEquals(m.GetEndpoint(43),oldOutput),"independent endpoints not registered");Assert(AdapterEndpoint(oldInput)==Endpoint.Sink&&AdapterEndpoint(oldOutput)==Endpoint.Source,"default native endpoint direction");
   Call(adapter,"SetDirection",false);Assert(!ReferenceEquals(m.GetEndpoint(42),oldInput)&&!ReferenceEquals(m.GetEndpoint(43),oldOutput),"old endpoints retained after switch");
   Assert(AdapterEndpoint(m.GetEndpoint(42))==Endpoint.Source&&AdapterEndpoint(m.GetEndpoint(43))==Endpoint.Sink,"reverse native endpoint direction");
   Eq(199,f.GetContents(42).mass,"switch moved high packet");Eq(10,f.GetContents(43).mass,"switch moved low packet");Eq(101,f.GetContents(42).diseaseCount+f.GetContents(43).diseaseCount,"switch changed germs");
   bool allowed;Assert(!PressureDevices.TryAdapterEndpoint(oldInput,out allowed)&&!PressureDevices.TryAdapterEndpoint(oldOutput,out allowed),"old endpoint authorization retained");
   var ours=m.GetEndpoint(43);m.RemoveFromNetworks(43,ours,true);var foreign=new FlowUtilityNetwork.NetworkItem(ConduitType.Liquid,Endpoint.Source,43,null);m.AddToNetworks(43,foreign,true);
   Call(adapter,"SetDirection",true);Assert(ReferenceEquals(m.GetEndpoint(43),foreign),"direction switch removed foreign endpoint");Assert(ReferenceEquals(m.GetEndpoint(42),null),"half-owned pair left live");
   Call(adapter,"ConduitUpdate",1f);Eq(199,f.GetContents(42).mass,"busy adapter transferred");Eq(10,f.GetContents(43).mass,"busy adapter transferred low packet");
   m.RemoveFromNetworks(43,foreign,true);Call(adapter,"ConduitUpdate",1f);Assert(AdapterEndpoint(m.GetEndpoint(42))==Endpoint.Sink,"free endpoint did not recover");
   Call(adapter,"SetDirection",false);Call(adapter,"ConduitUpdate",1f);Eq(200,f.GetContents(42).mass,"reverse updater did not deliver");Eq(9,f.GetContents(43).mass,"reverse updater remainder");
   var input=(FlowUtilityNetwork.NetworkItem)Get(adapter,"inputItem");var output=(FlowUtilityNetwork.NetworkItem)Get(adapter,"outputItem");Call(adapter,"ReleasePorts");Assert(ReferenceEquals(m.GetEndpoint(42),null)&&ReferenceEquals(m.GetEndpoint(43),null),"endpoint cleanup failed");Assert(!PressureDevices.TryAdapterEndpoint(input,out allowed)&&!PressureDevices.TryAdapterEndpoint(output,out allowed),"cleanup authorization retained");
   PressureDevices.Clear();
  });
 }
}
