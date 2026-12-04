using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasGroup))]
public sealed class EnemyOverheadHud : MonoBehaviour
{
    public HudVitals vitals;
    public Transform worldAnchor;
    public Vector3 worldOffset = new Vector3(0,.14f,0);
    public GameObject focusMark;
    public Image intentIcon, ring;
    public Text intentAmount, turns;
    public Sprite strike, wardSelf, wardOthers;
    public Color bronze=new Color(.89f,.73f,.45f), urgentColor=new Color(1f,.38f,.31f);
    public float fadeDuration=.40f;
    public RectTransform Box => (RectTransform)transform;
    public bool Visible => group.alpha>.001f;
    public string IntentCaption => intent ? GameText.Get("intent"+(int)intent.CurrentIntent.Type,intent.CurrentIntent.Amount) : "";
    public Vector3 AnchorPosition => worldAnchor.position+worldOffset;
    CombatHealth health;
    EnemyIntentController intent;
    CanvasGroup group;
    bool urgent, dying;
    float deathTime;
    public void Bind(CombatHealth owner)
    {
        group=GetComponent<CanvasGroup>();
        health=owner;
        intent=owner.GetComponent<EnemyIntentController>();
        vitals.Bind(owner);
        intent.Changed+=RefreshIntent;
        owner.Changed+=OnHealth;
        group.alpha=owner.IsDead?0:1;
        RefreshIntent();
    }
    void OnDestroy()
    {
        if(intent)intent.Changed-=RefreshIntent;
        if(health)health.Changed-=OnHealth;
    }
    public void Select(bool selected) => focusMark.SetActive(selected && !health.IsDead);
    void RefreshIntent()
    {
        var step=intent.CurrentIntent;
        intentIcon.sprite=step.Type switch {
            EnemyActionType.AttackPlayer=>strike, EnemyActionType.ShieldSelf=>wardSelf,
            EnemyActionType.ShieldOthers=>wardOthers, _=>null };
        intentAmount.text=step.Amount.ToString();
        turns.text=intent.RemainingThrows.ToString();
        urgent=intent.RemainingThrows==1;
        turns.color=ring.color=urgent ? urgentColor : bronze;
        ring.rectTransform.localScale=Vector3.one;
    }
    void OnHealth(CombatHealth owner,int loss,int shield)
    {
        if(!owner.IsDead || dying)return;
        dying=true;deathTime=Time.unscaledTime;focusMark.SetActive(false);
    }
    void Update()
    {
        if(dying)
        {
            group.alpha=1-Mathf.SmoothStep(0,1,(Time.unscaledTime-deathTime)/Mathf.Max(.01f,fadeDuration));
            if(group.alpha==0)gameObject.SetActive(false);
        }
        else if(urgent)
            ring.rectTransform.localScale=Vector3.one*(1f+.055f*(.5f-.5f*Mathf.Cos(Time.unscaledTime*5.3f)));
    }
}