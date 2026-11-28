using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DefaultExecutionOrder(200)]
public sealed class BattleHud : MonoBehaviour
{
    public EnemyOverheadHud[] plates;
    public HudVitals caster;
    public RuneTrayView tray;
    public Camera worldCamera;
    public float edgeInset = 12, separation = 6, anchorGap = 10;
    public Text notice, overlayTitle, overlayInfo, actionText;
    public GameObject overlay;
    public Button action;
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
    void Start()
    {
        var font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "Arial" }, 28);
        if (font) foreach (var label in GetComponentsInChildren<Text>(true)) label.font = font;
        enemies = resolver.Enemies.ToArray();
        canvasRect=(RectTransform)transform;
        occupied=new Rect[plates.Length];
        for(int i=0;i<plates.Length;i++) plates[i].Bind(enemies[i]);
        caster.Bind(resolver.Player);

        resolver.Matched += Match;
        thrower.Settled += Settled;
        thrower.StateChanged += RefreshReady;
        selector.TargetChanged += Highlight;
        action.onClick.AddListener(Proceed);
        overlay.SetActive(true);
        Highlight(selector.CurrentIndex);
        RefreshReady();
    }
    void OnDestroy()
    {
        if (enemies == null) return;

        if(resolver) resolver.Matched -= Match;
        if(thrower) { thrower.Settled -= Settled; thrower.StateChanged -= RefreshReady; }
        if(selector) selector.TargetChanged -= Highlight;
    }
    void Proceed()
    {
        if (result != BattleResult.Ongoing) { SceneManager.LoadScene(gameObject.scene.buildIndex); return; }
        overlay.SetActive(false);
        thrower.StartBattle();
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
        Rect screen=Screen.safeArea;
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

    void Match(CombatHealth target,RuneData data,int count,int combo)
    {
        notice.text=$"{data.DisplayName}  × {count}"+(combo>1 ? $"    {combo} 连锁" : "");
        notice.color=Color.Lerp(data.RuneColor,Color.white,.42f);

        StartCoroutine(ClearNotice(++noticeRevision));
    }
    IEnumerator ClearNotice(int revision)
    {
        yield return new WaitForSeconds(1);
        if(revision==noticeRevision)notice.text="";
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
        overlayTitle.text=result==BattleResult.Victory ? "遗迹已平息" : "符术中断";
        overlayInfo.text=result==BattleResult.Victory ? "战斗胜利" : "战斗失败";
        actionText.text="重新挑战";
        overlay.SetActive(true);
    }
}