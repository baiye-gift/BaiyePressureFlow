namespace Baiye.PressureFlow
{
    public sealed class PressureAdapterVisual : KMonoBehaviour
    {
        Building building;
        KBatchedAnimController controller;
        ConduitFlow flow;
        ConduitType type;
        int high, low;
        HashedString current;
        static readonly HashedString Neutral = "arrow_neutral", Forward = "arrow_ltr", Reverse = "arrow_rtl";
        protected override void OnSpawn()
        {
            base.OnSpawn(); building = GetComponent<Building>(); controller = GetComponent<KBatchedAnimController>();
            type = GetComponent<PressureBuilding>().Gas ? ConduitType.Gas : ConduitType.Liquid;
            flow = Conduit.GetFlowManager(type);
            int cell = Grid.PosToCell(this);
            high = Grid.OffsetCell(cell,building.GetRotatedOffset(new CellOffset(0,0)));
            low = Grid.OffsetCell(cell,building.GetRotatedOffset(new CellOffset(1,0)));
            PressurePatches.DirectionsSolved += OnSolved; Refresh();
        }
        void Refresh()
        {
            int direction=ResolveDirection(flow,high,low);
            HashedString next=direction>0?Forward:direction<0?Reverse:Neutral;
            if (next != current) { current = next; controller.Play(next); }
        }
        void OnSolved(ConduitFlow solved) { if (ReferenceEquals(solved,flow)) Refresh(); }
        public static int ResolveDirection(ConduitFlow flow,int high,int low)
        {
            if (!flow.HasConduit(high)||!flow.HasConduit(low)||!PressureRegistry.IsHigh(PressureRegistry.TypeOf(flow),high)||PressureRegistry.IsHigh(PressureRegistry.TypeOf(flow),low)) return 0;
            int dx=low%Grid.WidthInCells-high%Grid.WidthInCells,dy=low/Grid.WidthInCells-high/Grid.WidthInCells;
            var forward=dx>0?ConduitFlow.FlowDirections.Right:dx<0?ConduitFlow.FlowDirections.Left:dy>0?ConduitFlow.FlowDirections.Up:ConduitFlow.FlowDirections.Down;
            var backward=dx>0?ConduitFlow.FlowDirections.Left:dx<0?ConduitFlow.FlowDirections.Right:dy>0?ConduitFlow.FlowDirections.Down:ConduitFlow.FlowDirections.Up;
            bool a=(flow.GetPermittedFlow(high)&forward)!=0,b=(flow.GetPermittedFlow(low)&backward)!=0;
            return a==b?0:a?1:-1;
        }
        protected override void OnCleanUp() { PressurePatches.DirectionsSolved -= OnSolved; base.OnCleanUp(); }
    }
}
