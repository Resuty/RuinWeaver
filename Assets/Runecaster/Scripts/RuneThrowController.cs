using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class RuneThrowController : MonoBehaviour
{
    [SerializeField] private InputActionReference throwAction;
    [SerializeField] private TargetSelector targetSelector;
    [SerializeField] private RuneQueue runeQueue;
    [SerializeField] private RuneHandView handView;
    [SerializeField] private float flightDuration = .45f;
    [SerializeField] private float arcHeight = 1.2f;
    [SerializeField, Min(0.01f)] private float airborneScaleMultiplier = 1.5f;
    [SerializeField] private PlayerFacingController facingController;
    [SerializeField] private BattleResolver battleResolver;
    [SerializeField] private PlayerAnimationController animationController;
    private Transform lockedHitAnchor;
    private RuneRail lockedRail;
    private bool awaitingRelease, awaitingResolution;
    private int lockedSlot;
    private InputAction[] cardActions;
    public InputActionAsset BattleActions => throwAction.action.actionMap.asset;
    private float releaseDeadline;
    public bool BattleStarted { get; private set; }
    public bool Busy => awaitingRelease || awaitingResolution;
    public bool CanThrow => !GameSettings.BlocksBattleInput && BattleStarted && !Busy && battleResolver.GetBattleResult() == BattleResult.Ongoing;
    public event Action StateChanged;
    public event Action<BattleResult> Settled;

    private void OnEnable()
    {
        var map = throwAction.action.actionMap;
        cardActions = new[]{map.FindAction("SelectCard1",true),map.FindAction("SelectCard2",true),map.FindAction("SelectCard3",true)};
        foreach (var action in cardActions) action.Enable();
        throwAction.action.Enable();
    }

    private void OnDisable()
    {
        foreach (var action in cardActions) action.Disable();
        throwAction.action.Disable();
    }

    public bool SelectCard(int slot) => CanThrow && runeQueue.Select(slot);

    public void StartBattle()
    {
        if (BattleStarted) return;
        BattleStarted = true;
        StateChanged?.Invoke();
    }

    private void Update()
    {
        if (awaitingRelease && Time.time > releaseDeadline)
        {
            Debug.LogWarning("ReleaseRune did not arrive. The held rune was kept.");
            awaitingRelease = false;
            animationController.CancelThrow();
            LockDirection(false);
            StateChanged?.Invoke();
        }
        for (int i = 0; i < cardActions.Length; i++)
            if (cardActions[i].WasPressedThisFrame()) { SelectCard(i); break; }
        if (throwAction.action.WasPressedThisFrame()) RequestThrow();
    }

    public bool RequestThrow()
    {
        if (!CanThrow) return false;
        var target = targetSelector.CurrentTarget;
        if (!target || !target.TryGetComponent<CombatHealth>(out var hp) || hp.IsDead) return false;
        var rail = target.GetComponentInChildren<RuneRail>();
        var anchor = target.Find("HitAnchor");
        if (!anchor || !rail || !animationController.TryPlayThrow()) return false;
        lockedSlot = runeQueue.SelectedSlot;
        lockedHitAnchor = anchor;
        lockedRail = rail;
        awaitingRelease = true;
        releaseDeadline = Time.time + 1.5f;
        LockDirection(true);
        StateChanged?.Invoke();
        return true;
    }

    private void LockDirection(bool value)
    {
        facingController.SetDirectionLocked(value);
        animationController.SetDirectionLocked(value);
    }

    public void ReleaseRune()
    {
        if (!awaitingRelease) return;
        awaitingRelease = false;
        var card = handView.TakeHeldCard();
        LockDirection(false);
        if (!card)
        {
            Debug.LogError("ThrowSocket has no held rune.");
            StateChanged?.Invoke();
            return;
        }
        awaitingResolution = true;
        battleResolver.Present(CombatCue.Release, card.transform.position);
        var data = runeQueue.DrawAt(lockedSlot);
        handView.RefreshCard();
        var rail = lockedRail;
        card.transform.localScale *= airborneScaleMultiplier;
        card.AddComponent<RuneFlight>().BeginFlight(lockedHitAnchor.position, lockedHitAnchor.rotation,
            flightDuration, arcHeight, arrived => StartCoroutine(ResolveHit(arrived, rail, data)), this);
    }

    private IEnumerator ResolveHit(GameObject card, RuneRail rail, RuneData data)
    {
        Vector3 contact = card ? card.transform.position : lockedHitAnchor.position;
        if (card) { card.SetActive(false); Destroy(card); }
        // StartCoroutine executes the rail's creation and contact cue in this callback frame.
        yield return StartCoroutine(rail.InsertCard(data, contact));
        yield return battleResolver.ResolvePendingRuneInsertions();
        if (battleResolver.GetBattleResult() == BattleResult.Ongoing)
            yield return battleResolver.ResolveEnemyActionsAfterThrow();
        battleResolver.Present(CombatCue.CascadeEnd);
        battleResolver.CleanupDeadEnemies();
        targetSelector.EnsureAliveTarget();
        var result = battleResolver.GetBattleResult();
        if (result != BattleResult.Ongoing) targetSelector.enabled = false;
        awaitingResolution = false;
        StateChanged?.Invoke();
        Settled?.Invoke(result);
    }
}