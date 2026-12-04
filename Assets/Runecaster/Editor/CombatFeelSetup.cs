using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using Unity.Cinemachine;
using Object=UnityEngine.Object;

public static class CombatFeelSetup
{
    const string Audio = "Assets/Runecaster/Production/Audio/";
    const BindingFlags Internal = BindingFlags.Static|BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;

    static AudioMixer Mixer()
    {
        string path = Audio + "Combat.mixer";
        var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(path);
        var type = AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType("UnityEditor.Audio.AudioMixerController")).First(t=>t!=null);
        if (!mixer) mixer=(AudioMixer)type.GetMethod("CreateMixerControllerAtPath",Internal).Invoke(null,new object[]{path});
        var master=type.GetProperty("masterGroup",Internal).GetValue(mixer);
        foreach (var name in new[]{"Music","Environment","Foley","Matches","Strikes","Rewards"})
        {
            if(mixer.FindMatchingGroups(name).Any(g=>g.name==name)) continue;
            var group=type.GetMethod("CreateNewGroup",Internal).Invoke(mixer,new object[]{name,false});
            type.GetMethod("AddChildToParent",Internal).Invoke(mixer,new[]{group,master});

            EditorUtility.SetDirty((Object)group);
        }
        var views=type.GetProperty("views",Internal);
        var viewType=views.PropertyType.GetElementType();
        var view=Activator.CreateInstance(viewType);
        viewType.GetField("name",Internal).SetValue(view,"Battle");
        var ids=mixer.FindMatchingGroups("Master").Select(g=>(GUID)g.GetType().GetProperty("groupID",Internal).GetValue(g)).ToArray();
        viewType.GetField("guids",Internal).SetValue(view,ids);
        var list=Array.CreateInstance(viewType,1); list.SetValue(view,0); views.SetValue(mixer,list);
        EditorUtility.SetDirty((Object)master);
        EditorUtility.SetDirty(mixer);
        AssetDatabase.SaveAssets();
        return mixer;
    }

    static AudioClip Clip(string name)
    {
        var path = Audio + name + ".wav";
        if (name!="SanctuaryAir")
        {
            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            var settings = importer.defaultSampleSettings;
            if(settings.compressionFormat!=AudioCompressionFormat.PCM || !settings.preloadAudioData)
            {
                settings.compressionFormat=AudioCompressionFormat.PCM;
                settings.preloadAudioData=true;
                importer.defaultSampleSettings=settings;
                importer.SaveAndReimport();
            }
        }
        return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
    }

    static RuneSoundSet SoundSet(string name)
    {
        string folder="RuneSets/"+name+"/";
        string path=Audio+"RuneSets/"+name+".asset";
        var set=AssetDatabase.LoadAssetAtPath<RuneSoundSet>(path);
        if(!set) {set=ScriptableObject.CreateInstance<RuneSoundSet>();AssetDatabase.CreateAsset(set,path);}
        AudioClip Get(string n)=>Clip(folder+n);
        set.links=Enumerable.Range(1,3).Select(i=>Get("Link"+i)).ToArray();
        set.impacts=Enumerable.Range(1,3).Select(i=>Get("Strike"+i)).ToArray();
        set.notes=Enumerable.Range(1,6).Select(i=>Get("Note"+i)).ToArray();
        set.charge=Get("Charge");set.shatter=Get("Rupture");set.gather=Get("Intake");set.launch=Get("Launch");
        set.lift=Get("Lift");set.chord=Get("Chord");set.close=Get("Close");set.doubleClose=Get("DoubleClose");set.crown=Get("Crown");
        EditorUtility.SetDirty(set);
        return set;
    }

    [MenuItem("Tools/Runecaster/Configure Sampled Battle Audio")]
    public static void ConfigureAudio()
    {
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if(Application.isPlaying || scene.path!=BattleRelease.Scene) throw new Exception("Open BattleScene in Edit Mode.");
        var c=Object.FindFirstObjectByType<CombatAudioController>();
        var mixer=Mixer();
        c.matchBus=mixer.FindMatchingGroups("Master/Matches").Single();
        c.runeSounds=SoundSet("Bronze");
        SoundSet("Crystal");
        string master=Audio+"Music/Combo_Ricochet.wav";
        var importer=(AudioImporter)AssetImporter.GetAtPath(master);
        var settings=importer.defaultSampleSettings;
        settings.loadType=AudioClipLoadType.DecompressOnLoad;
        settings.compressionFormat=AudioCompressionFormat.PCM;
        settings.preloadAudioData=true;
        importer.defaultSampleSettings=settings;
        importer.SaveAndReimport();
        c.music.clip=AssetDatabase.LoadAssetAtPath<AudioClip>(master);
        c.music.playOnAwake=false;c.music.loop=true;c.music.volume=.255f;
        c.ordinaryGain=.59f;c.matchGain=.85f;c.hitGain=.85f;c.rewardGain=.80f;
        c.duckLevel=.78f;c.duckHold=.68f;
        EditorUtility.SetDirty(c);EditorUtility.SetDirty(c.music);
        AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        Debug.Log("RUNE_SAMPLED_CONFIG "+c.music.clip.name+" "+c.runeSounds.name+" "+c.matchBus.name);
    }

    static void SetFloat(Object target,string field,float value)
    {
        var serialized = new SerializedObject(target);
        serialized.FindProperty(field).floatValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    [MenuItem("Tools/Runecaster/Configure Combat Feel")]
    public static void Configure()
    {
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if(Application.isPlaying || scene.path!=BattleRelease.Scene) throw new Exception("Open BattleScene in Edit Mode.");
        var hud=Object.FindFirstObjectByType<BattleHud>();
        var c=hud.audioView;
        var mixer=Mixer();
        AudioMixerGroup Bus(string n)=>mixer.FindMatchingGroups(n).Single(g=>g.name==n);
        c.resolver=hud.resolver; c.thrower=hud.thrower; c.selector=hud.selector; c.outputCamera=hud.worldCamera;
        c.ordinaryBus=Bus("Foley"); c.hitBus=Bus("Strikes"); c.rewardBus=Bus("Rewards");
        c.musicBus=Bus("Music"); c.environmentBus=Bus("Environment");
        c.music.outputAudioMixerGroup=c.musicBus; c.effects.outputAudioMixerGroup=c.environmentBus;
        c.cardImpact=Clip("CardImpact"); c.seat=Clip("Seat"); c.shieldBreak=Clip("ShieldBreak");
        c.heavy=Clip("Heavy"); c.down=Clip("EnemyDown"); c.air=Clip("SanctuaryAir");
        if (!c.runeSounds) ConfigureAudio();
        foreach(var rune in new[]{"Crack","Seal","Resonance"})
        {
            var data=AssetDatabase.LoadAssetAtPath<RuneData>("Assets/Runecaster/Data/Runes/"+rune+".asset");
            foreach(var material in data.CardPrefab.GetComponentsInChildren<Renderer>(true).SelectMany(r=>r.sharedMaterials).Distinct())
                if(material && material.HasProperty("_EmissionColor"))
                {
                    material.EnableKeyword("_EMISSION");
                    EditorUtility.SetDirty(material);
                }
        }
        AssetDatabase.SaveAssets();
        var v=c.GetComponent<CombatImpactView>() ?? c.gameObject.AddComponent<CombatImpactView>();
        v.cues=c; v.sparkMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/Runecaster/Production/Effects/RuneShatterSpark.mat");
        v.impulse=c.GetComponent<CinemachineImpulseSource>() ?? c.gameObject.AddComponent<CinemachineImpulseSource>();
        var def=v.impulse.ImpulseDefinition;
        def.ImpulseType=CinemachineImpulseDefinition.ImpulseTypes.Uniform;
        def.ImpulseShape=CinemachineImpulseDefinition.ImpulseShapes.Bump;
        def.ImpulseDuration=.135f;
        def.ImpulseChannel=4;
        foreach(var cam in Object.FindObjectsByType<CinemachineCamera>(FindObjectsSortMode.None))
        {
            var listener=cam.GetComponent<CinemachineImpulseListener>() ?? cam.gameObject.AddComponent<CinemachineImpulseListener>();
            listener.ChannelMask=4; listener.Gain=1;
            EditorUtility.SetDirty(listener);
        }
        foreach(var rail in Object.FindObjectsByType<RuneRail>(FindObjectsSortMode.None))
        {
            SetFloat(rail,"insertDuration",.082f); SetFloat(rail,"matchDuration",.13f);
        }
        SetFloat(c.resolver,"orbFlightDuration",.29f); SetFloat(c.resolver,"orbLaunchInterval",.055f);
        string path="Assets/Runecaster/Production/Prefabs/DamageOrb.prefab";
        var root=PrefabUtility.LoadPrefabContents(path);
        try {
            var trail=root.GetComponentInChildren<TrailRenderer>();
            trail.time=.17f; trail.widthMultiplier=.16f;
            PrefabUtility.SaveAsPrefabAsset(root,path);
        } finally { PrefabUtility.UnloadPrefabContents(root); }
        foreach(var obj in new Object[]{c,c.effects,c.music,v,v.impulse})EditorUtility.SetDirty(obj);
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        Debug.Log("RUNE_FEEL_CONFIGURED groups="+mixer.FindMatchingGroups("Master").Length);
    }
}