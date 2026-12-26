using UnityEngine;

/// <summary>Builds the five mascots. Pivot is at ground contact, 1 unit = 1 metre.</summary>
public static class MonsterFactory
{
    static readonly Color Ink = new Color(0.03f, 0.02f, 0.03f);

    public static Monster Build(string kind, Transform parent)
    {
        var root = new GameObject(kind).transform;
        root.SetParent(parent, false);
        var m = root.gameObject.AddComponent<Monster>();
        m.kind = kind;
        m.head = new GameObject("Head").transform;
        m.head.SetParent(root, false);
        switch (kind)
        {
            case "Bubu": Bubu(m, root); break;
            case "Kucing": Kucing(m, root); break;
            case "Ulat": Ulat(m, root); break;
            case "Dino": Dino(m, root); break;
            default: Raja(m, root); break;
        }
        return m;
    }

    static Material Rubber(string hex) => Shapes.Mat(Shapes.Hex(hex), 0.75f);

    static void Face(Transform head, float width, float eyeY, float z, float eye, Color iris)
    {
        for (int s = -1; s <= 1; s += 2)
        {
            // The right eye is larger: the mascot faces are broken.
            float size = s > 0 ? eye * 1.35f : eye;
            Shapes.Part(PrimitiveType.Sphere, head, new Vector3(s * width, eyeY, z), Vector3.one * size, Shapes.Mat(new Color(0.92f, 0.9f, 0.82f), 0.8f));
            Shapes.Part(PrimitiveType.Sphere, head, new Vector3(s * width, eyeY, z + size * 0.4f), Vector3.one * size * 0.4f, Shapes.Mat(iris, 0.9f, 3f));
        }
    }

    static void Mouth(Transform head, float y, float z, float width, int teeth)
    {
        Shapes.Part(PrimitiveType.Sphere, head, new Vector3(0f, y, z), new Vector3(width, width * 0.55f, 0.15f), Shapes.Mat(Ink, 0.9f));
        for (int i = 0; i < teeth; i++)
        {
            float x = Mathf.Lerp(-width * 0.36f, width * 0.36f, i / (teeth - 1f));
            Shapes.Part(PrimitiveType.Cube, head, new Vector3(x, y + width * 0.14f, z + 0.07f), new Vector3(width * 0.09f, width * 0.2f, 0.04f),
                Shapes.Mat(new Color(0.85f, 0.8f, 0.6f), 0.6f), false, new Vector3(0f, 0f, i % 2 == 0 ? 12f : -9f));
        }
    }

    static Transform Limb(Transform root, Vector3 hip, float length, float width, Material mat)
    {
        var pivot = new GameObject("Limb").transform;
        pivot.SetParent(root, false);
        pivot.localPosition = hip;
        Shapes.Part(PrimitiveType.Capsule, pivot, Vector3.down * length / 2f, new Vector3(width, length / 2f, width), mat);
        Shapes.Part(PrimitiveType.Sphere, pivot, new Vector3(0f, -length + 0.06f, 0.08f), new Vector3(width * 1.6f, width, width * 2.2f), mat);
        return pivot;
    }

    static void Bubu(Monster m, Transform root)
    {
        var yellow = Rubber("#E8B80C");
        var red = Rubber("#C3271F");
        Shapes.Part(PrimitiveType.Sphere, root, new Vector3(0f, 1.05f, 0f), new Vector3(0.95f, 1.1f, 0.85f), yellow);
        for (int i = 0; i < 3; i++) Shapes.Part(PrimitiveType.Sphere, root, new Vector3(0f, 1.35f - i * 0.25f, 0.4f), Vector3.one * 0.13f, red);
        m.limbs = new[] { Limb(root, new Vector3(-0.25f, 0.7f, 0f), 0.7f, 0.2f, red), Limb(root, new Vector3(0.25f, 0.7f, 0f), 0.7f, 0.2f, red),
                          Limb(root, new Vector3(0.55f, 1.4f, 0f), 0.95f, 0.15f, yellow), Limb(root, new Vector3(-0.55f, 1.4f, 0f), 0.95f, 0.15f, yellow) };
        // Spring neck: the rings spread out when the head rises.
        m.neck = new Transform[7];
        for (int i = 0; i < m.neck.Length; i++)
            m.neck[i] = Shapes.Part(PrimitiveType.Cylinder, root, Vector3.up * 1.6f, new Vector3(0.3f, 0.02f, 0.3f), Shapes.Mat(new Color(0.6f, 0.6f, 0.6f), 0.9f)).transform;
        m.neckBase = 1.55f;
        m.head.localPosition = Vector3.up * 2.05f;
        Shapes.Part(PrimitiveType.Sphere, m.head, Vector3.zero, new Vector3(0.75f, 0.7f, 0.65f), yellow);
        // TOA horn
        for (int i = 0; i < 5; i++)
            Shapes.Part(PrimitiveType.Cylinder, m.head, new Vector3(0f, 0.38f, -0.1f + i * 0.09f), new Vector3(0.18f + i * 0.11f, 0.045f, 0.18f + i * 0.11f),
                Shapes.Mat(new Color(0.55f, 0.56f, 0.58f), 0.7f), false, new Vector3(90f, 0f, 0f));
        Face(m.head, 0.17f, 0.06f, 0.28f, 0.17f, Color.red);
        Mouth(m.head, -0.17f, 0.28f, 0.4f, 6);
    }

    static void Kucing(Monster m, Transform root)
    {
        var purple = Shapes.Mat(Shapes.Hex("#6B2FA0"), 0.1f);
        Shapes.Part(PrimitiveType.Capsule, root, new Vector3(0f, 1f, -0.1f), new Vector3(0.75f, 0.85f, 0.75f), purple, false, new Vector3(25f, 0f, 0f));
        m.limbs = new[] { Limb(root, new Vector3(-0.25f, 0.75f, -0.25f), 0.75f, 0.2f, purple), Limb(root, new Vector3(0.25f, 0.75f, -0.25f), 0.75f, 0.2f, purple),
                          Limb(root, new Vector3(0.38f, 1.3f, 0.25f), 1.25f, 0.16f, purple), Limb(root, new Vector3(-0.38f, 1.3f, 0.25f), 1.25f, 0.16f, purple) };
        for (int i = 0; i < 6; i++)
            Shapes.Part(PrimitiveType.Sphere, root, new Vector3(Mathf.Sin(i) * 0.15f, 0.7f + i * 0.2f, -0.5f - i * 0.1f), Vector3.one * 0.18f, purple);
        m.head.localPosition = new Vector3(0f, 1.95f, 0.25f);
        Shapes.Part(PrimitiveType.Sphere, m.head, Vector3.zero, new Vector3(0.95f, 0.75f, 0.7f), purple);
        for (int s = -1; s <= 1; s += 2)
        {
            Shapes.Part(PrimitiveType.Cube, m.head, new Vector3(s * 0.32f, 0.38f, 0f), new Vector3(0.28f, 0.28f, 0.1f), purple, false, new Vector3(0f, 0f, 45f));
            // Barcode eyes
            Shapes.Part(PrimitiveType.Cube, m.head, new Vector3(s * 0.2f, 0.07f, 0.33f), new Vector3(0.28f, 0.2f, 0.05f), Shapes.Mat(Color.white, 0.4f, 1.2f));
            for (int i = 0; i < 6; i++)
                Shapes.Part(PrimitiveType.Cube, m.head, new Vector3(s * 0.2f - 0.11f + i * 0.044f, 0.07f, 0.36f), new Vector3(i % 3 == 0 ? 0.03f : 0.015f, 0.18f, 0.02f), Shapes.Mat(Ink, 0.2f));
        }
        Mouth(m.head, -0.17f, 0.3f, 0.42f, 7);
        // Paper tongue
        Shapes.Part(PrimitiveType.Cube, m.head, new Vector3(0f, -0.5f, 0.4f), new Vector3(0.16f, 0.65f, 0.01f), Shapes.Mat(new Color(0.9f, 0.87f, 0.75f), 0.1f), false, new Vector3(-10f, 0f, 0f));
    }

    static void Ulat(Monster m, Transform root)
    {
        var red = Rubber("#B3221B");
        var cream = Rubber("#E3D3A4");
        var window = Shapes.Mat(new Color(1f, 0.8f, 0.35f), 0.8f, 2f);
        m.head.localPosition = Vector3.up * 1.35f;
        Shapes.Part(PrimitiveType.Cube, m.head, Vector3.zero, new Vector3(2f, 1.9f, 1.4f), red);
        Shapes.Part(PrimitiveType.Cube, m.head, new Vector3(0f, 0.75f, 0.71f), new Vector3(1.1f, 0.28f, 0.05f), Shapes.Mat(new Color(1f, 0.55f, 0.1f), 0.5f, 3f));
        Face(m.head, 0.5f, 0.25f, 0.72f, 0.42f, Color.red);
        Mouth(m.head, -0.45f, 0.72f, 1.4f, 10);
        for (int s = -1; s <= 1; s += 2)
            Shapes.Part(PrimitiveType.Capsule, m.head, new Vector3(s * 0.5f, 1.05f, 0.4f), new Vector3(0.07f, 0.35f, 0.07f), red, false, new Vector3(30f, 0f, s * -20f));

        m.segments = new Transform[8];
        for (int i = 0; i < m.segments.Length; i++)
        {
            var seg = new GameObject("Segment").transform;
            seg.SetParent(root.parent, false);
            m.segments[i] = seg;
            Shapes.Part(PrimitiveType.Cube, seg, Vector3.up * 1.3f, new Vector3(1.8f, 1.6f, 1.25f), i % 2 == 0 ? cream : red);
            for (int s = -1; s <= 1; s += 2)
            {
                Shapes.Part(PrimitiveType.Cube, seg, new Vector3(s * 0.91f, 1.55f, 0f), new Vector3(0.03f, 0.55f, 0.85f), window);
                Shapes.Part(PrimitiveType.Capsule, seg, new Vector3(s * 0.95f, 0.4f, 0f), new Vector3(0.16f, 0.45f, 0.16f), red, false, new Vector3(0f, 0f, s * 25f));
            }
        }
    }

    static void Dino(Monster m, Transform root)
    {
        var green = Rubber("#3BE03B");
        var belly = Rubber("#D8F29A");
        var ink = Shapes.Mat(new Color(0.7f, 0.02f, 0.04f), 0.9f);
        Shapes.Part(PrimitiveType.Sphere, root, new Vector3(0f, 1.15f, 0f), new Vector3(1f, 1.35f, 1.05f), green);
        Shapes.Part(PrimitiveType.Sphere, root, new Vector3(0f, 1.05f, 0.18f), new Vector3(0.75f, 1.1f, 0.85f), belly);
        m.limbs = new[] { Limb(root, new Vector3(-0.32f, 0.75f, 0f), 0.75f, 0.28f, green), Limb(root, new Vector3(0.32f, 0.75f, 0f), 0.75f, 0.28f, green),
                          Limb(root, new Vector3(0.5f, 1.5f, 0.25f), 0.5f, 0.12f, green), Limb(root, new Vector3(-0.5f, 1.5f, 0.25f), 0.5f, 0.12f, green) };
        for (int i = 0; i < 6; i++)
            Shapes.Part(PrimitiveType.Sphere, root, new Vector3(0f, 0.75f - i * 0.05f, -0.45f - i * 0.2f), Vector3.one * (0.55f - i * 0.06f), green);
        // Stamp tail
        Shapes.Part(PrimitiveType.Cylinder, root, new Vector3(0f, 0.5f, -1.65f), new Vector3(0.5f, 0.12f, 0.5f), ink, false, new Vector3(90f, 0f, 0f));
        m.head.localPosition = new Vector3(0f, 2.05f, 0.2f);
        Shapes.Part(PrimitiveType.Sphere, m.head, Vector3.zero, new Vector3(0.75f, 0.65f, 0.8f), green);
        Shapes.Part(PrimitiveType.Sphere, m.head, new Vector3(0f, -0.1f, 0.35f), new Vector3(0.62f, 0.4f, 0.65f), green);
        for (int i = 0; i < 5; i++)
            Shapes.Part(PrimitiveType.Cube, root, new Vector3(0f, 2.3f - i * 0.28f, -0.2f - i * 0.1f), Vector3.one * 0.2f, ink, false, new Vector3(45f, 0f, 0f));
        Face(m.head, 0.2f, 0.2f, 0.3f, 0.19f, new Color(1f, 0.4f, 0f));
        Mouth(m.head, -0.12f, 0.64f, 0.45f, 8);
    }

    static void Raja(Monster m, Transform root)
    {
        // A pile of parts from every other mascot.
        string[] colors = { "#E8B80C", "#6B2FA0", "#B3221B", "#3BE03B", "#E3D3A4" };
        var rng = new System.Random(7);
        for (int i = 0; i < 16; i++)
        {
            float y = 0.6f + i * 0.09f;
            float a = i * 2.4f;
            var type = i % 3 == 0 ? PrimitiveType.Cube : PrimitiveType.Sphere;
            Shapes.Part(type, root, new Vector3(Mathf.Cos(a) * 0.35f, y, Mathf.Sin(a) * 0.3f), Vector3.one * (0.45f + (float)rng.NextDouble() * 0.35f), Rubber(colors[i % 5]), false, new Vector3(a * 30f, a * 50f, 0f));
        }
        m.limbs = new[] { Limb(root, new Vector3(-0.4f, 0.9f, 0f), 0.9f, 0.3f, Rubber("#3BE03B")), Limb(root, new Vector3(0.4f, 0.9f, 0f), 0.9f, 0.26f, Rubber("#C3271F")),
                          Limb(root, new Vector3(0.75f, 1.8f, 0.1f), 1.5f, 0.2f, Rubber("#6B2FA0")), Limb(root, new Vector3(-0.75f, 1.8f, 0.1f), 1.3f, 0.2f, Rubber("#E8B80C")) };
        m.head.localPosition = new Vector3(0f, 2.3f, 0.2f);
        Shapes.Part(PrimitiveType.Sphere, m.head, Vector3.zero, new Vector3(0.95f, 0.85f, 0.8f), Rubber("#E3D3A4"));
        Face(m.head, 0.22f, 0.1f, 0.33f, 0.24f, Color.red);
        Shapes.Part(PrimitiveType.Sphere, m.head, new Vector3(0f, 0.32f, 0.32f), Vector3.one * 0.14f, Shapes.Mat(Color.red, 0.9f, 3f));
        Mouth(m.head, -0.2f, 0.36f, 0.6f, 9);
        for (int i = 0; i < 7; i++)
        {
            float a = i * Mathf.PI * 2f / 7f;
            Shapes.Part(PrimitiveType.Cube, m.head, new Vector3(Mathf.Cos(a) * 0.3f, 0.5f, Mathf.Sin(a) * 0.28f), new Vector3(0.12f, 0.35f, 0.05f), Shapes.Mat(Shapes.Hex("#B8860B"), 0.9f), false, new Vector3(0f, -a * Mathf.Rad2Deg + 90f, 0f));
        }
    }
}
