using UnityEngine;
using System.Collections.Generic;

public class RuneQueue : MonoBehaviour
{
    [SerializeField] private RuneData[] runeTypes;

    private Queue<RuneData> queue = new Queue<RuneData>();

    public event System.Action Drawn;
    public event System.Action SelectionChanged;
    public const int SelectableCount = 3;
    public int SelectedSlot { get; private set; }
    public int LastDrawnSlot { get; private set; }

    public bool Select(int index)
    {
        if (index < 0 || index >= SelectableCount) return false;
        if (index != SelectedSlot)
        {
            SelectedSlot = index;
            SelectionChanged?.Invoke();
        }
        return true;
    }

    private const int PreviewCount = 5;
    private const int CopiesPerType = 3;

    private void Awake()
    {
        EnsurePreview();
        // TODO：调用 EnsurePreview 初始化队列
    }

    private void AddShuffledBag()
    {
        List<RuneData> bag = new List<RuneData>();
        for(int i=0; i<runeTypes.Length;i++){
            for(int j=0;j<CopiesPerType;j++){
                bag.Add(runeTypes[i]);
            }
        }
        // 使用 Fisher-Yates 算法打乱 bag
        for (int i = bag.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            RuneData temp = bag[i];
            bag[i] = bag[j];
            bag[j] = temp;
        }
        // 将洗牌后的元素依次 Enqueue 到 queue
        foreach (RuneData rune in bag)
        {
            queue.Enqueue(rune);
        }
    }

    private void EnsurePreview()
    {
        // 当 queue.Count 不足 PreviewCount 时
        // 调用 AddShuffledBag()
        if (queue.Count < PreviewCount)
        {
            AddShuffledBag();
        }
    }

    public RuneData PeekNext()
    {
        return PeekSlot(SelectedSlot);
    }

    public RuneData PeekSlot(int index)
    {
        foreach(var rune in queue)
            if(index--==0)return rune;
        throw new System.ArgumentOutOfRangeException(nameof(index));
    }

    public RuneData DrawNext() => DrawAt(SelectedSlot);

    public RuneData DrawAt(int index)
    {
        if (index < 0 || index >= SelectableCount || index >= queue.Count)
            throw new System.ArgumentOutOfRangeException(nameof(index));

        // Restore the order of the skipped prefix after removing one entry.
        int count = queue.Count;
        RuneData drawn = null;
        if (index == 0) drawn = queue.Dequeue();
        else
        {
            for (int i = 0; i < count; i++)
            {
                var rune = queue.Dequeue();
                if (i == index) drawn = rune;
                else queue.Enqueue(rune);
            }
        }
        LastDrawnSlot = index;
        EnsurePreview();
        Drawn?.Invoke();
        return drawn;
    }

    public List<RuneData> GetPreview()
    {
        List<RuneData> preview = new List<RuneData>();

        // TODO 1：使用 foreach 遍历 queue
        foreach (RuneData rune in queue)
        {
            preview.Add(rune);
            if (preview.Count >= PreviewCount)
            {
                break;
            }
        }
        return preview;
    }
}