using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;
using Process=System.Diagnostics.Process;
using ProcessStartInfo=System.Diagnostics.ProcessStartInfo;

// A deterministic Play Mode fixture. Only live scene instances are seeded.
public static class CombatFeelCheck
{
    const int Fps=30;
    const BindingFlags Private=BindingFlags.NonPublic|BindingFlags.Instance;
    static BattleHud hud;
    static RuneData[] types;
    static bool done;
    static int maxHits, frames, overlaps, strikes, launched, heavyCount, contacts, ends, feedbackFrames;
    static float start;
    static List<int> pitches=new List<int>(), local=new List<int>();
    static HashSet<CombatHealth> matched=new HashSet<CombatHealth>();
    static List<CombatCue> sequence=new List<CombatCue>();
    static int breaks, kills, absorptions;
    static bool wrongFrame, sawDeathBlend, alternateMix;
    static int fatalFrame, hitsAfterDeath;
    static Unity.Cinemachine.CinemachineBrain brain;

    [MenuItem("Tools/Runecaster/Record Combat Feel Check")]
    public static void Run() => Record(false);
    [MenuItem("Tools/Runecaster/Record Crystal Comparison")]
    public static void RecordOtherMix() => Record(true);

    static void Record(bool alternate)
    {
        if (!Application.isPlaying) throw new Exception("Enter BattleScene Play Mode first.");
        EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();
        hud=Object.FindFirstObjectByType<BattleHud>();
        if(!hud || hud.thrower.Busy || hud.overlay.activeSelf) throw new Exception("Use a fresh BattleScene Play session.");
        alternateMix=alternate;
        if(alternate)
        {
            const string path="Assets/Runecaster/Production/Audio/";
            hud.audioView.runeSounds=AssetDatabase.LoadAssetAtPath<RuneSoundSet>(path+"RuneSets/Crystal.asset");
        }
        brain=hud.worldCamera.GetComponent<Unity.Cinemachine.CinemachineBrain>();
        fatalFrame=-1; hitsAfterDeath=0; sawDeathBlend=false;
        done=false; maxHits=overlaps=strikes=launched=heavyCount=contacts=ends=frames=feedbackFrames=breaks=kills=absorptions=0; wrongFrame=false;
        types=new[]{"Crack","Seal","Resonance"}.Select(n=>AssetDatabase.LoadAssetAtPath<RuneData>("Assets/Runecaster/Data/Runes/"+n+".asset")).ToArray();
        hud.StartCoroutine(RecordAtGameResolution());
    }

    static IEnumerator RecordAtGameResolution()
    {
        var view=EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView"));
        var sizesType=typeof(EditorWindow).Assembly.GetType("UnityEditor.GameViewSizes");
        var sizes=typeof(ScriptableSingleton<>).MakeGenericType(sizesType).GetProperty("instance").GetValue(null);
        var group=sizesType.GetMethod("GetGroup").Invoke(sizes,new object[]{GameViewSizeGroupType.Standalone});
        var labels=(string[])group.GetType().GetMethod("GetDisplayTexts").Invoke(group,null);
        int hd=Array.FindIndex(labels,l=>l.Contains("1920x1080")||l.Contains("1920×1080"));
        var selected=view.GetType().GetProperty("selectedSizeIndex",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic);
        int previous=(int)selected.GetValue(view);
        if(hd>=0) selected.SetValue(view,hd);
        view.Focus();

        try
        {
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            hud.StartCoroutine(Test());
            yield return Capture();
        }
        finally { if(view) selected.SetValue(view,previous); }
    }

    [MenuItem("Tools/Runecaster/Record Rune Sound Comparison")]
    public static void RecordSoundComparison()
    {
        if(!Application.isPlaying) throw new Exception("Enter BattleScene Play Mode first.");
        hud=Object.FindFirstObjectByType<BattleHud>();
        if(!hud || hud.thrower.Busy || hud.overlay.activeSelf)throw new Exception("Start a fresh BattleScene Play session.");
        EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();
        types=new[]{"Crack","Seal","Resonance"}.Select(n=>AssetDatabase.LoadAssetAtPath<RuneData>("Assets/Runecaster/Data/Runes/"+n+".asset")).ToArray();
        done=false;
        hud.StartCoroutine(WriteComparison());
        hud.StartCoroutine(CompareTimbres());
    }

    static IEnumerator CompareTimbres()
    {
        hud.audioView.music.mute=true;hud.audioView.effects.mute=true;
        var original=hud.audioView.runeSounds;
        hud.resolver.Presented+=Observe;
        try
        {
            foreach(var name in new[]{"Bronze","Crystal"})
            {
                hud.audioView.runeSounds=AssetDatabase.LoadAssetAtPath<RuneSoundSet>("Assets/Runecaster/Production/Audio/RuneSets/"+name+".asset");
                RailSeed(1,1,0,0,2);
                yield return Throw(1,0);
                Require(strikes==6 && hud.audioView.TurnMatches==1,"isolated sound comparison");
                yield return new WaitForSeconds(.65f);
            }
        }
        finally
        {
            hud.audioView.runeSounds=original;
            hud.audioView.music.mute=false;hud.audioView.effects.mute=false;
            hud.resolver.Presented-=Observe; done=true;
        }
    }
    static IEnumerator WriteComparison()
    {
        int captureRate=Time.captureFramerate;Time.captureFramerate=30;
        var path=Path.GetFullPath("Builds/Verification/RuneSoundComparison.wav");
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        int channels=AudioSettings.speakerMode==AudioSpeakerMode.Mono ? 1 : 2;
        int rate=AudioSettings.outputSampleRate;
        Require(AudioRenderer.Start(),"cannot capture sound comparison");
        try
        {
            using var w=new BinaryWriter(File.Create(path));
            void Tag(string tag)=>w.Write(System.Text.Encoding.ASCII.GetBytes(tag));
            Tag("RIFF"); w.Write(0); Tag("WAVE");Tag("fmt ");w.Write(16);w.Write((short)1);
            w.Write((short)channels);w.Write(rate);w.Write(rate*channels*2);w.Write((short)(channels*2));w.Write((short)16);Tag("data");w.Write(0);
            var frame=new WaitForEndOfFrame();
            for(int i=0;!done && i<450;i++)
            {
                yield return frame;
                using var data=new NativeArray<float>(AudioRenderer.GetSampleCountForCaptureFrame()*channels,Allocator.Temp);
                AudioRenderer.Render(data);
                foreach(float sample in data)w.Write((short)Mathf.RoundToInt(Mathf.Clamp(sample,-1,1)*32767));
            }
            Require(done,"sound comparison timed out");
            int length=(int)w.BaseStream.Length;
            w.Seek(4,SeekOrigin.Begin);w.Write(length-8);w.Seek(40,SeekOrigin.Begin);w.Write(length-44);
            Debug.Log("RUNE_TIMBRE_AB Bronze then Crystal; frames="+((length-44)/(2*channels)));
        }
        finally {AudioRenderer.Stop();Time.captureFramerate=captureRate;}
    }

    [MenuItem("Tools/Runecaster/Check Music Loop Boundaries")]
    public static void CheckLoops()
    {
        hud=Object.FindFirstObjectByType<BattleHud>();
        if (!Application.isPlaying || !hud || hud.thrower.Busy || hud.overlay.activeSelf) throw new Exception("Start a fresh Play Mode session.");
        hud.StartCoroutine(LoopBoundaries());
    }
    static IEnumerator LoopBoundaries()
    {
        var music=hud.audioView.music;
        var original=music.clip;
        bool muted=hud.audioView.effects.mute;
        int captureRate=Time.captureFramerate;
        hud.audioView.effects.mute=true;
        Time.captureFramerate=30;
        Require(AudioRenderer.Start(),"cannot capture loop test");
        try
        {
            string name=music.clip.name;
            Require(name=="Combo_Ricochet","formal music assignment");
            {
                music.Play();
                music.timeSamples=music.clip.samples-music.clip.frequency/3;
                int previous=music.timeSamples, wrap=-1;
                var levels=new List<float>();
                for(int i=0;i<35;i++)
                {
                    yield return new WaitForEndOfFrame();
                    int channels=AudioSettings.speakerMode==AudioSpeakerMode.Mono ? 1 : 2;
                    using(var samples=new NativeArray<float>(AudioRenderer.GetSampleCountForCaptureFrame()*channels,Allocator.Temp))
                    {
                        AudioRenderer.Render(samples);
                        float sum=0;foreach(float value in samples)sum+=value*value;
                        levels.Add(Mathf.Sqrt(sum/Mathf.Max(1,samples.Length)));
                    }
                    int now=music.timeSamples;
                    if(now<previous-music.clip.frequency) wrap=i;
                    previous=now;
                }
                Require(wrap>=2 && wrap+2<levels.Count && music.isPlaying,"missing music wrap "+name+" "+wrap);
                float quiet=levels.GetRange(wrap-2,5).Min();
                Require(quiet>.002f,"dropout at loop boundary "+name);
                Debug.Log("RUNE_MUSIC_LOOP "+name+" wrapFrame="+wrap+" min RMS dBFS="+(20*Mathf.Log10(quiet)).ToString("F1"));
            }
        }
        finally
        {
            AudioRenderer.Stop(); Time.captureFramerate=captureRate;
            hud.audioView.effects.mute=muted;music.clip=original;music.Play();
        }
    }

    [MenuItem("Tools/Runecaster/Check Victory Audio")]
    public static void VictoryAudio() => CheckEnd(true);
    [MenuItem("Tools/Runecaster/Check Defeat Audio")]
    public static void DefeatAudio() => CheckEnd(false);
    static void CheckEnd(bool win)
    {
        hud=Object.FindFirstObjectByType<BattleHud>();
        if(!Application.isPlaying || !hud || hud.thrower.Busy || hud.overlay.activeSelf) throw new Exception("Start a fresh Play Mode session.");
        hud.StartCoroutine(Ending(win));
    }
    static IEnumerator Ending(bool win)
    {
        types=new[]{"Crack","Seal","Resonance"}.Select(n=>AssetDatabase.LoadAssetAtPath<RuneData>("Assets/Runecaster/Data/Runes/"+n+".asset")).ToArray();
        var enemies=hud.resolver.Enemies;
        if(win)
        {
            enemies[0].TakeDamage(48); enemies[2].TakeDamage(48); enemies[1].TakeDamage(47);
            RailSeed(1,1,0,0,2);
        }
        else
        {
            hud.resolver.Player.TakeDamage(47);
            var attacker=enemies.First(h=>h.GetComponent<EnemyIntentController>().CurrentIntent.Type==EnemyActionType.AttackPlayer);
            typeof(EnemyIntentController).GetField("remainingThrows",Private).SetValue(attacker.GetComponent<EnemyIntentController>(),1);
            RailSeed(1,0,1,2,0);
        }
        var deck=(Queue<RuneData>)typeof(RuneQueue).GetField("queue",Private).GetValue(hud.audioView.queue);
        deck.Clear();for(int i=0;i<9;i++)deck.Enqueue(types[i%3]);
        Object.FindFirstObjectByType<RuneHandView>().RefreshCard();
        yield return new WaitForSeconds(.8f);
        Require(hud.thrower.RequestThrow(),"ending input");
        float deadline=Time.time+12;
        while(hud.thrower.Busy && Time.time<deadline)yield return null;
        var audio=hud.audioView;
        Require(hud.resolver.GetBattleResult()==(win ? BattleResult.Victory : BattleResult.Defeat) &&
            audio.GetComponentsInChildren<AudioSource>().Any(v=>v.isPlaying && v.clip==(win ? audio.victory : audio.defeat) && v.outputAudioMixerGroup==audio.rewardBus),"ending sound");
        if(win)
        {
            yield return new WaitForSecondsRealtime(.4f);
            Require(enemies.All(h=>h.GetComponentInChildren<RuneRail>().GetComponentsInChildren<Renderer>(true).All(r=>r.forceRenderingOff)),"victory rail visibility");
        }
        Debug.Log("RUNE_FEEL_END_AUDIO "+hud.resolver.GetBattleResult());
    }

    [MenuItem("Tools/Runecaster/Check Minimum Rail Count")]
    static void CheckMinimumRailCount()
    {
        if (!Application.isPlaying) throw new InvalidOperationException("Enter BattleScene Play Mode first.");
        hud = Object.FindFirstObjectByType<BattleHud>();
        types = new[] { "Crack", "Seal", "Resonance" }.Select(name =>
            AssetDatabase.LoadAssetAtPath<RuneData>("Assets/Runecaster/Data/Runes/" + name + ".asset")).ToArray();
        hud.StartCoroutine(VerifyMinimumRailCount());
    }

    static IEnumerator VerifyMinimumRailCount()
    {
        yield return null;
        var enemies = hud.resolver.Enemies;
        var intents = enemies.Select(enemy => enemy.GetComponent<EnemyIntentController>()).ToArray();
        var countdowns = intents.Select(intent => intent.RemainingThrows).ToArray();

        RailSeed(0, 0, 0);
        enemies[0].AddShield(18);
        yield return Rail(0).InsertCard(types[0]);
        Require(Rail(0).Entries.Count == 0 && enemies[0].CurrentHP == 48, "shielded match leaves an empty rail");
        yield return hud.resolver.ResolvePendingRuneInsertions();
        Require(Rail(0).Entries.Count == 2 && Rail(0).Entries.Select((entry, i) =>
            entry.Card.transform.localPosition == Rail(0).GetSlotLocalPosition(i, 2)).All(seated => seated),
            "empty live rail refills to two seated cards");
        Require(Rail(1).Entries.Count == 4 && Rail(2).Entries.Count == 4, "other rails keep their cards");

        RailSeed(1, 0, 0, 1);
        var survivor = Rail(1).Entries[2].Card;
        yield return Rail(1).InsertCard(types[0]);
        Require(Rail(1).Entries.Count == 1 && enemies[1].CurrentHP == 30, "match leaves one card and queues damage reward");
        yield return hud.resolver.ResolvePendingRuneInsertions();
        Require(Rail(1).Entries.Count == 2 && Rail(1).Entries[1].Card == survivor, "damage reward satisfies the minimum without an extra card");

        RailSeed(1, 0, 0);
        yield return Rail(1).InsertCard(types[0]);
        Require(Rail(1).Entries.Count == 0 && enemies[1].CurrentHP == 12, "damaging match leaves an empty rail");
        yield return hud.resolver.ResolvePendingRuneInsertions();
        Require(Rail(1).Entries.Count == 2, "damage reward plus minimum refill leaves exactly two");

        RailSeed(2, 0, 0);
        enemies[2].TakeDamage(47);
        yield return Rail(2).InsertCard(types[0]);
        yield return hud.resolver.ResolvePendingRuneInsertions();
        Require(enemies[2].IsDead && Rail(2).Entries.Count == 0, "dead rail stays empty");
        Require(intents.Select(intent => intent.RemainingThrows).SequenceEqual(countdowns), "refills do not advance enemy countdowns");
        Debug.Log("RUNE_MINIMUM_RAIL_PASS shield 0-to-2, reward 1-to-2, mixed refill 0-to-2, dead rail empty, countdowns stable");
    }

    static void Require(bool ok,string message) { if (!ok) throw new InvalidOperationException("RUNE_FEEL_FAIL "+message); }
    static RuneRail Rail(int i)=>hud.resolver.Enemies[i].GetComponentInChildren<RuneRail>();
    static void RailSeed(int target,params int[] cards)
    {
        var rail=Rail(target); rail.ClearRail();
        var entries=(List<RuneRailEntry>)typeof(RuneRail).GetField("entries",Private).GetValue(rail);
        for(int i=0;i<cards.Length;i++)
        {
            var data=types[cards[i]];
            var go=Object.Instantiate(data.CardPrefab,rail.transform);
            go.transform.localPosition=rail.GetSlotLocalPosition(i,cards.Length);
            go.transform.localRotation=Quaternion.Euler(0,180,0);
            go.transform.localScale*=2.2f;
            entries.Add(new RuneRailEntry(data,go));
        }
    }
    static IEnumerator Throw(int target,int rune)
    {
        var bag=(Queue<RuneData>)typeof(RuneQueue).GetField("queue",Private).GetValue(hud.audioView.queue);
        bag.Clear();bag.Enqueue(types[rune]);for(int i=0;i<8;i++)bag.Enqueue(types[i%3]);
        Object.FindFirstObjectByType<RuneHandView>().RefreshCard();
        hud.selector.SelectTarget(target);
        yield return new WaitForSeconds(.38f);
        sequence.Clear();local.Clear();matched.Clear();pitches.Clear();
        strikes=launched=contacts=ends=0;
        int initial=Rail(target).Entries.Count;
        bool sameFrame=false;
        Action<CombatBeat> checkStart=b=>{
            if(b.Kind==CombatCue.CardHit)
            {
                sameFrame=Rail(target).Entries.Count==initial+1 && Rail(target).Entries[initial/2].Card.transform.localPosition.y<0;
                var flight=Object.FindObjectsByType<RuneFlight>(FindObjectsSortMode.None);
                sameFrame &= !flight.Any(f=>f.GetComponentInParent<RuneHandView>() || f.gameObject.name.Contains("(Clone)"));
            }
        };
        hud.resolver.Presented+=checkStart;
        Require(hud.thrower.RequestThrow(),"input rejected");
        float deadline=Time.time+25;
        while(hud.thrower.Busy && Time.time<deadline) yield return null;
        hud.resolver.Presented-=checkStart;
        Require(!hud.thrower.Busy && sameFrame && contacts==1 && ends==1 && sequence.Last()==CombatCue.CascadeEnd,"contact/rail creation/settlement "+sameFrame+" "+string.Join(",",sequence));
        Require(strikes==launched,"flight callbacks lost");
        Debug.Log("RUNE_FEEL_TURN target="+target+" local="+string.Join(",",local)+" presentation="+hud.audioView.TurnMatches+" hits="+strikes+" chainEnd="+ends);
    }

    static void Observe(CombatBeat b)
    {
        sequence.Add(b.Kind);
        switch(b.Kind)
        {
            case CombatCue.CardHit: contacts++; break;
            case CombatCue.Heavy: heavyCount++; break;
            case CombatCue.Volley: pitches.Clear(); break;
            case CombatCue.Launch: launched++; break;
            case CombatCue.Hit:
                strikes++;
                pitches.Add(hud.audioView.LastSemitone);
                int[] scale={0,3,5,7,10,12};
                if (pitches.Count<=6 && pitches.Last()!=scale[pitches.Count-1] || pitches.Last()>12) wrongFrame=true;
                maxHits=Mathf.Max(maxHits,pitches.Count);
                feedbackFrames++;
                break;
            case CombatCue.CascadeEnd: ends++; break;
        }
        Debug.Log("RUNE_FEEL_BEAT "+(Time.time-start).ToString("F3")+" f="+Time.frameCount+" "+b.Kind+
            (b.Kind==CombatCue.Hit ? " note="+pitches.Last() : ""));
    }

    static IEnumerator Test()
    {
        yield return null;
        start=Time.time;
        hud.resolver.Presented+=Observe;
        hud.resolver.OrbImpact+=(h,c)=>{
            if(h==hud.resolver.Enemies[1] && fatalFrame>=0 && Time.frameCount>fatalFrame) hitsAfterDeath++;
        };
        hud.resolver.Matched+=(h,d,n,combo)=>{matched.Add(h);local.Add(combo);};
        foreach(var enemy in hud.resolver.Enemies)
        {
            typeof(EnemyIntentController).GetField("remainingThrows",Private).SetValue(enemy.GetComponent<EnemyIntentController>(),20);
            enemy.Changed+=(h,loss,s)=>{if(s>0){absorptions++;if(h.Shield==0)breaks++;} if(loss>0 && h.IsDead)
                {
                    kills++; fatalFrame=Time.frameCount;
                    Require(hud.selector.CurrentIndex==2 && hud.thrower.Busy,"retarget on lethal hit before settlement");
                }};
        }
        RailSeed(1,0,1,0,2);
        yield return Throw(1,2);
        Require(local.Count==0 && strikes==0,"ordinary throw");
        RailSeed(0,1,0,0,2);
        hud.resolver.Enemies[0].AddShield(6);
        yield return Throw(0,0);
        Require(local.SequenceEqual(new[]{1}) && strikes==6 && hud.resolver.Enemies[0].CurrentHP==36 && breaks==1 && absorptions==2,"shielded single");
        var stages=new[]{CombatCue.CardHit,CombatCue.Link,CombatCue.Segment,CombatCue.Segment,CombatCue.Charge,CombatCue.Shatter,CombatCue.Volley,CombatCue.Launch,CombatCue.Hit,CombatCue.CascadeEnd};
        int cursor=-1;
        foreach(var stage in stages){ cursor=sequence.FindIndex(cursor+1,x=>x==stage);Require(cursor>=0,"missing/out of order "+stage);}
        RailSeed(0,0,1,1,2); RailSeed(1,0,0,2,2,0); RailSeed(2,1,0,2,1);
        typeof(RuneRail).GetField("runeTypes",Private).SetValue(Rail(0),new[]{types[1]});
        yield return Throw(1,2);
        Require(local.SequenceEqual(new[]{1,2,1}) && matched.Count==2 && hud.audioView.TurnMatches==3 && strikes==21 && hud.resolver.Enemies[0].CurrentHP==20 && hud.resolver.Enemies[1].CurrentHP==11,"cross-rail chain local="+string.Join(",",local)+" hits="+strikes);
        RailSeed(1,1,0,0,2);
        var attacker=hud.resolver.Enemies.First(h=>!h.IsDead && h!=hud.resolver.Enemies[1] && h.GetComponent<EnemyIntentController>().CurrentIntent.Type==EnemyActionType.AttackPlayer);
        typeof(EnemyIntentController).GetField("remainingThrows",Private).SetValue(attacker.GetComponent<EnemyIntentController>(),1);
        yield return Throw(1,0);
        Require(kills==1 && heavyCount==1 && hud.audioView.TurnMatches==1 && maxHits>=9 && !wrongFrame && overlaps>=2,"death/heavy/pitch/overlap");
        yield return new WaitForSeconds(.65f);
        Require(Rail(1).gameObject.activeInHierarchy && Rail(1).GetComponentsInChildren<Renderer>(true).All(r=>r.forceRenderingOff) &&
            new[]{0,2}.All(i=>Rail(i).GetComponentsInChildren<Renderer>().Any(r=>r.enabled && !r.forceRenderingOff)), "dead and surviving rail visibility");
        Require(sawDeathBlend && hitsAfterDeath==2 && hud.resolver.Enemies[2].CurrentHP==44 &&
            brain.ActiveVirtualCamera.Name=="Camera_R","camera blend / pending orb target");
        Require(hud.audioView.music.isPlaying && hud.audioView.music.loop && hud.audioView.matchBus.name=="Matches","music and match routing");
        Debug.Log("RUNE_AUDIO_CHECK "+hud.audioView.music.clip.name+" / "+hud.audioView.runeSounds.name+"; W to E, trailing orbs="+hitsAfterDeath);
        Debug.Log("RUNE_FEEL_RAIL dead=W visible=Q,E");
        hud.resolver.Presented-=Observe;
        Debug.Log("RUNE_FEEL_PASS maxVolley="+maxHits+" peakStrikeVoices="+overlaps+" hits="+feedbackFrames+" absorb="+absorptions+" breaks="+breaks+" deaths="+kills+" heavy="+heavyCount);
        done=true;
    }

    static IEnumerator Capture()
    {
        string folder=Path.GetFullPath("Builds/Verification");Directory.CreateDirectory(folder);
        string silent=Path.GetFullPath("Library/FeelPicture.mp4"), raw=Path.GetFullPath("Library/FeelMix.f32");
        int w=Screen.width,h=Screen.height;
        var info=new ProcessStartInfo("ffmpeg",$"-hide_banner -loglevel error -y -f rawvideo -pix_fmt rgb24 -s {w}x{h} -r {Fps} -i pipe:0 -vf vflip,pad=ceil(iw/2)*2:ceil(ih/2)*2 -c:v libx264 -threads 6 -preset veryfast -crf 18 -pix_fmt yuv420p \"{silent}\""){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true};
        if(!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("RUNE_FFMPEG"))) info.FileName=Environment.GetEnvironmentVariable("RUNE_FFMPEG");
        if (info.FileName=="ffmpeg")
        {
            var paths=Environment.GetEnvironmentVariable("PATH")+";"+Environment.GetEnvironmentVariable("PATH",EnvironmentVariableTarget.User);
            var tool=paths.Split(';').Select(p=>Path.Combine(p.Trim().Trim('"'),"ffmpeg.exe")).FirstOrDefault(File.Exists);
            if (tool!=null) info.FileName=tool;
        }
        var encoder=Process.Start(info);
        var texture=new Texture2D(w,h,TextureFormat.RGB24,false);
        var pixels=new byte[w*h*3];
        int channels=AudioSettings.speakerMode==AudioSpeakerMode.Mono ? 1 : 2;
        var voices=hud.audioView.GetComponentsInChildren<AudioSource>().Where(v=>v.outputAudioMixerGroup==hud.audioView.hitBus).ToArray();
        Time.captureFramerate=Fps;
        var frame=new WaitForEndOfFrame();
        using(var pcm=File.Create(raw))
        {
            Require(AudioRenderer.Start(),"audio capture unavailable");
            try {
                while(!done && frames<Fps*35)
                {
                    yield return frame;
                    if(fatalFrame>=0 && brain.IsBlending && hud.selector.CurrentIndex==2) sawDeathBlend=true;
                    texture.ReadPixels(new Rect(0,0,w,h),0,0,false);texture.GetRawTextureData<byte>().CopyTo(pixels);
                    encoder.StandardInput.BaseStream.Write(pixels,0,pixels.Length);
                    int count=AudioRenderer.GetSampleCountForCaptureFrame()*channels;
                    using(var samples=new NativeArray<float>(count,Allocator.Temp))
                    {
                        AudioRenderer.Render(samples);
                        var bytes=samples.Reinterpret<byte>(4).ToArray();pcm.Write(bytes,0,bytes.Length);
                    }
                    overlaps=Mathf.Max(overlaps,voices.Count(v=>v.isPlaying));frames++;
                }
            } finally {
                AudioRenderer.Stop();Time.captureFramerate=0;Object.Destroy(texture);
                encoder.StandardInput.Close();encoder.WaitForExit();
            }
        }
        Require(done && encoder.ExitCode==0,"incomplete capture");
        string output=Path.Combine(folder,alternateMix ? "CombatCrystal.mp4" : "CombatFeel.mp4");
        var mux=new ProcessStartInfo(info.FileName,$"-hide_banner -loglevel error -y -i \"{silent}\" -f f32le -ar {AudioSettings.outputSampleRate} -ac {channels} -i \"{raw}\" -c:v copy -c:a aac -b:a 256k -movflags +faststart \"{output}\""){UseShellExecute=false,CreateNoWindow=true};
        var process=Process.Start(mux);process.WaitForExit();
        Require(process.ExitCode==0,"mux failed");
        File.Delete(silent);
        Debug.Log("RUNE_FEEL_MOVIE "+frames+" frames, "+AudioSettings.outputSampleRate+" Hz, "+channels+" channels");
    }
}