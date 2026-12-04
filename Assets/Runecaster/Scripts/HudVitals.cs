using UnityEngine;
using UnityEngine.UI;

// Shared by the caster and all three overhead plates.
public sealed class HudVitals : MonoBehaviour
{
    public Text value, shieldValue, feedback;
    public GameObject shieldGroup;
    public Image life, afterimage, ward;
    public float linger = .18f, catchUp = 1.25f;
    CombatHealth source;
    float holdUntil, clearAt;
    int hitSum, absorbed, shieldGain;
    float pulseAt = -1f;
    public void Bind(CombatHealth health)
    {
        source=health;
        source.Changed+=Changed;
        Sync();
        afterimage.fillAmount=life.fillAmount;
    }
    void OnDestroy() { if(source) source.Changed-=Changed; }
    void Sync()
    {
        value.text=$"{source.CurrentHP}/{source.MaxHP}";
        life.fillAmount=(float)source.CurrentHP/source.MaxHP;
        ward.fillAmount=Mathf.Clamp01((float)source.Shield/source.MaxHP);
        ward.enabled=source.Shield>0;
        shieldGroup.SetActive(source.Shield>0);
        shieldValue.text=source.Shield.ToString();
    }
    void Changed(CombatHealth health,int hpLoss,int shieldLoss)
    {
        Sync();
        if(hpLoss>0) holdUntil=Time.unscaledTime+linger;
        if(Time.unscaledTime>=clearAt){hitSum=0;absorbed=0;}
        hitSum+=hpLoss;
        absorbed+=Mathf.Max(0,shieldLoss);
        shieldGain=Mathf.Max(0,-shieldLoss);
        RefreshLanguage();
        pulseAt=Time.unscaledTime;
        clearAt=Time.unscaledTime+.75f;
        if(afterimage.fillAmount<life.fillAmount) afterimage.fillAmount=life.fillAmount;
    }
    public void RefreshLanguage()
    {
        if(!feedback)return;
        if(timeCleared()) {feedback.text="";return;}
        string hp=hitSum>0 ? $"−{hitSum}" : "";
        string shield=shieldGain>0 ? GameText.Get("shieldGain",shieldGain) : absorbed>0 ? GameText.Get("absorbed",absorbed) : "";
        feedback.text=(hp+"  "+shield).Trim();
    }

    bool timeCleared() => hitSum==0 && absorbed==0 && shieldGain==0;

    void Update()
    {
        if(Time.unscaledTime>=holdUntil && afterimage.fillAmount>life.fillAmount)
            afterimage.fillAmount=Mathf.MoveTowards(afterimage.fillAmount,life.fillAmount,catchUp*Time.unscaledDeltaTime);
        if(clearAt>0) feedback.rectTransform.localScale = Vector3.one * (1f + .24f * Mathf.Clamp01(1f - (Time.unscaledTime-pulseAt)/.12f));
        if(clearAt>0 && Time.unscaledTime>=clearAt){feedback.text="";clearAt=0;hitSum=absorbed=shieldGain=0;}
    }
}