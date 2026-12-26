using System.Collections.Generic;
using UnityEngine;

/// <summary>Builds one shift from layer data and a seed: rooms, terminals, items, hiding places and exit.</summary>
public class Level : MonoBehaviour
{
    public const float CellSize = 4f, Height = 3f;

    public Maze maze;
    public List<Vector2Int> Cells;
    public readonly List<PuzzleTerminal> terminals = new List<PuzzleTerminal>();
    public readonly List<Pickup> pickups = new List<Pickup>();
    public ExitDoor exit;
    public Monster monster;
    /// <summary>Only on night 2.</summary>
    public FuseBoxPuzzle fuseBox;
    public readonly List<HideSpot> hideSpots = new List<HideSpot>();

    readonly Dictionary<(Vector2Int, Vector2Int), GameObject> walls = new Dictionary<(Vector2Int, Vector2Int), GameObject>();
    readonly HashSet<Vector2Int> reserved = new HashSet<Vector2Int>();
    readonly List<(Light light, Renderer tube, float power, bool broken)> lamps = new List<(Light, Renderer, float, bool)>();
    readonly List<Transform> traps = new List<Transform>();
    readonly List<(GameObject paper, Vector2Int cell, Vector2Int dir, float until)> barriers = new List<(GameObject, Vector2Int, Vector2Int, float)>();

    GameDirector game;
    LayerInfo info;
    System.Random rng;
    System.Random decor; // separate, so that decoration never changes a puzzle or a route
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
        level.info = game.Layer;
        level.Construct(ShiftData.ShiftSeed(game.save.runSeed, shift), shift);
        return level;
    }

    void Construct(int seed, int shift)
    {
        rng = new System.Random(seed);
        decor = new System.Random(seed ^ 0x5EED);
        bool ring = info.puzzle == "lever";
        maze = ring ? Maze.GenerateRing(info.size) : Maze.Generate(info.size, seed);
        var distances = maze.Distances(Vector2Int.zero);
        Cells = new List<Vector2Int>(distances.Keys);
        Cells.Sort((a, b) => distances[a].CompareTo(distances[b]));

        wallMat = Shapes.Mat(Color.Lerp(Shapes.Hex(info.wall), Color.white, 0.4f), 1f, 0f, "Wall");
        BuildRooms();

        reserved.Add(Vector2Int.zero);
        if (ring) PlaceRingObjects(seed);
        else PlaceMazeObjects(seed);
        PlacePickups(shift);
        if (!ring) for (int i = 0; i < info.size; i++) AddLocker();
        if (!ring) AddCabins();
        if (game.FuseNight) PlaceFuseNight(new System.Random(seed ^ 0xF05E));
        Decorate();

        var start = ring ? maze.Ring[maze.Ring.Count - 5] : Cells[Cells.Count * 2 / 3];
        monster = MonsterFactory.Build(info.monster, transform);
        monster.Begin(game, this, start, info.chaseSpeed + 0.3f * shift / ShiftData.LastShift, ring ? 5f : 8f);
        nextChange = Time.time + 6f;
    }

    void BuildRooms()
    {
        var floor = Shapes.Mat(Color.white, 1f, 0f, "Floor");
        var ceiling = Shapes.Mat(new Color(0.8f, 0.8f, 0.8f), 1f, 0f, "Ceiling");
        foreach (var c in Cells)
        {
            Vector3 p = Center(c);
            var ground = Shapes.Slab(transform, p + Vector3.down * 0.1f, new Vector3(CellSize, 0.2f, CellSize), floor);
            ground.transform.localRotation = Quaternion.Euler(0f, 90f * decor.Next(4), 0f);
            var roof = Shapes.Slab(transform, p + Vector3.up * (Height + 0.1f), new Vector3(CellSize, 0.2f, CellSize), ceiling);
            roof.transform.localRotation = Quaternion.Euler(0f, 90f * decor.Next(4), 0f);
            foreach (var d in Maze.Dirs) if (maze.HasWall(c, d)) AddWall(c, d);
            if (rng.NextDouble() < 0.38) AddLamp(p);
        }
    }

    /// <summary>Fills the corridors with booths, benches, pipes, cables, posters and rubble.</summary>
    void Decorate()
    {
        var poster = Shapes.Mat(new Color(0.8f, 0.8f, 0.8f), 0.15f, 0f, "Poster");
        foreach (var c in Cells)
        {
            Vector3 p = Center(c);
            bool free = !reserved.Contains(c), furnished = !free;
            foreach (var d in Maze.Dirs)
            {
                if (!maze.HasWall(c, d) || !walls.TryGetValue(Key(c, d), out var wall)) continue;
                // Things on the wall belong to it, because some walls disappear during a shift.
                Vector3 face = p + Dir3(d) * (CellSize / 2f - 0.125f);
                var turn = Quaternion.LookRotation(-Dir3(d));
                if (!furnished && decor.NextDouble() < 0.24)
                {
                    furnished = true;
                    double pick = decor.NextDouble();
                    if (pick < 0.38) Furniture("Booth", face, turn, new Vector3(2f, 2.5f, 0.8f), c);
                    else if (pick < 0.76) Furniture("Bench", face, turn, new Vector3(1.9f, 0.9f, 0.6f), c);
                    else Hang("Shutter", wall, face, turn);
                    if (pick < 0.76) continue;
                }
                else if (free && decor.NextDouble() < 0.42)
                {
                    int count = 1 + decor.Next(2);
                    for (int i = 0; i < count; i++)
                        Poster(poster, wall, face + turn * new Vector3((count == 1 ? 0f : i * 1.5f - 0.75f) + Offset(decor) * 0.35f, 1.62f + Offset(decor) * 0.16f, 0.008f), turn);
                }
                else if (free && decor.NextDouble() < 0.10) Hang("Clock", wall, face, turn);
                if (free && decor.NextDouble() < 0.34) Hang("Pipes", wall, face, turn);
            }
            if (decor.NextDouble() < 0.24) Shapes.Prop("Cables", transform, p, Quaternion.Euler(0f, 90f * decor.Next(4), 0f));
            if (decor.NextDouble() < 0.36) Shapes.Prop("Debris", transform, p + new Vector3(Offset(decor), 0f, Offset(decor)), Quaternion.Euler(0f, decor.Next(360), 0f));
            if (free && decor.NextDouble() < 0.07) Shapes.Prop("Chair", transform, p + new Vector3(Offset(decor), 0f, Offset(decor)), Quaternion.Euler(0f, decor.Next(360), 0f));
        }
    }

    void Furniture(string label, Vector3 position, Quaternion rotation, Vector3 size, Vector2Int cell)
    {
        var box = Shapes.Prop(label, transform, position, rotation).AddComponent<BoxCollider>();
        box.size = size;
        box.center = new Vector3(0f, size.y / 2f, size.z / 2f);
        reserved.Add(cell); // keeps the wall behind it in place
    }

    static void Hang(string label, GameObject wall, Vector3 position, Quaternion rotation) =>
        Shapes.Prop(label, wall.transform.parent, position, rotation).transform.SetParent(wall.transform, true);

    void Poster(Material mat, GameObject wall, Vector3 position, Quaternion rotation)
    {
        var go = Shapes.Prop("Poster" + decor.Next(4), wall.transform.parent, position, rotation * Quaternion.Euler(0f, 0f, Offset(decor) * 6f));
        go.GetComponentInChildren<Renderer>().sharedMaterial = mat;
        go.transform.SetParent(wall.transform, true);
    }

    static float Offset(System.Random random) => (float)random.NextDouble() * 2f - 1f;

    static (Vector2Int, Vector2Int) Key(Vector2Int c, Vector2Int d) =>
        d == Vector2Int.left || d == Vector2Int.down ? (c + d, -d) : (c, d);

    void AddWall(Vector2Int c, Vector2Int d)
    {
        var key = Key(c, d);
        if (walls.ContainsKey(key)) return;
        var scale = d.x != 0 ? new Vector3(0.25f, Height, CellSize + 0.25f) : new Vector3(CellSize + 0.25f, Height, 0.25f);
        // An unscaled parent, so that posters and pipes can hang on it.
        var wall = new GameObject("Wall");
        wall.transform.SetParent(transform, false);
        wall.transform.localPosition = Center(c) + Dir3(d) * CellSize / 2f;
        Shapes.Slab(wall.transform, Vector3.up * Height / 2f, scale, wallMat, decor.Next(4));
        walls[key] = wall;
    }

    void AddLamp(Vector3 p)
    {
        Color color = Shapes.Hex(info.light);
        Shapes.Prop("Lamp", transform, p + Vector3.up * Height, Quaternion.identity);
        var tube = Shapes.Part(PrimitiveType.Cylinder, transform, p + Vector3.up * (Height - 0.105f), new Vector3(0.05f, 0.62f, 0.05f), Shapes.Mat(color, 0.5f, 2.4f), false, new Vector3(0f, 0f, 90f));
        var light = new GameObject("Lamp").AddComponent<Light>();
        light.transform.SetParent(transform, false);
        light.transform.position = p + Vector3.up * (Height - 0.35f);
        light.type = LightType.Point;
        light.color = color;
        light.range = 7f;
        light.intensity = 6f;
        lamps.Add((light, tube.GetComponent<Renderer>(), light.intensity, rng.NextDouble() < 0.4));
    }

    Vector2Int TakeCell(int from, int to)
    {
        for (int tries = 0; tries < 200; tries++)
        {
            var c = Cells[rng.Next(from, to)];
            // Without a wall behind it, an object would block a passage.
            if (Free(c) && reserved.Add(c)) return c;
        }
        foreach (var c in Cells) if (Free(c) && reserved.Add(c)) return c;
        throw new System.InvalidOperationException("There is no empty cell");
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
        Shapes.Prop("Terminal", t.transform, Vector3.zero, Quaternion.identity);
        Solid(t.gameObject, new Vector3(0.95f, 1.8f, 0.6f), 0f);
        t.screen = Shapes.Part(PrimitiveType.Cube, t.transform, new Vector3(0f, 1.43f, 0.165f), new Vector3(0.64f, 0.50f, 0.02f), Shapes.Mat(Color.black, 0.8f)).GetComponent<Renderer>();
        t.SetScreen(corrupt ? Color.red : new Color(1f, 0.65f, 0.1f));
        terminals.Add(t);
    }

    static void Solid(GameObject item, Vector3 size, float z)
    {
        var box = item.AddComponent<BoxCollider>();
        box.size = size;
        box.center = new Vector3(0f, size.y / 2f, z);
    }

    void AddExit(Vector2Int c)
    {
        exit = Stand<ExitDoor>("Exit", c);
        exit.director = game;
        Shapes.Prop("Door", exit.transform, Vector3.zero, Quaternion.identity);
        Solid(exit.gameObject, new Vector3(1.6f, 2.4f, 0.3f), -0.22f);
        exit.lamp = Shapes.Part(PrimitiveType.Cube, exit.transform, new Vector3(0f, 2.53f, -0.125f), new Vector3(0.84f, 0.19f, 0.03f), Shapes.Mat(Color.red, 0.5f, 2f)).GetComponent<Renderer>();
    }

    void PlacePickups(int shift)
    {
        int season = ShiftData.SeasonIndex(shift);
        if ((game.save.caps & (1 << season)) == 0) AddPickup(false, season);
        if ((game.save.tapes & (1 << layerIndex)) == 0) AddPickup(true, layerIndex);
        int week = ShiftData.ArchiveWeek(shift);
        if (week > 0) AddArchive(week);
    }

    /// <summary>A folder with one secret file. It lies there again until the shift is over, but it counts once.</summary>
    void AddArchive(int week)
    {
        var c = TakeCell(Cells.Count / 2, Cells.Count);
        var item = new GameObject("Archive").AddComponent<Pickup>();
        item.cell = c;
        item.isArchive = true;
        item.index = week;
        item.transform.SetParent(transform, false);
        item.transform.position = Center(c) + Vector3.up * 0.9f;
        var trigger = item.gameObject.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.radius = 0.4f;
        var paper = Shapes.Mat(new Color(0.62f, 0.50f, 0.30f), 0.2f, 0.5f);
        for (int i = 0; i < 3; i++)
            Shapes.Part(PrimitiveType.Cube, item.transform, new Vector3(i * 0.012f, i * 0.008f, i * 0.018f), new Vector3(0.26f, 0.36f, 0.008f), i == 1 ? Shapes.Mat(new Color(0.85f, 0.82f, 0.74f), 0.1f, 0.4f) : paper, false, new Vector3(0f, 0f, i * 3f));
        pickups.Add(item);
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
        var locker = Stand<HideSpot>("Locker", c);
        hideSpots.Add(locker);
        Shapes.Prop("Locker", locker.transform, Vector3.zero, Quaternion.identity);
        var box = locker.gameObject.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 1.05f, 0f);
        box.size = new Vector3(0.95f, 2.1f, 0.7f);
    }

    /// <summary>Two ticket cabins on the way to the exit, where there is nowhere else to go.</summary>
    void AddCabins()
    {
        var route = maze.Path(Vector2Int.zero, Cells[Cells.Count - 1]);
        foreach (float part in new[] { 0.35f, 0.7f })
        {
            int middle = Mathf.RoundToInt(route.Count * part);
            for (int step = 0; step < route.Count; step++)
            {
                int at = middle + (step % 2 == 0 ? step / 2 : -(step + 1) / 2);
                if (at < 0 || at >= route.Count || !Free(route[at])) continue;
                reserved.Add(route[at]);
                var cabin = Stand<HideSpot>("Cabin", route[at]);
                cabin.cabin = true;
                Shapes.Prop("HideBooth", cabin.transform, Vector3.zero, Quaternion.identity);
                Solid(cabin.gameObject, new Vector3(1.35f, 2.3f, 0.88f), 0f);
                hideSpots.Add(cabin);
                break;
            }
        }
    }

    /// <summary>An unused cell with a wall to stand something against.</summary>
    bool Free(Vector2Int c)
    {
        if (reserved.Contains(c)) return false;
        foreach (var d in Maze.Dirs) if (maze.HasWall(c, d)) return true;
        return false;
    }

    Vector2Int TakeWallCell(System.Random random, int from)
    {
        var free = Cells.FindAll(c => Cells.IndexOf(c) >= from && Free(c));
        if (free.Count == 0) throw new System.InvalidOperationException("There is no cell with a wall");
        var pick = free[random.Next(free.Count)];
        reserved.Add(pick);
        return pick;
    }

    /// <summary>Night 2: the dead panel, three fuses and what is left of the rides.</summary>
    void PlaceFuseNight(System.Random random)
    {
        fuseBox = Stand<FuseBoxPuzzle>("Panel", TakeWallCell(random, Cells.Count / 3));
        fuseBox.Build();
        Solid(fuseBox.gameObject, new Vector3(1f, 2f, 0.24f), -0.30f);

        AddFuse(random, "Booth", new Vector3(1.9f, 2.4f, 0.55f), new Vector3(-0.1f, 1.11f, 0.70f));
        AddFuse(random, "Bench", new Vector3(1.9f, 0.42f, 0.55f), new Vector3(-0.22f, 0.50f, 0.40f));
        AddFuse(random, "GuardDesk", new Vector3(1.7f, 0.76f, 0.7f), new Vector3(0.38f, 0.82f, 0.50f));

        for (int i = 0; i < 6; i++)
        {
            bool car = i % 2 == 0;
            var c = TakeWallCell(random, 1);
            foreach (var d in Maze.Dirs)
            {
                if (!maze.HasWall(c, d)) continue;
                var ride = Shapes.Prop(car ? "RideCar" : "RideHorse", transform, Center(c) + Dir3(d) * (car ? 1.2f : 1.35f), Quaternion.LookRotation(-Dir3(d)) * Quaternion.Euler(0f, random.Next(-9, 10) + 180f * random.Next(2), 0f));
                var box = ride.AddComponent<BoxCollider>();
                box.size = car ? new Vector3(1.7f, 0.9f, 1f) : new Vector3(1.1f, 1.8f, 0.4f);
                box.center = Vector3.up * box.size.y / 2f;
                // One bulb of the ride still burns.
                var bulb = new GameObject("Bulb").AddComponent<Light>();
                bulb.transform.SetParent(transform, false);
                bulb.transform.position = Center(c) + Dir3(d) * 0.55f + Vector3.up * 2.1f;
                bulb.color = car ? new Color(1f, 0.80f, 0.55f) : new Color(1f, 0.72f, 0.35f);
                bulb.range = 4f;
                bulb.intensity = car ? 4.5f : 2.2f;
                break;
            }
        }
    }

    /// <summary>A piece of furniture with a fuse on it. The local point is measured from the wall.</summary>
    void AddFuse(System.Random random, string furniture, Vector3 size, Vector3 point)
    {
        var fuse = Stand<FuseItem>("Fuse", TakeWallCell(random, 2));
        Vector3 wall = fuse.transform.position - fuse.transform.forward * 0.42f;
        Furniture(furniture, wall, fuse.transform.rotation, size, fuse.cell);
        fuse.transform.position = wall + fuse.transform.rotation * point;
        FuseItem.Model(fuse.transform, Vector3.zero, Quaternion.Euler(0f, random.Next(-25, 25), 0f), 1.1f);
        var trigger = fuse.gameObject.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.radius = 0.28f;
        var glow = new GameObject("Glow").AddComponent<Light>();
        glow.transform.SetParent(fuse.transform, false);
        glow.transform.localPosition = new Vector3(0f, 0.12f, 0.12f);
        glow.color = new Color(1f, 0.62f, 0.2f);
        glow.range = 1.8f;
        glow.intensity = 0.45f;
        fuseBox.fuses.Add(fuse);
    }

    void Update()
    {
        // The lamps of night 2 barely burn until the panel has power.
        float power = fuseBox == null || fuseBox.Powered ? 1f : 0.55f;
        foreach (var lamp in lamps)
        {
            bool on = !lamp.broken || Mathf.PerlinNoise(Time.time * 6f, lamp.light.transform.position.x + lamp.light.transform.position.z * 3f) > 0.42f;
            float dim = (game.shift.isBeingChased ? 0.55f : 1f) * power;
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
            game.Message("You stepped into the ink!");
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
