using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using Object=UnityEngine.Object;

public static class SettingsIntegration
{
    // Used by a separate batch editor so verification preferences belong to an isolated player.
    public static void BuildPlayerVerification()
    {
        string company=PlayerSettings.companyName;
        string product=PlayerSettings.productName;
        try
        {
            PlayerSettings.companyName="Runecaster Verification";
            PlayerSettings.productName="Settings Check";
            string output=System.IO.Path.GetFullPath("Builds/SettingsCheck/Runecaster.exe");
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(output));
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes=BattleRelease.GameScenes,target=BuildTarget.StandaloneWindows64,
                locationPathName=output,options=BuildOptions.Development
            });
            if(report.summary.result!=UnityEditor.Build.Reporting.BuildResult.Succeeded)
                throw new InvalidOperationException("Settings verification build failed.");
            Debug.Log("RUNE_SETTINGS_PLAYER_BUILT "+output);
        }
        finally {PlayerSettings.companyName=company;PlayerSettings.productName=product;}
    }
    const BindingFlags Access=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
    [MenuItem("Tools/Runecaster/Integrate Game Settings")]
    static void Apply()
    {
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if(Application.isPlaying || scene.path!=BattleRelease.Scene)throw new InvalidOperationException("Open BattleScene in Edit Mode.");
        var hud=Object.FindAnyObjectByType<BattleHud>();
        if(!hud.GetComponent<GameSettings>())hud.gameObject.AddComponent<GameSettings>();
        if(!hud.GetComponent<SettingsPanelView>())hud.gameObject.AddComponent<SettingsPanelView>();
        var icon=(TextureImporter)AssetImporter.GetAtPath("Assets/Runecaster/Resources/Runecaster/SettingsGlyph.png");
        if(icon.textureType!=TextureImporterType.Sprite)
        {
            icon.textureType=TextureImporterType.Sprite;
            icon.mipmapEnabled=false;
            icon.alphaIsTransparency=true;
            icon.SaveAndReimport();
        }
        var mixer=hud.audioView.musicBus.audioMixer;
        var type=mixer.GetType();
        var master=(AudioMixerGroup)type.GetProperty("masterGroup",Access).GetValue(mixer);
        AudioMixerGroup Ensure(string name)
        {
            var group=mixer.FindMatchingGroups(name).FirstOrDefault(g=>g.name==name);
            if(group)return group;
            return (AudioMixerGroup)type.GetMethod("CreateNewGroup",Access).Invoke(mixer,new object[]{name,false});
        }
        var sfx=Ensure("SFX");
        var ui=Ensure("UI");
        AudioMixerGroup[] battle={hud.audioView.environmentBus,hud.audioView.ordinaryBus,hud.audioView.matchBus,hud.audioView.hitBus,hud.audioView.rewardBus};
        Type groupType=master.GetType();
        var children=groupType.GetProperty("children",Access);
        void SetChildren(AudioMixerGroup parent, AudioMixerGroup[] desired)
        {
            var array=Array.CreateInstance(groupType,desired.Length);
            for(int i=0;i<desired.Length;i++)array.SetValue(desired[i],i);
            children.SetValue(parent,array);
            EditorUtility.SetDirty(parent);
        }
        SetChildren(sfx,battle);
        SetChildren(master,new[]{hud.audioView.musicBus,sfx,ui});

        var parameters=type.GetProperty("exposedParameters",Access);
        Type parameterType=parameters.PropertyType.GetElementType();
        var exposed=Activator.CreateInstance(parameterType);
        string[] names={"SettingsMaster","SettingsBGM","SettingsSFX","SettingsUI"};
        AudioMixerGroup[] buses={master,hud.audioView.musicBus,sfx,ui};
        var existing=((Array)parameters.GetValue(mixer)).Cast<object>()
            .Where(p=>!names.Contains((string)parameterType.GetField("name",Access).GetValue(p))).ToArray();
        var combined=Array.CreateInstance(parameterType,existing.Length+buses.Length);
        Array.Copy(existing,combined,existing.Length);
        for(int i=0;i<buses.Length;i++)
        {
            exposed=Activator.CreateInstance(parameterType);
            parameterType.GetField("name",Access).SetValue(exposed,names[i]);
            parameterType.GetField("guid",Access).SetValue(exposed,groupType.GetMethod("GetGUIDForVolume",Access).Invoke(buses[i],null));
            combined.SetValue(exposed,existing.Length+i);
        }
        parameters.SetValue(mixer,combined);
        type.GetMethod("AddGroupToCurrentView",Access).Invoke(mixer,new object[]{sfx});
        type.GetMethod("AddGroupToCurrentView",Access).Invoke(mixer,new object[]{ui});
        EditorUtility.SetDirty(mixer);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("RUNE_SETTINGS_INTEGRATED "+string.Join(",",mixer.FindMatchingGroups("Master").Select(g=>g.name)));
    }
}