using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

public static class GameText
{
    public static string Language { get; set; } = "en";
    static readonly Dictionary<string,string[]> entries = new();
    static Font chinese, japanese;
    static TMP_FontAsset chineseSdf, japaneseSdf;
    public static Font Font => Language=="ja" ? Japanese : Chinese;
    static Font Chinese => chinese ? chinese : chinese=Resources.Load<Font>("Runecaster/NotoSansCJKsc-Regular");
    static Font Japanese => japanese ? japanese : japanese=Resources.Load<Font>("Runecaster/NotoSansCJKjp-Regular");

    public static TMP_FontAsset Sdf => FontFor(Language);
    public static TMP_FontAsset FontFor(string language)
    {
            if(!chineseSdf || !japaneseSdf)
            {
                chineseSdf=Create(Chinese);
                japaneseSdf=Create(Japanese);
                if(TMP_Settings.defaultFontAsset)
                {
                    chineseSdf.fallbackFontAssetTable=new List<TMP_FontAsset>{TMP_Settings.defaultFontAsset};
                    japaneseSdf.fallbackFontAssetTable=new List<TMP_FontAsset>{TMP_Settings.defaultFontAsset};
                }

            }
        return language=="ja" ? japaneseSdf : chineseSdf;
    }

    static TMP_FontAsset Create(Font font) => TMP_FontAsset.CreateFontAsset(font,38,6,GlyphRenderMode.SDFAA,1024,1024,AtlasPopulationMode.Dynamic,true);

    static GameText()
    {
        foreach(var line in Table.Trim().Split('\n'))
        {
            string[] cells=line.Trim().Split('|');
            entries.Add(cells[0],cells);
        }
    }

    public static string Get(string key,params object[] values)
    {
        if(string.IsNullOrEmpty(key))return string.Empty;
        if(!entries.TryGetValue(key,out var text))return key;
        int index=Language=="zh" ? 1 : Language=="ja" ? 2 : 3;
        return values.Length==0 ? text[index] : string.Format(CultureInfo.InvariantCulture,text[index],values);
    }

    public static string Rune(RuneType type) => Get("rune"+(int)type);

    const string Table=@"settings|设置|設定|Settings
graphics|画面|グラフィック|Graphics
audio|音频|サウンド|Audio
controls|操作|操作設定|Controls
language|语言|言語|Language
close|关闭|閉じる|Close
reset|恢复默认|初期設定に戻す|Reset to Default
resetKey|还原|初期化|Reset
resetBindings|重置所有键位|すべてのキー設定を初期化|Reset All Bindings
displayMode|显示模式|画面モード|Display Mode
resolution|分辨率|解像度|Resolution
exclusive|独占全屏|排他フルスクリーン|Exclusive Fullscreen
borderless|无边框全屏|ボーダーレス|Borderless Fullscreen
desktopSize|桌面 · {0}|デスクトップ · {0}|Desktop · {0}
applyingDisplay|正在切换显示模式…|画面モードを切り替えています…|Switching display mode…
windowed|窗口|ウィンドウ|Windowed
apply|应用|適用|Apply
displayTitle|保留当前显示设置？|現在の画面設定を適用しますか？|Keep these display settings?
displayCountdown|{0} 秒后恢复之前的设置|あと {0} 秒で元の画面設定に戻ります|Reverting in {0} seconds
confirm|保留|適用する|Keep Changes
revert|恢复之前的设置|元に戻す|Revert
displayReverted|已恢复之前的显示设置|元の画面設定に戻しました|Previous display settings restored
unavailable|无可用分辨率|使用可能な解像度がありません|No supported resolutions
master|主音量|マスター音量|Master Volume
music|背景音乐|BGM|Music
effects|战斗音效|バトル効果音|Battle Effects
ui|界面音效|UI効果音|Interface Effects
action0|选择左侧敌人|左の敵を選択|Target Left Enemy
action1|选择中央敌人|中央の敵を選択|Target Center Enemy
action2|选择右侧敌人|右の敵を選択|Target Right Enemy
action3|选择第 1 张牌|左の札を選択|Select Card 1
action4|选择第 2 张牌|中央の札を選択|Select Card 2
action5|选择第 3 张牌|右の札を選択|Select Card 3
action6|投掷选中符牌|選択中の札を投げる|Throw Selected Card
pressKey|按下新按键，Esc 取消|割り当てるキーを押してください。Esc でキャンセル|Press a new key. Esc cancels.
waiting|等待输入…|キー入力待ち…|Waiting…
bindingConflict|此键已用于「{0}」|そのキーは「{0}」に割り当て済みです|That key is already used by {0}
bindingCancelled|已取消键位更改|キー設定の変更をキャンセルしました|Key change canceled
bindingSaved|键位已更新|キー設定を更新しました|Key binding updated
cancel|取消|キャンセル|Cancel
defaultsRestored|已恢复默认设置|初期設定に戻しました|Defaults restored
saveFailed|设置无法保存|設定を保存できませんでした|Could not save settings
startGame|开始游戏|ゲーム開始|Start Game
quitGame|退出游戏|ゲーム終了|Quit Game
returnMenu|返回主菜单|メインメニューへ|Return to Main Menu
leaveTitle|确定离开当前战斗？|現在の戦闘を終了しますか？|Leave this battle?
leaveDescription|返回主菜单会结束本局战斗。|メインメニューに戻ると、現在の戦闘は終了します。|Returning to the main menu ends this battle.
retry|重新挑战|再挑戦|Retry
victoryTitle|遗迹已平息|遺跡に静寂が戻った|The Ruins Fall Silent
defeatTitle|符术中断|符術が途絶えた|The Runes Go Dark
victory|胜利|勝利|Victory
defeat|失败|敗北|Defeat
caster|符术使|符術師|Rune Caster
enemy0|熔岩守卫|溶岩の守護者|Lava Guardian
enemy1|古木守卫|古樹の守護者|Grove Guardian
enemy2|水晶守卫|水晶の守護者|Crystal Guardian
shieldGain|护盾 +{0}|シールド +{0}|Shield +{0}
absorbed|吸收 {0}|吸収 {0}|Blocked {0}
combo|{0} 连锁|{0} 連鎖|{0} Chain
rune0|裂|裂|Crack
rune1|镇|鎮|Seal
rune2|鸣|鳴|Resonance
effect0|对目标造成 18 点基础伤害。|対象に基本ダメージを18与える。|Deals 18 base damage to the target.
effect1|造成 12 点基础伤害，并延迟目标行动。|基本ダメージを12与え、対象の行動を遅らせる。|Deals 12 base damage and delays the target.
effect2|对目标造成 10 点基础伤害，其他存活敌人各受 4 点伤害。|対象に基本ダメージを10、ほかの敵に4ずつ与える。|Deals 10 base damage to the target and 4 to each other living enemy.
preview|预览|予告|Preview
intent0|攻击玩家 · {0}|プレイヤーに攻撃 · {0}|Attack player · {0}
intent1|为自身增加护盾 · {0}|自身にシールド · {0}|Shield self · {0}
intent2|为其他守卫增加护盾 · {0}|ほかの守護者にシールド · {0}|Shield allies · {0}";
}