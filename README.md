# RuinWeaver

使用 Unity 6000.6.0f1 开发的 3D 符牌战斗游戏。玩家从牌盒中选择符牌，指定目标后投出，按出牌顺序组合效果。

## 运行

1. 安装 Git LFS，克隆仓库后在工程根目录执行 `git lfs pull`，获取角色动画模型。
2. 用 Unity Hub 打开仓库根目录，等待包和资源导入完成。
3. 打开 [MainMenuScene](Assets/Scenes/MainMenuScene.unity) 并进入 Play Mode。战斗场景为 [BattleScene](Assets/Scenes/BattleScene.unity)。

按 1、2、3 或单击选择前三张牌，按 Q、W、E 或用鼠标选择敌人。按空格或双击战斗画面的非 UI 区域出牌。

## 项目文档

- [主菜单与流程](Docs/主菜单与流程.md)
- [出牌与游戏设置](Docs/出牌与游戏设置.md)
- [美术资源清单](Docs/美术资源清单.md)
- [音频制作](Tools/Audio/README.md)
