# 原生接口与补丁范围

开发验证目标：本机 U59-744825-SCRPA。所有补丁以单独 Harmony owner 安装；容量补丁核对原生 IL，一旦不匹配撤销该 owner 的补丁并报告，不留下半套实现。

| 原生路径 | 本 Mod 行为 |
|---|---|
| ConduitFlow.AddElement / IsConduitFull | 查询目标世界格的缓存身份，普通容量保持原值。 |
| ConduitFlow.UpdateConduit | 使用目标格容量；高压参与分包时用原菌数减去已转菌数，避免反复舍入丢菌。其余原生路径保留。 |
| OnDeserialized | 在建筑身份尚未恢复前保留存档正质量，不按普通上限截断。 |
| FreezeConduitContents / MeltConduitContents | SOA 索引先转换为世界格，再按对应容量使用原生相变阈值。 |
| UtilityNetworkManager<FlowUtilityNetwork,Vent> | Reconnect 后与 RebuildNetworks 前规范物理连接；AddConnection 仅过滤物理写入。GetConnections 区分物理/视觉，GetDisplayConnections 过滤显示。保留原始 visualGrid，防止移动施工预览永久丢失连接意图。 |
| Conduit.OnSpawn | 已完工自建管在原生注册之前标记。未完工管使用单独视觉身份计数，不参与真实容量。 |
| KAnimGraphTileVisualizer.OnSpawn / Refresh / UpdateConnections | 仅自建管预览/施工对象同步视觉格，局部失效；无独立 Update。 |
| ConduitFlow.OnUtilityNetworksRebuilt 后缀 | 原生 BuildNetworkTask.Finish 全部结束后通知转接头箭头；只在方向变化时切换静态动画。 |
| ConduitBridge / ValveBase.ConduitUpdate | 自建高压器件使用真实 AddElement/RemoveElement 搬运并保留原生反馈；普通器件原路径，错规格拒绝。阀门仍调用原生累计器与虚动画方法。 |
| ConduitConsumer.Consume / ConduitDispenser.Dispense / Vent.IsConnected | 拒绝接口与管段规格不匹配。高压排口在 Exhaust.OnSpawn 或已有 Exhaust 注册其消费者身份和容量。 |
| FlowUtilityNetwork.AddItem | 普通/高压源汇只能加入对应规格的实际格；普通 Conduit 节点保留原生。 |
| ElementFilter.OnConduitTick / AirConditioner.UpdateStateCb | 普通设备多端口均需普通管，避免绕过常规消费者/排放器。 |
| Db.Initialize / Game.OnCleanUp | 注册菜单、科技；清空世界身份、器件缓存。 |

转接头授权的只是相邻 HP/LP 两格的连接边，不创建源汇、不存流体、不按质量差判向。原生统一图负责方向与传输。

缓存字段访问器在初始化时创建，运行循环不反射、不解析设置、不分配 LINQ 集合。桥阀调用原生混温和菌株合并规则；不同菌株仍按原版合并规则处理，不能声称多菌株各自守恒。

参考“管道系统 1.5”时只检查了本地元数据及机制范围。它替换全局流系统并补丁大量原生路径；这只说明潜在重叠面，未证明用户历史冲突的根因。未复制或打包其实现。
