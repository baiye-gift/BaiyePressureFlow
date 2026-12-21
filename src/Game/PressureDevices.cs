using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace Baiye.PressureFlow
{
    /// <summary>Reference-keyed device ownership is registered once, never looked up through Unity in a conduit tick.</summary>
    public static class PressureDevices
    {
        sealed class References : IEqualityComparer<object>
        {
            public new bool Equals(object x,object y) => ReferenceEquals(x,y);
            public int GetHashCode(object value) => RuntimeHelpers.GetHashCode(value);
        }
        static readonly HashSet<object> High = new HashSet<object>(new References());
        static readonly Dictionary<object,HashSet<ConduitConsumer>> LiquidInputs = new Dictionary<object,HashSet<ConduitConsumer>>(new References());
        public static void TrackLiquidInput(object owner,ConduitConsumer consumer,bool add)
        {
            if (!LiquidInputs.TryGetValue(owner,out var inputs)) {
                if (!add) return;
                LiquidInputs[owner]=inputs=new HashSet<ConduitConsumer>();
            }
            if (add) inputs.Add(consumer);
            else if (inputs.Remove(consumer) && inputs.Count==0) LiquidInputs.Remove(owner);
        }
        internal static bool HasLiquidInput(object owner,int cell)
        {
            if (ReferenceEquals(owner,null)||!LiquidInputs.TryGetValue(owner,out var inputs)) return false;
            foreach(var input in inputs) if(PressureDeviceGuards.ConsumerCell(input)==cell) return true;
            return false;
        }
        static readonly Dictionary<Vent,ConduitConsumer> Exhausts = new Dictionary<Vent,ConduitConsumer>();
        static readonly Dictionary<ValveBase,PressureValveControl> ValveControls = new Dictionary<ValveBase,PressureValveControl>();
        static readonly Dictionary<object,bool> AdapterEndpoints = new Dictionary<object,bool>(new References());
        static readonly AccessTools.FieldRef<Vent,Vent.StatesInstance> VentState = AccessTools.FieldRefAccess<Vent,Vent.StatesInstance>("smi");
        static readonly AccessTools.FieldRef<Vent.StatesInstance,Exhaust> VentExhaust = AccessTools.FieldRefAccess<Vent.StatesInstance,Exhaust>("exhaust");
        static readonly AccessTools.FieldRef<Exhaust,ConduitConsumer> ExhaustConsumer = AccessTools.FieldRefAccess<Exhaust,ConduitConsumer>("consumer");
        static readonly AccessTools.FieldRef<Exhaust,Storage> ExhaustStorage = AccessTools.FieldRefAccess<Exhaust,Storage>("storage");
        public static void RegisterDevice(object device) { if (!ReferenceEquals(device,null)) High.Add(device); }
        public static void UnregisterDevice(object device) { if (!ReferenceEquals(device,null)) High.Remove(device);if(device is ValveBase valve)ValveControls.Remove(valve); }
        public static void RegisterValveControl(ValveBase valve,PressureValveControl control){if(!ReferenceEquals(valve,null)&&!ReferenceEquals(control,null))ValveControls[valve]=control;}
        public static bool ValveIsOpen(ValveBase valve)=>!ValveControls.TryGetValue(valve,out var control)||control.IsOpen;
        public static void RegisterAdapterEndpoint(FlowUtilityNetwork.NetworkItem item,bool high){if(!ReferenceEquals(item,null))AdapterEndpoints[item]=high;}
        public static void UnregisterAdapterEndpoint(FlowUtilityNetwork.NetworkItem item){if(!ReferenceEquals(item,null))AdapterEndpoints.Remove(item);}
        public static bool TryAdapterEndpoint(FlowUtilityNetwork.IItem item,out bool allowed)
        {
            if(AdapterEndpoints.TryGetValue(item,out bool high)){allowed=PressureRegistry.IsHigh(item.ConduitType,item.Cell)==high;return true;}
            allowed=false;return false;
        }
        internal static bool DrawValve(ValveBase valve){if(!ValveControls.TryGetValue(valve,out var control))return false;control.RefreshAnimation();return true;}
        public static bool IsHighDevice(object device) => !ReferenceEquals(device,null) && High.Contains(device);
        public static bool CanUse(object device, ConduitType type, int cell) => PressureRegistry.IsHigh(type,cell) == IsHighDevice(device);
        public static void Register(GameObject go)
        {
            RegisterDevice(go);
            RegisterDevice(go.GetComponent<ConduitBridge>()); RegisterDevice(go.GetComponent<ValveBase>());
            RegisterValveControl(go.GetComponent<ValveBase>(),go.GetComponent<PressureValveControl>());
            RegisterDevice(go.GetComponent<ConduitConsumer>()); RegisterDevice(go.GetComponent<ConduitDispenser>()); RegisterDevice(go.GetComponent<Vent>());
            var vent=go.GetComponent<Vent>();
            if (!ReferenceEquals(vent,null))
            {
                var state=VentState(vent);
                if (!ReferenceEquals(state,null)) { var exhaust=VentExhaust(state); if (!ReferenceEquals(exhaust,null)) RegisterExhaust(vent,ExhaustConsumer(exhaust),ExhaustStorage(exhaust)); }
            }
        }
        public static void Unregister(GameObject go)
        {
            UnregisterDevice(go);
            UnregisterDevice(go.GetComponent<ConduitBridge>()); UnregisterDevice(go.GetComponent<ValveBase>());
            UnregisterDevice(go.GetComponent<ConduitConsumer>()); UnregisterDevice(go.GetComponent<ConduitDispenser>());
            var vent=go.GetComponent<Vent>(); UnregisterDevice(vent);
            if (!ReferenceEquals(vent,null) && Exhausts.TryGetValue(vent,out var consumer)) { UnregisterDevice(consumer); UnregisterDevice(consumer.gameObject); Exhausts.Remove(vent); }
        }
        internal static void RegisterExhaust(Vent vent, ConduitConsumer consumer, Storage storage)
        {
            if (!IsHighDevice(vent) || ReferenceEquals(consumer,null) || ReferenceEquals(storage,null)) return;
            RegisterDevice(consumer); RegisterDevice(consumer.gameObject); Exhausts[vent]=consumer;
            float capacity=PressureRules.Capacity(vent.conduitType==ConduitType.Gas,true);
            consumer.consumptionRate=capacity; consumer.capacityKG=storage.capacityKg=2f*capacity;
        }
        public static void Clear() { High.Clear(); LiquidInputs.Clear(); Exhausts.Clear(); ValveControls.Clear(); AdapterEndpoints.Clear(); }
    }
    public static class PressureDeviceGuards
    {
        static readonly System.Action<ValveBase> ValveAnim = AccessTools.MethodDelegate<System.Action<ValveBase>>(AccessTools.Method(typeof(ValveBase),"UpdateAnim"));
        static readonly System.Action<ValveBase,float> ValveMass = AccessTools.MethodDelegate<System.Action<ValveBase,float>>(AccessTools.Method(typeof(ValveBase),"OnMassTransfer"));
        static readonly System.Action<ConduitBridgeBase> BridgeEmpty = AccessTools.MethodDelegate<System.Action<ConduitBridgeBase>>(AccessTools.Method(typeof(ConduitBridgeBase),"SendEmptyOnMassTransfer"));
        internal static readonly AccessTools.FieldRef<ConduitConsumer,int> ConsumerCell = AccessTools.FieldRefAccess<ConduitConsumer,int>("utilityCell");
        public static void Apply(Harmony harmony)
        {
            Patch(harmony,typeof(ConduitBridge),"ConduitUpdate",nameof(Bridge));
            Patch(harmony,typeof(ValveBase),"ConduitUpdate",nameof(Valve));
            Patch(harmony,typeof(ValveBase),"UpdateAnim",nameof(ValveVisual));
            Patch(harmony,typeof(OperationalValve),"UpdateAnim",nameof(ValveVisual));
            harmony.Patch(AccessTools.Method(typeof(ConduitConsumer),"OnSpawn"),postfix:new HarmonyMethod(typeof(PressureDeviceGuards),nameof(InputSpawn)));
            Patch(harmony,typeof(ConduitConsumer),"OnCleanUp",nameof(InputCleanup));
            Patch(harmony,typeof(ConduitConsumer),"Consume",nameof(Consumer));
            Patch(harmony,typeof(ConduitDispenser),"Dispense",nameof(Dispenser));
            Patch(harmony,typeof(Vent),"IsConnected",nameof(VentConnected));
            Patch(harmony,typeof(FlowUtilityNetwork),"AddItem",nameof(AllowEndpoint));
            Patch(harmony,typeof(ElementFilter),"OnConduitTick",nameof(Filter));
            Patch(harmony,typeof(AirConditioner),"UpdateState",nameof(Conditioner));
            harmony.Patch(AccessTools.Method(typeof(Exhaust),"OnSpawn"),postfix:new HarmonyMethod(typeof(PressureDeviceGuards),nameof(ExhaustSpawn)));
        }
        static void Patch(Harmony h,Type type,string method,string prefix)
        {
            var target=AccessTools.Method(type,method) ?? throw new InvalidOperationException("Pressure device hook missing: "+type.Name+"."+method);
            h.Patch(target,prefix:new HarmonyMethod(typeof(PressureDeviceGuards),prefix));
        }
        static void InputSpawn(ConduitConsumer __instance,ConduitType ___conduitType)
        {
            if (___conduitType==ConduitType.Liquid) PressureDevices.TrackLiquidInput(__instance.gameObject,__instance,true);
        }
        static void InputCleanup(ConduitConsumer __instance,ConduitType ___conduitType)
        {
            if (___conduitType==ConduitType.Liquid) PressureDevices.TrackLiquidInput(__instance.gameObject,__instance,false);
        }
        // Limit only this Consume call to one vanilla packet. Native storage,
        // element checks, germ splitting and slower consumption rates still apply.
        public static float IntakeStep(float dt,float rate)
            => rate*dt>PressureRules.BaseMass(false) ? PressureRules.BaseMass(false)/rate : dt;
        static bool Consumer(ConduitConsumer __instance,ref float __0, ConduitType ___conduitType, int ___utilityCell,ref bool ___consumedLastTick)
        {
            if (PressureDevices.CanUse(__instance,___conduitType,___utilityCell)) return true;
            if (___conduitType==ConduitType.Liquid && PressureRegistry.IsHigh(___conduitType,___utilityCell)) {
                __0=IntakeStep(__0,__instance.ConsumptionRate);
                return true;
            }
            ___consumedLastTick=false; __instance.IsSatisfied=false; return false;
        }
        static bool Filter(ElementFilter __instance,ConduitPortInfo ___portInfo,int ___inputCell,int ___outputCell,int ___filteredCell)
            => PressureDevices.CanUse(__instance,___portInfo.conduitType,___inputCell) && PressureDevices.CanUse(__instance,___portInfo.conduitType,___outputCell) && PressureDevices.CanUse(__instance,___portInfo.conduitType,___filteredCell);
        static bool Conditioner(bool ___isLiquidConditioner,int ___cooledAirOutputCell,ConduitConsumer ___consumer,Operational ___operational)
        {
            var type=___isLiquidConditioner?ConduitType.Liquid:ConduitType.Gas;
            if (!ReferenceEquals(___consumer,null) && !PressureRegistry.IsHigh(type,___cooledAirOutputCell) && (___isLiquidConditioner || !PressureRegistry.IsHigh(type,ConsumerCell(___consumer)))) return true;
            ___operational?.SetActive(false); return false;
        }
        public static bool AllowEndpoint(object generic_item)
        {
            if (!(generic_item is FlowUtilityNetwork.IItem item) || item.EndpointType == Endpoint.Conduit) return true;
            if (item.ConduitType != ConduitType.Gas && item.ConduitType != ConduitType.Liquid) return true;
            if(PressureDevices.TryAdapterEndpoint(item,out bool allowed))return allowed;
            if (item.ConduitType==ConduitType.Liquid && item.EndpointType==Endpoint.Sink &&
                PressureRegistry.IsHigh(item.ConduitType,item.Cell) && PressureDevices.HasLiquidInput(item.GameObject,item.Cell)) return true;
            return PressureDevices.CanUse(item.GameObject,item.ConduitType,item.Cell);
        }
        static bool Dispenser(ConduitDispenser __instance, ConduitType ___conduitType, int ___utilityCell, ref bool ___blocked)
        {
            if (PressureDevices.CanUse(__instance,___conduitType,___utilityCell)) return true;
            ___blocked=true; return false;
        }
        static bool VentConnected(Vent __instance,int ___cell,ref bool __result)
        {
            if (PressureDevices.CanUse(__instance,__instance.conduitType,___cell)) return true;
            __result=false; return false;
        }
        static void ExhaustSpawn(Vent ___vent,ConduitConsumer ___consumer,Storage ___storage) => PressureDevices.RegisterExhaust(___vent,___consumer,___storage);
        static bool Bridge(ConduitBridge __instance,float dt,int ___inputCell,int ___outputCell,ConduitType ___type,HandleVector<int>.Handle ___accumulator)
        {
            if (!PressureDevices.CanUse(__instance,___type,___inputCell) || !PressureDevices.CanUse(__instance,___type,___outputCell)) { BridgeEmpty(__instance); return false; }
            if (!PressureDevices.IsHighDevice(__instance)) return true;
            var flow=Conduit.GetFlowManager(___type);
            if (!flow.HasConduit(___inputCell)||!flow.HasConduit(___outputCell)) {BridgeEmpty(__instance);return false;}
            var contents=flow.GetContents(___inputCell);
            float request=contents.mass;
            if (__instance.desiredMassTransfer!=null) request=Math.Min(request,__instance.desiredMassTransfer(dt,contents.element,contents.mass,contents.temperature,contents.diseaseIdx,contents.diseaseCount,null));
            int oldGerms=contents.diseaseCount;
            float moved=PressureRegistry.Transfer(flow,___inputCell,___outputCell,request);
            if (moved<=0) {BridgeEmpty(__instance);return false;}
            Game.Instance.accumulators.Accumulate(___accumulator,moved);
            int movedGerms=oldGerms-flow.GetContents(___inputCell).diseaseCount;
            __instance.OnMassTransfer?.Invoke(contents.element,moved,contents.temperature,contents.diseaseIdx,movedGerms,null);
            return false;
        }
        static void ValveFeedback(ValveBase valve,float moved)
        {
            if (moved>0) Game.Instance.accumulators.Accumulate(valve.AccumulatorHandle,moved);
            ValveMass(valve,moved); ValveAnim(valve);
        }
        static bool Valve(ValveBase __instance,float dt,int ___inputCell,int ___outputCell,ConduitType ___conduitType)
        {
            if (!PressureDevices.CanUse(__instance,___conduitType,___inputCell)||!PressureDevices.CanUse(__instance,___conduitType,___outputCell)) {ValveFeedback(__instance,0);return false;}
            if (!PressureDevices.IsHighDevice(__instance)) return true;
            if (!PressureDevices.ValveIsOpen(__instance)) {ValveFeedback(__instance,0);return false;}
            float moved=PressureRegistry.Transfer(Conduit.GetFlowManager(___conduitType),___inputCell,___outputCell,__instance.CurrentFlow*dt);
            ValveFeedback(__instance,moved); return false;
        }
        static bool ValveVisual(ValveBase __instance)=>!PressureDevices.DrawValve(__instance);
    }
}
