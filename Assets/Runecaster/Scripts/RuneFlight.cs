using System;
using System.Collections;
using UnityEngine;

public class RuneFlight : MonoBehaviour
{
    public void BeginFlight(Vector3 destination, Quaternion rotation, float duration, float height,
        Action<GameObject> arrived, MonoBehaviour owner = null, Vector3 bend = default, AnimationCurve progress = null)
    {
        // The battle component owns the clock. Losing a transient renderer cannot strand settlement.
        var visual = gameObject;
        var start = transform.position;
        var startRotation = transform.rotation;
        var control = (start + destination) * .5f + Vector3.up * height + bend;
        (owner ? owner : this).StartCoroutine(Travel(visual, start, control, destination,
            startRotation, rotation, Mathf.Max(.01f, duration), arrived, progress));
    }

    static IEnumerator Travel(GameObject visual, Vector3 start, Vector3 control, Vector3 end,
        Quaternion from, Quaternion to, float duration, Action<GameObject> arrived, AnimationCurve progress)
    {
        for (float elapsed = 0; elapsed < duration; elapsed += Time.deltaTime)
        {
            float t = elapsed / duration;
            if (progress != null) t = Mathf.Clamp01(progress.Evaluate(t));
            if (visual)
                visual.transform.SetPositionAndRotation(Vector3.Lerp(Vector3.Lerp(start, control, t),
                    Vector3.Lerp(control, end, t), t), Quaternion.Slerp(from, to, t));
            yield return null;
        }
        if (visual) visual.transform.SetPositionAndRotation(end, to);
        arrived?.Invoke(visual);
    }
}