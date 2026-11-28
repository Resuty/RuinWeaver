# Runecaster 战斗音画

在 BattleScene 的 Battle Audio 对象上调整普通音效、命中声、奖励声、环境音、声像宽度和音乐压低幅度。六路音频汇入 Assets/Runecaster/Production/Audio/Combat.mixer。该对象上的 CombatImpactView 提供闪光时间、每次命中的火花数和镜头冲击强度。轨道的时长在三个 InsertAnchor 的 RuneRail 上，光球的时长和曲线在 BattleResolver 上。

## 从投牌到收尾

| 实际节点 | Inspector 初值 | 画面和声音 |
|---|---|---|
| 离手 | 动画 ReleaseRune 事件 | 左手交出飞牌，播放 Cast |
| 到达 HitAnchor | 同帧 | 飞牌隐藏并销毁，目标 InsertAnchor 创建独立牌。从下方吸附，旧牌同步移位。CardImpact 将撞击与约 17 ms 后的卡扣合成在一条音频内。自动补牌才使用单独的 Seat |
| 中央吸附 | 82 ms | 所有牌落在计算好的槽位，接着检测消除 |
| 相连 | 120 ms | LineRenderer 逐段延伸。每对相邻符牌接通时播放当前音色组的一次金属咬合采样 |
| 蓄能 | 130 ms | Charge 上行声与缩放、电光同期，独立 MaterialPropertyBlock 写入 URP 的 _EmissionColor。后续局部连锁逐步缩短连接及蓄能时间 |
| 碎裂 | 每组一次 | 立体碎片、符色火花和一声 Rupture，剩余符牌收拢 |
| 凝聚 | 145 ms | 在消除位置创建整段伤害对应的光球，按曲线长大并呈扇形散开，播放 Intake |
| 齐射 | 飞行 290 ms，发射间隔 55 ms | 每球分别启用尾迹并播放 Launch。二次贝塞尔控制点增加横向偏移，AnimationCurve 控制飞行进度 |
| 命中 | RuneFlight 到达回调 | 先 TakeDamage，再发出命中事件。生命与护盾 HUD 响应同次变化。撞击、音阶、表面短闪、反向火花和数字弹出在该帧启动 |
| 收尾 | 本次投牌的补牌、连锁及敌人行动全部返回后 | 只对有消除的整轮播放一次终止音。单段是短落音，两段抬高落音，三段以上叠加低频与高位和弦 |

每颗光球最多承载 3 点伤害，最后一颗承载余数。实际到达顺序决定 0、3、5、7、10、12 半音，之后在 10 和 12 附近交替。每段针对一个目标的齐射重新起音。奖励计数只在符轨确认一次消除时增加。它跨符轨持续，在下一次有效离手时清零。规则 Combo 仍由每条符轨独立传给 RuneDamageCalculator。

## 试听与替换

正式 BGM 为项目方提供的 Combo Ricochet，编辑母带是 44.1 kHz、24 位立体声 WAV。MIDI 的 D 小调、165 BPM、4/4 拍和 48 小节与约 69.82 秒的母带长度一致。开场直接进入 Hook，萨克斯段接铜管齐奏，最后 8 小节回到首拍。原 WAV 首尾两个声道的采样值均相等。Unity 使用 PCM 导入和 AudioSource.loop，保留原速及完整编排。可编辑乐谱在 Tools/Audio/Score/Combo_Ricochet.mid。

默认 Bronze 与备选 Crystal 可以在 Battle Audio 对象的 CombatAudioController → Rune Sounds 独立替换，两种音色都配同一首正式 BGM。BGM 本身使用该对象音乐 AudioSource 的 Audio Clip 字段。

游戏的音频总线为 Music、Environment、Foley、Matches、Strikes 和 Rewards。普通操作、三消、连续命中和连锁奖励分别预留 7、6、12、5 个 AudioSource。普通操作声居次，碎裂在每次消除时只播一声。三段以上消除及高阶收尾可将音乐平滑压到当前音量的 78%，保持 0.68 秒后恢复。迟来的命中按实际回调直接播放。

Bronze 的碎裂以岩石、金属为重，响度较低的钟琴给马林巴补泛音。Crystal 加重玻璃、珠串和高音钟琴。每组有 3 个物理撞击瞬态循环轮替，pitch 仅在约 ±1.8% 内变化。音乐层根据实际到达序号选择 6 个单独渲染的采样音，使用 D、F、G、A、C、高 D。高区在 C 和高 D 间变化。连锁收尾借用 Dm7、Dm9 的和弦色彩。和弦奖励依照消除次数分级。

## 实现

- Scripts/TargetSelector.cs 监听 CombatHealth.Changed。当前目标受到致死伤害时，同帧按 Q → W → E → Q 查找下一名存活敌人。现有 CameraController 响应 TargetChanged 并更新 CinemachineCamera.Priority，沿用场景的 0.30 秒混合。飞行回调仍持有发射时的目标。
- Scripts/CombatAudioController.cs 与 Scripts/RuneSoundSet.cs 分开管理播放声部和可替换素材。AudioSource.outputAudioMixerGroup 将不同声部送往 Combat.mixer；撞击层与音阶层分别在独立声部上 Play。音乐监听战斗开始状态，AudioSource.loop 持续播放。
- Editor/CombatFeelCheck.cs 使用 AudioRenderer 捕获真实游戏混音。在全新的 BattleScene Play 会话里执行 Tools → Runecaster → Record Combat Feel Check，或 Record Crystal Comparison。
- Tools/Audio/render_sampled_audio.py 使用 Python、NumPy 和 FFmpeg。运行 `python Tools/Audio/render_sampled_audio.py <缓存目录>` 可重新下载所列公开素材并重制两组 D 小调音效。原版 synthesize.py 仍用于既有投牌、环境、护盾等工程声音。
- 默认和备选音频的作者、来源、授权与编辑范围列于 Assets/StreamingAssets/AudioCredits.txt，Windows 构建也会包含该记录。

## 实测

两套音色均使用同一首 Combo Ricochet 和相同的 BattleScene 定向牌面。综合响度和真峰值使用实战录像的完整立体声声轨测量。
| Unity 场景录制 | 综合响度 | 录像真峰值 |
|---|---:|---:|
| Builds/Verification/CombatFeel.mp4 · Combo Ricochet + Bronze | −20.3 LUFS | −5.6 dBTP |
| Builds/Verification/CombatCrystal.mp4 · Combo Ricochet + Crystal | −20.5 LUFS | −5.3 dBTP |

每套录制完成四次投牌、33 次命中，最长单段 9 颗。W 被击杀时，Cinemachine 开始原有的 0.30 秒过渡，最后两颗光球回调至原 W，E 的 HP 保持 44。音乐和环境音静音的 6.4 秒对照在 Builds/Verification/RuneSoundComparison.wav，同一牌面前段为 Bronze，后段为 Crystal。正式 BGM 实际越过 Unity 循环边界，回绕前后五帧内最低 RMS 为 −25.1 dBFS。

归档曲目 Battle RPG Theme（Cleyton Kauffman）和 Hope（MintoDog）是上一轮管弦候选，保留在工程音乐目录。两首均由作者以 CC0 发布。[Battle RPG Theme](https://opengameart.org/content/boss-battle-theme) · [Hope](https://opengameart.org/content/hopeorchestral-battle-music)
