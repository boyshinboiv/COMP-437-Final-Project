using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

internal static class SkeletonAttackClipSetup
{
    private const string Folder = "Assets/Characters/BigSkeleton/Animations/";
    private const string ClipPath = Folder + "OverheadSlam.anim";
    private const string Layer = "Overhead Attack";

    [InitializeOnLoadMethod]
    private static void Schedule() => EditorApplication.delayCall += Install;

    [MenuItem("Tools/Skeleton/Set Up Editable Attack")]
    private static void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Folder + "SkeletonEnemy.controller");
        if (controller == null) return;
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipPath);
        if (clip == null)
        {
            var root = PrefabUtility.LoadPrefabContents("Assets/Prefabs/SkeletonEnemy.prefab");
            try
            {
                var rig = root.GetComponentInChildren<Animator>();
                var idle = AssetDatabase.LoadAllAssetsAtPath(Folder + "Rig_Medium_General.fbx")
                    .OfType<AnimationClip>().First(c => c.name == "Idle_A");
                clip = new AnimationClip { name = "OverheadSlam", frameRate = 60f };
                AddArm(clip, rig, idle, "l", -1f);
                AddArm(clip, rig, idle, "r", 1f);
                clip.EnsureQuaternionContinuity();
                AnimationUtility.SetAnimationEvents(clip, new[] {
                    new AnimationEvent { time = 37f / 60f, functionName = "SlamImpact" }
                });
                AssetDatabase.CreateAsset(clip, ClipPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        if (!controller.layers.Any(l => l.name == Layer)) controller.AddLayer(Layer);
        var machine = controller.layers.First(l => l.name == Layer).stateMachine;
        var state = machine.states.Select(s => s.state).FirstOrDefault(s => s.name == "OverheadSlam");
        if (state != null && state.motion == clip) return;
        if (state == null) state = machine.AddState("OverheadSlam");
        state.motion = clip;
        state.writeDefaultValues = false;
        machine.defaultState = state;
        EditorUtility.SetDirty(state);
        EditorUtility.SetDirty(machine);
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
    }

    private static void AddArm(AnimationClip clip, Animator rig, AnimationClip idle, string side, float sign)
    {
        var joints = rig.GetComponentsInChildren<Transform>();
        var upper = joints.First(t => t.name == "upperarm." + side);
        var lower = joints.First(t => t.name == "lowerarm." + side);
        var wrist = joints.First(t => t.name == "wrist." + side);
        int[] frames = { 0, 13, 27, 37, 49, 69 };
        var upperKeys = new Quaternion[frames.Length];
        var lowerKeys = new Quaternion[frames.Length];
        for (int i = 0; i < frames.Length; i++)
        {
            idle.SampleAnimation(rig.gameObject, 0f);
            if (i > 0 && i < frames.Length - 1)
            {
                Vector3 reach = i < 3 ? Vector3.up : new Vector3(0f, -0.55f, 1f).normalized;
                Aim(upper, lower, rig.transform.TransformDirection(reach + Vector3.right * (sign * 0.12f)));
                Aim(lower, wrist, rig.transform.TransformDirection(reach + Vector3.forward * 0.38f - Vector3.right * (sign * 0.12f)));
            }
            upperKeys[i] = upper.localRotation;
            lowerKeys[i] = lower.localRotation;
        }
        KnightCombatClipSetup.SetRotations(clip, rig.transform, upper, frames, upperKeys);
        KnightCombatClipSetup.SetRotations(clip, rig.transform, lower, frames, lowerKeys);
    }

    private static void Aim(Transform joint, Transform child, Vector3 direction)
    {
        joint.rotation = Quaternion.FromToRotation(child.position - joint.position, direction) * joint.rotation;
    }
}
