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
    public HideLocker Hidden { get; private set; }
    public float Stamina { get; private set; } = 1f;
    public float HoldProgress { get; private set; }
    public float slowUntil;
    /// <summary>The automated test drives the player with this velocity.</summary>
    public Vector3? botVelocity;

    CharacterController body;
    float pitch, fall, stepTimer, bob;
    bool exhausted;

    void Awake() => body = GetComponent<CharacterController>();

    public void Place(Vector3 position, float yaw)
    {
        Hidden = null;
        body.enabled = false;
        transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        body.enabled = true;
        pitch = fall = HoldProgress = slowUntil = 0f;
        Stamina = 1f;
        exhausted = false;
        CurrentGait = Gait.Still;
    }

    public void Hide(HideLocker locker)
    {
        Hidden = locker;
        body.enabled = false;
        transform.position = locker.transform.position;
        transform.rotation = locker.transform.rotation;
        pitch = 0f;
        CurrentGait = Gait.Still;
        game.sound.Play("door", 0.4f);
    }

    void LeaveLocker()
    {
        transform.position = Hidden.transform.position + Hidden.transform.forward * 1.1f;
        body.enabled = true;
        Hidden = null;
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
            cam.transform.localPosition = Vector3.up * 1.6f;
            if (Input.GetKeyDown(KeyCode.E)) LeaveLocker();
            return;
        }
        Move();
        if (Input.GetKeyDown(KeyCode.F)) flashlight.enabled = !flashlight.enabled;
        FindTarget();
    }

    void Look()
    {
        if (botVelocity.HasValue) return;
        float s = game.Sensitivity;
        transform.Rotate(0f, Input.GetAxisRaw("Mouse X") * s, 0f);
        pitch = Mathf.Clamp(pitch - Input.GetAxisRaw("Mouse Y") * s, -85f, 85f);
        cam.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    void Move()
    {
        Vector3 wish = Vector3.ClampMagnitude(transform.right * Input.GetAxisRaw("Horizontal") + transform.forward * Input.GetAxisRaw("Vertical"), 1f);
        bool moving = wish.sqrMagnitude > 0.01f;
        bool crouch = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.C);
        if (Stamina <= 0f) exhausted = true;
        if (Stamina > 0.3f) exhausted = false;
        bool sprint = moving && !crouch && !exhausted && Input.GetKey(KeyCode.LeftShift);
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

        fall = body.isGrounded ? -1f : fall - 9.8f * Time.deltaTime;
        body.Move((velocity + Vector3.up * fall) * Time.deltaTime);

        if (moving)
        {
            bob += Time.deltaTime * speed * 2.2f;
            stepTimer -= Time.deltaTime * speed;
            if (stepTimer <= 0f)
            {
                stepTimer = 1.7f;
                game.sound.Play("step", crouch ? 0.08f : sprint ? 0.7f : 0.3f, Random.Range(0.85f, 1.1f));
            }
        }
        float height = (crouch ? 1f : 1.65f) + (moving ? Mathf.Sin(bob) * 0.04f : 0f);
        var eye = cam.transform.localPosition;
        cam.transform.localPosition = new Vector3(0f, Mathf.Lerp(eye.y, height, Time.deltaTime * 10f), 0f);
    }

    void FindTarget()
    {
        Interactable found = null;
        if (Physics.Raycast(cam.transform.position, cam.transform.forward, out var hit, 2.6f))
            found = hit.collider.GetComponentInParent<Interactable>();
        if (found != Target) HoldProgress = 0f;
        Target = found;
        if (Target == null) return;

        if (Target.HoldTime <= 0f)
        {
            if (Input.GetKeyDown(KeyCode.E)) Target.Interact(game);
            return;
        }
        HoldProgress = Input.GetKey(KeyCode.E) ? HoldProgress + Time.deltaTime / Target.HoldTime : 0f;
        if (HoldProgress >= 1f)
        {
            HoldProgress = 0f;
            Target.Interact(game);
        }
    }
}
