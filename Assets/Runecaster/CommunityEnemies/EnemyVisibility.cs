using UnityEngine;

[DisallowMultipleComponent]
public sealed class EnemyVisibility : MonoBehaviour
{
    public SkinnedMeshRenderer surface;
    public Material solidMaterial, fadeMaterial;
    [Range(0, 1)] public float opacity = 1;
    MaterialPropertyBlock properties;
    static readonly int Tint = Shader.PropertyToID("_BaseColor");

    const float DeathFadeDuration = .9f;
    float deathStarted = -1;
    bool deathFinished;
    float flashUntil, flashDuration;
    Color flashTint;
    public void Flash(Color color, float duration)
    {
        flashTint = Color.Lerp(Color.white, color, .22f);
        flashDuration = Mathf.Max(.01f, duration);
        flashUntil = Time.time + flashDuration;
        Apply();
    }
    public void FadeOut()
    {
        if (deathStarted < 0) deathStarted = Time.unscaledTime;
    }

    void LateUpdate()
    {
        if (flashUntil <= 0 && (deathStarted < 0 || deathFinished)) return;
        if (Time.time >= flashUntil) flashUntil = 0;
        Apply();
    }

    void OnEnable() => Apply();
    void OnDidApplyAnimationProperties() => Apply();

    void Apply()
    {
        if (!surface) return;
        float visible = opacity;
        if (deathStarted >= 0)
        {
            visible = 1 - Mathf.SmoothStep(0, 1, (Time.unscaledTime - deathStarted) / DeathFadeDuration);
            deathFinished = visible <= 0;
        }
        surface.forceRenderingOff = visible <= 0;
        if (!solidMaterial || !fadeMaterial) return;
        var material = visible > 0 && visible < 1 ? fadeMaterial : solidMaterial;
        if (surface.sharedMaterial != material) surface.sharedMaterial = material;
        properties ??= new MaterialPropertyBlock();
        surface.GetPropertyBlock(properties);
        var tint = solidMaterial.GetColor(Tint);
        if (flashUntil > Time.time)
        {
            float weight = (flashUntil-Time.time)/flashDuration;
            Color lit = Color.Lerp(tint, flashTint * 2.3f, weight*.85f);
            lit.a = tint.a;
            tint = lit;
        }
        tint.a *= Mathf.Clamp01(visible);
        properties.SetColor(Tint, tint);
        surface.SetPropertyBlock(properties);
    }
}