using UnityEngine;

/// <summary>
/// Hiding: decides whether the mascot saw the player step in, quiets the breath
/// and plays the heartbeat while the mascot walks past.
/// </summary>
public class HideSpotController : MonoBehaviour
{
    // Far enough behind the slot that the slats frame the view.
    public static readonly Vector3 Eye = new Vector3(0f, 1.6f, 0.02f);
    public const float MaxYaw = 34f, MaxPitch = 16f;
    const float HeartRange = 9f, HiddenBreath = 0.07f;

    public GameDirector game;

    /// <summary>The mascot watched the player step in, so this spot is not safe.</summary>
    public bool Spotted { get; private set; }
    /// <summary>0 when the mascot is far away, 1 when it stands in front of the door.</summary>
    public float Fear { get; private set; }
    public bool Safe => game.player.Hidden != null && !Spotted;

    AudioSource breath;
    Light outside;
    float beatAt;

    public void Enter(HideSpot spot)
    {
        var monster = game.Threat;
        // In a chapter without a monster nothing can see the player.
        Spotted = monster != null && monster.SeesPlayer;
        if (monster != null) monster.RememberPlayer();
        game.player.Hide(spot);
        LightRoom(spot);
        beatAt = 0f;
        game.voice.Cue("director", "hide");
        game.Message(Spotted ? "It saw you go in!" : "Hold your breath. Not a sound.", 3f);
    }

    /// <summary>Eyes get used to the dark: a weak cold light shows what stands in front of the door.</summary>
    void LightRoom(HideSpot spot)
    {
        if (outside == null)
        {
            outside = new GameObject("Hiding Light").AddComponent<Light>();
            outside.color = new Color(0.62f, 0.80f, 1f);
            outside.range = 6f;
            outside.intensity = 3.2f;
        }
        outside.transform.position = spot.transform.TransformPoint(new Vector3(-0.55f, 2.45f, 0.75f));
        outside.enabled = true;
    }

    /// <summary>Called by the player when the hiding place is left.</summary>
    public void Leave()
    {
        if (outside != null) outside.enabled = false;
    }

    void Start()
    {
        breath = gameObject.AddComponent<AudioSource>();
        breath.clip = game.sound.Find("breath_player");
        breath.loop = true;
        breath.volume = 0f;
        breath.Play();
    }

    void Update()
    {
        bool active = game.State == GameState.Playing || game.State == GameState.Puzzle;
        bool hidden = active && game.player.Hidden != null;
        // Tired lungs are loud. Inside, the breath sinks to almost nothing within three seconds.
        float volume = !active ? 0f : hidden ? HiddenBreath : Mathf.Lerp(0.55f, 0.10f, game.player.Stamina);
        breath.volume = Mathf.MoveTowards(breath.volume, volume, Time.unscaledDeltaTime * 0.18f);

        Fear = hidden && game.Threat != null ? FearAt(game.Threat.DistanceTo(game.player)) : 0f;
        if (Fear <= 0f || Time.time < beatAt) return;
        beatAt = Time.time + Mathf.Lerp(1.15f, 0.42f, Fear);
        game.sound.Play("heart", Mathf.Lerp(0.25f, 1f, Fear));
    }

    public static float FearAt(float distance) => Mathf.InverseLerp(HeartRange, 1.6f, distance);
}
