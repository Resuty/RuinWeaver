using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object=UnityEngine.Object;

public static class SettingsPlayCheck
{
    [MenuItem("Tools/Runecaster/Check Hand and Settings")]
    static void Run()
    {
        if(!Application.isPlaying)throw new InvalidOperationException("Enter BattleScene Play Mode.");
        var hud=Object.FindAnyObjectByType<BattleHud>();
        if(!hud || hud.thrower.Busy || hud.overlay.activeSelf)throw new InvalidOperationException("Start a fresh BattleScene Play session.");
        var view=EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView"));
        var sizesType=typeof(EditorWindow).Assembly.GetType("UnityEditor.GameViewSizes");
        var sizes=typeof(ScriptableSingleton<>).MakeGenericType(sizesType).GetProperty("instance").GetValue(null);
        var group=sizesType.GetMethod("GetGroup").Invoke(sizes,new object[]{GameViewSizeGroupType.Standalone});
        var labels=(string[])group.GetType().GetMethod("GetDisplayTexts").Invoke(group,null);
        int hd=Array.FindIndex(labels,label=>label.Contains("1920x1080")||label.Contains("1920×1080"));
        if(hd>=0)view.GetType().GetProperty("selectedSizeIndex",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).SetValue(view,hd);
        view.Focus();
        hud.StartCoroutine(Check(hud));
    }

    [MenuItem("Tools/Runecaster/Check Escape and Enemy Death")]
    static void CheckEscapeAndDeath()
    {
        var hud = Object.FindAnyObjectByType<BattleHud>();
        if (!Application.isPlaying || !hud) throw new InvalidOperationException("Enter BattleScene Play Mode.");
        hud.StartCoroutine(VerifyEscapeAndDeath(hud));
    }

    static IEnumerator VerifyEscapeAndDeath(BattleHud hud)
    {
        var settings = hud.GetComponent<GameSettings>();
        var panel = hud.GetComponent<SettingsPanelView>();
        var background = InputSystem.settings.backgroundBehavior;
        var editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        var keyboard = InputSystem.AddDevice<Keyboard>();
        RectTransform confirmation = null;
        try
        {
            yield return new WaitForSecondsRealtime(.4f);
            settings.Open();
            panel.SelectTab(0);
            yield return Frames();
            Require(!hud.GetComponentsInChildren<TMP_Text>().Any(label =>
                label.text.Contains("当前实际显示") || label.text.Contains("現在の表示") || label.text.Contains("Current display")),
                "redundant resolution label is absent");
            yield return Press(keyboard, Key.Escape);
            Require(!settings.IsOpen && !settings.ReturnPending, "Escape closes settings before offering to leave");

            yield return new WaitForSecondsRealtime(.15f);
            yield return Press(keyboard, Key.Escape);
            confirmation = hud.GetComponentsInChildren<RectTransform>(true).Single(node => node.name == "Display confirmation");
            Require(settings.ReturnPending && !settings.IsOpen && confirmation.gameObject.activeInHierarchy &&
                !hud.thrower.CanThrow, "Escape opens a standalone confirmation and locks battle input");
            yield return Press(keyboard, Key.Escape);
            Require(!settings.ReturnPending && !settings.IsOpen && hud.thrower.CanThrow, "Escape cancels confirmation and resumes battle");

            hud.selector.SelectTarget(1);
            var enemies = hud.resolver.Enemies;
            var visuals = enemies.Select(enemy => enemy.GetComponentInChildren<EnemyVisibility>()).ToArray();
            enemies[1].TakeDamage(enemies[1].CurrentHP);
            Require(hud.selector.CurrentIndex == 2, "dead target hands over to next enemy");
            foreach (int index in new[] { 0, 2 }) enemies[index].TakeDamage(enemies[index].CurrentHP);
            yield return new WaitForSecondsRealtime(.33f);
            Require(visuals.All(visual => !visual.surface.forceRenderingOff && visual.surface.sharedMaterial == visual.fadeMaterial),
                "all three models play the transparent death fade");
            yield return new WaitForSecondsRealtime(.65f);
            Require(visuals.All(visual => visual.surface.forceRenderingOff) && hud.plates.All(plate => !plate.Visible) &&
                enemies.All(enemy => enemy.gameObject.activeInHierarchy && enemy.transform.Find("HitAnchor") &&
                    enemy.GetComponentInChildren<RuneRail>().GetComponentsInChildren<Renderer>().All(renderer => renderer.forceRenderingOff)),
                "models, HUDs and rails hide while enemy roots and hit anchors remain");
            yield return Press(keyboard, Key.Escape);
            Require(settings.ReturnPending, "Escape also works after the last enemy dies");
        }
        finally
        {
            InputSystem.RemoveDevice(keyboard);
            InputSystem.settings.backgroundBehavior = background;
            InputSystem.settings.editorInputBehaviorInPlayMode = editorInput;
        }
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += VerifyMenuLoad;
        confirmation.GetComponentsInChildren<UnityEngine.UI.Button>().Single(button => button.name == GameText.Get("returnMenu")).onClick.Invoke();
    }

    static void VerifyMenuLoad(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= VerifyMenuLoad;
        Require(scene.name == SceneFlow.Menu, "confirmation loads the main menu");
        Debug.Log("RUNE_ESCAPE_DEATH_PASS resolution label absent, Escape confirm/cancel, three gradual fades, retarget and main menu load");
    }

    static void Require(bool ok,string what) { if(!ok)throw new InvalidOperationException("RUNE_SETTINGS_FAIL "+what); }
    static IEnumerator Frames(int count=3) { for(int i=0;i<count;i++)yield return null; }
    static IEnumerator Press(Keyboard keys,Key key)
    {
        InputSystem.QueueStateEvent(keys,new KeyboardState(key));yield return Frames();
        InputSystem.QueueStateEvent(keys,new KeyboardState());yield return Frames();
    }
    static IEnumerator Click(Mouse mouse,Vector2 point)
    {
        InputSystem.QueueStateEvent(mouse,new MouseState{position=point}.WithButton(MouseButton.Left,true));yield return Frames();
        InputSystem.QueueStateEvent(mouse,new MouseState{position=point});yield return Frames();
    }
    static IEnumerator Until(Func<bool> predicate,string what,float seconds=12)
    {
        float end=Time.realtimeSinceStartup+seconds;
        while(!predicate()){Require(Time.realtimeSinceStartup<end,what);yield return null;}
    }
    static void Capture(string name)
    {
        Directory.CreateDirectory("Builds/Verification/GameSettings");
        var texture=ScreenCapture.CaptureScreenshotAsTexture();
        File.WriteAllBytes("Builds/Verification/GameSettings/"+name+".png",texture.EncodeToPNG());
        Object.Destroy(texture);
    }

    static IEnumerator Check(BattleHud hud)
    {
        const string key="Runecaster.Settings";
        string before=PlayerPrefs.GetString(key,"");
        var backgroundBehavior = InputSystem.settings.backgroundBehavior;
        var editorBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        var keyboard=InputSystem.AddDevice<Keyboard>();
        var mouse=InputSystem.AddDevice<Mouse>();
        var settings=hud.GetComponent<GameSettings>();
        var panel=hud.GetComponent<SettingsPanelView>();
        var deck=hud.tray.queue;
        var mixer=hud.audioView.musicBus.audioMixer;
        int releases=0,settled=0;
        hud.resolver.Presented+=b=>{if(b.Kind==CombatCue.Release)releases++;};
        hud.thrower.Settled+=_=>settled++;
        try
        {
            settings.ResetBindings();
            yield return new WaitForSecondsRealtime(.4f);
            var start=deck.GetPreview();
            var ids=Enumerable.Range(0,5).Select(hud.tray.CardAt).ToArray();
            var intent=hud.resolver.Enemies.Select(e=>e.GetComponent<EnemyIntentController>().RemainingThrows).ToArray();
            foreach(var select in new[]{Key.Digit3,Key.Digit2,Key.Digit1,Key.Digit2})
            {
                yield return Press(keyboard,select);
                Require(deck.SelectedSlot==(select==Key.Digit1?0:select==Key.Digit2?1:2),"number key "+select);
                var hand=Object.FindAnyObjectByType<RuneHandView>();
                var held=(GameObject)typeof(RuneHandView).GetField("heldCard",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(hand);
                Require(held.name.StartsWith(deck.PeekNext().CardPrefab.name,StringComparison.Ordinal),"held card follows slot");
            }
            Require(start.SequenceEqual(deck.GetPreview()) && releases==0 && intent.SequenceEqual(hud.resolver.Enemies.Select(e=>e.GetComponent<EnemyIntentController>().RemainingThrows)),"selection mutated turn");
            yield return new WaitForSecondsRealtime(.2f);
            yield return Click(mouse,hud.tray.ScreenPoint(2));
            Require(deck.SelectedSlot==2 && releases==0 && !hud.thrower.Busy,"single click");
            yield return Click(mouse,hud.tray.ScreenPoint(4));
            Require(deck.SelectedSlot==2 && !hud.thrower.Busy,"single preview click keeps selection");
            var openSpace=new Vector2(Screen.width*.58f,Screen.height*.12f);
            var otherSpace=new Vector2(Screen.width*.43f,Screen.height*.12f);
            Require(hud.tray.Pick(openSpace)<0 && hud.tray.Pick(otherSpace)<0,"background points are separate from the tray");
            yield return Click(mouse,openSpace);
            yield return Click(mouse,otherSpace);
            Require(deck.SelectedSlot==2 && !hud.thrower.Busy,"distant single clicks do not count as a double-click");
            yield return Click(mouse,hud.tray.ScreenPoint(1));yield return Click(mouse,hud.tray.ScreenPoint(1));
            Require(hud.thrower.Busy && releases==0,"double-click starts windup before consumption");
            yield return Press(keyboard,Key.Digit3);
            Require(deck.SelectedSlot==1,"pending throw slot lock");
            var gear=panel.OpenButton.GetComponent<RectTransform>();
            Require(gear.GetComponent<UnityEngine.UI.Image>().color.a==0 &&
                !gear.GetComponent<UnityEngine.UI.Outline>() && panel.OpenButton.targetGraphic.transform!=gear,
                "only the gear is visible, with its own hover target");
            yield return Click(mouse,RectTransformUtility.WorldToScreenPoint(null,gear.TransformPoint(gear.rect.center)));
            Require(settings.IsOpen,"transparent gear click opens settings");
            int selected=hud.selector.CurrentIndex;
            yield return Press(keyboard,Key.E);
            yield return Click(mouse,openSpace);yield return Click(mouse,openSpace);
            Require(hud.selector.CurrentIndex==selected && !hud.thrower.RequestThrow() && !hud.thrower.SelectCard(0),"modal gameplay lock");
            yield return Until(()=>settled==1,"in-flight turn settles with modal open");
            Require(releases==1 && deck.LastDrawnSlot==1 && deck.SelectedSlot==1,"one draw and slot retention");
            Require(deck.GetPreview().Take(4).SequenceEqual(new[]{start[0],start[2],start[3],start[4]}),"remaining card order");
            Require(Enumerable.Range(0,4).Select(hud.tray.CardAt).SequenceEqual(new[]{ids[0],ids[2],ids[3],ids[4]}),"remaining physical cards reused");
            settings.Close();yield return Frames(5);
            yield return Press(keyboard,Key.Space);
            yield return Until(()=>settled==2,"space initiates same throw entry");
            Require(releases==2 && deck.LastDrawnSlot==1,"space selected card draw");
            yield return Click(mouse,openSpace);
            Require(!hud.thrower.Busy,"one background click does not throw");
            yield return Click(mouse,openSpace);
            Require(hud.thrower.Busy,"background double-click throws");
            yield return Until(()=>settled==3,"background double-click settles");
            Require(releases==3 && deck.LastDrawnSlot==1,"background double-click throws the selected card");

            yield return Click(mouse,hud.tray.ScreenPoint(4));yield return Click(mouse,hud.tray.ScreenPoint(4));
            Require(hud.thrower.Busy && deck.SelectedSlot==1,"double-click on preview throws the selected card");
            yield return Until(()=>settled==4,"preview-position double-click settles");
            Require(releases==4 && deck.LastDrawnSlot==1,"preview card was never selected");
            Debug.Log("RUNE_HAND_PASS keyboard/global double-click/preview/locked order/modal/space/gear");

            settings.Open();
            settings.SetGain(0,0);
            Require(AudioListener.volume==0,"master zero");
            settings.SetGain(0,1);
            settings.SetGain(1,0);
            Require(hud.audioView.music.mute,"music zero");
            settings.SetGain(2,0);
            Require(hud.audioView.effects.mute,"effects zero");
            settings.SetGain(3,.5f);
            Require(mixer.GetFloat("SettingsUI",out float ui) && Mathf.Abs(ui+6.0206f)<.02f,"UI dB mapping");
            settings.SetGain(1,.35f); settings.SetGain(2,.75f);
            Require(!hud.audioView.music.mute && mixer.GetFloat("SettingsBGM",out float bgm) && Mathf.Abs(bgm-20*Mathf.Log10(.35f))<.02f,"independent BGM bus");
            panel.SelectTab(2);
            settings.StartRebind(3);
            yield return Press(keyboard,Key.Q);
            yield return Until(()=>settings.RebindingIndex<0,"key conflict callback",3);
            Require(settings.NoticeKey=="bindingConflict" && settings.Actions[3].bindings[0].overridePath==null,"conflict restores override");
            settings.StartRebind(3);
            yield return Press(keyboard,Key.L);
            yield return Until(()=>settings.RebindingIndex<0,"successful rebind",3);
            Require(settings.Actions[3].GetBindingDisplayString(0).Contains("L"),"L binding live");
            settings.StartRebind(4);
            yield return Press(keyboard,Key.Escape);
            yield return Until(()=>settings.RebindingIndex<0,"escape cancels rebind",3);
            Require(settings.IsOpen && settings.NoticeKey=="bindingCancelled","Escape does not dismiss panel");
            settings.Close();
            yield return new WaitForSecondsRealtime(.18f);
            yield return Press(keyboard,Key.L);
            Require(deck.SelectedSlot==0,"routed rebound action");
            settings.Open();
            settings.ResetBinding(3);
            Require(settings.Actions[3].bindings[0].overridePath==null,"single reset");
            settings.StartRebind(3);yield return Press(keyboard,Key.L);
            yield return Until(()=>settings.RebindingIndex<0,"prepare JSON",3);
            string stored=PlayerPrefs.GetString(key);
            Require(stored.Contains("Keyboard") && stored.Contains("bindings"),"prefs JSON");
            settings.ResetBindings();
            Require(settings.Actions.All(a=>a.bindings[0].overridePath==null),"reset bindings");
            Debug.Log("RUNE_SETTINGS_AUDIO_KEYS_PASS gain/mute/conflict/apply/cancel/selected/reset");

            panel.SelectTab(2);
            foreach(var language in new[]{"zh","ja","en"})
            {
                settings.SelectLanguage(language);
                yield return new WaitForSecondsRealtime(.17f);
                var labels=panel.GetComponentsInChildren<TMP_Text>().Where(t=>t.gameObject.activeInHierarchy).ToArray();
                Require(labels.Any(t=>t.text==GameText.Get("settings")) && hud.actionText.text==GameText.Get("retry"),"live localization "+language);
                foreach(var text in labels)
                {
                    text.ForceMeshUpdate();
                    var characters=text.textInfo.characterInfo.Take(text.textInfo.characterCount);
                    Require(characters.All(c=>c.character!='\u25A1'),"missing glyph in "+text.text);
                }
                yield return new WaitForEndOfFrame();
                Capture("Settings-"+language);
            }
            Debug.Log("RUNE_SETTINGS_LOCALE_PASS 1920x1080 zh/ja/en");
        }
        finally
        {
            if(!string.IsNullOrEmpty(before))PlayerPrefs.SetString(key,before);else PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
            InputSystem.RemoveDevice(keyboard);InputSystem.RemoveDevice(mouse);
            InputSystem.settings.backgroundBehavior = backgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode = editorBehavior;
        }
    }
}