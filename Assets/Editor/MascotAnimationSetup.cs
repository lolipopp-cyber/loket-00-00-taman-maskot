using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>Imports the four Blender actions of MascotEnemy.fbx and builds MascotAnimator.controller.</summary>
public class MascotAnimationSetup : AssetPostprocessor
{
    const string Model = "Assets/Models/MascotEnemy.fbx";
    public const string ControllerPath = "Assets/Animations/MascotAnimator.controller";
    const string MimicModel = "Assets/Models/MimicMascot.fbx", MimicController = "Assets/Animations/MimicAnimator.controller";
    static readonly string[] Clips = { MascotAnimator.Idle, MascotAnimator.Walk, MascotAnimator.Run, MascotAnimator.Jumpscare };
    static readonly string[] MimicClips = { MimicHunter.Idle, MimicHunter.Creep, MimicHunter.Reveal, MimicHunter.Terror, MimicHunter.Bite };
    static readonly string[] Once = { MascotAnimator.Jumpscare, MimicHunter.Reveal, MimicHunter.Bite };

    public override int GetPostprocessOrder() => 10; // after AssetImportRules, which switches animation off

    void OnPreprocessModel()
    {
        if (assetPath == Model || assetPath == MimicModel) ((ModelImporter)assetImporter).importAnimation = true;
    }

    void OnPreprocessAnimation()
    {
        if (assetPath != Model && assetPath != MimicModel) return;
        var importer = (ModelImporter)assetImporter;
        var takes = importer.defaultClipAnimations;
        foreach (var take in takes)
        {
            take.name = take.takeName.Substring(take.takeName.LastIndexOf('|') + 1);
            take.loopTime = !Once.Contains(take.name);
        }
        importer.clipAnimations = takes.Where(t => (assetPath == Model ? Clips : MimicClips).Contains(t.name)).ToArray();
    }

    /// <summary>The Mimic is driven by code, so its states need no transitions.</summary>
    public static AnimatorController BuildMimic()
    {
        Directory.CreateDirectory("Assets/Animations");
        AssetDatabase.ImportAsset(MimicModel, ImportAssetOptions.ForceUpdate);
        var clips = AssetDatabase.LoadAllAssetsAtPath(MimicModel).OfType<AnimationClip>().ToDictionary(c => c.name);
        AssetDatabase.DeleteAsset(MimicController);
        var controller = AnimatorController.CreateAnimatorControllerAtPath(MimicController);
        controller.AddParameter(new AnimatorControllerParameter { name = "Pace", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
        foreach (string label in MimicClips)
        {
            if (!clips.TryGetValue(label, out var clip)) throw new FileNotFoundException(label + " is missing in " + MimicModel);
            var state = controller.layers[0].stateMachine.AddState(label);
            state.motion = clip;
            if (label != MimicHunter.Terror) continue;
            state.speedParameter = "Pace";
            state.speedParameterActive = true;
        }
        EditorUtility.SetDirty(controller);
        return controller;
    }

    public static AnimatorController Build()
    {
        Directory.CreateDirectory("Assets/Animations");
        AssetDatabase.ImportAsset(Model, ImportAssetOptions.ForceUpdate);
        var clips = AssetDatabase.LoadAllAssetsAtPath(Model).OfType<AnimationClip>().ToDictionary(c => c.name);
        AssetDatabase.DeleteAsset(ControllerPath);
        var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
        controller.AddParameter("IsChasing", AnimatorControllerParameterType.Bool);
        controller.AddParameter("TriggerJumpscare", AnimatorControllerParameterType.Trigger);
        controller.AddParameter(new AnimatorControllerParameter { name = "Pace", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });

        var machine = controller.layers[0].stateMachine;
        AnimatorState State(string name, Vector3 at)
        {
            if (!clips.TryGetValue(name, out var clip)) throw new FileNotFoundException(name + " is missing in " + Model);
            var state = machine.AddState(name, at);
            state.motion = clip;
            return state;
        }
        var idle = State(MascotAnimator.Idle, new Vector3(300f, 0f));
        var walk = State(MascotAnimator.Walk, new Vector3(300f, 90f));
        var run = State(MascotAnimator.Run, new Vector3(300f, 180f));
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
