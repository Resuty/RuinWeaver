using UnityEngine;

public sealed class MenuRuneOrbit : MonoBehaviour
{
    public Transform throwSocket;
    public Camera lens;
    public RuneData[] runes;
    public Vector3 fanOffset = new(-.33f, .033f, -.14f);
    [Min(.08f)] public float spacing = .107f;
    [Min(.5f)] public float cardScale = 1.02f;
    Transform[] cards;

    void Start()
    {
        cards = new Transform[runes.Length];
        var tint = new MaterialPropertyBlock();
        for (int i = 0; i < runes.Length; i++)
        {
            var rune = runes[i];
            var card = Instantiate(rune.CardPrefab, transform).transform;
            card.name = rune.name;
            card.localScale *= cardScale;
            foreach (var surface in card.GetComponentsInChildren<Renderer>())
            {
                surface.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var materials = surface.sharedMaterials;
                for (int j = 0; j < materials.Length; j++)
                {
                    var material = materials[j];
                    if (!material || !material.name.Contains("Inlay") || !material.HasProperty("_EmissionColor")) continue;
                    surface.GetPropertyBlock(tint, j);
                    tint.SetColor("_EmissionColor", material.GetColor("_EmissionColor") + rune.RuneColor * .65f);
                    surface.SetPropertyBlock(tint, j);
                }
            }
            cards[i] = card;
        }
        LateUpdate();
    }

    void LateUpdate()
    {
        if (cards == null) return;
        var view = lens.transform;
        var origin = throwSocket.position + view.TransformVector(fanOffset);
        float time = Time.unscaledTime;
        for (int i = 0; i < cards.Length; i++)
        {
            float side = i - (cards.Length - 1) * .5f;
            float wave = Mathf.Sin(time * 1.35f + i * 1.55f);
            var card = cards[i];
            card.position = origin + view.right * (side * spacing) + view.up * (.036f * (1 - Mathf.Abs(side)) + .011f * wave);
            card.rotation = Quaternion.LookRotation(-view.forward, view.up) *
                Quaternion.Euler(4 + 3 * wave, side * 11, -side * 13 + wave * 1.5f);
        }
    }
}
