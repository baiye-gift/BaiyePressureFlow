using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;

// Resolve game assemblies before the test class's game-typed static fields initialize.
static class Bootstrap
{
    static void Main(string[] args)
    {
        string managed=@"D:\steam\steamapps\common\OxygenNotIncluded\OxygenNotIncluded_Data\Managed";
        AppContext.SetData("MonoMod.DMDType","cecil");
        AppDomain.CurrentDomain.AssemblyResolve+=(_,e)=>{string name=new AssemblyName(e.Name).Name+".dll";foreach(string dir in new[]{managed,Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../lib"))}){string path=Path.Combine(dir,name);if(File.Exists(path))return Assembly.LoadFrom(path);}return null;};
        NativeGameHost.Load(managed);Execute(args);
    }
    [MethodImpl(MethodImplOptions.NoInlining)] static void Execute(string[] args) => Program.RunMain(args);
}
