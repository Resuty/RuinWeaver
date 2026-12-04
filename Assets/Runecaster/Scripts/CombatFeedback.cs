using UnityEngine;

[RequireComponent(typeof(CombatHealth))]
public sealed class CombatFeedback : MonoBehaviour
{
    public Animator animator;
    public GameObject shieldEffect;
    public bool isPlayer;
    CombatHealth health;
    EnemyAnimationController attack;
    float nextReaction;
    void Awake()
    {
        health = GetComponent<CombatHealth>();
        attack = GetComponent<EnemyAnimationController>();
        health.Changed += React;
    }
    void OnDestroy() { if (health) health.Changed -= React; }
    void React(CombatHealth source, int hpLoss, int shieldLoss)
    {
        if (source.IsDead)
        {
            if (isPlayer) animator.CrossFadeInFixedTime("Defeat", .12f);
            else
            {
                animator.CrossFadeInFixedTime("Death", .08f);
                foreach (var visual in GetComponentsInChildren<EnemyVisibility>())
                    visual.FadeOut();
            }
            foreach (var collider in GetComponentsInChildren<Collider>()) collider.enabled = false;
            return;
        }
        if (hpLoss == 0 && shieldLoss != 0 && Time.time >= nextReaction)
        {
            nextReaction = Time.time + .22f;
            var anchor = transform.Find("HitAnchor");
            var fx = Instantiate(shieldEffect, anchor ? anchor.position : transform.position+Vector3.up, Quaternion.identity);
            Destroy(fx, .8f);
        }
        if (hpLoss <= 0 || Time.time < nextReaction || (attack && attack.Attacking)) return;
        nextReaction = Time.time + .75f;
        if (!isPlayer) animator.SetTrigger("Hit");
        else if (!animator.GetCurrentAnimatorStateInfo(0).IsTag("Throw"))
            animator.CrossFadeInFixedTime("HitReact", .06f);
    }
}