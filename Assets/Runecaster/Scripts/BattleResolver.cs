using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class BattleResolver : MonoBehaviour
{
    public event System.Action<CombatHealth, RuneData, int, int> Matched;
    public event System.Action<CombatHealth, Color> OrbImpact;
    public System.Collections.Generic.IReadOnlyList<CombatHealth> Enemies => enemies;
    public CombatHealth Player => player;
    private MaterialPropertyBlock orbTint;
    private void Awake() => orbTint = new MaterialPropertyBlock();
    public event System.Action<CombatBeat> Presented;
    public void Present(CombatCue kind, Vector3 point = default, Color tint = default, Vector3 direction = default)
        => Presented?.Invoke(new CombatBeat(kind, point, tint, direction));

    [SerializeField, Min(.02f)] private float impactFlashDuration = .095f;
    private const int DamagePerOrb = 3;
    [SerializeField] private CombatHealth[] enemies;
    private const int ResonanceDamage = 4;
    private Queue<CombatHealth> pendingRuneInsertions =
    new Queue<CombatHealth>();
    [SerializeField] private CombatHealth player;
    [SerializeField] private GameObject damageOrbPrefab;

    [SerializeField] private float orbFlightDuration = .29f;

    [SerializeField] private float orbLaunchInterval = .055f;

    [SerializeField] private float orbArcHeight = 0.6f;
    [SerializeField, Range(.03f,.3f)] private float gatherDuration = .145f;
    [SerializeField] private AnimationCurve gatherScale = AnimationCurve.EaseInOut(0,0,1,1);
    [SerializeField] private AnimationCurve shotProgress = new AnimationCurve(
        new Keyframe(0,0,.4f,.4f),new Keyframe(1,1,1.7f,1.7f));

    IEnumerator Gather(GameObject[] orbs, Vector3 origin, Vector3 end, Color tint)
    {
        Present(CombatCue.Volley,origin,tint);
        Vector3 forward=(end-origin).normalized;
        Vector3 right=Vector3.Cross(Vector3.up,forward);
        if (right.sqrMagnitude<.001f) right=Vector3.right;
        right.Normalize();
        Vector3 up=Vector3.Cross(forward,right);
        var offsets=new Vector3[orbs.Length];
        for (int i=0;i<orbs.Length;i++)
        {
            float phase=i*2.399963f;
            float radius=.085f+.24f*Mathf.Sqrt((i+.5f)/orbs.Length);
            offsets[i]=(Mathf.Cos(phase)*right+Mathf.Sin(phase)*up*.74f)*radius;
            var orb=orbs[i]=Instantiate(damageOrbPrefab,origin,Quaternion.identity);
            orb.transform.localScale=Vector3.one*.025f;
            orbTint.SetColor("_OrbColor",tint);
            foreach(var surface in orb.GetComponentsInChildren<Renderer>()) surface.SetPropertyBlock(orbTint);
            var trail=orb.GetComponent<TrailRenderer>();
            if(trail) trail.emitting=false;
        }
        float time=0;
        while (time<gatherDuration)
        {
            time+=Time.deltaTime;
            float t=Mathf.Clamp01(time/gatherDuration);
            float scale=gatherScale.Evaluate(t);
            for(int i=0;i<orbs.Length;i++)
            {
                orbs[i].transform.position=origin+offsets[i]*scale;
                orbs[i].transform.localScale=Vector3.one*Mathf.Lerp(.025f,1f,scale);
            }
            if(time<gatherDuration) yield return null;
        }
    }

    public IEnumerator ResolveMatch(
    CombatHealth target,
    RuneData data,
    int matchCount,
    int combo,
    Vector3 orbOrigin)
    {
        // TODO 1：检查目标是否合法
        // 检查 matchCount 是否至少为3
        if (target == null || target.IsDead || matchCount < 3)
        {
            yield break;
        }
        Matched?.Invoke(target, data, matchCount, combo);
        // TODO 2：计算主目标伤害
        int totalDamage = RuneDamageCalculator.CalculatePrimaryDamage(
            data,
            matchCount,
            combo
        );
        // 等待主目标伤害结算完成
        yield return ResolveDamage(
                        target,
                        totalDamage,
                        orbOrigin, data.RuneColor
                    );
        if (data.Type == RuneType.Resonance)
        {
            foreach (CombatHealth enemy in enemies)
            {
                // 跳过主目标、空引用和死亡敌人
                if (enemy == null || enemy == target || enemy.IsDead)
                {
                    continue;
                }
                // 对其余敌人分别结算4点伤害
                yield return ResolveDamage(
                                enemy,
                                ResonanceDamage,
                                orbOrigin, data.RuneColor
                            );
            }
        }
        if (data.Type == RuneType.Seal && !target.IsDead)
        {
            EnemyIntentController intent =
                target.GetComponent<EnemyIntentController>();

            if (intent != null)
            {
                intent.TryDelay();
            }
        }
        yield break;
    }
    private IEnumerator ResolveDamage(
    CombatHealth target,
    int totalDamage,
    Vector3? orbOrigin = null, Color tint = default)
    {
        if (target == null || target.IsDead || totalDamage <= 0)
            yield break;

        int remainingDamage = totalDamage;
        int orbIndex = 0;
        int totalHPLoss = 0;
        int pendingOrbs = 0;

        bool useOrbs = orbOrigin.HasValue;

        Transform hitAnchor = null;
        if (useOrbs)
        {
            hitAnchor = target.transform.Find("HitAnchor");
            if (damageOrbPrefab == null || hitAnchor == null)
            {
                Debug.LogError("DamageOrbPrefab or HitAnchor is missing. Falling back to direct damage.");
                useOrbs = false;
            }
        }
        GameObject[] volley = null;
        if (useOrbs)
        {
            volley = new GameObject[(totalDamage + DamagePerOrb-1)/DamagePerOrb];
            yield return Gather(volley,orbOrigin.Value,hitAnchor.position,tint);
        }
        while (remainingDamage > 0)
        {
            int damageToDeal = useOrbs ? Mathf.Min(DamagePerOrb, remainingDamage) : remainingDamage;

            remainingDamage -= damageToDeal;

            if (useOrbs)
            {
                // TODO 2：
                // 生成光球
                GameObject orb = volley[orbIndex];
                var trail = orb.GetComponent<TrailRenderer>();
                if (trail) { trail.Clear(); trail.emitting = true; }
                // TODO 3：
                // 获取或添加 RuneFlight
                RuneFlight flight = orb.GetComponent<RuneFlight>();
                if (flight == null)
                {
                    flight = orb.AddComponent<RuneFlight>();
                }
                // TODO 4：
                // 增加 pendingOrbs
                pendingOrbs++;
                float phase = orbIndex++ * 2.399963f;
                Vector3 bend = new Vector3(Mathf.Cos(phase) * .32f, Mathf.Sin(phase) * .16f, .08f);
                // TODO 5：
                // 调用 BeginFlight()
                // 在回调中结算伤害、销毁光球
                // 减少 pendingOrbs
                Vector3 destination = hitAnchor.position;
                Vector3 arrivalDirection = ((destination - orb.transform.position) * .5f - Vector3.up * orbArcHeight - bend).normalized;
                Present(CombatCue.Launch, orb.transform.position, tint);
                flight.BeginFlight(
                    destination,
                    hitAnchor.rotation,
                    orbFlightDuration,
                    orbArcHeight,
                    (arrivedOrb) =>
                    {
                        // 结算伤害
                        int actualHPLoss = target.TakeDamage(damageToDeal);
                        Present(CombatCue.Hit, destination, tint, arrivalDirection);
                        OrbImpact?.Invoke(target, tint);
                        totalHPLoss += actualHPLoss;

                        // 销毁光球
                        if (arrivedOrb) StartCoroutine(FlashImpact(arrivedOrb));

                        // 减少 pendingOrbs
                        pendingOrbs--;
                    }, this, bend, shotProgress
                );
                // TODO 6：
                // 如果还有光球需要发射，
                // 等待 orbLaunchInterval
                if (remainingDamage > 0)
                {
                    yield return new WaitForSeconds(orbLaunchInterval);
                }
            }
            else
            {
                // TODO 7：
                // 保留原来的直接伤害结算
                int actualHPLoss = target.TakeDamage(damageToDeal);
                totalHPLoss += actualHPLoss;
            }
        }

        // TODO 8：
        // 等待全部光球完成飞行
        while (pendingOrbs > 0)
        {
            yield return null;
        }
        // 保留原有的受伤补牌逻辑
        if (totalHPLoss > 0 &&
            !target.IsDead &&
            target != player)
        {
            pendingRuneInsertions.Enqueue(target);
        }

        Debug.Log(
            $"Total Damage: {totalDamage}, " +
            $"Actual HP Loss: {totalHPLoss}"
        );
    }
    private IEnumerator FlashImpact(GameObject orb)
    {
        float life = impactFlashDuration;
        for (float t=0; t<life && orb; t+=Time.deltaTime)
        {
            float phase = t / life;
            orb.transform.localScale = Vector3.one * ((1f-phase) * (1f + 3f*Mathf.Sin(phase*Mathf.PI)));
            yield return null;
        }
        if (orb) Destroy(orb);
    }

    private IEnumerator ExecuteEnemyIntent(
    CombatHealth enemy,
    EnemyIntentStep step)
    {
        switch (step.Type)
        {
            case EnemyActionType.AttackPlayer:

            // 获取敌人的动画控制器
            EnemyAnimationController animation =
                enemy.GetComponentInChildren<EnemyAnimationController>();

            if (animation == null)
            {
                Debug.LogError(
                    $"Animation controller not found: {enemy.name}"
                );

                Present(CombatCue.Heavy, enemy.transform.position);
                yield return ResolveDamage(player, step.Amount);
                break;
            }
            yield return animation.PlayAttackUntilHit();

            Present(CombatCue.Heavy, enemy.transform.position);
            yield return ResolveDamage(player, step.Amount);

            yield return animation.WaitForAttackEnd();

            break;

            case EnemyActionType.ShieldSelf:

                // TODO：为当前敌人增加护盾
                enemy.AddShield(step.Amount);
                break;

            case EnemyActionType.ShieldOthers:

                // TODO：为其他存活敌人增加护盾
                // 如果没有其他存活敌人，则为自己增加护盾
                bool hasOtherAliveEnemies = false;
                foreach (CombatHealth otherEnemy in enemies)
                {
                    if (otherEnemy != null && otherEnemy != enemy && !otherEnemy.IsDead)
                    {
                        otherEnemy.AddShield(step.Amount);
                        hasOtherAliveEnemies = true;
                    }
                }
                if (!hasOtherAliveEnemies)
                {
                    enemy.AddShield(step.Amount);
                }
                break;
        }
    }
    public IEnumerator ResolveEnemyActionsAfterThrow()
    {
        // TODO 1：
        // 遍历 enemies
        // 跳过空引用和已经死亡的敌人
        // 获取 EnemyIntentController
        // 调用 AdvanceCountdown()
        foreach (CombatHealth enemy in enemies)
        {
            if (enemy == null || enemy.IsDead)
            {
                continue;
            }

            EnemyIntentController intent = enemy.GetComponent<EnemyIntentController>();
            if (intent != null)
            {
                intent.AdvanceCountdown();
            }
        }
        // TODO 2：
        // 再次遍历 enemies
        foreach (CombatHealth enemy in enemies)
        {
            if (enemy == null || enemy.IsDead)
            {
                continue;
            }
            if (player.IsDead)
            {
                yield break;
            }

            EnemyIntentController intent = enemy.GetComponent<EnemyIntentController>();
            if (intent != null && intent.IsReady)
            {
                EnemyIntentStep step = intent.CurrentIntent;

                yield return ExecuteEnemyIntent(enemy, step);
                intent.CompleteIntent();

                if (player.IsDead)
                {
                    pendingRuneInsertions.Clear();
                    yield break;
                }

                if (step.Type == EnemyActionType.AttackPlayer &&
                    !enemy.IsDead)
                {
                    pendingRuneInsertions.Enqueue(enemy);
                }
                yield return ResolvePendingRuneInsertions();
            }
        }
    }
    public IEnumerator ResolvePendingRuneInsertions()
    {
        // TODO 1：
        // 使用 while 循环
        // 只要队列非空，就继续处理
        while (pendingRuneInsertions.Count > 0)
        {
            CombatHealth target = pendingRuneInsertions.Dequeue();
            if (target == null || target.IsDead)
            {
                continue;
            }
            Transform insertAnchor = target.transform.Find("InsertAnchor");
            if (insertAnchor == null)
            {
                Debug.LogError($"InsertAnchor not found on target: {target.name}");
                continue;
            }
            RuneRail rail = insertAnchor.GetComponent<RuneRail>();
            if (rail == null)
            {
                Debug.LogError($"InsertAnchor does not have a RuneRail component on target: {target.name}");
                continue;
            }
            yield return StartCoroutine(rail.InsertRandomCard());
        }

        // Existing damage and attack rewards count toward the rail's minimum.
        foreach (CombatHealth enemy in enemies)
        {
            if (enemy == null || enemy.IsDead) continue;
            var rail = enemy.GetComponentInChildren<RuneRail>();
            if (rail) yield return rail.RefillMinimum();
        }
    }
    public BattleResult GetBattleResult()
    {
        // TODO 1：
        // 如果玩家死亡，返回 Defeat
        if (player.IsDead)
        {
            return BattleResult.Defeat;
        }
        // TODO 2：
        // 遍历所有敌人
        // 如果存在任何存活敌人，返回 Ongoing
        foreach (CombatHealth enemy in enemies)
        {
            if (enemy != null && !enemy.IsDead)
            {
                return BattleResult.Ongoing;
            }
        }
        // TODO 3：
        // 如果所有敌人均已死亡，返回 Victory
        return BattleResult.Victory;
    }
    public void CleanupDeadEnemies()
    {
        // TODO 1：遍历 enemies
        for (int i = 0; i < enemies.Length; i++)
        {
            CombatHealth enemy = enemies[i];
            // TODO 2：如果敌人死亡，调用 ClearRail()
            if (enemy != null && enemy.IsDead)
            {
                Transform insertAnchor = enemy.transform.Find("InsertAnchor");
                if (insertAnchor != null)
                {
                    RuneRail rail = insertAnchor.GetComponent<RuneRail>();
                    if (rail != null)
                    {
                        rail.ClearRail();
                    }
                }
            }
        }
    }
}