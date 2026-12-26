using UnityEngine;

/// <summary>
/// The scene behind the menu: Bubu-TOA twitches under a dying lamp. The light fails now and then,
/// and it stands somewhere else when it returns. Sometimes it attacks.
/// </summary>
public class MenuStage : MonoBehaviour
{
    public static readonly Color LampColor = new Color(1f, 0.38f, 0.26f);
    const float LampPower = 11f, ChinPower = 2.5f, RimPower = 4f;
    // Far away in the dark, half way, and right behind the glass
    static readonly Vector3[] Spots = { new Vector3(0.45f, 0f, 7.6f), new Vector3(0.62f, 0f, 1.75f), new Vector3(0.52f, 0f, 1.38f) };
    static readonly float[] Turns = { 183f, 198f, 200f };

    GameDirector game;
    Transform view;
    Light lamp, chin, rim;
    float nextEvent = 9f, eventAt = -1f, clock;
    int events, spot;
    bool attacking, moved;
    Renderer tube;
    Monster mascot;

    public static MenuStage Build(PlayerController player)
    {
        var stage = new GameObject("Menu Stage").AddComponent<MenuStage>();
        var root = stage.transform;
        var wall = Shapes.Mat(new Color(0.80f, 0.82f, 0.76f), 1f, 0f, "Wall");
        var floor = Shapes.Mat(Color.white, 1f, 0f, "Floor");
        var ceiling = Shapes.Mat(new Color(0.8f, 0.8f, 0.8f), 1f, 0f, "Ceiling");
        for (int i = -1; i < 6; i++)
        {
            float z = i * 4f;
            Shapes.Slab(root, new Vector3(0f, -0.1f, z), new Vector3(4f, 0.2f, 4f), floor).transform.localRotation = Quaternion.Euler(0f, 90f * (i + 1), 0f);
            Shapes.Slab(root, new Vector3(0f, 3.1f, z), new Vector3(4f, 0.2f, 4f), ceiling);
            for (int s = -1; s <= 1; s += 2) Shapes.Slab(root, new Vector3(s * 2.1f, 1.5f, z), new Vector3(0.2f, 3f, 4f), wall, i + 1 + (s > 0 ? 2 : 0));
        }
        Quaternion left = Quaternion.Euler(0f, 90f, 0f), right = Quaternion.Euler(0f, -90f, 0f);
        Shapes.Prop("Booth", root, new Vector3(-2f, 0f, 6.2f), left);
        Shapes.Prop("Bench", root, new Vector3(2f, 0f, 6.4f), right);
        Shapes.Prop("Shutter", root, new Vector3(2f, 0f, 10f), right);
        for (int i = 0; i < 4; i++) Shapes.Prop("Pipes", root, new Vector3(2f, 0f, i * 4f), right);
        Shapes.Prop("Cables", root, new Vector3(0f, 0f, 5f), Quaternion.identity);
        Shapes.Prop("Cables", root, new Vector3(0.3f, 0f, 8.5f), Quaternion.Euler(0f, 180f, 0f));
        Shapes.Prop("Debris", root, new Vector3(-0.6f, 0f, 3.4f), Quaternion.identity);
        Shapes.Prop("Debris", root, new Vector3(0.9f, 0f, 6.5f), Quaternion.Euler(0f, 130f, 0f));
        Shapes.Prop("Chair", root, new Vector3(-0.8f, 0f, 5.2f), Quaternion.Euler(0f, 40f, 0f));
        var poster = Shapes.Mat(new Color(0.8f, 0.8f, 0.8f), 0.15f, 0f, "Poster");
        for (int i = 0; i < 2; i++)
            Shapes.Prop("Poster" + i, root, new Vector3(1.99f, 1.62f - i * 0.06f, 2.6f + i * 0.85f), right * Quaternion.Euler(0f, 0f, 3f - i * 7f)).GetComponentInChildren<Renderer>().sharedMaterial = poster;

        stage.game = player.game;
        stage.view = player.cam.transform;
        stage.mascot = MonsterFactory.Build("Bubu", root);
        stage.mascot.enabled = false;
        stage.Stand(1);
        stage.mascot.motion.Pose(MascotAnimator.Idle, 0.98f);

        Shapes.Prop("Lamp", root, new Vector3(0.5f, 3f, 4.2f), Quaternion.identity);
        stage.tube = Shapes.Part(PrimitiveType.Cylinder, root, new Vector3(0.5f, 2.895f, 4.2f), new Vector3(0.05f, 0.62f, 0.05f), Shapes.Mat(LampColor, 0.5f, 2.4f), false, new Vector3(0f, 0f, 90f)).GetComponent<Renderer>();
        stage.lamp = Glow(root, new Vector3(0.5f, 2.6f, 4.2f), LampColor, 10f, LampPower);
        // Lit from below, like a torch held under the chin, with a cold edge from the side.
        stage.chin = Glow(stage.mascot.transform, new Vector3(0.12f, 0.85f, 1.05f), new Color(1f, 0.80f, 0.56f), 4.5f, ChinPower);
        stage.rim = Glow(stage.mascot.transform, new Vector3(1.4f, 2.2f, -0.4f), new Color(0.45f, 0.65f, 1f), 5f, RimPower);

        player.Place(Vector3.up * 0.05f, 4f);
        player.flashlight.enabled = false;
        return stage;
    }

    static Light Glow(Transform root, Vector3 position, Color color, float range, float power)
    {
        var light = new GameObject("Glow").AddComponent<Light>();
        light.transform.SetParent(root, false);
        light.transform.localPosition = position;
        light.color = color;
        light.range = range;
        light.intensity = power;
        return light;
    }

    void Stand(int index)
    {
        spot = index;
        mascot.transform.localPosition = Spots[index];
        mascot.transform.localRotation = Quaternion.Euler(0f, Turns[index], 0f);
    }

    void Update()
    {
        clock += Time.deltaTime;
        bool dark = false;
        if (eventAt < 0f && clock > nextEvent) StartEvent();
        if (eventAt >= 0f) dark = attacking ? Attack(clock - eventAt) : Blackout(clock - eventAt);

        bool on = !dark && Mathf.PerlinNoise(clock * 5f, 3f) > 0.33f;
        lamp.intensity = on ? LampPower : dark ? 0f : 0.4f;
        tube.enabled = on;
        chin.intensity = dark ? 0f : ChinPower * (0.75f + 0.25f * Mathf.PerlinNoise(clock * 9f, 7f));
        rim.intensity = dark ? 0f : RimPower;
    }

    void StartEvent()
    {
        eventAt = clock;
        moved = false;
        events++;
        attacking = events % 4 == 0;
        if (attacking) { mascot.motion.Attack(); game.sound.Play("scream", 0.8f); }
        else game.sound.Play("crack", 0.8f);
    }

    /// <summary>The lamp dies. When it returns, the mascot stands somewhere else.</summary>
    bool Blackout(float age)
    {
        if (!moved && age > 0.5f)
        {
            moved = true;
            Stand((spot + 1 + Random.Range(0, Spots.Length - 1)) % Spots.Length);
            game.sound.Play(spot == 0 ? "giggle" : "breath", spot == 0 ? 0.6f : 0.9f);
        }
        if (age > 1.1f) EndEvent();
        return age < 1.1f;
    }

    bool Attack(float age)
    {
        float lunge = Mathf.SmoothStep(0f, 1f, age / 0.2f);
        mascot.transform.localPosition = Vector3.Lerp(Spots[spot], new Vector3(0.30f, -0.05f, 1.42f), lunge);
        mascot.transform.localRotation = Quaternion.Euler(0f, Mathf.Lerp(Turns[spot], 191f, lunge), 0f);
        float shake = age < 1.1f ? 1f : 0f;
        view.localRotation = Quaternion.Euler(Shake(age, 1f) * 4f * shake, Shake(age, 2f) * 4f * shake, Shake(age, 3f) * 6f * shake);
        if (!moved && age > 1.3f)
        {
            moved = true;
            mascot.motion.Restart();
            Stand(0);
        }
        if (age > 2.4f) EndEvent();
        return age > 1.1f;
    }

    static float Shake(float age, float row) => Mathf.PerlinNoise(age * 24f, row * 11.7f) * 2f - 1f;

    void EndEvent()
    {
        eventAt = -1f;
        nextEvent = clock + Random.Range(7f, 13f);
        view.localRotation = Quaternion.identity;
    }
}
