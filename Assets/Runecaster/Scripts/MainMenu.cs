using System;
using TMPro;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[RequireComponent(typeof(GameSettings), typeof(SettingsPanelView))]
public sealed class MainMenu : MonoBehaviour
{
    public const string Brand = "Ruinweaver";
    public InputActionAsset battleBindings;
    public AudioMixer mixer;
    public AudioSource ambience;
    public AudioClip select;
    public Font titleFont;
    public Texture2D edgeShade;
    public Button StartButton { get; private set; }
    public Button SettingsButton { get; private set; }
    public Button QuitButton { get; private set; }

    GameSettings settings;
    CanvasGroup options;
    readonly TMP_Text[] labels = new TMP_Text[3];
    readonly string[] keys = { "startGame", "settings", "quitGame" };

    void Start()
    {
        settings = GetComponent<GameSettings>();
        settings.Initialize(battleBindings, mixer, select, (_, muted) => ambience.mute = muted);
        var viewport = SceneFlow.Current.Fit((RectTransform)transform);
        var shade = new GameObject("Left contrast gradient", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        shade.transform.SetParent(viewport, false);
        SceneFlow.Stretch(shade.rectTransform, Vector2.zero, Vector2.one);
        shade.texture = edgeShade;
        shade.raycastTarget = false;

        var group = Place(viewport, "Title and options", 144, 278, 720, 520);
        options = group.gameObject.AddComponent<CanvasGroup>();
        options.alpha = 0;
        var title = Text(group, Brand, 0, 0, 720, 166, 128, new Color(.98f, .86f, .64f));
        title.font = TMP_FontAsset.CreateFontAsset(titleFont);
        title.characterSpacing = 1.4f;
        var line = SceneFlow.Fill(Place(group, "Title rule", 6, 156, 355, 1), "Bronze", new Color(.71f, .54f, .3f, .85f));
        var gem = Place(group, "Title diamond", 365, 153, 8, 8);
        gem.localRotation = Quaternion.Euler(0, 0, 45);
        SceneFlow.Fill(gem, "Bronze", line.color);

        StartButton = Option(group, 0, () => Go(SceneFlow.Battle));
        SettingsButton = Option(group, 1, () => settings.Open());
        QuitButton = Option(group, 2, () => Go(null));
        GetComponent<SettingsPanelView>().Initialize(settings, viewport);
        settings.LanguageChanged += RefreshLanguage;
        settings.Changed += RefreshInput;
        RefreshLanguage();
        RefreshInput();
        ambience.Play();
    }

    void Update()
    {
        if (!settings || !options) return;
        options.alpha = Mathf.MoveTowards(options.alpha, 1, Time.unscaledDeltaTime * 2.5f);
        if (SceneFlow.Current && SceneFlow.Current.IsLeaving) ambience.volume = Mathf.MoveTowards(ambience.volume, 0, Time.unscaledDeltaTime);
    }

    void OnDestroy()
    {
        if (!settings) return;
        settings.LanguageChanged -= RefreshLanguage;
        settings.Changed -= RefreshInput;
    }

    void RefreshInput()
    {
        options.interactable = options.blocksRaycasts = !settings.IsOpen && !SceneFlow.Current.IsLeaving;
    }

    void RefreshLanguage()
    {
        for (int i = 0; i < labels.Length; i++)
        {
            labels[i].font = GameText.Sdf;
            labels[i].text = GameText.Get(keys[i]);
        }
    }

    void Go(string scene)
    {
        if (settings.IsOpen || SceneFlow.Current.IsLeaving) return;
        settings.Feedback();
        SceneFlow.Current.Go(scene);
        RefreshInput();
    }

    Button Option(RectTransform parent, int index, Action click)
    {
        var row = Place(parent, keys[index], 0, 214 + index * 70, 395, 60);
        var hit = SceneFlow.Fill(row, "Click area", Color.clear, true);
        var glyph = Place(row, "Focus diamond", 8, 24, 11, 11);
        glyph.localRotation = Quaternion.Euler(0, 0, 45);
        SceneFlow.Fill(glyph, "Gold", new Color(.89f, .71f, .43f));
        var label = labels[index] = Text(row, "", 31, 0, 360, 60, 33, new Color(.85f, .83f, .74f));
        var button = hit.gameObject.AddComponent<Button>();
        button.targetGraphic = label;
        button.transition = Selectable.Transition.None;
        var style = hit.gameObject.AddComponent<MenuOption>();
        style.Initialize(label, glyph);
        button.onClick.AddListener(click.Invoke);
        return button;
    }

    static RectTransform Place(RectTransform parent, string name, int x, int y, int width, int height)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }

    static TMP_Text Text(RectTransform parent, string text, int x, int y, int width, int height, int size, Color color)
    {
        var label = Place(parent, text, x, y, width, height).gameObject.AddComponent<TextMeshProUGUI>();
        label.text = text;
        label.font = GameText.Sdf;
        label.fontSize = size;
        label.color = color;
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.raycastTarget = false;
        return label;
    }
}

public sealed class MenuOption : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler, IPointerDownHandler, IPointerUpHandler
{
    TMP_Text label;
    RectTransform gem;
    Vector2 origin;
    Color resting;
    bool hovered, selected, pressed;
    float highlight;
    CanvasGroup group;

    public void Initialize(TMP_Text text, RectTransform marker)
    {
        label = text;
        resting = text.color;
        origin = text.rectTransform.anchoredPosition;
        gem = marker;
        gem.gameObject.SetActive(false);
        group = GetComponentInParent<CanvasGroup>();
    }

    void Update()
    {
        bool active = group.interactable && (hovered || selected);
        highlight = Mathf.MoveTowards(highlight, active ? 1 : 0, 12 * Time.unscaledDeltaTime);
        label.color = Color.Lerp(resting, new Color(1, .91f, .72f), highlight);
        label.rectTransform.anchoredPosition = origin + Vector2.right * (highlight * 8);
        label.rectTransform.localScale = Vector3.one * (pressed ? .96f : 1);
        gem.gameObject.SetActive(highlight > .08f);
        if (!group.interactable) pressed = false;
    }

    public void OnPointerEnter(PointerEventData e) => hovered = true;
    public void OnPointerExit(PointerEventData e) { hovered = false; pressed = false; }
    public void OnSelect(BaseEventData e) => selected = true;
    public void OnDeselect(BaseEventData e) => selected = false;
    public void OnPointerDown(PointerEventData e) => pressed = true;
    public void OnPointerUp(PointerEventData e) => pressed = false;
}
