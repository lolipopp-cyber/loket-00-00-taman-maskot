using System.Collections.Generic;
using UnityEngine;

/// <summary>Builds one shift from layer data and a seed: rooms, terminals, items, lockers and exit.</summary>
public class Level : MonoBehaviour
{
    public const float CellSize = 4f, Height = 3f;

    public Maze maze;
    public List<Vector2Int> Cells;
    public readonly List<PuzzleTerminal> terminals = new List<PuzzleTerminal>();
    public readonly List<Pickup> pickups = new List<Pickup>();
    public ExitDoor exit;
    public Monster monster;

    readonly Dictionary<(Vector2Int, Vector2Int), GameObject> walls = new Dictionary<(Vector2Int, Vector2Int), GameObject>();
    readonly HashSet<Vector2Int> reserved = new HashSet<Vector2Int>();
    readonly List<(Light light, Renderer tube, float power, bool broken)> lamps = new List<(Light, Renderer, float, bool)>();
    readonly List<Transform> traps = new List<Transform>();
    readonly List<(GameObject paper, Vector2Int cell, Vector2Int dir, float until)> barriers = new List<(GameObject, Vector2Int, Vector2Int, float)>();

    GameDirector game;
    LayerInfo info;
    System.Random rng;
    Material wallMat;
    int layerIndex;
    float nextChange;

    public static Vector3 Center(Vector2Int c) => new Vector3(c.x * CellSize, 0f, c.y * CellSize);
    public static Vector2Int CellAt(Vector3 p) => new Vector2Int(Mathf.RoundToInt(p.x / CellSize), Mathf.RoundToInt(p.z / CellSize));
    static Vector3 Dir3(Vector2Int d) => new Vector3(d.x, 0f, d.y);

    public static Level Build(GameDirector game, int shift)
    {
        var level = new GameObject("Level Shift " + shift).AddComponent<Level>();
        level.game = game;
        level.layerIndex = ShiftData.LayerIndex(shift);
        level.info = game.data.layers[level.layerIndex];
        level.Construct(ShiftData.ShiftSeed(game.save.runSeed, shift), shift);
        return level;
    }

    void Construct(int seed, int shift)
    {
        rng = new System.Random(seed);
        bool ring = info.puzzle == "lever";
        maze = ring ? Maze.GenerateRing(info.size) : Maze.Generate(info.size, seed);
        var distances = maze.Distances(Vector2Int.zero);
        Cells = new List<Vector2Int>(distances.Keys);
        Cells.Sort((a, b) => distances[a].CompareTo(distances[b]));

        wallMat = Shapes.Mat(Shapes.Hex(info.wall), 0.25f, 0f, "Wall");
        BuildRooms();

        reserved.Add(Vector2Int.zero);
        if (ring) PlaceRingObjects(seed);
        else PlaceMazeObjects(seed);
        PlacePickups(shift);
        if (!ring) for (int i = 0; i < info.size; i++) AddLocker();

        var start = ring ? maze.Ring[maze.Ring.Count - 5] : Cells[Cells.Count * 2 / 3];
        monster = MonsterFactory.Build(info.monster, transform);
        monster.Begin(game, this, start, info.chaseSpeed + 0.3f * shift / ShiftData.LastShift, ring ? 5f : 8f);
        nextChange = Time.time + 6f;
    }

    void BuildRooms()
    {
        var floor = Shapes.Mat(new Color(0.42f, 0.42f, 0.4f), 0.55f, 0f, "Floor");
        var ceiling = Shapes.Mat(new Color(0.3f, 0.3f, 0.3f), 0.1f, 0f, "Wall");
        var puddle = Shapes.Mat(new Color(0.05f, 0.06f, 0.07f), 0.97f);
        var pipe = Shapes.Mat(new Color(0.35f, 0.22f, 0.15f), 0.5f);
        foreach (var c in Cells)
        {
            Vector3 p = Center(c);
            Shapes.Part(PrimitiveType.Cube, transform, p + Vector3.down * 0.1f, new Vector3(CellSize, 0.2f, CellSize), floor, true);
            Shapes.Part(PrimitiveType.Cube, transform, p + Vector3.up * (Height + 0.1f), new Vector3(CellSize, 0.2f, CellSize), ceiling, true);
            foreach (var d in Maze.Dirs) if (maze.HasWall(c, d)) AddWall(c, d);

            if (rng.NextDouble() < 0.22)
                Shapes.Part(PrimitiveType.Cylinder, transform, p + new Vector3(Offset(), 0.003f, Offset()), new Vector3(1.6f, 0.002f, 1.1f), puddle);
            if (rng.NextDouble() < 0.4)
                Shapes.Part(PrimitiveType.Cylinder, transform, p + new Vector3(1.5f, Height - 0.2f, 0f), new Vector3(0.14f, CellSize / 2f, 0.14f), pipe, false, new Vector3(90f, 0f, 0f));
            if (rng.NextDouble() < 0.38) AddLamp(p);
        }
    }

    float Offset() => (float)rng.NextDouble() * 2f - 1f;

    static (Vector2Int, Vector2Int) Key(Vector2Int c, Vector2Int d) =>
        d == Vector2Int.left || d == Vector2Int.down ? (c + d, -d) : (c, d);

    void AddWall(Vector2Int c, Vector2Int d)
    {
        var key = Key(c, d);
        if (walls.ContainsKey(key)) return;
        var scale = d.x != 0 ? new Vector3(0.25f, Height, CellSize + 0.25f) : new Vector3(CellSize + 0.25f, Height, 0.25f);
        walls[key] = Shapes.Part(PrimitiveType.Cube, transform, Center(c) + Dir3(d) * CellSize / 2f + Vector3.up * Height / 2f, scale, wallMat, true);
    }

    void AddLamp(Vector3 p)
    {
        Color color = Shapes.Hex(info.light);
        var tube = Shapes.Part(PrimitiveType.Cube, transform, p + Vector3.up * (Height - 0.05f), new Vector3(1.2f, 0.06f, 0.15f), Shapes.Mat(color, 0.5f, 3f));
        var light = new GameObject("Lamp").AddComponent<Light>();
        light.transform.SetParent(transform, false);
        light.transform.position = p + Vector3.up * (Height - 0.35f);
        light.type = LightType.Point;
        light.color = color;
        light.range = 7f;
        light.intensity = 3.5f;
        lamps.Add((light, tube.GetComponent<Renderer>(), light.intensity, rng.NextDouble() < 0.4));
    }

    Vector2Int TakeCell(int from, int to)
    {
        for (int tries = 0; tries < 200; tries++)
        {
            var c = Cells[rng.Next(from, to)];
            if (reserved.Add(c)) return c;
        }
        foreach (var c in Cells) if (reserved.Add(c)) return c;
        throw new System.InvalidOperationException("Tidak ada sel kosong");
    }

    /// <summary>Creates an object that stands against a wall and faces the room.</summary>
    T Stand<T>(string label, Vector2Int c) where T : Interactable
    {
        var dir = Vector2Int.up;
        foreach (var d in Maze.Dirs) if (maze.HasWall(c, d)) { dir = d; break; }
        var item = new GameObject(label).AddComponent<T>();
        item.cell = c;
        item.transform.SetParent(transform, false);
        item.transform.position = Center(c) + Dir3(dir) * 1.45f;
        item.transform.rotation = Quaternion.LookRotation(-Dir3(dir));
        return item;
    }

    void PlaceMazeObjects(int seed)
    {
        var far = Cells[Cells.Count - 1];
        reserved.Add(far);
        AddExit(far);
        for (int i = 0; i < info.terminals; i++) AddTerminal(TakeCell(Cells.Count / 5, Cells.Count), seed + i * 31, false);
    }

    void PlaceRingObjects(int seed)
    {
        // Two extra levers exist because two of them are corrupt.
        int total = info.terminals + 2;
        int badA = rng.Next(total), badB = (badA + 1 + rng.Next(total - 1)) % total;
        for (int i = 0; i < total; i++)
        {
            var c = maze.Ring[5 + i * 6];
            reserved.Add(c);
            AddTerminal(c, seed + i, i == badA || i == badB);
        }
        var door = maze.Ring[33];
        reserved.Add(door);
        AddExit(door);
    }

    void AddTerminal(Vector2Int c, int seed, bool corrupt)
    {
        var t = Stand<PuzzleTerminal>("Terminal", c);
        t.puzzle = Puzzle.Create(info.puzzle, seed, game.data);
        t.corrupt = corrupt;
        var metal = Shapes.Mat(new Color(0.28f, 0.3f, 0.3f), 0.6f);
        Shapes.Part(PrimitiveType.Cube, t.transform, new Vector3(0f, 0.55f, 0f), new Vector3(0.9f, 1.1f, 0.5f), metal, true);
        Shapes.Part(PrimitiveType.Cube, t.transform, new Vector3(0f, 1.4f, -0.05f), new Vector3(0.75f, 0.6f, 0.4f), metal, true);
        t.screen = Shapes.Part(PrimitiveType.Cube, t.transform, new Vector3(0f, 1.42f, 0.16f), new Vector3(0.62f, 0.45f, 0.03f), metal).GetComponent<Renderer>();
        Shapes.Part(PrimitiveType.Cube, t.transform, new Vector3(0f, 1.08f, 0.24f), new Vector3(0.65f, 0.05f, 0.25f), Shapes.Mat(Color.black, 0.4f));
        t.SetScreen(corrupt ? Color.red : new Color(1f, 0.65f, 0.1f));
        terminals.Add(t);
    }

    void AddExit(Vector2Int c)
    {
        exit = Stand<ExitDoor>("Exit", c);
        exit.director = game;
        Shapes.Part(PrimitiveType.Cube, exit.transform, new Vector3(0f, 1.15f, -0.25f), new Vector3(1.5f, 2.3f, 0.2f), Shapes.Mat(new Color(0.35f, 0.08f, 0.06f), 0.5f), true);
        Shapes.Part(PrimitiveType.Sphere, exit.transform, new Vector3(0.55f, 1.05f, -0.1f), Vector3.one * 0.12f, Shapes.Mat(new Color(0.7f, 0.6f, 0.3f), 0.9f));
        exit.lamp = Shapes.Part(PrimitiveType.Cube, exit.transform, new Vector3(0f, 2.5f, -0.2f), new Vector3(0.9f, 0.25f, 0.1f), Shapes.Mat(Color.red, 0.5f, 3f)).GetComponent<Renderer>();
    }

    void PlacePickups(int shift)
    {
        int season = ShiftData.SeasonIndex(shift);
        if ((game.save.caps & (1 << season)) == 0) AddPickup(false, season);
        if ((game.save.tapes & (1 << layerIndex)) == 0) AddPickup(true, layerIndex);
    }

    void AddPickup(bool tape, int index)
    {
        var c = TakeCell(Cells.Count / 3, Cells.Count);
        var item = new GameObject(tape ? "Tape" : "Cap").AddComponent<Pickup>();
        item.cell = c;
        item.isTape = tape;
        item.index = index;
        item.transform.SetParent(transform, false);
        item.transform.position = Center(c) + Vector3.up * 0.9f;
        var trigger = item.gameObject.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.radius = 0.4f;
        if (tape)
        {
            Shapes.Part(PrimitiveType.Cube, item.transform, Vector3.zero, new Vector3(0.4f, 0.26f, 0.06f), Shapes.Mat(new Color(0.2f, 0.7f, 1f), 0.6f, 1.2f));
            for (int s = -1; s <= 1; s += 2)
                Shapes.Part(PrimitiveType.Cylinder, item.transform, new Vector3(s * 0.1f, 0f, 0f), new Vector3(0.1f, 0.05f, 0.1f), Shapes.Mat(Color.black, 0.3f), false, new Vector3(90f, 0f, 0f));
        }
        else
        {
            Shapes.Part(PrimitiveType.Cylinder, item.transform, Vector3.down * 0.1f, new Vector3(0.3f, 0.05f, 0.3f), Shapes.Mat(new Color(1f, 0.15f, 0.1f), 0.6f, 1.5f));
            Shapes.Part(PrimitiveType.Capsule, item.transform, Vector3.up * 0.1f, new Vector3(0.12f, 0.15f, 0.12f), Shapes.Mat(new Color(0.35f, 0.2f, 0.1f), 0.6f));
        }
        pickups.Add(item);
    }

    void AddLocker()
    {
        var c = TakeCell(1, Cells.Count);
        var locker = Stand<HideLocker>("Locker", c);
        var steel = Shapes.Mat(new Color(0.2f, 0.32f, 0.34f), 0.6f);
        // Open front: the player looks out between the slats.
        Shapes.Part(PrimitiveType.Cube, locker.transform, new Vector3(0f, 1.05f, -0.32f), new Vector3(0.95f, 2.1f, 0.05f), steel);
        Shapes.Part(PrimitiveType.Cube, locker.transform, new Vector3(0f, 2.1f, 0f), new Vector3(0.95f, 0.05f, 0.7f), steel);
        for (int s = -1; s <= 1; s += 2)
            Shapes.Part(PrimitiveType.Cube, locker.transform, new Vector3(s * 0.46f, 1.05f, 0f), new Vector3(0.05f, 2.1f, 0.7f), steel);
        for (int i = 0; i < 9; i++)
            if (i != 6) Shapes.Part(PrimitiveType.Cube, locker.transform, new Vector3(0f, 0.2f + i * 0.23f, 0.34f), new Vector3(0.9f, 0.16f, 0.03f), steel);
        var box = locker.gameObject.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 1.05f, 0f);
        box.size = new Vector3(0.95f, 2.1f, 0.7f);
    }

    void Update()
    {
        foreach (var lamp in lamps)
        {
            bool on = !lamp.broken || Mathf.PerlinNoise(Time.time * 6f, lamp.light.transform.position.x + lamp.light.transform.position.z * 3f) > 0.42f;
            float dim = game.shift.isBeingChased ? 0.55f : 1f;
            lamp.light.intensity = on ? lamp.power * dim : 0f;
            lamp.tube.enabled = on;
        }
        if (game.State != GameState.Playing) return;

        if (layerIndex == 1 && Time.time > nextChange)
        {
            nextChange = Time.time + 4f;
            ChangeCorridor();
        }
        for (int i = barriers.Count - 1; i >= 0; i--)
            if (Time.time > barriers[i].until)
            {
                maze.SetWall(barriers[i].cell, barriers[i].dir, false);
                Destroy(barriers[i].paper);
                barriers.RemoveAt(i);
            }
        for (int i = traps.Count - 1; i >= 0; i--)
        {
            Vector3 d = traps[i].position - game.player.transform.position;
            if (new Vector2(d.x, d.z).magnitude > 0.6f) continue;
            Destroy(traps[i].gameObject);
            traps.RemoveAt(i);
            game.player.slowUntil = Time.time + 3f;
            game.shift.AddNoise(30f);
            game.sound.Play("stamp");
            game.Message("Kamu menginjak cap tinta!");
        }
    }

    /// <summary>Layer 2: opens one wall and closes one passage, both out of the player's sight.</summary>
    void ChangeCorridor()
    {
        for (int tries = 0; tries < 30; tries++)
        {
            var c = Cells[rng.Next(Cells.Count)];
            var d = Maze.Dirs[rng.Next(2)];
            if (!maze.Inside(c + d) || !maze.HasWall(c, d) || !Unseen(c, d)) continue;
            maze.SetWall(c, d, false);
            Destroy(walls[Key(c, d)]);
            walls.Remove(Key(c, d));
            break;
        }
        for (int tries = 0; tries < 30; tries++)
        {
            var c = Cells[rng.Next(Cells.Count)];
            var d = Maze.Dirs[rng.Next(2)];
            if (!maze.Inside(c + d) || !Unseen(c, d) || !maze.TryClose(c, d)) continue;
            AddWall(c, d);
            break;
        }
    }

    bool Unseen(Vector2Int c, Vector2Int d)
    {
        // Reserved cells hold objects that stand against a wall.
        if (reserved.Contains(c) || reserved.Contains(c + d)) return false;
        Vector3 p = Center(c) + Dir3(d) * CellSize / 2f;
        Vector3 to = p - game.player.transform.position;
        if (to.magnitude < 5f || (p - monster.transform.position).magnitude < 4f) return false;
        return Vector3.Angle(game.player.transform.forward, to) > 75f;
    }

    public bool PaperBarrier(Vector2Int c)
    {
        foreach (var d in Maze.Dirs)
        {
            if (!maze.Inside(c + d) || !maze.TryClose(c, d)) continue;
            var scale = d.x != 0 ? new Vector3(0.05f, Height, CellSize) : new Vector3(CellSize, Height, 0.05f);
            var paper = Shapes.Part(PrimitiveType.Cube, transform, Center(c) + Dir3(d) * CellSize / 2f + Vector3.up * Height / 2f, scale,
                Shapes.Mat(new Color(0.9f, 0.87f, 0.75f), 0.1f), true);
            barriers.Add((paper, c, d, Time.time + 7f));
            return true;
        }
        return false;
    }

    public void AddTrap(Vector3 position)
    {
        if (traps.Count >= 8) return;
        var ink = Shapes.Mat(new Color(0.9f, 0.05f, 0.05f), 0.8f, 0.8f);
        traps.Add(Shapes.Part(PrimitiveType.Cylinder, transform, new Vector3(position.x, 0.01f, position.z), new Vector3(0.9f, 0.006f, 0.9f), ink).transform);
    }
}
