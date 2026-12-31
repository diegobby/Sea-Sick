using UnityEngine;

// Plays footstep sounds while the object is moving. Put it on the Player (or any NPC/enemy).
// Optional surfaces: add a SurfaceZone (trigger) to grass/wood/sand areas to swap the sound.
[RequireComponent(typeof(Rigidbody2D))]
public class Footsteps : MonoBehaviour
{
    [Tooltip("Used when not standing in a SurfaceZone.")]
    public string defaultSound = "footstep_grass";
    [Tooltip("Seconds between steps at full speed. Match it to the walk animation.")]
    public float stepInterval = 0.3f;
    public float minSpeed = 0.2f;
    [Range(0f, 1f)] public float volume = 0.8f;

    Rigidbody2D rb;
    float timer;
    string surfaceSound;

    void Awake() { rb = GetComponent<Rigidbody2D>(); }

    void Update()
    {
        if (rb.linearVelocity.magnitude < minSpeed) { timer = 0f; return; }
        timer -= Time.deltaTime;
        if (timer <= 0f)
        {
            Sound.PlayAt(string.IsNullOrEmpty(surfaceSound) ? defaultSound : surfaceSound, transform.position, volume);
            timer = stepInterval;
        }
    }

    public void SetSurface(string soundId) => surfaceSound = soundId;
    public void ClearSurface(string soundId) { if (surfaceSound == soundId) surfaceSound = null; }
}
