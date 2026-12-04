using System.Collections.Generic;
using UnityEngine;

public sealed class RuneTrayView : MonoBehaviour
{
    public RuneQueue queue;
    public Camera lens;
    [Range(.1f,.9f)] public float viewportX = .75f;
    [Range(.04f,.4f)] public float viewportY = .135f;
    public float depth = 1f;
    public float spacing = .108f;
    readonly List<Transform> cards = new(5);
    const float Height = .058f;
    bool initialized, ready;
    int hover = -1;
    public int HoveredSlot => hover;
    MaterialPropertyBlock tint;

    void Start()
    {
        tint = new MaterialPropertyBlock();
        foreach (var data in queue.GetPreview()) Add(data, cards.Count);
        initialized = true;
        RefreshCards();
        queue.Drawn += Advance;
        queue.SelectionChanged += RefreshCards;
        PlaceTray();
    }
    void OnDestroy() { if (queue) { queue.Drawn -= Advance; queue.SelectionChanged -= RefreshCards; } }

    Vector3 Slot(int i) => new Vector3((i-2)*spacing, Height + (i==queue.SelectedSlot && ready ? .023f : 0), -.014f);
    void Add(RuneData data, int position)
    {
        var card = Instantiate(data.CardPrefab, transform).transform;
        card.name = data.name;
        card.localRotation = Quaternion.Euler(-9,180,0);
        card.localPosition = Slot(position);
        card.localScale = Vector3.one * CardScale(position);
        cards.Add(card);
    }
    public void SetReady(bool available)
    {
        ready = available;
        if(initialized) RefreshCards();
    }

    float CardScale(int slot) => slot == queue.SelectedSlot ? 1.47f : slot < RuneQueue.SelectableCount ? 1.18f : 1.04f;

    public Transform CardAt(int slot) => slot >= 0 && slot < cards.Count ? cards[slot] : null;

    public void Hover(int slot)
    {
        int next = slot >= 0 && slot < cards.Count ? slot : -1;
        if (hover == next) return;
        hover = next;
        if (initialized) RefreshCards();
    }

    void RefreshCards()
    {
        for (int slot = 0; slot < cards.Count; slot++)
        foreach (var renderer in cards[slot].GetComponentsInChildren<MeshRenderer>())
        {
            var materials=renderer.sharedMaterials;
            for(int i=0;i<materials.Length;i++)
            {
                var mat=materials[i];
                if(!mat || !mat.HasProperty("_BaseColor")) continue;
                var original=mat.GetColor("_BaseColor");
                float gain = slot >= RuneQueue.SelectableCount ? .73f :
                    slot==queue.SelectedSlot ? (ready ? 1.20f : .73f) : slot==hover ? 1.12f : .96f;
                renderer.GetPropertyBlock(tint,i);
                tint.SetColor("_BaseColor",new Color(original.r*gain,original.g*gain,original.b*gain,original.a));
                if (mat.HasProperty("_EmissionColor"))
                {
                    Color edge=mat.GetColor("_EmissionColor");
                    if (mat.name.Contains("Inlay"))
                        edge += new Color(.07f,.36f,.44f)*((ready && slot==queue.SelectedSlot) ? 1f : slot==hover ? .4f : 0f);
                    tint.SetColor("_EmissionColor",edge);
                }
                renderer.SetPropertyBlock(tint,i);
            }
        }
    }
    void Advance()
    {
        int slot=queue.LastDrawnSlot;
        cards[slot].gameObject.SetActive(false);
        Destroy(cards[slot].gameObject);
        cards.RemoveAt(slot);
        hover=-1;
        var preview = queue.GetPreview();
        Add(preview[4], 5);
        RefreshCards();
    }
    void PlaceTray()
    {
        // Camera-local mounting keeps the five models in reach during Cinemachine blends.
        transform.localPosition = lens.transform.InverseTransformPoint(lens.ViewportToWorldPoint(
            new Vector3(viewportX, viewportY, depth)));
    }
    void LateUpdate()
    {
        if (!initialized) return;
        PlaceTray();
        float t = 1f - Mathf.Exp(-18f * Time.deltaTime);
        for (int i=0; i<cards.Count; i++)
        {
            cards[i].localPosition = Vector3.Lerp(cards[i].localPosition, Slot(i), t);
            cards[i].localScale = Vector3.Lerp(cards[i].localScale, Vector3.one * CardScale(i), t);
        }
    }
    public Vector2 ScreenPoint(int i) => lens.WorldToScreenPoint(cards[i].position);
    public int Pick(Vector2 screen)
    {
        if (!initialized) return -1;
        Ray worldRay = lens.ScreenPointToRay(screen);
        var localRay = new Ray(transform.InverseTransformPoint(worldRay.origin),
            transform.InverseTransformDirection(worldRay.direction));
        int picked=-1;
        float closest=float.MaxValue;
        for (int i=0; i<cards.Count; i++)
        {
            float scale = cards[i].localScale.x;
            var bounds = new Bounds(cards[i].localPosition, new Vector3(.053f*scale,.084f*scale,.028f));
            if (bounds.IntersectRay(localRay,out float distance) && distance<closest) { closest=distance; picked=i; }
        }
        return picked;
    }
}