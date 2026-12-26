using System.Collections.Generic;
using UnityEngine;

/// <summary>Small helpers for building props and mascots from primitives.</summary>
public static class Shapes
{
    static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

    public static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;

    /// <summary>Base materials come from Resources so that their shader variants reach the build.</summary>
    public static Material Mat(Color color, float smoothness = 0.3f, float glow = 0f, string surface = "Lit")
    {
        string source = glow > 0f ? "Emissive" : surface;
        string key = source + ColorUtility.ToHtmlStringRGBA(color) + smoothness + "/" + glow;
        if (cache.TryGetValue(key, out var found) && found != null) return found;
        var mat = new Material(Resources.Load<Material>("Materials/" + source));
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Smoothness", smoothness);
        if (glow > 0f) mat.SetColor("_EmissionColor", color * glow);
        cache[key] = mat;
        return mat;
    }

    public static GameObject Part(PrimitiveType type, Transform parent, Vector3 position, Vector3 scale, Material mat, bool collider = false, Vector3 euler = default)
    {
        var go = GameObject.CreatePrimitive(type);
        if (!collider)
        {
            var c = go.GetComponent<Collider>();
            c.enabled = false;
            Object.Destroy(c);
        }
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localEulerAngles = euler;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }
}
