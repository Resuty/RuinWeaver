using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(200)]
public sealed class BattleHud : MonoBehaviour
{
    public EnemyOverheadHud[] plates;
    public HudVitals caster;
    public RuneTrayView tray;
    public Camera worldCamera;
    public float edgeInset = 12, separation = 6, anchorGap = 10;
    public Text notice, overlayTitle, overlayInfo, actionText, returnText;
    public GameObject overlay;
    public Button action, returnButton;
    public Color accent = new Color(.91f,.75f,.44f);
    public BattleResolver resolver;
    public RuneThrowController thrower;
    public TargetSelector selector;
    public CombatAudioController audioView;
    private CombatHealth[] enemies;
    private RectTransform canvasRect;
    private Rect[] occupied;
    private BattleResult result;
    private int noticeRevision;
    private RuneData noticeRune;
    private int noticeCount,noticeCombo;
    private GameSettings settings;
    void Start()
    {
        settings=GetComponent<GameSettings>();
        settings.Initialize(thrower.BattleActions, audioView.musicBus.audioMixer, audioView.select, audioView.SetUserMute);
        canvasRect = SceneFlow.Current.Fit((RectTransform)transform);
        GetComponent<SettingsPanelView>().Initialize(settings,canvasRect,this);
        settings.LanguageChanged+=RefreshLanguage;
        settings.Changed+=RefreshReady;
        enemies = resolver.Enemies.ToArray();
        occupied=new Rect[plates.Length];
        for(int i=0;i<plates.Length;i++) plates[i].Bind(enemies[i]);
        caster.Bind(resolver.Player);
        RefreshLanguage();

        resolver.Matched += Match;
        thrower.Settled += Settled;
        thrower.StateChanged += RefreshReady;
        selector.TargetChanged += Highlight;
        action.onClick.AddListener(() => LeaveResult(SceneFlow.Battle));
        returnButton.onClick.AddListener(() => LeaveResult(SceneFlow.Menu));
        overlay.SetActive(false);
        Highlight(selector.CurrentIndex);
        thrower.StartBattle();
        RefreshReady();
    }
    void OnDestroy()
    {
        if (enemies == null) return;

        if(resolver) resolver.Matched -= Match;
        if(thrower) { thrower.Settled -= Settled; thrower.StateChanged -= RefreshReady; }
        if(selector) selector.TargetChanged -= Highlight;
        if(settings) {settings.LanguageChanged-=RefreshLanguage;settings.Changed-=RefreshReady;}
    }
    void LeaveResult(string destination)
    {
        if (result == BattleResult.Ongoing || GameSettings.BlocksBattleInput) return;
        settings.Feedback();
        SceneFlow.Current.Go(destination);
    }
    void Highlight(int index)
    {
        for(int i=0;i<plates.Length;i++) plates[i].Select(i==index);
    }
    void RefreshReady() => tray.SetReady(thrower.CanThrow);

    // Screen-space plates follow the output camera, including during a Cinemachine blend.
    void LateUpdate()
    {
        if(!canvasRect) return;
        Rect safe = Screen.safeArea, view = worldCamera.pixelRect;
        Rect screen = Rect.MinMaxRect(Mathf.Max(safe.xMin, view.xMin), Mathf.Max(safe.yMin, view.yMin),
            Mathf.Min(safe.xMax, view.xMax), Mathf.Min(safe.yMax, view.yMax));
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect,screen.min,null,out var low);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect,screen.max,null,out var high);
        low+=Vector2.one*edgeInset; high-=Vector2.one*edgeInset;
        int used=0;
        for(int order=0;order<plates.Length;order++)
        {
            // The current target gets its closest readable position first.
            var plate=plates[(selector.CurrentIndex+order)%plates.Length];
            if(!plate.Visible)continue;
            var projected=worldCamera.WorldToScreenPoint(plate.AnchorPosition);
            if(projected.z<0) projected.x=projected.x<Screen.width*.5f ? Screen.width : 0;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect,projected,null,out var anchor);
            Vector2 size=plate.Box.rect.size,half=size*.5f;
            Vector2 Clamp(Vector2 p)=>new Vector2(Mathf.Clamp(p.x,low.x+half.x,high.x-half.x),
                Mathf.Clamp(p.y,low.y+half.y,high.y-half.y));
            // The head marker sits below the physical rail. Hang the plate from it so the card faces stay legible.
            var origin=Clamp(anchor-Vector2.up*(half.y+anchorGap));
            Vector2 best=origin;
            float cost=float.MaxValue;
            void Try(Vector2 position)
            {
                var center=Clamp(position);
                var region=new Rect(center-half,size);
                float distance=(center-origin).sqrMagnitude;
                for(int j=0;j<used;j++)
                {
                    var other=occupied[j];
                    float w=Mathf.Min(region.xMax,other.xMax+separation)-Mathf.Max(region.xMin,other.xMin-separation);
                    float h=Mathf.Min(region.yMax,other.yMax+separation)-Mathf.Max(region.yMin,other.yMin-separation);
                    if(w>0 && h>0)distance+=1e6f+w*h*100;
                }
                if(distance<cost){cost=distance;best=center;}
            }
            Try(origin);
            for(int j=0;j<used && cost>0;j++)
            {
                var other=occupied[j];
                Try(new Vector2(origin.x,other.yMin-half.y-separation));Try(new Vector2(origin.x,other.yMax+half.y+separation));
                Try(new Vector2(other.xMin-half.x-separation,origin.y));Try(new Vector2(other.xMax+half.x+separation,origin.y));
            }
            plate.Box.anchoredPosition=best;
            occupied[used++]=new Rect(best-half,size);
        }
    }

    void RefreshLanguage()
    {
        foreach(var label in GetComponentsInChildren<Text>(true))label.font=GameText.Font;
        bool won = result == BattleResult.Victory;
        overlayTitle.text = result == BattleResult.Ongoing ? "" : GameText.Get(won ? "victoryTitle" : "defeatTitle");
        overlayInfo.text = result == BattleResult.Ongoing ? "" : GameText.Get(won ? "victory" : "defeat");
        actionText.text = GameText.Get("retry");
        returnText.text = GameText.Get("returnMenu");
        LabelName(caster.transform,"caster");
        for(int i=0;i<plates.Length;i++)
        {
            LabelName(plates[i].transform,"enemy"+i);
            plates[i].vitals.RefreshLanguage();
        }
        caster.RefreshLanguage();
        RefreshNotice();
    }

    static void LabelName(Transform root,string key)
    {
        var title=root.GetComponentsInChildren<Text>(true).FirstOrDefault(t=>t.name=="Name");
        if(title)title.text=GameText.Get(key);
    }

    void RefreshNotice()
    {
        if(noticeRune) notice.text=$"{GameText.Rune(noticeRune.Type)} × {noticeCount}"+
            (noticeCombo>1 ? "    "+GameText.Get("combo",noticeCombo) : "");
    }

    void Match(CombatHealth target,RuneData data,int count,int combo)
    {
        noticeRune=data;noticeCount=count;noticeCombo=combo;
        RefreshNotice();
        notice.color=Color.Lerp(data.RuneColor,Color.white,.42f);

        StartCoroutine(ClearNotice(++noticeRevision));
    }
    IEnumerator ClearNotice(int revision)
    {
        yield return new WaitForSeconds(1);
        if(revision==noticeRevision){noticeRune=null;notice.text="";}
    }
    void Settled(BattleResult value)
    {
        if(value==BattleResult.Ongoing)return;
        result=value;
        if(value==BattleResult.Victory)
            resolver.Player.GetComponentInChildren<Animator>().CrossFadeInFixedTime("Victory",.15f);
        StartCoroutine(ShowResult());
    }
    IEnumerator ShowResult()
    {
        yield return new WaitForSeconds(.75f);
        RefreshLanguage();
        overlay.SetActive(true);
    }
}