using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;

public class MouseTargetSelector : MonoBehaviour
{
    [SerializeField] private TargetSelector targetSelector;
    [SerializeField] private Camera mainCamera;
    [SerializeField] private LayerMask enemyLayer;
    public RuneTrayView tray;
    public RuneThrowController thrower;

    void Update()
    {
        if (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame ||
            !thrower.BattleStarted || !targetSelector.enabled) return;
        Vector2 position = Mouse.current.position.ReadValue();
        if (EventSystem.current && EventSystem.current.IsPointerOverGameObject()) return;
        int card = tray.Pick(position);
        if (card >= 0)
        {
            if (card == 0) thrower.RequestThrow();
            return;
        }
        if (Physics.Raycast(mainCamera.ScreenPointToRay(position), out var hit, 100, enemyLayer))
        {
            var health = hit.collider.GetComponentInParent<CombatHealth>();
            if (health) targetSelector.SelectTarget(health.transform);
        }
    }
}