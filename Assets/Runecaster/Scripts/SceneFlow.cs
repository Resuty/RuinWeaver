using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DefaultExecutionOrder(-600)]
public sealed class SceneFlow : MonoBehaviour
{
    public const string Menu = "MainMenuScene";
    public const string Battle = "BattleScene";
    public static SceneFlow Current { get; private set; }
    public bool IsLeaving { get; private set; }
    public Camera Lens { get; private set; }

    RectTransform viewport, firstBar, secondBar;
    Image fade;
    Vector2Int size;

    void Awake()
    {
        Lens = GetComponent<Camera>();
        var overlay = new GameObject("Scene transition", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
        SceneManager.MoveGameObjectToScene(overlay, gameObject.scene);
        var canvas = overlay.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 300;
        var root = (RectTransform)overlay.transform;
        firstBar = Fill(root, "Letterbox A", Color.black, true).rectTransform;
        secondBar = Fill(root, "Letterbox B", Color.black, true).rectTransform;
        fade = Fill(root, "Fade", Color.black, true);
        Resize();
    }

    void OnEnable() => Current = this;

    void Start() => StartCoroutine(FadeTo(0, .34f));

    void Update()
    {
        if (size.x != Screen.width || size.y != Screen.height) Resize();
    }

    void OnDestroy()
    {
        if (Current == this) Current = null;
    }

    public RectTransform Fit(RectTransform canvas)
    {
        int children = canvas.childCount;
        viewport = new GameObject("16:9 viewport", typeof(RectTransform)).GetComponent<RectTransform>();
        viewport.SetParent(canvas, false);
        for (int i = 0; i < children; i++) canvas.GetChild(0).SetParent(viewport, false);
        Stretch(viewport, Lens.rect.min, Lens.rect.max);
        return viewport;
    }

    void Resize()
    {
        size = new Vector2Int(Screen.width, Screen.height);
        float aspect = (float)size.x / Mathf.Max(1, size.y);
        const float reference = 16f / 9f;
        bool wide = aspect >= reference;
        float inset = (1 - (wide ? reference / aspect : aspect / reference)) * .5f;
        var rect = wide ? new Rect(inset, 0, 1 - 2 * inset, 1) : new Rect(0, inset, 1, 1 - 2 * inset);
        Lens.rect = rect;
        Lens.aspect = reference;
        if (viewport) Stretch(viewport, rect.min, rect.max);
        if (wide)
        {
            Stretch(firstBar, Vector2.zero, new Vector2(rect.xMin, 1));
            Stretch(secondBar, new Vector2(rect.xMax, 0), Vector2.one);
        }
        else
        {
            Stretch(firstBar, Vector2.zero, new Vector2(1, rect.yMin));
            Stretch(secondBar, new Vector2(0, rect.yMax), Vector2.one);
        }
    }

    public void Go(string destination)
    {
        if (IsLeaving) return;
        IsLeaving = true;
        StopAllCoroutines();
        StartCoroutine(Leave(destination));
    }

    IEnumerator Leave(string destination)
    {
        yield return FadeTo(1, .22f);
        if (destination == null)
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
        else
        {
            yield return SceneManager.LoadSceneAsync(destination, LoadSceneMode.Single);
        }
    }

    IEnumerator FadeTo(float alpha, float duration)
    {
        fade.raycastTarget = true;
        float initial = fade.color.a;
        float elapsed = 0;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            var color = fade.color;
            color.a = Mathf.SmoothStep(initial, alpha, elapsed / duration);
            fade.color = color;
            yield return null;
        }
        fade.raycastTarget = alpha > 0;
    }

    internal static Image Fill(RectTransform parent, string label, Color color, bool hit = false)
    {
        var image = new GameObject(label, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(parent, false);
        image.color = color;
        image.raycastTarget = hit;
        Stretch(image.rectTransform, Vector2.zero, Vector2.one);
        return image;
    }

    internal static void Stretch(RectTransform element, Vector2 minimum, Vector2 maximum)
    {
        element.anchorMin = minimum;
        element.anchorMax = maximum;
        element.offsetMin = element.offsetMax = Vector2.zero;
    }
}
