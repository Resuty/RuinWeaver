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
    MaterialPropertyBlock tint;

    void Start()
    {
        tint = new MaterialPropertyBlock();
        foreach (var data in queue.GetPreview()) Add(data, cards.Count);
        initialized = true;
        TintCurrentCard();
        queue.Drawn += Advance;
        PlaceTray();
    }
    void OnDestroy() { if (queue) queue.Drawn -= Advance; }

    Vector3 Slot(int i) => new Vector3((i-2)*spacing, Height + (i==0 && ready ? .023f : 0), -.014f);
    void Add(RuneData data, int position)
    {
        var card = Instantiate(data.CardPrefab, transform).transform;
        card.name = data.name;
        card.localRotation = Quaternion.Euler(-9,180,0);
        card.localPosition = Slot(position);
        card.localScale = Vector3.one * (position == 0 ? 1.55f : 1.18f);
        cards.Add(card);
    }
    public void SetReady(bool available)
    {
        ready = available;
        if(initialized) TintCurrentCard();
    }

    void TintCurrentCard()
    {
        foreach(var renderer in cards[0].GetComponentsInChildren<MeshRenderer>())
        {
            var materials=renderer.sharedMaterials;
            for(int i=0;i<materials.Length;i++)
            {
                var mat=materials[i];
                if(!mat || !mat.HasProperty("_BaseColor")) continue;
                var original=mat.GetColor("_BaseColor");
                float gain=ready?1.2f:.42f;
                renderer.GetPropertyBlock(tint,i);
                tint.SetColor("_BaseColor",new Color(original.r*gain,original.g*gain,original.b*gain,original.a));
                renderer.SetPropertyBlock(tint,i);
            }
        }
    }
    void Advance()
    {
        Destroy(cards[0].gameObject);
        cards.RemoveAt(0);
        var preview = queue.GetPreview();
        Add(preview[4], 5);
        TintCurrentCard();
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
            cards[i].localScale = Vector3.Lerp(cards[i].localScale, Vector3.one * (i==0 ? 1.55f : 1.18f), t);
        }
    }
    public Vector2 ScreenPoint(int i) => lens.WorldToScreenPoint(cards[i].position);
    public int Pick(Vector2 screen)
    {
        if (!initialized) return -1;
        Ray worldRay = lens.ScreenPointToRay(screen);
        var localRay = new Ray(transform.InverseTransformPoint(worldRay.origin),
            transform.InverseTransformDirection(worldRay.direction));
        for (int i=0; i<cards.Count; i++)
        {
            float scale = cards[i].localScale.x;
            var bounds = new Bounds(cards[i].localPosition, new Vector3(.053f*scale,.084f*scale,.028f));
            if (bounds.IntersectRay(localRay)) return i;
        }
        return -1;
    }
}