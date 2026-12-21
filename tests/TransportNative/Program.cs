using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Reflection.Emit;
using HarmonyLib;
using Baiye.PressureFlow;
using Manager = UtilityNetworkManager<FlowUtilityNetwork,Vent>;

static partial class Program
{
 static Game hostGame;
 static bool HostGame(ref Game __result){__result=hostGame;return false;}
 sealed class FeedbackValve:ValveBase {
  public int AnimCalls,MassCalls;public float Total;
  protected override void OnMassTransfer(float amount){MassCalls++;Total+=amount;}
  public override void UpdateAnim(){AnimCalls++;}
 }
 static int pass, fail;
 static bool benchmark;
 static readonly System.Collections.Generic.Dictionary<ConduitFlow.SOAInfo,ConduitFlow.GridNode[]> HostGrids=new();
 static bool HostTemperature(ConduitFlow.SOAInfo __instance,int idx,ref float __result){__result=HostGrids[__instance][__instance.GetCell(idx)].contents.temperature;return false;}
 static bool HostDisease(ConduitFlow.SOAInfo __instance,int idx,ref ConduitDiseaseManager.Data __result){var c=HostGrids[__instance][__instance.GetCell(idx)].contents;__result.diseaseIdx=c.diseaseIdx;__result.diseaseCount=c.diseaseCount;return false;}
 static bool NoSim()=>false;
 static int phaseDamage;
 static bool HostPresent(UnityEngine.Object a,UnityEngine.Object b)=>true;
 static void HostDamage(UnityEngine.GameObject go,int hash,object data)=>phaseDamage++;
 static System.Collections.Generic.IEnumerable<CodeInstruction> HostPhase(System.Collections.Generic.IEnumerable<CodeInstruction> instructions) {
  foreach(var c in instructions){if(c.operand is MethodInfo m&&m.Name=="op_Inequality")c.operand=AccessTools.Method(typeof(Program),nameof(HostPresent));else if(c.operand is MethodInfo m2&&m2.Name=="Trigger")c.operand=AccessTools.Method(typeof(Program),nameof(HostDamage));yield return c;}
 }
 static bool HostHasPipe(Manager manager,int cell)=>((System.Collections.Generic.HashSet<int>)Get(manager,"physicalNodes")).Contains(cell);
 static System.Collections.Generic.IEnumerable<CodeInstruction> HostPresence(System.Collections.Generic.IEnumerable<CodeInstruction> instructions) {
  var code=instructions.ToList();int i=code.FindIndex(c=>c.opcode==OpCodes.Ldsflda&&c.operand is FieldInfo f&&f.Name=="Objects");Assert(i>=0 && code[i+6].operand is MethodInfo m&&m.Name=="op_Inequality","Unity presence boundary changed");
  code[i].opcode=OpCodes.Ldarg_0;code[i].operand=null;code[i+1].opcode=OpCodes.Ldarg_2;code[i+1].operand=null;code[i+2].opcode=OpCodes.Call;code[i+2].operand=AccessTools.Method(typeof(Program),nameof(HostHasPipe));for(int j=3;j<=6;j++){code[i+j].opcode=OpCodes.Nop;code[i+j].operand=null;}return code;
 }
 static Type Registry => typeof(PressureRegistry);
 static object R(string name, params object[] args) => Registry?.GetMethod(name).Invoke(null,args);
 public static void RunMain(string[] args) {
  benchmark=args.Contains("--benchmark");
  AppContext.SetData("MonoMod.DMDType", "cecil");
  AppDomain.CurrentDomain.AssemblyResolve += (_,e) => { var p=Path.Combine(@"D:\steam\steamapps\common\OxygenNotIncluded\OxygenNotIncluded_Data\Managed",new AssemblyName(e.Name).Name+".dll"); return File.Exists(p)?Assembly.LoadFrom(p):null; };
  try { if(args.Contains("--moono-pattern")) MoonoPatternTests(); else Run(); } catch(Exception e) {Console.WriteLine(e); Environment.ExitCode=1;}
 }
 static void Assert(bool b,string s) {if(!b)throw new Exception(s);}
 static void Eq(float expected,float actual,string s) => Assert(Math.Abs(expected-actual)<.0001f,s+" expected="+expected+" actual="+actual);
 static void Test(string name, System.Action test) {try {R("Clear"); test(); pass++; Console.WriteLine("PASS "+name);}catch(Exception e){fail++;Console.WriteLine("FAIL "+name+" "+e.GetBaseException());}}
 internal static void Set(object o,string name,object value) => AccessTools.Field(o.GetType(),name).SetValue(o,value);
 internal static object Get(object o,string name) => AccessTools.Field(o.GetType(),name).GetValue(o);
 internal static object Call(object o,string name,params object[] args) => AccessTools.Method(o.GetType(),name).Invoke(o,args);
 static object Empty(Type t)=>RuntimeHelpers.GetUninitializedObject(t);
 static ConduitFlow Flow(params int[] cells) {
  var f=(ConduitFlow)Empty(typeof(ConduitFlow)); Set(f,"conduitType",ConduitType.Liquid); Set(f,"MaxMass",10f);
  var grid=new ConduitFlow.GridNode[Grid.CellCount]; for(int i=0;i<grid.Length;i++) {grid[i].conduitIdx=-1;grid[i].contents=ConduitFlow.ConduitContents.Empty;}
  Set(f,"grid",grid);
  var soa=(ConduitFlow.SOAInfo)Empty(typeof(ConduitFlow.SOAInfo));
  foreach(var field in typeof(ConduitFlow.SOAInfo).GetFields(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance)) {
   if(field.FieldType.IsGenericType && field.FieldType.GetGenericTypeDefinition()==typeof(System.Collections.Generic.List<>)) {
    var list=(IList)Activator.CreateInstance(field.FieldType); var t=field.FieldType.GetGenericArguments()[0];
    for(int i=0;i<cells.Length;i++)list.Add(t.IsValueType?Activator.CreateInstance(t):null); field.SetValue(soa,list);
   }
  }
  Set(f,"soaInfo",soa);
  HostGrids[soa]=grid;
  for(int i=0;i<cells.Length;i++) {grid[cells[i]].conduitIdx=i; ((IList)Get(soa,"cells"))[i]=cells[i]; ((IList)Get(soa,"conduits"))[i]=new ConduitFlow.Conduit(i); ((IList)Get(soa,"conduitConnections"))[i]=ConduitFlow.ConduitConnections.DEFAULT;}
  return f;
 }
 [MethodImpl(MethodImplOptions.NoInlining)] static void Run() {
  Grid.WidthInCells=20; Grid.HeightInCells=20; Grid.CellCount=400;
  var host=new Harmony("Baiye.PressureFlow.TransportTestHost");
  foreach(var n in new[]{"SetConduitTemperatureData","SetDiseaseData","ForcePermanentDiseaseContainer"})host.Patch(AccessTools.Method(typeof(ConduitFlow.SOAInfo),n),prefix:new HarmonyMethod(typeof(Program),nameof(NoSim)));
  host.Patch(AccessTools.Method(typeof(ConduitFlow.SOAInfo),"GetConduitTemperature"),prefix:new HarmonyMethod(typeof(Program),nameof(HostTemperature)));
  host.Patch(AccessTools.Method(typeof(ConduitFlow.SOAInfo),"GetDiseaseData"),prefix:new HarmonyMethod(typeof(Program),nameof(HostDisease)));
  host.Patch(AccessTools.Method(typeof(Manager),"QueueCellForVisit"),transpiler:new HarmonyMethod(typeof(Program),nameof(HostPresence)));
  foreach(string n in new[]{"FreezeConduitContents","MeltConduitContents"})host.Patch(AccessTools.Method(typeof(ConduitFlow),n),transpiler:new HarmonyMethod(typeof(Program),nameof(HostPhase)));
  var patch=typeof(PressurePatches);
  patch?.GetMethod("Apply").Invoke(null,new object[]{new Harmony("Baiye.PressureFlow.TransportTests")});
  Test("marked liquid injection accepts 200 kg; original accepts 10",()=>{var f=Flow(42,43);R("RegisterPipe",ConduitType.Liquid,42); Eq(200,f.AddElement(42,SimHashes.Water,250,300,255,0),"high injection");Eq(10,f.AddElement(43,SimHashes.Water,250,300,255,0),"normal injection");Eq(10,(float)Get(f,"MaxMass"),"shared max changed");Assert(f.IsConduitFull(42),"full high");});
  Test("early save restore retains 175 kg before registration",()=>{var f=Flow(42);Set(f,"serializedIdx",new[]{42});Set(f,"versionedSerializedContents",new[]{new ConduitFlow.SerializedContents{element=SimHashes.Water,mass=175,temperature=310}});Call(f,"OnDeserialized");Eq(175,f.GetContents(42).mass,"restore mass");});
  Test("native split to ordinary destination retains remainder and one germ",()=>{var f=Flow(42,43);R("RegisterPipe",ConduitType.Liquid,42);R("RegisterAdapter",ConduitType.Liquid,42,43);f.SetContents(42,new ConduitFlow.ConduitContents(SimHashes.Water,200,300,0,1));Connect(f,42,43);Step(f,42);Eq(190,f.GetContents(42).mass,"remainder");Eq(10,f.GetContents(43).mass,"destination");Eq(1,f.GetContents(42).diseaseCount+f.GetContents(43).diseaseCount,"germ partition");});
  Test("native bridge-sized partial transfer preserves one germ",()=>{var f=Flow(42,44);R("RegisterPipe",ConduitType.Liquid,42);R("RegisterPipe",ConduitType.Liquid,44);f.SetContents(42,new ConduitFlow.ConduitContents(SimHashes.Water,200,300,0,1));f.SetContents(44,new ConduitFlow.ConduitContents(SimHashes.Water,199,320,255,0));var transfer=Registry.GetMethod("Transfer");float moved;if(transfer==null){var c=f.GetContents(42);moved=f.AddElement(44,c.element,200,c.temperature,c.diseaseIdx,c.diseaseCount);f.RemoveElement(42,moved);}else moved=(float)transfer.Invoke(null,new object[]{f,42,44,200f});Eq(1,moved,"accepted mass");Eq(399,f.GetContents(42).mass+f.GetContents(44).mass,"mass conservation");Eq(1,f.GetContents(42).diseaseCount+f.GetContents(44).diseaseCount,"germ conservation");});
  Test("native graph masks split high and normal; adapter joins only exact edge",()=>{
   var m=ManagerFixture(42,43,44);PressureRegistry.RegisterPipe(ConduitType.Liquid,42);m.SetConnections(UtilityConnections.Right,42,true);m.SetConnections(UtilityConnections.Left|UtilityConnections.Right,43,true);m.SetConnections(UtilityConnections.Left,44,true);
   Assert(m.GetConnections(42,true)==0,"mixed physical edge survived");Assert(m.GetDisplayConnections(42)==0,"mixed visible edge survived");Rebuild(m);Assert(!ReferenceEquals(m.GetNetworkForCell(42),m.GetNetworkForCell(43)),"mixed graph joined");
   PressureRegistry.RegisterAdapter(ConduitType.Liquid,42,43);Assert((m.GetConnections(42,true)&UtilityConnections.Right)!=0,"adapter did not restore cleared edge");Rebuild(m);Assert(ReferenceEquals(m.GetNetworkForCell(42),m.GetNetworkForCell(44)),"adapter graph missing");
   PressureRegistry.UnregisterAdapter(ConduitType.Liquid,42,43);Rebuild(m);Assert(!ReferenceEquals(m.GetNetworkForCell(42),m.GetNetworkForCell(43)),"removed adapter still joins");
  });
  Test("final graph boundary rejects foreign raw writer and preserves normal branch",()=>{var m=ManagerFixture(42,43,44);PressureRegistry.RegisterPipe(ConduitType.Liquid,42);var p=(UtilityNetworkGridNode[])Get(m,"physicalGrid");p[42].connections=UtilityConnections.Right;p[43].connections=UtilityConnections.Left|UtilityConnections.Right;p[44].connections=UtilityConnections.Left;m.ForceRebuildNetworks();Rebuild(m);Assert(!ReferenceEquals(m.GetNetworkForCell(42),m.GetNetworkForCell(43)),"raw mixed edge joined");Assert(ReferenceEquals(m.GetNetworkForCell(43),m.GetNetworkForCell(44)),"normal branch lost");});
  Test("foreign utility managers keep their own network type and item contract",()=>{
   var logicType=typeof(UtilityNetworkManager<LogicCircuitNetwork,LogicWire>);
   var logic=(UtilityNetworkManager<LogicCircuitNetwork,LogicWire>)Activator.CreateInstance(logicType,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance,null,new object[]{Grid.WidthInCells,Grid.HeightInCells,(int)ObjectLayer.LogicWire},null);
   ((System.Collections.Generic.HashSet<int>)Get(logic,"physicalNodes")).Add(42);((IDictionary)Get(logic,"items"))[42]=new object();logic.ForceRebuildNetworks();
   Call(logic,"Update");var networks=(IList)Get(logic,"networks");
   Assert(networks.Count==1,"foreign rebuild produced no network");Assert(networks[0].GetType()==typeof(LogicCircuitNetwork),"foreign rebuild built a "+networks[0].GetType().Name);
   Assert(Harmony.GetPatchInfo(AccessTools.Method(typeof(Manager),"RebuildNetworks"))==null,"shared generic rebuild hook installed");
   Assert(Harmony.GetPatchInfo(AccessTools.Method(typeof(Manager),"Update"))==null,"shared generic update hook installed");
   Assert(Harmony.GetPatchInfo(AccessTools.Method(typeof(Manager),"ForceRebuildNetworks")).Postfixes.Any(p=>p.PatchMethod==AccessTools.Method(typeof(PressurePatches),"RebuildMark")),"pre-rebuild sanitize hook missing");
   Assert(Harmony.GetPatchInfo(AccessTools.Constructor(typeof(FlowUtilityNetwork))).Prefixes.Any(p=>p.PatchMethod==AccessTools.Method(typeof(PressurePatches),"FlushBeforeRebuild")),"pre-rebuild flush hook missing");
  });
  Test("repeated rebuild requests sanitize once per dirty window",()=>{
   var m=ManagerFixture(42,43,44);PressureRegistry.RegisterPipe(ConduitType.Liquid,42);m.ForceRebuildNetworks();
   int scans=0;System.Action<ConduitType,int> observer=(_,_)=>scans++;PressureRegistry.TopologyChanged+=observer;
   try{for(int i=0;i<100;i++)m.ForceRebuildNetworks();}finally{PressureRegistry.TopologyChanged-=observer;}
   Assert(scans==0,"repeated rebuild requests rescanned every cell");
  });
  Test("registration order and reversed classes do not grant unintended edge",()=>{var m=ManagerFixture(42,43,62);PressureRegistry.RegisterAdapter(ConduitType.Liquid,42,43);PressureRegistry.RegisterPipe(ConduitType.Liquid,42);Assert(PressureRegistry.CanConnect(ConduitType.Liquid,42,43),"late pipe not authorized");Assert(!PressureRegistry.CanConnect(ConduitType.Liquid,42,62),"other adjacent cell authorized");PressureRegistry.UnregisterPipe(ConduitType.Liquid,42);PressureRegistry.RegisterPipe(ConduitType.Liquid,43);Assert(!PressureRegistry.CanConnect(ConduitType.Liquid,42,43),"reversed high/low accepted");Assert(!PressureRegistry.CanConnect(ConduitType.Liquid,39,40),"row wrap");PressureRegistry.RegisterPipe(ConduitType.Gas,62);Assert(!PressureRegistry.IsHigh(ConduitType.Liquid,62),"medium identity leaked");PressureRegistry.Clear();Assert(!PressureRegistry.IsHigh(ConduitType.Gas,62),"clear leaked old world");});
  Test("native solver determines both directions across each adapter orientation",()=>{
   foreach(var pair in new[]{new[]{42,43},new[]{43,42},new[]{42,62},new[]{62,42}})foreach(bool highSource in new[]{true,false}) {
    PressureRegistry.Clear();int high=pair[0],low=pair[1],source=highSource?high:low,dest=highSource?low:high;var m=ManagerFixture(high,low);PressureRegistry.RegisterPipe(ConduitType.Liquid,high);PressureRegistry.RegisterAdapter(ConduitType.Liquid,high,low);var f=Flow(high,low);Solve(m,f,new[]{source},new[]{dest},pair);
    Assert(f.GetPermittedFlow(source)!=0,"native direction missing");f.SetContents(source,new ConduitFlow.ConduitContents(SimHashes.Water,highSource?200:10,300,255,0));Step(f,source);Eq(10,f.GetContents(dest).mass,"native bidirectional packet");Eq(highSource?190:0,f.GetContents(source).mass,"native bidirectional remainder");
   }
  });
  Test("partial and unlike-element destinations preserve mass and temperature",()=>{var f=Flow(42,43);PressureRegistry.RegisterPipe(ConduitType.Liquid,42);PressureRegistry.RegisterAdapter(ConduitType.Liquid,42,43);f.SetContents(42,new ConduitFlow.ConduitContents(SimHashes.Water,200,300,255,0));f.SetContents(43,new ConduitFlow.ConduitContents(SimHashes.Water,9,320,255,0));Connect(f,42,43);Step(f,42);Eq(199,f.GetContents(42).mass,"partial remainder");Eq(318,f.GetContents(43).temperature,"native mix");f.SetContents(43,new ConduitFlow.ConduitContents(SimHashes.CrudeOil,1,320,255,0));Step(f,42);Eq(199,f.GetContents(42).mass,"unlike lost upstream");Eq(1,f.GetContents(43).mass,"unlike mixed");});
  Test("native phase damage uses capacity of world cell rather than SOA index",()=>{var f=Flow(142,143);PressureRegistry.RegisterPipe(ConduitType.Liquid,142);foreach(string n in new[]{"FreezeConduitContents","MeltConduitContents"}){phaseDamage=0;f.SetContents(142,new ConduitFlow.ConduitContents(SimHashes.Water,20,300,255,0));Call(f,n,0);Eq(0,phaseDamage,"high small packet damaged");f.SetContents(142,new ConduitFlow.ConduitContents(SimHashes.Water,20.1f,300,255,0));Call(f,n,0);Eq(1,phaseDamage,"high full threshold not reached");f.SetContents(143,new ConduitFlow.ConduitContents(SimHashes.Water,1.1f,300,255,0));Call(f,n,1);Eq(2,phaseDamage,"normal phase behavior changed");}});
  Test("many one-germ partial splits conserve exact integer total",()=>{var f=Flow(42,43);PressureRegistry.RegisterPipe(ConduitType.Liquid,42);PressureRegistry.RegisterAdapter(ConduitType.Liquid,42,43);f.SetContents(42,new ConduitFlow.ConduitContents(SimHashes.Water,200,300,0,101));Connect(f,42,43);int germs=0;float mass=0;for(int i=0;i<200;i++){f.SetContents(43,new ConduitFlow.ConduitContents(SimHashes.Water,9,300,255,0));Step(f,42);var c=f.GetContents(43);germs+=c.diseaseCount;mass+=c.mass-9;f.SetContents(43,ConduitFlow.ConduitContents.Empty);}Eq(200,mass,"split total mass");Eq(101,germs+f.GetContents(42).diseaseCount,"split total germs");});
  Test("adjacent adapters have independent lifecycle and invalid adapters cannot wrap rows",()=>{var m=ManagerFixture(42,43,44,45);PressureRegistry.RegisterPipe(ConduitType.Liquid,42);PressureRegistry.RegisterPipe(ConduitType.Liquid,45);PressureRegistry.RegisterAdapter(ConduitType.Liquid,42,43);PressureRegistry.RegisterAdapter(ConduitType.Liquid,45,44);PressureRegistry.UnregisterAdapter(ConduitType.Liquid,42,43);Assert(!PressureRegistry.CanConnect(ConduitType.Liquid,42,43),"removed edge remains");Assert(PressureRegistry.CanConnect(ConduitType.Liquid,44,45),"adjacent edge lost");bool rejected=false;try{PressureRegistry.RegisterAdapter(ConduitType.Liquid,39,40);}catch(ArgumentException){rejected=true;}Assert(rejected,"invalid wrapped adapter accepted");});
  Test("native high-to-high packet uses full destination capacity and gas remains distinct",()=>{var f=Flow(42,43);PressureRegistry.RegisterPipe(ConduitType.Liquid,42);PressureRegistry.RegisterPipe(ConduitType.Liquid,43);f.SetContents(42,new ConduitFlow.ConduitContents(SimHashes.Water,200,300,255,0));Connect(f,42,43);Step(f,42);Eq(200,f.GetContents(43).mass,"high destination capped as ordinary");var gas=Flow(62,63);Set(gas,"conduitType",ConduitType.Gas);Set(gas,"MaxMass",1f);PressureRegistry.RegisterPipe(ConduitType.Gas,62);Eq(20,gas.AddElement(62,SimHashes.Oxygen,25,300,255,0),"gas high cap");Eq(1,gas.AddElement(63,SimHashes.Oxygen,25,300,255,0),"gas original cap");});
  Test("native branch cycle multiple sources and sinks deliver without creating matter",()=>{
   int[] cells={42,43,44,62,63,64};var m=ManagerFixture(cells);PressureRegistry.RegisterPipe(ConduitType.Liquid,42);PressureRegistry.RegisterPipe(ConduitType.Liquid,62);PressureRegistry.RegisterAdapter(ConduitType.Liquid,42,43);PressureRegistry.RegisterAdapter(ConduitType.Liquid,62,63);foreach(int c in cells)m.SetConnections((UtilityConnections)15,c,true);var f=Flow(cells);Solve(m,f,new[]{42,62},new[]{44,64},cells);
   f.SetContents(42,new ConduitFlow.ConduitContents(SimHashes.Water,100,300,0,101));f.SetContents(62,new ConduitFlow.ConduitContents(SimHashes.Water,100,300,0,103));float delivered=0;int deliveredGerms=0;var grid=(ConduitFlow.GridNode[])Get(f,"grid");
   for(int tick=0;tick<100;tick++){foreach(int c in cells)grid[c].contents.ConsolidateMass();foreach(int c in cells)Step(f,c);foreach(int c in new[]{44,64}){var p=f.RemoveElement(c,10);delivered+=p.mass;deliveredGerms+=p.diseaseCount;}}
   float left=0;int germs=0;foreach(int c in cells){left+=f.GetContents(c).mass;germs+=f.GetContents(c).diseaseCount;}Eq(200,left+delivered,"branch mass");Assert(delivered>0,"no sink delivery");Eq(204,germs+deliveredGerms,"branch germ conservation");
  });
  Test("unsupported IL rejects installation and removes the partially installed owner",()=>{
   var main=new Harmony("Baiye.PressureFlow.TransportTests");main.UnpatchAll(main.Id);var incompatible=new Harmony("Baiye.PressureFlow.IncompatibleFixture");var target=AccessTools.Method(typeof(ConduitFlow),"IsConduitFull");incompatible.Patch(target,transpiler:new HarmonyMethod(typeof(Program),nameof(Incompatible)));
   var trial=new Harmony("Baiye.PressureFlow.FailedInstallation");bool rejected=false;try{PressurePatches.Apply(trial);}catch(InvalidOperationException){rejected=true;}Assert(rejected,"IL mismatch silently installed");Assert(!Harmony.GetAllPatchedMethods().Any(m=>Harmony.GetPatchInfo(m).Owners.Contains(trial.Id)),"partial owner survived");incompatible.UnpatchAll(incompatible.Id);PressurePatches.Apply(main);
  });
  Test("ordinary-only native split is unchanged by pressure patches",()=>{var f=Flow(42,43);f.SetContents(42,new ConduitFlow.ConduitContents(SimHashes.Water,10,300,0,1));f.SetContents(43,new ConduitFlow.ConduitContents(SimHashes.Water,9,320,255,0));Connect(f,42,43);Step(f,42);var a=f.GetContents(42);var b=f.GetContents(43);var main=new Harmony("Baiye.PressureFlow.TransportTests");main.UnpatchAll(main.Id);var original=Flow(42,43);original.SetContents(42,new ConduitFlow.ConduitContents(SimHashes.Water,10,300,0,1));original.SetContents(43,new ConduitFlow.ConduitContents(SimHashes.Water,9,320,255,0));Connect(original,42,43);Step(original,42);Assert(a.Equals(original.GetContents(42))&&b.Equals(original.GetContents(43)),"ordinary native result changed");PressurePatches.Apply(main);});
  Test("repeated binding and duplicate marker registration do not rescan topology",()=>{var m=ManagerFixture(42,43);PressureRegistry.RegisterPipe(ConduitType.Liquid,42);int notifications=0;System.Action<ConduitType,int> observer=(_,_)=>notifications++;PressureRegistry.TopologyChanged+=observer;try{for(int i=0;i<100;i++){PressureRegistry.Bind(ConduitType.Liquid,m);PressureRegistry.RegisterPipe(ConduitType.Liquid,42);}Eq(0,notifications,"duplicate lifecycle scans");}finally{PressureRegistry.TopologyChanged-=observer;}});
  Test("packaged production patches and endpoint guards preserve adapter directions",()=>{
   var combined=new Harmony("Baiye.PressureFlow.TransportCombined");
   try {
    PressureDeviceGuards.Apply(combined); combined.PatchAll(typeof(PressureMod).Assembly);
    foreach(bool highSource in new[]{true,false}) {
     PressureRegistry.Clear(); PressureDevices.Clear();
     var m=ManagerFixture(42,43); PressureRegistry.RegisterPipe(ConduitType.Liquid,42);PressureRegistry.RegisterAdapter(ConduitType.Liquid,42,43);
     var f=Flow(42,43);int source=highSource?42:43,dest=highSource?43:42;
     Solve(m,f,new[]{source},new[]{dest},new[]{42,43},true);
     f.SetContents(source,new ConduitFlow.ConduitContents(SimHashes.Water,highSource?200:10,300,0,1));Step(f,source);
     Eq(10,f.GetContents(dest).mass,"combined adapter output");Eq(highSource?190:0,f.GetContents(source).mass,"combined upstream remainder");
     Eq(1,f.GetContents(source).diseaseCount+f.GetContents(dest).diseaseCount,"combined germ preservation");
    }
   } finally {combined.UnpatchAll(combined.Id);PressureDevices.Clear();}
  });
  Test("overbuild preserves branch intent across preview cancellation and staged completion",()=>{
   var m=ManagerFixture(42,43,44);var t=ConduitType.Liquid;
   m.SetConnections(UtilityConnections.Right,42,true);m.SetConnections(UtilityConnections.Left|UtilityConnections.Right,43,true);m.SetConnections(UtilityConnections.Left,44,true);
   PressureRegistry.RegisterPreview(t,43);
   Assert(m.GetConnections(43,false)==(UtilityConnections.Left|UtilityConnections.Right),"preview erased existing branches from build input");
   var tile=(KAnimGraphTileVisualizer)Empty(typeof(KAnimGraphTileVisualizer));tile.isPhysicalBuilding=true;
   Assert(PressurePatches.TileAnimation(m,43,tile)=="LR","existing pipe vanished under replacement");
   tile.isPhysicalBuilding=false;
   Assert(PressurePatches.TileAnimation(m,43,tile)=="None","ghost drew illegal ordinary branches");
   PressureRegistry.UnregisterPreview(t,43);
   Assert(m.GetDisplayConnections(42)==UtilityConnections.Right,"cancel lost existing pipe");
   PressureRegistry.RegisterPipe(t,42);PressureRegistry.RegisterPreview(t,43);
   Assert(m.GetDisplayConnections(42)==UtilityConnections.Right,"pending replacement has a gap");
   Assert(m.GetConnections(42,true)==0,"premature pressure connection");
   PressureRegistry.UnregisterPreview(t,43);PressureRegistry.RegisterPipe(t,43);
   Assert(m.GetConnections(42,true)==UtilityConnections.Right,"completed replacement did not reconnect");
  });
  Test("planned high pipes retain raw visual intent without altering physical pressure identity",()=>{
   var register=AccessTools.Method(typeof(PressureRegistry),"RegisterPreview");var remove=AccessTools.Method(typeof(PressureRegistry),"UnregisterPreview");Assert(register!=null&&remove!=null,"planned pressure identity missing");
   var m=ManagerFixture(42,43,44);PressureRegistry.RegisterPipe(ConduitType.Liquid,42);m.SetConnections(UtilityConnections.Right,42,true);m.SetConnections(UtilityConnections.Left|UtilityConnections.Right,43,false);m.SetConnections(UtilityConnections.Left,44,false);
   Assert(m.GetDisplayConnections(42)==0,"unmarked ordinary visual edge leaked");register.Invoke(null,new object[]{ConduitType.Liquid,43});
   Assert((m.GetDisplayConnections(42)&UtilityConnections.Right)!=0,"high preview did not recover original edge");Assert((m.GetDisplayConnections(43)&UtilityConnections.Left)!=0,"high preview failed to connect high");Assert((m.GetDisplayConnections(43)&UtilityConnections.Right)==0,"high preview joined ordinary");
   Assert(!PressureRegistry.IsHigh(ConduitType.Liquid,43),"preview entered physical registry");Eq(10,PressureRegistry.Capacity(Flow(43),43),"ghost changed real capacity");Assert(m.GetConnections(42,true)==0,"ghost opened a real edge");
   register.Invoke(null,new object[]{ConduitType.Liquid,43});remove.Invoke(null,new object[]{ConduitType.Liquid,43});Assert((m.GetDisplayConnections(43)&UtilityConnections.Left)!=0,"duplicate preview cleanup lost blueprint");remove.Invoke(null,new object[]{ConduitType.Liquid,43});Assert(m.GetDisplayConnections(42)==0,"removed preview left high identity");Assert((m.GetDisplayConnections(43)&UtilityConnections.Right)!=0,"ordinary intent lost after preview movement");
  });
  Test("adapter arrow resolves every solved native direction and publishes after-solve notification",()=>{
   var resolve=typeof(PressureAdapterVisual).GetMethod("ResolveDirection");Assert(resolve!=null,"arrow resolver missing");
   var hook=AccessTools.Method(typeof(PressurePatches),"DirectionsPostfix");Assert(hook!=null,"post-solver notification missing");
   Assert(Harmony.GetPatchInfo(AccessTools.Method(typeof(ConduitFlow),"OnUtilityNetworksRebuilt")).Postfixes.Any(p=>p.PatchMethod==hook),"notification not hooked after native solver");
   foreach(var pair in new[]{new[]{42,43},new[]{43,42},new[]{42,62},new[]{62,42}})foreach(bool highSource in new[]{true,false}){
    PressureRegistry.Clear();var m=ManagerFixture(pair);PressureRegistry.RegisterPipe(ConduitType.Liquid,pair[0]);PressureRegistry.RegisterAdapter(ConduitType.Liquid,pair[0],pair[1]);var f=Flow(pair);Solve(m,f,new[]{pair[highSource?0:1]},new[]{pair[highSource?1:0]},pair);
    Eq(highSource?1:-1,(int)resolve.Invoke(null,new object[]{f,pair[0],pair[1]}),"arrow opposite native solved flow");
   }
  });
  Test("high valve retains native accumulator and virtual feedback for transfer and zero",()=>{
   var feedback=AccessTools.Method(typeof(PressureDeviceGuards),"ValveFeedback");Assert(feedback!=null,"valve feedback helper missing");
   var host=new Harmony("Baiye.PressureFlow.ValveHost");host.Patch(AccessTools.PropertyGetter(typeof(Game),"Instance"),prefix:new HarmonyMethod(typeof(Program),nameof(HostGame)));
   try {hostGame=(Game)Empty(typeof(Game));hostGame.accumulators=new Accumulators();var valve=(FeedbackValve)Empty(typeof(FeedbackValve));var handle=hostGame.accumulators.Add("test",null);Set(valve,"flowAccumulator",handle);
    feedback.Invoke(null,new object[]{valve,5f});feedback.Invoke(null,new object[]{valve,0f});Eq(2,valve.AnimCalls,"zero flow animation omitted");Eq(2,valve.MassCalls,"zero flow callback omitted");Eq(5,valve.Total,"mass callback changed");
    var accumulated=Get(hostGame.accumulators,"accumulated");Eq(5,(float)Call(accumulated,"GetData",handle),"native flow statistic omitted");
   }finally{host.UnpatchAll(host.Id);hostGame=null;}
  });
  Test("directional barrier splits exact pair and restores requested edge on removal",()=>{
   var add=AccessTools.Method(Registry,"RegisterBarrier");var remove=AccessTools.Method(Registry,"UnregisterBarrier");Assert(add!=null&&remove!=null,"directional barrier missing");
   foreach(var pair in new[]{new[]{42,43},new[]{43,42},new[]{42,62},new[]{62,42}}){PressureRegistry.Clear();var m=ManagerFixture(pair);m.SetConnections((UtilityConnections)15,pair[0],true);m.SetConnections((UtilityConnections)15,pair[1],true);add.Invoke(null,new object[]{ConduitType.Liquid,pair[0],pair[1]});Assert(!PressureRegistry.CanConnect(ConduitType.Liquid,pair[0],pair[1])&&!PressureRegistry.CanConnect(ConduitType.Liquid,pair[1],pair[0]),"barrier bypass");Rebuild(m);Assert(!ReferenceEquals(m.GetNetworkForCell(pair[0]),m.GetNetworkForCell(pair[1])),"barrier graphs joined");remove.Invoke(null,new object[]{ConduitType.Liquid,pair[0],pair[1]});Rebuild(m);Assert(ReferenceEquals(m.GetNetworkForCell(pair[0]),m.GetNetworkForCell(pair[1])),"requested edge not restored");}
  });
  Test("barrier remembers later physical placement and respects explicit disconnect",()=>{
   var add=AccessTools.Method(Registry,"RegisterBarrier");var remove=AccessTools.Method(Registry,"UnregisterBarrier");Assert(add!=null,"barrier absent");var m=ManagerFixture(42,43,44);add.Invoke(null,new object[]{ConduitType.Liquid,42,43});m.SetConnections(UtilityConnections.Right,42,true);m.SetConnections(UtilityConnections.Left|UtilityConnections.Right,43,true);m.SetConnections(UtilityConnections.Left,44,true);remove.Invoke(null,new object[]{ConduitType.Liquid,42,43});Assert((m.GetConnections(42,true)&UtilityConnections.Right)!=0,"later pipe intent lost");
   add.Invoke(null,new object[]{ConduitType.Liquid,42,43});m.SetConnections((UtilityConnections)0,42,true);remove.Invoke(null,new object[]{ConduitType.Liquid,42,43});Assert(m.GetConnections(42,true)==0&&(m.GetConnections(43,true)&UtilityConnections.Left)==0,"explicitly disconnected edge reopened");Assert((m.GetConnections(43,true)&UtilityConnections.Right)!=0,"unrelated edge lost");
  });
  Test("conditioned transfer sets only accepted output temperature and conserves mass germs",()=>{
   var transfer=AccessTools.Method(Registry,"TransferConditioned");Assert(transfer!=null,"conditioned transfer missing");
   foreach(bool high in new[]{false,true}){PressureRegistry.Clear();var f=Flow(42,43);if(high){PressureRegistry.RegisterPipe(ConduitType.Liquid,42);PressureRegistry.RegisterPipe(ConduitType.Liquid,43);}float cap=high?200:10;f.SetContents(42,new ConduitFlow.ConduitContents(SimHashes.Water,cap,330,0,101));f.SetContents(43,new ConduitFlow.ConduitContents(SimHashes.Water,cap-.5f,298.15f,255,0));float moved=(float)transfer.Invoke(null,new object[]{f,42,43,cap,298.15f});Eq(.5f,moved,"partial conditioned mass");Eq(330,f.GetContents(42).temperature,"source modified before entry");Eq(298.15f,f.GetContents(43).temperature,"output target");Eq(2*cap-.5f,f.GetContents(42).mass+f.GetContents(43).mass,"conditioned mass");Eq(101,f.GetContents(42).diseaseCount+f.GetContents(43).diseaseCount,"conditioned germs");}
  });
  Test("conditioned transfer waits for old-temperature output and rejects mixed pipe classes",()=>{
   var transfer=AccessTools.Method(Registry,"TransferConditioned");Assert(transfer!=null,"conditioned transfer missing");var f=Flow(42,43);f.SetContents(42,new ConduitFlow.ConduitContents(SimHashes.Water,10,330,255,0));f.SetContents(43,new ConduitFlow.ConduitContents(SimHashes.Water,1,310,255,0));Eq(0,(float)transfer.Invoke(null,new object[]{f,42,43,10f,298.15f}),"old output changed");Eq(310,f.GetContents(43).temperature,"old output temperature touched");f.SetContents(43,ConduitFlow.ConduitContents.Empty);PressureRegistry.RegisterPipe(ConduitType.Liquid,42);Eq(0,(float)transfer.Invoke(null,new object[]{f,42,43,10f,298.15f}),"cross class thermostat adapter");
  });
  Test("thermostat operating step honors power phase blockage and free target pass-through",()=>{
   var type=typeof(PressureRules).Assembly.GetType("Baiye.PressureFlow.PressureThermostatTransport");Assert(type!=null,"thermostat operating step missing");var step=type.GetMethod("Step");
   var f=Flow(42,43);f.SetContents(42,new ConduitFlow.ConduitContents(SimHashes.Water,10,330,255,0));
   object RunStep(float target,bool powered,bool medium=true)=>step.Invoke(null,new object[]{f,42,43,target,powered,medium,273.15f,373.15f,1f});
   string State(object result)=>result.GetType().GetProperty("State").GetValue(result).ToString();
   Assert(State(RunStep(298.15f,false))=="Off","unpowered transfer");Eq(10,f.GetContents(42).mass,"unpowered inlet changed");
   Assert(State(RunStep(380,true))=="PhaseRange","phase conversion target");Assert(State(RunStep(298.15f,true,false))=="WrongMedium","wrong material medium");
   f.SetContents(43,new ConduitFlow.ConduitContents(SimHashes.Water,10,298.15f,255,0));Assert(State(RunStep(298.15f,true))=="Blocked","full outlet accepted");
   f.SetContents(43,ConduitFlow.ConduitContents.Empty);f.SetContents(42,new ConduitFlow.ConduitContents(SimHashes.Water,10,298.15f,255,0));var pass=RunStep(298.15f,true);Assert(State(pass)=="Passthrough"&&!(bool)pass.GetType().GetProperty("Active").GetValue(pass),"target packet consumes working power");
  });
  Test("thermostat native gas packets heat and cool at standard and pressure capacity",()=>{
   var type=typeof(PressureRules).Assembly.GetType("Baiye.PressureFlow.PressureThermostatTransport");var step=type.GetMethod("Step");
   foreach(bool high in new[]{false,true})foreach(float original in new[]{280f,330f}){PressureRegistry.Clear();var f=Flow(42,43);Set(f,"conduitType",ConduitType.Gas);Set(f,"MaxMass",1f);if(high){PressureRegistry.RegisterPipe(ConduitType.Gas,42);PressureRegistry.RegisterPipe(ConduitType.Gas,43);}float mass=high?20:1;f.SetContents(42,new ConduitFlow.ConduitContents(SimHashes.Oxygen,mass,original,0,101));var result=step.Invoke(null,new object[]{f,42,43,298.15f,true,true,50f,10000f,1f});Assert((bool)result.GetType().GetProperty("Active").GetValue(result),"real conditioning did not activate demand");Assert(result.GetType().GetProperty("State").GetValue(result).ToString()==(original<298.15f?"Heating":"Cooling"),"conditioning direction");Eq(mass,f.GetContents(43).mass,"gas conditioning capacity");Eq(298.15f,f.GetContents(43).temperature,"gas target");Eq(101,f.GetContents(43).diseaseCount,"gas germs");}
  });
  Test("native visualizer refresh preserves barrier intent across edits and both load orders",()=>{
   var read=AccessTools.Method(typeof(PressurePatches),"StoredConnections");Assert(read!=null,"visualizer save boundary missing");
   var refresh=PatchProcessor.GetCurrentInstructions(AccessTools.Method(typeof(KAnimGraphTileVisualizer),"Refresh"));Assert(refresh.Count(c=>Equals(c.operand,read))==1,"native Refresh not wired to stored intent");
   foreach(bool disconnect in new[]{false,true})foreach(bool deviceFirst in new[]{false,true}){
    PressureRegistry.Clear();var m=ManagerFixture(42,43,62);m.SetConnections(UtilityConnections.Right,42,true);m.SetConnections(UtilityConnections.Left,43,true);PressureRegistry.RegisterBarrier(ConduitType.Liquid,42,43);
    UtilityConnections Read(int cell)=>(UtilityConnections)read.Invoke(null,new object[]{m,cell,true});
    Assert(m.GetConnections(42,true)==0,"physical bypass visible");Assert(Read(42)==UtilityConnections.Right,"Refresh erased raw intent");
    m.SetConnections(Read(42)|UtilityConnections.Up,42,true);Assert((Read(42)&UtilityConnections.Right)!=0,"unrelated edit lost intent");
    if(disconnect){m.SetConnections(UtilityConnections.Up,42,true);m.SetConnections(0,43,true);}
    var savedA=Read(42);var savedB=Read(43);Assert(((savedA&UtilityConnections.Right)!=0)==!disconnect,"saved requested bit incorrect");Assert((UtilityConnections)read.Invoke(null,new object[]{m,42,false})==m.GetConnections(42,false),"preview gained physical intent");
    PressureRegistry.Clear();m=ManagerFixture(42,43,62);if(deviceFirst)PressureRegistry.RegisterBarrier(ConduitType.Liquid,42,43);m.SetConnections(savedA,42,true);m.SetConnections(savedB,43,true);if(!deviceFirst)PressureRegistry.RegisterBarrier(ConduitType.Liquid,42,43);
    Assert(m.GetConnections(42,true)==UtilityConnections.Up,"load reopened bypass");PressureRegistry.UnregisterBarrier(ConduitType.Liquid,42,43);Assert(((m.GetConnections(42,true)&UtilityConnections.Right)!=0)==!disconnect,"load lost intended removal behavior");
   }
  });
  Test("pipe identity registration preserves native requested links across spawn and load orders",()=>{
   foreach(bool reverse in new[]{false,true})foreach(int phase in new[]{0,1,2}) {
    PressureRegistry.Clear();PressureDevices.Clear();var m=ManagerFixture(42,43);var f=Flow(42,43);
    int a=reverse?43:42,b=reverse?42:43;var ab=reverse?UtilityConnections.Left:UtilityConnections.Right;var ba=reverse?UtilityConnections.Right:UtilityConnections.Left;
    if(phase==0){m.SetConnections(ab,a,true);PressureRegistry.RegisterPipe(ConduitType.Liquid,a);m.SetConnections(ba,b,true);PressureRegistry.RegisterPipe(ConduitType.Liquid,b);}
    else if(phase==1){m.SetConnections(ab,a,true);m.SetConnections(ba,b,true);PressureRegistry.RegisterPipe(ConduitType.Liquid,a);PressureRegistry.RegisterPipe(ConduitType.Liquid,b);}
    else {PressureRegistry.RegisterPipe(ConduitType.Liquid,a);m.SetConnections(ab,a,true);PressureRegistry.RegisterPipe(ConduitType.Liquid,b);m.SetConnections(ba,b,true);}
    Assert((m.GetConnections(a,true)&ab)!=0&& (m.GetConnections(b,true)&ba)!=0,"same-spec requested edge lost phase="+phase+" reverse="+reverse);
    Solve(m,f,new[]{a},new[]{b},new[]{a,b},true);Assert(f.GetPermittedFlow(a)!=0,"spawn/load native direction missing");
    f.SetContents(a,new ConduitFlow.ConduitContents(SimHashes.Water,200,300,255,0));Step(f,a);Eq(200,f.GetContents(b).mass,"spawn/load native delivery");
   }
  });
  Test("suppressed spawn links survive save reload and never undo explicit disconnects",()=>{
   foreach(bool disconnect in new[]{false,true})foreach(bool reverse in new[]{false,true}) {
    PressureRegistry.Clear();var m=ManagerFixture(42,43);m.SetConnections(UtilityConnections.Right,42,true);m.SetConnections(UtilityConnections.Left,43,true);
    PressureRegistry.RegisterPipe(ConduitType.Liquid,42);
    Assert(m.GetConnections(42,true)==0&&m.GetConnections(43,true)==0,"mixed spawn classes connected");
    if(disconnect){m.SetConnections(0,42,true);m.SetConnections(0,43,true);}
    var a=PressurePatches.StoredConnections(m,42,true);var b=PressurePatches.StoredConnections(m,43,true);
    Assert(((a&UtilityConnections.Right)!=0)==!disconnect,"saved pending physical intent lost");
    PressureRegistry.Clear();m=ManagerFixture(42,43);m.SetConnections(a,42,true);m.SetConnections(b,43,true);
    PressureRegistry.RegisterPipe(ConduitType.Liquid,reverse?43:42);PressureRegistry.RegisterPipe(ConduitType.Liquid,reverse?42:43);
    Assert(((m.GetConnections(42,true)&UtilityConnections.Right)!=0)==!disconnect,"load restored disconnected edge or lost requested edge");
    if(!disconnect){m.SetConnections(0,42,true);m.SetConnections(0,43,true);PressureRegistry.NormalizeLocal(m,42);Assert(m.GetConnections(42,true)==0&&m.GetConnections(43,true)==0,"consumed suppression reopened explicit edit");}
   }
  });
  ValveSwitchTests();RonivanCompatibilityTests();ReloadVisualTests();DirectionalAdapterTests();
  Console.WriteLine($"RESULT {pass} passed; {fail} failed; real managed game assembly, no Unity/SimDLL execution"); if(fail>0)Environment.ExitCode=1;else if(benchmark)Benchmark();
 }
 static void Connect(ConduitFlow f,int a,int b) {
  var soa=(ConduitFlow.SOAInfo)Get(f,"soaInfo"); int ai=f.GetConduit(a).idx,bi=f.GetConduit(b).idx;
  var d=b>a?ConduitFlow.FlowDirections.Right:ConduitFlow.FlowDirections.Left;
  var c=ConduitFlow.ConduitConnections.DEFAULT; if(b>a)c.right=bi;else c.left=bi;
  soa.SetConduitConnections(ai,c);soa.SetPermittedFlowDirections(ai,d);soa.SetTargetFlowDirection(ai,0);
 }
 static void Step(ConduitFlow f,int cell)=>Call(f,"UpdateConduit",f.GetConduit(cell));
 static Manager ManagerFixture(params int[] cells) {
  var m=(Manager)Activator.CreateInstance(typeof(Manager),BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance,null,new object[]{Grid.WidthInCells,Grid.HeightInCells,(int)ObjectLayer.LiquidConduit},null);
  foreach(int c in cells){((System.Collections.Generic.HashSet<int>)Get(m,"physicalNodes")).Add(c);((System.Collections.Generic.HashSet<int>)Get(m,"visualNodes")).Add(c);}
  PressureRegistry.Bind(ConduitType.Liquid,m);return m;
 }
 static void Rebuild(Manager m){((IList)Get(m,"networks")).Clear();Call(m,"RebuildNetworks",(int)ObjectLayer.LiquidConduit,true);}
 static object Construct(Type t,params object[] args)=>Activator.CreateInstance(t,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance,null,args,null);
 static System.Collections.Generic.IEnumerable<CodeInstruction> Incompatible(System.Collections.Generic.IEnumerable<CodeInstruction> instructions)=>new[]{new CodeInstruction(OpCodes.Ldc_I4_0),new CodeInstruction(OpCodes.Ret)};
 static void Benchmark() {
  Console.WriteLine("BENCHMARK .NET8 Release; managed native UpdateConduit and cached masks only; no Unity render, job scheduler, thermal SimDLL or game FPS");
  var harmony=new Harmony("Baiye.PressureFlow.TransportTests");
  foreach(int count in new[]{1000,10000})foreach(string scenario in new[]{"original-normal","patched-normal","original-full","patched-full","high-full","mixed-full","barrier-full"}) {
   PressureRegistry.Clear();Grid.WidthInCells=128;Grid.HeightInCells=(count+127)/128+2;Grid.CellCount=Grid.WidthInCells*Grid.HeightInCells;
   harmony.UnpatchAll(harmony.Id);bool patched=!scenario.StartsWith("original");if(patched)PressurePatches.Apply(harmony);
   var cells=Enumerable.Range(128,count).ToArray();var f=Flow(cells);var m=ManagerFixture(cells);var grid=(ConduitFlow.GridNode[])Get(f,"grid");
   bool mixed=scenario=="mixed-full",high=scenario=="high-full",full=scenario.EndsWith("full");
   foreach(int c in cells)if(high||(mixed&&c%2==0))PressureRegistry.RegisterPipe(ConduitType.Liquid,c);
   if(mixed)foreach(int c in cells)if(c%2==0&&c+1<128+count)PressureRegistry.RegisterAdapter(ConduitType.Liquid,c,c+1);
   if(scenario=="barrier-full")foreach(int c in cells)if(c%2==0&&c+1<128+count&&(c+1)%128!=0)PressureRegistry.RegisterBarrier(ConduitType.Liquid,c,c+1);
   foreach(int c in cells){grid[c].contents=new ConduitFlow.ConduitContents(SimHashes.Water,full?(PressureRegistry.IsHigh(ConduitType.Liquid,c)?200:10):5,300,255,0);if(c+1<128+count&&(c+1)%128!=0&&(scenario!="barrier-full"||PressureRegistry.CanConnect(ConduitType.Liquid,c,c+1)))Connect(f,c,c+1);}
   var tick=(Func<ConduitFlow,ConduitFlow.Conduit,bool>)Delegate.CreateDelegate(typeof(Func<ConduitFlow,ConduitFlow.Conduit,bool>),AccessTools.Method(typeof(ConduitFlow),"UpdateConduit"));
   System.Action batch=()=>{foreach(int c in cells)grid[c].contents.ConsolidateMass();foreach(int c in cells)tick(f,new ConduitFlow.Conduit(grid[c].conduitIdx));};
   for(int i=0;i<25;i++)batch();var timer=new System.Diagnostics.Stopwatch();long allocated=GC.GetAllocatedBytesForCurrentThread();timer.Start();for(int i=0;i<100;i++)batch();timer.Stop();allocated=GC.GetAllocatedBytesForCurrentThread()-allocated;
   Console.WriteLine($"BENCH native cells={count} scenario={scenario} ns/cell={timer.Elapsed.TotalMilliseconds*1000000/(count*100):F2} allocated={allocated}");
   if(patched){float sum=0;System.Action policy=()=>{foreach(int c in cells){sum+=PressureRegistry.Capacity(f,c);PressureRegistry.Filter(m,c,(UtilityConnections)15);}};for(int i=0;i<25;i++)policy();timer.Restart();allocated=GC.GetAllocatedBytesForCurrentThread();for(int i=0;i<100;i++)policy();allocated=GC.GetAllocatedBytesForCurrentThread()-allocated;timer.Stop();Console.WriteLine($"BENCH policy cells={count} scenario={scenario} ns/cell={timer.Elapsed.TotalMilliseconds*1000000/(count*100):F2} allocated={allocated} checksum={sum:F0}");}
  }
  PressureRegistry.Clear();Grid.WidthInCells=20;Grid.HeightInCells=20;Grid.CellCount=400;
 }
 static void Solve(Manager m,ConduitFlow f,int[] sources,int[] sinks,int[] cells,bool markedEndpoints=false) {
  var item=typeof(FlowUtilityNetwork).GetNestedType("NetworkItem",BindingFlags.Public|BindingFlags.NonPublic);
  foreach(int c in sources)m.AddToNetworks(c,Construct(item,ConduitType.Liquid,Endpoint.Source,c,EndpointOwner(c,markedEndpoints)),true);
  foreach(int c in sinks)m.AddToNetworks(c,Construct(item,ConduitType.Liquid,Endpoint.Sink,c,EndpointOwner(c,markedEndpoints)),true);
  Rebuild(m);Set(f,"networkMgr",m);
  var contextType=typeof(ConduitFlow).GetNestedType("ConnectContext",BindingFlags.Public|BindingFlags.NonPublic);var context=Empty(contextType);Set(context,"outer",f);
  var list=(IList)Construct(AccessTools.Field(contextType,"cells").FieldType);foreach(int c in cells)list.Add(c);Set(context,"cells",list);
  var connectType=typeof(ConduitFlow).GetNestedType("ConnectTask",BindingFlags.Public|BindingFlags.NonPublic);var connect=Empty(connectType);Set(connect,"start",0);Set(connect,"end",cells.Length);Call(connect,"Run",context,0);
  var nt=typeof(ConduitFlow).GetNestedType("Network",BindingFlags.Public|BindingFlags.NonPublic);var network=Empty(nt);Set(network,"network",m.GetNetworkForCell(cells[0]));Set(network,"cells",new System.Collections.Generic.List<int>(cells));
  var taskType=typeof(ConduitFlow).GetNestedType("BuildNetworkTask",BindingFlags.Public|BindingFlags.NonPublic);var task=Construct(taskType,network,cells.Length);Call(task,"ComputeFlow",f);Call(task,"Finish");
 }
 static UnityEngine.GameObject EndpointOwner(int cell,bool enabled) {
  if(!enabled)return null;var go=(UnityEngine.GameObject)Empty(typeof(UnityEngine.GameObject));if(PressureRegistry.IsHigh(ConduitType.Liquid,cell))PressureDevices.RegisterDevice(go);return go;
 }
}





