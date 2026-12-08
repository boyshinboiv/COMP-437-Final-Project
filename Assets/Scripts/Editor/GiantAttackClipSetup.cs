using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

internal static class GiantAttackClipSetup
{
    private const string Folder = "Assets/Characters/BigSkeleton/Animations/";
    private const string Layer = "Boss Attacks";
    private static readonly string[] Moves = {
        "SlamLeft", "SlamRight", "StompLeft", "StompRight", "KneelingSlamLeft", "KneelingSlamRight"
    };

    [InitializeOnLoadMethod]
    private static void Schedule() => EditorApplication.delayCall += Install;

    [MenuItem("Tools/Skeleton/Set Up Editable Boss Attacks")]
    private static void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Folder + "GiantSkeletonBoss.controller");
        if (controller == null) return;
        if (!controller.layers.Any(l => l.name == Layer)) controller.AddLayer(Layer);
        var machine = controller.layers.First(l => l.name == Layer).stateMachine;
        // An empty default state keeps events silent until the boss selects an attack.
        if (!machine.states.Any(s => s.state.name == "Ready"))
            machine.defaultState = machine.AddState("Ready");
        GameObject root = null;
        try
        {
            foreach (string move in Moves)
            {
                string path = Folder + move + ".anim";
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                if (clip == null)
                {
                    if (root == null) root = PrefabUtility.LoadPrefabContents("Assets/Prefabs/GiantSkeletonBoss.prefab");
                    var idle = AssetDatabase.LoadAllAssetsAtPath(Folder + "Rig_Medium_General.fbx")
                        .OfType<AnimationClip>().First(c => c.name == "Idle_A");
                    clip = MakeClip(root.GetComponentInChildren<Animator>(), idle, move);
                    AssetDatabase.CreateAsset(clip, path);
                }
                var state = machine.states.Select(s => s.state).FirstOrDefault(s => s.name == move);
                if (state != null && state.motion == clip) continue;
                if (state == null) state = machine.AddState(move);
                state.writeDefaultValues = false;
                state.motion = clip;
                EditorUtility.SetDirty(state);
                EditorUtility.SetDirty(machine);
                EditorUtility.SetDirty(controller);
            }
            if (EditorUtility.IsDirty(controller)) AssetDatabase.SaveAssets();
        }
        finally { if (root != null) PrefabUtility.UnloadPrefabContents(root); }
    }

    private static AnimationClip MakeClip(Animator animator, AnimationClip idle, string move)
    {
        Transform rig = animator.transform;
        var bones = rig.GetComponentsInChildren<Transform>();
        Transform Bone(string name) => bones.First(t => t.name == name);
        bool left = move.EndsWith("Left"), stomp = move.StartsWith("Stomp"), kneeling = move.StartsWith("Kneeling");
        string side = left ? ".l" : ".r";
        Transform upper = Bone((stomp ? "upperleg" : "upperarm") + side);
        Transform lower = Bone((stomp ? "lowerleg" : "lowerarm") + side);
        Transform tip = Bone((stomp ? "foot" : "hand") + side);
        Transform hips = Bone("hips"), spine = Bone("spine");
        var animated = new List<Transform> { spine, upper, lower };
        var legs = new[] { Bone("upperleg.l"), Bone("lowerleg.l"), Bone("foot.l"),
                           Bone("upperleg.r"), Bone("lowerleg.r"), Bone("foot.r") };
        if (!stomp && !kneeling) animated.AddRange(new[] { legs[0], legs[1], legs[3], legs[4] });
        int[] frames = { 0, 42, 56, 129, 153 };
        var positions = new Vector3[frames.Length];
        var keys = animated.ToDictionary(b => b, b => new Quaternion[frames.Length]);

        for (int k = 0; k < frames.Length; k++)
        {
            idle.SampleAnimation(animator.gameObject, 0f);
            if (kneeling) hips.position += Vector3.up * (rig.position.y + 0.7f - hips.position.y);
            Vector3 pole = stomp ? rig.forward : rig.right * (left ? -1 : 1);
            if (k == 1)
            {
                Vector3 high = stomp ? tip.position + Vector3.up * 1.35f + rig.forward * 0.65f :
                    upper.position + Vector3.up * 3f + rig.forward * 0.4f;
                Reach(upper, lower, tip, high, pole, 1f);
            }
            if (k == 2 || k == 3)
            {
                Vector3 target = rig.position + rig.forward * (stomp ? 1.9f : 2.5f)
                    + rig.right * (left ? -0.5f : 0.5f) + Vector3.up * 0.38f;
                if (!stomp)
                {
                    var leftFoot = legs[2].position;
                    var rightFoot = legs[5].position;
                    spine.rotation = Quaternion.AngleAxis(54f, rig.right) * spine.rotation;
                    float length = Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, tip.position);
                    float horizontal = Vector3.ProjectOnPlane(target - upper.position, Vector3.up).magnitude;
                    float reachHeight = Mathf.Sqrt(Mathf.Max(0f, length * length - horizontal * horizontal));
                    hips.position -= Vector3.up * Mathf.Max(0f, upper.position.y - target.y - reachHeight);
                    if (!kneeling)
                    {
                        Reach(legs[0], legs[1], legs[2], leftFoot, rig.forward, 1f);
                        Reach(legs[3], legs[4], legs[5], rightFoot, rig.forward, 1f);
                    }
                }
                Reach(upper, lower, tip, target, pole, 1f);
            }
            positions[k] = hips.localPosition;
            foreach (var joint in animated) keys[joint][k] = joint.localRotation;
        }
        var clip = new AnimationClip { name = move, frameRate = 60f };
        foreach (var joint in animated) KnightCombatClipSetup.SetRotations(clip, rig, joint, frames, keys[joint]);
        string path = AnimationUtility.CalculateTransformPath(hips, rig);
        for (int axis = 0; axis < 3; axis++)
        {
            var curve = new AnimationCurve();
            for (int k = 0; k < frames.Length; k++)
                curve.AddKey(new Keyframe(frames[k] / 60f, positions[k][axis], 0f, 0f));
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform),
                "m_LocalPosition." + "xyz"[axis]), curve);
        }
        clip.EnsureQuaternionContinuity();
        AnimationUtility.SetAnimationEvents(clip, new[] {
            new AnimationEvent { time = 56f / 60f, functionName = "BossImpact" },
            new AnimationEvent { time = 129f / 60f, functionName = "BossRecover" }
        });
        return clip;
    }
    private static void Reach(Transform upper, Transform lower, Transform end, Vector3 goal, Vector3 pole, float weight)
    {
        Vector3 axis = (goal - upper.position).normalized;
        float a = Vector3.Distance(upper.position, lower.position), b = Vector3.Distance(lower.position, end.position);
        float d = Mathf.Clamp(Vector3.Distance(goal, upper.position), Mathf.Abs(a - b) + 0.001f, a + b - 0.001f);
        float along = (a * a + d * d - b * b) / (2f * d);
        Vector3 bend = Vector3.ProjectOnPlane(pole, axis).normalized;
        Vector3 elbow = upper.position + axis * along + bend * Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
        Aim(upper, lower, elbow, weight);
        Aim(lower, end, goal, weight);
    }

    private static void Aim(Transform joint, Transform child, Vector3 point, float weight)
    {
        var delta = Quaternion.FromToRotation(child.position - joint.position, point - joint.position);
        joint.rotation = Quaternion.Slerp(Quaternion.identity, delta, weight) * joint.rotation;
    }

}
