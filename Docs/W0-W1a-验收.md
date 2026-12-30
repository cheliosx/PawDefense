# 萌爪守城队｜W0 + W1a 验收记录

2026-12-26 · 内容 0.3.0 / schema 2 · Tuanjie 1.11.3 · `Assets/Game/Scenes/Battle.scene`

## 试玩路径

新档从送信图开始。点画面或对话框，首次补全文字、再次继续。「跳过」停在布防或承诺处。第一战点两次召唤，把一只猫拖到另一只上，合成二星再开战。获胜后点「继续故事」。阿橘先承诺帮忙，空铜铃才响。第二战依次召唤阿橘、哨子、火苗，三人守同一扇门。胜利写回后火苗和哨子各入队一次。出村时显示 02 麦穗镇（火苗）和 03 松针驿（哨子）；两条路只预览，不可出战。重看时跳过已完成的战斗，不写正式进度。经典入口仍保留原三关、读取存档、萌宠图鉴和合成规则。

## W0 规则差异

|模式|波次和阵容|局内经济和祝福|进度|
|---|---|---|---|
|Classic|橡果草甸 → 松果小径 → 雪松山谷；各 10 波，七格猫、狐、兔|初始 300、召唤 100、清波 40；可换位、出售、强化；2/4/6/8 波选牌|经典关卡记录、图鉴、解锁链|
|Prologue / granary|2 波，固定两只猫，双向合成均可|余 100；不掉金、不发清波金、不选牌，不可换位出售强化|仅首胜进入相认，不入队|
|Prologue / gate|3 波，猫中间、边牧左、赤狐右|余 0；同样无收益、无选牌|最后胜利、清局、伙伴和剧情节点同笔提交|
|Strategy|仅预留模式|未开放|无军费、占城、税收或养成|

原生存档：`Application.persistentDataPath/PawDefense/0.3.0/paw-A.json` 与 `paw-B.json`。浏览器和微信键：`paw.save.0.3.0.0`、`paw.save.0.3.0.1`。各版本独立，不迁移或主动删除旧档。当前版本按 revision 写非活动槽，读回校验通过后发布；单槽损坏回退，双槽损坏拒绝静默覆盖。活动战斗只能有一场，半波退出恢复波前，待选恢复原候选。见 [守门战首波前隔离样例](W1a/opening.json)：`story=26` 为 Gate，`mode=1` 为 Prologue，此时三人已在墙上，但永久名册仍只有阿橘。

## 规则层实测

- [W0-Store](W0-Store.csx)：196 项检查，最终 revision 26，Atlas，`aju,huomiao,shaozi`。涵盖跨模式抢占、每波重读、重复结算、异常名册回退、存储写失败重试。
- [W0-Replay](W0-Replay.csx)：50 ms 固定步，首战合到索引 2 / 3 分别为 59.15 / 59.55 秒，29 次击退，各恢复 3 次；守门战 94.60 秒，60 次击退，恢复 5 次。合计 153.75 / 154.15 秒，墙血均为 1000。观察到 7 次蓄力、90 个减速冲刺步、33 次缩壳减伤、7 只开盖恢复移动、52 次开盖后命中。均为逻辑时间，不含操作和对白。
- [M4-Store](M4-Store.csx)：16 项，revision 4，无活动局。[M4-Replay](M4-Replay.csx)：三关依次 254 / 489 / 253 次击退，346.00 / 332.40 / 360.75 秒，各恢复 14 次，与改动前基线一致；金币 148 → 178 → 148。 [M3-Effects](M3-Effects.csx)：祝福 9/9。
- Node 26 模拟 `wx` 与 `localStorage`：各验证两个新键读写、空值、中文、读写异常和旧键保留。不是微信客户端测试。
- 资源：十个 FBX 均检查到顶点色；六张剧情插画、世界底图、两段音效与模型共 19 个源文件，和导入副本逐字节相同。正式字体覆盖当前 C# 和关卡配置的非 ASCII 字符。哨音约 0.99 秒，铜铃约 2.01 秒。

## 编辑器实测与复跑

|Game View 实际渲染|安全区 x/y/宽/高|[序章交互](W1a-Play.csx)|[经典回归](M4-Play.csx)|
|---|---|---|---|
|720 × 1280|0 / 0 / 720 / 1280|770 项，Atlas revision 30|242 项，三关全通|
|1170 × 2532|0 / 102 / 1170 / 2289|770 项，Atlas revision 30|242 项，三关全通|

使用实际 uGUI 射线、点击、按下/拖动/松手事件，检查合成虚影、非法移动、教学按钮、跳过停点、逐字显示、正文高度、章节及整段重看、活动局互斥。战斗通过控制器加速到观测点，保留固定步；重读时新建 SaveBook，再走正式入口。两战均用独立配置副本提高敌人血量与攻墙伤害触发失败，点击重新挑战后回到正式配置。次战获胜前临时让非活动槽不可写：画面停在重试，不提前显示正式入队；恢复可写后同一操作只增加一个 revision，重读后名册三人，不污染经典记录。

首次检查发现按路径查找能找到未激活的按钮，因此测试按 `activeInHierarchy` 判定可见。截图复核后上移序章布防提示、取消遮住跑入动作的提示条、调整头像和对白断行，让入侵图的独眼避开标题；经典布局不变。

**运行画面**（均非概念图）：

- [换边短片](W1a/ChangeSides.mp4)：Game View 实录，8 秒、584 × 1266、15 fps、120 帧，脚本快进两战并截取关键节点，非连续完整流程，也不用于测时或评估音质。
- [送信图](W1a/Map.png) · [邮局](W1a/PostOffice.png) · [虚影合成](W1a/Merge.png) · [攻门的火苗](W1a/Fox.png) · [攻门的哨子](W1a/Raider.png) · [分饼](W1a/Biscuit.png) · [承诺](W1a/Promise.png) · [吞麦豆入侵](W1a/Alien.png)
- [上墙](W1a/Join.png) · [吞麦豆](W1a/Bean.png) · [闪尾梭](W1a/Dart.png) · [扣盖虫](W1a/Lid.png) · [胜利](W1a/Win.png) · [入队](W1a/Joined.png) · [送行](W1a/Farewell.png) · [世界揭幕](W1a/Atlas.png)
- [首战失败](W1a/Loss-granary.png) · [次战失败](W1a/Loss-gate.png) · [写盘重试](W1a/Retry.png) · [次战读档](W1a/Load-gate.png) · [经典入口](W1a/Classic.png)
- 长屏：[对白](W1a/Notch-Promise.png) · [换边](W1a/Notch-Join.png) · [战斗](W1a/Notch-Bean.png) · [地图](W1a/Notch-Atlas.png)

在 `PawDefense` 目录、编辑器打开 Battle 场景后运行以下 PowerShell。先设 Game View 为 720×1280；测长屏时改为 1170×2532，并准备相同尺寸的刘海屏模拟器，第二个循环的 `$notch` 改为 `'true'`。不要只切模拟器而不改实际渲染尺寸。脚本使用 `Temp` 隔离目录，不向玩家档写入。

```powershell
foreach ($f in 'W0-Store','W0-Replay','M4-Store','M4-Replay','M3-Effects') {
    Get-Content -Raw -Encoding UTF8 "../Docs/$f.csx" | tuanjie command eval-editor --stdin --timeout 45000
    if ($LASTEXITCODE) { throw $f }
}
$notch = 'false'
foreach ($f in 'M4-Play','W1a-Play') {
    (Get-Content -Raw -Encoding UTF8 "../Docs/$f.csx").Replace('bool notch=false', "bool notch=$notch").Replace('Temp/M4-', 'Temp/WClassic-') | tuanjie command eval-runtime --stdin --timeout 120000
    if ($LASTEXITCODE) { throw $f }
}
tuanjie command console --action get --level error
tuanjie command editor stop
```

**尚未验收**：Android、iOS、微信真机，设备存储、扬声器听感、触摸及性能；未组织五位未读设定者试玩，不能从自动化推断首看 5–8 分钟或至少 4/5 无提示通关及理解剧情。W1b 及后续未启动。
