using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using Unity.Profiling;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

public static class HeroNprReview
{
    const string BasePath = "Assets/Runecaster/AnimationSet/Runecaster.mat";
    const string ToonPath = "Assets/Runecaster/AnimationSet/NPR/RunecasterToon.mat";
    const string ShaderPath = "Assets/Runecaster/AnimationSet/NPR/RunecasterToon.shader";
    const string Output = "Builds/Verification/HeroNPR";

    static SkinnedMeshRenderer[] Hero(BattleHud hud) =>
        hud.resolver.Player.GetComponentsInChildren<SkinnedMeshRenderer>(true)
            .Where(r => r.sharedMaterials.Any(m => m == Load(BasePath) || m == Load(ToonPath))).ToArray();
    static Material Load(string path) => AssetDatabase.LoadAssetAtPath<Material>(path);

    [MenuItem("Tools/Runecaster/Assign Hero Toon Material")]
    public static void Assign()
    {
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (Application.isPlaying || scene.path != BattleRelease.Scene)
            throw new InvalidOperationException("Open BattleScene in Edit Mode.");
        var original = Load(BasePath);
        var material = Load(ToonPath);
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
        if (!shader || ShaderUtil.ShaderHasError(shader)) throw new InvalidOperationException("Hero Toon shader did not compile.");
        if (!material)
        {
            material = new Material(shader);
            material.SetTexture("_BaseMap",original.GetTexture("_BaseMap"));
            material.SetTextureScale("_BaseMap",original.GetTextureScale("_BaseMap"));
            material.SetTextureOffset("_BaseMap",original.GetTextureOffset("_BaseMap"));
            material.SetColor("_BaseColor",original.GetColor("_BaseColor"));
            AssetDatabase.CreateAsset(material,ToonPath);
        }
        var hud = Object.FindAnyObjectByType<BattleHud>();
        var hero = Hero(hud);
        if (hero.Length == 0) throw new InvalidOperationException("Hero material slot not found.");
        foreach (var renderer in hero)
        {
            Undo.RecordObject(renderer,"Assign Hero Toon");
            renderer.sharedMaterials = renderer.sharedMaterials.Select(m => m == original ? material : m).ToArray();
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
        }
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("HERO_NPR_ASSIGNED " + hero.Length);
    }

    [MenuItem("Tools/Runecaster/Preview Original Hero in Play Mode")]
    public static void PreviewOriginal()
    {
        if (!Application.isPlaying) throw new InvalidOperationException("Enter BattleScene Play Mode.");
        var original=Load(BasePath);
        var toon=Load(ToonPath);
        foreach (var renderer in Hero(Object.FindAnyObjectByType<BattleHud>()))
            renderer.sharedMaterials=renderer.sharedMaterials.Select(m => m==toon ? original : m).ToArray();
    }

    [MenuItem("Tools/Runecaster/Capture Hero NPR Comparison")]
    public static void Review()
    {
        var hud = Object.FindAnyObjectByType<BattleHud>();
        if (!Application.isPlaying || !hud || hud.thrower.Busy || hud.overlay.activeSelf)
            throw new InvalidOperationException("Begin a fresh BattleScene Play session.");
        var window = EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView"));
        var sizeType = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameViewSizes");
        var sizes = typeof(ScriptableSingleton<>).MakeGenericType(sizeType).GetProperty("instance").GetValue(null);
        var group = sizeType.GetMethod("GetGroup").Invoke(sizes,new object[]{GameViewSizeGroupType.Standalone});
        var labels = (string[])group.GetType().GetMethod("GetDisplayTexts").Invoke(group,null);
        int size = Array.FindIndex(labels,s => s.Contains("1920x1080") || s.Contains("1920×1080"));
        if (size < 0) throw new InvalidOperationException("Add a fixed 1920x1080 Game View preset.");
        var selected = window.GetType().GetProperty("selectedSizeIndex", BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance);
        int previous = (int)selected.GetValue(window);
        selected.SetValue(window,size);
        window.Focus();
        hud.StartCoroutine(Capture(hud, window, selected, previous));
    }

    static IEnumerator Capture(BattleHud hud, EditorWindow window, PropertyInfo selected, int previous)
    {
        var hero = Hero(hud);
        if (hero.Length == 0) throw new InvalidOperationException("Hero renderer not found.");
        var original = Load(BasePath);
        var toonAsset = Load(ToonPath);
        var toon = toonAsset ? new Material(toonAsset) : null;
        var slots = hero.Select(r => r.sharedMaterials).ToArray();
        var shadows = hero.Select(r => r.shadowCastingMode).ToArray();
        var enabled = hero.Select(r => r.enabled).ToArray();
        var previousRandom = UnityEngine.Random.state;
        var animators = Object.FindObjectsByType<Animator>();
        float[] speed = animators.Select(a => a.speed).ToArray();
        var baked = new List<(GameObject visual,Mesh mesh)>();
        var frames = new FrameTiming[1];
        ulong previousTiming = 0;
        using var calls = ProfilerRecorder.StartNew(ProfilerCategory.Render,"Draw Calls Count");
        using var setpass = ProfilerRecorder.StartNew(ProfilerCategory.Render,"SetPass Calls Count");
        int oldFrameRate = Application.targetFrameRate;
        Application.targetFrameRate = -1;
        using var triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render,"Triangles Count");
        var end = new WaitForEndOfFrame();
        string dir = Path.GetFullPath(Output);
        Directory.CreateDirectory(dir);
        string csv = Path.Combine(dir,toon ? "metrics.csv" : "baseline.csv");
        using var writer = new StreamWriter(csv);
        writer.WriteLine("camera,mode,frame,cpu_ms,cpu_main_ms,cpu_render_ms,gpu_ms,draws,setpass,triangles");
        void Apply(Material material, bool ink = false, bool casts = true, bool visible = true)
        {
            if (toon) toon.SetShaderPassEnabled("SRPDefaultUnlit",ink);
            for (int i=0; i<hero.Length; i++)
            {
                hero[i].enabled = enabled[i] && visible;
                hero[i].shadowCastingMode = casts ? shadows[i] : ShadowCastingMode.Off;
                hero[i].sharedMaterials = slots[i].Select(m => m == original || m == toonAsset ? material : m).ToArray();
            }
        }

        IEnumerator Snapshot(string name)
        {
            yield return end;
            yield return end;
            using var buffer = new ScreenshotBuffer();
            File.WriteAllBytes(Path.Combine(dir,name+".png"),buffer.Read());
        }

        IEnumerator Sample(char camera, string mode)
        {
            for (int i=0; i<150; i++)
            {
                FrameTimingManager.CaptureFrameTimings();
                yield return end;
                if (i < 30) continue;
                var t = FrameTimingManager.GetLatestTimings(1,frames)>0 && frames[0].frameStartTimestamp!=previousTiming ? frames[0] : default;
                if(t.frameStartTimestamp!=0) previousTiming=t.frameStartTimestamp;
                writer.WriteLine(FormattableString.Invariant($"{camera},{mode},{i},{t.cpuFrameTime:F4},{t.cpuMainThreadFrameTime:F4},{t.cpuRenderThreadFrameTime:F4},{t.gpuFrameTime:F4},{(calls.Valid && calls.LastValue > 0 ? calls.LastValue : UnityStats.drawCalls)},{(setpass.Valid ? setpass.LastValue : UnityStats.setPassCalls)},{(triangles.Valid ? triangles.LastValue : UnityStats.triangles)}"));
            }
            writer.Flush();
        }

        try
        {
            UnityEngine.Random.InitState(1229);
            yield return new WaitForSecondsRealtime(.6f);
            Debug.Log($"HERO_NPR_STATS draw={UnityStats.drawCalls} recordDraw={calls.LastValue} recordSetPass={setpass.LastValue} tris={UnityStats.triangles}");
            var tex = original.GetTexture("_BaseMap");
            Debug.Log($"HERO_NPR_ENV {Screen.width}x{Screen.height} {QualitySettings.names[QualitySettings.GetQualityLevel()]} {SystemInfo.graphicsDeviceType} {SystemInfo.graphicsDeviceName} {SystemInfo.processorType} frameTiming={FrameTimingManager.IsFeatureEnabled()} texture={tex.width}x{tex.height}");
            foreach (var mesh in hero)
            {
                ulong count = 0;
                for (int i=0;i<mesh.sharedMesh.subMeshCount;i++) count += mesh.sharedMesh.GetIndexCount(i)/3;
                Debug.Log($"HERO_NPR_MESH {mesh.sharedMesh.name} triangles={count} vertices={mesh.sharedMesh.vertexCount} bones={mesh.bones.Length} skin={mesh.quality} shadows={mesh.shadowCastingMode} matSlots={mesh.sharedMaterials.Length}");
            }
            if(Screen.width!=1920 || Screen.height!=1080) throw new InvalidOperationException("Incorrect Game View size.");
            for (int i=0;i<3;i++)
            {
                char camera = "QWE"[i];
                hud.selector.SelectTarget(i);
                yield return new WaitForSecondsRealtime(1f);
                for(int j=0;j<animators.Length;j++) animators[j].speed=0;
                Apply(original);
                yield return Snapshot("Original-"+camera);
                if (toon)
                {
                    Apply(toon,true);
                    yield return Snapshot("Toon-"+camera);
                }
                for(int j=0;j<animators.Length;j++) animators[j].speed=speed[j];
                Apply(original);
                yield return Sample(camera,"Original");
                if (!toon) continue;
                Apply(toon,true);
                yield return Sample(camera,"Toon");
                Apply(toon);
                yield return Sample(camera,"ToonNoOutline");
                if (i!=1) continue;
                Apply(toon,false,false);
                yield return Sample(camera,"ToonNoOutlineNoShadow");
                Apply(toon,false,false,false);
                yield return Sample(camera,"HeroHidden");
                Apply(original);
                yield return Sample(camera,"OriginalRepeat");
                Apply(toon,true);
                yield return Sample(camera,"ToonRepeat");

                // Disable casting for both meshes so a different bounds calculation cannot add shadow cascades.
                Apply(toon,true,false);
                for(int j=0;j<animators.Length;j++) animators[j].speed=0;
                foreach (var source in hero)
                {
                    var mesh = new Mesh { name = "Hero NPR benchmark snapshot" };
                    source.BakeMesh(mesh);
                    var visual = new GameObject(mesh.name);
                    visual.SetActive(false);
                    visual.layer = source.gameObject.layer;
                    visual.transform.SetParent(source.transform,false);
                    visual.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var renderer = visual.AddComponent<MeshRenderer>();
                    renderer.sharedMaterials = source.sharedMaterials;
                    renderer.shadowCastingMode = source.shadowCastingMode;
                    renderer.receiveShadows = source.receiveShadows;
                    renderer.renderingLayerMask = source.renderingLayerMask;
                    baked.Add((visual,mesh));
                }
                yield return Sample(camera,"ToonFrozenSkinned");
                foreach(var renderer in hero) renderer.enabled=false;
                foreach(var capture in baked) capture.visual.SetActive(true);
                yield return Sample(camera,"ToonBaked");
                foreach(var capture in baked) capture.visual.SetActive(false);
                Apply(toon,true,false);
                yield return Sample(camera,"ToonFrozenSkinnedRepeat");
                for(int j=0;j<animators.Length;j++) animators[j].speed=speed[j];
            }
            Debug.Log("HERO_NPR_CAPTURE_OK " + csv);
        }
        finally
        {
            for(int i=0;i<animators.Length;i++) if(animators[i]) animators[i].speed=speed[i];
            for(int i=0;i<hero.Length;i++) if(hero[i])
            {
                hero[i].sharedMaterials=slots[i];
                hero[i].shadowCastingMode=shadows[i];
                hero[i].enabled=enabled[i];
            }
            foreach(var capture in baked)
            {
                Object.Destroy(capture.visual);
                Object.Destroy(capture.mesh);
            }
            UnityEngine.Random.state=previousRandom;
            Application.targetFrameRate=oldFrameRate;
            if (toon) Object.Destroy(toon);
            if (window) selected.SetValue(window,previous);
        }
    }

    sealed class ScreenshotBuffer : IDisposable
    {
        readonly Texture2D texture = new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
        public byte[] Read()
        {
            texture.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0,false);
            return texture.EncodeToPNG();
        }
        public void Dispose() => Object.Destroy(texture);
    }
}