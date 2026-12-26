using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Creates the mascots from the rigged models in Resources/Mascots (sculpted by tools/blender/build_mascots.py).
/// The pivot is at ground contact and 1 unit is 1 metre.
/// </summary>
public static class MonsterFactory
{
    const int BusLength = 8;

    public static Monster Build(string kind, Transform parent)
    {
        var root = new GameObject(kind).transform;
        root.SetParent(parent, false);
        var m = root.gameObject.AddComponent<Monster>();
        m.kind = kind;
        var bones = Model(kind, root);

        var animator = root.GetComponentInChildren<Animator>();
        if (animator != null)
        {
            // The clips move the bones, so nothing may be put between them.
            m.head = bones["Head"];
            m.motion = new MascotAnimator(animator, kind == "Bubu" ? 1f : 1.2f);
            // The corridors are three metres high.
            if (kind == "Prototype") root.localScale = Vector3.one * 0.74f;
            return m;
        }
        m.head = Pivot(bones, "Head", root, root);
        m.jaw = Pivot(bones, "Jaw", m.head, root);
        m.tail = Pivot(bones, "Tail", root, root);
        if (bones.ContainsKey("LegL"))
        {
            string[] upper = { "LegL", "LegR", "ArmR", "ArmL" }, lower = { "ShinL", "ShinR", "ForeR", "ForeL" };
            m.limbs = new Transform[4];
            m.joints = new Transform[4];
            for (int i = 0; i < 4; i++)
            {
                m.limbs[i] = Pivot(bones, upper[i], root, root);
                m.joints[i] = Pivot(bones, lower[i], m.limbs[i], root);
            }
        }
        if (bones.ContainsKey("Neck0"))
        {
            var neck = new List<Transform>();
            while (bones.ContainsKey("Neck" + neck.Count)) neck.Add(Pivot(bones, "Neck" + neck.Count, root, root));
            m.neck = neck.ToArray();
            m.neckBase = neck[0].localPosition.y;
        }
        if (kind == "Ulat")
        {
            m.segments = new Transform[BusLength];
            for (int i = 0; i < BusLength; i++)
            {
                m.segments[i] = new GameObject("Segment").transform;
                m.segments[i].SetParent(parent, false);
                Model("UlatSegment", m.segments[i]);
            }
        }
        return m;
    }

    static Dictionary<string, Transform> Model(string label, Transform root)
    {
        var model = Object.Instantiate(Resources.Load<GameObject>("Mascots/" + label), root, false);
        var bones = new Dictionary<string, Transform>();
        foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            // The limbs move far from the resting pose, so fixed bounds would hide the mascot.
            skin.updateWhenOffscreen = true;
            foreach (var bone in skin.bones) bones[bone.name] = bone;
        }
        return bones;
    }

    /// <summary>
    /// Bones from Blender have arbitrary axes. Each one hangs from a pivot that is aligned with the mascot,
    /// so the animation code can use plain angles.
    /// </summary>
    static Transform Pivot(Dictionary<string, Transform> bones, string bone, Transform parent, Transform root)
    {
        if (!bones.TryGetValue(bone, out var target)) return null;
        var pivot = new GameObject(bone + " Pivot").transform;
        pivot.SetParent(parent, false);
        pivot.SetPositionAndRotation(target.position, root.rotation);
        target.SetParent(pivot, true);
        return pivot;
    }
}