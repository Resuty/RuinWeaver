using System.Collections.Generic;
using UnityEngine;

// Camera-facing engraved glyphs keep small projectiles legible at the battle camera distance.
public sealed class RuneFlare : MonoBehaviour
{
    public int family;
    public Material ink;
    readonly List<LineRenderer> strokes=new();
    Transform plane;
    Camera lens;
    float age;
    static readonly Color[] Tints={new Color(1,.21f,.07f),new Color(.14f,1,.67f),new Color(1,.62f,.10f)};
    void Awake(){
        lens=Camera.main;plane=new GameObject("Luminous inscription").transform;plane.SetParent(transform,false);
        if(family==0){
            Stroke(new[]{new Vector3(-.28f,-.33f),new Vector3(.025f,.015f),new Vector3(-.085f,.025f),new Vector3(.25f,.35f)},.045f);
            Stroke(new[]{new Vector3(-.23f,.12f),new Vector3(-.08f,.055f)},.020f);
        }else if(family==1){
            Ring(.32f,8,.028f);Ring(.21f,4,.023f);
        }else{
            Stroke(new[]{new Vector3(0,-.32f),new Vector3(.015f,.015f),new Vector3(-.18f,.18f),new Vector3(-.19f,.33f)},.034f);
            Stroke(new[]{new Vector3(.015f,.015f),new Vector3(.17f,.18f),new Vector3(.18f,.30f)},.032f);
            Stroke(new[]{new Vector3(.015f,.015f),new Vector3(0,.35f)},.023f);
        }
        for(int i=0;i<8;i++){
            float a=i*Mathf.PI*.25f+.17f;var dir=new Vector3(Mathf.Cos(a),Mathf.Sin(a));
            Stroke(new[]{dir*.35f,dir*(.46f+i%3*.04f)},.012f);
        }
    }
    void Ring(float radius,int count,float width){
        var p=new Vector3[count+1];for(int i=0;i<=count;i++){float a=i*2*Mathf.PI/count;p[i]=new Vector3(Mathf.Sin(a)*radius,Mathf.Cos(a)*radius);}
        Stroke(p,width);
    }
    void Stroke(Vector3[] p,float width){
        var go=new GameObject("Stroke");go.transform.SetParent(plane,false);var line=go.AddComponent<LineRenderer>();
        line.sharedMaterial=ink;line.useWorldSpace=false;line.alignment=LineAlignment.View;line.numCornerVertices=2;
        line.startWidth=width;line.endWidth=width*.75f;line.positionCount=p.Length;line.SetPositions(p);
        line.startColor=line.endColor=Tints[family];strokes.Add(line);
    }
    void LateUpdate(){
        age+=Time.deltaTime;float t=Mathf.Clamp01(age/.44f);
        if(lens)plane.rotation=lens.transform.rotation*Quaternion.AngleAxis((family==1?30:9)*t,Vector3.forward);
        plane.localScale=Vector3.one*Mathf.Lerp(.32f,1.16f,Mathf.Sqrt(t));
        var tint=Tints[family];tint.a=1-Mathf.SmoothStep(0,1,t);
        foreach(var line in strokes){line.startColor=line.endColor=tint;line.enabled=t<.99f;}
    }
}
