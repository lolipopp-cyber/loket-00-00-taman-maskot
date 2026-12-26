using UnityEngine;

/// <summary>
/// Starter script untuk LOKET 00:00 — Taman Maskot.
/// Mengatur Shift (1-365), tingkat kebisingan (Noise Meter), dan status kejaran monster.
/// </summary>
public class SceneBootstrap : MonoBehaviour
{
    [Header("Shift Settings")]
    [Range(1, 365)]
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
        Debug.Log($"[Shift {currentShift}] Bubu-TOA mendengar suara! Chase dimulai.");
    }

    public void AdvanceShift()
    {
        if (currentShift < 365)
        {
            currentShift++;
            isBeingChased = false;
            noiseLevel = 0f;
            Debug.Log($"Berpindah ke Shift {currentShift} / 365");
        }
        else
        {
            Debug.Log("Malam ke-365 tercapai. Cek 12 Cap Musim, 7 Pita Rusak, dan 1 Kode Suara.");
        }
    }
}
