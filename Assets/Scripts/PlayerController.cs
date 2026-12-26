using UnityEngine;

/// <summary>First-person movement, flashlight, hiding and interaction.</summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    public enum Gait { Still, Crouch, Walk, Sprint }

    public const float CrouchSpeed = 1.7f, WalkSpeed = 3.2f, SprintSpeed = 5.4f;

    public GameDirector game;
    public Camera cam;
    public Light flashlight;
    public Interactable Target { get; private set; }
    public Gait CurrentGait { get; private set; }
    public HideSpot Hidden { get; private set; }
    public float Stamina { get; private set; } = 1f;
    public float HoldProgress { get; private set; }
    public float slowUntil;
    /// <summary>The automated test drives the player with this velocity.</summary>
    public Vector3? botVelocity;

    /// <summary>Running costs no breath while the alarm sounds.</summary>
    [HideInInspector] public bool adrenaline;
    /// <summary>The steps ring on steel.</summary>
    [HideInInspector] public bool metalFloor;

    const float StandHeight = 1.8f, CrouchHeight = 1.12f, JumpSpeed = 4.6f;

    CharacterController body;
    float pitch, fall, stepTimer, bob, peek;
    bool exhausted, torchBefore;

    void Awake() => body = GetComponent<CharacterController>();

    public void Place(Vector3 position, float yaw)
    {
        Hidden = null;
        game.hiding.Leave();
        body.enabled = false;
        transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        body.enabled = true;
        pitch = fall = HoldProgress = slowUntil = 0f;
        Stamina = 1f;
        exhausted = false;
        CurrentGait = Gait.Still;
        body.height = StandHeight;
        body.center = Vector3.up * StandHeight / 2f;
    }

    public void Hide(HideSpot locker)
    {
        Hidden = locker;
        body.enabled = false;
        transform.position = locker.transform.position;
        transform.rotation = locker.transform.rotation;
        pitch = peek = 0f;
        cam.transform.localPosition = HideSpotController.Eye;
        cam.transform.localRotation = Quaternion.identity;
        CurrentGait = Gait.Still;
        // The torch would shine out through the slot.
        torchBefore = flashlight.enabled;
        flashlight.enabled = false;
        game.sound.Play("door", 0.4f);
    }

    /// <summary>Steps out of the hiding place, or is pulled out of it.</summary>
    public void LeaveHiding()
    {
        if (Hidden == null) return;
        transform.position = Hidden.transform.position + Hidden.transform.forward * 1.1f;
        body.enabled = true;
        Hidden = null;
        cam.transform.localPosition = Vector3.up * 1.65f;
        flashlight.enabled = torchBefore;
        game.hiding.Leave();
        game.sound.Play("door", 0.4f);
    }

    void Update()
    {
        if (game.State != GameState.Playing)
        {
            Target = null;
            CurrentGait = Gait.Still;
            return;
        }
        Look();
        if (Hidden != null)
        {
            Target = null;
            cam.transform.localPosition = HideSpotController.Eye;
            if (GameInput.InteractDown) LeaveHiding();
            return;
        }
        Move();
        if (GameInput.TorchDown) flashlight.enabled = !flashlight.enabled;
        FindTarget();
    }

    /// <summary>Dims the torch when something is close, so that faces and walls never turn white.</summary>
    public void AdaptTorch(float blend)
    {
        const float Far = 130f, Close = 6f;
        Transform eye = cam.transform;
        float distance = Physics.Raycast(eye.position, eye.forward, out var hit, 8f, ~0, QueryTriggerInteraction.Ignore) ? hit.distance : 8f;
        if (game.Threat != null)
        {
            Vector3 to = game.Threat.Head.position - eye.position;
            if (Vector3.Angle(eye.forward, to) < 35f) distance = Mathf.Min(distance, to.magnitude);
        }
        float t = Mathf.InverseLerp(0.8f, 8f, distance);
        flashlight.intensity = Mathf.Lerp(flashlight.intensity, Mathf.Lerp(Close, Far, t * t), blend);
    }

    void LateUpdate()
    {
        if (game.State == GameState.Playing || game.State == GameState.Puzzle) AdaptTorch(Time.deltaTime * 8f);
    }

    void Look()
    {
        if (botVelocity.HasValue) return;
        float s = game.Sensitivity;
        Vector2 look = GameInput.Look;
        if (Hidden != null)
        {
            // Only as far as the slot allows
            peek = Mathf.Clamp(peek + look.x * s, -HideSpotController.MaxYaw, HideSpotController.MaxYaw);
            pitch = Mathf.Clamp(pitch - look.y * s, -HideSpotController.MaxPitch, HideSpotController.MaxPitch);
            cam.transform.localRotation = Quaternion.Euler(pitch, peek, 0f);
            return;
        }
        transform.Rotate(0f, look.x * s, 0f);
        pitch = Mathf.Clamp(pitch - look.y * s, -85f, 85f);
        cam.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    void Move()
    {
        Vector2 stick = GameInput.Move;
        Vector3 wish = Vector3.ClampMagnitude(transform.right * stick.x + transform.forward * stick.y, 1f);
        bool moving = wish.sqrMagnitude > 0.01f;
        bool crouch = Bend(GameInput.Crouch);
        if (adrenaline) Stamina = 1f;
        if (Stamina <= 0f) exhausted = true;
        if (Stamina > 0.3f) exhausted = false;
        bool sprint = moving && !crouch && !exhausted && GameInput.Sprint;
        CurrentGait = !moving ? Gait.Still : crouch ? Gait.Crouch : sprint ? Gait.Sprint : Gait.Walk;
        Stamina = Mathf.Clamp01(Stamina + Time.deltaTime * (sprint ? -1f / 6f : 0.1f));

        float speed = crouch ? CrouchSpeed : sprint ? SprintSpeed : WalkSpeed;
        if (Time.time < slowUntil) speed *= 0.5f;
        Vector3 velocity = wish * speed;
        if (botVelocity.HasValue)
        {
            velocity = botVelocity.Value;
            if (velocity.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(velocity);
        }

        if (body.isGrounded)
        {
            fall = -1f;
            if (GameInput.JumpDown && !crouch)
            {
                fall = JumpSpeed;
                game.sound.Play("step" + Random.Range(1, 5), 0.5f, 0.9f);
            }
        }
        else fall -= 9.8f * Time.deltaTime;
        body.Move((velocity + Vector3.up * fall) * Time.deltaTime);

        if (moving)
        {
            bob += Time.deltaTime * speed * 2.2f;
            stepTimer -= Time.deltaTime * speed;
            if (stepTimer <= 0f)
            {
                stepTimer = 1.7f;
                game.sound.Play((metalFloor ? "mstep" : "step") + Random.Range(1, 5), crouch ? 0.10f : sprint ? 0.8f : 0.38f, Random.Range(0.92f, 1.06f));
            }
        }
        float height = (crouch ? 1f : 1.65f) + (moving ? Mathf.Sin(bob) * 0.04f : 0f);
        var eye = cam.transform.localPosition;
        cam.transform.localPosition = new Vector3(0f, Mathf.Lerp(eye.y, height, Time.deltaTime * 10f), 0f);
    }

    /// <summary>Makes the body low enough for the half-open gate. Returns true while the player is down.</summary>
    public bool Bend(bool wanted)
    {
        // Something above the head keeps the player down.
        bool down = wanted || (body.height < StandHeight && Physics.SphereCast(transform.position + Vector3.up * 0.6f, 0.28f, Vector3.up, out _, StandHeight - 0.85f, ~0, QueryTriggerInteraction.Ignore));
        body.height = down ? CrouchHeight : StandHeight;
        body.center = Vector3.up * body.height / 2f;
        return down;
    }

    void FindTarget()
    {
        Interactable found = null;
        if (Physics.Raycast(cam.transform.position, cam.transform.forward, out var hit, 2.6f))
            found = hit.collider.GetComponentInParent<Interactable>();
        // A thick ray helps when the aim is slightly off, above all on touch screens.
        if (found == null && Physics.SphereCast(cam.transform.position, 0.3f, cam.transform.forward, out hit, 2.4f))
            found = hit.collider.GetComponentInParent<Interactable>();
        if (found != Target) HoldProgress = 0f;
        Target = found;
        if (Target == null) return;

        if (Target.HoldTime <= 0f)
        {
            if (GameInput.InteractDown) Target.Interact(game);
            return;
        }
        HoldProgress = GameInput.InteractHeld ? HoldProgress + Time.deltaTime / Target.HoldTime : 0f;
        if (HoldProgress >= 1f)
        {
            HoldProgress = 0f;
            Target.Interact(game);
        }
    }
}
