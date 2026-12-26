using UnityEngine;

/// <summary>The scene behind the menu: Bubu-TOA waits under a dying lamp.</summary>
public class MenuStage : MonoBehaviour
{
    Light lamp;
    Renderer tube;
    Monster mascot;

    public static MenuStage Build(PlayerController player)
    {
        var stage = new GameObject("Menu Stage").AddComponent<MenuStage>();
        var root = stage.transform;
        var wall = Shapes.Mat(Shapes.Hex("#6F7466"), 0.25f, 0f, "Wall");
        var floor = Shapes.Mat(new Color(0.4f, 0.4f, 0.38f), 0.7f, 0f, "Floor");
        for (int i = -1; i < 5; i++)
        {
            float z = i * 4f;
            Shapes.Part(PrimitiveType.Cube, root, new Vector3(0f, -0.1f, z), new Vector3(4f, 0.2f, 4f), floor);
            Shapes.Part(PrimitiveType.Cube, root, new Vector3(0f, 3.1f, z), new Vector3(4f, 0.2f, 4f), wall);
            for (int s = -1; s <= 1; s += 2) Shapes.Part(PrimitiveType.Cube, root, new Vector3(s * 2.1f, 1.5f, z), new Vector3(0.2f, 3f, 4f), wall);
        }
        Shapes.Part(PrimitiveType.Cylinder, root, new Vector3(0.7f, 0.003f, 2f), new Vector3(1.8f, 0.002f, 1.2f), Shapes.Mat(new Color(0.05f, 0.06f, 0.07f), 0.97f));

        stage.mascot = MonsterFactory.Build("Bubu", root);
        stage.mascot.enabled = false;
        stage.mascot.transform.localPosition = new Vector3(0.85f, 0f, 2.25f);
        stage.mascot.transform.localRotation = Quaternion.Euler(0f, 197f, 0f);
        for (int i = 0; i < stage.mascot.neck.Length; i++)
            stage.mascot.neck[i].localPosition = Vector3.up * Mathf.Lerp(stage.mascot.neckBase, 1.75f, i / 6f);

        var tubeObject = Shapes.Part(PrimitiveType.Cube, root, new Vector3(0.6f, 2.95f, 3.4f), new Vector3(1.2f, 0.06f, 0.15f), Shapes.Mat(Shapes.Hex("#FF7A5A"), 0.5f, 3f));
        stage.tube = tubeObject.GetComponent<Renderer>();
        stage.lamp = new GameObject("Lamp").AddComponent<Light>();
        stage.lamp.transform.SetParent(root, false);
        stage.lamp.transform.localPosition = new Vector3(0.4f, 2.6f, 3.5f);
        stage.lamp.color = Shapes.Hex("#FF6A4A");
        stage.lamp.range = 9f;
        stage.lamp.intensity = 6f;

        player.Place(Vector3.up * 0.05f, 4f);
        player.flashlight.enabled = false;
        // Lit from below, like a torch held under the chin.
        var chin = new GameObject("Chin Light").AddComponent<Light>();
        chin.transform.SetParent(root, false);
        chin.transform.localPosition = new Vector3(0.5f, 0.75f, 1.35f);
        chin.color = new Color(1f, 0.84f, 0.6f);
        chin.range = 4.5f;
        chin.intensity = 2.6f;
        return stage;
    }

    void Update()
    {
        bool on = Mathf.PerlinNoise(Time.time * 5f, 3f) > 0.33f;
        lamp.intensity = on ? 6f : 0.4f;
        tube.enabled = on;
        mascot.head.localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 0.7f) * 5f, Mathf.Sin(Time.time * 0.45f) * 16f, Mathf.Sin(Time.time * 0.6f) * 12f);
        // A sudden twitch now and then.
        if (Mathf.PerlinNoise(Time.time * 1.3f, 9f) > 0.72f) mascot.head.localRotation *= Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 60f) * 9f);
    }
}
