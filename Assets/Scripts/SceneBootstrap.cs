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
