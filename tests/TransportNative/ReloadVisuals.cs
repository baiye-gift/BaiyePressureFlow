using System;
using System.Collections.Generic;
using HarmonyLib;
using Baiye.PressureFlow;
using Manager = UtilityNetworkManager<FlowUtilityNetwork,Vent>;

static partial class Program
{
 static Manager visualHostManager;
 static readonly Dictionary<int,string> displayedPipeAnimations=new();
 static readonly Dictionary<int,int> refreshedPipeCells=new();
 static ObjectLayer expectedPipeLayer;
 static Manager VisualManager(ConduitType type,params int[] cells)
 {
  var m=(Manager)Construct(typeof(Manager),Grid.WidthInCells,Grid.HeightInCells,(int)(type==ConduitType.Gas?ObjectLayer.GasConduit:ObjectLayer.LiquidConduit));
  foreach(int cell in cells){((HashSet<int>)Get(m,"physicalNodes")).Add(cell);((HashSet<int>)Get(m,"visualNodes")).Add(cell);}
  PressureRegistry.Bind(type,m);return m;
 }
 // HOST boundary: Unity tile objects/animation controllers cannot execute under CoreCLR.
 // Keep native manager display filtering and string selection real; record the animation
 // the renderer would read only when production actually requests a RefreshCell.
 static bool HostTileRefresh(int __0,ObjectLayer __1,ObjectLayer __2)
 {
  Assert(__1==expectedPipeLayer&&__2==(expectedPipeLayer==ObjectLayer.GasConduitTile?ObjectLayer.ReplacementGasConduit:ObjectLayer.ReplacementLiquidConduit),"wrong tile refresh layer");
  displayedPipeAnimations[__0]=visualHostManager.GetVisualizerString(__0);
  refreshedPipeCells.TryGetValue(__0,out int count);refreshedPipeCells[__0]=count+1;
  return false;
 }
 static void AfterVisualRebuild(Manager manager,ConduitType type)
 {
  Rebuild(manager);var flow=Flow();Set(flow,"conduitType",type);
  AccessTools.Method(typeof(PressurePatches),"DirectionsPostfix").Invoke(null,new object[]{flow});
 }
 static void ReloadVisualTests()
 {
  var host=new Harmony("Baiye.PressureFlow.ReloadVisualHost");
  host.Patch(AccessTools.Method(typeof(TileVisualizer),"RefreshCell",new[]{typeof(int),typeof(ObjectLayer),typeof(ObjectLayer)}),prefix:new HarmonyMethod(typeof(Program),nameof(HostTileRefresh)));
  Console.WriteLine("HOST: RefreshCell captures native display animation selection; after-rebuild callback delivered without Unity job/render execution.");
  try {
   Test("late loaded pipe identities refresh a stale half arm after native network rebuild",()=>{
    foreach(var medium in new[]{ConduitType.Liquid,ConduitType.Gas})foreach(bool reverse in new[]{false,true}) {
     PressureRegistry.Clear();var m=VisualManager(medium,42,43,44);expectedPipeLayer=medium==ConduitType.Gas?ObjectLayer.GasConduitTile:ObjectLayer.LiquidConduitTile;
     foreach(int cell in new[]{42,43,44})PressureRegistry.RegisterPipe(medium,cell);
     m.SetConnections(UtilityConnections.Right,42,true);m.SetConnections(UtilityConnections.Left|UtilityConnections.Right,43,true);m.SetConnections(UtilityConnections.Left,44,true);
     var saved=new[]{PressurePatches.StoredConnections(m,42,true),PressurePatches.StoredConnections(m,43,true),PressurePatches.StoredConnections(m,44,true)};
     PressureRegistry.Clear();m=VisualManager(medium,42,43,44);visualHostManager=m;displayedPipeAnimations.Clear();refreshedPipeCells.Clear();
     for(int i=0;i<3;i++)m.SetConnections(saved[i],42+i,true);
     PressureRegistry.RegisterPipe(medium,43);PressureRegistry.RegisterPipe(medium,reverse?44:42);
     TileVisualizer.RefreshCell(43,expectedPipeLayer,medium==ConduitType.Gas?ObjectLayer.ReplacementGasConduit:ObjectLayer.ReplacementLiquidConduit);
     Assert(displayedPipeAnimations[43]==(reverse?"R":"L"),"fixture did not reproduce half arm");
     PressureRegistry.RegisterPipe(medium,reverse?42:44);
     Assert(m.GetVisualizerString(43)=="LR","real graph did not restore both arms");
     Assert(displayedPipeAnimations[43]!=("LR"),"fixture accidentally refreshed before callback");
     AfterVisualRebuild(m,medium);
     Assert(displayedPipeAnimations[43]=="LR","renderer still holds stale half arm after late identity restoration");
    }
   });
   Test("post rebuild pipe visual refresh preserves explicit disconnect pressure isolation and barrier",()=>{
    foreach(int mode in new[]{0,1,2}) {
     PressureRegistry.Clear();var m=ManagerFixture(42,43,44);visualHostManager=m;expectedPipeLayer=ObjectLayer.LiquidConduitTile;displayedPipeAnimations.Clear();refreshedPipeCells.Clear();
     m.SetConnections(UtilityConnections.Right,42,true);m.SetConnections(UtilityConnections.Left|UtilityConnections.Right,43,true);m.SetConnections(UtilityConnections.Left,44,true);
     PressureRegistry.RegisterPipe(ConduitType.Liquid,42);PressureRegistry.RegisterPipe(ConduitType.Liquid,43);
     if(mode!=1)PressureRegistry.RegisterPipe(ConduitType.Liquid,44);
     if(mode==0){m.SetConnections(UtilityConnections.Left,43,true);m.SetConnections(0,44,true);}
     if(mode==2)PressureRegistry.RegisterBarrier(ConduitType.Liquid,43,44);
     AfterVisualRebuild(m,ConduitType.Liquid);
     Assert(displayedPipeAnimations.TryGetValue(43,out string displayed)&&displayed=="L","visual refresh missed or reopened a forbidden right arm mode="+mode);
     Assert((m.GetConnections(43,true)&UtilityConnections.Right)==0,"visual refresh reopened physical edge");
    }
   });
   Test("dirty visual refresh coalesces local cells and skips clean unrelated rebuilds",()=>{
    var m=ManagerFixture(42,43,44,142);visualHostManager=m;expectedPipeLayer=ObjectLayer.LiquidConduitTile;
    PressureRegistry.RegisterPipe(ConduitType.Liquid,142);AfterVisualRebuild(m,ConduitType.Liquid);refreshedPipeCells.Clear();
    for(int i=0;i<100;i++)PressureRegistry.NormalizeLocal(m,42);
    AfterVisualRebuild(m,ConduitType.Liquid);
    Assert(refreshedPipeCells.Count==5,"refresh did not stay within one local cell and four neighbors");
    foreach(int cell in new[]{22,41,42,43,62})Assert(refreshedPipeCells.TryGetValue(cell,out int count)&&count==1,"local neighbor missing or repeated");
    refreshedPipeCells.Clear();AfterVisualRebuild(m,ConduitType.Liquid);Assert(refreshedPipeCells.Count==0,"clean rebuild refreshed whole registered network");
   });
   Test("visual dirty queues clear on world change and do not wrap map edges",()=>{
    var m=ManagerFixture(39);visualHostManager=m;expectedPipeLayer=ObjectLayer.LiquidConduitTile;
    PressureRegistry.RegisterPipe(ConduitType.Liquid,39);PressureRegistry.Clear();m=ManagerFixture(39);visualHostManager=m;refreshedPipeCells.Clear();
    AfterVisualRebuild(m,ConduitType.Liquid);Assert(refreshedPipeCells.Count==0,"old-world refresh remained queued");
    PressureRegistry.RegisterPipe(ConduitType.Liquid,39);AfterVisualRebuild(m,ConduitType.Liquid);
    Assert(refreshedPipeCells.Count==4&&refreshedPipeCells.ContainsKey(19)&&refreshedPipeCells.ContainsKey(38)&&refreshedPipeCells.ContainsKey(39)&&refreshedPipeCells.ContainsKey(59),"map edge wrapped or dropped valid neighbor");
   });
  }finally{host.UnpatchAll(host.Id);visualHostManager=null;displayedPipeAnimations.Clear();refreshedPipeCells.Clear();}
 }
}
