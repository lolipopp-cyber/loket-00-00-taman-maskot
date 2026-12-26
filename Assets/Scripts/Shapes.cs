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

    /// <summary>Destroy that also works in the editor previews.</summary>
    public static void Kill(Object target)
    {
        if (Application.isPlaying) Object.Destroy(target);
        else Object.DestroyImmediate(target);
    }

    static readonly Dictionary<string, Mesh> lathes = new Dictionary<string, Mesh>();

    /// <summary>Spins a profile (radius, height) around the Y axis. Both sides are visible, so horns can be hollow.</summary>
    public static GameObject Lathe(string label, Transform parent, Vector3 position, Vector3 scale, Vector3 euler, Material mat, params Vector2[] profile)
    {
        const int Sides = 28;
        if (!lathes.TryGetValue(label, out var mesh) || mesh == null)
        {
            var points = new List<Vector3>();
            var uv = new List<Vector2>();
            var faces = new List<int>();
            for (int side = 0; side < 2; side++)
            {
                int start = points.Count;
                for (int i = 0; i < profile.Length; i++)
                    for (int s = 0; s <= Sides; s++)
                    {
                        float a = s * Mathf.PI * 2f / Sides;
                        points.Add(new Vector3(Mathf.Cos(a) * profile[i].x, profile[i].y, Mathf.Sin(a) * profile[i].x));
                        uv.Add(new Vector2(s / (float)Sides, i / (float)profile.Length));
                    }
                for (int i = 0; i < profile.Length - 1; i++)
                    for (int s = 0; s < Sides; s++)
                    {
                        int a = start + i * (Sides + 1) + s, b = a + Sides + 1;
                        faces.AddRange(side == 0 ? new[] { a, b, a + 1, a + 1, b, b + 1 } : new[] { a, a + 1, b, a + 1, b + 1, b });
                    }
            }
            mesh = new Mesh { name = label };
            mesh.SetVertices(points);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(faces, 0);
            mesh.RecalculateNormals();
            lathes[label] = mesh;
        }
        var go = new GameObject(label);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localEulerAngles = euler;
        go.transform.localScale = scale;
        return go;
    }

    public static GameObject Part(PrimitiveType type, Transform parent, Vector3 position, Vector3 scale, Material mat, bool collider = false, Vector3 euler = default)
    {
        var go = GameObject.CreatePrimitive(type);
        if (!collider)
        {
            var c = go.GetComponent<Collider>();
            // Null when engine stripping removed the collider class from the build.
            if (c != null)
            {
                c.enabled = false;
                Kill(c);
            }
        }
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localEulerAngles = euler;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }
}
