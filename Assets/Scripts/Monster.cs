using System.Collections.Generic;
using UnityEngine;

/// <summary>Chase AI: patrol, hunt after noise or sight, and one special ability per mascot.</summary>
public class Monster : MonoBehaviour
{
    const float CatchRange = 1.2f, SightRange = 13f, PatrolSpeed = 1.9f;

    public string kind;
    public Transform head;
    public Transform[] limbs, neck, segments;
    public float neckBase;

    GameDirector game;
    Level level;
    float chaseSpeed, waitUntil, repathAt, abilityAt, lostTimer, seenAt = -99f, walk;
    float headHeight;
    List<Vector2Int> path = new List<Vector2Int>();
    readonly List<Vector3> trail = new List<Vector3>();

    bool Chasing => kind == "Ulat" || game.shift.isBeingChased;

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
        lostTimer = 0f;
        path.Clear();
        trail.Clear();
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
        if (Time.time < waitUntil) return;

        var player = game.player;
        float distance = Flat(player.transform.position - transform.position).magnitude;
        bool sees = CanSee(player, distance);
        if (sees) seenAt = Time.time;

        if (sees && !game.shift.isBeingChased)
        {
            game.sound.PlayAt("toa", transform.position);
            game.shift.AddNoise(100f);
        }
        if (Chasing && kind != "Ulat") UpdateLost(player, distance, sees);

        Walk(player);
        Animate(distance);
        if (Chasing && Time.time > abilityAt)
        {
            abilityAt = Time.time + 9f;
            UseAbility(distance);
        }

        // A locker is safe unless the mascot saw the player step in.
        bool safe = player.Hidden != null && Time.time - seenAt > 1.5f;
        if (distance < CatchRange && !safe && !Blocked(player)) game.Caught();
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
        return Physics.Raycast(eye, to, out var hit, distance + 1f, ~0, QueryTriggerInteraction.Ignore) && hit.collider.gameObject == player.gameObject;
    }

    void UpdateLost(PlayerController player, float distance, bool sees)
    {
        bool hiding = player.Hidden != null && Time.time - seenAt > 1.5f;
        bool quiet = game.shift.noiseLevel < 40f;
        lostTimer = !sees && (hiding || (quiet && distance > 8f)) ? lostTimer + Time.deltaTime : 0f;
        if (lostTimer < 4f) return;
        lostTimer = 0f;
        game.shift.isBeingChased = false;
        path.Clear();
        game.Message("Ia kehilangan jejakmu.");
    }

    void Walk(PlayerController player)
    {
        var cell = Level.CellAt(transform.position);
        var goal = Level.CellAt(player.transform.position);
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
            else if (!Chasing && path.Count == 0)
            {
                path = level.maze.Path(cell, PatrolGoal(goal));
            }
            if (Chasing && cell == goal) target = player.transform.position;
            else if (path.Count > 0) target = Level.Center(path[0]);
            else return;
        }

        Vector3 to = Flat(target - transform.position);
        float speed = Chasing ? chaseSpeed : PatrolSpeed;
        if (to.magnitude > 0.05f)
        {
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), 400f * Time.deltaTime);
            transform.position += Vector3.ClampMagnitude(to.normalized * speed * Time.deltaTime, to.magnitude);
            walk += speed * Time.deltaTime;
        }
        if (path.Count > 0 && Flat(Level.Center(path[0]) - transform.position).magnitude < 0.2f) path.RemoveAt(0);
        PlaceSegments();
    }

    /// <summary>Patrol drifts toward the player when there is some noise.</summary>
    Vector2Int PatrolGoal(Vector2Int player)
    {
        var cells = level.Cells;
        var pick = cells[Random.Range(0, cells.Count)];
        if (Random.value * 100f > game.shift.noiseLevel + 15f) return pick;
        var near = cells.FindAll(c => Mathf.Abs(c.x - player.x) + Mathf.Abs(c.y - player.y) <= 3);
        return near.Count > 0 ? near[Random.Range(0, near.Count)] : pick;
    }

    void UseAbility(float distance)
    {
        switch (kind)
        {
            case "Kucing":
                if (level.PaperBarrier(Level.CellAt(game.player.transform.position))) game.Message("Lidah kertas menutup lorong!");
                break;
            case "Dino":
                level.AddTrap(transform.position);
                break;
            case "Bubu":
                if (distance < 20f) game.sound.PlayAt("toa", transform.position);
                break;
        }
    }

    void Animate(float distance)
    {
        for (int i = 0; limbs != null && i < limbs.Length; i++)
            limbs[i].localRotation = Quaternion.Euler(Mathf.Sin(walk * 2.6f + (i % 2) * Mathf.PI) * (Chasing ? 50f : 28f), 0f, 0f);

        // Bubu stretches the neck while it listens; Kucing leaps while hunting.
        float extra = neck != null ? (Chasing ? 0.15f : 0.25f + 0.25f * Mathf.Sin(Time.time * 0.8f)) : 0f;
        float y = Mathf.Lerp(head.localPosition.y, headHeight + extra, Time.deltaTime * 3f);
        head.localPosition = new Vector3(0f, y, head.localPosition.z);
        head.localRotation = Quaternion.Euler(0f, Chasing ? Mathf.Sin(Time.time * 25f) * 4f : Mathf.Sin(Time.time) * 25f, Mathf.Sin(Time.time * 1.7f) * 7f);
        for (int i = 0; neck != null && i < neck.Length; i++)
            neck[i].localPosition = Vector3.up * Mathf.Lerp(neckBase, y - 0.3f, i / (neck.Length - 1f));

        float hop = kind == "Kucing" && Chasing ? Mathf.Abs(Mathf.Sin(walk * 1.3f)) * 0.35f : 0f;
        transform.position = new Vector3(transform.position.x, hop, transform.position.z);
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

    /// <summary>Jumpscare: puts the face right in front of the camera.</summary>
    public void Pounce(Transform camera)
    {
        transform.rotation = Quaternion.LookRotation(Flat(-camera.forward));
        Vector3 face = camera.position + Flat(camera.forward).normalized * (kind == "Ulat" ? 2.2f : 1.25f);
        transform.position = face - transform.rotation * head.localPosition;
        head.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 40f) * 12f);
    }
}
