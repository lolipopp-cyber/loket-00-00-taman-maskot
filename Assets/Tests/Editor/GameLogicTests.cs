using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class GameLogicTests
{
    static ShiftData Data => ShiftData.Parse(AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/layers.json").text);

    [Test]
    public void AllShiftsHaveAReachableMaze()
    {
        var data = Data;
        for (int shift = 1; shift <= 365; shift++)
        {
            var info = data.layers[ShiftData.LayerIndex(shift)];
            int seed = ShiftData.ShiftSeed(99, shift);
            bool ring = info.puzzle == "lever";
            var maze = ring ? Maze.GenerateRing(info.size) : Maze.Generate(info.size, seed);
            int expected = ring ? 4 * (info.size - 1) : info.size * info.size;
            Assert.AreEqual(expected, maze.Distances(Vector2Int.zero).Count, "Shift " + shift);
        }
    }

    [Test]
    public void ClosingWallsKeepsEverythingReachable()
    {
        var maze = Maze.Generate(9, 5);
        for (int x = 0; x < 9; x++)
            for (int y = 0; y < 9; y++)
                foreach (var d in Maze.Dirs) maze.TryClose(new Vector2Int(x, y), d);
        Assert.AreEqual(81, maze.Distances(Vector2Int.zero).Count);
    }

    [Test]
    public void EveryPuzzleAcceptsItsAnswerAndRejectsAWrongOne()
    {
        var data = Data;
        foreach (var kind in new[] { "clock", "tape", "mirror", "lever", "radio", "riddle", "mixed" })
            for (int seed = 0; seed < 200; seed++)
            {
                var p = Puzzle.Create(kind, seed, data);
                Assert.IsTrue(p.Check(p.answer), kind + " " + seed);
                Assert.IsFalse(p.Check("salah"), kind + " " + seed);
            }
    }

    [Test]
    public void SpeedrunVisitsEverySeasonAndLayer()
    {
        var seasons = new HashSet<int>();
        var layers = new HashSet<int>();
        int shift = 1, nights = 1;
        while (true)
        {
            seasons.Add(ShiftData.SeasonIndex(shift));
            layers.Add(ShiftData.LayerIndex(shift));
            if (shift == ShiftData.LastShift) break;
            shift = ShiftData.NextShift(shift, true);
            nights++;
        }
        Assert.AreEqual(12, seasons.Count);
        Assert.AreEqual(7, layers.Count);
        Assert.AreEqual(15, nights);
    }

    [Test]
    public void RajaEatsOneItemAtATime()
    {
        var save = new SaveData { caps = 0xFFF, tapes = 0x7F };
        Assert.IsTrue(save.HasAll);
        var rng = new System.Random(1);
        for (int left = 18; left >= 0; left--)
        {
            Assert.IsNotNull(save.EatRandomItem(rng));
            Assert.AreEqual(left, save.CapCount + save.TapeCount);
        }
        Assert.IsNull(save.EatRandomItem(rng));
    }

    [Test]
    public void NoiseStartsAChaseAndAdvancingResetsIt()
    {
        var go = new GameObject();
        var shift = go.AddComponent<SceneBootstrap>();
        shift.AddNoise(69f);
        Assert.IsFalse(shift.isBeingChased);
        shift.AddNoise(1f);
        Assert.IsTrue(shift.isBeingChased);
        shift.AdvanceShift();
        Assert.IsFalse(shift.isBeingChased);
        Assert.AreEqual(2, shift.currentShift);
        Object.DestroyImmediate(go);
    }
}
