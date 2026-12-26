using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>Imports the five Blender actions of each story mascot and builds one animator controller for each.</summary>
public class MascotAnimationSetup : AssetPostprocessor
{
    /// <summary>Mascot name and model file.</summary>
    public static readonly Dictionary<string, string> Models = new Dictionary<string, string>
    {
        ["Bubu"] = "MascotEnemy", ["Mimic"] = "MimicMascot", ["Crawler"] = "MascotCrawler", ["Warden"] = "MascotWarden", ["Prototype"] = "MascotPrototype"
    };
    static readonly string[] Once = { MascotAnimator.Jumpscare, MascotAnimator.Reveal };

    static string PathOf(string kind) => "Assets/Models/" + Models[kind] + ".fbx";
    static bool Animated(string path) => Models.Keys.Any(k => PathOf(k) == path);

    public override uint GetVersion() => 2;
    public override int GetPostprocessOrder() => 10; // after AssetImportRules, which switches animation off

    void OnPreprocessModel()
    {
        if (Animated(assetPath)) ((ModelImporter)assetImporter).importAnimation = true;
    }

    void OnPreprocessAnimation()
    {
        if (!Animated(assetPath)) return;
        var importer = (ModelImporter)assetImporter;
        var takes = importer.defaultClipAnimations;
        foreach (var take in takes)
        {
            take.name = take.takeName.Substring(take.takeName.LastIndexOf('|') + 1);
            take.loopTime = !Once.Contains(take.name);
        }
        importer.clipAnimations = takes.Where(t => MascotAnimator.Clips.Contains(t.name)).ToArray();
    }

    /// <summary>The Mimic is driven by code and only uses the states. The others also use the transitions.</summary>
    public static AnimatorController Build(string kind)
    {
        Directory.CreateDirectory("Assets/Animations");
        string model = PathOf(kind), path = "Assets/Animations/" + kind + "Animator.controller";
        AssetDatabase.ImportAsset(model, ImportAssetOptions.ForceUpdate);
        var clips = AssetDatabase.LoadAllAssetsAtPath(model).OfType<AnimationClip>().ToDictionary(c => c.name);
        AssetDatabase.DeleteAsset(path);
        var controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
        controller.AddParameter("IsChasing", AnimatorControllerParameterType.Bool);
        controller.AddParameter("TriggerJumpscare", AnimatorControllerParameterType.Trigger);
        controller.AddParameter(new AnimatorControllerParameter { name = "Pace", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });

        var machine = controller.layers[0].stateMachine;
        AnimatorState State(string name, Vector3 at)
        {
            if (!clips.TryGetValue(name, out var clip)) throw new FileNotFoundException(name + " is missing in " + model);
            var state = machine.AddState(name, at);
            state.motion = clip;
            return state;
        }
        var idle = State(MascotAnimator.Idle, new Vector3(300f, 0f));
        var walk = State(MascotAnimator.Walk, new Vector3(300f, 90f));
        var run = State(MascotAnimator.Run, new Vector3(300f, 180f));
        var reveal = State(MascotAnimator.Reveal, new Vector3(600f, 180f));
        var jumpscare = State(MascotAnimator.Jumpscare, new Vector3(600f, 90f));
        machine.defaultState = idle;
        foreach (var state in new[] { walk, run })
        {
            state.speedParameter = "Pace";
            state.speedParameterActive = true;
        }

        AnimatorStateTransition Link(AnimatorState from, AnimatorState to, float seconds)
        {
            var link = from.AddTransition(to);
            link.hasExitTime = false;
            link.hasFixedDuration = true;
            link.duration = seconds;
            return link;
        }
        Link(idle, run, 0.15f).AddCondition(AnimatorConditionMode.If, 0f, "IsChasing");
        Link(idle, walk, 0.30f).AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
        Link(walk, run, 0.18f).AddCondition(AnimatorConditionMode.If, 0f, "IsChasing");
        Link(walk, idle, 0.35f).AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
        Link(run, walk, 0.45f).AddCondition(AnimatorConditionMode.IfNot, 0f, "IsChasing");
        // The reveal ends in the first pose of the chase. A lost trail leads back to the walk.
        Link(reveal, walk, 0.3f).AddCondition(AnimatorConditionMode.IfNot, 0f, "IsChasing");
        var hunt = Link(reveal, run, 0.12f);
        hunt.hasExitTime = true;
        hunt.exitTime = 0.94f;
        var attack = machine.AddAnyStateTransition(jumpscare);
        attack.hasExitTime = false;
        attack.hasFixedDuration = true;
        attack.duration = 0.04f;
        attack.canTransitionToSelf = false;
        attack.AddCondition(AnimatorConditionMode.If, 0f, "TriggerJumpscare");
        EditorUtility.SetDirty(controller);
        return controller;
    }
}
