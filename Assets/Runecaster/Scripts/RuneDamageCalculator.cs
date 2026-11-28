using UnityEngine;

public static class RuneDamageCalculator
{
    public static int CalculatePrimaryDamage(
        RuneData data,
        int matchCount,
        int combo)
    {
        // TODO 1：
        // 如果 matchCount < 3，返回 0
        if (matchCount < 3)
        {
            return 0;
        }
        // TODO 2：
        // 根据 combo 计算伤害倍率
        float multiplier = 1f + Mathf.Clamp(combo - 1, 0, 2) * 0.5f;
        // TODO 3：
        // 获取 data.BaseDamage
        // 计算倍率加成后的基础伤害
        int baseDamage = data.BaseDamage;
        int totalDamage = Mathf.RoundToInt(baseDamage * multiplier);

        // TODO 4：
        // 计算超过三张的额外消除伤害
        if (matchCount > 3)
        {
            int extraDamage = (matchCount - 3) * 4;
            totalDamage += extraDamage;
        }

        // TODO 5：
        // 返回总伤害
        return totalDamage;
    }
}