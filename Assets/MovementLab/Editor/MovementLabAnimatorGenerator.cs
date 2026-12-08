#if UNITY_EDITOR
using System.IO;
using Aschente.MovementLab;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Aschente.MovementLabEditor
{
    public sealed class MovementLabAnimatorGenerator : EditorWindow
    {
        private const string OutputFolder = "Assets/MovementLab/Animations";
        private AnimationClip idle;
        private AnimationClip moving;
        private AnimationClip jumpEnter;
        private AnimationClip fall;
        private AnimationClip groundFall;
        private AnimationClip fly;
        private AnimationClip dash;
        private bool bindToSelectedCharacter;
        private AnimatorController controllerToRepair;

        [MenuItem("Tools/Aschente/Create Movement Lab Animator")]
        private static void OpenWindow()
        {
            MovementLabAnimatorGenerator window = GetWindow<MovementLabAnimatorGenerator>(true,
                "Movement Lab Animator", true);
            window.minSize = new Vector2(410f, 340f);
            window.Show();
        }

        private void OnEnable()
        {
            if (controllerToRepair == null)
                controllerToRepair = ResolveSelectedController();
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Seven-clip Movement Lab mapping", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Assign only the available clips. Ground Fall is provisionally treated as a brief landing/contact visual. Missing clips remain empty and are reported.",
                MessageType.Info);

            idle = ClipField("Idle", idle);
            moving = ClipField("Moving", moving);
            jumpEnter = ClipField("Jump Enter", jumpEnter);
            fall = ClipField("Fall", fall);
            groundFall = ClipField("Ground Fall", groundFall);
            fly = ClipField("Fly", fly);
            dash = ClipField("Dash", dash);

            EditorGUILayout.Space(8f);
            bindToSelectedCharacter = EditorGUILayout.ToggleLeft(
                "Bind generated controller to selected MovementMotor character", bindToSelectedCharacter);
            EditorGUILayout.HelpBox(
                "Binding is optional. Controller generation alone does not modify the scene. Binding reuses a child Animator or creates one on an existing visual child/VisualRoot.",
                MessageType.None);

            EditorGUILayout.Space(8f);
            if (GUILayout.Button("Create Editable Animator Controller", GUILayout.Height(30f)))
                Generate();

            EditorGUILayout.Space(12f);
            EditorGUILayout.LabelField("Repair existing generated controller", EditorStyles.boldLabel);
            controllerToRepair = (AnimatorController)EditorGUILayout.ObjectField(
                "Controller To Repair", controllerToRepair, typeof(AnimatorController), false);
            EditorGUILayout.HelpBox(
                "Repair keeps every state, Blend Tree, and assigned clip, creates a backup, then removes competing transitions so MovementAnimationPresenter is the single visual-state owner.",
                MessageType.Warning);
            using (new EditorGUI.DisabledScope(controllerToRepair == null))
            {
                if (GUILayout.Button("Back Up and Repair Controller In Place", GUILayout.Height(26f)))
                    RepairControllerWithConfirmation(controllerToRepair);
            }
        }

        private static AnimationClip ClipField(string label, AnimationClip value)
        {
            return (AnimationClip)EditorGUILayout.ObjectField(label, value, typeof(AnimationClip), false);
        }

        private void Generate()
        {
            EnsureOutputFolder();
            string path = AssetDatabase.GenerateUniqueAssetPath(OutputFolder + "/MovementLabAnimator.controller");
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            AddParameters(controller);

            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            AnimatorState ground = machine.AddState("Ground Locomotion", new Vector3(80f, 80f));
            AnimatorState jump = machine.AddState("JumpEnter", new Vector3(330f, 10f));
            AnimatorState fallState = machine.AddState("Fall", new Vector3(560f, 80f));
            AnimatorState landing = machine.AddState("GroundFall", new Vector3(330f, 170f));
            AnimatorState flight = machine.AddState("Fly", new Vector3(560f, 220f));
            AnimatorState dashState = machine.AddState("Dash", new Vector3(330f, 300f));

            BlendTree locomotion = new BlendTree
            {
                name = "Idle Moving 1D",
                blendType = BlendTreeType.Simple1D,
                blendParameter = "SpeedNormalized",
                useAutomaticThresholds = false
            };
            AssetDatabase.AddObjectToAsset(locomotion, controller);
            if (idle != null) locomotion.AddChild(idle, 0f);
            if (moving != null) locomotion.AddChild(moving, 1f);
            ground.motion = locomotion;
            jump.motion = jumpEnter;
            fallState.motion = fall;
            landing.motion = groundFall;
            flight.motion = fly;
            dashState.motion = dash;
            machine.defaultState = ground;

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(path);

            ReportClipStatus();
            if (bindToSelectedCharacter)
                BindToSelection(controller);

            Selection.activeObject = controller;
            EditorGUIUtility.PingObject(controller);
            Debug.Log($"Created Movement Lab Animator at {path}. Source clips were referenced, not renamed or modified.");
        }

        private static void AddParameters(AnimatorController controller)
        {
            controller.AddParameter("SpeedNormalized", AnimatorControllerParameterType.Float);
            controller.AddParameter("Grounded", AnimatorControllerParameterType.Bool);
            controller.AddParameter("VerticalSpeed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Dashing", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Flying", AnimatorControllerParameterType.Bool);
            controller.AddParameter("JumpStarted", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Landed", AnimatorControllerParameterType.Trigger);
        }

        private void ReportClipStatus()
        {
            ReportMissing("Idle", idle);
            ReportMissing("Moving", moving);
            ReportMissing("Jump Enter", jumpEnter);
            ReportMissing("Fall", fall);
            ReportMissing("Ground Fall", groundFall);
            ReportMissing("Fly", fly);
            ReportMissing("Dash", dash);

            if (jumpEnter != null && jumpEnter.isLooping)
                Debug.LogWarning("Jump Enter appears to be imported as looping. The generator did not alter the source clip; disable looping in its import settings if this is unintended.");
        }

        private static void ReportMissing(string role, AnimationClip clip)
        {
            if (clip == null)
                Debug.LogWarning($"Movement Lab Animator: {role} is unassigned. Its generated state contains no animation.");
        }

        private void BindToSelection(AnimatorController controller)
        {
            GameObject selected = Selection.activeGameObject;
            MovementMotor motor = selected != null ? selected.GetComponentInParent<MovementMotor>() : null;
            if (motor == null && selected != null)
                motor = selected.GetComponentInChildren<MovementMotor>();
            if (motor == null)
            {
                Debug.LogWarning("Animator was generated but not bound: select the character containing MovementMotor and run the generator again with binding enabled.");
                return;
            }

            Animator animator = motor.GetComponentInChildren<Animator>();
            if (animator != null && animator.runtimeAnimatorController != null &&
                animator.runtimeAnimatorController != controller &&
                !EditorUtility.DisplayDialog("Replace Animator Controller?",
                    $"{animator.name} already uses {animator.runtimeAnimatorController.name}. Assign the newly generated controller instead?",
                    "Assign", "Keep Existing"))
            {
                Debug.LogWarning("Animator binding skipped; the existing controller was preserved.");
                return;
            }

            if (animator == null)
            {
                SpriteRenderer visual = motor.GetComponentInChildren<SpriteRenderer>();
                GameObject visualObject;
                if (visual != null)
                {
                    visualObject = visual.gameObject;
                }
                else
                {
                    Transform existingRoot = motor.transform.Find("VisualRoot");
                    visualObject = existingRoot != null ? existingRoot.gameObject : new GameObject("VisualRoot");
                    if (existingRoot == null)
                        visualObject.transform.SetParent(motor.transform, false);
                }
                animator = Undo.AddComponent<Animator>(visualObject);
            }

            Undo.RecordObject(animator, "Bind Movement Lab Animator");
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;

            MovementAnimationPresenter presenter = motor.GetComponent<MovementAnimationPresenter>();
            if (presenter == null)
                presenter = Undo.AddComponent<MovementAnimationPresenter>(motor.gameObject);
            Undo.RecordObject(presenter, "Bind Movement Animation Presenter");
            presenter.SetAnimator(animator);

            ValidateRigCompatibility(animator);
            EditorUtility.SetDirty(animator);
            EditorUtility.SetDirty(presenter);
            Debug.Log($"Bound {controller.name} to {animator.gameObject.name}; root motion is disabled.");
        }

        private void ValidateRigCompatibility(Animator animator)
        {
            AnimationClip[] clips = { idle, moving, jumpEnter, fall, groundFall, fly, dash };
            foreach (AnimationClip clip in clips)
            {
                if (clip == null)
                    continue;
                if (clip.humanMotion && (animator.avatar == null || !animator.avatar.isHuman))
                    Debug.LogWarning($"{clip.name} is humanoid but the selected Animator has no compatible humanoid Avatar. The asset was not modified.");
            }
        }

        [MenuItem("Tools/Aschente/Repair Selected Movement Lab Animator")]
        private static void RepairSelectedController()
        {
            AnimatorController selectedController = ResolveSelectedController();
            if (selectedController == null)
            {
                EditorUtility.DisplayDialog("Movement Lab Animator Repair",
                    "Select the generated Animator Controller asset, or a scene character using it, then run this command again.",
                    "OK");
                return;
            }

            RepairControllerWithConfirmation(selectedController);
        }

        private static AnimatorController ResolveSelectedController()
        {
            if (Selection.activeObject is AnimatorController selectedController)
                return selectedController;

            GameObject selectedObject = Selection.activeGameObject;
            Animator animator = selectedObject != null ? selectedObject.GetComponentInParent<Animator>() : null;
            if (animator == null && selectedObject != null)
                animator = selectedObject.GetComponentInChildren<Animator>();
            return animator != null ? animator.runtimeAnimatorController as AnimatorController : null;
        }

        private static void RepairControllerWithConfirmation(AnimatorController controller)
        {
            if (!ValidateRepairTarget(controller, out AnimatorStateMachine machine, out string problem))
            {
                EditorUtility.DisplayDialog("Cannot Repair Controller", problem, "OK");
                return;
            }

            string controllerPath = AssetDatabase.GetAssetPath(controller);
            if (!EditorUtility.DisplayDialog("Back Up and Repair Animator?",
                    $"This will preserve all states, the Idle/Moving Blend Tree, and assigned clips, but remove Animator transitions from:\n\n{controllerPath}\n\nMovementAnimationPresenter will become the single transition owner. A backup is created first.",
                    "Create Backup and Repair", "Cancel"))
                return;

            string directory = Path.GetDirectoryName(controllerPath)?.Replace('\\', '/');
            string backupPath = AssetDatabase.GenerateUniqueAssetPath(
                $"{directory}/{Path.GetFileNameWithoutExtension(controllerPath)}_BeforeP03_1.controller");
            if (!AssetDatabase.CopyAsset(controllerPath, backupPath))
            {
                EditorUtility.DisplayDialog("Repair Aborted",
                    "Unity could not create the controller backup. The original controller was not changed.", "OK");
                return;
            }

            foreach (AnimatorStateTransition transition in machine.anyStateTransitions)
                machine.RemoveAnyStateTransition(transition);
            foreach (AnimatorTransition transition in machine.entryTransitions)
                machine.RemoveEntryTransition(transition);
            foreach (ChildAnimatorState child in machine.states)
            {
                foreach (AnimatorStateTransition transition in child.state.transitions)
                    child.state.RemoveTransition(transition);
            }

            machine.defaultState = FindState(machine, "Ground Locomotion");
            EditorUtility.SetDirty(machine);
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(controllerPath);

            Selection.activeObject = controller;
            EditorGUIUtility.PingObject(controller);
            Debug.Log($"Repaired {controllerPath}. All state motions and clip references were preserved. Backup: {backupPath}");
        }

        private static bool ValidateRepairTarget(AnimatorController controller,
            out AnimatorStateMachine machine, out string problem)
        {
            machine = null;
            problem = string.Empty;
            if (controller == null || controller.layers.Length == 0)
            {
                problem = "The selected asset is not a usable Animator Controller.";
                return false;
            }

            machine = controller.layers[0].stateMachine;
            string[] requiredStates =
                { "Ground Locomotion", "JumpEnter", "Fall", "GroundFall", "Fly", "Dash" };
            foreach (string stateName in requiredStates)
            {
                if (FindState(machine, stateName) == null)
                {
                    problem = $"The selected controller is missing required state '{stateName}'. Nothing was changed.";
                    return false;
                }
            }

            AnimatorState ground = FindState(machine, "Ground Locomotion");
            if (!(ground.motion is BlendTree blendTree) || blendTree.blendParameter != "SpeedNormalized")
            {
                problem = "Ground Locomotion is not the expected SpeedNormalized Blend Tree. Nothing was changed.";
                return false;
            }

            return true;
        }

        private static AnimatorState FindState(AnimatorStateMachine machine, string stateName)
        {
            foreach (ChildAnimatorState child in machine.states)
            {
                if (child.state.name == stateName)
                    return child.state;
            }
            return null;
        }

        private static void EnsureOutputFolder()
        {
            if (!AssetDatabase.IsValidFolder(OutputFolder))
                AssetDatabase.CreateFolder("Assets/MovementLab", "Animations");
        }

    }
}
#endif
