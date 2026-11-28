using System.Collections;
using UnityEngine;

public class EnemyAnimationController : MonoBehaviour
{
    [SerializeField] private Animator animator;
    [SerializeField, Min(.01f)] private float impactTime = 1;
    private bool hitTriggered;
    private float attackStarted;
    public bool Attacking { get; private set; }
    public void AttackHit() { if (Attacking) hitTriggered = true; }

    public IEnumerator PlayAttackUntilHit()
    {
        Attacking = true;
        hitTriggered = false;
        attackStarted = Time.time;
        animator.ResetTrigger("Hit");
        animator.SetTrigger("Attack");
        // The authored hit event is primary. A missing event still resolves the committed strike.
        while (!hitTriggered && Time.time < attackStarted + impactTime + .35f)
            yield return null;
        if (!hitTriggered) Debug.LogWarning("AttackHit recovery: " + name);
    }

    public IEnumerator WaitForAttackEnd()
    {
        while (InAttackState() && Time.time < attackStarted + impactTime + 2)
            yield return null;
        if (InAttackState()) animator.CrossFadeInFixedTime("Ready", .1f);
        Attacking = false;
    }

    private bool InAttackState() => animator.GetCurrentAnimatorStateInfo(0).IsTag("Attack") ||
        (animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).IsTag("Attack"));
}