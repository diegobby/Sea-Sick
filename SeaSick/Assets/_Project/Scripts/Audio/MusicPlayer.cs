using UnityEngine;

// Drop one in a scene to start its music and ambience when the scene loads.
// Also works as an area trigger (Collider2D, Is Trigger): music changes when the player walks in.
public class MusicPlayer : MonoBehaviour
{
    public string music = "music_home";
    [Tooltip("Looping background sound like waves or wind. Optional.")]
    public string ambience = "";
    public float fadeSeconds = 2f;

    [Header("When to play")]
    public bool playOnStart = true;
    public bool playOnPlayerEnter;
    public string playerTag = "Player";

    AudioSource ambienceSource;

    void Start() { if (playOnStart) Begin(); }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (playOnPlayerEnter && other.CompareTag(playerTag)) Begin();
    }

    public void Begin()
    {
        if (!string.IsNullOrEmpty(music)) Sound.Music(music, fadeSeconds);
        if (!string.IsNullOrEmpty(ambience) && (ambienceSource == null || !ambienceSource.isPlaying))
            ambienceSource = Sound.Play(ambience);
    }

    void OnDestroy() { if (ambienceSource != null) Sound.Stop(ambienceSource); }
}
