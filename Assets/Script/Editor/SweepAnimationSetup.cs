using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Letakkan di Assets/Editor. Menu: Valtera > Animasi Menyapu > Pasang ke Animator Player.
///
/// Menambah ke Animator Controller Player: parameter Bool (default "IsSweeping"), state "Sweep",
/// dan dua transisi: Any State menuju Sweep saat parameter true, dan Sweep kembali ke state awal
/// saat false. Dua mode isi state:
///   - Satu klip untuk semua arah.
///   - 4 arah (bawah, atas, kiri, kanan): Blend Tree 2D Simple Directional memakai parameter Float
///     "SweepX" dan "SweepY" yang diisi PlayerSweep sesuai arah hadap Player.
/// Hanya menambah; state dan transisi lain di Animator tidak diubah.
/// </summary>
public class SweepAnimationSetup : EditorWindow
{
    [SerializeField] private AnimatorController controller;
    [SerializeField] private bool fourDirections = true;
    [SerializeField] private AnimationClip clip;
    [SerializeField] private AnimationClip clipDown, clipUp, clipLeft, clipRight;
    [SerializeField] private string parameterName = "IsSweeping";
    [SerializeField] private string dirXName = "SweepX";
    [SerializeField] private string dirYName = "SweepY";
    [SerializeField] private string stateName = "Sweep";

    [MenuItem("Valtera/Animasi Menyapu/Pasang ke Animator Player")]
    private static void Open()
    {
        SweepAnimationSetup window = GetWindow<SweepAnimationSetup>("Animasi Menyapu");
        window.minSize = new Vector2(440f, 380f);
        window.FillFromSelection();
        window.Show();
    }

    private void OnGUI()
    {
        EditorGUILayout.HelpBox(
            "1. Pilih Player di Hierarchy lalu klik 'Ambil dari objek terpilih' (atau seret Animator Controller-nya).\n" +
            "2. Pilih mode lalu seret klip animasi menyapu.\n" +
            "3. Klik Pasang. Nama parameter harus sama dengan yang ada di komponen PlayerSweep.",
            MessageType.Info);

        controller = (AnimatorController)EditorGUILayout.ObjectField(
            "Animator Controller Player", controller, typeof(AnimatorController), false);

        if (GUILayout.Button("Ambil dari objek terpilih (Player)"))
            FillFromSelection();

        EditorGUILayout.Space();

        fourDirections = EditorGUILayout.ToggleLeft("Animasi 4 arah (Blend Tree)", fourDirections);

        if (fourDirections)
        {
            EditorGUILayout.HelpBox(
                "Isi klip yang kamu punya; arah yang kosong dilewati. Arah hadap Player diambil dari " +
                "PlayerMovement (sama dengan animasi jalan).", MessageType.None);

            clipDown = ClipField("Klip menghadap bawah", clipDown);
            clipUp = ClipField("Klip menghadap atas", clipUp);
            clipLeft = ClipField("Klip menghadap kiri", clipLeft);
            clipRight = ClipField("Klip menghadap kanan", clipRight);

            dirXName = EditorGUILayout.TextField("Parameter arah X (Float)", dirXName);
            dirYName = EditorGUILayout.TextField("Parameter arah Y (Float)", dirYName);
        }
        else
        {
            clip = ClipField("Klip animasi menyapu", clip);
        }

        EditorGUILayout.Space();

        parameterName = EditorGUILayout.TextField("Nama parameter (Bool)", parameterName);
        stateName = EditorGUILayout.TextField("Nama state", stateName);

        EditorGUILayout.Space();

        using (new EditorGUI.DisabledScope(!CanApply()))
        {
            if (GUILayout.Button("Pasang", GUILayout.Height(32f)))
                Apply();
        }
    }

    private static AnimationClip ClipField(string label, AnimationClip value)
    {
        return (AnimationClip)EditorGUILayout.ObjectField(label, value, typeof(AnimationClip), false);
    }

    private bool CanApply()
    {
        if (controller == null || string.IsNullOrWhiteSpace(parameterName) || string.IsNullOrWhiteSpace(stateName))
            return false;

        if (!fourDirections)
            return clip != null;

        return (clipDown != null || clipUp != null || clipLeft != null || clipRight != null) &&
               !string.IsNullOrWhiteSpace(dirXName) && !string.IsNullOrWhiteSpace(dirYName);
    }

    private void FillFromSelection()
    {
        AnimatorController picked = Selection.activeObject as AnimatorController;

        if (picked == null && Selection.activeGameObject != null)
        {
            Animator animator = Selection.activeGameObject.GetComponentInChildren<Animator>();
            RuntimeAnimatorController runtime = animator != null ? animator.runtimeAnimatorController : null;

            AnimatorOverrideController overrideController = runtime as AnimatorOverrideController;

            if (overrideController != null)
                runtime = overrideController.runtimeAnimatorController;

            picked = runtime as AnimatorController;
        }

        if (picked != null)
            controller = picked;

        Repaint();
    }


    // =====================================
    // PASANG
    // =====================================

    private bool EnsureParameter(string name, AnimatorControllerParameterType type, out bool existed)
    {
        existed = false;

        foreach (AnimatorControllerParameter p in controller.parameters)
        {
            if (p.name != name)
                continue;

            if (p.type != type)
            {
                EditorUtility.DisplayDialog("Animasi Menyapu",
                    "Parameter '" + name + "' sudah ada tetapi bukan " + type + ". Pakai nama lain.", "OK");
                return false;
            }

            existed = true;
            return true;
        }

        controller.AddParameter(name, type);
        return true;
    }

    // Menyapu berulang selama tombol ditahan: klip harus loop.
    private static string MakeLoop(AnimationClip c)
    {
        if (c == null)
            return "";

        if (AssetDatabase.IsSubAsset(c))
            return "\n• Klip '" + c.name + "' berasal dari file model: aktifkan Loop Time sendiri di Import Settings";

        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(c);

        if (settings.loopTime)
            return "";

        Undo.RecordObject(c, "Loop klip menyapu");
        settings.loopTime = true;
        AnimationUtility.SetAnimationClipSettings(c, settings);
        EditorUtility.SetDirty(c);

        return "\n• Loop Time diaktifkan pada klip '" + c.name + "'";
    }

    private void Apply()
    {
        if (controller.layers.Length == 0)
        {
            EditorUtility.DisplayDialog("Animasi Menyapu", "Animator Controller ini tidak punya layar (layer).", "OK");
            return;
        }

        string boolName = parameterName.Trim();
        string xName = dirXName.Trim();
        string yName = dirYName.Trim();
        string sweepStateName = stateName.Trim();
        string treeName = sweepStateName + " Tree";

        Undo.RecordObject(controller, "Pasang animasi menyapu");

        bool boolExisted;

        if (!EnsureParameter(boolName, AnimatorControllerParameterType.Bool, out boolExisted))
            return;

        if (fourDirections)
        {
            bool unused;

            if (!EnsureParameter(xName, AnimatorControllerParameterType.Float, out unused) ||
                !EnsureParameter(yName, AnimatorControllerParameterType.Float, out unused))
                return;
        }

        // State menyapu (layer pertama).
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        AnimatorState sweep = null;

        foreach (ChildAnimatorState child in machine.states)
        {
            if (child.state.name == sweepStateName)
                sweep = child.state;
        }

        if (sweep == null)
            sweep = machine.AddState(sweepStateName);

        // Blend Tree lama buatan alat ini dibuang agar tidak menumpuk.
        BlendTree oldTree = sweep.motion as BlendTree;

        if (oldTree != null && AssetDatabase.IsSubAsset(oldTree) && oldTree.name == treeName)
            Object.DestroyImmediate(oldTree, true);

        string notes = "";
        string motionInfo;

        if (fourDirections)
        {
            BlendTree tree = new BlendTree();
            tree.name = treeName;
            tree.blendType = BlendTreeType.SimpleDirectional2D;
            tree.blendParameter = xName;
            tree.blendParameterY = yName;
            tree.useAutomaticThresholds = false;

            AssetDatabase.AddObjectToAsset(tree, controller);
            tree.hideFlags = HideFlags.HideInHierarchy;

            int count = 0;
            AnimationClip[] clips = { clipDown, clipUp, clipLeft, clipRight };
            Vector2[] positions = { new Vector2(0f, -1f), new Vector2(0f, 1f), new Vector2(-1f, 0f), new Vector2(1f, 0f) };

            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i] == null)
                    continue;

                tree.AddChild(clips[i], positions[i]);
                notes += MakeLoop(clips[i]);
                count++;
            }

            sweep.motion = tree;
            motionInfo = "Blend Tree 4 arah (" + count + " klip) dengan parameter " + xName + " dan " + yName;
        }
        else
        {
            sweep.motion = clip;
            notes += MakeLoop(clip);
            motionInfo = "klip '" + clip.name + "'";
        }

        // Any State -> Sweep saat parameter true.
        bool hasEntry = false;

        foreach (AnimatorStateTransition t in machine.anyStateTransitions)
        {
            if (t.destinationState == sweep)
                hasEntry = true;
        }

        if (!hasEntry)
        {
            AnimatorStateTransition enter = machine.AddAnyStateTransition(sweep);
            enter.hasExitTime = false;
            enter.hasFixedDuration = true;
            enter.duration = 0f;
            enter.canTransitionToSelf = false;
            enter.AddCondition(AnimatorConditionMode.If, 0f, boolName);
        }

        // Sweep -> state awal saat parameter false.
        AnimatorState start = machine.defaultState;
        bool hasExit = false;

        if (start != null && start != sweep)
        {
            foreach (AnimatorStateTransition t in sweep.transitions)
            {
                if (t.destinationState == start)
                    hasExit = true;
            }

            if (!hasExit)
            {
                AnimatorStateTransition leave = sweep.AddTransition(start);
                leave.hasExitTime = false;
                leave.hasFixedDuration = true;
                leave.duration = 0f;
                leave.AddCondition(AnimatorConditionMode.IfNot, 0f, boolName);
            }
        }

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();

        EditorUtility.DisplayDialog("Animasi Menyapu",
            "Terpasang di '" + controller.name + "':\n" +
            "• Parameter Bool '" + boolName + "'" + (boolExisted ? " (sudah ada)" : " (baru)") + "\n" +
            "• State '" + sweepStateName + "' memakai " + motionInfo + "\n" +
            "• Any State menuju '" + sweepStateName + "' saat " + boolName + " true" + (hasEntry ? " (sudah ada)" : "") + "\n" +
            "• '" + sweepStateName + "' kembali ke '" + (start != null ? start.name : "?") + "' saat false" + (hasExit ? " (sudah ada)" : "") +
            notes + "\n\nBuka jendela Animator untuk melihat hasilnya.", "OK");
    }
}
