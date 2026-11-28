using UnityEngine;

public sealed class EnemyAttackEventRelay : MonoBehaviour
{
    [SerializeField] private EnemyAnimationController animationController;

    public void AttackHit()
    {
        animationController.AttackHit();
    }
}
