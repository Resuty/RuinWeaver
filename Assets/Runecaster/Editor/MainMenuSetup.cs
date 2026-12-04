using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class MainMenuSetup
{
    public const string ScenePath = "Assets/Scenes/MainMenuScene.unity";
    const string DirectoryPath = "Assets/Runecaster/Production/UI/MainMenu/";

    [MenuItem("Tools/Runecaster/Set Up Main Menu")]
    public static void BuildScene()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var battle = EditorSceneManager.OpenScene(BattleRelease.Scene, OpenSceneMode.Single);
        var hud = Object.FindAnyObjectByType<BattleHud>();
        if (!hud.worldCamera.GetComponent<SceneFlow>()) hud.worldCamera.gameObject.AddComponent<SceneFlow>();
        SetCanvasScaling(hud.GetComponent<CanvasScaler>());
        hud.overlay.SetActive(false);
        if (!hud.returnButton)
        {
            var retry = (RectTransform)hud.action.transform;
            var back = Object.Instantiate(hud.action, retry.parent);
            back.name = "Return to Main Menu";
            var backRect = (RectTransform)back.transform;
            retry.anchoredPosition = new Vector2(-144, retry.anchoredPosition.y);
            backRect.anchoredPosition = new Vector2(126, retry.anchoredPosition.y);
            retry.sizeDelta = backRect.sizeDelta = new Vector2(252, retry.sizeDelta.y);
            hud.returnButton = back;
            hud.returnText = back.GetComponentInChildren<Text>(true);
            hud.actionText.text = "Retry";
            hud.returnText.text = "Return to Main Menu";
            hud.overlayTitle.text = "";
            hud.overlayInfo.text = "";
        }
        EditorSceneManager.MarkSceneDirty(battle);
        EditorSceneManager.SaveScene(battle);

        var animator = hud.resolver.Player.GetComponentInChildren<Animator>();
        var clip = animator.runtimeAnimatorController.animationClips.First(item => item.name == "IdleCenter");
        if (!clip.isLooping) throw new InvalidOperationException("The existing IdleCenter clip must be loopable.");
        string controllerPath = DirectoryPath + "MainMenuIdle.controller";
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
        if (!controller)
        {
            controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            var state = controller.layers[0].stateMachine.AddState("IdleCenter");
            state.motion = clip;
            controller.layers[0].stateMachine.defaultState = state;
        }

        var settings = hud.audioView;
        var bindings = ((UnityEngine.InputSystem.InputActionReference)new SerializedObject(hud.thrower).
            FindProperty("throwAction").objectReferenceValue).action.actionMap.asset;
        var roots = battle.GetRootGameObjects();
        var environment = roots.Single(root => root.name == "Environment");
        var sourceLight = roots.Single(root => root.name == "Directional Light").GetComponent<Light>();
        var profile = Object.FindObjectsByType<Volume>().First(volume => volume.isGlobal).sharedProfile;
        var originalEvents = Object.FindAnyObjectByType<UnityEngine.EventSystems.EventSystem>();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogColor = new Color(.27f, .36f, .36f);
        RenderSettings.fogDensity = .023f;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(.47f, .53f, .62f);
        RenderSettings.ambientEquatorColor = new Color(.31f, .35f, .41f);
        RenderSettings.ambientGroundColor = new Color(.22f, .23f, .26f);

        var world = Object.Instantiate(environment);
        world.name = "Ruins and vista";
        foreach (var collider in world.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(collider);
        foreach (var script in world.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(script);

        var hero = Object.Instantiate(animator.gameObject);
        hero.transform.SetPositionAndRotation(animator.transform.position, animator.transform.rotation);
        hero.transform.localScale = animator.transform.lossyScale;
        hero.name = "Runecaster visual";
        foreach (var script in hero.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(script);
        foreach (var collider in hero.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(collider);
        var menuAnimator = hero.GetComponent<Animator>();
        menuAnimator.runtimeAnimatorController = controller;
        menuAnimator.applyRootMotion = false;
        menuAnimator.fireEvents = false;
        menuAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        var socket = hero.GetComponentsInChildren<Transform>(true).Single(bone => bone.name == "ThrowSocket");

        var lens = new GameObject("Menu Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
        lens.gameObject.tag = "MainCamera";
        lens.transform.position = new Vector3(-.20f, .86f, -1.26f);
        lens.transform.LookAt(new Vector3(-.40f, .735f, .05f));
        lens.fieldOfView = 33;
        lens.nearClipPlane = .07f;
        lens.farClipPlane = hud.worldCamera.farClipPlane;
        lens.clearFlags = CameraClearFlags.SolidColor;
        lens.backgroundColor = new Color(.21f, .29f, .31f);
        lens.allowHDR = true;
        lens.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        lens.GetUniversalAdditionalCameraData().antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        lens.gameObject.AddComponent<SceneFlow>();

        var runes = new GameObject("Floating runes").AddComponent<MenuRuneOrbit>();
        runes.lens = lens;
        runes.throwSocket = socket;
        runes.runes = new[] { "Crack", "Seal", "Resonance" }.Select(name =>
            AssetDatabase.LoadAssetAtPath<RuneData>("Assets/Runecaster/Data/Runes/" + name + ".asset")).ToArray();

        var lighting = new GameObject("Menu Lighting");
        var sun = Object.Instantiate(sourceLight, lighting.transform);
        sun.name = "Warm key";
        sun.transform.eulerAngles = new Vector3(41, -32, 4);
        sun.color = new Color(1, .87f, .70f);
        sun.intensity = 1.27f;
        var rim = new GameObject("Cool rim", typeof(Light)).GetComponent<Light>();
        rim.transform.SetParent(lighting.transform);
        rim.type = LightType.Spot;
        rim.transform.position = new Vector3(.85f, 1.30f, .23f);
        rim.transform.LookAt(new Vector3(0, .69f, 0));
        rim.color = new Color(.60f, .79f, 1);
        rim.intensity = 2.9f;
        rim.range = 5;
        rim.spotAngle = 57;
        rim.shadows = LightShadows.None;
        var volume = new GameObject("Color and bloom").AddComponent<Volume>();
        volume.transform.SetParent(lighting.transform);
        volume.isGlobal = true;
        volume.sharedProfile = profile;

        var canvas = new GameObject("Main Menu Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        SetCanvasScaling(canvas.GetComponent<CanvasScaler>());
        var menu = canvas.AddComponent<MainMenu>();
        menu.battleBindings = bindings;
        menu.mixer = settings.musicBus.audioMixer;
        menu.select = settings.select;
        menu.titleFont = AssetDatabase.LoadAssetAtPath<Font>(DirectoryPath + "CormorantGaramond-SemiBold.ttf");
        menu.edgeShade = GradientTexture();
        var ambience = new GameObject("Ruins ambience").AddComponent<AudioSource>();
        ambience.outputAudioMixerGroup = settings.environmentBus;
        ambience.clip = settings.air;
        ambience.playOnAwake = false;
        ambience.loop = true;
        ambience.volume = .10f;
        menu.ambience = ambience;

        var events = Object.Instantiate(originalEvents.gameObject);
        events.name = "EventSystem";
        foreach (var module in events.GetComponents<UnityEngine.EventSystems.BaseInputModule>())
            if (module is not InputSystemUIInputModule) Object.DestroyImmediate(module);

        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorSceneManager.CloseScene(battle, true);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true),
            new EditorBuildSettingsScene(BattleRelease.Scene, true) };
        AssetDatabase.SaveAssets();
        Debug.Log("RUINWEAVER_MENU_SCENE hero=" + hero.transform.position + " socket=" + socket.position +
            " clip=" + clip.name + " environment=" + world.transform.childCount + " camera=" + lens.transform.position);
    }

    static void SetCanvasScaling(CanvasScaler scaler)
    {
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
    }

    static Texture2D GradientTexture()
    {
        string path = DirectoryPath + "LeftContrast.asset";
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (texture) return texture;
        texture = new Texture2D(128, 1, TextureFormat.RGBA32, false);
        texture.name = "Left Contrast";
        texture.wrapMode = TextureWrapMode.Clamp;
        for (int x = 0; x < texture.width; x++)
        {
            float t = x / (float)(texture.width - 1);
            float alpha = .88f * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.10f, .75f, t)));
            texture.SetPixel(x, 0, new Color(.019f, .041f, .049f, alpha));
        }
        texture.Apply();
        AssetDatabase.CreateAsset(texture, path);
        return texture;
    }
}
