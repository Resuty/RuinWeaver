using UnityEngine;

public class PlayerFacingController : MonoBehaviour
{
    [SerializeField] private TargetSelector targetSelector;
    [SerializeField] private float turnSpeed = 360f;
    private Quaternion targetRotation;
    private bool directionLocked;
    private void OnEnable(){
        targetSelector.TargetChanged += OnTargetChanged;
        targetRotation = transform.rotation;
        OnTargetChanged(targetSelector.CurrentIndex);
    }

    private void OnDisable(){
        targetSelector.TargetChanged -= OnTargetChanged;
    }

    private void OnTargetChanged(int index)
    {
        if (directionLocked)
            return;

        Vector3 direction =
            targetSelector.CurrentTarget.position - transform.position;

        direction.y = 0f;

        if (direction.sqrMagnitude < 0.000001f)
            return;

        targetRotation = Quaternion.LookRotation(direction);
    }
    // Update is called once per frame
    void Update()
    {
        transform.rotation = Quaternion.RotateTowards(
            transform.rotation,
            targetRotation,
            turnSpeed * Time.deltaTime
        );
    }
    public void SetDirectionLocked(bool locked)
    {
        directionLocked = locked;

        if (!locked)
        {
            OnTargetChanged(targetSelector.CurrentIndex);
        }
    }
}
