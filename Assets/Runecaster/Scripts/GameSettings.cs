using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using System.Runtime.InteropServices;
using System.Text;
#endif

public sealed class GameSettings : MonoBehaviour
{
    const string PrefsKey = "Runecaster.Settings";
    public static GameSettings Current { get; private set; }
    public static bool BlocksBattleInput => (SceneFlow.Current && SceneFlow.Current.IsLeaving) ||
        (Current && (Current.IsOpen || Current.ReturnPending || Current.blockThroughFrame >= Time.frameCount));

    static bool restoredDisplay;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void BeginSession() => restoredDisplay = false;

    [Serializable]
    sealed class Preferences
    {
        public int version = 1, width, height, mode;
        public float master = 1, music = 1, effects = 1, ui = 1;
        public string language, bindings;
    }

    public readonly struct Display
    {
        public readonly int Width, Height;
        public readonly FullScreenMode Mode;
        public Display(int width, int height, FullScreenMode mode) { Width=width; Height=height; Mode=mode; }
    }

    public bool IsOpen { get; private set; }
    public bool DisplayPending { get; private set; }
    public bool DisplayReady { get; private set; }
    public bool ReturnPending { get; private set; }
    public float DisplaySeconds => DisplayReady ? Mathf.Max(0, confirmationUntil - Time.unscaledTime) : 0;
    public Display CurrentDisplay => ActualDisplay();
    public int RebindingIndex { get; private set; } = -1;
    public string NoticeKey { get; private set; }
    public string NoticeDetail { get; private set; }
    public event Action Changed;
    public event Action LanguageChanged;
    public Display ConfirmedDisplay => new(preferences.width,preferences.height,(FullScreenMode)preferences.mode);
    public IReadOnlyList<InputAction> Actions => actions;

    static readonly string[] ActionNames = {"Select left","Select Center","Select Right","SelectCard1","SelectCard2","SelectCard3","Throw"};
    static readonly string[] MixerParameters = {"SettingsMaster","SettingsBGM","SettingsSFX","SettingsUI"};
    Preferences preferences;
    Display rollback, requested, lastObserved;
    float confirmationUntil, previewStarted, observedSince;
    float saveAfter;
    bool dirty;
    int blockThroughFrame = -1;
    Action<bool, bool> muteAudio;
    AudioClip uiClick;
    InputActionAsset input;
    InputAction[] actions;
    InputActionRebindingExtensions.RebindingOperation rebind;
    AudioMixer mixer;
    AudioSource uiSound;

    public void Initialize(InputActionAsset bindings, AudioMixer output, AudioClip click, Action<bool, bool> muteSceneAudio)
    {
        Current=this;
        input=bindings;
        mixer=output;
        uiClick=click;
        muteAudio=muteSceneAudio;
        var map=input.FindActionMap("Battle",true);
        actions=ActionNames.Select(name=>map.FindAction(name,true)).ToArray();
        preferences=Load();
        if(!string.IsNullOrEmpty(preferences.bindings))
        {
            try { input.LoadBindingOverridesFromJson(preferences.bindings); }
            catch(ArgumentException) { input.RemoveAllBindingOverrides(); preferences.bindings=null; }
        }
        else input.RemoveAllBindingOverrides();
        GameText.Language=preferences.language;
        Display saved = ConfirmedDisplay;
        if (saved.Mode == FullScreenMode.FullScreenWindow && saved.Width > 0)
        {
            saved = Resolutions(FullScreenMode.FullScreenWindow)[0];
            RememberDisplay(saved);
        }
        bool supported = IsSupported(saved);
        if (!supported)
        {
            saved = SafeWindow();
            RememberDisplay(saved);
        }
        if (!restoredDisplay)
        {
            restoredDisplay = true;
#if !UNITY_EDITOR
            if (!SameDisplay(ActualDisplay(), saved)) ApplyDisplay(saved);
#endif
        }
        uiSound=gameObject.AddComponent<AudioSource>();
        uiSound.playOnAwake=false;
        uiSound.outputAudioMixerGroup=mixer.FindMatchingGroups("Master/UI").FirstOrDefault();
        ApplyAudio();
    }

    static Preferences Load()
    {
        Preferences data=null;
        bool migrate = !PlayerPrefs.HasKey(PrefsKey);
        try
        {
            data = JsonUtility.FromJson<Preferences>(migrate ? ReadLegacyPreference() : PlayerPrefs.GetString(PrefsKey));
            if (migrate && data != null && data.version == 1)
            {
                PlayerPrefs.SetString(PrefsKey, JsonUtility.ToJson(data));
                PlayerPrefs.Save();
            }
        }
        catch (ArgumentException) { }
        catch (PlayerPrefsException) { }
        if(data==null || data.version!=1)data=new Preferences();
        data.master=SafeGain(data.master); data.music=SafeGain(data.music);
        data.effects=SafeGain(data.effects); data.ui=SafeGain(data.ui);
        if (data.language!="zh" && data.language!="ja" && data.language!="en")
            data.language=DefaultLanguage();
        return data;
    }

    static string ReadLegacyPreference()
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        if (Application.companyName != "DefaultCompany" || Application.productName != MainMenu.Brand) return "";
        const string oldPath =
#if UNITY_EDITOR_WIN
            @"Software\Unity\UnityEditor\DefaultCompany\Runecaster";
#else
            @"Software\DefaultCompany\Runecaster";
#endif
        var currentUser = new IntPtr(unchecked((int)0x80000001));
        if (RegOpenKeyExW(currentUser, oldPath, 0, 1, out var key) != 0) return "";
        try
        {
            var name = new StringBuilder(16384);
            for (uint index = 0; ; index++)
            {
                uint capacity = (uint)name.Capacity;
                if (RegEnumValueW(key, index, name, ref capacity, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero) != 0)
                    break;
                string value = name.ToString();
                if (!value.Equals(PrefsKey, StringComparison.OrdinalIgnoreCase) &&
                    !value.StartsWith(PrefsKey + "_h", StringComparison.OrdinalIgnoreCase)) continue;
                const uint stringOrBytes = 0x02 | 0x08;
                uint length = 0;
                if (RegGetValueW(key, null, value, stringOrBytes, out _, null, ref length) != 0 || length > 1024 * 1024)
                    break;
                var bytes = new byte[length];
                if (RegGetValueW(key, null, value, stringOrBytes, out uint kind, bytes, ref length) == 0)
                    return (kind == 1 ? Encoding.Unicode : Encoding.UTF8).GetString(bytes, 0, (int)length).TrimEnd('\0', '\uFEFF');
            }
        }
        finally { RegCloseKey(key); }
#endif
        return "";
    }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    static extern int RegOpenKeyExW(IntPtr root, string path, uint options, uint access, out IntPtr result);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    static extern int RegEnumValueW(IntPtr key, uint index, StringBuilder name, ref uint length, IntPtr reserved,
        IntPtr kind, IntPtr data, IntPtr size);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    static extern int RegGetValueW(IntPtr key, string subkey, string value, uint flags, out uint kind, byte[] data, ref uint size);
    [DllImport("advapi32.dll", ExactSpelling = true)]
    static extern int RegCloseKey(IntPtr key);
#endif

    static float SafeGain(float value) => float.IsNaN(value) ? 1 : Mathf.Clamp01(value);

    void Save()
    {
        dirty=false;
        try
        {
            PlayerPrefs.SetString(PrefsKey,JsonUtility.ToJson(preferences));
            PlayerPrefs.Save();
        }
        catch(PlayerPrefsException)
        {
            NoticeKey="saveFailed";
            NoticeDetail=null;
        }
    }

    void Update()
    {
        if(dirty && Time.unscaledTime>=saveAfter)Save();
        if (DisplayPending) TrackDisplayPreview();
        if (blockThroughFrame >= Time.frameCount || rebind != null ||
            Keyboard.current?.escapeKey.wasPressedThisFrame != true ||
            (SceneFlow.Current && SceneFlow.Current.IsLeaving)) return;

        if (ReturnPending) CancelReturn();
        else if (DisplayPending) RevertDisplay();
        else if (IsOpen) Close();
        else if (gameObject.scene.name == SceneFlow.Battle) RequestReturn();
    }

    void OnDestroy()
    {
        CancelRebind();
        if(dirty)Save();
        if(DisplayPending) ApplyDisplay(rollback);
        if(Current==this) Current=null;
    }

    public void Open()
    {
        if(IsOpen)return;
        IsOpen=true;
        SetNotice(null);
        Feedback();
        Changed?.Invoke();
    }

    public void Close()
    {
        if(!IsOpen)return;
        CancelRebind();
        if(DisplayPending) RevertDisplay();
        ReturnPending=false;
        IsOpen=false;
        if(dirty)Save();
        blockThroughFrame=Time.frameCount+1;
        Feedback();
        Changed?.Invoke();
    }

    public void Feedback()
    {
        if(uiSound && preferences.ui>0 && uiClick) uiSound.PlayOneShot(uiClick,.50f);
    }

    public float Gain(int channel) => channel switch {0=>preferences.master,1=>preferences.music,2=>preferences.effects,_=>preferences.ui};

    public void SetGain(int channel,float value)
    {
        value=SafeGain(value);
        switch(channel)
        {
            case 0: preferences.master=value; break;
            case 1: preferences.music=value; break;
            case 2: preferences.effects=value; break;
            case 3: preferences.ui=value; break;
        }
        ApplyAudio();
        dirty=true;
        saveAfter=Time.unscaledTime+.25f;
    }

    void ApplyAudio()
    {
        for (int i=0;i<MixerParameters.Length;i++)
        {
            float value=Gain(i);
            mixer.SetFloat(MixerParameters[i],value<=0 ? -80 : Mathf.Max(-80,20*Mathf.Log10(value)));
        }
        AudioListener.volume=preferences.master==0 ? 0 : 1;
        if(uiSound)uiSound.mute=preferences.ui==0;
        muteAudio?.Invoke(preferences.music==0,preferences.effects==0);
    }

    public void SelectLanguage(string language)
    {
        if(language!="zh" && language!="ja" && language!="en" || language==preferences.language)return;
        preferences.language=language;
        GameText.Language=language;
        Save();
        LanguageChanged?.Invoke();
        Changed?.Invoke();
    }

    static Display ActualDisplay() => new(Screen.width,Screen.height,Screen.fullScreenMode);

    public static IReadOnlyList<Display> Resolutions(FullScreenMode mode)
    {
        var monitor = Screen.mainWindowDisplayInfo;
        int width = monitor.width > 0 ? monitor.width : Screen.currentResolution.width;
        int height = monitor.height > 0 ? monitor.height : Screen.currentResolution.height;
        if (mode == FullScreenMode.FullScreenWindow)
            return new[] { new Display(width, height, mode) };

        var sizes = Screen.resolutions.Select(r => (r.width, r.height)).Distinct().ToList();
        if (mode == FullScreenMode.ExclusiveFullScreen)
            return sizes.OrderBy(r => Mathf.Abs((float)r.width / r.height - 16f / 9f) > .025f)
                .ThenBy(r => r.width).ThenBy(r => r.height).Select(r => new Display(r.width, r.height, mode)).ToArray();

        int workWidth = Mathf.Max(1, (monitor.workArea.width > 0 ? monitor.workArea.width : width) - 24);
        int workHeight = Mathf.Max(1, (monitor.workArea.height > 0 ? monitor.workArea.height : height) - 56);
        foreach (var size in new[] { (1280,720), (1600,900), (1920,1080), (2560,1440), (3840,2160) })
            if (!sizes.Contains(size)) sizes.Add(size);
        var windows = sizes.Where(r => r.width <= workWidth && r.height <= workHeight &&
                Mathf.Abs((float)r.width / r.height - 16f / 9f) <= .025f)
            .OrderBy(r => r.width).Select(r => new Display(r.width, r.height, mode)).ToArray();
        if (windows.Length > 0) return windows;
        int safeHeight = Mathf.Min(workHeight, Mathf.FloorToInt(workWidth * (9f / 16f)));
        return new[] { new Display(Mathf.Max(1, safeHeight * 16 / 9), Mathf.Max(1, safeHeight), mode) };
    }

    static bool IsSupported(Display value) =>
        (value.Mode==FullScreenMode.ExclusiveFullScreen || value.Mode==FullScreenMode.FullScreenWindow || value.Mode==FullScreenMode.Windowed)
        && Resolutions(value.Mode).Any(r=>r.Width==value.Width && r.Height==value.Height);

    static bool SameDisplay(Display a, Display b) => a.Mode == b.Mode && a.Width == b.Width && a.Height == b.Height;

    static Display SafeWindow() => Nearest(Resolutions(FullScreenMode.Windowed), 1920, 1080);

    static void ApplyDisplay(Display value) => Screen.SetResolution(value.Width,value.Height,value.Mode);

    void RememberDisplay(Display value)
    {
        preferences.width=value.Width;
        preferences.height=value.Height;
        preferences.mode=(int)value.Mode;
    }

    public void PreviewDisplay(Display value)
    {
        if(DisplayPending || !IsSupported(value))return;
        rollback=ActualDisplay();
        requested=value;
        lastObserved=rollback;
        previewStarted=observedSince=Time.unscaledTime;
        DisplayPending=true;
        DisplayReady=false;
        ApplyDisplay(value);
        Changed?.Invoke();
    }

    void TrackDisplayPreview()
    {
        float now = Time.unscaledTime;
        if (DisplayReady)
        {
            if (now >= confirmationUntil) RevertDisplay();
            return;
        }

        Display actual = ActualDisplay();
        if (!SameDisplay(actual, lastObserved))
        {
            lastObserved = actual;
            observedSince = now;
        }
        if (actual.Mode == requested.Mode && now - observedSince >= .18f &&
            (SameDisplay(actual, requested) || !SameDisplay(actual, rollback) || now - previewStarted >= 1))
        {
            DisplayReady = true;
            confirmationUntil = now + 15;
            Changed?.Invoke();
        }
        else if (now - previewStarted >= 3) RevertDisplay();
    }

    public void ConfirmDisplay()
    {
        if(!DisplayPending || !DisplayReady)return;
        DisplayPending=false;
        DisplayReady=false;
        RememberDisplay(ActualDisplay());
        Save();
        Changed?.Invoke();
    }

    public void RevertDisplay()
    {
        if(!DisplayPending)return;
        DisplayPending=false;
        DisplayReady=false;
        ApplyDisplay(rollback);
        SetNotice("displayReverted");
        Changed?.Invoke();
    }

    public void RequestReturn()
    {
        CancelRebind();
        ReturnPending = true;
        if (!IsOpen) Feedback();
        Changed?.Invoke();
    }

    public void CancelReturn()
    {
        ReturnPending = false;
        Changed?.Invoke();
    }

    public void ConfirmReturn()
    {
        if (!ReturnPending) return;
        if (IsOpen) Close();
        SceneFlow.Current.Go(SceneFlow.Menu);
    }

    public void StartRebind(int index)
    {
        CancelRebind();
        var action=actions[index];
        bool enabled=action.enabled;
        var old=action.bindings[0];
        action.Disable();
        blockThroughFrame=Time.frameCount+1;
        RebindingIndex=index;
        SetNotice("pressKey");
        rebind=action.PerformInteractiveRebinding(0)
            .WithExpectedControlType<KeyControl>()
            .WithControlsHavingToMatchPath("<Keyboard>/*")
            .WithCancelingThrough("<Keyboard>/escape")
            .OnMatchWaitForAnother(.04f)
            .OnCancel(op=>Finish(op,"bindingCancelled"))
            .OnComplete(op=>
            {
                int conflict=Array.FindIndex(actions,other=>other!=action &&
                    InputControlPath.Matches(other.bindings[0].effectivePath,op.selectedControl));
                if(conflict>=0)
                {
                    action.RemoveBindingOverride(0);
                    if(old.hasOverrides) action.ApplyBindingOverride(0,old);
                    Finish(op,"bindingConflict",GameText.Get("action"+conflict));
                }
                else
                {
                    SaveBindings();
                    Finish(op,"bindingSaved");
                }
            });
        rebind.Start();
        Changed?.Invoke();

        void Finish(InputActionRebindingExtensions.RebindingOperation operation,string notice,string detail=null)
        {
            rebind=null;
            operation.Dispose();
            RebindingIndex=-1;
            if(enabled)action.Enable();
            blockThroughFrame=Time.frameCount+1;
            SetNotice(notice,detail);
            Changed?.Invoke();
        }
    }

    public void CancelRebind()
    {
        if(rebind!=null)rebind.Cancel();
    }

    public void ResetBinding(int index)
    {
        var action=actions[index];
        var path=action.bindings[0].path;
        int conflict=Array.FindIndex(actions,other=>other!=action &&
            string.Equals(other.bindings[0].effectivePath,path,StringComparison.OrdinalIgnoreCase));
        if(conflict>=0)
        {
            SetNotice("bindingConflict",GameText.Get("action"+conflict));
        }
        else
        {
            action.RemoveBindingOverride(0);
            SaveBindings();
            SetNotice("bindingSaved");
        }
        Changed?.Invoke();
    }

    public void ResetBindings()
    {
        CancelRebind();
        input.RemoveAllBindingOverrides();
        SaveBindings();
        SetNotice("bindingSaved");
        Changed?.Invoke();
    }

    void SaveBindings() { preferences.bindings=input.SaveBindingOverridesAsJson(); Save(); }

    public void ResetAll()
    {
        var display=ConfirmedDisplay;
        CancelRebind();
        input.RemoveAllBindingOverrides();
        preferences=new Preferences { language=DefaultLanguage(),width=display.Width,height=display.Height,mode=(int)display.Mode };
        GameText.Language=preferences.language;
        ApplyAudio();
        SetNotice("defaultsRestored");
        Save();
        LanguageChanged?.Invoke();
        var safe = SafeWindow();
        if (!SameDisplay(safe, display)) PreviewDisplay(safe);
        Changed?.Invoke();
    }

    static string DefaultLanguage() => Application.systemLanguage switch {
        SystemLanguage.Chinese or SystemLanguage.ChineseSimplified => "zh",
        SystemLanguage.Japanese => "ja", _ => "en"
    };

    public static Display Nearest(IReadOnlyList<Display> choices,int width,int height) =>
        choices.OrderBy(r=>Mathf.Abs(width-r.Width)+Mathf.Abs(height-r.Height)).First();

    public void SetNotice(string key,string detail=null) { NoticeKey=key; NoticeDetail=detail; }
}