using UnityEngine;

[CreateAssetMenu(menuName = "Runecaster/Rune Sound Set")]
public sealed class RuneSoundSet : ScriptableObject
{
    public AudioClip[] links = new AudioClip[3];
    public AudioClip charge, shatter, gather, launch;
    public AudioClip[] impacts = new AudioClip[3];
    [Tooltip("Ascending pentatonic degrees, six separately rendered mallet strikes.")]
    public AudioClip[] notes = new AudioClip[6];
    public AudioClip Link(int i) => links != null && links.Length>0 ? links[Mathf.Min(i,links.Length-1)] : null;
    public AudioClip NextStrike(ref int index)
    {
        if (impacts == null || impacts.Length == 0) return null;
        var clip = impacts[index % impacts.Length];
        index = (index+1) % impacts.Length;
        return clip;
    }
    public AudioClip Note(int i) => notes != null && i<notes.Length ? notes[i] : null;
    public AudioClip lift, chord, close, doubleClose, crown;
}