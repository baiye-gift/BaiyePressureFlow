# 原生接口与补丁范围

开发验证目标：本机 U59-744825-SCRPA。所有补丁以单独 Harmony owner 安装；容量补丁核对原生 IL，一旦不匹配撤销该 owner 的补丁并报告，不留下半套实现。

| 原生路径 | 本 Mod 行为 |
|---|---|
| ConduitFlow.AddElement / IsConduitFull | 查询目标世界格的缓存身份，普通容量保持原值。 |
| ConduitFlow.UpdateConduit | 使用目标格容量；高压参与分包时用原菌数减去已转菌数，避免反复舍入丢菌。其余原生路径保留。 |
| OnDeserialized | 在建筑身份尚未恢复前保留存档正质量，不按普通上限截断。 |
| FreezeConduitContents / MeltConduitContents | SOA 索引先转换为世界格，再按对应容量使用原生相变阈值。 |
| UtilityNetworkManager<FlowUtilityNetwork,Vent> | Reconnect 后局部规范物理连接；重建请求只置待处理标记，在 FlowUtilityNetwork 构造且图组装前清理一次。不挂钩共享泛型 RebuildNetworks/Update；其他网络经类型判断放行。Set/Add 保存原始连接意图及暂时隐藏的边，邻管身份就绪后局部恢复，显式断线同时清除两侧缓存。GetConnections 区分物理/视觉，GetDisplayConnections 过滤显示。保留原始 visualGrid。 |
| Conduit.OnSpawn | 已完工自建管在原生注册之前标记。未完工管使用单独视觉身份计数，不参与真实容量。 |
| KAnimGraphTileVisualizer.OnSpawn / Refresh / UpdateConnections | 自建管预览/施工对象同步视觉格，局部失效；Refresh 内单一 GetConnections 调用改由包装方法读取原始请求边，保存回原生 Connections 字段，避免显示过滤丢失设备下面的连线意图。动画仍由筛选后的 GetVisualizerString 决定；无独立 Update。 |
| ConduitFlow.OnUtilityNetworksRebuilt 后缀 | 原生重建结束后刷新本介质缓存的受影响格及四邻格，随后保留原有方向通知事件。队列去重，清洁重建不重绘全网；无逐帧扫描。 |
| ConduitBridge / ValveBase.ConduitUpdate | 自建高压器件使用真实 AddElement/RemoveElement 搬运并保留原生反馈；普通器件原路径，错规格拒绝。阀门仍调用原生累计器与虚动画方法。 |
| ValveBase.UpdateAnim / OperationalValve.UpdateAnim | 仅已注册本Mod阀门改为显示手动开关、有效工作条件及流量设定决定的open/closed静态姿态。普通阀原路径。组件状态变化时才切换动画，统计与OnMassTransfer仍保留。 |
| ConduitConsumer.Consume / ConduitDispenser.Dispense / Vent.IsConnected | 拒绝接口与管段规格不匹配。高压排口在 Exhaust.OnSpawn 或已有 Exhaust 注册其消费者身份和容量。 |
| FlowUtilityNetwork.AddItem | 普通/高压源汇只能加入对应规格的实际格；普通 Conduit 节点保留原生。 |
| ElementFilter.OnConduitTick / AirConditioner.UpdateState | 普通设备多端口均需普通管，避免绕过常规消费者/排放器。UpdateState 是含实际输出的实例方法；静态 UpdateStateCb 仅作环境温度采样，保持原生。 |
| Db.Initialize / Game.OnCleanUp | 注册菜单、科技；清空世界身份、器件缓存。 |
| SliderSet.SetTarget(ISliderControl,int) | 仅对本 Mod 恒温器保护侧栏绑定期的自动写回；离开绑定后正常处理用户输入。异常路径释放绑定状态并保留原异常。其他控件原样运行。 |
| 可选RonivansLegacy HighPressureConduitRegistration.GetMaxConduitCapacityAt | 仅已加载该Mod时安装postfix。本Mod实际液/气管格且非管桥查询时返回200/20kg，其余结果原样返回；OnLoad及Db初始化前各检查一次，幂等安装。避免其额外超压检查把自身满载高压管视为普通管。无第三方编译依赖，不修改第三方文件或注册表。 |

0.2.6起转接头使用独立Sink/Source端点，HP/LP相邻格之间注册局部屏障，物理/显示连接均禁止背后直通。方向由保存的highToLow配置选择，切向只清理引用归属相同的端点再注册新角色。TransferAcrossAdapter仅跨有屏障的相邻异规格管格调用原生分包路径；接收容量、余量、温度及菌株合并规则沿用原版。端点授权按具体NetworkItem引用和预期规格缓存，不把同一建筑整体当成高压设备。旧被动授权API保留供既有内部回归，但新建筑不再调用。

恒温器及本 Mod 两格阀的入口/出口之间注册局部屏障，防止相邻管段直接绕过设备；SetConnections/AddConnection 记录原始连线请求，拆除屏障按请求恢复。屏障不隔断旁侧支管。原生可视组件保存原始请求掩码，因此读档顺序和刷新不会把隐藏连接变成玩家主动断线；实际物理图和显示查询始终过滤屏障边。

恒温器注册自己的原生 Sink/Source 端点及缓存的 ConduitFlow 更新委托，每原生管网周期执行一次。仅移除引用归属相同的端点，已有其他端点则停机；普通/高压身份改变时才重建归属。使用 Operational/EnergyConsumer/RequireInputs 控制供电与自动化，原生侧栏和 CopyBuildingSettings 负责交互。转移通过 AddElement/RemoveElement，只对被接收流体给定目标温度；旧温度出口等待排空。没有内部存储、环境热注入或每帧扫描。

当前元素改变或入口变空时才更新安全物态范围；仅当该建筑被选中时刷新原生侧栏。空管显示常用区间，保存目标不会因显示区间收窄而改变。转接头图标复用原生BuildingCellVisualizer及原生输入/输出Sprite，读取当前方向决定两端角色；移除旧程序生成的两张中性HP/LP图，永久规格文字保留在建筑美术中。

缓存字段访问器在初始化时创建，运行循环不反射、不解析设置、不分配 LINQ 集合。桥阀调用原生混温和菌株合并规则；不同菌株仍按原版合并规则处理，不能声称多菌株各自守恒。

阀门手动控制采用ISidescreenButtonControl，保存单个isOpen布尔值。阀门到控制组件的引用在生成时缓存、清理时移除，输运更新仅一次字典查询；关闭时反馈零流量并停止搬运。调节阀不改CurrentFlow，重开沿用原设定。自动化开关阀通过单独Operational条件与原有供电/信号条件合并，恢复后原生OperationalValve采用额定MaxFlow；它没有额外调流滑块。

参考“管道系统 1.5”时只检查了本地元数据及机制范围。它替换全局流系统并补丁大量原生路径；这只说明潜在重叠面，未证明用户历史冲突的根因。未复制或打包其实现。
