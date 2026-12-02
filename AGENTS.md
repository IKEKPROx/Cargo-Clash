# Cargo Clash 工程规则

给在这个仓库里工作的 agent 和人看。玩法规则以设计文档（`Docs/设计文档_v0.6.0.md`）为准，这里只写做工程时要遵守的事。

接手前先读 `Docs/修改记录与交接说明.md`：里面有做过什么、现在到哪一步、还差什么。

## 技术栈

- Unity **6000.6.1f1**，URP，Input System。不要升级版本。
- 联网用 **Netcode for GameObjects 2.13.x**。NGO 3.x 要 Unity 6.7，不能用。
- 开房用 Multiplayer Services 的 Sessions 和 Relay。工程没连 Unity Cloud 时退回局域网房间，房间码是主机 IP。
- 不新增包，除非先和大家确认。包版本以 `Packages/packages-lock.json` 为准。

## 谁说了算

| 内容 | 由谁控制 | 在哪里 |
|---|---|---|
| 角色移动 | 角色的拥有者（NetworkTransform 设为 Owner 权限） | `PlayerAvatar.TickOwner` |
| 机器人 | 主机拥有，走和玩家一样的代码。强度（速度、反应、多常找人打、对真人打折扣、重砸）在 `GameConfig` 的 Bots 一栏 | `BotBrain` 实现 `ICharacterInput` |
| 冲撞判定、倒地、掉货 | 主机 | `PlayerAvatar.ServerCheckRamHit`、`ServerKnockDown` |
| 打人、喷气、重锤 | 拥有者把准星对着的敌人的 ID 发给主机；主机查距离、数这是第几下，再判定推开或倒地 | `PlayerAvatar.UpdateTools`、`ServerSwing`、`ServerSlam`、`ServerTakeHit` |
| 血量、击败、重生 | 主机。血量是 `NetworkVariable`，击败时通知所有人出战报，到时间把人传回出生点 | `PlayerAvatar.ServerKnockOut`、`ServerRespawn`、`MatchDirector.ServerOnKnockedOut` |
| 体型、帽子、眼镜、脸 | 各人在自己电脑上选，加入房间时发给主机，开局前还能改；主机开局时放进角色，体型决定血量、速度和伤害 | `SessionRoster.SetLookRpc`、`PlayerAvatar.LookVar`、`GameConfig.Stats` |
| 吸货、吸人 | 拥有者只说按着右键。主机用身体朝向算前方：货由主机拉动，人由主机通知他的拥有者（`PullRpc`），因为移动归拥有者管 | `PlayerAvatar.ServerSuck`、`CargoItem.ServerPullToward` |
| 地上的货物物理 | 主机（NetworkRigidbody） | `CargoItem` |
| 瞄准 | 拥有者算出准星对着哪件货或哪个人，把 ID 发给主机；主机只查距离和状态 | `PlayerAvatar.UpdateAim`、`InteractRpc`、`SetSwingingRpc` |
| 一人搬的货 | 主机定谁在搬。各电脑在本地摆放：自己搬的在手里（`FirstPersonRig`），别人搬的抱在胸前（`CharacterVisual.CarryPoint`） | `CargoItem.LateUpdate` |
| 两人合搬的大件 | 主机取两人输入的平均方向并移动大件，角色跟着抓取点走 | `CargoItem.MoveWithCarriers`、`PlayerAvatar.TickCoCarry` |
| 砸货耐久、倒计时、比分、称号 | 主机。耐久按锤子落下扣，每挥一下扣一次（`PlayerAvatar.ServerSwing`），总时间仍是 `CargoDefinition.smashSeconds` | `CargoItem`、`MatchDirector` |
| 直升机吊走货箱的结尾 | 主机只同步到达时间，各电脑自己播放动画 | `MatchDirector.HelicopterArrivesAt`、`HelicopterExtraction` |
| 角色动作 | 各电脑按同步下来的状态自己播放，不影响规则 | `CharacterVisual` |
| 第一人称的手、货物裂开和碎块 | 只在本地播放，不影响规则，也不走网络 | `FirstPersonRig`、`CargoItem`、`CargoPieces` |
| 河流关卡：水流推货、漂出场地算流失、木屋放木板、插板、木板到时冲走 | 主机。挡板每个槽插进去的时间是 `NetworkList`，各电脑按它显示木板新旧 | `RiverMatch`（挂在 MatchDirector 的网络物体上） |
| 机场关卡：铁门、仓库逐件出货、从二楼摔下 | 主机。门的状态、这半场仓库要出几件、出了几件是 `NetworkVariable`，各电脑按它转门、摆仓库里待发的货；传送带按比赛时钟各自转，带面推人由拥有者算、推散货由主机算；爬梯子和滑风管由拥有者沿路线自己走（主机先确认能走）；摔下楼由主机看脚落在哪里判定 | `AirportMatch`（挂在 MatchDirector 的网络物体上）、场景里的 `AirportFacility`、`PlayerAvatar.UseAirportRpc`、`ServerTrackAirportFall` |
| 玛雅遗迹：可破坏墙（吹倒、砸倒、吸回）、托举、掉坑回位 | 主机。墙、梯子这些机关的状态按位存在 `MatchDirector.RuinBits`，扔藤蔓留下的减速区在 `MatchDirector.RuinPatches`（`NetworkList`，现在场上没有藤蔓），各电脑按它们摆石块；掉到坑底以下由主机传回回位点，手里的货回到它的开局位置 | `RuinCourtyard`（场景里，`RuinCourtyard*.cs`）、`PlayerAvatar.UseRuinRpc`、`CargoItem.ServerResetFromRuinPit` |
| 高地：梯子、单向滑索、掉进山谷 | 爬梯子和滑索由拥有者沿路线自己走（主机先确认能走，滑索一次一个人），和机场的梯子共用一套（`ITraversalSite`）；掉到山谷里由主机判定：人淘汰、货算流失 | 场景里的 `HighlandFacility`、`PlayerAvatar.UseAirportRpc`、`ServerTrackHighlandFall` |

改联网逻辑时，先想清楚这段代码在哪台电脑上跑。写 `NetworkVariable` 和判定规则都只在主机上做。

**客户端的时钟比主机略快。** 客户端觉得自己已经站起来了，请求到主机时主机可能还认为它没起来，就会拒绝。所以按住不放这种持续的状态，不能只在变化时发一次：`UpdateSwing` 发现主机的状态和自己想要的不一样，就隔 0.2 秒再发。这类问题在主机上跑测试查不出来，要看客户端的 `-ccDriveInput`。

**客户端看到的别人是 0.2 到 0.3 秒之前的位置。** 主机判定客户端的攻击时（锤子、喷气、重锤），按双方的移动速度多放宽一些距离（`PlayerAvatar.LagAllowance`，`GameConfig.lagCompensationSeconds`），否则客户端打正在跑的人总是打不中。主机和机器人看到的就是真实位置，不放宽。新加会打到人的东西，也要走这里。主机拒绝的攻击会记 `MISS` 日志。

**系统的键盘配置一变（比如切换输入法），Input System 会重新绑定所有动作**，按着的键会被取消，要松开再按才有反应。按住才有效的动作（`Attack`、`Secondary`）要打开 `initialStateCheck`，这样重新绑定后会重新读按键。只看按下那一下的动作（`Interact`、`Ram`）不要开，否则会多触发一次。

**刚加入的客户端在 `OnNetworkSpawn` 里发的 RPC，比主机的 `OnClientConnectedCallback` 先到。** 这时主机还没把这个客户端加进 `SessionRoster.Entries`，按名单找人的 RPC 会落空。客户端一进来就发自己选的外形，`SetLookRpc` 把先到的存进 `earlyLooks`，`AddHuman` 再取出来。以后加别的“一进来就发”的东西，也要这样处理。

## 写代码的规则

- 角色不要直接读键盘，统一通过 `ICharacterInput`。这样机器人和自动测试才能用。人的 `Move` 是相对视线的，机器人的 `Move` 是世界方向（看 `LooksAround`）。
- 数值放 `GameConfig` 和 `CargoDefinition`，不要写死在代码里。玩家看到的文字放 `GameText`，同时在 `GameText.Chinese.cs` 里加上中文（见下面“设置页和语言”）。
- 特效和音效不能影响规则，它们只在收到状态变化或 RPC 后播放。
- 所有联网物体都是从预制体动态生成的，场景里不放 NetworkObject。新增的联网预制体要在 `RoomService.Awake` 里注册。
- 不要在 Finder 里移动 `Assets` 下的文件，要带上 `.meta` 或在 Unity 里移动。

## 生成脚本

`Tools > Cargo Clash > Build Game Content`（`Assets/Game/Editor/CargoClashBuilder.cs` 和 `CargoClashBuilder.Title.cs`）生成了初版的预制体、数据、教学关场景、开始场景和界面。**手工改过这些资源后再运行它，改动会被覆盖。** 改了资源之后，就直接在 Unity 里继续改，不要再运行它。

## 模型和动作

交通锥和场景是用脚本在 Blender 里做的，比用 Unity 的方块和球拼出来的好看。人物、锤子、收集器、货车、直升机和货物是组员 Astra 在 Blender 里做的，见下面的“人物”“货车和直升机”“货物”。脚本写出 `Assets/Game/Models` 里的 FBX，生成脚本再按材质名换成 `Assets/Game/Materials` 里的材质，对照表在 `CargoClashBuilder.ModelMaterials`。在仓库根目录运行：

```bash
/Applications/Blender.app/Contents/MacOS/Blender --background --factory-startup --python Tools/blender/make_scenery.py
```

其他模型把脚本换成 `make_crew.py`、`make_hands.py`、`make_cone.py`、`make_astra_cargo.py`，开始页面的 Logo、按钮、卡片图、比赛界面的图标和应用图标用 `make_ui.py`（`-- --only logo|icons|appicon|sprites|cards|menu|livery` 只做一组）。Logo 上的货物、PRACTICE 按钮的图标和应用图标用的是 `Assets/Game/Models` 里 Astra 的 FBX，颜色在脚本的 `CARGO_PALETTE`、`TOOL_PALETTE`，要和生成脚本里的材质一致。末尾加 `-- --sheet 文件夹` 可以同时渲染检查图。运行之后，还要运行上面的生成脚本才会进入游戏。

场景的每个模型是一个 FBX，`make_scenery.py` 加 `-- --only Rock_A,Barn` 只重做这几个。生成脚本把它们做成 `Assets/Game/Prefabs/Scenery` 里的预制体，再摆进关卡（`CargoClashBuilder` 的 `AddTrees` 到 `AddOutskirts`）。模型本身没有碰撞，挡人的是单独的 `Blocker` 子物体，所以换模型不影响玩法和寻路。放进可玩区域的新东西，要么加 `Blocker`，要么矮到走过去也不奇怪（比如草和花）。

地面是画出来的贴图：`make_ground.py` 用同样的方式运行，写到 `Assets/Game/Textures`（末尾加 `-- --title` 只画开始场景用的那几张）。刹车痕和货车周围翻开的土画在贴图上，货车挪了位置要改脚本开头的 `TRUCK` 和 `TRUCK_YAW` 再运行一次。

直升机结尾的镜头从地图东南边往西看。高的东西不要放进 `OutskirtsIsFree` 排除的区域，否则会挡住这个镜头，或者挡住地图南端。

**代码生成的网格，顶点格式要和导入的模型一样。** 打包时 Unity 会压缩导入模型的顶点（Player Settings 的 Vertex Compression）：位置单精度，法线、切线各 4 个半精度，UV 2 个半精度，每个顶点 32 字节。用 `Mesh.vertices` 这些写出来的网格全是单精度，没有切线时也是 32 字节，但排法不同。在 Metal 上用 SRP Batcher 时，这样两种网格挨着画，后一个会用前一个的顶点格式，读到的法线是零，光照算出 NaN，整片纯黑：地面就是这样变黑的，前面是 Astra 的货物或广告牌时就会出现（交接说明第 8 节第 15 条）。所以 `CargoClashBuilder.GroundQuad` 用 `SetVertexBufferParams` 按压缩后的格式直接写顶点。再用代码做网格就照它写。Unity 自带的方块和球（`CreatePrimitive`）是另一种格式，每个顶点 56 字节，别的网格没有用这个长度，没有问题。

**场景物件不要勾 Static（Batching Static）。** 静态合批会把网格合并成别的顶点格式，和上一条是同一个问题。

货物的碰撞盒由 `CargoClashBuilder.Cargo.cs` 量她的模型得出（包括两侧的把手），换了模型不用手改。`cargo_actions.SIZE` 是同样的尺寸，人怎么拿箱子按它算，她改了尺寸要跟着改。

### 货车和直升机

是 Astra 的 V07 车队，原件在仓库外的 `game design/独立建模/运输载具_v07/`（她的说明是 `打开说明_交接Opus.md`）。她按旧模型的接口导出了一套减面版，在她的 `交接/旧接口兼容/` 里：`Truck.fbx`（关卡里出事的那辆）、`TitleTruck.fbx`（开始画面，两个车轮样本放在原点）、`Helicopter.fbx`。**这三个文件原样复制进 `Assets/Game/Models`，不用脚本处理**，她更新了就再复制一次（保留 `.meta`），然后运行生成脚本。旧的 `make_truck.py`、`make_helicopter.py` 已经删了，别从历史里找回来运行，会把她的模型盖掉。

- 材质名是 `Fleet_*`，颜色、粗糙度和金属度照她的 `交接/palette.json` 写在 `CargoClashBuilder.ModelMaterials`（`FleetMat`）。她的坐标表写的是 `(x, z, -y)`，实际进 Unity 后 X 是反的（比如尾桨在 `x = -0.49`），量位置时要注意。
- 货车的 `CargoBed` 是单独的物体，直升机吊走的就是它。它的原点在车斗地板中心 `(0, 1.88, 1.66)`，地板面在 2.02 米，四个吊耳在车斗空间的 `(±1.82, 1.2, ±2.36)`（`HelicopterExtraction.bedClips`）。车斗里落货的范围是 `LevelLayout.bedHalfSize`，她的车斗内宽 3.16 米。
- 开始场景的 `TitleTruck` 由 `CargoClashBuilder.BuildTitleTruck` 组装，`Assets/CargoRover` 里的脚本带动它。轮子是单独的物体，轴距和轮距（轮心 `±2.36`、高 1.05，前中后轴 `-2.75`、`0.15`、`2.95`）要和那些脚本一致，她的车就是按这些做的。
- 吊运是她的方案（`脚本/motion_fleet.py`），在 `HelicopterExtraction` 里：每个姿势只由“到达后过了多少秒”算出来，不要加逐帧累积的模拟，否则各台电脑和各种帧率会不一样。车斗先保持事故倾角垂直离开车架，再调平，四根吊索挂上后长度不变。各段时长在 `GameConfig` 的 `helicopterLowerSeconds` 等四项，改了它们半场结尾的长度跟着变（`HelicopterWorkSeconds`）。

### 人物

人物、锤子和收集器的原件是 Astra 的 Blender 文件，在仓库外面的 `game design/独立建模/`，不进 Git。`make_crew.py` 从那里读（不在旁边就加 `-- --source 文件夹`），写出 `Crew_Short.fbx`、`Crew_Medium.fbx`、`Crew_Tall.fbx`。她的原件每人约 45 万个三角面，脚本去掉缝线和拉链齿，按颜色分开减面到每人约 2 万（帽子和眼镜另算，全部加起来约 2.7 万），把她的 35 种颜色并成游戏的二十来种（`COLOURS`），`ClothPrimary` 换成队伍颜色。

- **画出来的外观是另一套文件。** `Crew_Short.fbx` 这三个只管骨架、动作和挂点；游戏里看到的网格是 `Crew_*_Visual.fbx`，现在是 Astra 自己精修后给的（`独立建模/三体型人物精修_v23/FBX`，每人身体约 13–17 万个三角面，带布料的 UV）。她出了新版本：原样复制进 `Assets/Game/Models`，保留 `.meta`，再运行 `Tools > Cargo Clash > Apply Crew Appearance`（`CargoClashVisualRefinement.ApplyCrew`）。它先逐根骨骼核对绑定矩阵和捏脸形状键，对不上就停下；再把网格、骨骼列表和材质换到 `Avatar.prefab`、开始场景（CREW 页和主菜单车上的三个人）和每一关的第一人称检视手臂上（关卡场景列在 `CrewScenes`，新开一关要加进去）。不要运行 `refine_visuals.py -- --crew`，它会用她的旧原件把这些文件盖掉。
  - **布料：** 她的衣服用了帆布斜纹和棉针织两张法线贴图（`Assets/Game/Textures/Crew_*_Normal.png`，强度照她的节点）。只有身体有 UV，所以贴图只放在身体专用的材质上（`Crew_Fabric_Orange`/`Blue`、`Porter_Shirt_Fabric`、`Wrecker_Shirt_Fabric`、`Wrecker_Jacket_Fabric`）；帽子、收集器和第一人称的袖子没有 UV，还用原来的材质，放上法线贴图会整片偏色。蓝队换色时 `GameConfig.orangeFabric` 跟着换成 `blueFabric`。
  - **捏脸形状键：** 有了 UV，Unity 给每个形状键都重算切线，全身几乎每个顶点都存了一点切线差，形状键大了 20 倍，帧率掉了一半。`CrewBlendShapeCleanup`（导入后处理）把位移不到 0.01 毫米、法线几乎不变的顶点从形状键里去掉，真正会动的顶点原样保留，导入日志里有 `[Crew]` 的统计。
- **三种体型，两套衣服。** 同一身高的搬运工（v05，运输公司的人）和破坏者（v06，对手公司的人）骨架一样，所以每种体型一个文件、一套动作，里面有 `Porter` 和 `Wrecker` 两套衣服。正方穿搬运工的，反方穿破坏者的，中场换边时 `CharacterVisual` 换衣服。手套用 v06 的（她在 v06 改正了手的绑定方向），两套衣服共用。
- **玩家自己搭配。** 开局前在 CREW 页（`TitleFlow` 的 `Page.Crew`）选体型、帽子（6 顶或不戴）、眼镜（3 副或不戴），再拉她的 10 个捏脸滑块。主菜单和大厅各有一个 CREW 按钮，练习模式选完关卡也会先到这一页。选的结果是一个 `CrewLook`（每个滑块 6 位，十个挤在一个 `ulong` 里），存在本机（`GameSettings.Look`），加入房间时发给主机，开局时主机放进 `PlayerAvatar.LookVar`。机器人的体型按 `GameConfig.bodyOrder` 轮流（中、矮、高），帽子、眼镜和脸随机（`CrewLook.Random`）。
- **体型各有打法。** 矮胖的血厚、打得重、跑得慢，高瘦的跑得快、血少、打得轻，中等的都在中间。数值在 `GameConfig` 的 `shortBody`、`mediumBody`、`tallBody`（`BodyStats`：血量、速度倍数、伤害倍数）。伤害倍数乘在锤子、喷气、重锤和冲撞上，速度倍数乘在 `runSpeed` 上。碰撞和视线高度三种一样。
- **帽子、眼镜和脸。** 每个 FBX 里两套衣服各带全部帽子和眼镜，`CrewModel.Dress` 只显示选中的那个。捏脸是她做的形状键：导出时不能应用修改器（`use_mesh_modifiers=False`），否则形状键会丢；Unity 导入要开 `importBlendShapes`。滑块从 -1 到 1，负的权重也照样生效。眼镜也有 `EyeSpacing`、`EyeSize` 两个形状键，跟着眼睛一起变，才不会离开眼睛。比赛里的人（`CharacterVisual`）和 CREW 页的预览（`CrewPreview`）都由 `CrewModel` 来穿，所以两边一样。
- **预览。** CREW 页的人站在开始场景远处 (0, 300, 0) 的转台上，一台单独的相机只画 `Preview` 层（第 14 层），画进 `Assets/Game/UI/CrewPreview.renderTexture`，页面用 RawImage 显示。主相机不画这一层，描边功能要包含它。
- **大小。** Unity 按 `CargoClashBuilder.CrewScale`（0.84）导入，中等身材和以前的工人差不多高。这个数要和 `make_crew.py` 的 `GAME_SCALE` 一样，脚本按它算抱货时两手隔多远。
- **工具。** `Hammer`、`Vacuum` 挂在 `RightHand` 骨骼上，握的位置和她的握持姿势一致，左手由动作放到另一个握点上。手里有工具时上半身层播 `ReadyHammer` 或 `ReadyVacuum`。
- **手指。** 52 根骨骼里有 30 根指骨。每个动作给两只手各指定她的一种手型（`Relaxed`、`Grip`、`Fist`、`Carry`、`Open`），键在动作里。

每个动作是 `make_crew.py` 里的一个函数，只写手脚放在哪里（工具动作写工具放在哪里，两只手跟着握点走），手肘和膝盖由脚本算出来。位置用骨架量出来的尺寸写（`Body`：肩膀、臂长、腿长、肚子往前多少），三种体型共用同一套函数。烘焙时够不着的手会打出 `a hand falls short` 的提示。

脚本会自己避免穿模和折腕，写动作时不用操心，但要知道它会改你的姿势：

- **躯干轮廓。** `Body.measure_torso` 从衣服量出躯干每 3 厘米一层、36 个方向的轮廓。矮胖的肚子比肩膀宽，手臂要绕着走。
- **手肘绕开身体。** 每一帧算完手臂后，手肘可以绕“肩—腕”连线转，先转到手臂整个在躯干外面（`place_elbow`），空手的手再往外张开（`clear_hand`）。
- **肩膀凹陷：锁骨跟着上臂（只有高个子），抱箱子的手肘放低。** Astra v19 以后的模型把肩膀顶部的一部分权重给了 `Shoulder`（锁骨）骨骼，还有一大块给了胸。上臂抬得高、锁骨不动时，肩膀和手臂交界处会凹进去一块。`make_crew.py` 先从不动的肩膀把手臂摆一次，看上臂抬多高，再让锁骨跟着转一部分（`CLAVICLE_SHARE`、`CLAVICLE_FROM`、`CLAVICLE_MAX`）；跑步（`STILL_COLLARBONES`）和检视货物不跟。单靠它压不掉胸的那份权重，所以高个子和中等身材抱钱箱、金条时手肘改成向外向下（`cargo_actions.HUG_ELBOW_BY_BODY`），上臂分别从 74°、65° 降到约 50°、43°；矮个子抱箱子时手臂几乎伸直，手肘方向不起作用。这种凹陷 `check_crew.py`、`check_cargo.py` 查不出来，要渲染肩膀特写看（交接说明第 3 节第 24 步）。
- **放松的手臂（`Pose.relaxed`）。** 轮廓比她的衣服圆，矮胖的连她自己建模时的站姿（骨架的静止姿势）都算插进轮廓 14 厘米，空手就被推到和肩膀一样平。设了 `relaxed=1` 的姿势，空手可以和她的站姿一样贴着身体，不能更深（`CrewRig.rest_overlap`，烘焙日志里有这个数）。现在只有待机设了它；拿工具和货的手不受影响。
- **检查看的是游戏里的样子。** 动作仍按 v05/v06 的衣服量和导出，但 `--check` 存的 .blend 和 `--sheet` 的图里，身体、手套、帽子和眼镜换成了她最新的外观（`LOOK_FILE`，现在是 `三体型人物精修_v23`），`check_crew.py`、`check_cargo.py` 查的就是游戏里看到的网格。她出新版本就改这个路径。
- **工具挪出身体。** 工具或握着它的手在身体里时，把工具整体往前或往上挪，前提是两只手还够得着（`clear_tool`）。挥锤这种快动作用 `clear=0.1` 限制挪动，不然会挪得很怪。
- **手在把手上转。** 锤柄和收集器的竖把手是圆的，手会绕它转到顺着前臂的方向，手肘也转到让手腕弯得最少的位置（`EASY_WRIST`）。锤子跟着右手转，锤面始终在前臂和锤柄的平面里；收集器不能跟着转（会改变朝向），所以只有左手转。
- 砸下那一帧的手的位置是按体型试出来的（`STRIKE`），矮胖的收集器端法也是（`READY_VACUUM`）。改了体型或这些动作，用 `-- --only Short --no-export --check 文件夹 --clips Smash,Slam` 只烘焙这几个动作存成 .blend，再检查穿模和手腕（交接说明第 3 节第 13 步）。

新增一个动作要改三处：

1. `make_crew.py`：写动作函数，加进 `CLIPS`。
2. `Assets/Game/Editor/CargoClashCharacterAnimator.cs`：加状态和过渡。循环的动作还要加进 `LoopingClips`。
3. `Assets/Game/Scripts/Player/CharacterVisual.cs`：从联网状态决定什么时候播。

Animator 有两层：`Base` 管全身，`UpperBody` 只管上半身，这样搬货和砸货时腿还能继续跑。

描边是 URP 渲染器上的 `ModelOutline` 功能，会描 Player、Cargo、Outlined、ViewModel 和 Debris 这些层上的模型。线条的屏幕宽度不变，太远的东西会变成一团黑线，所以 `Outline.shader` 让它随距离淡出（`_FadeStart`、`_FadeEnd`）。要描别的东西，把它放到 Outlined 层。方块这类有硬边的模型描出来会断开，要先换成圆角模型。场景模型里名字以 `Plain` 开头的部分（电线、广告牌文字）不描边，草、花和云也不描。

### 货物

Astra 的四种货物（`独立建模/互动货物_v08`）：烟盒、现金箱、金条箱、装着鹅的木箱，对应 `CargoKind` 的 `Tobacco`、`Cash`、`Gold`、`Art`。`make_astra_cargo.py` 原样分组导出她的模型：每种一个 `Cargo_<Kind>.fbx`（三个阶段，每个阶段分 `Body`、带合页的 `Lid_Pivot`、检视时拿出来的那一件 `Slot`）和一个 `Cargo_<Kind>_Pieces.fbx`。她的模型换了，就重跑它和生成脚本。

搬货和检视的动作在 `cargo_actions.py`，`make_crew.py` 烘焙人物时调用它，所以三种体型都有。她的四段动作（抽烟、撒钱、看金条、看鹅）和她的开盖是从她的脚本搬过来的，用的是同一套求解器。游戏加的部分：箱子从手里放到地上、开盖、东西跳到手里，播完再反过来。

- 人物骨架上多了四根道具骨骼（`Prop_Case`、`Prop_Lid`、`Prop_Item`、`Prop_Notes`）和两个标记点（`Marker_Case`、`Marker_Lid`）。游戏里真的货物跟着标记点走（`CargoItem.PoseOnMarker`），所以箱子和手对得上。道具骨骼缩到 0.001 就是藏起来。
- 每段动作里什么时候落地、开盖、撒钞票、冒烟，`make_crew.py` 写进 `Assets/Game/Models/CargoInspect.json`，生成脚本放进 `CargoDefinition.inspect`，特效和声音按这个时间播（`CharacterVisual.PlayInspectMoments`）。改了动作的时长或节奏，要重跑生成脚本。
- **空着的手要给朝向。** 姿势里不给 `palm`，手就跟着前臂转，常常掌心朝前或朝上，看起来是反的（用户指出过开鹅箱时的手）。没事做的手用 `hanging()`：垂在大腿旁、掌心朝腿，手指顺着手臂。
- **混合出来的姿势是新的 `Pose`，带不过去 `lock_contacts`、`contact_sides`、`optimize_wrists` 这些标记。** 用 `placed()`（手正在箱子上或去箱子上，不许挪）、`free()`（空手，和她的动作一样推到身体外面）、`her_elbows()`（手肘按她的办法放，手腕最直）重新标上，否则过渡的第一帧和最后一帧会跳，手肘会翻起来。
- 手要从低处去高处拿东西时，先抬到身前再伸过去（`CrateClip.lifted`），直着插过去会穿过箱子的边。

改了动作就检查。先只烘焙这几段，存成 .blend：

```bash
/Applications/Blender.app/Contents/MacOS/Blender --background --factory-startup --python Tools/blender/make_crew.py -- --only Medium --no-export --check /tmp/crew --clips InspectArt,InspectCash
```

```bash
/Applications/Blender.app/Contents/MacOS/Blender --background /tmp/crew/crew_Medium.blend --python Tools/blender/check_cargo.py -- --step 1 --where
```

每段动作每一帧都查：手里的东西、钞票、箱子有没有碰到人、帽子、眼镜（要是 `touching: none`），手套插进箱子多深（抓把手那一两帧碰到 6–8 毫米是正常的），手腕弯多少度（过了 60° 左右就像断了）。三种体型都要查。**这个检查看不出手是反的**，也看不出手肘像翅膀一样张开：要渲染出来看（`--out 文件夹`），再用 `-ccInspectShots` 在游戏里拍。

## 第一人称

默认是第一人称，按 V 切到肩后第三人称（`FollowCamera`，选择存在 `GameSettings`）。比赛时鼠标被锁住，打开暂停菜单或结算才放开（`MatchHud.UpdateCursor`）。自动测试不锁鼠标，也不保存设置。

**两台相机。** 主相机不画 `ViewModel` 层。它上面叠了一台 Overlay 相机，只画 `ViewModel` 层：手、锤子和自己手里的货。这台相机会先清深度，所以手和货不会插进墙里。自己手里的货由 `CargoItem.SetOnViewLayer` 换层。两台相机的视野一样，货从地上进到手里时才不会跳。

**手是代码摆的，不是 Animator。** `make_hands.py` 输出 `FirstPersonHands.fbx`，上臂、前臂、四种手型（放松、张开、握拳、握把手）、锤子和收集器都是不变形的物体，长度要和 `FirstPersonRig` 开头的常量一致。现在用的是 Astra 重新贴合过手腕和袖口的版本（`独立建模/三体型人物精修_v18/直接替换/FirstPersonHands.fbx`，原样复制），物体名字、轴心和长度和脚本写的一样；所以 `make_hands.py` 默认只写一份临时副本，加 `-- --overwrite` 才会覆盖她的。手套、锤子和收集器是 Astra 的：她的第一人称手套有指骨，每种手型是摆好她的一种手势后定住的网格。握把手的手里，把手在手腕前 0.13 米、往掌心偏 0.061 米（`GripToHandle`）。袖子是 `FP_Sleeve`，`FirstPersonRig` 按自己穿的衣服换成搬运工的衬衫或破坏者的外套（`CharacterVisual.SleeveMaterial`）。`FirstPersonRig` 每帧算它们的位置，因为手要跟着货物的大小走。要让动作看着协调，守住这几条：

- 手臂是两段的 IK（`PlaceArm`、`FindElbow`）：动作只说手腕放哪里，手肘和手的朝向是算出来的。
- 根节点是上半身，绕胸口转（`torso` 弹簧）。一个动作要带上身体，不要只动手。
- 跑步摆臂用 `FollowCamera.Stride`，它和落脚同步。想和步子合拍就用它，不要自己算相位。
- 工具是双手握的刚体：动的是工具（`HammerKeys`、`BlastKeys`、`SlamKeys`），两只手锁在把手上。挥锤和喷气跟着角色动画的进度（`CharacterVisual.SwingCycle`），所以手、声音和特效是同一时刻。改 `Smash` 的长度要同时改 `GameConfig.smashSwingSeconds` 和 `smashFirstHitSeconds`，`Blast` 对应 `blastCycleSeconds` 和 `blastFirstSeconds`，`Slam` 对应 `slamSeconds` 和 `slamLandSeconds`。
- 手里的货：手掌贴在两侧、手指朝前、拇指朝上（`HoldPoses`）。手的朝向不要跟着前臂，前臂从下面上来，手指会竖起来。拿货时手从下面迎上去，不要伸到地上，否则一条手臂会横穿画面。
- 收集器做大了会挡视线。Astra 按挡不挡视线定好了大小，`FirstPersonRig` 里的 `VacuumForeGrip`、`VacuumMouth` 是她的握点和吸口。
- 检视（F）只在本地播放，关键帧在 `BuildHammerInspect`、`BuildVacuumInspect`。**它和挥锤相反：关键帧写的是右臂的关节，工具跟着手走。** 每个键给出手腕位置和三个角度（`Joints`）：前臂转了多少（`Twist`，拇指朝肩膀那一侧为 0，正数是手心朝下）、手往小指那边弯多少（`Ulnar`）、往手心那边弯多少（`Flex`）。`JointHand` 由它们算出手的朝向，工具挂在手上，`Spin` 是工具在手指里绕把手转，`Slide` 是在松开的拳头里往上滑，`Toss`、`Roll` 是抛起来和在空中绕自身转。这样手腕不会弯到人做不到的角度。以前的写法是先摆工具再把手贴上去，锤柄几乎顺着前臂时手腕要弯 60–70°，就是“手腕歪了”。
  - 自然的范围（度）：`Twist` 约 -50 到 +60，`Ulnar` 约 -8 到 +25，`Flex` 约 ±30。手肘抬高时拇指自然朝下，所以举着锤子看要手肘朝下、手放低在胸前，锤子才立得起来。
  - 第一个和最后一个键是平时的拿法（`ReadyJoints` 从 `HammerReady*`、`VacuumReady*` 算出来），所以开始和结束都接得上。左手开头顺着把手滑下去离开，结尾从下面滑回来握住（`LeftOffHandle`），都在画面下边缘外面。左手在手柄上和离开之间用 `LeftHand.Hold` 过渡。
  - 手不能贴在锤面上：袖口很粗，手掌平贴时袖口会插进锤头，除非手腕往后弯 60° 左右。所以两种检视都是单手的。收集器抛起时，拳头先不张开，让握把顺着自己的方向从拳头里滑出去，滑出来才张手，落回来也一样。
  - 这些姿势是在 Blender 里用同样的算法逐帧检查过的（手腕角度、工具插进手或手臂、两手相碰、离眼睛多近）。那套工具在仓库外的 `game design/过程文件/工具/检视预览/`，只在用户的 Mac 上，里面的关键帧是 C# 的一份副本，改了 C# 要跟着改。没有它也可以：改完用连拍（`-ccSwingBurst`）看每一张，有的问题只出现一帧。
  - 一按左键或右键检视就停，看的是本机的 `PlayerAvatar.WantsToUseTool`，不等主机确认，否则客户端要晚一个来回才停。停下后停在被打断的那一刻淡出，不要跳到最后一个键。
- 合搬时人站在箱子一端，走路时箱子总在身侧。看得到把手时手搭在上面，看不到时两只手朝箱子的方向伸，箱子在身后时手放到视野外（`CoCarryPoses`）。

看手的动作要用连拍（`-ccSwingBurst`），单张截图看不出协不协调。自己的身体只投影子（`ShadowsOnly`），别人看到的还是 Animator 动作。

**货物的损坏。** 每种货的 FBX 里有三个阶段 `Stage0`、`Stage1`、`Stage2`（完整、凹陷、砸烂，按 `GameConfig.damagedBelow` 和 `wreckedBelow` 切换），`_Pieces` 里是碎掉之后的各个碎块，每块是一个物体，起始位置就在完整模型的对应位置。生成脚本给碎块加碰撞和刚体，放在 `Debris` 层，只和 `Level` 层碰撞（`GameBoot`）。

**检视货物时的第一人称。** 不用代码摆的手，换成人物模型里的 `FP_Arms`（中等体型真正的手臂，播和身体同一个检视动作，带着手指和手里的东西），挂在镜头下面、往上翘 `inspectPitch` 度，手才在视野里。在地上的鹅箱前检视时，它留在身体的位置，手才碰得到盖子（`FirstPersonRig.UpdateCargoInspect`）。

**界面。** 比赛界面在 `BuildHud`，用的是开始页面那套“车身涂装”控件（`HudPlate`、`HudKeyCap`），改了它运行 `Apply Menu Pages`。设置页打开时，`MatchHud` 把比分栏（`scoreboard`）、横幅、`playHud`、标记（`overlayRoot`）和开场卡片藏起来，不然它们会从压暗的背后透出来；新加到比赛界面上的东西，要放进其中一个，或者也在那里藏起来。小地图是 `MiniMap`，地图范围和底图在 `LevelLayout.mapArea`、`mapPicture`，做新关卡要填这两个。`MatchHud` 里的距离和大小都是屏幕上的固定值，改的时候在 1600×900 和别的窗口比例下都看一看。

**别把 SSAO 加回渲染器。** 它在手部相机上会变成一片噪点，而且慢。也不能只把它停用：停用后打包时它的资源会被剔除，游戏每帧报错并且什么都画不出来，这时 `-ccUncapped` 测出来的帧率还特别高，看起来像变快了。要用就先解决手部相机的问题。

## 开始页面和关卡列表

开始场景是 `Assets/CargoRover/Scenes/CargoRover.unity`，由 `CargoClashBuilder.BuildTitleScene` 生成，再由 `Tools > Cargo Clash > Apply Menu Presentation`（`CargoClashMenuPresentation`）加上主菜单后面的循环：能看见车内的货车（`make_menu_truck.py`）、三个人的动作（`make_menu_animation.py` 写的 `Menu_*.fbx`）和 `MenuLoop.json`（方向盘、车的晃动、表情、镜头），由 `MenuDeliveryLoop` 播放。改这段看交接说明第 21 步，不打包看效果用 `MenuLoopPreview`。页面的跳转在 `TitleFlow`：打开就是主菜单 → 选关 → 练习或大厅。加入别人的房间不选关，由主机决定。

**关卡列表**在 `GameConfig.levels`，由 `CargoClashBuilder.BuildLevelList` 写入，一共 5 张卡片：教学关（`Level01`）、河流关卡（`LevelRiver`）、机场（`LevelAirport`），玛雅遗迹（`LevelRuinCourtyard`，见下面“玛雅遗迹”）、高地（`LevelHighland`，见下面“高地”）。`scene` 为空的关卡，卡片是锁着的。选关页每行 3 张，没排满的一行居中。一关可以有自己的半场时长（`LevelLayout.halfSeconds`）、按种类摆的货物点（`LevelLayout.kindSpots`）和自己的比赛音乐（`LevelLayout.matchMusic`）。开放一关要做三件事：

1. 在 `Assets/Game/Scenes` 做好场景（照 `CargoClashBuilder.River.cs` 或 `.Airport.cs` 写一个生成脚本，`LevelLayout` 和 `MatchHud` 都要有）。
2. 在 `BuildLevelList` 填上它的 `scene`，再写进 `GameConfig` 和 Build Settings：机场的生成命令就是这样做的（`BuildAirportLevel` 末尾）。**不要为此运行 `Build Game Content`**，它会盖掉第 18 步以后的人物、菜单和界面。
3. 卡片图是 `Assets/Game/UI/Card_*.png`，928×500：河流、机场的由生成脚本从场景渲染，教学关那张是实机截图（窗口运行时加 `-ccHideUi -ccShotDir 目录` 拍下来，再裁成这个比例），玛雅遗迹那张 `Card_Ruins.png` 是从它分支里的 `Resources/RuinCourtyard/RuinCard.png` 拷过来的，高地的由它的生成脚本从场景渲染。

列表顺序改了以后，`-ccLevel` 的编号跟着变（现在 1 是河流，2 是机场，3 是玛雅遗迹，4 是高地），测试命令和文档要一起改。

开局时主机把选的关卡放进 `SessionRoster.Level`，加载场景都从这里取，不要再写死场景名。

界面的颜色和做法集中在 `CargoClashBuilder.Title.cs`：基础的 `UiText`、`UiImage`、`PopSlot`，和下面说的 `Livery*` 那一组。所有界面（第 25–30 步：主菜单、选关页、角色页、大厅、设置页、比赛界面、暂停和结算）都是“车身涂装”风格：配色和镶边取自背景里的货车，代码是 `LiveryPlate` 那一组函数，颜色在 `Livery*`，贴图用 `make_ui.py -- --only livery` 画。能点的是深蓝或橙色牌子（`LiveryTextButton`、`LiveryArrowButton`、`LiveryBackButton`，有图的 `LiveryButton`），只展示信息的是米色板子（`LiveryCard`），图片用米色镶边框起来（`LiveryFrame`、`LiveryLevelCard`），页面标题 `LiveryHeading`，滑块 `LiverySlider`。比赛界面上只展示信息的东西用不能点的牌子（`HudPlate`），按键是 `HudKeyCap`，牌子上的字用 `PlateWords`，画在游戏画面上的字用 `HudWords`（描边加硬阴影）。旧的 `UiButton`、`UiPanel` 已经删了。改了这几页的样子，运行 `Tools > Cargo Clash > Apply Menu Pages`，它只重建已经换了风格的页面，不用重跑 Apply Menu Presentation：开始场景里的五页，再打开 `GameConfig` 里每个做好的关卡场景，把整个比赛界面删掉、用 `BuildHud` 重新生成（`RebuildMatchHud`，小地图保留每关的大小）。所以比赛界面不要在场景里手改，改 `BuildHud` 那一组函数再运行这个命令。一个控件放在 `PopSlot` 里，弹入的动画缩放外层，鼠标悬停的动画缩放里层，这两个不能放在同一个物体上。图片要先在 `UiSprite` 里设好导入方式。英文用 `Assets/Game/UI` 里的 Lilita One，它只有拉丁字母，中文用电脑自带的字体（见下面“设置页和语言”）。

开始画面货车上的货是 Astra 的四种（`AddTitleLoad`），放大了 1.3 倍并堆高，因为她的货按人的尺寸做，在车斗里会被 1 米高的侧板挡住。只是摆设，没有网络和规则。

背景的公路、田地、树是一条无限循环的带子：`TitleScenery` 把落到车后面的东西挪到前面。一组东西的循环长度要比镜头能看到的范围长，否则会当着玩家的面跳过去；越远的一组看到的范围越宽，所以循环越长。电线杆都一样高，并埋进地里一点，否则电线接不上。

## 设置页和语言

**设置页**是 `SettingsPanel`，由 `CargoClashBuilder.Settings.cs` 的 `BuildSettingsPanel` 生成，开始场景（主菜单的 SETTINGS）和每一关的比赛界面（暂停菜单的 SETTINGS）各一份，一模一样，只有背后压暗的程度不同（`MenuSettingsDim`、`MatchSettingsDim`；工程是线性色彩空间，压暗看起来比不透明度浅）。比赛里那份打开时，比赛界面会藏起来。值都在 `GameSettings`，存在 PlayerPrefs：

- 一改就生效：语言、视角（和 V 键同一个 `FirstPerson`）、灵敏度、鼠标上下反转（`HumanInput` 里翻转）、垂直同步、帧率上限（关了垂直同步才用）、画质、三个音量（总音量是 `AudioListener.volume`，音乐和音效在 `GameAudio` 里乘）。开局时 `GameBoot` 调 `GameSettings.ApplyAtStart` 把存下的值用上。
- 窗口模式和分辨率要按 APPLY（`Screen.SetResolution`），它们由 Unity 自己存（PlayerPrefs 里的 `Screenmanager` 那几项），`GameSettings` 不存。窗口从外面变了，页面会重新读。
- 画质改的是当前 URP 资源的渲染比例、阴影距离和级数，**只在打包的游戏里改**：在编辑器里会改到工程里的 `PC_RPAsset`。
- 自动测试（有 `-ccMode`）从默认值开始，什么都不存。只有体型外形、灵敏度和视角照样读存下的值（以前就是这样）。

**语言：** 英文和简体中文。

- `GameText` 的每一句是一个属性，用 `T("英文")` 按玩家的语言给出；中文在 `GameText.Chinese.cs`，键就是那句英文，一个字都不能差。同一句英文要有两种中文时，用 `T("英文", "用途")`，表里写 `"英文|用途"`。带数字的用格式串 `F("{0} SECONDS LEFT!", n)`，中文自己决定数字放哪。新加文字时两边都要加，表里没有的会显示英文。
- 生成脚本里 `UiText` 做的每个文字都带 `LocalizedText`，记着生成时的英文（生成脚本在编辑器里跑，`T` 在编辑器里总是给英文），换语言时自己换；只要代码改写过它，它就不再管内容。代码在运行时新建的文字（比如 `MatchHud.NewLabel`）也要加 `LocalizedText`，它还负责换字体。
- 中文用电脑自带的字体（`UiFonts`：Mac 上找到 Hiragino Sans GB，Windows 上是 Microsoft YaHei），加粗，包里不带字体。带中文的文字才换字体，数字和英文还是 Lilita One。电脑上没有中文字体时，语言那一行变灰。
- 没选过语言时跟系统语言走。测试默认英文，加 `-ccLanguage zh` 用中文跑一局。
- **通过网络发的文字要发英文**，由各电脑按自己的语言显示：结算的称号（`ResultLine.Title`，`GameText.TitleMover` 这几个还是英文常量）、主机起的名字 “Player 2”“Bot 3”（显示时过一遍 `GameText.Name`）。这样主机和客户端可以用不同语言。

**应用图标：** `make_ui.py -- --only appicon` 画出 `Assets/Game/UI/AppIcon.png`（几乎占满方形，生成脚本把它设成 Unity 的默认图标，Windows 用）和 `AppIcon_Mac.png`（苹果的图标网格：1024 里 824 的圆角方块带阴影）。Mac 包打完，`CargoClashPlayerBuild.Mac` 把后者做成 icns 换进 app，再用 `codesign --force --deep --sign -` 重新签名，因为改了 app 里的文件。

## 河流关卡（RIVER FLATS）

Astra 的雨天河流关卡（`game design/独立建模/雨天河流关卡_v16_地表与岸线精修`），玩法是用户和她定的：河水从西（+X）往东流，掉进河的货顺流漂，漂出场地算流失、谁都不得分；深水过不去，只能走两个渡口；木屋里拿木板插到下游的拦截挡板上，挡住漂下来的货，每块板一段时间后被冲走；每半场 3 分钟。

- **她的文件**原样拷在 `Assets/CargoClash_RiverV16`、`_RiverV10`、`_ImpactedBedV12`、`_RainCrashV11`，保留她的 GUID。她出了新版本，就把她的 Unity 包里同样的东西拷过来覆盖（带 `.meta`），再运行生成脚本。**不要拷她的 `Meshes/`**（几百 MB 的文本网格，场景不用它），不要拷她的预览场景、预览渲染设置和 `Editor/` 里的预览生成脚本，也不要运行它。她的运行脚本在 `CargoClash.RiverArt` 这个 asmdef 里，游戏代码引用它。
- **场景** `Assets/Game/Scenes/LevelRiver.unity` 由 `CargoClashBuilder.River.cs` 生成，和教学关一样不要手改。她的模型不改：材质在导入设置里按名字对到她的材质（`PrepareRiverModel`），碰撞是另外摆的物体（`AddRiverColliders`）。场景里的 `RiverLevel` 记着水流采样、渡口、挡板和木板的位置。
- **层：** `PlayerBlock`（15）只挡人，用来挡深水和场地边缘；`RainOnly`（16）谁都不碰，只给雨落在木屋屋顶上（`GameBoot` 设的碰撞）。
- **导航：** `NavMeshModifierVolume` 所在物体的层必须在 NavMeshSurface 的 layerMask 里，否则被忽略。深水的“不可走”体积因此挂在 Level 层的子物体上。生成脚本会检查每个出生点和货物点都走得到货车、深水里没有导航网格，看日志里的 `[Builder] River`。
- **她的车斗**还是 Blender 的轴向（Unity 里转了 -90°），直升机吊的是外面套的 `BedPivot`，吊点从她的 `LiftAnchor_*` 读。
- **不要开雾：** 她的着色器在像素阶段拿深度缓冲的值算雾（`RiverWeatherCommon.hlsl`），一开雾她的东西全变成雾的颜色。
- **木板**是 `CargoKind.Plank` 的货物（`Cargo_Plank`），拿、放、漂和联网都走货物那一套，但不计分、不能砸、送到货车不算（`CargoItem.IsPlank`）。第一人称横在身前托着（`FirstPersonRig.PlankPoses`），别人看到的是托在两个手掌上（`CharacterVisual` 用托烟盒的动作）。
- **两人合搬**的箱子和人跟着地面高度走（`CargoItem.MoveWithCarriers`、`PlayerAvatar.TickCoCarry`），过不去的深水也挡住。教学关是平地，以前看不出来。
- 测试：`-ccLevel 1` 选这一关，`-ccRiverTest` 跑河流专项（主机上真的拿木板去插、看货被挡住、等木板冲走、货流失不计分、渡口和深水、机器人过河的路线、两人合搬过坡；客户端上检查看到的木板和挡板对不对）。

## 机场关卡（AIRPORT）

组员做的 Map3 de_airport（仓库外 `game design/独立建模/Map3 de_airport/`，玩法见里面的 `玩法与设计说明.md`），Astra 又精修了四轮（同一文件夹的 `模型精修01`–`04`）。货车在二楼停机坪 H01 故障，送货方从一楼 B03 出货口接货，搬上二楼送进 H01；每半场 60 秒，比赛音乐也是 60 秒。

- **文件。** `Assets/Game/Models/Airport/`：Astra 精修04 的 `AirportEnvironment.fbx`、`AirportPalette.json`、`AirportDistrictHorizon.png`、`AirportCargoLayout.json`，组员的背景着色器、两首音乐和材质（保留他的 `.meta`）。她出了新版本，就把这几个文件拷过来覆盖（带 `.meta`），再运行下面的生成命令。组员交付里的场景、导航网格和 `Airport-Gameplay.patch` 是按旧的 `main` 做的，没有用：规则已经手工移植进这里的代码。
- **场景** `Assets/Game/Scenes/LevelAirport.unity` 由 `CargoClashBuilder.Airport.cs` 生成，不要手改：`Tools > Cargo Clash > Build Airport Level`（`-executeMethod CargoClashBuilder.BuildAirportLevel`），它只动机场、MatchDirector 预制体上的 `AirportMatch`、关卡列表和 Build Settings，然后再运行 `Apply Crew Appearance` 和 `Apply Menu Pages`。模型里的 `CC_AirportAnchor_*` 是组员留的定位点（出生点、门、梯子、风管、传送带两端、H01、小地图范围），碰撞按组员列的名字前缀加（`AirportSolidPrefixes`），Astra 精修04 新加的、站在场地里的设备另外加了碰撞盒（`AirportPropBoxes`）。生成时会检查 H01 只在二楼算、传送带和风管、每个出生点和开局货物都走得到 H01，日志里看 `[Builder] Airport`。
- **货物。** 用游戏的四种货：开局每种一件，按 Astra 的布局放（`AirportCargoLayout.json` 的 `opening`，烟盒在传送带尽头、现金在西边梯子旁、金条在东边、鹅箱在坡前），其余 12 件按她的顺序（`dispatch`）从仓库逐件送上 B03，前三分之二个半场里送完；出口两条道都被占着就等。人少时只送队列的前一部分。一个半场共 16 件、420 分，和组员的设计（小件 10 件 10 分、中件 4 件 30 分、大件 2 件 100 分）总分一样。仓库里的长凳上摆着还没送出的货，送一件少一件（`AirportFacility.queueDisplays`）。
- **铁门**在梯子间和二楼之间，两队都能按 E，门往离按的人远的那边开，开着时两边都能关，锤子砸不坏，每半场开始关上。
- **梯子和风管**走进去就自动开始，不用按键（`AirportFacility.FindTraversal`），爬梯子可以抱着一人搬的货，两人合搬的大件不行。风管只能从二楼往下滑，一次一个人。爬和滑的时候打不到人，也不会被打。
- **传送带**比赛进行时把站在上面的人和地上的散货往外送。从二楼直接掉下来，落在带上没事，落在别的地面算摔倒淘汰（`Weapon.Fall`，没有人得击倒分，战报写“摔下楼了”），等重生。
- **H01 交货区**有高度限制（`LevelLayout.truckZoneHalfHeight`），站在它正下方的一楼不算。机器人判断到达时也看高度（`BotBrain.Steer`）。
- **机器人。** 梯子（双向）和风管（只往下）是机器人地图上的连接（`NavMeshLink`，区域 `AirportFacility.TraversalArea`，合搬时不走），烘焙时铁门当开着，机器人走到门前门关着就按 E（`BotBrain.OpenDoorIfShut`）。机场的地形偏向破坏方（出生点在梯子间，挨着仓库出货口），所以机器人另有几项只在机场用的数值：`GameConfig` 的 `airportInterrupterAggression`、`airportInterrupterSmashShare`、`airportLargeCargoInterest`，楼上楼下按绕路算远近（`BotBrain.Apart`）。调平衡改这几项就行，测的时候看 `DESTROYED`、`PICKUP`、`RESCUED` 日志。
- **两人合搬**在机场换成 `CargoItem.MoveOnDecks`：箱子中间和两个人脚下都要有地面才能走，所以不会被抬出二楼边缘或竖井口，过坡时跟着最高的地面走。
- **音乐。** `LevelLayout.matchMusic`（60 秒，45 秒起是加速段）按半场的时间播，半场短于 60 秒时最后 15 秒会跳到加速段；进场、半场之间、直升机和结算播 `matchInterlude`（`MatchHud.UpdateMusic`、`GameAudio.SetTimedMusic`）。
- 测试：`-ccLevel 2` 选这一关，`-ccAirportTest` 跑机场专项（主机上用真实按键：两边开关门、传送带送货送人、抱着金条上下梯子、滑风管、风管出口不能往上爬、从二楼掉到传送带没事、掉到地面被淘汰、下半场门重新关上、锤子砸不坏门）。`-ccForceCoCarry` 在机场上半场把鹅箱放到坡道上，看两人合搬能上坡。

## 玛雅遗迹（MAYA RUINS）

组员 ChenHaoyu311 做的关卡，在 `codex/ruin-v10-layout` 分支上开发，第 32 步（2026-11-28）合并进来。玩法、场地坐标、货物和数值见 `Docs/玛雅遗迹_机制说明.md`：中间一道城墙，三道门和两座货仓的侧墙可以破坏（破坏方锤一下就倒，收集方吹 3 下才倒，按住右键吸 2 秒能修回去），两个深坑，金字塔和神殿顶上有货，每半场 120 秒。

- **场景** `Assets/Game/Scenes/LevelRuinCourtyard.unity` 里只有摄像机、界面、`LevelLayout` 这些；场地大多是 `RuinCourtyard` 在运行时搭的（`Assets/Game/Scripts/World/RuinCourtyard*.cs`：碰撞、清理地上的碎石和草团、城墙和石块、坑的台阶、边界、公路）。布局（出生点、货点、坑、墙、可活动范围）在 `Assets/Game/Resources/RuinCourtyard/RuinLayout.json`，新建筑、城墙和石墙由 `Tools/blender/make_ruin_maya.py` 生成 `RuinCourtyard_Maya.fbx` 和 `RuinMaya.json`，坑的台阶由 `make_ruin_pit_stairs.py` 生成。数值在 `GameConfig` 的 Ruin Courtyard 一栏（`ruinBlastsToBreak`、`ruinRestoreSeconds` 等）。
- **货物**用这一关自己的四个联网预制体（`Ruin_Cargo_*`，在 `GameConfig.ruinCargo`，`RoomService.Awake` 里注册）：烟盒和现金 10 分，金条 30 分，鹅箱 100 分，43 件一共 1040 分，由 `MatchDirector.SpawnRuins` 按布局放。和其他关卡的 5/15/30/100 不一样，是这一关的设计。
- **那边再推新版本时**：合并后先运行 `Tools > Cargo Clash > Fit Ruin Scene`（`CargoClashBuilder.Ruin.cs`：那边的场景是从更早的教学关做的，这一步补上第一人称检视的手臂，并把车队和人物材质的光泽改回来），再运行 `Apply Crew Appearance` 和 `Apply Menu Pages`。那个分支在 11/18 复制过当时的主菜单、人物和菜单动作文件，都比这里旧，合并冲突时用这边的（`CargoRover.unity`、`CargoClashBuilder.Title.cs`、`Crew_*_Visual.fbx`、`Menu_Short.fbx`、`make_ui.py`、`make_menu_animation.py` 等），也别让它把已经删掉的旧文件带回来（比如 `UI_ButtonGloss.png`）。
- `-ccExportLevel 目录` 把运行中的整张地图导出成 OBJ 和布局，`Tools/blender/build_ruin_delivery.py` 再打成一个 .blend（给美术用，见机制说明第 7 节）。
- 测试：`-ccLevel 3` 选这一关，`-ccRuinTest` 跑遗迹专项（`AutoPilot.Ruin.cs`：43 件货和 1040 分、每个出生点和货点都走得到卡车、地上碎石清掉、坑和导航、锤倒城门再吸回、梯子、托举、从坑里搬货上来、两人合抬；客户端检查同步过来的墙、梯子和合抬）。已知问题：两人合抬大箱走上深坑台阶的那一项还没通过。

## 高地（HIGHLAND）

组员做的山地 V73（仓库外 `game design/独立建模/山地_v73_场景精修/`，说明是里面的 `打开说明_美术精修与接入.md`）。公路在上面（约 24 米），事故车和两队出生点都在路上；下面的峡谷里有五块石台，东坡碎石坡从公路下到 14 米的平台，再沿小路和石桥到各处。18 米的梯子连着 6 米高的梯子台和公路（两个方向都能爬），单向滑索从公路滑到 0 米的滑索下站（只能往下，一次一个人）。峡谷没有底：掉到最低的落脚处以下 8 米（`HighlandFacility.voidHeight`，约 -12 米）的人淘汰（没人得分，战报“掉进山谷了”），货算流失（谁都不得分）。每半场 60 秒。

- **文件。** 组员的比赛包 `CargoClash_MountainV73_游戏接入.unitypackage` 原样导入在 `Assets/CargoClash_MountainV73`（美术、着色器、导入设置 `MountainV73Importer`）和 `Assets/CargoClash_MountainV73_Match`（`MountainV73_Match.prefab`：`LevelLayout`、20 个货点、两队各 3 个出生点、交货区、车斗、碰撞都在 Level 层）。出了新版本就导入新包覆盖（资产编号不变），再运行下面的生成命令。
- **场景** `Assets/Game/Scenes/LevelHighland.unity` 由 `CargoClashBuilder.Highland.cs` 生成，不要手改：`Tools > Cargo Clash > Build Highland Level`（`-executeMethod CargoClashBuilder.BuildHighlandLevel`），它只动高地、关卡列表和 Build Settings，然后再运行 `Apply Crew Appearance` 和 `Apply Menu Pages`。生成时从模型量出梯子上下站的位置（`Anchor_Ladder_*`，从顶上哪边有公路的落脚台算方向）、滑索的路线（沿 `Interact_Zipline_Cable` 的网格取点，脚吊在钢索下 2.8 米，`HighlandHang`，滑轮就挂在钢索上），日志里看 `[Builder] Highland`：每个出生点和货点走得到卡车，两件鹅箱不走梯子和滑索也到得了。灯光和雾照组员预览场景的数值。
- **梯子和滑索**和机场的梯子、风管是同一套（`ITraversalSite`、`TraversalSites.Current`；`AirportUse` 加了 `ZiplineDown`）：走进去就自动开始，爬梯子可以抱一人搬的货，两人合搬的不行；路上打不到人也不会被打。速度在 `GameConfig` 的 Highland level 一栏。机器人地图上梯子（双向）和滑索（只往下）是连接（区域 3，合搬时不走）。
- **防掉落（只在高地）：** 生成时用每档最大的货试放货点，和地形重叠的挪开（`FitHighlandSpots`，否则货一出生被弹开会穿过平台掉下去）。两人抬箱时箱子底下和两人脚下都要有地面；机器人往前一步脚下没地就停住，走进梯子口和滑索台除外（`HighlandFacility.HasFooting`）。真人不受限制。
- **木桥和碎石路**的规则在 `HighlandMatch`（挂在 MatchDirector 的网络物体上，生成命令会加上）：破坏方用锤子砸木桥上端的两颗钉子（`GameConfig.highlandNailHits` 下一颗，瞄准哪颗打哪颗），两颗都掉了桥就绕远端甩下去，这半场不回来；碎石路 12 段，有人站上去就开始抖，`highlandCollapseDelay` 秒后掉下去，这半场不回来。状态都在 `NetworkVariable`（每颗钉子挨了几下，每段一个位），各电脑的 `HighlandFacility.LateUpdate` 按它摆。掉了的桥和路用 `NavMeshObstacle` 从机器人地图上挖掉，下半场开始恢复。钉子的网格是生成时按两个定位点从组员的钉子网格里切开的（`SplitNail`）。
- **滑索的样子：** 拥有者坐上滑索时把 `PlayerAvatar.ZiplineRiding` 设为真，各电脑据此让滑轮跟着人走（`HighlandFacility.ShowZipline`），第三人称两只手各抓滑轮下面的一个木把手（`CharacterVisual.HangFromZipline`，在动画之后：从肩膀到把手算两段手臂，手肘朝外，手腕伸直）。两个把手的位置是生成时从滑轮的网格量出来的（`MeasureZiplineGrips`，存在 `HighlandFacility.ziplineGrips`，日志里有 `zipline grips`）。滑轮离人的脚一样高，手臂够不着把手的体型（矮的最明显）整个模型往上提，只提模型、不动规则里的位置，上下各用零点一两秒。第一人称两只拳头举在视野上方（`FirstPersonRig.ChoosePoses`）。
- **直升机：** 组员的车斗是侧着导出的（它自己的上方沿着公路），直升机按车斗自己的上方吊会歪。生成时给车斗套一个摆正的外壳 `BedPivot`（和河流一样），直升机吊外壳。为此场景里的组员预制体是解开（Unpack）的。
- 货点 `Spawn_Small_10` 原来在机器人地图上走不到卡车，生成时挪到旁边走得到的平地（`ReachHighlandSpots`）。
- 测试：`-ccLevel 4` 选这一关，`-ccHighlandTest` 跑高地专项（主机上用真实按键：满员 20 件 500 分、交货区只在公路上算、抱着货上下梯子、滑索下去、滑索不能往上、掉进山谷被淘汰再回到公路、货掉进山谷算流失；上半场站上碎石路看它塌、人掉下去，下半场确认桥和路都恢复，再用锤子砸两颗钉子看桥掉下去）。

## 比赛时长、换边和补货

- **时长：** 选关页下面一行“每半场 ‹ › ”，先是“按关卡默认”（`LevelInfo.defaultMinutes`：教学关、机场、高地 1 分钟，遗迹 2 分钟，河流 3 分钟），按箭头选 1–5 分钟，选了就对所有关卡生效（`TitleFlow.ChangeMinutes`、`RoomService.SelectedMinutes`）。主机的选择在 `SessionRoster.HalfMinutes`，各电脑的 `GameConfig.EffectiveHalfSeconds` 都从这里读（测试的 `-ccHalfSeconds` 仍然优先）。
- **换边：** 比赛中主机按 Esc，暂停卡上多一个“交换攻守”（只有主机的卡上有，只在半场进行中），点了两队立刻交换收集方和破坏方，计时不停，手里的货放下，检视中断，所有人看到横幅（`MatchDirector.RequestSwapSidesRpc` → `ServerSwapSides`，`sideSwapCooldown` 防连点）。每个半场开始时，收集方是上半场结束时的另一队。
- **补货：** 选的时长比这一关原本的长（`GameConfig.LengthFactor` = 选的秒数 ÷ 原本的秒数），就按多出来的比例给一笔额外的货（开局摆出的总分 × (倍数 − 1)）。每有一件货被送走、砸掉或流失，`refillDelay` 秒后在同尺寸（或同种类）的空货点补一件同样的，直到额外的分值用完；附近有人或有货的点不放，15 秒找不到空位就不补，离半场结束不到几秒也不补（`MatchDirector.ScheduleRefill`、`RefillField`）。机场的补货排进仓库的出货队列，仓库照这一关原本的节奏出货。
- 测试：`-ccHalfMinutes N` 像选关页那样选时长并检查计时，`-ccSwapAt 秒` 让主机在上半场这么多秒时换边并检查（谁收集、计时、放下货、连点不会换回去、下半场换回）。日志里看 `LENGTH`、`REFILL`、`SWAP`。

## 怎么验证

改完代码，至少编译通过并跑一局机器人对局。先退出打开这个工程的 Unity，再运行：

```bash
"/Applications/Unity/Hub/Editor/6000.6.1f1/Unity.app/Contents/MacOS/Unity" -batchmode -quit -projectPath . -executeMethod CargoClashPlayerBuild.Mac -logFile /tmp/cargo-build.log
```

```bash
"Builds/Mac/CargoClash.app/Contents/MacOS/Cargo Clash" -batchmode -nographics -ccMode practice -ccBotLocal -ccHalfSeconds 45 -ccTimeout 200 -ccQuit -logFile /tmp/cargo-match.log
```

```bash
grep CCTEST /tmp/cargo-match.log
```

结果要看到 `RESULT` 和 `DONE errors=0 timedOut=False`。无窗口运行时帧率限制在 60，这样测出来的机器人表现才接近真实对局。

**无窗口运行不渲染，所以渲染的问题查不出来。** 改了渲染器、相机或材质，还要窗口运行一局（加 `-ccShotDir 目录`），`errors` 要是 0，并且看一眼截图。

**窗口运行时屏幕要一直亮着。** 熄屏、锁屏或窗口被挡住时，游戏不出画面，就停在那里，等有人动电脑才继续，然后报超时（2026-11-28 卡过 26 分钟，日志里没有任何报错）。没人看着时，跑窗口测试的脚本里加一行 `caffeinate -di -w $$ &!`。

**局域网要两边都用真实按键跑一次**（主机和客户端都加 `-ccDriveInput`），只跑机器人对局（`-ccBotLocal`）测不到客户端的 `HumanInput` 和那些“按住不放”的请求。改了联网、输入或工具的逻辑都要跑。

`AutoPilot` 的其他参数：

| 参数 | 作用 |
|---|---|
| `-ccMode host` / `client` | 开局域网主机 / 加入，配合 `-ccAddress`、`-ccExpectClients` 测两台机器 |
| `-ccLevel 编号` | 练习和开房选第几关（从 0 数），1 是河流关卡，2 是机场，3 是玛雅遗迹，4 是高地。不加就是教学关 |
| `-ccLanguage zh` | 这一局用中文，不保存。测试默认是英文 |
| `-ccSound` | 自动测试默认静音（暂停 `AudioListener`，音量设置不变），加这个参数才有声音 |
| `-ccRiverTest` | 河流关卡的专项测试，见上面“河流关卡”。配合 `-ccLevel 1`，加 `-ccShotDir` 会拍拿木板和挡板的照片 |
| `-ccAirportTest` | 机场的专项测试，见上面“机场关卡”。配合 `-ccLevel 2`，不要加 `-ccBotLocal`（它自己操作本地玩家），加 `-ccShotDir` 会拍开门、梯子顶和摔倒 |
| `-ccRuinTest` | 玛雅遗迹的专项测试（`AutoPilot.Ruin.cs`），见上面“玛雅遗迹”。配合 `-ccLevel 3`，加 `-ccShotDir` 会拍照 |
| `-ccHalfMinutes 分钟` / `-ccSwapAt 秒` | 选每半场的时长（1–5）/ 让主机在上半场这一秒换边，见上面“比赛时长、换边和补货” |
| `-ccHighlandTest` | 高地的专项测试（`AutoPilot.Highland.cs`），见上面“高地”。配合 `-ccLevel 4`，不要加 `-ccBotLocal`，加 `-ccShotDir` 会拍梯子顶、滑索下站和掉进山谷 |
| `-ccMode menu` | 用真实的点击走一遍开始页面的每一屏并拍照，同时检查锁着的关卡点不进去、加入失败有提示，CREW 页的按钮、滑块、预览和改了之后能传到房间，以及设置页的每一项（垂直同步、帧率上限、画质、音量、鼠标反转、灵敏度、按 APPLY 改窗口、切到中文再切回来、Esc 退出）。配合 `-ccShotDir`，窗口运行。它会改窗口大小，跑之前先存一份 PlayerPrefs（见下面） |
| `-ccShotDir 目录`、`-ccShotEvery 秒` | 窗口运行时定时截图，用来检查画面 |
| `-ccSmashScale 倍数` | 临时改砸货时间，用来比较平衡 |
| `-ccPort 端口` | 同时跑多局时避开端口冲突 |
| `-ccUseUi` | 通过真实的菜单按钮走流程（练习或建房、选关、加入、准备、开始）。窗口运行时会真的做点击判定，按钮被挡住就报错；无窗口时没有画面可点，直接触发按钮 |
| `-ccHideUi` | 截图时隐藏界面，用来拍关卡卡片图 |
| `-ccAgain` | 结算后点“再来一局”或“回大厅”，测重新进入的流程 |
| `-ccForceCoCarry` | 每个半场强制两名正方合搬大件，第二个半场放在货车附近，测运送得分 |
| `-ccWaitHostLeave` | 客户端等主机退出，测回到主菜单和提示 |
| `-ccDriveInput` | 用真实的键盘和鼠标事件玩一局：转视角、走路、拿货送到货车、抡锤砸货、打人、击败和重生、吸货吸人、蓄力重锤、检视，并检查 V、方向键、Esc、灵敏度滑块，以及按住左键不会挥不动。最后要看到 `CHECK ok`，这是测 `HumanInput` 和按键绑定的唯一办法。两台机器都加这个参数，主机打客户端和客户端打主机就都测到了。不要同时加 `-ccBotLocal`，否则机器人和测试抢着操作同一个人，会错一大片 |
| `-ccBody short` / `medium` / `tall` | 这一局用哪种体型，不加就是中等，不保存。开局后检查自己选的就是比赛里的（客户端也查）。高瘦的血少，客户端用它跑 48 秒的半场时，偶尔会因为被打倒太多次没砸碎货而报错，重跑一次再查 |
| `-ccSwingBurst 秒` | 配合 `-ccDriveInput`、`-ccShotDir` 和 `-ccView first`：每半场按这个间隔连拍跑步、站立、挥击、检视、右键，拿货和合搬时也拍，用来看手的动作 |
| `-ccView first` / `third` | 这一局用第一人称或肩后视角，不保存。不加就用上次玩时存下的视角，截图时记得加 |
| `-ccInspectShots 秒` | 配合 `-ccShotDir`：机器人不动，依次拿起烟盒、现金、金条，走几步，按 F 检视，再走开；最后去开鹅箱。检视时按这个间隔截图，并检查检视会自己结束、箱子回到手里、走动会打断。窗口运行 |
| `-ccEyeTour "x,z,yaw;x,z,yaw"` | 站在这些位置平视并截图，用来检查场景从地面看是什么样。可以加第四个数 `x,z,yaw,高度`：站在这个高度以下的第一层地面上，用来拍机场二楼下面的一楼 |
| `-ccTour "x,z;x,z"` | 用老的高空镜头依次看这些位置并截图（要配合 `-ccShotDir`），用来检查场景的每个角落 |
| `-ccCameraZoom 倍数` | 把上面那个高空镜头拉近，比如 0.42 |
| `-ccUncapped` | 窗口运行时不限帧率，每 5 秒记一次帧率，用来比较两个版本哪个更卡。不同时间测的数可以差两成，要两个包同一时间交替跑 |

agent 只能验证规则和流程。手感和两人联机必须由人来测：在 Multiplayer Play Mode 里开两个玩家，确认两边都看到倒地、货掉在同一个位置、冷却时间一致，再合并。

## 出包

老师要在实验室的 Windows 电脑上运行，这是最后要交的东西。在仓库根目录运行：

```bash
"/Applications/Unity/Hub/Editor/6000.6.1f1/Unity.app/Contents/MacOS/Unity" -batchmode -quit -projectPath . -executeMethod CargoClashPlayerBuild.Windows -logFile /tmp/cargo-build-win.log
```

```bash
Tools/package_windows.sh 输出文件夹
```

- Apple 芯片的 Mac 默认打 ARM64 包，普通 Windows 电脑运行不了，而且构建照样显示成功。所以脚本指定了 x64，打完还会检查。
- 压缩包里要有 `Tools/windows_readme.txt`，不能带 `_BackUpThisFolder_ButDontShipItWithYourGame` 文件夹，`package_windows.sh` 已经处理好了。
- Mac 运行不了 Windows 包，打完一定要在 Windows 电脑上试，地图西南角和结算画面要特别看地面有没有变黑。
- Mac 上要先装 Windows Build Support (Mono) 模块。如果 Hub 下载报 404，是 Unity 把下载转到了中国镜像，而镜像里没有这个文件，可以切到中国以外的网络出口手动下载 pkg。pkg 不能双击安装，要解开后放进 Editor 的 `PlaybackEngines/WindowsStandaloneSupport`，详情见交接说明第 8 节。

Mac 包：

```bash
"/Applications/Unity/Hub/Editor/6000.6.1f1/Unity.app/Contents/MacOS/Unity" -batchmode -quit -projectPath . -executeMethod CargoClashPlayerBuild.Mac -logFile /tmp/cargo-build.log
```

```bash
Tools/package_mac.sh 输出文件夹
```

- 只打 Apple 芯片（arm64）的。同时支持 Intel 的通用包在这台 Mac 上打不出来：Unity 里 Burst 的 `llvm-lipo` 没有执行权限，合并两种架构时报 Access denied。Unity 6.6 也把 Intel Mac 标成了过时。
- 打完会自己换上 Mac 的图标并重新签名（日志里有 `Mac icon in, signed again`）。没有苹果的开发者证书，所以别人第一次打开要在“隐私与安全性”里点“仍要打开”，`Tools/mac_readme.txt` 里写了。
- `package_mac.sh` 用 `ditto` 打 zip，签名和权限不会坏，打之前先验签名。

**跑窗口测试前先存一份 PlayerPrefs**，跑完再导回去，否则用户自己的窗口大小会被测试的 1600×900 盖掉（Unity 退出时自己存）。bundle id 还是 URP 模板的：

```bash
defaults export com.Unity-Technologies.com.unity.template.urp-blank /tmp/cargo-prefs.plist
```

```bash
defaults import com.Unity-Technologies.com.unity.template.urp-blank /tmp/cargo-prefs.plist
```

## 协作

- 每个功能开一个短分支，走 PR 合并到 `main`，合并前自己先跑一遍。
- 推送给组员看的版本，在 `CHANGELOG.md` 最上面加一节：改了什么、怎么试、还缺什么、有哪些提交。
- 模型、贴图、音频走 Git LFS，`.gitattributes` 已经配好。
- `Assets/Game/Scenes/Level01.unity` 同一时间只让一个人改。其他人在自己的测试场景里做功能，东西尽量做成预制体。
- 不要打开 `com.unity.pipeline` 的 `enableInReleaseBuilds`（默认是关的）。这个包只给本机 agent 跑编译和测试用，打开后发布的包会带一个能执行代码的本地 HTTP 服务。
- 报告要列现成素材：用了外部素材就记进 `ASSETS.md`。
