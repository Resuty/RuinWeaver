using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class RuneRail : MonoBehaviour
{
    [SerializeField] private float spacing = 0.2f;
    [SerializeField] private float insertHeight = 0.35f;
    [SerializeField] private float insertDuration = .082f;
    [SerializeField] private RuneData[] runeTypes;
    private const int MinimumCardCount = 2;
    private const int InitialCardCount = 4;
    private const int MaxCapacity = 8;
    [SerializeField] private BattleResolver battleResolver;
    [SerializeField] private CombatHealth ownerHealth;
    [SerializeField] private LineRenderer matchLinkPrefab;
    [SerializeField] private GameObject shatterPrefab;

    [SerializeField] private float matchDuration = .13f;
    [SerializeField] private float matchScaleBoost = 0.12f;
    [SerializeField] private float shatterLifetime = 1f;
    [SerializeField, Min(.01f)] private float connectionDuration = .12f;
    [SerializeField] private AnimationCurve chargeCurve = AnimationCurve.EaseInOut(0,0,1,1);
    private List<RuneRailEntry> entries =
        new List<RuneRailEntry>();

    public IReadOnlyList<RuneRailEntry> Entries => entries;
    public event System.Action LayoutChanged;

    private GameObject MakeCard(RuneData data)
    {
        var card = Instantiate(data.CardPrefab, transform);
        card.transform.localScale *= 2.2f;
        return card;
    }

    private void Start()
    {
        ownerHealth.Changed += OnHealthChanged;
        InitializeRail();
        if (ownerHealth.IsDead) StartCoroutine(RetractOnDeath());
    }

    private void OnDestroy()
    {
        if (ownerHealth) ownerHealth.Changed -= OnHealthChanged;
    }

    private void OnHealthChanged(CombatHealth owner, int hpLoss, int shieldLoss)
    {
        if (hpLoss > 0 && owner.IsDead) StartCoroutine(RetractOnDeath());
    }

    private IEnumerator RetractOnDeath()
    {
        // Keep the anchor active while the last volley and rail coroutines settle.
        Vector3 original = transform.localScale;
        float start = Time.unscaledTime;
        const float duration = .32f;
        for (float t = 0; t < 1; t = (Time.unscaledTime - start) / duration)
        {
            transform.localScale = original * (1f - Mathf.SmoothStep(0, 1, t));
            yield return null;
        }
        foreach (var surface in GetComponentsInChildren<Renderer>(true))
            surface.forceRenderingOff = true;
        transform.localScale = original;
    }
    public Vector3 GetSlotLocalPosition(int index, int count)
    {
        // TODO：计算符牌的局部目标位置
        float totalWidth = (count - 1) * spacing;
        float startX = -totalWidth / 2;
        float x = startX + index * spacing;
        return new Vector3(x, 0, 0);
    }

    private IEnumerator SeatCard(RuneData data, Vector3? contact = null)
    {
        // TODO 1：计算中央插入下标
        int insertIndex = entries.Count / 2;
        // TODO 2：根据 data.CardPrefab 创建新符牌
        // 将当前 InsertAnchor 作为父对象
        GameObject newCard = MakeCard(data);
        // TODO 3：创建 RuneRailEntry
        // 并插入 entries
        RuneRailEntry entry = new RuneRailEntry(data, newCard);
        entries.Insert(insertIndex, entry);
        // TODO 4：计算新符牌的最终位置
        Vector3 targetLocalPosition = GetSlotLocalPosition(insertIndex, entries.Count);
        // TODO 5：将新符牌放在最终位置的下方
        // 并设置局部旋转为 Quaternion.identity
        newCard.transform.localPosition = targetLocalPosition - new Vector3(0, insertHeight, 0);
        newCard.transform.localRotation = Quaternion.Euler(0, 180, 0);
        if (contact.HasValue)
            battleResolver.Present(CombatCue.CardHit, contact.Value, data.RuneColor, transform.TransformPoint(targetLocalPosition)-contact.Value);
        yield return StartCoroutine(AnimateLayout());
        if (!contact.HasValue) battleResolver.Present(CombatCue.Seat, newCard.transform.position, data.RuneColor);
    }

    public IEnumerator InsertCard(RuneData data, Vector3? contact = null)
    {
        yield return StartCoroutine(SeatCard(data, contact));

        int combo = 0;
        while (!ownerHealth.IsDead &&
                TryFindMatch(out int startIndex, out int matchCount))
        {
            combo++;

            RuneData matchedData = entries[startIndex].Data;

            Vector3 orbOrigin = (
                entries[startIndex].Card.transform.position +
                entries[startIndex + matchCount - 1]
                    .Card.transform.position
            ) / 2f;

            // 本节新增：播放消除预告动画
            battleResolver.Present(CombatCue.Link, orbOrigin, matchedData.RuneColor);
            yield return PlayMatchEffect(startIndex, matchCount, combo);

            // 播放破碎特效、删除符牌、重新布局
            battleResolver.Present(CombatCue.Shatter, orbOrigin, matchedData.RuneColor);
            yield return RemoveMatch(startIndex, matchCount);

            // 发射光球并结算伤害
            yield return battleResolver.ResolveMatch(
                ownerHealth,
                matchedData,
                matchCount,
                combo,
                orbOrigin
            );
        }
        if (ownerHealth.IsDead)
        {
            ClearRail();
            yield break;
        }

        yield return ResolveOverflow();
    }
    private IEnumerator AnimateLayout()
    {
        LayoutChanged?.Invoke();
        int count = entries.Count;
        if (entries.Count == 0)
            yield break;
        Vector3[] startPositions = new Vector3[count];
        Vector3[] targetPositions = new Vector3[count];

        // TODO 1：
        // 遍历 entries
        // 保存每张符牌当前的 localPosition
        // 计算每张符牌的目标位置
        for (int i = 0; i < count; i++)
        {
            startPositions[i] = entries[i].Card.transform.localPosition;
            targetPositions[i] = GetSlotLocalPosition(i, count);
        }
        float elapsed = 0f;

        while (elapsed < insertDuration)
        {
            elapsed += Time.deltaTime;

            float t = Mathf.Clamp01(elapsed / insertDuration);

            // 更新所有符牌的位置
            float smoothT = Mathf.SmoothStep(0f, 1f, t); 
            // TODO 4：
            // 遍历所有符牌
            // 使用 Vector3.Lerp 更新 localPosition
            for (int i = 0; i < count; i++)
            {
                entries[i].Card.transform.localPosition = Vector3.Lerp(startPositions[i], targetPositions[i], smoothT);
            }
            // TODO 5：
            // 每次循环结束时 yield return null
            yield return null;
        }
        for (int i = 0; i < count; i++)
        {
            entries[i].Card.transform.localPosition = targetPositions[i];
        }
    }
    private bool TryFindMatch(
    out int startIndex,
    out int matchCount)
    {
        startIndex = -1;
        matchCount = 0;

        // TODO 1：定义起始下标 start
        int start = 0;
        // TODO 2：使用 while 遍历所有连续区间
        while (start < entries.Count)
        {
            // 定义 end
            int end = start + 1;
            // 使用另一个 while 扩大连续区间
            while (end < entries.Count && entries[end].Data.Type == entries[start].Data.Type)
            {
                end++;
            }
            // 计算当前连续区间长度
            int length = end - start;
            // 如果长度 >= 3
            // 保存 startIndex 和 matchCount
            // 返回 true
            if (length >= 3)
            {
                startIndex = start;
                matchCount = length;
                return true;
            }
            // 否则跳到下一个连续区间
            start = end;
        }
        return false;
    }
    private IEnumerator RemoveMatch(
    int startIndex,
    int matchCount)
    {
        // 获取被消除符牌的 RuneData
        // 暂时通过 Debug.Log 输出类型和消除数量
        RuneData[] removedRuneData = new RuneData[matchCount];
        for (int i = 0; i < matchCount; i++)
        {
            removedRuneData[i] = entries[startIndex + i].Data;
        }
        Debug.Log($"Removing match of type {removedRuneData[0].Type} with count {matchCount}");
        // 遍历消除区间
        // Destroy 对应的 GameObject
        for (int i = 0; i < matchCount; i++)
        {
            GameObject card = entries[startIndex + i].Card;
            if (shatterPrefab != null)
            {
                GameObject effect = Instantiate(
                    shatterPrefab,
                    card.transform.position,
                    card.transform.rotation
                );
                Destroy(effect, shatterLifetime);
            }
            Destroy(card);
        }

        // 使用 RemoveRange 删除 List 中的元素
        entries.RemoveRange(startIndex, matchCount);
        // 等待剩余符牌重新排列
        yield return AnimateLayout();
    }
    private IEnumerator ResolveOverflow()
    {
        // TODO 1：判断是否超过最大容量
        if (entries.Count <= MaxCapacity)
        {
            yield break;
        }
        // TODO 2：销毁最左侧的符牌对象
        Destroy(entries[0].Card);
        // TODO 3：删除 List 中最左侧的元素
        entries.RemoveAt(0);
        // TODO 4：等待符牌重新布局
        yield return AnimateLayout();
        yield break;
    }
    private RuneData GetRandomInitialRune()
    {
        // TODO 1：创建一个 List<RuneData>
        // 用来保存允许生成的符牌类型
        List<RuneData> allowedRunes = new List<RuneData>();
        // TODO 2：遍历 runeTypes
        foreach (RuneData rune in runeTypes)
        {
            allowedRunes.Add(rune);
        }
        // TODO 3：如果已有的最后两张牌
        // 都与当前候选牌的 Type 相同，
        // 就跳过这种符牌
        if (entries.Count >= 2)
        {
            RuneType lastType = entries[entries.Count - 1].Data.Type;
            RuneType secondLastType = entries[entries.Count - 2].Data.Type;
            allowedRunes.RemoveAll(rune => rune.Type == lastType && rune.Type == secondLastType);
        }
        // TODO 4：从允许生成的符牌中随机选择
        return allowedRunes[Random.Range(0, allowedRunes.Count)];
    }

    private void InitializeRail()
    {
        for (int i = 0; i < InitialCardCount; i++)
        {
            // TODO 2：调用 GetRandomInitialRune()
            RuneData randomRune = GetRandomInitialRune();
            // TODO 3：Instantiate 对应的符牌 Prefab
            GameObject newCard = MakeCard(randomRune);
            // TODO 4：创建 RuneRailEntry
            RuneRailEntry entry = new RuneRailEntry(randomRune, newCard);
            // TODO 5：使用 entries.Add() 添加到末尾
            entries.Add(entry);
        }
        // TODO 6：全部生成后，遍历 entries
        // 设置每张牌的局部位置和旋转
        for (int i = 0; i < entries.Count; i++)
        {
            entries[i].Card.transform.localPosition = GetSlotLocalPosition(i, entries.Count);
            entries[i].Card.transform.localRotation = Quaternion.Euler(0, 180, 0);
        }
        LayoutChanged?.Invoke();
    }
    private RuneData PickRandomRune() => runeTypes[Random.Range(0, runeTypes.Length)];

    public IEnumerator InsertRandomCard() => InsertCard(PickRandomRune());

    public IEnumerator RefillMinimum()
    {
        while (!ownerHealth.IsDead && entries.Count < MinimumCardCount)
            yield return SeatCard(PickRandomRune());
    }
    public void ClearRail()
    {
        // TODO 1：
        // 遍历 entries，销毁所有符牌 GameObject
        foreach (var entry in entries)
        {
            Destroy(entry.Card);
        }
        // TODO 2：
        // 清空 entries
        entries.Clear();
        LayoutChanged?.Invoke();
    }
    private IEnumerator PlayMatchEffect(int startIndex, int matchCount, int combo)
    {
        Vector3[] originalScales = new Vector3[matchCount];

        for (int i = 0; i < matchCount; i++)
        {
            originalScales[i] =
                entries[startIndex + i].Card.transform.localScale;
        }

        var surfaces = new List<Renderer>();
        for (int i=0;i<matchCount;i++)
            surfaces.AddRange(entries[startIndex+i].Card.GetComponentsInChildren<Renderer>());
        var charge = new MaterialPropertyBlock();
        Color ink = entries[startIndex].Data.RuneColor;
        LineRenderer link = null;

        if (matchLinkPrefab != null)
        {
            link = Instantiate(matchLinkPrefab, transform);

            link.useWorldSpace = true;
            link.positionCount = 2;
            link.SetPosition(0,entries[startIndex].Card.transform.position);
            link.SetPosition(1,link.GetPosition(0));

            Color lineColor = entries[startIndex].Data.RuneColor;

            link.startColor = lineColor;
            link.endColor = lineColor;
        }

        int segments = matchCount-1;
        float tempo = 1f + .12f * Mathf.Clamp(combo-1,0,3);
        float segmentTime = connectionDuration/(segments*tempo);
        float chargeTime = matchDuration/tempo;
        for (int segment=0; segment<segments; segment++)
        {
            Vector3 from=entries[startIndex+segment].Card.transform.position;
            Vector3 to=entries[startIndex+segment+1].Card.transform.position;
            if (link) { link.positionCount=segment+2; link.SetPosition(segment+1,from); }
            for (float elapsedSegment=0; elapsedSegment<segmentTime;)
            {
                elapsedSegment += Time.deltaTime;
                if (link) link.SetPosition(segment+1,Vector3.Lerp(from,to,elapsedSegment/segmentTime));
                if (elapsedSegment<segmentTime) yield return null;
            }
            battleResolver.Present(CombatCue.Segment,to,ink);
            if (segment<segments-1) yield return null;
        }
        battleResolver.Present(CombatCue.Charge,entries[startIndex+matchCount/2].Card.transform.position,ink);
        float elapsed = 0f;

        float linkWidth = link ? link.widthMultiplier : 0;
        while (elapsed < chargeTime)
        {
            elapsed += Time.deltaTime;

            float t = Mathf.Clamp01(elapsed / chargeTime);

            if (link)
            {
                link.widthMultiplier = linkWidth * Mathf.Lerp(.65f, 1.8f, t);
                link.endColor = Color.Lerp(ink, Color.white, .68f * t);
            }
            float energy = chargeCurve.Evaluate(t);
            charge.SetColor("_EmissionColor", ink * (energy * 2.2f * tempo));
            charge.SetColor("_BaseColor", Color.Lerp(Color.white, ink * 2f + Color.white * .65f, energy));
            foreach (var surface in surfaces) surface.SetPropertyBlock(charge);
            float scaleMultiplier =
                1f + energy * matchScaleBoost;

            for (int i = 0; i < matchCount; i++)
            {
                entries[startIndex + i].Card.transform.localScale =
                    originalScales[i] * scaleMultiplier;
            }

            if (elapsed < chargeTime) yield return null;
        }

        for (int i = 0; i < matchCount; i++)
        {
            entries[startIndex + i].Card.transform.localScale =
                originalScales[i];
        }

        foreach (var surface in surfaces) surface.SetPropertyBlock(null);
        if (link != null)
        {
            Destroy(link.gameObject);
        }
    }
}