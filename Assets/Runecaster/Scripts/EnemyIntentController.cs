using UnityEngine;

public class EnemyIntentController : MonoBehaviour
{
    [SerializeField]
    private EnemyIntentStep[] intents;

    public event System.Action Changed;
    private int currentIndex;
    private int remainingThrows;
    private bool hasDelayed;

    public EnemyIntentStep CurrentIntent
        => intents[currentIndex];

    public int RemainingThrows => remainingThrows;

    public bool IsReady => remainingThrows <= 0;

    private void Awake()
    {
        // TODO：
        // 初始化 currentIndex
        // 调用 LoadCurrentIntent()
        currentIndex = 0;
        LoadCurrentIntent();
    }

    private void LoadCurrentIntent()
    {
        // TODO 1：
        // 从 CurrentIntent.Throws 读取倒计时
        remainingThrows = CurrentIntent.Throws;
        // TODO 2：
        // 重置 hasDelayed
        hasDelayed = false;
        Changed?.Invoke();
    }

    public void AdvanceCountdown()
    {
        // TODO：
        // 如果剩余倒计时大于 0，则减 1
        if (remainingThrows > 0)
        {
            remainingThrows--;
            Changed?.Invoke();
        }
    }

    public bool TryDelay()
    {
        // TODO 1：
        // 如果已经延迟过，返回 false
        if (hasDelayed)
        {
            return false;
        }
        // TODO 2：
        // 剩余倒计时增加 1
        remainingThrows++;
        // TODO 3：
        // 记录本次行动已经被延迟
        hasDelayed = true;
        Changed?.Invoke();
        // TODO 4：
        // 返回 true
        return true;
    }

    public void CompleteIntent()
    {
        // TODO 1：
        // 将 currentIndex 移动到下一项
        // 如果到达数组末尾，则回到开头
        currentIndex = (currentIndex + 1) % intents.Length;
        // TODO 2：
        // 调用 LoadCurrentIntent()
        LoadCurrentIntent();
    }
}