using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

public sealed class AnimationSetPreview : MonoBehaviour
{
    public Animator actor;
    public AnimationClip[] clips;
    public Camera lens;
    public Vector3 centre, forward;
    public float modelHeight;
    public static readonly string[] Names = { "IdleCenter","IdleLeft","IdleRight","RuneCast","RuneCastLeft","RuneCastRight","RuneResonance","HitReact","Victory","Defeat" };
    static readonly string[] Labels = { "中待机","左待机","右待机","中投牌","左投牌","右投牌","共鸣","受击","胜利","败北" };
    PlayableGraph graph;
    AnimationPlayableOutput output;
    AnimationClipPlayable motion;
    int index;
    float clock, yaw=158, pitch=5, zoom=1;
    bool paused, slow, dragging;
    Font font;
    public int Selected => index;
    public float ClipTime => Mathf.Min(clock, clips[index].length);

    void OnEnable()
    {
        graph=PlayableGraph.Create("Character animation preview");
        graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
        output=AnimationPlayableOutput.Create(graph,"Authored clips",actor);
        graph.Play();
        font=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei","Yu Gothic","Arial"},24);
        SelectClip(0);
        PlaceCamera();
    }
    void OnDisable(){if(graph.IsValid())graph.Destroy();if(font)Destroy(font);}
    public void SelectClip(int next)
    {
        if(motion.IsValid()){
            output.SetSourcePlayable(Playable.Null);
            graph.DestroyPlayable(motion);
        }
        index=next;
        motion=AnimationClipPlayable.Create(graph,clips[index]);
        output.SetSourcePlayable(motion);
        motion.SetSpeed(0);
        paused=false;
        Sample(0);
    }
    public void Sample(float seconds)
    {
        clock=seconds;
        motion.SetTime(ClipTime);
        graph.Evaluate(0);
    }
    public void PlaceCamera()
    {
        var direction=Quaternion.AngleAxis(yaw,Vector3.up)*forward;
        float angle=pitch*Mathf.Deg2Rad;
        var arm=direction*Mathf.Cos(angle)+Vector3.up*Mathf.Sin(angle);
        lens.transform.SetPositionAndRotation(centre+arm*(modelHeight*2.65f),Quaternion.LookRotation(-arm,Vector3.up));
        // Reserve the lower part of the game view for the controls.
        lens.orthographicSize=modelHeight*Mathf.Max(.79f,.43f/lens.aspect)*zoom;
        lens.transform.position-=lens.transform.up*(lens.orthographicSize*.13f);
    }
    float UiScale => Mathf.Clamp(Mathf.Min(Screen.width/540f, Screen.height/700f),.45f,1.6f);
    void Update()
    {
#if ENABLE_LEGACY_INPUT_MANAGER
        for(int i=0;i<10;i++)
            if(Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha0+(i+1)%10)))SelectClip(i);
        if(Input.GetKeyDown(KeyCode.Space))SelectClip(index);
        if(Input.GetKeyDown(KeyCode.LeftArrow))SelectClip((index+9)%10);
        if(Input.GetKeyDown(KeyCode.RightArrow))SelectClip((index+1)%10);
        bool stage=Input.mousePosition.y>164*UiScale;
        if(Input.GetMouseButtonDown(0))dragging=stage;
        if(Input.GetMouseButtonUp(0))dragging=false;
        if(dragging){
            yaw+=Input.GetAxisRaw("Mouse X")*4;
            pitch=Mathf.Clamp(pitch-Input.GetAxisRaw("Mouse Y")*3,-6,48);
        }
        if(stage)zoom=Mathf.Clamp(zoom-Input.mouseScrollDelta.y*.07f,.42f,1.55f);
#endif
        PlaceCamera();
        if(!paused){
            float end=clips[index].length;
            float cycle=end+(clips[index].isLooping?0f:.65f);
            Sample((clock+Time.deltaTime*(slow?.5f:1f))%cycle);
        }
    }
    GUIStyle Style(int size, TextAnchor align, Color tint)
    {
        var style=new GUIStyle(GUI.skin.label){font=font,fontSize=size,alignment=align,padding=new RectOffset(2,2,0,0)};
        style.normal.textColor=tint;return style;
    }
    static void Fill(Rect r,Color color){GUI.color=color;GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=Color.white;}
    bool Button(Rect r,string text,bool active=false)
    {
        Fill(r,active?new Color(.23f,.36f,.37f):new Color(.14f,.18f,.21f));
        if(active)Fill(new Rect(r.x,r.yMax-2,r.width,2),new Color(.87f,.69f,.39f));
        GUI.Label(r,text,Style(15,TextAnchor.MiddleCenter,Color.white));
        return GUI.Button(r,GUIContent.none,GUIStyle.none);
    }
    void OnGUI()
    {
#if !ENABLE_LEGACY_INPUT_MANAGER
        var e=Event.current;
        if(e.type==EventType.KeyDown){
            int digit=(int)e.keyCode-(int)KeyCode.Alpha0;
            if(digit>=0 && digit<=9){SelectClip((digit+9)%10);e.Use();}
            else if(e.keyCode==KeyCode.Space){SelectClip(index);e.Use();}
            else if(e.keyCode==KeyCode.LeftArrow){SelectClip((index+9)%10);e.Use();}
            else if(e.keyCode==KeyCode.RightArrow){SelectClip((index+1)%10);e.Use();}
        }
        bool stage=e.mousePosition.y<Screen.height-164*UiScale;
        if(e.type==EventType.MouseDown && e.button==0)dragging=stage;
        if(e.type==EventType.MouseUp)dragging=false;
        if(e.type==EventType.MouseDrag && dragging){yaw+=e.delta.x*.35f;pitch=Mathf.Clamp(pitch+e.delta.y*.3f,-6,48);e.Use();}
        if(e.type==EventType.ScrollWheel && stage){zoom=Mathf.Clamp(zoom+e.delta.y*.025f,.42f,1.55f);e.Use();}
#endif
        float scale=UiScale;
        float width=Screen.width/scale, height=Screen.height/scale;
        var old=GUI.matrix;
        GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
        float bar=Mathf.Min(520,width-12), x=(width-bar)*.5f, y=height-155;
        Fill(new Rect(x,y,bar,149),new Color(.07f,.09f,.11f,.96f));
        GUI.Label(new Rect(x+10,y+4,bar-19,21),clips[index].name+"   "+ClipTime.ToString("0.00")+" / "+clips[index].length.ToString("0.00")+" s",Style(15,TextAnchor.MiddleLeft,new Color(.96f,.83f,.62f)));
        float cell=(bar-18)/5;
        for(int i=0;i<10;i++){
            var r=new Rect(x+8+(i%5)*cell,y+29+(i/5)*30,cell-3,27);
            if(Button(r,Labels[i],i==index))SelectClip(i);
        }
        string[] actions={paused?"播放":"暂停","重播",slow?"0.5×":"1×","正面","背面"};
        for(int i=0;i<actions.Length;i++){
            if(!Button(new Rect(x+8+i*cell,y+93,cell-3,24),actions[i],i==2&&slow))continue;
            switch(i){ case 0: paused=!paused;break; case 1:SelectClip(index);break;
                case 2:slow=!slow;break;case 3:yaw=14;pitch=4;break;case 4:yaw=158;pitch=5;break;}
        }
        GUI.Label(new Rect(x+9,y+122,bar-18,22),"拖动旋转  ·  滚轮缩放  ·  数字键 1–0 选动作  ·  空格重播",Style(13,TextAnchor.MiddleCenter,new Color(.76f,.80f,.81f)));
        GUI.matrix=old;
    }
}
