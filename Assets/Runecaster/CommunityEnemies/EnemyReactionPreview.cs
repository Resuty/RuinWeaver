using UnityEngine;

public sealed class EnemyReactionPreview : MonoBehaviour
{
    public Animator[] enemies;
    public Camera lens;

    void LateUpdate()
    {
        lens.orthographicSize = Mathf.Max(1.65f, 4.06f / lens.aspect);
    }

    public void Hit()
    {
        foreach (var enemy in enemies)
            if (!enemy.GetCurrentAnimatorStateInfo(0).IsName("Death"))
            {
                enemy.ResetTrigger("Attack");
                enemy.SetTrigger("Hit");
            }
    }

    public void Attack()
    {
        foreach (var enemy in enemies)
            if (!enemy.IsInTransition(0) && enemy.GetCurrentAnimatorStateInfo(0).IsName("Ready"))
                enemy.SetTrigger("Attack");
    }

    public void Die()
    {
        foreach (var enemy in enemies)
        {
            enemy.ResetTrigger("Hit");
            enemy.ResetTrigger("Attack");
            enemy.SetTrigger("Death");
        }
    }

    public void Restore()
    {
        foreach (var enemy in enemies)
        {
            enemy.ResetTrigger("Hit");
            enemy.ResetTrigger("Death");
            enemy.ResetTrigger("Attack");
            enemy.Play("Ready", 0, 0);
            enemy.Update(0);
        }
    }

    void OnGUI()
    {
        var ev = Event.current;
        if (ev.type == EventType.KeyDown)
        {
            switch (ev.keyCode)
            {
                case KeyCode.Alpha1: Hit(); ev.Use(); break;
                case KeyCode.Alpha2: Die(); ev.Use(); break;
                case KeyCode.Alpha3: Attack(); ev.Use(); break;
                case KeyCode.R: Restore(); ev.Use(); break;
            }
        }
        const int gap = 6;
        float width = Mathf.Min(98, (Screen.width - gap*5) / 4f);
        float left = (Screen.width - (4 * width + 3 * gap)) * .5f;
        float y = Screen.height - 45;
        if (GUI.Button(new Rect(left, y, width, 32), "1   Hit")) Hit();
        if (GUI.Button(new Rect(left + width + gap, y, width, 32), "2   Death")) Die();
        if (GUI.Button(new Rect(left + 2 * (width + gap), y, width, 32), "3   Slam")) Attack();
        if (GUI.Button(new Rect(left + 3 * (width + gap), y, width, 32), "R   Reset")) Restore();
    }
}
