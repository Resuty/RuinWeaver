using UnityEngine;
using System.Collections.Generic;

public class RuneQueue : MonoBehaviour
{
    [SerializeField] private RuneData[] runeTypes;

    private Queue<RuneData> queue = new Queue<RuneData>();

    public event System.Action Drawn;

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
        // TODO：读取队首，不删除
        return queue.Peek();
    }

    public RuneData DrawNext()
    {
        // TODO 1：取出队首符牌，保存到局部变量
        RuneData nextRune = queue.Dequeue();

        // TODO 2：调用 EnsurePreview()
        EnsurePreview();

        // TODO 3：返回取出的符牌
        Drawn?.Invoke();
        return nextRune;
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