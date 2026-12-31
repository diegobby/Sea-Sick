using UnityEngine;

// Put on an area with a Collider2D (Is Trigger) - e.g. the dock or the house floor.
// Anything with Footsteps that walks in uses this footstep sound instead.
[RequireComponent(typeof(Collider2D))]
public class SurfaceZone : MonoBehaviour
{
    public string footstepSound = "footstep_wood";

    void Reset() { GetComponent<Collider2D>().isTrigger = true; }

    void OnTriggerEnter2D(Collider2D other)
    {
        var f = other.GetComponentInParent<Footsteps>();
        if (f != null) f.SetSurface(footstepSound);
    }

    void OnTriggerExit2D(Collider2D other)
    {
        var f = other.GetComponentInParent<Footsteps>();
        if (f != null) f.ClearSurface(footstepSound);
    }
}
