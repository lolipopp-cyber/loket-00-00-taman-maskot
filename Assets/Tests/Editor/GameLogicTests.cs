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
        for (int shift = 1; shift <= ShiftData.LastShift; shift += 3)
        {
            var info = data.Scaled(shift);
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
                Assert.IsFalse(p.Check("wrong"), kind + " " + seed);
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
        Assert.AreEqual(16, nights);
    }

    [Test]
    public void ThePrototypeEatsOneItemAtATime()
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
    public void TheCampaignBecomesHarderButNeverImpossible()
    {
        var data = Data;
        for (int layer = 0; layer < 7; layer++)
        {
            LayerInfo first = null, last = null;
            for (int shift = 1; shift <= ShiftData.LastShift; shift++)
            {
                if (ShiftData.LayerIndex(shift) != layer) continue;
                var info = data.Scaled(shift);
                first = first ?? info;
                Assert.Less(info.chaseSpeed + 0.3f, PlayerController.SprintSpeed + 0.01f, "Shift " + shift);
                if (last != null) Assert.GreaterOrEqual(info.chaseSpeed, last.chaseSpeed);
                last = info;
            }
            Assert.Greater(last.chaseSpeed, first.chaseSpeed);
            if (first.puzzle != "lever") Assert.Greater(last.terminals, first.terminals);
        }
    }

    [Test]
    public void EveryWeekHasItsOwnSecretFile()
    {
        var files = JsonUtility.FromJson<ArchiveFile>(AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/archives.json").text).files;
        Assert.AreEqual(ShiftData.Weeks, files.Length);
        Assert.AreEqual(files.Length, new HashSet<string>(files).Count);
        var weeks = new HashSet<int>();
        for (int shift = 1; shift <= ShiftData.LastShift; shift++) if (ShiftData.ArchiveWeek(shift) > 0) Assert.IsTrue(weeks.Add(ShiftData.ArchiveWeek(shift)));
        Assert.AreEqual(files.Length, weeks.Count);
    }

    [Test]
    public void ProgressSurvivesARestartAndABrokenFile()
    {
        SaveSystem.FileName = "test-progress.json";
        SaveSystem.Delete();
        try
        {
            SaveSystem.WriteCampaign(new SaveData { shift = 700, caps = 5 });
            SaveSystem.Story.step = 9;
            Assert.IsTrue(SaveSystem.AddArchive(3));
            Assert.IsFalse(SaveSystem.AddArchive(3));
            SaveSystem.Reload();
            Assert.AreEqual(700, SaveSystem.Current.campaign.shift);
            Assert.AreEqual(9, SaveSystem.Story.step);
            Assert.AreEqual(1, SaveSystem.Current.archives.Count);
            // A torn file falls back to the copy before it
            SaveSystem.Write();
            System.IO.File.WriteAllText(SaveSystem.FilePath, "{ broken");
            SaveSystem.Reload();
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
            Assert.AreEqual(700, SaveSystem.Current.campaign.shift);
        }
        finally { SaveSystem.Delete(); }
    }

    [Test]
    public void TheStoryVisitsFiveChaptersInOrder()
    {
        int chapter = 1;
        var seen = new HashSet<string>();
        for (int i = 0; i < StoryPlan.Steps.Length; i++)
        {
            var step = StoryPlan.Steps[i];
            Assert.IsTrue(step.chapter == chapter || step.chapter == chapter + 1, "Step " + i);
            chapter = step.chapter;
            for (int k = 0; k < step.count; k++) Assert.IsTrue(seen.Add(step.kind + " " + (step.first + k)), "Step " + i + " uses a thing twice");
            Assert.IsFalse(StoryPlan.Steps[StoryPlan.Checkpoint(i)].chase);
        }
        Assert.AreEqual(StoryPlan.Chapters.Length, chapter);
    }

    [Test]
    public void SubtitlesKeepEveryWord()
    {
        foreach (var line in JsonUtility.FromJson<VoiceScript>(AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/voice.json").text).lines)
        {
            var parts = VoiceDirector.Split(line.text);
            Assert.AreEqual(line.text, string.Join(" ", parts), line.id);
            foreach (string part in parts) Assert.Less(part.Length, 125, line.id);
            Assert.AreEqual(parts[0], VoiceDirector.At(parts, 0f));
            Assert.AreEqual(parts[parts.Length - 1], VoiceDirector.At(parts, 1f));
        }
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
