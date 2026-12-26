using UnityEngine;

/// <summary>
/// The close-up when a mascot catches the player: locks the view, drags the face to the camera,
/// flashes red and white light, shakes the camera and smears the picture. The caught screen follows after Length seconds.
/// </summary>
[DefaultExecutionOrder(100)] // after the Animator and the player, so the face stays in place
public class JumpscareController : MonoBehaviour
{
    public const float Length = 1.7f;

    /// <summary>From the camera to the front of the face.</summary>
    public const float FaceDistance = 0.6f;
    const float LungeTime = 0.18f, FieldOfView = 70f;

    public GameDirector game;
    /// <summary>0 replaces the flashing by a steady light, for players who are sensitive to it.</summary>
    public static float Flash
    {
        get => PlayerPrefs.GetFloat("flash", 1f);
        set => PlayerPrefs.SetFloat("flash", value);
    }

    static readonly int BlurId = Shader.PropertyToID("_CaptureBlur");

    IHunter monster;
    Light siren;
    Light strobe;
    Vector3 eye;
    Quaternion bodyFrom, bodyTo, viewFrom;
    float age, startDistance;

    public bool Running => monster != null;
    public bool Finished => Running && age >= Length;

    public void Begin(IHunter attacker)
    {
        monster = attacker;
        age = 0f;
        var player = game.player;
        player.flashlight.enabled = false;
        eye = player.cam.transform.localPosition;
        viewFrom = player.cam.transform.localRotation;
        bodyFrom = bodyTo = player.transform.rotation;
        Vector3 to = attacker.Body.position - player.transform.position;
        to.y = 0f;
        // The player is turned to the mascot, so it never comes through a wall.
        if (to.sqrMagnitude > 0.01f) bodyTo = Quaternion.LookRotation(to);
        startDistance = Mathf.Clamp(to.magnitude, 1.4f, 2.4f);

        if (strobe == null)
        {
            strobe = new GameObject("Strobe").AddComponent<Light>();
            strobe.transform.SetParent(player.cam.transform, false);
            strobe.transform.localPosition = new Vector3(0.12f, -0.32f, 0.02f);
            strobe.range = 5f;
        }
        if (siren == null)
        {
            // The emergency lamp turns behind the mascot and draws its outline.
            siren = new GameObject("Emergency Light").AddComponent<Light>();
            siren.type = LightType.Spot;
            siren.spotAngle = 95f;
            siren.range = 9f;
            siren.color = new Color(1f, 0.07f, 0.04f);
            siren.transform.SetParent(player.cam.transform, false);
            siren.transform.localPosition = new Vector3(0f, 1.1f, -0.6f);
        }
        strobe.enabled = siren.enabled = true;
        if (game.captureBlur != null) game.captureBlur.SetActive(true);
        attacker.Attack();
    }

    /// <summary>Gives the camera back to the player.</summary>
    public void End()
    {
        if (strobe != null) strobe.enabled = siren.enabled = false;
        Shader.SetGlobalFloat(BlurId, 0f);
        if (game.captureBlur != null) game.captureBlur.SetActive(false);
        var cam = game.player.cam;
        cam.fieldOfView = FieldOfView;
        cam.transform.localRotation = Quaternion.identity;
        cam.transform.localPosition = Vector3.up * 1.65f;
        monster = null;
    }

    void LateUpdate()
    {
        if (!Running) return;
        age += Time.deltaTime;
        Apply();
    }

    /// <summary>The editor uses this to look at one moment of the attack.</summary>
    public void Apply(float at)
    {
        age = at;
        Apply();
    }

    void Apply()
    {
        var player = game.player;
        var cam = player.cam;
        float turn = Mathf.SmoothStep(0f, 1f, age / 0.12f);
        float lunge = Mathf.SmoothStep(0f, 1f, age / LungeTime);
        float power = lunge * Mathf.Lerp(1f, 0.12f, Mathf.InverseLerp(Length * 0.7f, Length + 0.3f, age));

        player.transform.rotation = Quaternion.Slerp(bodyFrom, bodyTo, turn);
        cam.transform.localPosition = eye;
        cam.transform.localRotation = Quaternion.Slerp(viewFrom, Quaternion.identity, turn);
        float distance = Mathf.Lerp(startDistance, FaceDistance + monster.FaceDepth, lunge);
        monster.HoldFace(cam.transform.position + bodyTo * new Vector3(0f, -0.06f, distance), Quaternion.LookRotation(bodyTo * Vector3.back));

        // Shake: fast noise in angle and position.
        float t = age * 26f;
        var noise = new Vector3(Noise(t, 1f), Noise(t, 2f), Noise(t, 3f)) * power;
        cam.transform.localRotation *= Quaternion.Euler(noise.x * 7f, noise.y * 7f, noise.z * 11f);
        cam.transform.localPosition = eye + new Vector3(noise.y, noise.z, 0f) * 0.045f;
        cam.fieldOfView = FieldOfView - 9f * lunge + noise.x * 2f;
        // Strong at the impact, a weak rest on the caught screen
        Shader.SetGlobalFloat(BlurId, Mathf.Lerp(1.6f * lunge, 0.35f, Mathf.InverseLerp(0.25f, Length, age)) + Mathf.Abs(noise.x) * 0.5f);
        siren.transform.localRotation = Quaternion.Euler(24f, Mathf.Sin(age * 7f) * 55f, 0f);
        siren.intensity = 22f * lunge * Mathf.Lerp(0.55f + 0.45f * Mathf.Abs(Mathf.Sin(age * 9f)), 0.5f, 1f - Flash);
        Light();
    }

    void OnDestroy()
    {
        Shader.SetGlobalFloat(BlurId, 0f);
        if (game != null && game.captureBlur != null) game.captureBlur.SetActive(false);
    }

    static float Noise(float t, float row) => Mathf.PerlinNoise(t, row * 17.3f) * 2f - 1f;

    void Light()
    {
        var red = new Color(1f, 0.10f, 0.05f);
        if (age >= Length)
        {
            strobe.color = red;
            strobe.intensity = 1.1f;
            return;
        }
        // Uneven steps: dark, white or red.
        float step = Mathf.Repeat(Mathf.Sin(Mathf.Floor(age * 15f) * 12.9898f) * 43758.5f, 1f);
        var flashing = step < 0.24f ? Color.black : step < 0.62f ? new Color(1f, 0.96f, 0.9f) : red;
        var steady = Color.Lerp(red, Color.white, 0.35f);
        strobe.color = Color.Lerp(steady, flashing, Flash);
        strobe.intensity = 2.3f;
    }
}
