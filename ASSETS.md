# 现成素材清单

课程报告要列出用到的所有现成素材。用了外部素材就在这里加一行。

| 素材 | 来源 | 授权 | 用在哪里 |
|---|---|---|---|
| Blender 默认字体 | Blender 5.2 自带 | 开放字体授权，见 Blender 安装包里的 `license.md`。具体是哪一款字体还没有确认，写报告前要查 | 两块广告牌上的文字，已转成模型 |
| 机场关卡的两首音乐 `AirportMatchMusic.wav`、`AirportInterlude.wav` | 组员交付的 Map3 de_airport 包（`独立建模/Map3 de_airport/Unity/Assets/Game/Models/Level02/`），说明里没写怎么来的 | 写报告前要问做机场的组员：自己做的、AI 生成的还是素材库的，授权是什么 | 机场关卡的比赛音乐和进场、中场、结算音乐 |
| 字体 Lilita One | Google Fonts（[google/fonts](https://github.com/google/fonts) 的 `ofl/lilitaone`），作者 Juan Montoreano | SIL Open Font License 1.1，全文在 `Assets/Game/UI/LilitaOne-OFL.txt` | 开始页面的所有文字，Logo 的字母形状 |

藤坠石庭 V09 使用 ChenHaoyu 的原庭院与用户现有雨天河流 V16 的树木、叶片和光照代码，并新增程序化地表、石材及植物细节。这些是项目内部资源，没有新增外部现成素材；原资源 GUID、碰撞源与玩法布局保留。接入范围见 `Docs/RuinCourtyardV09.md`。

高地关卡（山地 V73）的模型、贴图图集、着色器和导入设置是组员自己用 Blender 脚本做的（原件和工具在仓库外的 `独立建模/山地_v73_场景精修/`），交付说明里没有外部素材；事故车用的是 Astra 的 `RainCrashTruck_12.blend`，货物陈列用的是游戏里 Astra 的四种货。

除此之外没有用外部素材：人物（包括 CREW 页上能选的帽子、眼镜和捏脸）、锤子和收集器是组员 Astra 在 Blender 里做的（原件在仓库外的 `独立建模/`，`Tools/blender/make_crew.py` 和 `make_hands.py` 减面后放进游戏），货车、车斗和直升机也是她做的（`独立建模/运输载具_v07/`，她导出的减面版原样放进 `Assets/Game/Models`，直升机吊运的动作也按她的方案），机场关卡的场景模型是组员做的 Map3 de_airport，Astra 精修过（`独立建模/Map3 de_airport/模型精修04`），其他模型由脚本生成（货物、交通锥和场景来自 `Tools/blender`），地面贴图由 `Tools/blender/make_ground.py` 画出来，开始页面的 Logo、按钮和卡片图由 `Tools/blender/make_ui.py` 生成，音效和音乐由 `Tools/generate_audio.py` 合成。带动开始页面货车和地面的脚本来自队友最早提交的 zip（`Assets/CargoRover`），它的来源要问提交的人。
