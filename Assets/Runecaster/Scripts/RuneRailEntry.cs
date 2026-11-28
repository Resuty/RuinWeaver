using UnityEngine;

public class RuneRailEntry
{
    public RuneData Data { get; }
    public GameObject Card { get; }

    public RuneRailEntry(RuneData data, GameObject card)
    {
        Data = data;
        Card = card;
    }
}