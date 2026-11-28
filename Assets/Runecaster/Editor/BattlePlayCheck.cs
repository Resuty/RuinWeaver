using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object=UnityEngine.Object;

public static class BattlePlayCheck
{
    static BattleHud hud;
    static BattleResolver battle;
    static RuneQueue deck;
    static RuneTrayView tray;
    static Keyboard keys;
    static Mouse mouse;
    static int draws, matches, impacts, turns, maxCombo, shields, errors;
    static int[] byTarget=new int[3], firstBurst=new int[3];
    static bool trackResonance; static int burstNumber;
    static RuneData[] types;
    static readonly Key[] bindings={Key.Q,Key.W,Key.E};
    static readonly string[] names={"Crack","Seal","Resonance"};
    static RuneRail Rail(int i)=>battle.Enemies[i].GetComponentInChildren<RuneRail>();
    static T Field<T>(object o,string n)=>(T)o.GetType().GetField(n,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(o);
    static void Check(bool yes,string msg){if(!yes)throw new Exception(msg);}

    [MenuItem("Tools/Runecaster/Play Mode Battle Checks")]
    public static void Run()
    {
        if(!Application.isPlaying)throw new Exception("Enter BattleScene Play Mode first.");
        var view=EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView"));
        var sizesType=typeof(EditorWindow).Assembly.GetType("UnityEditor.GameViewSizes");
        var sizes=typeof(ScriptableSingleton<>).MakeGenericType(sizesType).GetProperty("instance").GetValue(null);
        var group=sizesType.GetMethod("GetGroup").Invoke(sizes,new object[]{GameViewSizeGroupType.Standalone});
        var labels=(string[])group.GetType().GetMethod("GetDisplayTexts").Invoke(group,null);
        int hd=Array.FindIndex(labels,l=>l.Contains("1920x1080")||l.Contains("1920×1080"));
        if(hd>=0)view.GetType().GetProperty("selectedSizeIndex",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).SetValue(view,hd);
        view.Focus();
        var host=new GameObject("Play check clock"); Object.DontDestroyOnLoad(host);
        host.AddComponent<RuneFlight>().StartCoroutine(Drive());
    }
    static IEnumerator Drive()
    {
        var stack=new Stack<IEnumerator>();stack.Push(Suite());
        bool pass=true; errors=0;
        Application.logMessageReceived+=Log;
        while(stack.Count>0)
        {
            object wait=null;
            try
            {
                var e=stack.Peek();
                if(!e.MoveNext()){stack.Pop();continue;}
                if(e.Current is IEnumerator nested){stack.Push(nested);continue;}
                wait=e.Current;
            }
            catch(Exception ex){Debug.LogError("RUNE_QA_FAIL "+ex);pass=false;break;}
            yield return wait;
        }
        Application.logMessageReceived-=Log;
        if(keys!=null && keys.added)InputSystem.RemoveDevice(keys);
        if(mouse!=null && mouse.added)InputSystem.RemoveDevice(mouse);
        Time.timeScale=1;
        if(pass && errors==0)Debug.Log("RUNE_QA_PASS");
        else Debug.LogError("RUNE_QA_ERRORS "+errors);
    }
    static void Log(string message,string trace,LogType type)
    {if(type==LogType.Exception || type==LogType.Error)errors++;}
    static IEnumerator Frames(int n=2){for(int i=0;i<n;i++)yield return null;}
    static IEnumerator Until(Func<bool> test,string msg,float limit=14)
    {
        float end=Time.realtimeSinceStartup+limit;
        while(!test()){Check(Time.realtimeSinceStartup<end,msg);yield return null;}
    }
    static IEnumerator KeyPress(Key key)
    {
        InputSystem.QueueStateEvent(keys,new KeyboardState(key));yield return Frames(2);
        InputSystem.QueueStateEvent(keys,new KeyboardState());yield return Frames(2);
    }
    static IEnumerator Click(Vector2 p)
    {
        InputSystem.QueueStateEvent(mouse,new MouseState{position=p+new Vector2(3,2)});yield return Frames(2);
        var s=new MouseState{position=p};
        InputSystem.QueueStateEvent(mouse,s);yield return Frames(2);
        InputSystem.QueueStateEvent(mouse,s.WithButton(MouseButton.Left));yield return Frames(2);
        InputSystem.QueueStateEvent(mouse,s.WithButton(MouseButton.Left,false));yield return Frames(2);
    }
    static void Bind()
    {
        hud=Object.FindFirstObjectByType<BattleHud>();
        battle=hud.resolver;deck=hud.audioView.queue;tray=Object.FindFirstObjectByType<RuneTrayView>();
        draws=matches=impacts=turns=maxCombo=shields=0;Array.Clear(byTarget,0,3);
        deck.Drawn+=()=>draws++;
        battle.Matched+=(h,d,n,c)=>{if(trackResonance)burstNumber++;matches++;maxCombo=Math.Max(maxCombo,c);};
        battle.OrbImpact+=(h,c)=>{impacts++;int i=Array.IndexOf(battle.Enemies.ToArray(),h);byTarget[i]++;if(trackResonance && burstNumber==1)firstBurst[i]++;};
        hud.thrower.Settled+=r=>turns++;
        foreach(var h in battle.Enemies)h.Changed+=(source,loss,shield)=>{if(shield<0)shields++;};
    }
    static IEnumerator Begin()
    {
        yield return Frames(3);Bind();
        Check(battle.Enemies.All(h=>h.CurrentHP==48 && h.Shield==0 && h.GetComponentInChildren<RuneRail>().Entries.Count==4),"initial enemy state");
        Check(battle.Player.CurrentHP==48 && deck.GetPreview().Count==5 && !hud.thrower.CanThrow,"initial player state");
        var bag=Field<Queue<RuneData>>(deck,"queue");
        Check(bag.Count==9 && bag.GroupBy(d=>d.Type).All(g=>g.Count()==3),"bag");
        yield return Click(RectTransformUtility.WorldToScreenPoint(null,hud.action.transform.position));
        if (!hud.thrower.CanThrow)
        {
            var module=Object.FindFirstObjectByType<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            var es=UnityEngine.EventSystems.EventSystem.current;
            Debug.Log("RUNE_INPUT_DIAG focus="+Application.isFocused+" es="+es.isFocused+" point="+module.point.action.ReadValue<Vector2>()+" mouse="+mouse.position.ReadValue()+" click="+module.leftClick.action.enabled+" ray="+module.GetLastRaycastResult(mouse.deviceId).gameObject+" button="+hud.action.transform.position);
        }
        yield return Until(()=>hud.thrower.CanThrow,"start button");
    }
    static IEnumerator Throw(bool click=false)
    {
        int turn=turns,previous=draws;
        if(click)yield return Click(tray.ScreenPoint(0));else yield return KeyPress(Key.Space);
        yield return Until(()=>turns==turn+1,"throw settlement, draws="+draws+" turn="+turn+" busy="+hud.thrower.Busy);
        Check(draws==previous+1 && !hud.thrower.Busy,"unlock or queue");
    }
    static void Seed(int target,int[] source,int next)
    {
        var rail=Rail(target);
        var list=Field<List<RuneRailEntry>>(rail,"entries");
        rail.ClearRail();
        for(int i=0;i<source.Length;i++)
        {
            var d=types[source[i]];var obj=Object.Instantiate(d.CardPrefab,rail.transform);
            obj.transform.localPosition=rail.GetSlotLocalPosition(i,source.Length);
            obj.transform.localRotation=Quaternion.Euler(0,180,0);obj.transform.localScale*=2.2f;list.Add(new RuneRailEntry(d,obj));
        }
        var q=Field<Queue<RuneData>>(deck,"queue");q.Clear();q.Enqueue(types[next]);
        for(int i=0;i<8;i++)q.Enqueue(types[i%3]);
        Object.FindFirstObjectByType<RuneHandView>().RefreshCard();
    }
    static IEnumerator Reload()
    {
        SceneManager.LoadScene(BattleRelease.Scene.Replace("Assets/Scenes/","").Replace(".unity",""));
        yield return Frames(4);yield return Begin();
    }
    static IEnumerator Suite()
    {
        keys=InputSystem.AddDevice<Keyboard>();mouse=InputSystem.AddDevice<Mouse>();
        types=names.Select(n=>AssetDatabase.LoadAssetAtPath<RuneData>("Assets/Runecaster/Data/Runes/"+n+".asset")).ToArray();
        Time.timeScale=1;
        yield return Begin();
        Debug.Log("RUNE_QA_VIEW "+Screen.width+"x"+Screen.height+" hero "+hud.resolver.Player.GetComponentInChildren<Animator>().GetBoneTransform(HumanBodyBones.LeftFoot).position);
        Directory.CreateDirectory("Builds/Verification");
        for(int i=0;i<3;i++)
        {
            yield return KeyPress(bindings[i]);Check(hud.selector.CurrentIndex==i,"QWE "+i);
            yield return new WaitForSeconds(.37f);
            ScreenCapture.CaptureScreenshot(Path.GetFullPath("Builds/Verification/Target-"+"QWE"[i]+".png"));
            yield return Frames(2);
        }
        Vector2 enemyPoint=Camera.main.WorldToScreenPoint(battle.Enemies[0].transform.Find("HitAnchor").position);
        yield return Click(enemyPoint);Check(hud.selector.CurrentIndex==0,"mouse enemy at "+enemyPoint);
        yield return Click(tray.ScreenPoint(2));Check(draws==0 && !hud.thrower.Busy,"preview click changed deck");
        Seed(0,new[]{0,0,1,1,0},1);
        int initial=battle.Enemies[0].GetComponent<EnemyIntentController>().RemainingThrows;
        yield return Throw(true);
        Check(maxCombo>=2 && byTarget[0]>=13 && battle.Enemies[0].CurrentHP<=9,"seal + crack chain");
        Check(battle.Enemies[0].GetComponent<EnemyIntentController>().RemainingThrows==initial,"seal delay or extra clock");
        Debug.Log("RUNE_QA_CHAIN combo="+maxCombo+" Qhp="+battle.Enemies[0].CurrentHP+" orbs="+byTarget[0]+" clock="+initial);
        yield return KeyPress(Key.W);Seed(1,new[]{0,2,2,1},2);
        Array.Clear(byTarget,0,3);Array.Clear(firstBurst,0,3);trackResonance=true;burstNumber=0;
        yield return Throw();
        trackResonance=false;
        Check(firstBurst.SequenceEqual(new[]{2,4,2}),"resonance split: "+string.Join(",",firstBurst));
        Debug.Log("RUNE_QA_RESONANCE "+string.Join(",",byTarget)+" hp "+string.Join(",",battle.Enemies.Select(h=>h.CurrentHP)));
        yield return KeyPress(Key.E);
        Seed(2,new[]{0,1,2,0,1,0,2,1},2);
        yield return Throw();
        Check(Rail(2).Entries.Select(x=>(int)x.Data.Type).SequenceEqual(new[]{1,2,0,2,1,0,2,1}),"ninth left discard");
        Check(RuneDamageCalculator.CalculatePrimaryDamage(types[0],4,12)==40,"combo cap and four match");
        Debug.Log("RUNE_QA_OVERFLOW_OK");
        yield return Reload();
        battle.Enemies[1].AddShield(18); Seed(1,new[]{1,0,0,2},0);yield return Throw();
        Check(battle.Enemies[1].Shield==0 && battle.Enemies[1].CurrentHP==48 && Rail(1).Entries.Count==2,"shield-only hit created bonus rune");
        Debug.Log("RUNE_QA_SHIELD 18 shield absorbed, 0 HP lost, no bonus. Resonance first burst Q/W/E 2/4/2");
        Time.timeScale=4;
        for(int round=0;round<2;round++)
        {
            if(round==0)yield return Reload();
            bool win=round==0;UnityEngine.Random.InitState(win?1219:768);
            int deadChecks=0;
            for(int move=0;move<175 && battle.GetBattleResult()==BattleResult.Ongoing;move++)
            {
                int best=Choose(win);
                yield return KeyPress(bindings[best]);yield return Throw();
                int dead=Array.FindIndex(battle.Enemies.ToArray(),h=>h.IsDead);
                if(dead>=0 && battle.GetBattleResult()==BattleResult.Ongoing)
                {
                    yield return KeyPress(bindings[dead]);Check(hud.selector.CurrentIndex!=dead,"selected dead guard");deadChecks++;
                }
                if(move%10==0)Debug.Log("RUNE_QA_RUN "+round+" move "+move+" hp="+battle.Player.CurrentHP+" enemies="+string.Join(",",battle.Enemies.Select(h=>h.CurrentHP)));
            }
            var expected=win?BattleResult.Victory:BattleResult.Defeat;
            Check(battle.GetBattleResult()==expected,"natural outcome "+battle.GetBattleResult()+" wanted "+expected);
            yield return Until(()=>hud.overlay.activeSelf,"result screen");
            int end=draws;yield return KeyPress(Key.Space);Check(end==draws && !hud.thrower.RequestThrow(),"end lock");
            Debug.Log("RUNE_QA_END "+expected+" throws="+turns+" matches="+matches+" orbs="+impacts+" shields="+shields+" deadChecks="+deadChecks);
            var previous=hud;
            yield return Click(RectTransformUtility.WorldToScreenPoint(null,hud.action.transform.position));
            yield return Until(()=>!previous,"retry reload");yield return Begin();
        }
    }
    static int Choose(bool win)
    {
        var preview=deck.GetPreview().Select(d=>(int)d.Type).ToArray();
        var rows=Enumerable.Range(0,3).Select(i=>Rail(i).Entries.Select(e=>(int)e.Data.Type).ToList()).ToArray();
        var alive=battle.Enemies.Select(h=>!h.IsDead).ToArray();
        float best=float.NegativeInfinity;int choice=-1;
        for(int i=0;i<3;i++)if(alive[i])
        {
            var result=Sim(rows[i],preview[0],out float score);
            var saved=rows[i];rows[i]=result;
            float value=win ? score+Search(rows,alive,preview,1,3)+.4f*(48-battle.Enemies[i].CurrentHP)/48f :
                -score-Search(rows,alive,preview,1,2)*.25f+(i==2?.06f:0);
            rows[i]=saved;if(value>best){best=value;choice=i;}
        }
        return choice;
    }
    static float Search(List<int>[] rows,bool[] alive,int[] cards,int depth,int max)
    {
        if(depth>max)return 0;
        float best=0;
        for(int i=0;i<3;i++)if(alive[i])
        {
            var saved=rows[i];rows[i]=Sim(saved,cards[depth],out float score);
            best=Mathf.Max(best,score+Search(rows,alive,cards,depth+1,max));rows[i]=saved;
        }
        return best*.72f;
    }
    static List<int> Sim(List<int> row,int card,out float score)
    {
        var list=new List<int>(row);list.Insert(list.Count/2,card);score=0;
        for(int start=0;start<list.Count;)
        {
            int end=start+1;
            while(end<list.Count && list[end]==list[start])end++;
            if(end-start>=3){score+=types[list[start]].BaseDamage+(list[start]==2?7:0)+4*(end-start-3);list.RemoveRange(start,end-start);start=0;}
            else start=end;
        }
        if(list.Count>8)list.RemoveAt(0);
        return list;
    }
}