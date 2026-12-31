using UnityEngine;

// Play sounds without writing code.
//  - Hook "PlaySound" up to any UnityEvent in the Inspector (Fishing onCaught, Combat onHitLanded, buttons...)
//    and type the sound name in the box.
//  - Animation Events: add an event on a clip frame, pick PlaySound, type the sound name.
//  - Or tick "Play On Enable" / "Play On Player Enter" for simple cases.
public class SoundTrigger : MonoBehaviour
{
    [Tooltip("Sound used by Play() and the automatic options below.")]
    public string soundId;

    [Tooltip("Spatial sounds play from this object's position.")]
    public bool playAtThisPosition = true;

    [Header("Automatic")]
    public bool playOnEnable;
    [Tooltip("Needs a Collider2D set to Is Trigger on this object.")]
    public bool playOnPlayerEnter;
    public string playerTag = "Player";
    public bool onlyOnce;

    bool played;

    void OnEnable() { if (playOnEnable) Play(); }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (playOnPlayerEnter && other.CompareTag(playerTag)) Play();
    }

    public void Play() => PlaySound(soundId);

    public void PlaySound(string id)
    {
        if (onlyOnce && played) return;
        played = true;
        if (playAtThisPosition) Sound.PlayAt(id, transform.position);
        else Sound.Play(id);
    }

    public void PlayMusic(string id) => Sound.Music(id);
    public void StopMusic() => Sound.StopMusic();
}
