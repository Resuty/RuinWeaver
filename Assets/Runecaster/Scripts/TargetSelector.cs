using UnityEngine;
using UnityEngine.InputSystem;
using System;

public class TargetSelector : MonoBehaviour
{
    [SerializeField] private Transform[] targets;
    [SerializeField] private InputActionReference selectLeft;
    [SerializeField] private InputActionReference selectCenter;
    [SerializeField] private InputActionReference selectRight;

    private int currentIndex = 1;
    public int CurrentIndex => currentIndex;
    public Transform CurrentTarget => targets[currentIndex];
    public event Action<int> TargetChanged;

    private void OnEnable(){
        foreach (var target in targets)
            if (target && target.TryGetComponent<CombatHealth>(out var health)) health.Changed += OnTargetHealthChanged;
        selectCenter.action.Enable();
        selectLeft.action.Enable();
        selectRight.action.Enable();
    }

    private void OnDisable(){
        foreach (var target in targets)
            if (target && target.TryGetComponent<CombatHealth>(out var health)) health.Changed -= OnTargetHealthChanged;
        selectCenter.action.Disable();
        selectLeft.action.Disable();
        selectRight.action.Disable();
    }

    private void OnTargetHealthChanged(CombatHealth health, int hpLoss, int shieldLoss)
    {
        if (hpLoss > 0 && health.IsDead && health.transform == CurrentTarget)
            EnsureAliveTarget();
    }

    // Update is called once per frame
    void Update()
    {
        if (GameSettings.BlocksBattleInput) return;
        if(selectCenter.action.WasPressedThisFrame())   SelectTarget(1);
        else if(selectLeft.action.WasPressedThisFrame())    SelectTarget(0);
        else if(selectRight.action.WasPressedThisFrame())   SelectTarget(2);
    }

    public void SelectTarget(int index)
    {
        if (!enabled || index < 0 || index >= targets.Length)
            return;

        // 新增：检查目标是否存活
        CombatHealth health =
            targets[index].GetComponent<CombatHealth>();

        if (health == null || health.IsDead)
            return;

        if (index == currentIndex)
            return;

        currentIndex = index;

        TargetChanged?.Invoke(currentIndex);
    }

    public void SelectTarget(Transform target)
    {
        for(int i=0 ; i<targets.Length;i++){
            if(targets[i] == target) {
                SelectTarget(i);
                return;
            }
        }
    }
    public void EnsureAliveTarget()
    {
        // 检查当前目标
        if (CurrentTarget != null)
        {
            CombatHealth health =
                CurrentTarget.GetComponent<CombatHealth>();

            if (health != null && !health.IsDead)
            {
                return;
            }
        }

        // 寻找其他存活目标
        for (int offset = 1; offset < targets.Length; offset++)
        {
            int i = (currentIndex + offset) % targets.Length;
            if (targets[i] == null)
                continue;

            CombatHealth health =
                targets[i].GetComponent<CombatHealth>();

            if (health != null && !health.IsDead)
            {
                SelectTarget(i);
                return;
            }
        }
    }
}