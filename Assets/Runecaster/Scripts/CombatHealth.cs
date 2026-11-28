using UnityEngine;

public class CombatHealth : MonoBehaviour
{
    [SerializeField] private int maxHP = 48;

    // Positive loss values describe this hit; a negative shield loss is a shield gain.
    public event System.Action<CombatHealth, int, int> Changed;
    private int currentHP;
    private int shield;

    public int MaxHP => maxHP;
    public int CurrentHP => currentHP;
    public int Shield => shield;
    public bool IsDead => currentHP <= 0;

    private void Awake()
    {
        // TODO：初始化生命值和护盾
        currentHP = maxHP;
        shield = 0;
    }

    public int TakeDamage(int amount)
    {
        // TODO 1：
        // 如果已经死亡，或者伤害 <= 0
        // 返回 0
        if (IsDead || amount <= 0)
        {
            return 0;
        }
        // TODO 2：
        // 计算护盾能够吸收多少伤害
        int absorbedDamage = Mathf.Min(shield, amount);
        // TODO 3：
        // 扣除对应护盾
        shield -= absorbedDamage;

        // TODO 4：
        // 计算实际生命值损失
        int actualDamage = Mathf.Min(
            currentHP,
            amount - absorbedDamage
        );

        currentHP -= actualDamage;

        Changed?.Invoke(this, actualDamage, absorbedDamage);
        return actualDamage;
    }

    public void AddShield(int amount)
    {
        // TODO 1：
        // 如果已经死亡，或者 amount <= 0
        // 不执行任何操作
        if (IsDead || amount <= 0)
        {
            return;
        }
        // TODO 2：
        // 增加护盾
        shield += amount;
        Changed?.Invoke(this, 0, -amount);
    }
}