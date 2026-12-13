using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Baiye.PressureFlow;

static partial class Program
{
 static void MoonoPatternTests()
 {
  string player=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"oni-moono","player");
  AppDomain.CurrentDomain.AssemblyResolve+=(_,e)=>{string p=Path.Combine(player,new AssemblyName(e.Name).Name+".dll");return File.Exists(p)?Assembly.LoadFrom(p):null;};
  var moon=Assembly.LoadFrom(Path.Combine(player,"OniMoono.dll"));
  var convert=moon.GetType("OniMoono.Host.MonoConversions",true).GetMethod("ToInt32",new[]{typeof(double)});
  var method=AccessTools.Method(typeof(ConduitFlow),"UpdateConduit");
  var original=PatchProcessor.GetOriginalInstructions(method).ToList();
  int store=original.FindIndex(c=>c.opcode==OpCodes.Stloc_S&&c.operand is LocalBuilder l&&l.LocalIndex==21);
  Assert(store>0&&original[store-1].opcode==OpCodes.Conv_I4,"native germ conversion boundary changed");
  Test("actual Moono helper retains truncation and Mono overflow semantics",()=>{
   Assert((int)convert.Invoke(null,new object[]{2.9})==2,"fraction changed");
   Assert((int)convert.Invoke(null,new object[]{double.NaN})==int.MinValue,"NaN changed");
  });
  Test("this launch cached game uses Moono helper before germ remainder store",()=>{
   var folder=Path.Combine(Path.GetTempPath(),"Klei","Oxygen Not Included","oni-moono","conversions");
   string path=Directory.GetFiles(folder,"Assembly-CSharp-*.dll").Single(p=>!Path.GetFileName(p).StartsWith("Assembly-CSharp-firstpass-"));
   var cecil=typeof(Harmony).Assembly.GetType("Mono.Cecil.AssemblyDefinition");
   var image=cecil.GetMethod("ReadAssembly",new[]{typeof(string)}).Invoke(null,new object[]{path});
   object Read(object value,string name)=>value.GetType().GetProperty(name).GetValue(value);
   try {
    var module=Read(image,"MainModule");
    var type=((IEnumerable)Read(module,"Types")).Cast<object>().Single(t=>(string)Read(t,"Name")=="ConduitFlow");
    var update=((IEnumerable)Read(type,"Methods")).Cast<object>().Single(m=>(string)Read(m,"Name")=="UpdateConduit");
    var codes=((IEnumerable)Read(Read(update,"Body"),"Instructions")).Cast<object>().ToList();
    int at=codes.FindIndex(c=>Read(c,"OpCode").ToString()=="stloc.s"&&(int)Read(Read(c,"Operand"),"Index")==21);
    Assert(at>0,"cached local21 missing");
    string boundary=Read(codes[at-1],"OpCode")+" "+Read(codes[at-1],"Operand");
    Console.WriteLine("CACHED BOUNDARY: "+boundary);
    Assert(boundary=="call System.Int32 OniMoono.Host.MonoConversions::ToInt32(System.Double)","unexpected cached conversion");
   } finally {((IDisposable)image).Dispose();}
  });
  Test("native conversion still accepts remainder preservation hook",()=>{
   var result=PressurePatches.CapacityPatch(original.Select(c=>new CodeInstruction(c)),method).ToList();
   Assert(result.Count(c=>c.operand is MethodInfo m&&m.Name=="RemainingGerms")==1,"missing remainder hook");
  });
  Test("real Moono conversion call accepts remainder preservation hook",()=>{
   var converted=original.Select(c=>new CodeInstruction(c)).ToList();
   converted[store-1].opcode=OpCodes.Call;converted[store-1].operand=convert;
   var result=PressurePatches.CapacityPatch(converted,method).ToList();
   int at=result.FindIndex(c=>c.opcode==OpCodes.Call&&Equals(c.operand,convert));
   Assert(at>=0&&result[at+1].opcode==OpCodes.Ldarg_0,"conversion moved or discarded");
   Assert(result.Count(c=>c.operand is MethodInfo m&&m.Name=="RemainingGerms")==1,"missing remainder hook");
  });
  Test("unrelated int conversion remains rejected",()=>{
   var invalid=original.Select(c=>new CodeInstruction(c)).ToList();
   invalid[store-1].opcode=OpCodes.Call;invalid[store-1].operand=typeof(Convert).GetMethod("ToInt32",new[]{typeof(double)});
   bool rejected=false;try{PressurePatches.CapacityPatch(invalid,method).ToList();}catch(InvalidOperationException){rejected=true;}
   Assert(rejected,"accepted unrelated conversion");
  });
  Test("replacement changes only the intended patch methods in installed mod",()=>{
   string installed=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"Klei","OxygenNotIncluded","mods","local","BaiyePressureFlow","BaiyePressureFlow.dll");
   var cecil=typeof(Harmony).Assembly.GetType("Mono.Cecil.AssemblyDefinition");
   object Read(object value,string name)=>value.GetType().GetProperty(name).GetValue(value);
   System.Collections.Generic.Dictionary<string,string> Bodies(string path){
    var image=cecil.GetMethod("ReadAssembly",new[]{typeof(string)}).Invoke(null,new object[]{path});
    var result=new System.Collections.Generic.Dictionary<string,string>();
    void Visit(object type){
     foreach(var method in ((IEnumerable)Read(type,"Methods")).Cast<object>()){
      string key=(string)Read(method,"FullName");
      if(key.Contains("PressurePatches::CapacityPatch(")||key.Contains("PressurePatches::GermConversion("))continue;
      var body=Read(method,"Body");result[key]=body==null?"":string.Join("\n",((IEnumerable)Read(body,"Instructions")).Cast<object>().Select(c=>c.ToString()));
     }
     foreach(var nested in (IEnumerable)Read(type,"NestedTypes"))Visit(nested);
    }
    try {foreach(var type in (IEnumerable)Read(Read(image,"MainModule"),"Types"))Visit(type);}finally{((IDisposable)image).Dispose();}
    return result;
   }
   var before=Bodies(installed);var after=Bodies(typeof(PressurePatches).Assembly.Location);
   var differences=before.Keys.Union(after.Keys).Where(k=>!before.TryGetValue(k,out var a)||!after.TryGetValue(k,out var b)||a!=b).ToArray();
   Assert(differences.Length==0,"unexpected method changes: "+string.Join(", ",differences));
  });
  Console.WriteLine($"MOONO PATTERN: {pass} passed; {fail} failed; installed Moono helper, native game IL; no engine or save loaded");
  if(fail>0)Environment.ExitCode=1;
 }
}
