using UnityEngine;

[DisallowMultipleComponent]
public sealed class EnemyVisibility : MonoBehaviour
{
    public SkinnedMeshRenderer surface;
    public Material solidMaterial, fadeMaterial;
    [Range(0, 1)] public float opacity = 1;
    MaterialPropertyBlock properties;
    static readonly int Tint = Shader.PropertyToID("_BaseColor");

    float flashUntil, flashDuration;
    Color flashTint;
    public void Flash(Color color, float duration)
    {
        flashTint = Color.Lerp(Color.white, color, .22f);
        flashDuration = Mathf.Max(.01f, duration);
        flashUntil = Time.time + flashDuration;
        Apply();
    }
    void LateUpdate()
    {
        if (flashUntil <= 0) return;
        if (Time.time >= flashUntil) flashUntil = 0;
        Apply();
    }

    void OnEnable() => Apply();
    void OnDidApplyAnimationProperties() => Apply();

    void Apply()
    {
        if (!surface || !solidMaterial || !fadeMaterial) return;
        surface.forceRenderingOff = opacity <= 0;
        bool fading = opacity > 0 && opacity < 1;
        var material = fading ? fadeMaterial : solidMaterial;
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
        tint.a *= Mathf.Clamp01(opacity);
        properties.SetColor(Tint, tint);
        surface.SetPropertyBlock(properties);
    }
}