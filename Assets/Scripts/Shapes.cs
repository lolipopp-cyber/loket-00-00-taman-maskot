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

    /// <summary>A model from Resources/Props. Wall props have their back at local z = 0.</summary>
    public static GameObject Prop(string label, Transform parent, Vector3 position, Quaternion rotation)
    {
        var go = Object.Instantiate(Resources.Load<GameObject>("Props/" + label), parent, false);
        go.name = label;
        go.transform.localPosition = position;
        go.transform.localRotation = rotation;
        return go;
    }

    static readonly Mesh[] slabs = new Mesh[4];

    /// <summary>A box whose sides all have an upright 0..1 texture. The variant shifts the texture, so that neighbours differ.</summary>
    public static GameObject Slab(Transform parent, Vector3 position, Vector3 scale, Material mat, int variant = 0)
    {
        variant %= slabs.Length;
        if (slabs[variant] == null) slabs[variant] = SlabMesh(variant * 0.25f);
        var go = new GameObject("Slab");
        go.AddComponent<MeshFilter>().sharedMesh = slabs[variant];
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        go.AddComponent<BoxCollider>();
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localScale = scale;
        return go;
    }

    static Mesh SlabMesh(float shift)
    {
        var points = new List<Vector3>();
        var normals = new List<Vector3>();
        var uv = new List<Vector2>();
        var faces = new List<int>();
        foreach (var n in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right, Vector3.up, Vector3.down })
        {
            Vector3 up = n.y == 0f ? Vector3.up : Vector3.forward, right = Vector3.Cross(up, -n);
            int start = points.Count;
            for (int i = 0; i < 4; i++)
            {
                float u = i % 2, v = i / 2;
                points.Add((n + right * (u * 2f - 1f) + up * (v * 2f - 1f)) / 2f);
                normals.Add(n);
                uv.Add(new Vector2(u + shift, v));
            }
            faces.AddRange(new[] { start, start + 2, start + 1, start + 1, start + 2, start + 3 });
        }
        var mesh = new Mesh { name = "Slab" };
        mesh.SetVertices(points);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(faces, 0);
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        return mesh;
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
