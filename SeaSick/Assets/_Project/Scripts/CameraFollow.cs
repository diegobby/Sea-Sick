using UnityEngine;

// Put this on Main Camera. Drag the Player into "Target".
public class CameraFollow : MonoBehaviour
{
    public Transform target;

    [Tooltip("0 = snaps instantly. Higher = slower, floatier follow.")]
    [Range(0f, 0.5f)] public float smoothTime = 0.12f;

    [Tooltip("Nudge the view, e.g. Y 0.5 to look a bit above his feet.")]
    public Vector2 offset = new Vector2(0f, 0.5f);

    [Header("Keep the camera inside the map (optional)")]
    public bool useBounds = false;
    public Vector2 minPosition;   // bottom-left limit for the camera center
    public Vector2 maxPosition;   // top-right limit for the camera center

    Vector3 velocity;

    void Start()
    {
        if (target != null) SnapToTarget();
    }

    void LateUpdate()
    {
        if (target == null) return;

        Vector3 goal = GetGoal();
        transform.position = smoothTime <= 0f
            ? goal
            : Vector3.SmoothDamp(transform.position, goal, ref velocity, smoothTime);
    }

    Vector3 GetGoal()
    {
        Vector3 goal = new Vector3(target.position.x + offset.x,
                                   target.position.y + offset.y,
                                   transform.position.z); // keep camera's Z (-10)
        if (useBounds)
        {
            goal.x = Mathf.Clamp(goal.x, minPosition.x, maxPosition.x);
            goal.y = Mathf.Clamp(goal.y, minPosition.y, maxPosition.y);
        }
        return goal;
    }

    public void SnapToTarget()
    {
        transform.position = GetGoal();
        velocity = Vector3.zero;
    }
}