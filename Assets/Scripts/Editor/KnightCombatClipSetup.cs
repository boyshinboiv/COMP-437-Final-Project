using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// Install native clips once on import. Existing clips retain all edits made in the Animation window.
internal static class KnightCombatClipSetup
{
    private const string Folder = "Assets/Characters/Knight/Animations/";
    private const string Player = "Assets/Prefabs/Player/KnightPlayer.prefab";

    [InitializeOnLoadMethod]
    private static void ScheduleSetup() => EditorApplication.delayCall += Install;

    [MenuItem("Tools/Knight/Set Up Editable Combat Clips")]
    private static void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Folder + "Knight.controller");
        if (controller == null) return;
        if (controller.layers.Any(l => l.name == "Sword Arm") &&
            controller.layers.Any(l => l.name == "Shield Arm")) return;

        var root = PrefabUtility.LoadPrefabContents(Player);
        try
        {
            var rig = root.GetComponentInChildren<Animator>();
            var idle = AssetDatabase.LoadAllAssetsAtPath(Folder + "Rig_Medium_General.fbx")
                .OfType<AnimationClip>().First(c => c.name == "Idle_A");
            var swing = GetClip(rig, idle, true);
            var block = GetClip(rig, idle, false);
            if (!controller.parameters.Any(p => p.name == "SwingProgress"))
                controller.AddParameter("SwingProgress", AnimatorControllerParameterType.Float);
            AddLayer(controller, "Sword Arm", swing, true);
            AddLayer(controller, "Shield Arm", block, false);
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void AddLayer(AnimatorController controller, string name, AnimationClip clip, bool timed)
    {
        if (controller.layers.Any(l => l.name == name)) return;
        controller.AddLayer(name);
        var machine = controller.layers.Last().stateMachine;
        var state = machine.AddState(clip.name);
        state.motion = clip;
        state.writeDefaultValues = false;
        if (timed)
        {
            state.timeParameter = "SwingProgress";
            state.timeParameterActive = true;
        }
        machine.defaultState = state;
        EditorUtility.SetDirty(state);
        EditorUtility.SetDirty(machine);
    }

    private static AnimationClip GetClip(Animator rig, AnimationClip idle, bool sword)
    {
        string name = sword ? "SwordSwing" : "ShieldBlock";
        string path = Folder + name + ".anim";
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip != null) return clip;

        var weapon = rig.GetComponentsInChildren<Transform>(true)
            .First(t => t.name == (sword ? "sword_1handed" : "shield_badge"));
        var ancestors = weapon.GetComponentsInParent<Transform>(true);
        var upper = ancestors.First(t => t.name.StartsWith("upperarm.", StringComparison.Ordinal));
        var lower = ancestors.First(t => t.name.StartsWith("lowerarm.", StringComparison.Ordinal));
        var wrist = ancestors.First(t => t.name.StartsWith("wrist.", StringComparison.Ordinal));
        int[] frames = sword ? new[] { 0, 5, 12, 19, 27 } : new[] { 0 };
        var upperKeys = new Quaternion[frames.Length];
        var lowerKeys = new Quaternion[frames.Length];

        for (int i = 0; i < frames.Length; i++)
        {
            idle.SampleAnimation(rig.gameObject, 0f);
            if (sword && i > 0 && i < frames.Length - 1)
            {
                float progress = frames[i] / 27f;
                float sweep = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 0.68f, progress));
                var reach = Quaternion.Euler(0f, Mathf.Lerp(78f, -52f, sweep), 0f) * Vector3.forward;
                Aim(upper, lower, rig.transform.TransformDirection(reach + Vector3.up * 0.15f));
                Aim(lower, wrist, rig.transform.TransformDirection(reach));
            }
            else if (!sword)
            {
                Aim(upper, lower, rig.transform.TransformDirection(new Vector3(-0.35f, -0.3f, 1f)));
                Aim(lower, wrist, rig.transform.TransformDirection(new Vector3(0.7f, 0.65f, 0.55f)));
            }
            upperKeys[i] = upper.localRotation;
            lowerKeys[i] = lower.localRotation;
        }
        clip = new AnimationClip { name = name, frameRate = 60f };
        SetRotations(clip, rig.transform, upper, frames, upperKeys);
        SetRotations(clip, rig.transform, lower, frames, lowerKeys);
        clip.EnsureQuaternionContinuity();
        AssetDatabase.CreateAsset(clip, path);
        return clip;
    }

    private static void Aim(Transform bone, Transform child, Vector3 desired)
    {
        Vector3 current = child.position - bone.position;
        if (current.sqrMagnitude > 0.000001f)
            bone.rotation = Quaternion.FromToRotation(current, desired) * bone.rotation;
    }

    internal static void SetRotations(AnimationClip clip, Transform root, Transform bone,
        int[] frames, Quaternion[] rotations)
    {
        string path = AnimationUtility.CalculateTransformPath(bone, root);
        for (int axis = 0; axis < 4; axis++)
        {
            var keys = new Keyframe[frames.Length];
            for (int i = 0; i < frames.Length; i++)
                keys[i] = new Keyframe(frames[i] / clip.frameRate, rotations[i][axis]);
            var binding = EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalRotation." + "xyzw"[axis]);
            AnimationUtility.SetEditorCurve(clip, binding, new AnimationCurve(keys));
        }
    }
}
