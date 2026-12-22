using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

// Runs the fishing minigame: cast > wait > hook (skill check) > reel > result.
// Space or left click to act; hold to reel. Escape cancels.
public class FishingController : MonoBehaviour
{
    public enum State { Off, Cast, Wait, Hook, Reel, Result }

    [SerializeField] FishingSettings settings;
    [SerializeField] FishingUI ui;
    [Tooltip("Frozen while fishing so the player can't walk away")]
    [SerializeField] PlayerMovement playerMovement;

    [Header("Events")]
    public UnityEvent<FishType, bool> onCaught;   // fish, wasSick
    public UnityEvent onEscaped;

    public State Current { get; private set; } = State.Off;
    public bool IsFishing => Current != State.Off;

    float stateTime, waitTime;
    float needle, zoneStart, zoneWidth, greatWidth;
    float fishAngle, fishVel, fishTarget, turnTimer, glitch;
    float barAngle, barVel, meter;
    bool great, sick, onFish;
    FishType fish;

    // ---------- input ----------
    static bool Pressed() =>
        (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame) ||
        (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);

    static bool Held() =>
        (Keyboard.current != null && Keyboard.current.spaceKey.isPressed) ||
        (Mouse.current != null && Mouse.current.leftButton.isPressed);

    // ---------- public ----------
    public void Begin()
    {
        if (IsFishing || settings == null || ui == null) return;
        if (playerMovement) playerMovement.SetFrozen(true);
        fish = null;
        SetState(State.Cast);
        ui.Show(true);
        ui.ShowCasting();
    }

    public void End()
    {
        SetState(State.Off);
        ui.Show(false);
        if (playerMovement) playerMovement.SetFrozen(false);
    }

    // ---------- loop ----------
    void Update()
    {
        if (!IsFishing) return;

        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) { End(); return; }

        float dt = Time.deltaTime;
        stateTime += dt;
        bool pressed = Pressed();

        switch (Current)
        {
            case State.Cast:
                if (pressed) { Finish(false, "Too early. The fish got spooked."); break; }
                if (stateTime > 0.6f)
                {
                    SetState(State.Wait);
                    waitTime = Random.Range(settings.biteDelay.x, settings.biteDelay.y);
                    ui.SetStatus("Waiting for a bite…");
                }
                break;

            case State.Wait:
                if (pressed) { Finish(false, "Too early. The fish got spooked."); break; }
                if (stateTime >= waitTime) StartHook();
                break;

            case State.Hook:
                needle += settings.needleSpeed * dt;
                ui.UpdateNeedle(needle);
                if (pressed) JudgeHook();
                else if (needle > 360f) Finish(false, "Too slow. The fish spat the hook.");
                break;

            case State.Reel:
                UpdateReel(dt);
                break;

            case State.Result:
                if (pressed) End();
                break;
        }
    }

    void SetState(State s) { Current = s; stateTime = 0f; }

    // ---------- phase 1: hook ----------
    void StartHook()
    {
        var list = settings.fish;
        fish = (list != null && list.Length > 0) ? list[Random.Range(0, list.Length)] : new FishType("Fish", 1f);
        sick = settings.plagueEnabled && Random.value < settings.sickChance;

        zoneWidth = settings.hookZone;
        zoneStart = Random.Range(100f, Mathf.Max(101f, 350f - zoneWidth));
        greatWidth = zoneWidth * settings.greatPercent / 100f;
        needle = 0f;

        SetState(State.Hook);
        ui.ShowHook(zoneStart, zoneWidth, greatWidth, fish.name);
    }

    void JudgeHook()
    {
        if (greatWidth > 0f && needle >= zoneStart && needle <= zoneStart + greatWidth) StartReel(true);
        else if (needle >= zoneStart && needle <= zoneStart + zoneWidth) StartReel(false);
        else Finish(false, "Missed the hook.");
    }

    // ---------- phase 2: reel ----------
    void StartReel(bool wasGreat)
    {
        great = wasGreat;
        fishAngle = Random.Range(0f, 360f);
        barAngle = fishAngle;
        barVel = fishVel = fishTarget = turnTimer = glitch = 0f;
        meter = (great ? settings.greatStartMeter : settings.startMeter) / 100f;

        SetState(State.Reel);
        ui.ShowReel(fish.name, sick, great);
    }

    void UpdateReel(float dt)
    {
        float mult = fish.difficulty * (sick ? settings.sickSpeedMultiplier : 1f);

        // Fish picks a new speed/direction every so often
        turnTimer -= dt;
        if (turnTimer <= 0f)
        {
            float baseTime = Mathf.Lerp(1.6f, 0.3f, settings.erratic / 100f);
            turnTimer = baseTime / mult * Random.Range(0.6f, 1.4f);
            fishTarget = Random.Range(-1f, 1f) * settings.fishSpeed * mult;
            if (Random.value < 0.2f) fishTarget *= 0.15f; // sometimes it nearly stops
        }

        // Sick fish reverse suddenly
        if (sick && Random.value < dt * settings.reversalsPerSec)
        {
            fishVel = -fishVel * 1.6f;
            fishTarget = -fishTarget;
            glitch = 0.4f;
        }
        glitch = Mathf.Max(0f, glitch - dt);

        fishVel += (fishTarget - fishVel) * Mathf.Min(1f, dt * 4f);
        fishAngle = Mathf.Repeat(fishAngle + fishVel * dt, 360f);

        // Player bar: hold pushes clockwise, release drifts back
        barVel += (Held() ? settings.reelPower : -settings.driftBack) * dt;
        barVel *= Mathf.Max(0f, 1f - settings.damping * dt);
        barAngle = Mathf.Repeat(barAngle + barVel * dt, 360f);

        onFish = Mathf.Abs(Mathf.DeltaAngle(fishAngle, barAngle)) <= settings.barSize / 2f;
        meter += (onFish ? settings.fillPerSec : -settings.drainPerSec) / 100f * dt;
        meter = Mathf.Clamp01(meter);

        ui.UpdateReel(barAngle, settings.barSize, fishAngle, fishVel, meter, onFish, sick, glitch);

        if (meter >= 1f) Finish(true, $"Caught a {(sick ? "sick " : "")}{fish.name}!");
        else if (meter <= 0f) Finish(false, "It got away.");
    }

    // ---------- result ----------
    void Finish(bool caught, string message)
    {
        SetState(State.Result);
        ui.ShowResult(caught, message);
        if (caught) onCaught?.Invoke(fish, sick);
        else onEscaped?.Invoke();
    }
}
