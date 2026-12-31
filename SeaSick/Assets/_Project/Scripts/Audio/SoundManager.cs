using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Creates itself automatically when the game starts - no need to put it in a scene.
// Loads Resources/SoundLibrary. Use the static Sound class to play things:
//   Sound.Play("fish_caught");
//   Sound.PlayAt("enemy_hurt", transform.position);
//   Sound.Music("music_home");
public class SoundManager : MonoBehaviour
{
    public static SoundManager Instance { get; private set; }

    const int PoolSize = 24;
    const string PrefsKey = "SeaSick.Volume.";

    SoundLibrary library;

    class Voice
    {
        public AudioSource source;
        public SoundEntry entry;
        public float baseVolume;
        public float startedAt;
    }
    readonly List<Voice> voices = new List<Voice>();

    AudioSource musicA, musicB;
    bool musicOnA = true;
    SoundEntry currentMusic;
    float musicBaseVolume = 1f;
    Coroutine musicFade;

    readonly Dictionary<string, float> lastPlayed = new Dictionary<string, float>();
    readonly Dictionary<string, int> lastIndex = new Dictionary<string, int>();
    readonly HashSet<string> warned = new HashSet<string>();

    float master = 1f;
    readonly float[] categoryVolume = { 1f, 1f, 1f, 1f, 1f };

    AudioListener listener;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        if (Instance != null) return;
        var go = new GameObject("[SoundManager]");
        go.AddComponent<SoundManager>();
        DontDestroyOnLoad(go);
    }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;

        library = Resources.Load<SoundLibrary>("SoundLibrary");
        if (library == null)
            Debug.LogWarning("[Sound] No SoundLibrary found. Run 'Sea Sick > Audio > Rebuild Sound Library'.");

        for (int i = 0; i < PoolSize; i++)
        {
            var child = new GameObject("Voice " + i);   // own object so spatial sounds can sit anywhere
            child.transform.SetParent(transform);
            var src = child.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.dopplerLevel = 0f;
            src.rolloffMode = AudioRolloffMode.Linear;
            voices.Add(new Voice { source = src });
        }
        musicA = MakeMusicSource();
        musicB = MakeMusicSource();

        master = PlayerPrefs.GetFloat(PrefsKey + "Master", 1f);
        for (int i = 0; i < categoryVolume.Length; i++)
            categoryVolume[i] = PlayerPrefs.GetFloat(PrefsKey + (SoundCategory)i, 1f);
    }

    AudioSource MakeMusicSource()
    {
        var s = gameObject.AddComponent<AudioSource>();
        s.playOnAwake = false; s.loop = true; s.spatialBlend = 0f; s.volume = 0f;
        return s;
    }

    // ---------------- sound effects ----------------

    public AudioSource Play(string id, Vector3? worldPosition = null, float volumeScale = 1f)
    {
        var e = Find(id);
        if (e == null) return null;

        if (e.category == SoundCategory.Music) { PlayMusic(id); return null; }

        string key = e.id.ToLowerInvariant();
        float now = Time.unscaledTime;
        if (lastPlayed.TryGetValue(key, out float t) && now - t < e.cooldown) return null;

        int playing = 0;
        foreach (var v in voices) if (v.entry == e && v.source.isPlaying) playing++;
        if (playing >= Mathf.Max(1, e.maxInstances)) return null;

        var clip = PickClip(e, key);
        if (clip == null) return null;

        var voice = GetFreeVoice();
        var src = voice.source;
        src.Stop();
        src.clip = clip;
        src.loop = e.loop;
        src.pitch = e.pitch + Random.Range(-e.pitchVariance, e.pitchVariance);
        voice.entry = e;
        voice.baseVolume = Mathf.Clamp01(e.volume + Random.Range(-e.volumeVariance, e.volumeVariance)) * volumeScale;
        voice.startedAt = now;
        src.volume = voice.baseVolume * VolumeFor(e.category);
        src.outputAudioMixerGroup = library != null ? library.GroupFor(e.category) : null;

        if (e.spatial && worldPosition.HasValue)
        {
            src.spatialBlend = 1f;
            src.minDistance = e.minDistance;
            src.maxDistance = e.maxDistance;
            Vector3 p = worldPosition.Value;
            p.z = ListenerZ();               // 2D: keep the sound on the camera's plane so distance = map distance
            src.transform.position = p;
        }
        else
        {
            src.spatialBlend = 0f;
        }

        src.Play();
        lastPlayed[key] = now;
        return src;
    }

    public void Stop(AudioSource src)
    {
        if (src == null) return;
        src.Stop();
        foreach (var v in voices) if (v.source == src) v.entry = null;
    }

    public void StopAll(string id)
    {
        var e = Find(id, quiet: true);
        if (e == null) return;
        foreach (var v in voices) if (v.entry == e) { v.source.Stop(); v.entry = null; }
    }

    AudioClip PickClip(SoundEntry e, string key)
    {
        if (e.clips == null || e.clips.Length == 0)
        {
            if (warned.Add("noclip:" + key)) Debug.LogWarning($"[Sound] '{e.id}' has no clips.");
            return null;
        }
        int count = e.clips.Length;
        int i = Random.Range(0, count);
        if (e.avoidRepeat && count > 1 && lastIndex.TryGetValue(key, out int last) && i == last)
            i = (i + 1 + Random.Range(0, count - 1)) % count;
        lastIndex[key] = i;
        return e.clips[i];
    }

    Voice GetFreeVoice()
    {
        Voice oldest = voices[0];
        foreach (var v in voices)
        {
            if (!v.source.isPlaying) return v;
            if (!v.source.loop && v.startedAt < oldest.startedAt) oldest = v;
        }
        return oldest; // all busy: steal the oldest one-shot
    }

    SoundEntry Find(string id, bool quiet = false)
    {
        if (library == null || string.IsNullOrEmpty(id)) return null;
        var e = library.Get(id);
        if (e == null && !quiet && warned.Add("missing:" + id))
            Debug.LogWarning($"[Sound] No sound named '{id}'. Check the file name in _Project/Audio, then Rebuild Sound Library.");
        return e;
    }

    float ListenerZ()
    {
        if (listener == null) listener = FindAnyObjectByType<AudioListener>();
        return listener != null ? listener.transform.position.z : 0f;
    }

    // ---------------- music ----------------

    public void PlayMusic(string id, float fadeSeconds = 1.5f)
    {
        var e = Find(id);
        if (e == null || e.clips == null || e.clips.Length == 0) return;
        if (currentMusic == e) return;

        currentMusic = e;
        musicBaseVolume = e.volume;
        var from = musicOnA ? musicA : musicB;
        var to = musicOnA ? musicB : musicA;
        musicOnA = !musicOnA;

        to.clip = e.clips[Random.Range(0, e.clips.Length)];
        to.loop = e.loop;
        to.pitch = e.pitch;
        to.outputAudioMixerGroup = library.GroupFor(SoundCategory.Music);
        to.volume = 0f;
        to.Play();

        if (musicFade != null) StopCoroutine(musicFade);
        musicFade = StartCoroutine(Crossfade(from, to, fadeSeconds));
    }

    public void StopMusic(float fadeSeconds = 1.5f)
    {
        currentMusic = null;
        if (musicFade != null) StopCoroutine(musicFade);
        StartCoroutine(Crossfade(musicOnA ? musicB : musicA, null, fadeSeconds));
        musicFade = StartCoroutine(Crossfade(musicOnA ? musicA : musicB, null, fadeSeconds));
    }

    IEnumerator Crossfade(AudioSource from, AudioSource to, float seconds)
    {
        float fromStart = from != null ? from.volume : 0f;
        float t = 0f;
        while (t < seconds)
        {
            t += Time.unscaledDeltaTime;
            float k = seconds > 0f ? Mathf.Clamp01(t / seconds) : 1f;
            if (from != null) from.volume = Mathf.Lerp(fromStart, 0f, k);
            if (to != null) to.volume = Mathf.Lerp(0f, musicBaseVolume * VolumeFor(SoundCategory.Music), k);
            yield return null;
        }
        if (from != null) { from.volume = 0f; from.Stop(); }
        musicFade = null;
    }

    // ---------------- volume settings (saved) ----------------

    public float MasterVolume
    {
        get => master;
        set { master = Mathf.Clamp01(value); PlayerPrefs.SetFloat(PrefsKey + "Master", master); RefreshVolumes(); }
    }

    public float GetVolume(SoundCategory c) => categoryVolume[(int)c];

    public void SetVolume(SoundCategory c, float value)
    {
        categoryVolume[(int)c] = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(PrefsKey + c, categoryVolume[(int)c]);
        RefreshVolumes();
    }

    float VolumeFor(SoundCategory c) => master * categoryVolume[(int)c];

    void RefreshVolumes()
    {
        foreach (var v in voices)
            if (v.entry != null && v.source.isPlaying)
                v.source.volume = v.baseVolume * VolumeFor(v.entry.category);
        var active = musicOnA ? musicA : musicB;
        if (currentMusic != null && musicFade == null) active.volume = musicBaseVolume * VolumeFor(SoundCategory.Music);
    }
}

// Short, easy calls from any script.
public static class Sound
{
    public static AudioSource Play(string id, float volumeScale = 1f) =>
        SoundManager.Instance != null ? SoundManager.Instance.Play(id, null, volumeScale) : null;

    public static AudioSource PlayAt(string id, Vector3 worldPosition, float volumeScale = 1f) =>
        SoundManager.Instance != null ? SoundManager.Instance.Play(id, worldPosition, volumeScale) : null;

    public static void Stop(AudioSource playing) { if (SoundManager.Instance != null) SoundManager.Instance.Stop(playing); }
    public static void StopAll(string id) { if (SoundManager.Instance != null) SoundManager.Instance.StopAll(id); }

    public static void Music(string id, float fadeSeconds = 1.5f) { if (SoundManager.Instance != null) SoundManager.Instance.PlayMusic(id, fadeSeconds); }
    public static void StopMusic(float fadeSeconds = 1.5f) { if (SoundManager.Instance != null) SoundManager.Instance.StopMusic(fadeSeconds); }
}
