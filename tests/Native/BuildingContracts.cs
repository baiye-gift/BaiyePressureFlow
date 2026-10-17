using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Baiye.PressureFlow;

static partial class Program
{
    static Type Production(string name)
    {
        var type = typeof(PressureRules).Assembly.GetType("Baiye.PressureFlow." + name);
        Check(type != null, name + " is not implemented"); return type;
    }
    static void BuildingContracts()
    {
        Test("all catalog entries have a concrete native config and unique identity", () => {
            var baseType = Production("PressureBuildingConfig");
            var configTypes = baseType.Assembly.GetTypes().Where(t => baseType.IsAssignableFrom(t) && !t.IsAbstract).ToArray();
            Check(configTypes.Length == 16, "expected16 registered building configs");
            var ids = new HashSet<string>();
            foreach (var type in configTypes) { var config = Activator.CreateInstance(type); var spec = (PressureSpec)baseType.GetProperty("Spec").GetValue(config); Check(ids.Add(spec.Id), "duplicate building identity"); }
        });
        Test("new definition uses same native pipe layers without mutating vanilla definitions", () => {
            var configure = Production("PressureBuildingConfig").GetMethod("ConfigureDefinition");
            foreach (bool gas in new[] { false,true }) {
                var spec = PressureCatalog.Get(gas,PressureKind.Pipe);
                var def = (BuildingDef)RuntimeHelpers.GetUninitializedObject(typeof(BuildingDef));
                configure.Invoke(null,new object[]{def,spec});
                Check(def.WidthInCells == 1 && def.HeightInCells == 1,"pipe footprint changed");
                Check(def.ObjectLayer == (gas ? ObjectLayer.GasConduit : ObjectLayer.LiquidConduit), "separate overlap layer introduced");
                Check(def.ThermalConductivity == 1f,"material heat transfer gained special pipe modifier");
                Check(def.MassForTemperatureModification == 100f,"thermal capacity does not follow construction mass");
            }
        });
        Test("device hooks bind to the installed native component methods", () => {
            var harmony=new HarmonyLib.Harmony("BaiyePressure.Native.BuildingContracts");
            try { Production("PressureDeviceGuards").GetMethod("Apply").Invoke(null,new object[]{harmony}); harmony.PatchAll(typeof(PressureMod).Assembly); Check(harmony.GetPatchedMethods().Count()>=8,"device hooks missing"); }
            finally { harmony.UnpatchAll(harmony.Id); }
        });
        Test("device instance field injections never bind to static native callbacks",()=>{
            var harmony=new HarmonyLib.Harmony("BaiyePressure.Native.StaticInjection");
            try {
                Production("PressureDeviceGuards").GetMethod("Apply").Invoke(null,new object[]{harmony});
                foreach(var original in harmony.GetPatchedMethods())foreach(var patch in HarmonyLib.Harmony.GetPatchInfo(original).Prefixes.Where(p=>p.owner==harmony.Id))foreach(var parameter in patch.PatchMethod.GetParameters()){
                    if(!parameter.Name.StartsWith("___"))continue;
                    var field=HarmonyLib.AccessTools.Field(original.DeclaringType,parameter.Name.Substring(3));
                    Check(field!=null,"injected field missing");
                    Check(field.IsStatic||!original.IsStatic,original.DeclaringType.Name+"."+original.Name+" injects instance field "+field.Name+" into a static callback");
                }
                var callback=HarmonyLib.AccessTools.Method(typeof(AirConditioner),"UpdateStateCb");
                Check(!harmony.GetPatchedMethods().Contains(callback),"environment sampler must retain native behavior");
                Check(harmony.GetPatchedMethods().Contains(HarmonyLib.AccessTools.Method(typeof(AirConditioner),"UpdateState")),"actual conditioner transfer path is unguarded");
            } finally {harmony.UnpatchAll(harmony.Id);}
        });
        Test("conditioner guard leaves ordinary pipes native and blocks both high pressure ports",()=>{
            var guard=HarmonyLib.AccessTools.Method(Production("PressureDeviceGuards"),"Conditioner");
            var consumer=(ConduitConsumer)RuntimeHelpers.GetUninitializedObject(typeof(ConduitConsumer));
            HarmonyLib.AccessTools.Field(typeof(ConduitConsumer),"utilityCell").SetValue(consumer,42);
            HarmonyLib.AccessTools.Field(typeof(Grid),"CellCount").SetValue(null,400);
            HarmonyLib.AccessTools.Field(typeof(Grid),"WidthInCells").SetValue(null,20);
            foreach(bool gas in new[]{false,true})foreach(int highCell in new[]{-1,42,43}){
                PressureRegistry.Clear();var type=gas?ConduitType.Gas:ConduitType.Liquid;if(highCell>=0)PressureRegistry.RegisterPipe(type,highCell);
                var args=guard.GetParameters().Select(p=>p.Name=="___isLiquidConditioner"?(object)!gas:p.Name=="___cooledAirOutputCell"?43:p.Name=="___consumer"?consumer:p.Name=="__result"?false:null).ToArray();
                Check((bool)guard.Invoke(null,args)==(highCell<0),"wrong conditioner port gate");
            }
            PressureRegistry.Clear();
        });
        Test("native graph excludes a vanilla endpoint placed on a high pipe", () => {
            var allow=Production("PressureDeviceGuards").GetMethod("AllowEndpoint"); Check(allow!=null,"endpoint graph boundary not implemented");
            HarmonyLib.AccessTools.Field(typeof(Grid),"CellCount").SetValue(null,400);
            HarmonyLib.AccessTools.Field(typeof(Grid),"WidthInCells").SetValue(null,20);
            var manager=(UtilityNetworkManager<FlowUtilityNetwork,Vent>)RuntimeHelpers.GetUninitializedObject(typeof(UtilityNetworkManager<FlowUtilityNetwork,Vent>));
            PressureRegistry.Clear(); PressureRegistry.Bind(ConduitType.Liquid,manager); PressureRegistry.RegisterPipe(ConduitType.Liquid,142);
            var owner=(UnityEngine.GameObject)RuntimeHelpers.GetUninitializedObject(typeof(UnityEngine.GameObject));
            var endpoint=(FlowUtilityNetwork.NetworkItem)RuntimeHelpers.GetUninitializedObject(typeof(FlowUtilityNetwork.NetworkItem));
            HarmonyLib.AccessTools.Field(typeof(FlowUtilityNetwork.NetworkItem),"cell").SetValue(endpoint,142);
            HarmonyLib.AccessTools.Field(typeof(FlowUtilityNetwork.NetworkItem),"conduitType").SetValue(endpoint,ConduitType.Liquid);
            HarmonyLib.AccessTools.Field(typeof(FlowUtilityNetwork.NetworkItem),"endpointType").SetValue(endpoint,Endpoint.Source);
            HarmonyLib.AccessTools.Field(typeof(FlowUtilityNetwork.NetworkItem),"parent").SetValue(endpoint,owner);
            Check(!(bool)allow.Invoke(null,new object[]{endpoint}),"ordinary endpoint entered pressure graph");
            PressureDevices.RegisterDevice(owner); Check((bool)allow.Invoke(null,new object[]{endpoint}),"own pressure endpoint rejected");
            PressureDevices.Clear(); PressureRegistry.Clear();
        });
        Test("adapter has neutral ports and rotates without forcing a flow direction", () => {
            var configure = Production("PressureBuildingConfig").GetMethod("ConfigureDefinition");
            var def = (BuildingDef)RuntimeHelpers.GetUninitializedObject(typeof(BuildingDef));
            configure.Invoke(null,new object[]{def,PressureCatalog.Get(false,PressureKind.Adapter)});
            Check(def.WidthInCells == 2 && def.HeightInCells == 1,"adapter not2cells");
            Check(def.InputConduitType == ConduitType.None && def.OutputConduitType == ConduitType.None,"adapter created artificial input/output endpoints");
            Check(def.PermittedRotations == PermittedRotations.R360,"adapter cannot rotate fourways");
            Check(!def.RequiresPowerInput,"passive adapter gained power requirement");
        });
        Test("thermostats use rotatable wall conduit layer and emit no environment heat",()=>{
            var configure=Production("PressureBuildingConfig").GetMethod("ConfigureDefinition");
            foreach(bool gas in new[]{false,true}){
                var spec=PressureCatalog.Get(gas,(PressureKind)7);Check(spec.Kind==(PressureKind)7,"thermostat missing from catalog");
                var def=(BuildingDef)RuntimeHelpers.GetUninitializedObject(typeof(BuildingDef));configure.Invoke(null,new object[]{def,spec});
                Check(def.WidthInCells==2&&def.HeightInCells==1&&def.PermittedRotations==PermittedRotations.R360,"thermostat footprint/rotation");
                Check(def.BuildLocationRule==BuildLocationRule.Conduit&&def.ObjectLayer==(gas?ObjectLayer.GasConduitConnection:ObjectLayer.LiquidConduitConnection),"wall embedding layer");
                Check(!def.Entombable&&!def.Overheatable&&!def.Floodable&&def.ThermalConductivity==0&&def.SelfHeatKilowattsWhenActive==0&&def.ExhaustKilowattsWhenActive==0,"thermostat heats environment or entombs");
                Check(def.EnergyConsumptionWhenActive==(gas?240:480),"thermostat default fixed power");
            }
        });
        Test("thermostats expose serialized native target controls with finite repair",()=>{
            var type=Production("PressureThermostat");Check(typeof(ISingleSliderControl).IsAssignableFrom(type),"thermostat native slider missing");
            var target=type.GetField("targetKelvin",BindingFlags.NonPublic|BindingFlags.Instance);Check(target!=null&&target.CustomAttributes.Any(a=>a.AttributeType.FullName=="KSerialization.Serialize"),"thermostat target not saved");
            var value=RuntimeHelpers.GetUninitializedObject(type);target.SetValue(value,float.NaN);Check((float)type.GetProperty("TargetKelvin").GetValue(value)==298.15f,"saved target finite repair");
            Check(type.GetMethod("ConduitUpdate",BindingFlags.NonPublic|BindingFlags.Instance)!=null,"native updater missing");
        });
        Test("thermostat complete prefab adds native copy settings component",()=>{
            var method=Production("PressureBuildingConfig").GetMethod("DoPostConfigureComplete");
            var instructions=HarmonyLib.PatchProcessor.GetOriginalInstructions(method);
            Check(instructions.Any(c=>c.operand is MethodInfo m&&m.IsGenericMethod&&m.GetGenericArguments().Contains(typeof(CopyBuildingSettings))),"native copy settings component missing");
        });
        Test("thermostat controls convert current game temperature units while storing Kelvin",()=>{
            var unit=HarmonyLib.AccessTools.Field(typeof(GameUtil),"temperatureUnit");var original=unit.GetValue(null);
            var control=(ISingleSliderControl)RuntimeHelpers.GetUninitializedObject(Production("PressureThermostat"));
            try {foreach(int selected in new[]{0,1,2}){unit.SetValue(null,Enum.ToObject(unit.FieldType,selected));float displayed=GameUtil.GetConvertedTemperature(298.15f);control.SetSliderValue(displayed,0);float kelvin=(float)control.GetType().GetProperty("TargetKelvin").GetValue(control);Check(Math.Abs(kelvin-298.15f)<.01f,"temperature units changed saved target");Check(Math.Abs(control.GetSliderValue(0)-displayed)<.01f,"temperature units display");}}finally{unit.SetValue(null,original);}
        });
        Test("both pumps expose native integer flow controls and serialized setpoints", () => {
            var type = typeof(PressurePump); Check(typeof(ISingleSliderControl).IsAssignableFrom(type),"native slider interface absent");
            var pump=(ISingleSliderControl)RuntimeHelpers.GetUninitializedObject(type);
            Check(pump.GetSliderMin(0)==1 && pump.GetSliderMax(0)==20 && pump.SliderDecimalPlaces(0)==0,"flow limits invalid");
            pump.SetSliderValue(19.7f,0); Check(pump.GetSliderValue(0)==20,"setpoint not integer");
            pump.SetSliderValue(float.NaN,0); Check(pump.GetSliderValue(0)==1,"nonfinite target not repaired");
            var field=type.GetField("flowMultiplier",BindingFlags.NonPublic|BindingFlags.Instance);
            Check(field.CustomAttributes.Any(a=>a.AttributeType.FullName=="KSerialization.Serialize"),"flow lost on save");
        });
    }
}
