using UnityEngine;

public class RuneHandView : MonoBehaviour
{
    [SerializeField] private RuneQueue runeQueue;
    [SerializeField] private Transform throwSocket;

    private GameObject heldCard;

    private void Start()
    {
        runeQueue.SelectionChanged += RefreshCard;
        RefreshCard();
    }

    void OnDestroy() { if (runeQueue) runeQueue.SelectionChanged -= RefreshCard; }

    public void RefreshCard()
    {
        // 如果 heldCard 不为空，销毁旧的符牌实例
        if (heldCard != null)
        {
            heldCard.SetActive(false);
            Destroy(heldCard);
        }
        // 使用 PeekNext() 获取当前符牌的 RuneData
        RuneData nextRune = runeQueue.PeekNext();
        // 从 RuneData 中获取 CardPrefab
        GameObject cardPrefab = nextRune.CardPrefab;
        // 使用 Instantiate 创建符牌
        // 将 throwSocket 设置为父对象
        // 将返回值保存到 heldCard
        heldCard = Instantiate(cardPrefab, throwSocket);
        // 将 heldCard 的 localPosition 设置为零
        // 将 localRotation 设置为单位四元数
        heldCard.transform.localPosition = Vector3.zero;
        heldCard.transform.localRotation = Quaternion.identity;
    }
    public GameObject TakeHeldCard()
    {
        // TODO 1：如果 heldCard 为空，返回 null
        if (heldCard == null)
        {
            return null;
        }
        // TODO 2：使用一个局部变量保存 heldCard 的引用
        GameObject cardToReturn = heldCard;
        // TODO 3：将 heldCard 设置为 null
        heldCard = null;
        // TODO 4：解除符牌的父子关系，保持世界变换
        cardToReturn.transform.SetParent(null, true);
        // TODO 5：返回符牌实例
        return cardToReturn;
    }
}