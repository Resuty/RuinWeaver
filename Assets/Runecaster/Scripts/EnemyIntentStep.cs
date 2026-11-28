using System;

public enum EnemyActionType
{
    AttackPlayer,
    ShieldSelf,
    ShieldOthers
}

[Serializable]
public class EnemyIntentStep
{
    public EnemyActionType Type;
    public int Throws;
    public int Amount;
}