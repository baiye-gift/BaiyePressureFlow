using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;

static partial class Program
{
    static int passed, failed;
    static string Root;
    static void Check(bool value, string text) { if (!value) throw new Exception(text); }
    static void Test(string name, System.Action test) { try { test(); passed++; Console.WriteLine("PASS " + name); } catch (Exception ex) { failed++; Console.WriteLine("FAIL " + name + ": " + ex); } }
    static int Main(string[] args)
    {
        Root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));
        string managed = args.Length == 0 ? @"D:\steam\steamapps\common\OxygenNotIncluded\OxygenNotIncluded_Data\Managed" : args[0];
        AppContext.SetData("MonoMod.DMDType", "cecil");
        AppDomain.CurrentDomain.AssemblyResolve += (_, e) => { string name = new AssemblyName(e.Name).Name + ".dll"; foreach (string folder in new[] { managed, Path.Combine(Root,"lib") }) { string p = Path.Combine(folder,name); if (File.Exists(p)) return Assembly.LoadFrom(p); } return null; };
        try { NativeGameHost.Load(managed); Run(); } catch(Exception ex) { failed++; Console.WriteLine(ex); }
        Console.WriteLine($"TOTAL: {passed} passed, {failed} failed"); return failed == 0 ? 0 : 1;
    }
    [MethodImpl(MethodImplOptions.NoInlining)] static void Run() { BuildingContracts(); }
}
