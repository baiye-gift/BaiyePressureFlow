using System.Collections.Generic;

namespace Baiye.PressureFlow
{
    // One queue per medium, shared by all pipe lifecycle writes. Never subscribe a
    // callback per pipe or scan pipes each frame. Renderer work follows native rebuilds.
    internal static class PressureVisualRefresh
    {
        sealed class Queue
        {
            internal HashSet<int> Pending=new HashSet<int>();
            internal HashSet<int> Flushing=new HashSet<int>();
        }
        static readonly Queue Gas=new Queue(),Liquid=new Queue();
        static Queue Get(ConduitType type)=>type==ConduitType.Gas?Gas:type==ConduitType.Liquid?Liquid:null;
        internal static void Mark(ConduitType type,int cell)
        {
            var queue=Get(type);int width=Grid.WidthInCells;
            if(queue==null||width<=0||(uint)cell>=(uint)Grid.CellCount)return;
            var cells=queue.Pending;cells.Add(cell);
            if(cell%width!=0)cells.Add(cell-1);
            if(cell%width!=width-1&&cell+1<Grid.CellCount)cells.Add(cell+1);
            if(cell>=width)cells.Add(cell-width);
            if(cell+width<Grid.CellCount)cells.Add(cell+width);
        }
        internal static void Flush(ConduitFlow flow)
        {
            var type=PressureRegistry.TypeOf(flow);var queue=Get(type);
            if(queue==null||queue.Pending.Count==0||queue.Flushing.Count!=0)return;
            var batch=queue.Pending;queue.Pending=queue.Flushing;queue.Flushing=batch;
            var layer=type==ConduitType.Gas?ObjectLayer.GasConduitTile:ObjectLayer.LiquidConduitTile;
            try {
                foreach(int cell in batch)if((uint)cell<(uint)Grid.CellCount)
                    TileVisualizer.RefreshCell(cell,layer,type==ConduitType.Gas?ObjectLayer.ReplacementGasConduit:ObjectLayer.ReplacementLiquidConduit);
            }finally{batch.Clear();}
        }
        internal static void Clear(ConduitType type)
        {
            var queue=Get(type);if(queue==null)return;queue.Pending.Clear();queue.Flushing.Clear();
        }
    }
}
