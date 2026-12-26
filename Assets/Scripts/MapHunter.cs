using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>Anything that can catch the player. The jumpscare and the hiding places work with every hunter.</summary>
public interface IHunter
{
    Transform Body { get; }
    Transform Head { get; }
    /// <summary>From the middle of the head to the front of the face.</summary>
    float FaceDepth { get; }
    bool SeesPlayer { get; }
    float DistanceTo(PlayerController player);
    void RememberPlayer();
    void Attack();
    void HoldFace(Vector3 point, Quaternion rotation);
}

/// <summary>Shared part of the two monsters on the big map: NavMesh movement, sight and the catch.</summary>
[RequireComponent(typeof(NavMeshAgent))]
public abstract class MapHunter : MonoBehaviour, IHunter
{
    const float CatchRange = 1.25f;

    protected TamanMission mission;
    protected GameDirector game;
    protected NavMeshAgent agent;
    protected Transform head;
    protected Vector3 lastKnown;
    protected float seenAt = -99f, lostTimer;
    float pathAt;

    public bool Hunting { get; protected set; }
    public Transform Body => transform;
    public Transform Head => head;
    public abstract float FaceDepth { get; }
    public bool SeesPlayer => Time.time - seenAt < 0.8f || CanSee(17f, 70f);
    protected PlayerController Player => game.player;

    /// <summary>The model hangs below a root that carries the agent.</summary>
    protected static T Create<T>(TamanMission mission, string model, Vector3 position, float yaw) where T : MapHunter
    {
        var root = new GameObject(model + " Hunter");
        root.transform.SetParent(mission.transform, false);
        root.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        var agent = root.AddComponent<NavMeshAgent>();
        agent.radius = 0.4f;
        agent.height = 2f;
        agent.acceleration = 14f;
        agent.angularSpeed = 420f;
        agent.autoTraverseOffMeshLink = false;
        var hunter = root.AddComponent<T>();
        hunter.mission = mission;
        hunter.game = mission.game;
        hunter.agent = agent;
        var body = Instantiate(Resources.Load<GameObject>("Mascots/" + model), root.transform, false);
        foreach (var skin in body.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.updateWhenOffscreen = true;
        foreach (var bone in body.GetComponentsInChildren<Transform>()) if (bone.name == "Head") hunter.head = bone;
        hunter.Setup(body.GetComponentInChildren<Animator>());
        return hunter;
    }

    protected abstract void Setup(Animator animator);
    protected abstract void Think(float distance, bool sees);
    /// <summary>Called every frame while the game stands still.</summary>
    protected virtual void Rest() { }

    void Update()
    {
        bool active = game.State == GameState.Playing || game.State == GameState.Puzzle;
        if (!agent.enabled || !agent.isOnNavMesh) return;
        agent.isStopped = !active;
        if (!active) { Rest(); return; }
        float distance = DistanceTo(Player);
        bool sees = CanSee(17f, 70f);
        if (sees) seenAt = Time.time;
        if (sees || !game.hiding.Safe) RememberPlayer();
        Think(distance, sees);
        if (Hunting && distance < CatchRange && !game.hiding.Safe && Mathf.Abs(Player.transform.position.y - transform.position.y) < 1.5f && Clear()) game.Caught(this);
    }

    public float DistanceTo(PlayerController player)
    {
        Vector3 to = player.transform.position - transform.position;
        // One floor apart is far away.
        to.y = Mathf.Abs(to.y) < 2.5f ? 0f : to.y * 3f;
        return to.magnitude;
    }

    public void RememberPlayer() => lastKnown = Player.transform.position;

    /// <summary>Nothing but the player is between the eyes and the player.</summary>
    bool Clear()
    {
        Vector3 eye = transform.position + Vector3.up * 1.6f, to = Player.cam.transform.position - eye;
        return !Physics.Raycast(eye, to, out var hit, to.magnitude, ~0, QueryTriggerInteraction.Ignore) || hit.collider.gameObject == Player.gameObject || hit.collider.transform.IsChildOf(transform);
    }

    public bool CanSee(float range, float angle)
    {
        if (Player.Hidden != null || DistanceTo(Player) > range) return false;
        Vector3 to = Player.transform.position - transform.position;
        to.y = 0f;
        if (Vector3.Angle(transform.forward, to) > angle) return false;
        // Crouching in the dark halves the sight range.
        if (Player.CurrentGait <= PlayerController.Gait.Crouch && !Player.flashlight.enabled && to.magnitude > range / 2f) return false;
        return Clear();
    }

    /// <summary>Paths are expensive, so the goal is only renewed a few times per second.</summary>
    protected void Go(Vector3 goal, float speed)
    {
        agent.speed = speed;
        if (Time.time < pathAt) return;
        pathAt = Time.time + 0.2f;
        agent.SetDestination(goal);
    }

    protected bool Arrived => !agent.pathPending && agent.remainingDistance < 0.6f;

    protected void Stop()
    {
        agent.ResetPath();
        agent.velocity = Vector3.zero;
        pathAt = 0f;
    }

    /// <summary>True after the player was out of sight or safely hidden for some seconds.</summary>
    protected bool Lost(float distance, bool sees, float seconds)
    {
        lostTimer = !sees && (game.hiding.Safe || distance > 7f) ? lostTimer + Time.deltaTime : 0f;
        return lostTimer > seconds;
    }

    public virtual void Place(Vector3 position, float yaw)
    {
        agent.enabled = false;
        transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        agent.enabled = true;
        Hunting = false;
        seenAt = -99f;
        lostTimer = pathAt = 0f;
    }

    public virtual void Attack() => agent.enabled = false; // the jumpscare moves the body now

    public void HoldFace(Vector3 point, Quaternion rotation)
    {
        transform.rotation = rotation;
        transform.position += point - head.position;
    }
}

/// <summary>Bubu patrols the factory. It walks to every noise and chases what it sees.</summary>
public class BubuHunter : MapHunter
{
    const float LimpSpeed = 1.4f, CheckSpeed = 2.6f, RunSpeed = 4.3f;

    MascotAnimator motion;
    Vector3? check;
    float lookUntil, dragAt;

    public override float FaceDepth => 0.40f;
    public bool Checking => check.HasValue;

    public static BubuHunter Create(TamanMission mission, Vector3 position) => Create<BubuHunter>(mission, "Bubu", position, 0f);

    protected override void Setup(Animator animator) => motion = new MascotAnimator(animator);
    protected override void Rest() => motion.Move(0f, Hunting);

    public void Investigate(Vector3 place)
    {
        if (Hunting) return;
        check = place;
        lookUntil = 0f;
    }

    protected override void Think(float distance, bool sees)
    {
        if (sees && !Hunting)
        {
            Hunting = true;
            check = null;
            game.sound.PlayAt("toa", transform.position);
        }
        if (Hunting)
        {
            Go(lastKnown, RunSpeed);
            if (Lost(distance, sees, 5f))
            {
                Hunting = false;
                lostTimer = 0f;
                check = lastKnown;
                game.Message("Ia kehilangan jejakmu.");
            }
        }
        else if (Time.time > lookUntil)
        {
            if (check.HasValue)
            {
                Go(check.Value, CheckSpeed);
                if (Arrived && agent.hasPath) { check = null; lookUntil = Time.time + 3f; }
            }
            else if (!agent.hasPath && !agent.pathPending) Go(mission.PatrolPoint(), LimpSpeed);
            else agent.speed = LimpSpeed;
        }
        float speed = agent.velocity.magnitude;
        motion.Move(speed, Hunting);
        if (Hunting || speed < 0.2f || distance > 16f || Time.time < dragAt) return;
        dragAt = Time.time + 0.92f;
        game.sound.PlayAt("drag", transform.position, 0.7f);
    }

    public override void Place(Vector3 position, float yaw)
    {
        base.Place(position, yaw);
        check = null;
        lookUntil = Time.time + 2f;
        motion.Restart();
    }

    public override void Attack()
    {
        base.Attack();
        motion.Attack();
    }
}

/// <summary>
/// The Mimic pretends to be one of the shop dummies. It moves only while nobody looks at it.
/// Near the player, or after too much torch light, it shows what it is.
/// </summary>
public class MimicHunter : MapHunter
{
    public enum Mode { Dummy, Stalk, Reveal, Chase }

    public const string Idle = "Disguise_Idle", Creep = "Disguise_Walk", Reveal = "Transform_Reveal", Terror = "Terror_Chase", Bite = "Mimic_Attack";
    public const float RevealTime = 2.4f;
    const float CreepSpeed = 1.5f, StalkRange = 24f, StopRange = 3.6f, WakeRange = 2.7f, WakeTime = 0.7f, LightTime = 4f;
    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor"), PaceId = Animator.StringToHash("Pace");

    public Mode State { get; private set; }
    /// <summary>Waits for the third lever instead of stalking.</summary>
    public bool ambush;

    Animator animator;
    Renderer[] skins;
    MaterialPropertyBlock block;
    string shown;
    float changedAt, near, lit, stepAt;

    public override float FaceDepth => 0.17f;

    public static MimicHunter Create(TamanMission mission, Vector3 position, float yaw) => Create<MimicHunter>(mission, "Mimic", position, yaw);

    protected override void Setup(Animator source)
    {
        animator = source;
        skins = GetComponentsInChildren<Renderer>();
        block = new MaterialPropertyBlock();
        Pretend();
    }

    /// <summary>The eyes glow only without the mask.</summary>
    static void Glow(IEnumerable<Renderer> skins, MaterialPropertyBlock block, float power)
    {
        block.SetColor(EmissionId, Color.white * power);
        foreach (var skin in skins) skin.SetPropertyBlock(block);
    }

    /// <summary>A lifeless dummy that looks the same.</summary>
    public static void Dress(GameObject dummy)
    {
        Glow(dummy.GetComponentsInChildren<Renderer>(), new MaterialPropertyBlock(), 0f);
        var pose = dummy.GetComponentInChildren<Animator>();
        pose.Play(Idle, 0, 0f);
        pose.Update(0f);
        pose.enabled = false;
    }

    void Show(string state, float fade)
    {
        if (shown == state) return;
        shown = state;
        if (fade <= 0f) animator.Play(state, 0, 0f);
        else animator.CrossFadeInFixedTime(state, fade, 0, 0f);
    }

    public void Pretend()
    {
        State = Mode.Dummy;
        Hunting = false;
        near = lit = 0f;
        Glow(skins, block, 0f);
        Show(Idle, 0f);
        animator.speed = 0f; // a dummy does not breathe
    }

    /// <summary>For still pictures in the editor.</summary>
    public void Pose(string state, float seconds)
    {
        animator.speed = 1f;
        Glow(skins, block, state == Idle || state == Creep ? 0f : 3f);
        shown = state;
        animator.Play(state, 0, 0f);
        animator.Update(0f);
        animator.Update(seconds);
    }

    public void Wake()
    {
        if (State == Mode.Reveal || State == Mode.Chase) return;
        State = Mode.Reveal;
        changedAt = Time.time;
        if (agent.isOnNavMesh) Stop();
        animator.speed = 1f;
        Glow(skins, block, 3f);
        Show(Reveal, 0.1f);
        game.sound.PlayAt("mimic_reveal", transform.position + Vector3.up * 1.6f);
    }

    /// <summary>On screen and not behind a wall. Then it may not move.</summary>
    bool Watched()
    {
        Vector3 view = Player.cam.WorldToViewportPoint(transform.position + Vector3.up * 1.2f);
        if (view.z < 0f || view.x < -0.12f || view.x > 1.12f || view.y < -0.4f || view.y > 1.4f || Player.Hidden != null) return false;
        Vector3 from = Player.cam.transform.position;
        return !Physics.Linecast(from, transform.position + Vector3.up * 1.7f, ~0, QueryTriggerInteraction.Ignore) || !Physics.Linecast(from, transform.position + Vector3.up * 0.9f, ~0, QueryTriggerInteraction.Ignore);
    }

    protected override void Rest()
    {
        if (State != Mode.Chase) animator.speed = State == Mode.Reveal ? 1f : 0f;
    }

    protected override void Think(float distance, bool sees)
    {
        switch (State)
        {
            case Mode.Reveal:
                Vector3 to = Player.transform.position - transform.position;
                to.y = 0f;
                if (to.sqrMagnitude > 0.1f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), 160f * Time.deltaTime);
                if (Time.time - changedAt < RevealTime) return;
                State = Mode.Chase;
                Hunting = true;
                Show(Terror, 0.12f);
                game.sound.PlayAt("mimic_scream", transform.position + Vector3.up * 1.6f);
                return;
            case Mode.Chase:
                Chase(distance, sees);
                return;
            default:
                if (!ambush) Stalk(distance);
                return;
        }
    }

    void Stalk(float distance)
    {
        bool watched = Watched();
        bool torch = watched && Player.flashlight.enabled && distance < 9f && Vector3.Angle(Player.cam.transform.forward, head.position - Player.cam.transform.position) < 14f;
        lit = Mathf.Max(0f, lit + (torch ? Time.deltaTime : -Time.deltaTime * 0.5f));
        near = distance < WakeRange && Player.Hidden == null ? near + Time.deltaTime : 0f;
        if (near > WakeTime || lit > LightTime) { Wake(); return; }

        bool walk = !watched && Player.Hidden == null && distance < StalkRange && distance > StopRange;
        State = walk ? Mode.Stalk : Mode.Dummy;
        if (!walk)
        {
            if (agent.hasPath) Stop();
            animator.speed = 0f; // caught in the middle of a step
            return;
        }
        animator.speed = 1f;
        Show(Creep, 0.15f);
        Go(Player.transform.position, CreepSpeed);
        if (Time.time < stepAt) return;
        stepAt = Time.time + 0.6f;
        game.sound.PlayAt("step" + Random.Range(1, 5), transform.position, 0.45f);
    }

    void Chase(float distance, bool sees)
    {
        // In the tunnel it stays close behind, but a clean run always wins.
        float speed = ambush ? distance > 13f ? 6.4f : distance < 4f ? 4.5f : 5.0f : 4.7f;
        if (ambush && mission.Smash(transform.position)) agent.velocity *= 0.3f;
        Go(ambush ? Player.transform.position : lastKnown, speed);
        animator.SetFloat(PaceId, Mathf.Clamp(agent.velocity.magnitude / 4.2f, 0.5f, 1.5f));
        if (Time.time > stepAt && agent.velocity.magnitude > 1f)
        {
            stepAt = Time.time + 0.32f;
            game.sound.PlayAt("mstep" + Random.Range(1, 5), transform.position, 0.9f);
        }
        if (ambush || !Lost(distance, sees, 6f)) return;
        game.Message("Langkahnya berhenti. Ia menyamar lagi...");
        var spot = mission.FarDummySpot();
        Place(spot.pos, spot.yaw);
    }

    public override void Place(Vector3 position, float yaw)
    {
        base.Place(position, yaw);
        Pretend();
    }

    public override void Attack()
    {
        base.Attack();
        animator.speed = 1f;
        Glow(skins, block, 3f);
        Show(Bite, 0.05f);
    }

    /// <summary>Advances the clip by hand, for the editor.</summary>
    public void Advance(float seconds) => animator.Update(seconds);
}
