using UnityEngine;

/// <summary>
/// MIDNIGHT BOOTH: THE MASCOT ARCHIVE.
/// Holds the current shift (1 to 1,095), the noise meter and whether a monster chases the player.
/// </summary>
public class SceneBootstrap : MonoBehaviour
{
    [Header("Shift Settings")]
    [Range(1, ShiftData.LastShift)]
    public int currentShift = 1;
    public bool testerSpeedrunMode = true;

    [Header("Noise & Chase")]
    public float noiseLevel = 0f;
    public float bubuToaTriggerThreshold = 70f;
    public bool isBeingChased = false;

    [Header("Atmosphere")]
    public Color fogColor = new Color32(0x08, 0x0A, 0x0C, 0xFF);
    [Range(0f, 0.2f)]
    public float fogDensity = 0.05f;
    public Color ambient = new Color(0.23f, 0.25f, 0.275f);

    /// <summary>Dark fog and cold ambient light, tinted a little by the lamps of the layer.</summary>
    public void ApplyAtmosphere(Color lamp)
    {
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = fogDensity;
        RenderSettings.fogColor = Color.Lerp(fogColor, lamp * 0.10f, 0.25f);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = Color.Lerp(ambient, lamp * 0.16f, 0.4f);
        RenderSettings.reflectionIntensity = 0.3f; // the default reflection is a blue sky
    }

    public void AddNoise(float amount)
    {
        noiseLevel = Mathf.Clamp(noiseLevel + amount, 0f, 100f);
        if (noiseLevel >= bubuToaTriggerThreshold && !isBeingChased)
        {
            StartChase();
        }
    }

    public void DecayNoise(float amount)
    {
        noiseLevel = Mathf.Clamp(noiseLevel - amount, 0f, 100f);
    }

    /// <summary>Called by the mascot AI when it sees the player. Patrol becomes a chase.</summary>
    public void Detect() => AddNoise(100f);

    private void StartChase()
    {
        isBeingChased = true;
        Debug.Log($"[Shift {currentShift}] A mascot heard the noise. The chase starts.");
    }

    public void AdvanceShift()
    {
        if (currentShift < ShiftData.LastShift)
        {
            currentShift++;
            isBeingChased = false;
            noiseLevel = 0f;
            Debug.Log($"Now at shift {currentShift} / {ShiftData.LastShift}");
        }
        else
        {
            Debug.Log("The last shift is done. Checking 12 season seals, 7 broken tapes and 1 voice code.");
        }
    }
}
