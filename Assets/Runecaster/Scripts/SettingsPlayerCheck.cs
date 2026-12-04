#if DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed class SettingsPlayerCheck : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void StartIfRequested()
    {
        string[] args=Environment.GetCommandLineArgs();
        bool set=args.Contains("-settings-check-write");
        bool read=args.Contains("-settings-check-read");
        bool flow = args.Contains("-settings-check-flow");
        if(set || read || flow)
        {
            Application.runInBackground = true;
            var runner=new GameObject("Settings player verification").AddComponent<SettingsPlayerCheck>();
            runner.StartCoroutine(flow ? runner.CheckFlow() : runner.Run(set));
        }
    }

    static IEnumerator Until(Func<bool> done,string description,float timeout=8)
    {
        float end=Time.realtimeSinceStartup+timeout;
        while(!done())
        {
            if(Time.realtimeSinceStartup>end)throw new InvalidOperationException("WINDOWS_SETTINGS_FAIL "+description);
            yield return null;
        }
    }

    static void Check(bool result,string context)
    {
        if(!result)throw new InvalidOperationException("WINDOWS_SETTINGS_FAIL "+context);
    }

    IEnumerator Run(bool write)
    {
        DontDestroyOnLoad(gameObject);
        var guard=StartCoroutine(FailIfStalled());
        yield return Until(()=>GameSettings.Current!=null,"settings ready");
        yield return null;
        var menu = FindAnyObjectByType<MainMenu>();
        Check(menu && menu.StartButton, "boots in the main menu");
        menu.StartButton.onClick.Invoke();
        yield return Until(() => FindAnyObjectByType<BattleHud>(), "async battle load");
        yield return null;
        var settings=GameSettings.Current;
        var hud=settings.GetComponent<BattleHud>();
        Check(hud.thrower.BattleStarted && !hud.overlay.activeSelf, "automatic battle start");
        var panel=settings.GetComponent<SettingsPanelView>();
        var key=Keyboard.current;
        if(write)
        {
            var baseDisplay=GameSettings.Nearest(GameSettings.Resolutions(FullScreenMode.Windowed),1600,900);
            var small=GameSettings.Nearest(GameSettings.Resolutions(FullScreenMode.Windowed),1280,720);
            Check(baseDisplay.Width!=small.Width,"test machine offers 1600 and 1280");
            settings.Open();
            var borderless=GameSettings.Nearest(GameSettings.Resolutions(FullScreenMode.FullScreenWindow),1920,1080);
            settings.PreviewDisplay(borderless);
            yield return Until(()=>Screen.fullScreenMode==FullScreenMode.FullScreenWindow,"borderless mode");
            yield return Until(()=>settings.DisplayReady,"stable native display");
            settings.ConfirmDisplay();
            Debug.Log($"WINDOWS_SETTINGS_BORDERLESS {Screen.width}x{Screen.height}");
            var full=GameSettings.Resolutions(FullScreenMode.ExclusiveFullScreen);
            if(full.Count>0)
            {
                var exclusive=GameSettings.Nearest(full,1920,1080);
                settings.PreviewDisplay(exclusive);
                yield return Until(()=>Screen.fullScreenMode==FullScreenMode.ExclusiveFullScreen,"exclusive fullscreen");
                yield return Until(()=>settings.DisplayReady,"stable exclusive display");
                settings.ConfirmDisplay();
                Debug.Log($"WINDOWS_SETTINGS_EXCLUSIVE {Screen.width}x{Screen.height}");
            }

            settings.PreviewDisplay(baseDisplay);
            yield return Until(()=>Screen.width==baseDisplay.Width && Screen.height==baseDisplay.Height && Screen.fullScreenMode==FullScreenMode.Windowed,"window size and mode");
            yield return Until(()=>settings.DisplayReady,"stable window display");
            settings.ConfirmDisplay();
            settings.PreviewDisplay(small);
            yield return Until(()=>Screen.width==small.Width && Screen.height==small.Height && Screen.fullScreenMode==FullScreenMode.Windowed,"temporary mode");
            yield return Until(()=>settings.DisplayReady,"temporary mode ready");
            Check(settings.DisplaySeconds > 14 && settings.DisplaySeconds <= 15, "15-second confirmation starts when resolution is ready");
            yield return Until(()=>!settings.DisplayPending && Screen.width==baseDisplay.Width && Screen.height==baseDisplay.Height,"automatic rollback",19);
            Debug.Log($"WINDOWS_SETTINGS_ROLLBACK {Screen.width}x{Screen.height}");
            settings.SetGain(0,.65f);settings.SetGain(1,.38f);settings.SetGain(2,.72f);settings.SetGain(3,.50f);
            settings.SelectLanguage("ja");
            settings.Actions[3].ApplyBindingOverride(0,"<Keyboard>/l");
            // Store the actual override through the same settings serializer.
            var save=typeof(GameSettings).GetMethod("SaveBindings",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
            save.Invoke(settings,null);
            Check(Mathf.Approximately(settings.Gain(1),.38f),"first-run gain");
        }
        else
        {
            var expected=settings.ConfirmedDisplay;
            yield return Until(()=>Screen.width==expected.Width && Screen.height==expected.Height && Screen.fullScreenMode==FullScreenMode.Windowed,"restored actual display");
            Check(expected.Width==1600 && expected.Height==900 && GameText.Language=="ja","restarted preferences");
            Check(Mathf.Approximately(settings.Gain(0),.65f) && Mathf.Approximately(settings.Gain(1),.38f) &&
                Mathf.Approximately(settings.Gain(2),.72f) && Mathf.Approximately(settings.Gain(3),.50f),"stored independent volume");
            Check(settings.Actions[3].bindings[0].overridePath=="<Keyboard>/l","stored binding override");
            var mixer=hud.audioView.musicBus.audioMixer;
            Check(mixer.GetFloat("SettingsBGM",out float bgm) && Mathf.Abs(bgm-20*Mathf.Log10(.38f))<.02f,"restored BGM mixer value");
            // Reload the battle scene exactly as Retry does and inspect the new manager.
            var old=settings;
            UnityEngine.SceneManagement.SceneManager.LoadScene(old.gameObject.scene.buildIndex);
            yield return Until(()=>GameSettings.Current && GameSettings.Current!=old,"settings recreated across scene reload");
            settings=GameSettings.Current;hud=settings.GetComponent<BattleHud>();panel=settings.GetComponent<SettingsPanelView>();
            Check(GameText.Language=="ja" && settings.Actions[3].bindings[0].overridePath=="<Keyboard>/l","reload language and override");
            Check(FindObjectsByType<GameSettings>().Length==1,"one settings manager");
            settings.Open();
            panel.SelectTab(2);
            string[] args=Environment.GetCommandLineArgs();
            int arg=Array.IndexOf(args,"-settings-check-output");
            string output=arg>=0 && arg+1<args.Length ? args[arg+1] : Application.persistentDataPath;
            Directory.CreateDirectory(output);
            foreach(string language in new[]{"zh","ja","en"})
            {
                settings.SelectLanguage(language);
                yield return new WaitForSecondsRealtime(.25f);
                yield return new WaitForEndOfFrame();
                var labels=panel.GetComponentsInChildren<TMP_Text>().Where(t=>t.gameObject.activeInHierarchy).ToArray();
                Check(labels.Any(t=>t.text==GameText.Get("settings") && t.textInfo.characterCount>0),"localized title is drawn");
                Check(!labels.Any(t=>t.textInfo.characterInfo.Take(t.textInfo.characterCount).Any(c=>c.character=='\u25A1')),"font missing character "+language);
                ScreenCapture.CaptureScreenshot(Path.Combine(output,"WindowsSettings-"+language+".png"));
                yield return new WaitForSecondsRealtime(.33f);
            }
        }
        StopCoroutine(guard);
        Debug.Log("WINDOWS_SETTINGS_PASS "+(write?"write":"read"));
        Application.Quit();
    }

    IEnumerator CheckFlow()
    {
        var guard = StartCoroutine(FailIfStalled());
        DontDestroyOnLoad(gameObject);
        yield return Until(() => FindAnyObjectByType<MainMenu>()?.StartButton != null, "menu initialized");
        var menu = FindAnyObjectByType<MainMenu>();
        var start = menu.StartButton;
        Check(menu.gameObject.scene.buildIndex == 0 && !FindAnyObjectByType<BattleResolver>() &&
            !FindAnyObjectByType<RuneQueue>() && !FindAnyObjectByType<CombatAudioController>(), "menu contains only presentation");
        Check(FindObjectsByType<UnityEngine.EventSystems.EventSystem>().Length == 1 &&
            FindObjectsByType<GameSettings>().Length == 1, "single menu settings and EventSystem");
        var settings = GameSettings.Current;
        settings.Open();
        var hd = GameSettings.Nearest(GameSettings.Resolutions(FullScreenMode.Windowed), 1920, 1080);
        settings.PreviewDisplay(hd);
        yield return Until(() => settings.DisplayReady, "menu resolution confirmed");
        settings.ConfirmDisplay();
        settings.SetGain(2, .68f);
        settings.Close();

        foreach (string language in new[] { "zh", "ja", "en" })
        {
            settings.SelectLanguage(language);
            Check(start.GetComponentInParent<RectTransform>().parent.GetComponentsInChildren<TMP_Text>()
                .Any(t => t.text == GameText.Get("startGame")), "menu translation " + language);
        }
        string[] args = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(args, "-settings-check-output");
        string output = index >= 0 ? args[index + 1] : Application.persistentDataPath;
        Directory.CreateDirectory(output);
        yield return new WaitForSecondsRealtime(.75f);
        yield return new WaitForEndOfFrame();
        var shot = ScreenCapture.CaptureScreenshotAsTexture();
        File.WriteAllBytes(Path.Combine(output, "Ruinweaver-MainMenu.png"), shot.EncodeToPNG());
        Destroy(shot);
        Debug.Log($"RUINWEAVER_MENU_FRAME {Screen.width}x{Screen.height}");
        yield return VerifyLetterbox(hd);

        menu.StartButton.onClick.Invoke();
        yield return Until(() => FindAnyObjectByType<BattleHud>()?.thrower.BattleStarted == true, "start button loads battle directly");
        var hud = FindAnyObjectByType<BattleHud>();
        Check(!hud.overlay.activeSelf && hud.tray.queue.GetPreview().Count == 5 &&
            hud.resolver.Enemies.All(e => e.GetComponentInChildren<RuneRail>().Entries.Count == 4), "automatic initialization");
        Check(GameText.Language == "en" && Mathf.Approximately(GameSettings.Current.Gain(2), .68f) &&
            GameSettings.Current.ConfirmedDisplay.Width == hd.Width, "menu preferences applied in battle");
        yield return VerifyLetterbox(hd);

        var enemies = hud.resolver.Enemies;
        enemies[0].TakeDamage(48);
        enemies[2].TakeDamage(48);
        enemies[1].TakeDamage(47);
        var queue = (System.Collections.Generic.Queue<RuneData>)Field(hud.tray.queue, "queue");
        var types = (RuneData[])Field(hud.tray.queue, "runeTypes");
        var crack = types.First(r => r.Type == RuneType.Crack);
        void Seed(bool matched)
        {
            queue.Clear();
            foreach (var rune in Enumerable.Repeat(crack, 9)) queue.Enqueue(rune);
            FindAnyObjectByType<RuneHandView>().RefreshCard();
            var rail = hud.resolver.Enemies[1].GetComponentInChildren<RuneRail>();
            rail.ClearRail();
            var entries = (System.Collections.Generic.List<RuneRailEntry>)Field(rail, "entries");
            for (int i = 0; i < 2; i++)
            {
                RuneData rune = matched ? crack : types.First(r => r.Type == (i == 0 ? RuneType.Seal : RuneType.Resonance));
                var card = Instantiate(rune.CardPrefab, rail.transform);
                card.transform.localPosition = rail.GetSlotLocalPosition(i, 2);
                entries.Add(new RuneRailEntry(rune, card));
            }
        }
        Seed(true);
        Check(hud.thrower.RequestThrow(), "throw after automatic start");
        yield return Until(() => hud.overlay.activeSelf, "victory result");
        Check(hud.resolver.GetBattleResult() == BattleResult.Victory, "victory resolves actual hit");
        var oldHud = hud;
        hud.action.onClick.Invoke();
        yield return Until(() => !oldHud && FindAnyObjectByType<BattleHud>()?.thrower.BattleStarted == true, "retry loads another battle");
        hud = FindAnyObjectByType<BattleHud>();
        Check(hud.resolver.Player.CurrentHP == 48 && GameText.Language == "en" &&
            Mathf.Approximately(GameSettings.Current.Gain(2), .68f) &&
            FindObjectsByType<CombatAudioController>().Length == 1, "retry keeps preferences and resets battle");

        queue = (System.Collections.Generic.Queue<RuneData>)Field(hud.tray.queue, "queue");
        Seed(false);
        hud.resolver.Player.TakeDamage(47);
        var attacker = hud.resolver.Enemies[0].GetComponent<EnemyIntentController>();
        Check(attacker.CurrentIntent.Type == EnemyActionType.AttackPlayer, "left guardian starts with attack");
        attacker.GetType().GetField("remainingThrows", Private).SetValue(attacker, 1);
        Check(hud.thrower.RequestThrow(), "throw before defeat");
        yield return Until(() => hud.overlay.activeSelf, "defeat result");
        Check(hud.resolver.GetBattleResult() == BattleResult.Defeat, "defeat resolves actual attack");
        hud.returnButton.onClick.Invoke();
        yield return Until(() => FindAnyObjectByType<MainMenu>()?.StartButton != null, "result back to menu");
        Check(!FindAnyObjectByType<CombatAudioController>() && FindObjectsByType<GameSettings>().Length == 1,
            "previous battle audio and settings unloaded");

        FindAnyObjectByType<MainMenu>().StartButton.onClick.Invoke();
        yield return Until(() => FindAnyObjectByType<BattleHud>()?.thrower.BattleStarted == true, "second battle");
        settings = GameSettings.Current;
        settings.Open();
        settings.SelectLanguage("ja");
        settings.RequestReturn();
        Check(settings.ReturnPending && GameSettings.BlocksBattleInput, "confirm return modal");
        settings.CancelReturn();
        Check(!settings.ReturnPending && settings.IsOpen && !SceneFlow.Current.IsLeaving, "cancel return stays in battle");
        settings.RequestReturn();
        settings.ConfirmReturn();
        yield return Until(() => FindAnyObjectByType<MainMenu>()?.StartButton != null, "confirmed return menu");
        Check(GameText.Language == "ja" && FindObjectsByType<GameSettings>().Length == 1 &&
            FindObjectsByType<UnityEngine.EventSystems.EventSystem>().Length == 1 &&
            !FindAnyObjectByType<CombatAudioController>() && FindAnyObjectByType<MainMenu>().ambience.isPlaying,
            "shared settings and menu ambience after repeated changes");
        StopCoroutine(guard);
        Debug.Log("RUINWEAVER_FLOW_PASS menu/three locales/automatic start/victory/retry/defeat/settings return/no audio overlap/quit");
        FindAnyObjectByType<MainMenu>().QuitButton.onClick.Invoke();
    }

    static IEnumerator VerifyLetterbox(GameSettings.Display restore)
    {
        Screen.SetResolution(1280, 800, FullScreenMode.Windowed);
        yield return Until(() => Screen.width == 1280 && Screen.height == 800 &&
            Mathf.Abs(SceneFlow.Current.Lens.rect.height - .9f) < .005f, "16:10 window letterboxes the scene");
        Check(Mathf.Approximately(SceneFlow.Current.Lens.aspect, 16f / 9f), "camera preserves 16:9 framing");
        var settings = GameSettings.Current;
        settings.Open();
        settings.PreviewDisplay(restore);
        yield return Until(() => settings.DisplayReady, "restore 16:9 window");
        settings.ConfirmDisplay();
        settings.Close();
        yield return Until(() => !GameSettings.BlocksBattleInput, "input returns after settings close");
        Debug.Log("RUINWEAVER_LETTERBOX " + SceneFlow.Current.gameObject.scene.name + " 1280x800 -> 1280x720 viewport");
    }

    const System.Reflection.BindingFlags Private = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
    static object Field(object target, string name) => target.GetType().GetField(name, Private).GetValue(target);

    static IEnumerator FailIfStalled()
    {
        yield return new WaitForSecondsRealtime(52);
        Debug.LogError("WINDOWS_SETTINGS_FAIL validation timed out");
        Application.Quit(3);
    }
}
#endif