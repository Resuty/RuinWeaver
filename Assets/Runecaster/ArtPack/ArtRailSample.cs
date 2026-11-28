using UnityEngine;

// Populates the example scene. The reusable rail prefab accepts its sequence from the caller.
public sealed class ArtRailSample : MonoBehaviour
{
    public ArcRuneRail[] rails;
    void Start()
    {
        for(int row=0;row<rails.Length;row++)
        {
            var sequence=new int[8];
            for(int i=0;i<sequence.Length;i++)sequence[i]=(i+row)%3;
            if(rails[row].Count==0)rails[row].Arrange(sequence);
        }
    }
}
