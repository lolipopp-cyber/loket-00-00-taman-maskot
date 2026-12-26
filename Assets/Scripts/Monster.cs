using System.Collections.Generic;
using UnityEngine;

/// <summary>Chase AI: patrol, hunt after noise or sight, and one special ability per mascot.</summary>
public class Monster : MonoBehaviour, IHunter
{
    public Transform Body => transform;
    public Transform Head => head;

    const float CatchRange = 1.2f, SightRange = 13f, PatrolSpeed = 1.9f, LimpSpeed = 1.4f, CheckSpeed = 2.2f;
    // From night 2 on, Bubu hears running feet and feels a torch that stays on it.
    const float HearRange = 16f, TorchRange = 14f, TorchAngle = 18f, TorchWarning = 0.9f, TorchLimit = 2.5f;

    public string kind;
    public Transform head, jaw, tail;
    /// <summary>limbs: legs, then arms. joints holds the knee or elbow of each limb.</summary>
    public Transform[] limbs, joints, neck, segments;
    public float neckBase;
    /// <summary>Set for mascots with animation clips. The others are animated by code below.</summary>
    public MascotAnimator motion;

    GameDirector game;
    Level level;
    float chaseSpeed, waitUntil, repathAt, abilityAt, lostTimer, seenAt = -99f, walk;
    float headHeight, reach, speedNow, dragAt;
    bool hunting, warned;
    float torchTime, lookUntil;
    int searches;
    Vector2Int lastKnown;
    Vector2Int? check;
    List<Vector2Int> path = new List<Vector2Int>();
    readonly List<Vector3> trail = new List<Vector3>();

    bool Chasing => kind == "Ulat" || game.shift.isBeingChased;

    /// <summary>Saw the player within the last moment.</summary>
    public bool SeesPlayer => Time.time - seenAt < 0.8f || CanSee(game.player, DistanceTo(game.player));
    /// <summary>The place it walks to because of a sound, or null.</summary>
    public Vector2Int? Checking => check;

    public float DistanceTo(PlayerController player) => Flat(player.transform.position - transform.position).magnitude;
    public void RememberPlayer() => lastKnown = Level.CellAt(game.player.transform.position);

    /// <summary>A sound makes it walk there and look around. A running chase is more important.</summary>
    public void Investigate(Vector2Int cell)
    {
        if (Chasing || check == cell) return;
        check = cell;
        lookUntil = 0f;
        path.Clear();
    }

    public void Begin(GameDirector director, Level owner, Vector2Int cell, float speed, float delay)
    {
        game = director;
        level = owner;
        chaseSpeed = speed;
        headHeight = head.localPosition.y;
        ResetTo(cell, delay);
    }

    public void ResetTo(Vector2Int cell, float delay)
    {
        transform.position = Level.Center(cell);
        waitUntil = Time.time + delay;
        abilityAt = Time.time + delay + 10f;
        seenAt = -99f;
        lostTimer = torchTime = lookUntil = 0f;
        searches = 0;
        check = null;
        warned = false;
        path.Clear();
        trail.Clear();
        hunting = false;
        if (motion != null) motion.Restart();
        if (level.maze.Ring != null)
        {
            int i = level.maze.Ring.IndexOf(cell);
            transform.rotation = Quaternion.LookRotation(Level.Center(RingCell(i + 1)) - transform.position);
        }
        PlaceSegments();
    }

    Vector2Int RingCell(int i) => level.maze.Ring[i % level.maze.Ring.Count];

    void Update()
    {
        if (game.State != GameState.Playing && game.State != GameState.Puzzle) return;
        if (Time.time < waitUntil)
        {
            if (motion != null) motion.Move(0f, false);
            return;
        }

        var player = game.player;
        float distance = DistanceTo(player);
        bool sees = CanSee(player, distance);
        if (sees) seenAt = Time.time;

        if (game.KeenBubu && !Chasing) Sense(player, distance, Time.deltaTime);
        if (sees && !game.shift.isBeingChased) Hunt();
        if (Chasing && kind != "Ulat") UpdateLost(player, distance, sees, Time.deltaTime);

        Walk(player);
        Animate(distance);
        if (Chasing && Time.time > abilityAt)
        {
            abilityAt = Time.time + 9f;
            UseAbility(distance);
        }

        if (!Chasing)
        {
            if (player.Hidden != null && distance < 7f) game.voice.Cue(VoiceName, "hide");
            else if (distance < 12f && Lit(player, distance)) game.voice.Cue(VoiceName, "torch");
        }

        // A hiding place is safe unless the mascot saw the player step in.
        if (distance < CatchRange && !game.hiding.Safe && !Blocked(player)) game.Caught();
    }

    void Hunt()
    {
        game.sound.PlayAt("toa", transform.position);
        game.voice.Cue(VoiceName, "chase", true);
        game.shift.Detect();
    }

    /// <summary>Night 2 and later: running feet draw Bubu near, and light on its body wakes it up.</summary>
    void Sense(PlayerController player, float distance, float seconds)
    {
        if (player.CurrentGait == PlayerController.Gait.Sprint && distance < HearRange) Investigate(Level.CellAt(player.transform.position));

        torchTime = Mathf.Max(0f, torchTime + (Lit(player, distance) ? seconds : -seconds * 0.6f));
        if (torchTime == 0f) warned = false;
        if (torchTime > TorchWarning && !warned)
        {
            warned = true;
            game.sound.PlayAt("growl", transform.position, 0.7f);
            game.Message("It feels your light. Turn it away!", 2f);
        }
        if (torchTime < TorchLimit) return;
        torchTime = 0f;
        Hunt();
    }

    bool Lit(PlayerController player, float distance)
    {
        if (!player.flashlight.enabled || player.Hidden != null || distance > TorchRange) return false;
        Transform eye = player.cam.transform;
        Vector3 to = head.position - eye.position;
        if (Vector3.Angle(eye.forward, to) > TorchAngle) return false;
        // Mascots have no colliders, so a hit means that a wall is in between.
        return !Physics.Raycast(eye.position, to, to.magnitude, ~0, QueryTriggerInteraction.Ignore);
    }

    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    /// <summary>Prevents a catch through a thin wall.</summary>
    bool Blocked(PlayerController player)
    {
        var a = Level.CellAt(transform.position);
        var b = Level.CellAt(player.transform.position);
        return a != b && level.maze.HasWall(a, b - a);
    }

    bool CanSee(PlayerController player, float distance)
    {
        if (distance > SightRange || player.Hidden != null) return false;
        Vector3 eye = transform.position + Vector3.up * 1.9f;
        Vector3 to = player.cam.transform.position - eye;
        if (Vector3.Angle(transform.forward, Flat(to)) > 65f) return false;
        // Crouching in the dark halves the sight range.
        if (player.CurrentGait <= PlayerController.Gait.Crouch && !player.flashlight.enabled && distance > SightRange / 2f) return false;
        // Seen when nothing but the player is in the way.
        return !Physics.Raycast(eye, to, out var hit, to.magnitude, ~0, QueryTriggerInteraction.Ignore) || hit.collider.gameObject == player.gameObject;
    }

    void UpdateLost(PlayerController player, float distance, bool sees, float seconds)
    {
        bool hiding = game.hiding.Safe;
        bool quiet = game.shift.noiseLevel < 40f;
        lostTimer = !sees && (hiding || (quiet && distance > 8f)) ? lostTimer + seconds : 0f;
        if (lostTimer < 4f) return;
        lostTimer = 0f;
        game.shift.isBeingChased = false;
        path.Clear();
        searches = 2; // it walks around here for a while
        game.Message("It has lost your trail.");
    }

    void Walk(PlayerController player)
    {
        speedNow = 0f;
        var cell = Level.CellAt(transform.position);
        // Without a trace it goes to the place where the player vanished.
        if (!game.hiding.Safe) RememberPlayer();
        var goal = lastKnown;
        Vector3 target;
        if (kind == "Ulat")
        {
            // The bus never turns around: it only follows the ring forward.
            int i = level.maze.Ring.IndexOf(cell);
            target = cell == goal ? player.transform.position : Level.Center(RingCell(i + 1));
        }
        else
        {
            if (Chasing && Time.time > repathAt)
            {
                repathAt = Time.time + 0.3f;
                path = level.maze.Path(cell, goal);
            }
            else if (!Chasing && Time.time < lookUntil) return;
            else if (!Chasing && path.Count == 0)
            {
                if (check == cell)
                {
                    check = null;
                    lookUntil = Time.time + 3f;
                    return;
                }
                path = level.maze.Path(cell, check ?? PatrolGoal(goal));
                if (path.Count == 0) check = null;
            }
            if (Chasing && cell == goal && game.hiding.Safe) return;
            if (Chasing && cell == goal) target = player.transform.position;
            else if (path.Count > 0) target = Level.Center(path[0]);
            else return;
        }

        Vector3 to = Flat(target - transform.position);
        float speed = Chasing ? chaseSpeed : check.HasValue ? CheckSpeed : motion != null ? LimpSpeed : PatrolSpeed;
        if (to.magnitude > 0.05f)
        {
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), 400f * Time.deltaTime);
            transform.position += Vector3.ClampMagnitude(to.normalized * speed * Time.deltaTime, to.magnitude);
            walk += speed * Time.deltaTime;
            speedNow = speed;
        }
        if (path.Count > 0 && Flat(Level.Center(path[0]) - transform.position).magnitude < 0.2f) path.RemoveAt(0);
        PlaceSegments();
    }

    /// <summary>Patrol drifts toward the player when there is some noise.</summary>
    Vector2Int PatrolGoal(Vector2Int player)
    {
        var cells = level.Cells;
        var pick = cells[Random.Range(0, cells.Count)];
        if (searches > 0) searches--;
        else if (Random.value * 100f > game.shift.noiseLevel + 15f) return pick;
        var near = cells.FindAll(c => Mathf.Abs(c.x - player.x) + Mathf.Abs(c.y - player.y) <= 3);
        return near.Count > 0 ? near[Random.Range(0, near.Count)] : pick;
    }

    void UseAbility(float distance)
    {
        switch (kind)
        {
            case "Kucing":
                if (level.PaperBarrier(Level.CellAt(game.player.transform.position))) game.Message("A paper tongue closes the corridor!");
                break;
            case "Dino":
                level.AddTrap(transform.position);
                break;
            case "Bubu":
                if (distance < 20f) game.sound.PlayAt("toa", transform.position);
                break;
        }
    }

    /// <summary>Patrol limps, a chase runs. The dragged foot can be heard.</summary>
    void AnimateClips(float distance)
    {
        bool chasing = Chasing;
        motion.Move(speedNow, chasing);
        if (chasing && !hunting) game.sound.PlayAt("growl", transform.position);
        hunting = chasing;
        if (chasing || speedNow < 0.1f || distance > 14f || Time.time < dragAt) return;
        dragAt = Time.time + 0.92f;
        game.sound.PlayAt("drag", transform.position, 0.6f);
    }

    void Animate(float distance)
    {
        if (motion != null) { AnimateClips(distance); return; }
        bool chasing = Chasing;
        reach = Mathf.MoveTowards(reach, chasing ? 1f : 0f, Time.deltaTime * 2.5f);
        for (int i = 0; limbs != null && i < limbs.Length; i++)
        {
            float swing = Mathf.Sin(walk * 2.6f + (i % 2) * Mathf.PI);
            bool arm = i > 1;
            // The arms come up towards the player during a chase.
            float angle = arm ? Mathf.Lerp(swing * 22f, -68f + swing * 14f, reach) : swing * Mathf.Lerp(26f, 44f, reach);
            limbs[i].localRotation = Quaternion.Euler(angle, 0f, 0f);
            if (joints[i] == null) continue;
            float bend = arm ? Mathf.Lerp(-14f, -30f + swing * 8f, reach) : Mathf.Max(0f, Mathf.Cos(walk * 2.6f + (i % 2) * Mathf.PI)) * Mathf.Lerp(24f, 52f, reach);
            joints[i].localRotation = Quaternion.Euler(bend, 0f, 0f);
        }

        // Bubu stretches the neck while it listens; Kucing leaps while hunting.
        float extra = neck != null ? (chasing ? 0.15f : 0.25f + 0.25f * Mathf.Sin(Time.time * 0.8f)) : 0f;
        float y = Mathf.Lerp(head.localPosition.y, headHeight + extra, Time.deltaTime * 3f);
        head.localPosition = new Vector3(0f, y, head.localPosition.z);
        head.localRotation = Quaternion.Euler(0f, chasing ? Mathf.Sin(Time.time * 25f) * 4f : Mathf.Sin(Time.time) * 25f, Mathf.Sin(Time.time * 1.7f) * 7f);
        StretchNeck();
        Gape(chasing ? 7f + Mathf.Sin(Time.time * 17f) * 6f : -6f + Mathf.Sin(Time.time * 1.1f) * 4f);
        if (tail != null) tail.localRotation = Quaternion.Euler(0f, Mathf.Sin(Time.time * (chasing ? 7f : 2f)) * 16f, 0f);

        float hop = kind == "Kucing" && chasing ? Mathf.Abs(Mathf.Sin(walk * 1.3f)) * 0.35f : 0f;
        transform.position = new Vector3(transform.position.x, hop, transform.position.z);
    }

    /// <summary>Opens the jaw by this many degrees. Zero is the sculpted pose, which is already open.</summary>
    public void Gape(float degrees)
    {
        if (jaw != null) jaw.localRotation = Quaternion.Euler(degrees, 0f, 0f);
    }

    /// <summary>Spreads the spring between the shoulders and the head.</summary>
    public void StretchNeck()
    {
        for (int i = 0; neck != null && i < neck.Length; i++)
            neck[i].localPosition = Vector3.up * Mathf.Lerp(neckBase, head.localPosition.y - 0.26f, i / (neck.Length - 1f));
    }

    void PlaceSegments()
    {
        if (segments == null) return;
        if (trail.Count == 0)
            for (int i = 0; i <= segments.Length * 14; i++) trail.Add(transform.position - transform.forward * i * 0.1f);
        if (Vector3.Distance(trail[0], transform.position) > 0.1f)
        {
            trail.Insert(0, transform.position);
            trail.RemoveAt(trail.Count - 1);
        }
        for (int i = 0; i < segments.Length; i++)
        {
            int at = Mathf.Min((i + 1) * 13, trail.Count - 2);
            segments[i].position = trail[at] + Vector3.up * Mathf.Sin(walk * 3f + i) * 0.05f;
            Vector3 dir = trail[at - 1] - trail[at];
            if (dir.sqrMagnitude > 0.0001f) segments[i].rotation = Quaternion.LookRotation(dir);
        }
    }

    /// <summary>From the middle of the head to the front of the face.</summary>
    public float FaceDepth => kind == "Ulat" ? 1.3f : kind == "Bubu" ? 0.40f : kind == "Crawler" ? 0.42f : kind == "Warden" ? 0.52f : 0.55f;

    /// <summary>The five story monsters speak. The others leave the words to the Director.</summary>
    public string VoiceName => kind == "Bubu" || kind == "Crawler" || kind == "Warden" || kind == "Prototype" ? kind.ToLowerInvariant() : "director";

    /// <summary>Starts the attack animation.</summary>
    public void Attack()
    {
        if (motion != null) motion.Attack();
    }

    /// <summary>Moves the whole mascot so that its head is at this point.</summary>
    public void HoldFace(Vector3 point, Quaternion rotation)
    {
        transform.rotation = rotation;
        if (motion == null)
        {
            head.localRotation = Quaternion.Euler(0f, 0f, 14f + Mathf.Sin(Time.time * 40f) * 12f);
            Gape(18f + Mathf.Sin(Time.time * 47f) * 7f);
            for (int i = 2; limbs != null && i < limbs.Length; i++)
            {
                limbs[i].localRotation = Quaternion.Euler(-104f + Mathf.Sin(Time.time * 38f + i) * 6f, 0f, 0f);
                joints[i].localRotation = Quaternion.Euler(-26f, 0f, 0f);
            }
            StretchNeck();
        }
        transform.position += point - head.position;
    }
}
