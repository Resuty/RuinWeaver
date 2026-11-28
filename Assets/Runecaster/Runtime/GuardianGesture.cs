using System.Collections.Generic;
using UnityEngine;

public sealed class GuardianGesture : MonoBehaviour
{
    public int kind;
    public Material ink;
    readonly List<LineRenderer> layers=new();
    float age;
    static readonly Color[] Tones={new Color(1,.34f,.17f),new Color(.80f,.69f,.48f),new Color(.30f,1,.75f),new Color(1,.67f,.23f),new Color(.64f,.62f,.50f)};
    void Awake(){
        int count=kind==4?9:kind==1?8:kind==2?3:2;
        for(int j=0;j<count;j++){
            var obj=new GameObject("Energy contour");obj.transform.SetParent(transform,false);
            var line=obj.AddComponent<LineRenderer>();line.sharedMaterial=ink;line.useWorldSpace=false;
            int points=kind==1||kind==4?4:42;line.positionCount=points;
            for(int i=0;i<points;i++){
                float t=(float)i/(points-1),a=t*Mathf.PI*(kind==0?1.26f:2)+j*.062f;
                Vector3 p;
                if(kind==0)p=new Vector3(Mathf.Cos(a-.55f)*.96f,(t-.5f)*.55f+j*.055f,Mathf.Sin(a-.55f)*.62f);
                else if(kind==1||kind==4){float ang=j*2.4f+(i%2)*.19f;p=new Vector3(Mathf.Cos(ang)*t,.02f+(kind==4?Mathf.Sin(t*2.0f)*.5f:0),Mathf.Sin(ang)*t);}
                else if(kind==2)p=Quaternion.Euler(12+j*56,j*48,0)*new Vector3(Mathf.Cos(a)*.77f,Mathf.Sin(a)*.77f,0);
                else p=new Vector3(Mathf.Cos(a)*.79f,j*.12f,Mathf.Sin(a)*.79f);
                line.SetPosition(i,p);
            }
            line.startWidth=kind==0?.075f:.029f;line.endWidth=kind==2?.029f:.009f;layers.Add(line);
        }
    }
    void LateUpdate(){
        age+=Time.deltaTime;float t=Mathf.Clamp01(age/(kind==2?.87f:.49f));
        transform.localScale=Vector3.one*Mathf.Lerp(.30f,1.15f,Mathf.Sqrt(t));
        var c=Tones[kind];c.a=1-Mathf.SmoothStep(0,1,t);
        foreach(var l in layers){l.startColor=l.endColor=c;l.enabled=t<.995f;}
    }
}
