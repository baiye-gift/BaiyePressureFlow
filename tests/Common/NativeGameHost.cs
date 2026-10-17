using System;
using System.IO;
using System.Reflection;
using System.Collections;
using System.Linq;

static class NativeGameHost
{
    static object Member(object value,string name)=>value.GetType().GetProperties().First(p=>p.Name==name).GetValue(value);
    public static void Load(string managed)
    {
        // Harmony pins/JITs originals before transpilers. CoreCLR cannot JIT Unity
        // Time internal calls: change ONLY those five reads in a test-only copy.
        // Neither production DLLs nor the game installation are edited.
        var cecil=typeof(HarmonyLib.Harmony).Assembly;
        var definition=cecil.GetType("Mono.Cecil.AssemblyDefinition");
        var assembly=definition.GetMethod("ReadAssembly",new[]{typeof(string)}).Invoke(null,new object[]{Path.Combine(managed,"Assembly-CSharp.dll")});
        try {
            var module=Member(assembly,"MainModule");
            var resolver=Member(module,"AssemblyResolver");resolver.GetType().GetMethod("AddSearchDirectory").Invoke(resolver,new object[]{managed});
            var conditioner=((IEnumerable)Member(module,"Types")).Cast<object>().Single(t=>(string)Member(t,"Name")=="AirConditioner");
            var update=((IEnumerable)Member(conditioner,"Methods")).Cast<object>().Single(m=>(string)Member(m,"Name")=="UpdateState");
            int replaced=0;
            foreach(var instruction in (IEnumerable)Member(Member(update,"Body"),"Instructions")){
                var operand=Member(instruction,"Operand");
                if(operand==null||!operand.GetType().GetProperties().Any(p=>p.Name=="DeclaringType")||!operand.GetType().GetProperties().Any(p=>p.Name=="Name"))continue;
                if((string)Member(operand,"Name")!="get_time"||(string)Member(Member(operand,"DeclaringType"),"FullName")!="UnityEngine.Time")continue;
                instruction.GetType().GetProperty("OpCode").SetValue(instruction,cecil.GetType("Mono.Cecil.Cil.OpCodes").GetField("Ldc_R4").GetValue(null));
                instruction.GetType().GetProperty("Operand").SetValue(instruction,0f);replaced++;
            }
            if(replaced!=5)throw new InvalidOperationException("Native conditioner clock boundary changed");
            string folder=Path.Combine(Path.GetTempPath(),"BaiyePressureFlow-NativeHost");Directory.CreateDirectory(folder);string copy=Path.Combine(folder,"Assembly-CSharp.dll");
            definition.GetMethod("Write",new[]{typeof(string)}).Invoke(assembly,new object[]{copy});Assembly.LoadFrom(copy);
            Console.WriteLine("HOST: five AirConditioner.UpdateState Unity Time reads replaced with 0 in a test-only assembly copy; other native IL unchanged. Not Unity/Mono acceptance.");
        } finally {((IDisposable)assembly).Dispose();}
    }
}
