using System;
using System.Collections.Generic;
using HarmonyLib;
using Manager = UtilityNetworkManager<FlowUtilityNetwork, Vent>;

namespace Baiye.PressureFlow
{
    // Mutated only by main-thread building/network lifecycle, before native jobs.
    public static class PressureRegistry
    {
        // Packed adjacent cells have nearly identical high/low halves. Int64's
        // default XOR hash collapses (2n,2n+1) edges into one bucket.
        sealed class EdgeKeys : IEqualityComparer<long>
        {
            public bool Equals(long a,long b) => a==b;
            public int GetHashCode(long value)
            {
                unchecked { ulong key=(ulong)value; key^=key>>33; key*=0xff51afd7ed558ccdUL; key^=key>>33; return (int)(key^(key>>32)); }
            }
        }
        sealed class Barrier {internal int Count;internal bool Requested;}
        sealed class Layer
        {
            internal bool[] High = Array.Empty<bool>();
            internal byte[] Edges = Array.Empty<byte>();
            internal byte[] Blocked = Array.Empty<byte>();
            // Physical edges hidden while an adjacent pipe's identity is still spawning.
            // Keep intent separate from the filtered graph; no conduit-tick work is added.
            internal byte[] Suppressed = Array.Empty<byte>();
            internal readonly Dictionary<long,Barrier> Barriers=new Dictionary<long,Barrier>(new EdgeKeys());
            internal readonly Dictionary<int,int> Previews = new Dictionary<int,int>();
            internal readonly HashSet<int> Cells = new HashSet<int>();
            internal readonly Dictionary<long,int> Adapters = new Dictionary<long,int>(new EdgeKeys());
            internal Manager Manager;
            // Set by topology writes and rebuild requests, cleared by the pre-rebuild flush. Keeps the
            // sanitize cost at one scan per rebuild instead of one scan per request.
            internal bool Pending;
        }
        static readonly Layer Gas = new Layer(), Liquid = new Layer();
        static readonly AccessTools.FieldRef<ConduitFlow, ConduitType> FlowType = AccessTools.FieldRefAccess<ConduitFlow, ConduitType>("conduitType");
        static readonly AccessTools.FieldRef<ConduitFlow, float> MaxMass = AccessTools.FieldRefAccess<ConduitFlow, float>("MaxMass");
        static readonly AccessTools.FieldRef<ConduitFlow, ConduitFlow.SOAInfo> Soa = AccessTools.FieldRefAccess<ConduitFlow, ConduitFlow.SOAInfo>("soaInfo");
        static readonly AccessTools.FieldRef<Manager,UtilityNetworkGridNode[]> Physical = AccessTools.FieldRefAccess<Manager,UtilityNetworkGridNode[]>("physicalGrid");
        static readonly AccessTools.FieldRef<Manager,UtilityNetworkGridNode[]> Visual = AccessTools.FieldRefAccess<Manager,UtilityNetworkGridNode[]>("visualGrid");
        static readonly AccessTools.FieldRef<Manager,HashSet<int>> PhysicalNodes = AccessTools.FieldRefAccess<Manager,HashSet<int>>("physicalNodes");
        public static event System.Action<ConduitType,int> TopologyChanged;
        static Layer Get(ConduitType t) => t == ConduitType.Gas ? Gas : t == ConduitType.Liquid ? Liquid : null;
        static bool Valid(int c) => c >= 0 && c < Grid.CellCount;
        static void Ensure(Layer l) { if(l.High.Length != Grid.CellCount) { l.High=new bool[Grid.CellCount];l.Edges=new byte[Grid.CellCount];l.Blocked=new byte[Grid.CellCount];l.Suppressed=new byte[Grid.CellCount];l.Barriers.Clear();l.Cells.Clear();l.Adapters.Clear();l.Previews.Clear();l.Pending=false;PressureVisualRefresh.Clear(ReferenceEquals(l,Gas)?ConduitType.Gas:ConduitType.Liquid);} }
        public static void Bind(ConduitType type, Manager manager) { var l=Get(type);if(l==null)return;if(ReferenceEquals(l.Manager,manager)&&l.High.Length==Grid.CellCount)return;l.Manager=manager;Ensure(l);NormalizeAll(manager); }
        static void ResolveManager(ConduitType t,Layer l) { if(l.Manager==null && !ReferenceEquals(Game.Instance,null)) l.Manager=t==ConduitType.Gas?Game.Instance.gasConduitSystem:Game.Instance.liquidConduitSystem; }
        public static bool IsHigh(ConduitType t,int cell) { var l=Get(t);return l!=null && (uint)cell < (uint)l.High.Length && l.High[cell]; }
        public static ConduitType TypeOf(ConduitFlow flow) => FlowType(flow);
        public static float Capacity(ConduitFlow flow,int cell) => IsHigh(FlowType(flow),cell) ? PressureRules.Capacity(FlowType(flow)==ConduitType.Gas,true) : MaxMass(flow);
        public static float CapacityAtIndex(ConduitFlow flow,int index) => Capacity(flow,Soa(flow).GetCell(index));
        public static void RegisterPipe(ConduitType t,int cell) {var l=Get(t);if(l==null||!Valid(cell))return;Ensure(l);if(l.High[cell])return;l.High[cell]=true;l.Cells.Add(cell);Changed(t,l,cell);}
        public static void UnregisterPipe(ConduitType t,int cell) {var l=Get(t);if(l==null||(uint)cell>=(uint)l.High.Length)return;l.High[cell]=false;Changed(t,l,cell);if(l.Edges[cell]==0&&l.Blocked[cell]==0)l.Cells.Remove(cell);}
        // Ghosts affect display reads only. They never enter capacity or physical graph identity.
        public static void RegisterPreview(ConduitType t,int cell) {var l=Get(t);if(l==null||!Valid(cell))return;Ensure(l);l.Previews.TryGetValue(cell,out int count);l.Previews[cell]=count+1;}
        public static void UnregisterPreview(ConduitType t,int cell) {var l=Get(t);if(l==null||!l.Previews.TryGetValue(cell,out int count))return;if(count>1)l.Previews[cell]=count-1;else l.Previews.Remove(cell);}
        static bool VisualHigh(ConduitType t,int cell) => IsHigh(t,cell)||(Get(t)?.Previews.ContainsKey(cell)??false);
        static int Direction(int a,int b) {
            if(!Valid(a)||!Valid(b)||Grid.WidthInCells<=0)return 0;
            if(b==a-1 && a%Grid.WidthInCells!=0)return 1;
            if(b==a+1 && b%Grid.WidthInCells!=0)return 2;
            if(b==a+Grid.WidthInCells)return 4;
            if(b==a-Grid.WidthInCells)return 8;
            return 0;
        }
        static int Opposite(int d) => d==1?2:d==2?1:d==4?8:4;
        static int Neighbor(int c,int d) => d==1?c-1:d==2?c+1:d==4?c+Grid.WidthInCells:c-Grid.WidthInCells;
        static long Key(int high,int low) => ((long)high<<32)|(uint)low;
        public static void RegisterAdapter(ConduitType t,int highCell,int lowCell) {
            var l=Get(t);int d=Direction(highCell,lowCell);if(l==null||d==0)throw new ArgumentException("Pressure adapter ports must be adjacent valid cells.");Ensure(l);
            long k=Key(highCell,lowCell);l.Adapters.TryGetValue(k,out int count);l.Adapters[k]=count+1;
            l.Edges[highCell]|=(byte)d;l.Edges[lowCell]|=(byte)Opposite(d);l.Cells.Add(highCell);l.Cells.Add(lowCell);
            Changed(t,l,highCell);Changed(t,l,lowCell);RestoreAdapter(l,highCell,lowCell);
        }
        public static void UnregisterAdapter(ConduitType t,int highCell,int lowCell) {
            var l=Get(t);if(l==null||!l.Adapters.TryGetValue(Key(highCell,lowCell),out int count))return;
            if(count>1){l.Adapters[Key(highCell,lowCell)]=count-1;return;}l.Adapters.Remove(Key(highCell,lowCell));
            int d=Direction(highCell,lowCell);if(d==0)return;
            if(!l.Adapters.ContainsKey(Key(lowCell,highCell))){l.Edges[highCell]&=(byte)~d;l.Edges[lowCell]&=(byte)~Opposite(d);}
            Changed(t,l,highCell);Changed(t,l,lowCell);
            if(!l.High[highCell]&&l.Edges[highCell]==0&&l.Blocked[highCell]==0)l.Cells.Remove(highCell);if(!l.High[lowCell]&&l.Edges[lowCell]==0&&l.Blocked[lowCell]==0)l.Cells.Remove(lowCell);
        }
        static long BarrierKey(int a,int b)=>a<b?Key(a,b):Key(b,a);
        static bool IsBlocked(Layer l,int cell,int direction)=>(uint)cell<(uint)l.Blocked.Length&&(l.Blocked[cell]&direction)!=0;
        public static void RegisterBarrier(ConduitType t,int a,int b)
        {
            var l=Get(t);int d=Direction(a,b);if(l==null||d==0)throw new ArgumentException("Directional device ports must be adjacent.");Ensure(l);
            long key=BarrierKey(a,b);if(l.Barriers.TryGetValue(key,out var existing)){existing.Count++;return;}
            ResolveManager(t,l);var p=l.Manager==null?null:Physical(l.Manager);
            bool requested=p!=null&&(((int)p[a].connections&d)!=0||((int)p[b].connections&Opposite(d))!=0);
            l.Barriers[key]=new Barrier{Count=1,Requested=requested};l.Blocked[a]|=(byte)d;l.Blocked[b]|=(byte)Opposite(d);l.Cells.Add(a);l.Cells.Add(b);Changed(t,l,a);
        }
        public static void UnregisterBarrier(ConduitType t,int a,int b)
        {
            var l=Get(t);if(l==null||!l.Barriers.TryGetValue(BarrierKey(a,b),out var barrier))return;
            if(--barrier.Count>0)return;l.Barriers.Remove(BarrierKey(a,b));int d=Direction(a,b);l.Blocked[a]&=(byte)~d;l.Blocked[b]&=(byte)~Opposite(d);
            if(l.Manager!=null){var p=Physical(l.Manager);var v=Visual(l.Manager);var nodes=PhysicalNodes(l.Manager);
                bool restore=barrier.Requested&&nodes.Contains(a)&&nodes.Contains(b)&&CanConnect(t,a,b);
                if(restore){p[a].connections|=(UtilityConnections)d;p[b].connections|=(UtilityConnections)Opposite(d);}
                else {p[a].connections&=(UtilityConnections)~d;p[b].connections&=(UtilityConnections)~Opposite(d);}
                if(v!=null){if(restore){v[a].connections|=(UtilityConnections)d;v[b].connections|=(UtilityConnections)Opposite(d);}else{v[a].connections&=(UtilityConnections)~d;v[b].connections&=(UtilityConnections)~Opposite(d);}}
                Changed(t,l,a);
            }
            if(!l.High[a]&&l.Edges[a]==0&&l.Blocked[a]==0)l.Cells.Remove(a);if(!l.High[b]&&l.Edges[b]==0&&l.Blocked[b]==0)l.Cells.Remove(b);
        }
        public static void RecordPhysicalIntent(Manager manager,int cell,UtilityConnections mask,bool additive)
        {
            if(!TryType(manager,out var t))return;var l=Get(t);if((uint)cell>=(uint)l.Blocked.Length)return;
            // An explicit edit supersedes hidden intent on both sides of an edge.
            // Native Reconnect only adds reciprocal bits; it cannot clear our cache.
            if(!additive)for(int d=1;d<=8;d<<=1)if(((int)mask&d)==0){l.Suppressed[cell]&=(byte)~d;int n=Neighbor(cell,d);if(Direction(cell,n)!=0)l.Suppressed[n]&=(byte)~Opposite(d);}
            int hidden=(int)mask&~(int)Filter(manager,cell,mask);
            if(hidden!=0)l.Suppressed[cell]|=(byte)hidden;
            for(int d=1;d<=8;d<<=1)if((l.Blocked[cell]&d)!=0&&(!additive||((int)mask&d)!=0))l.Barriers[BarrierKey(cell,Neighbor(cell,d))].Requested=((int)mask&d)!=0;
        }
        // The native visualizer serializes this design mask and reuses it for edits.
        // Keep hidden requested edges here; physical/display graph queries stay filtered.
        public static UtilityConnections RestoreRequestedMask(Manager manager,int cell,UtilityConnections mask)
        {
            if(!TryType(manager,out var t))return mask;var l=Get(t);if((uint)cell>=(uint)l.Blocked.Length)return mask;
            int result=(int)mask|l.Suppressed[cell];
            for(int d=1;d<=8;d<<=1)if((l.Blocked[cell]&d)!=0){if(l.Barriers[BarrierKey(cell,Neighbor(cell,d))].Requested)result|=d;else result&=~d;}
            return (UtilityConnections)result;
        }
        public static bool CanConnect(ConduitType t,int a,int b) {
            int d=Direction(a,b);if(d==0)return false;var l=Get(t);if(l==null)return true;
            if(IsBlocked(l,a,d))return false;bool ah=IsHigh(t,a),bh=IsHigh(t,b);if(ah==bh)return true;
            // Ordered class identity prevents a reversed/replaced adapter from granting a wrong edge.
            return (uint)a<(uint)l.Edges.Length && (l.Edges[a]&d)!=0 && l.Adapters.ContainsKey(ah?Key(a,b):Key(b,a));
        }
        static bool TryType(Manager m,out ConduitType t) {if(ReferenceEquals(m,Gas.Manager)){t=ConduitType.Gas;return true;}if(ReferenceEquals(m,Liquid.Manager)){t=ConduitType.Liquid;return true;}t=ConduitType.None;return false;}
        public static UtilityConnections Filter(Manager m,int cell,UtilityConnections mask) => FilterMask(m,cell,mask,false);
        public static UtilityConnections FilterVisual(Manager m,int cell,UtilityConnections mask) => FilterMask(m,cell,mask,true);
        static UtilityConnections FilterMask(Manager m,int cell,UtilityConnections mask,bool visual) {
            if(!TryType(m,out var t))return mask;int result=(int)mask;
            for(int d=1;d<=8;d<<=1)if((result&d)!=0&&!(visual?CanConnectVisual(t,cell,Neighbor(cell,d)):CanConnect(t,cell,Neighbor(cell,d))))result&=~d;
            return (UtilityConnections)result;
        }
        static bool CanConnectVisual(ConduitType t,int a,int b) {
            int d=Direction(a,b);if(d==0)return false;var l=Get(t);if(l!=null&&IsBlocked(l,a,d))return false;bool ah=VisualHigh(t,a),bh=VisualHigh(t,b);if(ah==bh)return true;
            return l!=null&&(uint)a<(uint)l.Edges.Length&&(l.Edges[a]&d)!=0&&l.Adapters.ContainsKey(ah?Key(a,b):Key(b,a));
        }
        // Native visual masks are raw intent. Filtering writes would permanently lose ghost edges.
        static void Normalize(Manager m,int c) {
            var p=Physical(m);if(p==null||(uint)c>=(uint)p.Length||!TryType(m,out var t))return;
            var l=Get(t);var raw=p[c].connections;var filtered=Filter(m,c,raw);int hidden=(int)raw&~(int)filtered;
            if(hidden!=0)l.Suppressed[c]|=(byte)hidden;p[c].connections=filtered;
            if(raw!=filtered)PressureVisualRefresh.Mark(t,c);
            var nodes=PhysicalNodes(m);if(!nodes.Contains(c))return;
            for(int d=1;d<=8;d<<=1)if((l.Suppressed[c]&d)!=0){int n=Neighbor(c,d);if(Direction(c,n)==0||!nodes.Contains(n)||!CanConnect(t,c,n))continue;
                if(((int)p[c].connections&d)==0)PressureVisualRefresh.Mark(t,c);
                if(((int)p[n].connections&Opposite(d))==0)PressureVisualRefresh.Mark(t,n);
                p[c].connections|=(UtilityConnections)d;p[n].connections|=(UtilityConnections)Opposite(d);l.Suppressed[c]&=(byte)~d;l.Suppressed[n]&=(byte)~Opposite(d);}
        }
        public static void NormalizeLocal(Manager m,int cell)=>NormalizeArea(m,cell,true);
        static void NormalizeArea(Manager m,int cell,bool markVisual) {
            if(!TryType(m,out var t))return;Normalize(m,cell);
            for(int d=1;d<=8;d<<=1){int n=Neighbor(cell,d);if(Direction(cell,n)!=0)Normalize(m,n);}
            if(markVisual)PressureVisualRefresh.Mark(t,cell);
            TopologyChanged?.Invoke(t,cell);
        }
        public static void NormalizeAll(Manager m) {if(!TryType(m,out var t))return;foreach(int c in Get(t).Cells)NormalizeArea(m,c,false);}
        public static void MarkPending(Manager m) {if(!TryType(m,out var t))return;Get(t).Pending=true;}
        // Runs before the first network of a rebuild is assembled, so raw foreign writes to the stored
        // physical masks are filtered before the graph reads them (same timing as the old RebuildNetworks
        // prefix, without patching the shared generic body).
        public static void FlushPending() { FlushPending(Gas); FlushPending(Liquid); }
        static void FlushPending(Layer l) { if(!l.Pending)return;l.Pending=false;if(!ReferenceEquals(l.Manager,null))NormalizeAll(l.Manager); }
        static void Changed(ConduitType t,Layer l,int cell) {
            PressureVisualRefresh.Mark(t,cell);
            ResolveManager(t,l);if(l.Manager==null)return;NormalizeLocal(l.Manager,cell);
            // A pipe may register after its adapter; re-authorize only adjacent adapter pairs.
            for(int d=1;d<=8;d<<=1)if((l.Edges[cell]&d)!=0)RestoreAdapter(l,cell,Neighbor(cell,d));
            l.Manager.ForceRebuildNetworks();
        }
        static void RestoreAdapter(Layer l,int a,int b) {
            if(l.Manager==null)return;var t=ReferenceEquals(l,Gas)?ConduitType.Gas:ConduitType.Liquid;
            if(IsHigh(t,a)==IsHigh(t,b)||!CanConnect(t,a,b))return;
            int d=Direction(a,b);var p=Physical(l.Manager);var v=Visual(l.Manager);
            // Only actual pipe nodes may acquire a physical edge.
            var nodes=PhysicalNodes(l.Manager);
            if(nodes.Contains(a)&&nodes.Contains(b)){p[a].connections|=(UtilityConnections)d;p[b].connections|=(UtilityConnections)Opposite(d);}
            if(v!=null){v[a].connections|=(UtilityConnections)d;v[b].connections|=(UtilityConnections)Opposite(d);}
            PressureVisualRefresh.Mark(t,a);PressureVisualRefresh.Mark(t,b);
            l.Manager.ForceRebuildNetworks();TopologyChanged?.Invoke(t,a);TopologyChanged?.Invoke(t,b);
        }
        public static int RemainingGerms(int nativeRemaining,ConduitFlow flow,int source,int destination,int original,int moved) => IsHigh(FlowType(flow),source)||IsHigh(FlowType(flow),destination) ? Math.Max(0,original-moved) : nativeRemaining;
        // Directed high-pressure devices call this once; passive adapters never do.
        // Native injection owns element compatibility, temperature mixing and strain merging.
        public static float Transfer(ConduitFlow flow,int source,int destination,float requestedMass)
        {
            if(source==destination||!IsHigh(FlowType(flow),source)||!IsHigh(FlowType(flow),destination)||!flow.HasConduit(source)||!flow.HasConduit(destination)||float.IsNaN(requestedMass)||requestedMass<=0)return 0;
            return TransferPacket(flow,source,destination,requestedMass,flow.GetContents(source).temperature);
        }
        public static float TransferConditioned(ConduitFlow flow,int source,int destination,float requestedMass,float target)
        {
            var type=FlowType(flow);
            if(source==destination||IsHigh(type,source)!=IsHigh(type,destination)||!flow.HasConduit(source)||!flow.HasConduit(destination)||float.IsNaN(requestedMass)||requestedMass<=0||float.IsNaN(target)||float.IsInfinity(target)||target<1||target>10000)return 0;
            var output=flow.GetContents(destination);
            if(output.mass>0&&ThermostatRules.NeedsConditioning(output.temperature,target))return 0;
            return TransferPacket(flow,source,destination,requestedMass,target);
        }
        // The local barrier keeps native source/sink graphs separate. Only this packet
        // path crosses it; registering an adapter must never authorize a physical edge.
        public static float TransferAcrossAdapter(ConduitFlow flow,int source,int destination,float requestedMass)
        {
            if(flow==null||source==destination||float.IsNaN(requestedMass)||requestedMass<=0)return 0;
            var type=FlowType(flow);var layer=Get(type);int direction=Direction(source,destination);
            if(layer==null||direction==0||!layer.Barriers.ContainsKey(BarrierKey(source,destination))||!IsBlocked(layer,source,direction)||
                IsHigh(type,source)==IsHigh(type,destination)||!flow.HasConduit(source)||!flow.HasConduit(destination))return 0;
            return TransferPacket(flow,source,destination,requestedMass,flow.GetContents(source).temperature);
        }
        static float TransferPacket(ConduitFlow flow,int source,int destination,float requestedMass,float temperature)
        {
            var from=flow.GetContents(source);var to=flow.GetContents(destination);
            float amount=Math.Min(requestedMass,Math.Min(from.mass,Math.Max(0,Capacity(flow,destination)-to.mass)));
            if(amount<=0)return 0;
            int submitted=(int)(amount/from.mass*from.diseaseCount);
            float accepted=flow.AddElement(destination,from.element,amount,temperature,from.diseaseIdx,submitted);
            if(accepted<=0)return 0;
            int transferred=(int)(accepted/amount*submitted);
            flow.RemoveElement(source,accepted);
            var remainder=flow.GetContents(source);
            if(remainder.mass>0){remainder.diseaseCount=Math.Max(0,from.diseaseCount-transferred);remainder.diseaseIdx=remainder.diseaseCount>0?from.diseaseIdx:byte.MaxValue;flow.SetContents(source,remainder);}
            return accepted;
        }
        public static void Clear() { foreach(var l in new[]{Gas,Liquid}) {l.High=Array.Empty<bool>();l.Edges=Array.Empty<byte>();l.Blocked=Array.Empty<byte>();l.Suppressed=Array.Empty<byte>();l.Barriers.Clear();l.Cells.Clear();l.Adapters.Clear();l.Previews.Clear();l.Manager=null;l.Pending=false;}PressureVisualRefresh.Clear(ConduitType.Gas);PressureVisualRefresh.Clear(ConduitType.Liquid); }
    }
}


