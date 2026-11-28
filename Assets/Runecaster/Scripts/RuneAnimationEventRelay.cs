using UnityEngine;

public class RuneAnimationEventRelay : MonoBehaviour
{
    [SerializeField] private RuneThrowController throwController;

    public void ReleaseRune()
    {
        throwController.ReleaseRune();
    }
}