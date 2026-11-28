using UnityEngine;

[CreateAssetMenu(
    fileName = "RuneData",
    menuName = "Runecaster/Rune Data"
)]
public class RuneData : ScriptableObject
{
    [SerializeField] private RuneType type;
    [SerializeField] private string displayName;
    [SerializeField] private int baseDamage;
    [SerializeField] private Color runeColor;
    [SerializeField] private GameObject cardPrefab;
    [SerializeField] private Sprite icon;

    // TODO：编写六个公开只读属性
    public RuneType Type => type;
    public string DisplayName => displayName;
    public int BaseDamage => baseDamage;
    public Color RuneColor => runeColor;
    public GameObject CardPrefab => cardPrefab;
    public Sprite Icon => icon;
}