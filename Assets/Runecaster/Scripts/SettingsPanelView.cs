using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed class SettingsPanelView : MonoBehaviour
{
    public Button OpenButton { get; private set; }
    public int CurrentTab { get; private set; }
    static readonly Color Gold=new(.82f,.65f,.38f,1), Ink=new(.052f,.087f,.098f,.98f);
    static readonly Color Edge=new(.42f,.35f,.22f,1), Paper=new(.94f,.90f,.80f,1);
    static readonly Color Muted=new(.67f,.74f,.74f,1), Jade=new(.22f,.72f,.72f,1);
    static readonly Color Soft=new(.105f,.157f,.168f,1);
    static readonly string[] Tabs={"graphics","audio","controls","language"};
    static readonly string[] Channels={"master","music","effects","ui"};
    static readonly FullScreenMode[] Modes={FullScreenMode.ExclusiveFullScreen,FullScreenMode.FullScreenWindow,FullScreenMode.Windowed};
    static readonly string[] ModeNames={"exclusive","borderless","windowed"};
    GameSettings settings;
    RectTransform shield, frame, content, confirm, tooltip;
    CanvasGroup group;
    TMP_Text heading, status, confirmTitle, seconds, tipTitle, tipBody;
    RectTransform footer, navigation;
    BattleHud hud;
    GameSettings.Display staged;
    bool stagedValid, wasPending;
    float buttonPulse;
    int previousSecond=-1;
    string previousTip;

    public void Initialize(GameSettings gameSettings, RectTransform root, BattleHud battleHud = null)
    {
        hud=battleHud;
        settings=gameSettings;

        if (hud) CreateGear(root);
         shield=Box(root,"Settings modal",0,0,0,0,Vector2.zero,new Color(.018f,.026f,.034f,.76f),true);
        Stretch(shield,0);
        group=shield.gameObject.AddComponent<CanvasGroup>();
        frame=Box(shield,"Sanctuary frame",1092,712,0,0,new Vector2(.5f,.5f),Ink,true);
        frame.pivot=new Vector2(.5f,.5f);
        Outline(frame,Edge);
        Box(frame,"Top inlay",1092,3,0,0,new Vector2(0,1),Gold);
        Box(frame,"Vertical inlay",1,486,250,-118,new Vector2(0,1),Edge);
        Box(frame,"Header rule",1028,1,32,-108,new Vector2(0,1),Edge);
        Box(frame,"Footer rule",1028,1,32,-614,new Vector2(0,1),Edge);
        heading=Label(frame,"",800,73,43,-16,37,Paper);
        var close=Box(frame,"Close",56,42,1005,-34,new Vector2(0,1),Soft,true);
        Label(close,"×",56,42,0,0,29,Gold,TextAlignmentOptions.Center);
        Clickable(close,settings.Close);
        navigation=Box(frame,"Pages",218,450,24,-124,new Vector2(0,1),Color.clear);
        footer=Box(frame,"Footer",1020,68,32,-628,new Vector2(0,1),Color.clear);
        content=Box(frame,"Options",770,482,275,-124,new Vector2(0,1),Color.clear);
        status=Label(frame,"",hud ? 450 : 748,36,284,-636,19,Jade);

        tooltip=Box(root,"Battle tooltip",460,96,-496,265,new Vector2(1,0),Ink);
        Outline(tooltip,Edge);
        tipTitle=Label(tooltip,"",390,31,21,-7,23,Gold);
        tipBody=Label(tooltip,"",418,53,21,-34,17,Paper);
        tipBody.textWrappingMode=TextWrappingModes.Normal;
        tooltip.gameObject.SetActive(false);

        confirm=Box(shield,"Display confirmation",0,0,0,0,Vector2.zero,new Color(.016f,.024f,.027f,.76f),true);
        Stretch(confirm,0);
        var card=Box(confirm,"Confirmation card",668,254,0,0,new Vector2(.5f,.5f),Ink,true);
        card.pivot=new Vector2(.5f,.5f);
        Outline(card,Gold);
        confirmTitle=Label(card,"",606,65,31,-23,29,Paper,TextAlignmentOptions.Center);
        seconds=Label(card,"",606,40,31,-90,21,Muted,TextAlignmentOptions.Center);
        confirm.gameObject.SetActive(false);

        settings.Changed+=Refresh;
        shield.gameObject.SetActive(false);
        group.alpha=0;
        Refresh();
    }

    void CreateGear(RectTransform root)
    {
        var gear=Box(root,"Settings button",64,64,-76,-24,new Vector2(1,1),Color.clear,true);
        OpenButton=Clickable(gear,()=>{buttonPulse=1;stagedValid=false;settings.Open();});
        var icon=Box(gear,"Bronze rune gear",43,43,10,-10,new Vector2(0,1),Color.white).GetComponent<Image>();
        icon.sprite=Resources.Load<Sprite>("Runecaster/SettingsGlyph");
        if(icon.sprite) OpenButton.targetGraphic=icon;
        else
        {
            icon.enabled=false;
            OpenButton.targetGraphic=Label(gear,"⚙",43,43,10,-10,32,Gold,TextAlignmentOptions.Center);
        }
    }

    void OnDestroy()
    {
        if(settings)settings.Changed-=Refresh;
    }

    void Update()
    {
        if(!settings)return;
        bool show=settings.IsOpen || settings.ReturnPending;
        if(show && !shield.gameObject.activeSelf)shield.gameObject.SetActive(true);
        buttonPulse=Mathf.MoveTowards(buttonPulse,0,Time.unscaledDeltaTime*9);
        if (OpenButton) OpenButton.transform.localScale=Vector3.one*(1-.09f*buttonPulse);
        group.alpha=Mathf.MoveTowards(group.alpha,show?1:0,Time.unscaledDeltaTime*9);
        frame.localScale=Vector3.one*Mathf.Lerp(.977f,1,group.alpha);
        if(!show && group.alpha==0 && shield.gameObject.activeSelf)shield.gameObject.SetActive(false);
        if(settings.DisplayReady)
        {
            int remaining=Mathf.CeilToInt(settings.DisplaySeconds);
            if(remaining!=previousSecond)
            {
                previousSecond=remaining;
                seconds.text=GameText.Get("displayCountdown",remaining);
            }
        }
    }

    void LateUpdate()
    {
        if(!hud || !settings || settings.IsOpen || settings.ReturnPending || hud.overlay.activeSelf) { HideTip(); return; }
        var slot=hud.tray.HoveredSlot;
        if(slot>=0)
        {
            var rune=hud.tray.queue.PeekSlot(slot);
            ShowTip(GameText.Rune(rune.Type)+(slot>=RuneQueue.SelectableCount?"  ·  "+GameText.Get("preview"):""),GameText.Get("effect"+(int)rune.Type));
            return;
        }
        if(Mouse.current!=null)
        {
            var mouse=Mouse.current.position.ReadValue();
            foreach(var plate in hud.plates)
            {
                if(plate.Visible && RectTransformUtility.RectangleContainsScreenPoint(plate.intentIcon.rectTransform,mouse))
                {
                    ShowTip(plate.IntentCaption,"");
                    return;
                }
            }
        }
        HideTip();
    }

    void HideTip() { if(tooltip && tooltip.gameObject.activeSelf)tooltip.gameObject.SetActive(false); previousTip=null; }

    void ShowTip(string title,string body)
    {
        if(!tooltip.gameObject.activeSelf)tooltip.gameObject.SetActive(true);
        if(previousTip==title+body)return;
        previousTip=title+body;
        tipTitle.font=tipBody.font=GameText.Sdf;
        tipTitle.text=title;
        tipBody.text=body;
    }

    public void SelectTab(int tab)
    {
        settings.CancelRebind();
        CurrentTab=tab;
        settings.SetNotice(null);
        Refresh();
    }

    void Refresh()
    {
        if (!settings.IsOpen) stagedValid = false;
        heading.font=status.font=confirmTitle.font=seconds.font=GameText.Sdf;
        heading.text=GameText.Get("settings");
        status.text=GameText.Get(settings.NoticeKey,settings.NoticeDetail);
        if(wasPending && !settings.DisplayPending || settings.NoticeKey=="defaultsRestored")stagedValid=false;
        wasPending=settings.DisplayPending;
        RebuildNavigation();
        Clear(content);
        if (CurrentTab==0) Graphics();
        else if (CurrentTab==1) Audio();
        else if (CurrentTab==2) Controls();
        else Language();
        bool leaving = settings.ReturnPending;
        if (settings.IsOpen || leaving) frame.gameObject.SetActive(settings.IsOpen);
        confirm.gameObject.SetActive(leaving || (settings.IsOpen && settings.DisplayPending));
        if (settings.DisplayPending || leaving)
        {
            previousSecond = -1;
            confirmTitle.text = GameText.Get(leaving ? "leaveTitle" : "displayTitle");
            seconds.text = leaving ? GameText.Get("leaveDescription") : settings.DisplayReady ?
                GameText.Get("displayCountdown", Mathf.CeilToInt(settings.DisplaySeconds)) : GameText.Get("applyingDisplay");
            RectTransform card=(RectTransform)confirmTitle.transform.parent;
            var options=card.Find("Confirmation actions");
            if(options){options.gameObject.SetActive(false);Destroy(options.gameObject);}
            var actions=Box(card,"Confirmation actions",606,51,31,-166,new Vector2(0,1),Color.clear);
            Command(actions,GameText.Get(leaving ? "cancel" : "revert"),291,49,0,0,
                leaving ? settings.CancelReturn : settings.RevertDisplay);
            var keep = Command(actions,GameText.Get(leaving ? "returnMenu" : "confirm"),291,49,316,0,
                leaving ? settings.ConfirmReturn : settings.ConfirmDisplay,true);
            keep.interactable = leaving || settings.DisplayReady;
            var actual = settings.CurrentDisplay;
            if (settings.DisplayReady)
                Label(card,DisplaySize(actual),606,33,31,-127,19,Gold,TextAlignmentOptions.Center).gameObject.transform.SetParent(actions, true);
        }
    }

    void RebuildNavigation()
    {
        Clear(navigation);
        for(int i=0;i<Tabs.Length;i++)
        {
            int index=i;
            Command(navigation,GameText.Get(Tabs[i]),205,54,4,-i*64,()=>SelectTab(index),i==CurrentTab);
        }
        Clear(footer);
        Command(footer,GameText.Get("reset"),216,45,0,-4,settings.ResetAll);
        if (hud) Command(footer,GameText.Get("returnMenu"),238,45,782,-4,settings.RequestReturn);
    }

    void Graphics()
    {
        if(!stagedValid)staged=settings.CurrentDisplay;
        int mode=Array.IndexOf(Modes,staged.Mode);
        if(mode<0)mode=1;
        Label(content,GameText.Get("displayMode"),270,44,12,-15,24,Paper);
        Label(content,GameText.Get("resolution"),270,44,12,-86,24,Paper);
        var choices=GameSettings.Resolutions(Modes[mode]);
        Cycle(content,GameText.Get(ModeNames[mode]),-14,delta=>
        {
            settings.SetNotice(null);
            int next=(mode+delta+Modes.Length)%Modes.Length;
            var sizes=GameSettings.Resolutions(Modes[next]);
            if(sizes.Count==0)
            {
                next=(next+delta+Modes.Length)%Modes.Length;
                sizes=GameSettings.Resolutions(Modes[next]);
            }
            staged=sizes.Count>0 ? GameSettings.Nearest(sizes,staged.Width,staged.Height) : new GameSettings.Display(0,0,Modes[next]);
            stagedValid=true;
            Refresh();
        });
        int index=choices.ToList().FindIndex(r=>r.Width==staged.Width && r.Height==staged.Height);
        if(index<0 && choices.Count>0)
        {
            staged=GameSettings.Nearest(choices,staged.Width,staged.Height);
            index=choices.ToList().FindIndex(r=>r.Width==staged.Width && r.Height==staged.Height);
        }
        string sizeLabel = choices.Count == 0 ? GameText.Get("unavailable") : DisplaySize(staged);
        if (staged.Mode == FullScreenMode.FullScreenWindow) sizeLabel = GameText.Get("desktopSize", sizeLabel);
        Cycle(content,sizeLabel,-85,choices.Count < 2 ? null : delta =>
        {
            settings.SetNotice(null);
            staged=choices[(index+delta+choices.Count)%choices.Count];
            stagedValid=true;
            Refresh();
        });
        var apply=Command(content,GameText.Get("apply"),199,45,558,-170,()=>settings.PreviewDisplay(staged),true);
        var current = settings.CurrentDisplay;
        apply.interactable=choices.Count>0 && !settings.DisplayPending &&
            (staged.Width!=current.Width || staged.Height!=current.Height || staged.Mode!=current.Mode);
    }

    static string DisplaySize(GameSettings.Display mode) => $"{mode.Width} × {mode.Height}";

    void Cycle(RectTransform parent,string value,int y,Action<int> change)
    {
        if (change != null) Command(parent,"‹",54,46,309,y,()=>change(-1));
        var center=Box(parent,"Current choice",328,46,369,y,new Vector2(0,1),Soft);
        Label(center,value,328,46,0,0,21,Paper,TextAlignmentOptions.Center);
        if (change != null) Command(parent,"›",54,46,703,y,()=>change(1));
    }

    void Audio()
    {
        for(int i=0;i<Channels.Length;i++)
        {
            int channel=i;
            int y=-18-78*i;
            Label(content,GameText.Get(Channels[i]),260,46,12,y,23,Paper);
            var pct=Label(content,Mathf.RoundToInt(settings.Gain(i)*100)+"%",76,46,675,y,21,Gold,TextAlignmentOptions.Right);
            var track=Box(content,Channels[i]+" slider",361,37,295,y-5,new Vector2(0,1),Color.clear,true);
            var line=Box(track,"Track",361,5,0,-16,new Vector2(0,1),Soft);
            var fill=Box(line,"Volume fill",0,5,0,0,new Vector2(0,1),Jade);
            Stretch(fill,0);
            var handleArea=Box(track,"Handle area",0,0,0,0,Vector2.zero,Color.clear);
            Stretch(handleArea,7);
            var handle=Box(handleArea,"Handle",14,25,0,0,new Vector2(0,.5f),Gold,true);
            handle.pivot=new Vector2(.5f,.5f);
            var slider=track.gameObject.AddComponent<Slider>();
            slider.fillRect=fill;slider.handleRect=handle;slider.targetGraphic=handle.GetComponent<Image>();
            slider.minValue=0;slider.maxValue=1;
            slider.SetValueWithoutNotify(settings.Gain(i));
            slider.onValueChanged.AddListener(v=>{settings.SetGain(channel,v);pct.text=Mathf.RoundToInt(v*100)+"%";});
        }
    }

    void Controls()
    {
        for(int i=0;i<settings.Actions.Count;i++)
        {
            int index=i;
            int y=-6-i*54;
            Box(content,"Binding rule",735,1,12,y-46,new Vector2(0,1),new Color(Edge.r,Edge.g,Edge.b,.46f));
            Label(content,GameText.Get("action"+i),405,43,12,y,22,Paper);
            string key=settings.RebindingIndex==i ? GameText.Get("waiting") : settings.Actions[i].GetBindingDisplayString(0);
            Command(content,key,188,41,450,y,()=>settings.StartRebind(index),settings.RebindingIndex==i);
            Command(content,GameText.Get("resetKey"),105,41,647,y,()=>settings.ResetBinding(index));
        }
        if(settings.RebindingIndex>=0)
            Command(content,GameText.Get("cancel"),220,41,532,-396,settings.CancelRebind,true);
        else
            Command(content,GameText.Get("resetBindings"),276,41,476,-396,settings.ResetBindings);
    }

    void Language()
    {
        string[] codes={"zh","ja","en"};
        string[] native={"简体中文","日本語","English"};
        for(int i=0;i<codes.Length;i++)
        {
            string language=codes[i];
            var button=Command(content,native[i],518,58,12,-13-i*73,()=>settings.SelectLanguage(language),GameText.Language==language);
            button.GetComponentInChildren<TMP_Text>().font=GameText.FontFor(language);
        }
    }

    Button Command(RectTransform parent,string value,int width,int height,int x,int y,Action action,bool selected=false)
    {
        var go=Box(parent,value,width,height,x,y,new Vector2(0,1),selected ? new Color(.12f,.28f,.286f) : Soft,true);
        Outline(go,selected ? Jade : Edge);
        Label(go,value,width-10,height,5,0,20,selected?Paper:Gold,TextAlignmentOptions.Center);
        return Clickable(go,()=>{settings.Feedback();action();});
    }

    static Button Clickable(RectTransform root,Action action)
    {
        var b=root.gameObject.AddComponent<Button>();
        b.targetGraphic=root.GetComponent<Image>();
        var colors=b.colors;
        colors.highlightedColor=new Color(1.37f,1.43f,1.40f);
        colors.pressedColor=new Color(.72f,.82f,.80f);
        colors.selectedColor=Color.white;
        colors.disabledColor=new Color(.55f,.57f,.58f,.60f);
        colors.fadeDuration=.085f;
        b.colors=colors;
        b.onClick.AddListener(()=>action());
        return b;
    }

    static RectTransform Box(RectTransform parent,string name,int width,int height,int x,int y,Vector2 anchor,Color color,bool hit=false)
    {
        var go=new GameObject(name,typeof(RectTransform),typeof(Image));
        var rect=(RectTransform)go.transform;
        rect.SetParent(parent,false);
        rect.anchorMin=rect.anchorMax=anchor;
        rect.pivot=new Vector2(0,1);
        rect.anchoredPosition=new Vector2(x,y);
        rect.sizeDelta=new Vector2(width,height);
        var image=go.GetComponent<Image>();
        image.color=color;image.raycastTarget=hit;
        return rect;
    }

    static TMP_Text Label(RectTransform parent,string value,int width,int height,int x,int y,int size,Color color,TextAlignmentOptions alignment=TextAlignmentOptions.MidlineLeft)
    {
        var obj=new GameObject("Label",typeof(RectTransform),typeof(TextMeshProUGUI));
        var rect=(RectTransform)obj.transform;
        rect.SetParent(parent,false);
        rect.anchorMin=rect.anchorMax=new Vector2(0,1);
        rect.pivot=new Vector2(0,1);
        rect.anchoredPosition=new Vector2(x,y);
        rect.sizeDelta=new Vector2(width,height);
        var label=obj.GetComponent<TextMeshProUGUI>();
        label.font=GameText.Sdf;
        label.fontSize=size;label.color=color;label.alignment=alignment;
        label.textWrappingMode=TextWrappingModes.NoWrap;
        label.overflowMode=TextOverflowModes.Ellipsis;
        label.raycastTarget=false;
        label.text=value;
        return label;
    }

    static void Outline(RectTransform rect,Color color)
    {
        var border=rect.gameObject.AddComponent<Outline>();
        border.effectDistance=new Vector2(1,-1);
        border.effectColor=color;
    }

    static void Stretch(RectTransform rect,int inset)
    {
        rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;
        rect.offsetMin=Vector2.one*inset;rect.offsetMax=-Vector2.one*inset;
    }

    static void Clear(RectTransform root)
    {
        foreach(Transform child in root){child.gameObject.SetActive(false);Destroy(child.gameObject);}
    }
}