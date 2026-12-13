using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections;
using HarmonyLib;
using Baiye.PressureFlow;

static partial class Program
{
 static Assembly LoadRonivanFixture(string path)
 {
  // Test-only copy: omit its constructor's settings load, which calls Unity's
  // Application path API. Capacity/damage IL remains the installed version.
  object Read(object value,string name)=>value.GetType().GetProperty(name).GetValue(value);
  var cecil=typeof(Harmony).Assembly;var definition=cecil.GetType("Mono.Cecil.AssemblyDefinition");
  var copy=definition.GetMethod("ReadAssembly",new[]{typeof(string)}).Invoke(null,new object[]{path});
  try{
   var module=Read(copy,"MainModule");var resolver=Read(module,"AssemblyResolver");
   foreach(string directory in new[]{Path.GetDirectoryName(path),@"D:\steam\steamapps\common\OxygenNotIncluded\OxygenNotIncluded_Data\Managed"})resolver.GetType().GetMethod("AddSearchDirectory").Invoke(resolver,new object[]{directory});
   var type=((IEnumerable)Read(module,"Types")).Cast<object>().Single(t=>(string)Read(t,"Name")=="HighPressureConduitRegistration");
   var ctor=((IEnumerable)Read(type,"Methods")).Cast<object>().Single(m=>(string)Read(m,"Name")==".cctor");int changed=0;
   foreach(var instruction in (IEnumerable)Read(Read(ctor,"Body"),"Instructions")){
    var operand=Read(instruction,"Operand");if(operand==null||!operand.GetType().GetProperties().Any(p=>p.Name=="Name")||(string)Read(operand,"Name")!="InitCache")continue;
    instruction.GetType().GetProperty("OpCode").SetValue(instruction,cecil.GetType("Mono.Cecil.Cil.OpCodes").GetField("Pop").GetValue(null));instruction.GetType().GetProperty("Operand").SetValue(instruction,null);changed++;
   }
   Assert(changed==1,"Ronivan settings initialization boundary changed");
   string folder=Path.Combine(Path.GetTempPath(),"BaiyePressureFlow-NativeHost");Directory.CreateDirectory(folder);string target=Path.Combine(folder,Path.GetFileName(path));definition.GetMethod("Write",new[]{typeof(string)}).Invoke(copy,new object[]{target});
   Console.WriteLine("HOST: Ronivan test-only copy omits one static settings-init call; capacity/damage IL unchanged; installed DLL untouched.");return Assembly.LoadFrom(target);
  } finally {((IDisposable)copy).Dispose();}
 }
 static float observedDamageCapacity,observedDamageMass;
 static bool CaptureRonivanDamage(int __0,ConduitType __1,float __2,float __3){observedDamageMass=__2;observedDamageCapacity=__3;return false;}
 static void RonivanCompatibilityTests()
 {
  string path=@"C:\Users\Administrator\Documents\Klei\OxygenNotIncluded\mods\Steam\3557584850\RonivansLegacy_ChemicalProcessing.dll";
  if(!File.Exists(path)){Console.WriteLine("SKIP optional installed Ronivan assembly compatibility fixture: dependency absent");return;}
  var compat=typeof(PressureMod).Assembly.GetType("Baiye.PressureFlow.PressureCompatibility");
  var owner=new Harmony("Baiye.PressureFlow.RonivanFixture");
  Test("optional compatibility tolerates an unloaded dependency before late retry",()=>{
   Assert(compat!=null,"compatibility owner absent");Assert(!(bool)compat.GetMethod("Apply").Invoke(null,new object[]{owner}),"unloaded dependency unexpectedly resolved");
  });
  var assembly=LoadRonivanFixture(path);
  var registration=assembly.GetType("RonivansLegacy_ChemicalProcessing.Content.Scripts.HighPressureConduitRegistration",true);
  var capacity=AccessTools.Method(registration,"GetMaxConduitCapacityAt",new[]{typeof(int),typeof(ConduitType),typeof(bool)});
  foreach(var pair in new[]{("_liquidCap_reg",10f),("_gasCap_reg",1f),("_liquidCap_hp",100f),("_gasCap_hp",10f)})AccessTools.Field(registration,pair.Item1).SetValue(null,pair.Item2);
  float Read(int cell,ConduitType type,bool bridge=false)=>(float)capacity.Invoke(null,new object[]{cell,type,bridge});
  AccessTools.Method(compat,"RetryLoadedMods").Invoke(null,null);
  try{
   Test("installed Ronivan capacity query recognizes only our matching physical pipe identity",()=>{
    PressureRegistry.RegisterPipe(ConduitType.Liquid,142);PressureRegistry.RegisterPipe(ConduitType.Gas,143);
    Eq(200,Read(142,ConduitType.Liquid),"our liquid misclassified as ordinary");Eq(20,Read(143,ConduitType.Gas),"our gas misclassified as ordinary");
    Eq(10,Read(143,ConduitType.Liquid),"liquid identity leaked from gas");Eq(1,Read(142,ConduitType.Gas),"gas identity leaked from liquid");
    Eq(10,Read(142,ConduitType.Liquid,true),"pipe identity leaked into a bridge");Eq(10,Read(144,ConduitType.Liquid),"ordinary pipe capacity changed");
    PressureRegistry.UnregisterPipe(ConduitType.Liquid,142);Eq(10,Read(142,ConduitType.Liquid),"removed pipe identity retained");
   });
   Test("real Ronivan pressure damage entry receives 200 and 20 kg limits for our full pipes",()=>{
    var handler=assembly.GetType("RonivansLegacy_ChemicalProcessing.Content.ModDb.HPA.HighPressureConduitEventHandler",true);
    var boundary=AccessTools.Method(handler,"PressureDamageHandling",new[]{typeof(int),typeof(ConduitType),typeof(float),typeof(float)});
    owner.Patch(boundary,prefix:new HarmonyMethod(typeof(Program),nameof(CaptureRonivanDamage)));
    var entry=AccessTools.Method(assembly.GetType("RonivansLegacy_ChemicalProcessing.Patches.HPA.ConduitFlow_Patches",true),"DoOverpressureDamageAtCell");
    foreach(bool gas in new[]{false,true}){
     var type=gas?ConduitType.Gas:ConduitType.Liquid;var f=Flow(142);Set(f,"conduitType",type);Set(f,"MaxMass",gas?1f:10f);PressureRegistry.RegisterPipe(type,142);
     float mass=gas?20f:200f;var node=new ConduitFlow.GridNode{contents=new ConduitFlow.ConduitContents(gas?SimHashes.Oxygen:SimHashes.Water,mass,334.15f,255,0)};
     entry.Invoke(null,new object[]{f,node,142});Eq(mass,observedDamageMass,"wrong packet mass");Eq(mass,observedDamageCapacity,"false overpressure capacity");
     entry.Invoke(null,new object[]{f,node,143});Eq(gas?1f:10f,observedDamageCapacity,"ordinary damage limit changed");
    }
   });
   Test("optional compatibility hook binds once and preserves Ronivan-owned capacities",()=>{
    Assert(compat!=null,"compatibility owner absent");compat.GetMethod("Apply").Invoke(null,new object[]{owner});
    Assert(Harmony.GetPatchInfo(capacity).Postfixes.Count(p=>p.owner==owner.Id)==1,"duplicate capacity hook");
    var high=(System.Collections.Generic.HashSet<int>)AccessTools.Field(registration,"HPA_Liquid").GetValue(null);high.Add(144);
    try{Eq(100,Read(144,ConduitType.Liquid),"Ronivan own pipe limit changed");}finally{high.Remove(144);}
   });
  } finally {owner.UnpatchAll(owner.Id);PressureRegistry.Clear();}
 }
}
