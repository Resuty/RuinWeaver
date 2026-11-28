using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

internal sealed class RuneHandCalibration : EditorWindow
{
    private const string CardFolder = "Assets/Runecaster/ArtPack/RuneCards/";
    private static readonly string[] Cards = { "Crack", "Seal", "Resonance" };
    private static readonly string[] CardLabels = { "裂  Crack", "镇  Seal", "鸣  Resonance" };

    [SerializeField] private int cardIndex;
    private float heightCm = 7.5f;
    private Transform socket;
    private GameObject preview;
    private Vector3 position;
    private Vector3 euler;
    private string status;

    [MenuItem("Tools/Runecaster/符牌与左手校准")]
    private static void Open()
    {
        GetWindow<RuneHandCalibration>("符牌校准");
    }

    private void OnEnable()
    {
        EditorApplication.update += UpdatePreview;
        EditorApplication.playModeStateChanged += ClearOnPlay;
        var card = AssetDatabase.LoadAssetAtPath<GameObject>(CardFolder + Cards[0] + ".prefab");
        if (card != null)
            heightCm = Mathf.Round(Measure(card).size.y * 10000f) / 100f;
        FindSocket();
    }

    private void OnDisable()
    {
        EditorApplication.update -= UpdatePreview;
        EditorApplication.playModeStateChanged -= ClearOnPlay;
        ClearPreview();
    }

    private void ClearOnPlay(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingEditMode)
            ClearPreview();
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("符牌尺寸", EditorStyles.boldLabel);
        heightCm = EditorGUILayout.FloatField("目标高度（cm）", heightCm);
        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
        {
            if (GUILayout.Button("测量并统一三个 Prefab"))
                Report(() =>
                {
                    ClearPreview();
                    NormalizeCards(heightCm / 100f);
                    return "牌面宽 × 高 × 厚（cm）：" + (Measure(LoadCard(0)).size * 100f).ToString("F2");
                });

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("左手持牌", EditorStyles.boldLabel);
            var assigned = (Transform)EditorGUILayout.ObjectField("ThrowSocket", socket, typeof(Transform), true);
            if (assigned != socket)
                SetSocket(assigned);
            if (GUILayout.Button("从当前场景查找 ThrowSocket"))
                FindSocket();

            using (new EditorGUI.DisabledScope(!IsLeftSocket(socket)))
            {
                var chosenCard = EditorGUILayout.Popup("预览符牌", cardIndex, CardLabels);
                if (chosenCard != cardIndex)
                {
                    cardIndex = chosenCard;
                    if (preview != null)
                        ShowPreview();
                }
                position = EditorGUILayout.Vector3Field("挂点局部位置", position);
                euler = EditorGUILayout.Vector3Field("挂点局部旋转", euler);
                if (GUILayout.Button("显示预览"))
                    ShowPreview();
                if (GUILayout.Button("在场景视图聚焦左手"))
                {
                    var hand = socket.parent;
                    var rotation = hand.rotation * Quaternion.Euler(euler);
                    var focus = hand.TransformPoint(position);
                    var view = SceneView.lastActiveSceneView;
                    if (view != null)
                    {
                        view.LookAt(focus, Quaternion.LookRotation(-(rotation * Vector3.forward), Vector3.up), .24f);
                        view.Focus();
                    }
                }
                if (GUILayout.Button("清除预览"))
                {
                    ClearPreview();
                    status = "已清除预览。";
                }
                if (GUILayout.Button("保存 ThrowSocket"))
                    Report(SaveSocket);
            }
        }
        if (!string.IsNullOrEmpty(status))
            EditorGUILayout.HelpBox(status, MessageType.Info);
    }

    private void FindSocket()
    {
        Transform found = null;
        foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
        foreach (var candidate in root.GetComponentsInChildren<Transform>(true))
        {
            if (!IsLeftSocket(candidate))
                continue;
            if (found != null)
            {
                status = "场景中有多个左手 ThrowSocket，请拖入需要校准的挂点。";
                return;
            }
            found = candidate;
        }
        SetSocket(found);
    }

    private void SetSocket(Transform value)
    {
        ClearPreview();
        socket = value;
        if (IsLeftSocket(socket))
        {
            position = socket.localPosition;
            euler = socket.localEulerAngles;
            status = null;
        }
        else
            status = "请选择 J_Bip_L_Hand 下的 ThrowSocket。";
    }

    private static bool IsLeftSocket(Transform target)
    {
        return target != null && !EditorUtility.IsPersistent(target) && target.name == "ThrowSocket"
            && target.parent != null && target.parent.name == "J_Bip_L_Hand";
    }

    private string SaveSocket()
    {
        var scene = socket.gameObject.scene;
        if (string.IsNullOrEmpty(scene.path) || EditorSceneManager.IsPreviewScene(scene))
            throw new InvalidOperationException("请在已保存的战斗场景中校准 ThrowSocket。");
        ApplyGrip(socket, position, Quaternion.Euler(euler));
        if (!EditorSceneManager.SaveScene(scene))
            throw new InvalidOperationException("挂点已更新，但场景保存失败。");
        return "ThrowSocket 已保存到 " + scene.name;
    }

    internal static void ApplyGrip(Transform target, Vector3 localPosition, Quaternion localRotation)
    {
        if (!IsLeftSocket(target))
            throw new ArgumentException("Expected the scene's left-hand ThrowSocket.", nameof(target));
        var inherited = target.parent.lossyScale;
        if (inherited.x <= 0f || Mathf.Abs(inherited.x - inherited.y) > inherited.x * 0.001f
            || Mathf.Abs(inherited.x - inherited.z) > inherited.x * 0.001f)
            throw new InvalidOperationException("左手骨骼需要正值且均匀的继承缩放。");

        Undo.RecordObject(target, "Calibrate left-hand ThrowSocket");
        target.SetLocalPositionAndRotation(localPosition, localRotation);
        target.localScale = Vector3.one / inherited.x;
        PrefabUtility.RecordPrefabInstancePropertyModifications(target);
        EditorSceneManager.MarkSceneDirty(target.gameObject.scene);
    }

    private void Report(Func<string> operation)
    {
        try { status = operation(); }
        catch (Exception error) { status = error.Message; }
    }

    private void ShowPreview()
    {
        Report(() =>
        {
            ClearPreview();
            preview = Instantiate(LoadCard(cardIndex));
            preview.name = "Rune hand preview";
            foreach (var child in preview.GetComponentsInChildren<Transform>(true))
                child.gameObject.hideFlags = HideFlags.HideAndDontSave;
            UpdatePreview();
            SceneView.RepaintAll();
            return "预览中。修改位置与旋转会即时更新。";
        });
    }

    private void UpdatePreview()
    {
        if (preview == null)
            return;
        if (!IsLeftSocket(socket))
        {
            ClearPreview();
            return;
        }
        var hand = socket.parent;
        var worldPosition = hand.TransformPoint(position);
        var worldRotation = hand.rotation * Quaternion.Euler(euler);
        if (preview.transform.position == worldPosition && preview.transform.rotation == worldRotation)
            return;
        preview.transform.SetPositionAndRotation(worldPosition, worldRotation);
        SceneView.RepaintAll();
    }

    private void ClearPreview()
    {
        if (preview == null)
            return;
        DestroyImmediate(preview);
        preview = null;
        SceneView.RepaintAll();
    }

    internal static GameObject LoadCard(int index) =>
        AssetDatabase.LoadAssetAtPath<GameObject>(CardFolder + Cards[index] + ".prefab")
        ?? throw new InvalidOperationException("找不到符牌 Prefab：" + Cards[index]);

    internal static void NormalizeCards(float height)
    {
        if (!float.IsFinite(height) || height <= 0f)
            throw new ArgumentException("请输入有效的符牌高度。", nameof(height));

        foreach (var card in Cards)
        {
            var path = CardFolder + card + ".prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var visual = root.transform.Find("Visual") ?? root.transform.Find(card);
                if (visual == null || visual.GetComponentInChildren<MeshFilter>() == null)
                    throw new InvalidOperationException("找不到符牌模型：" + card);

                root.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                root.transform.localScale = Vector3.one;
                visual.name = "Visual";
                // The imported mesh is upright along +Z and has its symbol on the -Y face.
                visual.SetLocalPositionAndRotation(Vector3.zero, Quaternion.Euler(-90f, 0f, 0f));
                visual.localScale = Vector3.one;
                var bounds = Measure(root);
                if (bounds.size.y < 0.0001f)
                    throw new InvalidOperationException("符牌网格高度无效：" + card);
                var scale = height / bounds.size.y;
                visual.localScale = Vector3.one * scale;
                visual.localPosition = -bounds.center * scale;
                PrefabUtility.SaveAsPrefabAsset(root, path, out var saved);
                if (!saved)
                    throw new InvalidOperationException("无法保存符牌 Prefab：" + card);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }

    internal static Bounds Measure(GameObject root)
    {
        var result = new Bounds();
        var hasPoints = false;
        foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.sharedMesh == null)
                continue;
            var local = root.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            var bounds = filter.sharedMesh.bounds;
            for (var corner = 0; corner < 8; corner++)
            {
                var point = new Vector3(
                    (corner & 1) == 0 ? bounds.min.x : bounds.max.x,
                    (corner & 2) == 0 ? bounds.min.y : bounds.max.y,
                    (corner & 4) == 0 ? bounds.min.z : bounds.max.z);
                point = local.MultiplyPoint3x4(point);
                if (hasPoints)
                    result.Encapsulate(point);
                else
                    result = new Bounds(point, Vector3.zero);
                hasPoints = true;
            }
        }
        return result;
    }
}
