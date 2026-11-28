using UnityEngine;

public class PlayerAnimationController : MonoBehaviour
{
    [SerializeField] private TargetSelector targetSelector;
    [SerializeField] private Animator animator;
    private bool directionLocked;
    private void OnEnable()
    {
        // TODO 1：订阅 TargetChanged 事件
        targetSelector.TargetChanged += OnTargetChanged;
        // TODO 2：主动同步当前目标的待机姿势
        OnTargetChanged(targetSelector.CurrentIndex);
    }

    private void OnDisable()
    {
        // TODO 3：取消事件订阅
        targetSelector.TargetChanged -= OnTargetChanged;
    }

    private void OnTargetChanged(int index)
    {
        if (directionLocked)
            return;

        animator.SetInteger("TargetIndex", index);
    }

    public bool TryPlayThrow()
    {
        // 判断当前动画状态的 Tag 是否为 Throw
        // 如果是，返回 false
        if (animator.GetCurrentAnimatorStateInfo(0).IsTag("Throw"))
        {
            return false;
        }
        if (animator.IsInTransition(0) &&
            animator.GetNextAnimatorStateInfo(0).IsTag("Throw"))
        {
            return false;
        }
        // 设置 Throw Trigger
        animator.SetTrigger("Throw");
        // 返回 true
        return true;
    }
    public void CancelThrow()
    {
        animator.ResetTrigger("Throw");
        string[] idles = { "IdleLeft", "IdleCenter", "IdleRight" };
        animator.CrossFadeInFixedTime(idles[targetSelector.CurrentIndex], .08f);
    }

    public void SetDirectionLocked(bool locked)
    {
        directionLocked = locked;

        if (!locked)
        {
            OnTargetChanged(targetSelector.CurrentIndex);
        }
    }
}