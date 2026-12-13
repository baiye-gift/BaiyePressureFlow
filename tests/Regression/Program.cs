using System;
using System.Reflection;

static class Program
{
    static int passed, failed;
    static float Rule(string name, params object[] args)
    {
        var type = Assembly.GetExecutingAssembly().GetType("Baiye.PressureFlow.PressureRules");
        if (type == null) throw new Exception("PressureRules behavior is not implemented");
        return (float)type.GetMethod(name, BindingFlags.Public | BindingFlags.Static).Invoke(null, args);
    }
    static object Therm(string name, params object[] args)
    {
        var type=Assembly.GetExecutingAssembly().GetType("Baiye.PressureFlow.ThermostatRules");
        if(type==null)throw new Exception("ThermostatRules is not implemented");
        return type.GetMethod(name).Invoke(null,args);
    }
    static void Equal(float expected, float actual) { if (Math.Abs(expected - actual) > .0001f || float.IsNaN(actual)) throw new Exception($"expected {expected}, got {actual}"); }
    static void Test(string name, Action action) { try { action(); passed++; Console.WriteLine("PASS " + name); } catch (Exception ex) { failed++; Console.WriteLine("FAIL " + name + ": " + ex.GetBaseException().Message); } }
    static int Main()
    {
        Test("high pipe capacity leaves ordinary pipe unchanged", () => { Equal(200,Rule("Capacity",false,true)); Equal(10,Rule("Capacity",false,false)); Equal(20,Rule("Capacity",true,true)); Equal(1,Rule("Capacity",true,false)); });
        Test("pump base and maximum rates differ from gas pipe capacity", () => { Equal(10,Rule("PumpRate",false,1f)); Equal(200,Rule("PumpRate",false,20f)); Equal(.5f,Rule("PumpRate",true,1f)); Equal(10,Rule("PumpRate",true,20f)); });
        Test("configured flow determines power without actual throughput input", () => { Equal(240,Rule("Power",1f,5f)); Equal(1200,Rule("Power",20f,5f)); Equal(720,Rule("Power",10.5f,5f)); Equal(240,Rule("Power",20f,1f)); Equal(4800,Rule("Power",20f,20f)); });
        Test("invalid pump flow repairs safely rather than escaping limits", () => { Equal(1,Rule("ClampMultiplier",float.NaN)); Equal(1,Rule("ClampMultiplier",float.PositiveInfinity)); Equal(1,Rule("ClampMultiplier",-10f)); Equal(20,Rule("ClampMultiplier",100f)); });
        Test("invalid power configuration uses documented safe default", () => { Equal(5,Rule("ClampPower",float.NaN)); Equal(5,Rule("ClampPower",float.NegativeInfinity)); Equal(1,Rule("ClampPower",0f)); Equal(20,Rule("ClampPower",500f)); });
        Test("pump setting rounds finite input and keeps setpoint based demand", () => { Equal(20,Rule("WholeMultiplier",19.7f)); Equal(1,Rule("WholeMultiplier",float.NaN)); Equal(11,Rule("WholeMultiplier",10.5f)); Equal(1,Rule("WholeMultiplier",-20f)); });
        Test("thermostat target repairs nonfinite values and clamps positive Kelvin",()=>{Equal(298.15f,(float)Therm("ClampTarget",float.NaN));Equal(1,(float)Therm("ClampTarget",-3f));Equal(10000,(float)Therm("ClampTarget",20000f));});
        Test("thermostat fixed wattage permits zero and repairs invalid config",()=>{Equal(480,(float)Therm("ClampWatts",float.NaN,480f));Equal(0,(float)Therm("ClampWatts",-1f,240f));Equal(10000,(float)Therm("ClampWatts",12000f,240f));});
        Test("thermostat preserves state with one Kelvin boundary margin",()=>{if(!(bool)Therm("TargetAllowed",298.15f,273.15f,373.15f)||(bool)Therm("TargetAllowed",273.5f,273.15f,373.15f)||(bool)Therm("TargetAllowed",373f,273.15f,373.15f))throw new Exception("unsafe phase target accepted");});
        Test("thermostat detects heating cooling and target tolerance",()=>{if(!(bool)Therm("NeedsConditioning",280f,298.15f)||!(bool)Therm("NeedsConditioning",330f,298.15f)||(bool)Therm("NeedsConditioning",298.14f,298.15f))throw new Exception("conditioning decision wrong");});
        Test("thermostat display range follows material phase instead of universal extreme endpoints",()=>{
            var water=Therm("DisplayRange",273.15f,373.15f);Equal(274.15f,(float)water.GetType().GetField("Minimum").GetValue(water));Equal(372.15f,(float)water.GetType().GetField("Maximum").GetValue(water));
            var cold=Therm("DisplayRange",14f,20f);Equal(15,(float)cold.GetType().GetField("Minimum").GetValue(cold));Equal(19,(float)cold.GetType().GetField("Maximum").GetValue(cold));
            var empty=Therm("DisplayRange",float.NaN,float.NaN);Equal(223.15f,(float)empty.GetType().GetField("Minimum").GetValue(empty));Equal(473.15f,(float)empty.GetType().GetField("Maximum").GetValue(empty));
        });
        Console.WriteLine($"TOTAL: {passed} passed, {failed} failed"); return failed == 0 ? 0 : 1;
    }
}
