using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;

public class MouseTargetSelector : MonoBehaviour
{
    [SerializeField] private TargetSelector targetSelector;
    [SerializeField] private Camera mainCamera;
    [SerializeField] private LayerMask enemyLayer;
    [SerializeField, Min(.05f)] private float doubleClickSeconds = .25f;
    public RuneTrayView tray;
    public RuneThrowController thrower;

    Vector2 lastClickPosition;
    float lastClick = float.NegativeInfinity;
    readonly List<RaycastResult> uiHits = new();
    PointerEventData pointer;

    void Start()
    {
        tray.queue.Drawn += ClearClick;
        thrower.StateChanged += CheckLock;
    }
    void OnDestroy()
    {
        if (tray && tray.queue) tray.queue.Drawn -= ClearClick;
        if (thrower) thrower.StateChanged -= CheckLock;
    }
    void CheckLock() { if (thrower.Busy || GameSettings.BlocksBattleInput) ClearClick(); }
    void ClearClick() => lastClick = float.NegativeInfinity;

    bool HitsUi(Vector2 position)
    {
        var system = EventSystem.current;
        if (!system) return false;
        pointer ??= new PointerEventData(system);
        pointer.position = position;
        system.RaycastAll(pointer, uiHits);
        return uiHits.Exists(hit => hit.module is UnityEngine.UI.GraphicRaycaster);
    }

    void Update()
    {
        var mouse = Mouse.current;
        if (mouse == null || !thrower.BattleStarted || !targetSelector.enabled || GameSettings.BlocksBattleInput)
        {
            tray.Hover(-1);
            ClearClick();
            return;
        }

        var point = mouse.position.ReadValue();
        if (!mainCamera.pixelRect.Contains(point) || HitsUi(point))
        {
            tray.Hover(-1);
            if (mouse.leftButton.wasPressedThisFrame) ClearClick();
            return;
        }
        int slot = tray.Pick(point);
        tray.Hover(thrower.CanThrow ? slot : -1);
        if (!mouse.leftButton.wasPressedThisFrame) return;
        float now = Time.unscaledTime;
        float clickRadius = Screen.height * (24f / 1080f);
        if (thrower.CanThrow && now - lastClick <= doubleClickSeconds &&
            (point - lastClickPosition).sqrMagnitude <= clickRadius * clickRadius)
        {
            ClearClick();
            thrower.RequestThrow();
            return;
        }

        if (slot >= 0) thrower.SelectCard(slot);
        else if (Physics.Raycast(mainCamera.ScreenPointToRay(point), out var hit, 100, enemyLayer))
        {
            var health = hit.collider.GetComponentInParent<CombatHealth>();
            if (health) targetSelector.SelectTarget(health.transform);
        }

        if (!thrower.CanThrow)
        {
            ClearClick();
            return;
        }
        lastClickPosition = point;
        lastClick = now;
    }
}