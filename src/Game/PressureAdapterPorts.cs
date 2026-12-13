using System;
using HarmonyLib;
using UnityEngine;

namespace Baiye.PressureFlow
{
    // Specification cells stay fixed; actual native input/output icons follow the
    // component's saved direction. Default definitions create no duplicate endpoints.
    public sealed class PressureAdapterPorts:BuildingCellVisualizer
    {
        public bool Gas;
        delegate void DrawPort(EntityCellVisualizer owner,int cell,Sprite sprite,ref GameObject visualizer,Color tint,float scale,bool hideBG);
        static readonly DrawPort Draw=AccessTools.MethodDelegate<DrawPort>(AccessTools.Method(typeof(EntityCellVisualizer),"DrawUtilityIcon",new[]{typeof(int),typeof(Sprite),typeof(GameObject).MakeByRefType(),typeof(Color),typeof(float),typeof(bool)}));
        static readonly Func<EntityCellVisualizer,CellOffset,int> Cell=AccessTools.MethodDelegate<Func<EntityCellVisualizer,CellOffset,int>>(AccessTools.Method(typeof(EntityCellVisualizer),"ComputeCell"));
        static readonly Func<EntityCellVisualizer,Ports,bool,Sprite> SpriteFor=AccessTools.MethodDelegate<Func<EntityCellVisualizer,Ports,bool,Sprite>>(AccessTools.Method(typeof(EntityCellVisualizer),"GetSpriteForPortType"));
        PressureAdapter adapter;bool resolved;
        public static CellOffset PortOffset(bool high)=>new CellOffset(high?0:1,0);
        protected override void DefinePorts()
        {
            AddPort(Gas?Ports.GasIn:Ports.LiquidIn,PortOffset(true),Color.white,Color.white,1f,true);
            AddPort(Gas?Ports.GasOut:Ports.LiquidOut,PortOffset(false),Color.white,Color.white,1f,true);
        }
        protected override void DrawUtilityIcon(PortEntry port)
        {
            bool high=port.cellOffset.x==0;int cell=Cell(this,port.cellOffset);var type=Gas?ConduitType.Gas:ConduitType.Liquid;
            if(!resolved){adapter=GetComponent<PressureAdapter>();resolved=true;}
            bool highToLow=ReferenceEquals(adapter,null)||adapter.HighToLow;
            bool input=high==highToLow;
            port.type=Gas?(input?Ports.GasIn:Ports.GasOut):(input?Ports.LiquidIn:Ports.LiquidOut);
            var flow=Conduit.GetFlowManager(type);bool connected=flow!=null&&flow.HasConduit(cell)&&PressureRegistry.IsHigh(type,cell)==high;
            Draw(this,cell,SpriteFor(this,port.type,true),ref port.visualizer,connected?Color.white:new Color(.65f,.65f,.65f,.9f),port.scale,true);
        }
    }
}
