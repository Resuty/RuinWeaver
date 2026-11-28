using System.Collections.Generic;
using UnityEngine;

public sealed class ArcRuneRail : MonoBehaviour
{
    public GameObject[] tabletPrefabs;
    public Transform emitter;
    readonly List<Transform> cards = new();
    readonly List<Vector3> places = new();
    readonly List<int> kinds = new();
    public int KindAt(int index)=>kinds[index];
    public bool Match(out int first,out int count){
        for(first=0;first<kinds.Count;first+=count){
            count=1;
            while(first+count<kinds.Count && kinds[first+count]==kinds[first])count++;
            if(count>=3)return true;
        }
        count=0;return false;
    }
    public void Illuminate(int first,int count,Color color){
        var block=new MaterialPropertyBlock();block.SetColor("_BaseColor",color*1.7f);
        for(int i=first;i<first+count;i++){
            cards[i].localScale*=1.12f;
            foreach(var r in cards[i].GetComponentsInChildren<Renderer>())r.SetPropertyBlock(block);
        }
    }
    public int Count => cards.Count;
    public Vector3 Entry => transform.TransformPoint(new Vector3(0,.20f,0));

    public void Arrange(IReadOnlyList<int> runes)
    {
        if(runes.Count>9)throw new System.ArgumentOutOfRangeException(nameof(runes));
        foreach(var card in cards)if(card)Destroy(card.gameObject);
        cards.Clear();places.Clear();kinds.Clear();
        for(int i=0;i<runes.Count;i++)Add(i,runes[i],false);
        Layout();
        for(int i=0;i<cards.Count;i++)cards[i].localPosition=places[i];
    }
    public void Insert(int index,int rune){
        if(cards.Count>=9)throw new System.InvalidOperationException("The ninth slot is occupied.");
        Add(index,rune,true);Layout();
    }
    void Add(int index,int rune,bool arriving){
        var card=Instantiate(tabletPrefabs[rune],transform).transform;
        card.localScale=Vector3.one*.78f;
        card.localPosition=arriving ? transform.InverseTransformPoint(Entry) : Vector3.zero;
        cards.Insert(index,card);places.Insert(index,Vector3.zero);kinds.Insert(index,rune);
    }
    public void ClearRange(int first,int count){
        for(int i=first;i<first+count;i++)Destroy(cards[i].gameObject);
        cards.RemoveRange(first,count);places.RemoveRange(first,count);kinds.RemoveRange(first,count);Layout();
    }
    void Layout(){
        for(int i=0;i<cards.Count;i++){
            float a=(i-(cards.Count-1)*.5f)*.24f;
            places[i]=new Vector3(.66f*Mathf.Sin(a),.113f+.064f*(1-Mathf.Cos(a)),.21f*(1-Mathf.Cos(a)));
            cards[i].localRotation=Quaternion.Euler(-9,Mathf.Rad2Deg*a*.32f,0);
        }
    }
    void Update(){
        float t=1-Mathf.Exp(-Time.deltaTime*20);
        for(int i=0;i<cards.Count;i++)cards[i].localPosition=Vector3.Lerp(cards[i].localPosition,places[i],t);
    }
}
