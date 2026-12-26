using System.Collections.Generic;
using UnityEngine;

/// <summary>Grid maze without any scene objects. Used by the level, the monsters and the tests.</summary>
public class Maze
{
    public static readonly Vector2Int[] Dirs = { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down };

    public readonly int Size;
    public List<Vector2Int> Ring { get; private set; }
    readonly bool[,] east, north; // true = wall

    Maze(int size)
    {
        Size = size;
        east = new bool[size, size];
        north = new bool[size, size];
        for (int x = 0; x < size; x++)
            for (int y = 0; y < size; y++) east[x, y] = north[x, y] = true;
    }

    public static Maze Generate(int size, int seed, float loopChance = 0.18f)
    {
        var maze = new Maze(size);
        var rng = new System.Random(seed);
        var seen = new HashSet<Vector2Int> { Vector2Int.zero };
        var stack = new Stack<Vector2Int>();
        stack.Push(Vector2Int.zero);
        while (stack.Count > 0)
        {
            var cell = stack.Peek();
            var free = new List<Vector2Int>();
            foreach (var d in Dirs)
                if (maze.Inside(cell + d) && !seen.Contains(cell + d)) free.Add(d);
            if (free.Count == 0) { stack.Pop(); continue; }
            var dir = free[rng.Next(free.Count)];
            maze.SetWall(cell, dir, false);
            seen.Add(cell + dir);
            stack.Push(cell + dir);
        }
        // Loops give the player escape routes.
        for (int x = 0; x < size; x++)
            for (int y = 0; y < size; y++)
                for (int d = 0; d < 2; d++)
                    if (rng.NextDouble() < loopChance) maze.SetWall(new Vector2Int(x, y), Dirs[d], false);
        return maze;
    }

    public static Maze GenerateRing(int size)
    {
        var maze = new Maze(size) { Ring = new List<Vector2Int>() };
        var cell = Vector2Int.zero;
        foreach (var d in Dirs)
            for (int i = 0; i < size - 1; i++)
            {
                maze.Ring.Add(cell);
                maze.SetWall(cell, d, false);
                cell += d;
            }
        return maze;
    }

    public bool Inside(Vector2Int c) => c.x >= 0 && c.y >= 0 && c.x < Size && c.y < Size;

    public bool HasWall(Vector2Int c, Vector2Int dir)
    {
        if (!Inside(c) || !Inside(c + dir)) return true;
        if (dir == Vector2Int.right) return east[c.x, c.y];
        if (dir == Vector2Int.up) return north[c.x, c.y];
        return dir == Vector2Int.left ? east[c.x - 1, c.y] : north[c.x, c.y - 1];
    }

    public void SetWall(Vector2Int c, Vector2Int dir, bool wall)
    {
        if (!Inside(c) || !Inside(c + dir)) return;
        if (dir == Vector2Int.right) east[c.x, c.y] = wall;
        else if (dir == Vector2Int.up) north[c.x, c.y] = wall;
        else if (dir == Vector2Int.left) east[c.x - 1, c.y] = wall;
        else north[c.x, c.y - 1] = wall;
    }

    /// <summary>Steps from the start cell to every reachable cell.</summary>
    public Dictionary<Vector2Int, int> Distances(Vector2Int from)
    {
        var dist = new Dictionary<Vector2Int, int> { [from] = 0 };
        var queue = new Queue<Vector2Int>();
        queue.Enqueue(from);
        while (queue.Count > 0)
        {
            var c = queue.Dequeue();
            foreach (var d in Dirs)
                if (!HasWall(c, d) && !dist.ContainsKey(c + d)) { dist[c + d] = dist[c] + 1; queue.Enqueue(c + d); }
        }
        return dist;
    }

    /// <summary>Shortest path without the start cell. Empty when there is none.</summary>
    public List<Vector2Int> Path(Vector2Int from, Vector2Int to)
    {
        var path = new List<Vector2Int>();
        var dist = Distances(to);
        if (!dist.ContainsKey(from)) return path;
        var c = from;
        while (c != to)
        {
            foreach (var d in Dirs)
                if (!HasWall(c, d) && dist[c + d] == dist[c] - 1) { c += d; break; }
            path.Add(c);
        }
        return path;
    }

    /// <summary>Adds a wall only if every cell stays reachable.</summary>
    public bool TryClose(Vector2Int c, Vector2Int dir)
    {
        if (HasWall(c, dir)) return false;
        int before = Distances(c).Count;
        SetWall(c, dir, true);
        if (Distances(c).Count == before) return true;
        SetWall(c, dir, false);
        return false;
    }
}
