using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ProjectSetup
{
    const string Model = "Assets/Models/CaptainRedBeard_Rigged.fbx";

    [MenuItem("Tools/Build Pirate Scene (new test scene)")]
    static void BuildNewScene() { Build(true); }

    [MenuItem("Tools/Add Pirate To Current Scene")]
    static void AddToCurrentScene() { Build(false); }

    static void Build(bool newScene)
    {
        if (newScene && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        // Import settings: generic rig, looping clips
        var importer = (ModelImporter)AssetImporter.GetAtPath(Model);
        importer.animationType = ModelImporterAnimationType.Generic;
        var clips = importer.defaultClipAnimations;
        foreach (var c in clips) c.loopTime = !c.name.EndsWith("Jump") && !c.name.EndsWith("Attack");
        importer.clipAnimations = clips;
        importer.SaveAndReimport();

        var all = AssetDatabase.LoadAllAssetsAtPath(Model).OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview__")).ToArray();
        var idle = all.First(c => c.name.Split('|').Last() == "Idle");
        var walk = all.First(c => c.name.Split('|').Last() == "Walk");

        var jump = all.First(c => c.name.Split('|').Last() == "Jump");
        var crouchIdle = all.First(c => c.name.Split('|').Last() == "Crouch");
        var crouchWalk = all.First(c => c.name.Split('|').Last() == "CrouchWalk");

        // Animator: Movement, Crouch and Jump states
        var animatorController = AnimatorController.CreateAnimatorControllerAtPath("Assets/Pirate.controller");
        animatorController.AddParameter("Speed", AnimatorControllerParameterType.Float);
        BlendTree tree;
        animatorController.CreateBlendTreeInController("Movement", out tree);
        tree.blendParameter = "Speed";
        tree.useAutomaticThresholds = false;
        tree.AddChild(idle, 0f);
        tree.AddChild(walk, 1f);

        animatorController.AddParameter("Crouch", AnimatorControllerParameterType.Bool);
        animatorController.AddParameter("Jump", AnimatorControllerParameterType.Trigger);
        animatorController.AddParameter("Grounded", AnimatorControllerParameterType.Bool);

        BlendTree low;
        var crouchState = animatorController.CreateBlendTreeInController("Crouching", out low);
        low.blendParameter = "Speed";
        low.useAutomaticThresholds = false;
        low.AddChild(crouchIdle, 0f);
        low.AddChild(crouchWalk, 1f);

        var states = animatorController.layers[0].stateMachine;
        var move = states.states.First(s => s.state.name == "Movement").state;
        states.defaultState = move;
        var jumpState = states.AddState("Jump");
        jumpState.motion = jump;

        Link(move, crouchState, AnimatorConditionMode.If, "Crouch");
        Link(crouchState, move, AnimatorConditionMode.IfNot, "Crouch");
        Link(move, jumpState, AnimatorConditionMode.If, "Jump");
        var land = Link(jumpState, move, AnimatorConditionMode.If, "Grounded");
        land.hasExitTime = true;
        land.exitTime = 0.8f;

        AddAttackLayer(animatorController, all.First(c => c.name.Split('|').Last() == "Attack"));

        if (newScene)
        {
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Floor";
            floor.transform.localScale = new Vector3(5f, 1f, 5f);
        }

        // In your own scene: place him on the ground where the Scene view is looking
        var spawn = Vector3.zero;
        if (!newScene && SceneView.lastActiveSceneView != null)
        {
            spawn = SceneView.lastActiveSceneView.pivot;
            if (Physics.Raycast(spawn + Vector3.up * 1000f, Vector3.down, out var hit, 2000f))
                spawn = hit.point + Vector3.up * 0.1f;
        }

        var player = new GameObject("Player");
        player.transform.position = spawn;
        var body = player.AddComponent<CharacterController>();
        body.center = new Vector3(0f, 0.95f, 0f);
        body.height = 1.9f;
        body.radius = 0.4f;
        player.AddComponent<PlayerController>();

        var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Model));
        model.transform.SetParent(player.transform, false);
        var animator = model.GetComponent<Animator>();
        if (!animator) animator = model.AddComponent<Animator>();
        animator.runtimeAnimatorController = animatorController;
        animator.applyRootMotion = false;

        foreach (var r in model.GetComponentsInChildren<Renderer>())
            r.sharedMaterials = r.sharedMaterials.Select(m => MakeMaterial(m.name)).ToArray();

        if (!Camera.main)
        {
            var cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            cameraObject.AddComponent<Camera>();
        }

        if (newScene) EditorSceneManager.SaveScene(player.scene, "Assets/Main.unity");
        else EditorSceneManager.MarkSceneDirty(player.scene);
        AssetDatabase.SaveAssets();
        Debug.Log("Pirate scene ready. Press Play and use WASD.");
    }

    // Second layer that only moves the sword arm, so he can attack while walking
    static void AddAttackLayer(AnimatorController controller, AnimationClip clip)
    {
        var temp = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Model));
        var mask = new AvatarMask();
        mask.AddTransformPath(temp.transform, true);
        for (int i = 0; i < mask.transformCount; i++)
            mask.SetTransformActive(i, mask.GetTransformPath(i).Contains("Arm.R"));
        Object.DestroyImmediate(temp);
        AssetDatabase.CreateAsset(mask, "Assets/SwordArm.mask");

        var machine = new AnimatorStateMachine { name = "Attack", hideFlags = HideFlags.HideInHierarchy };
        AssetDatabase.AddObjectToAsset(machine, controller);
        machine.AddState("Attack").motion = clip;
        controller.AddLayer(new AnimatorControllerLayer
        {
            name = "Attack",
            avatarMask = mask,
            defaultWeight = 0f,
            stateMachine = machine
        });
    }

    static AnimatorStateTransition Link(AnimatorState from, AnimatorState to,
        AnimatorConditionMode mode, string parameter)
    {
        var t = from.AddTransition(to);
        t.hasExitTime = false;
        t.duration = 0.1f;
        t.AddCondition(mode, 0f, parameter);
        return t;
    }

    // Repairs the materials of a pirate already in the scene, without touching anything else
    [MenuItem("Tools/Fix Pirate Textures")]
    static void FixTextures()
    {
        int count = 0;
        foreach (var r in Resources.FindObjectsOfTypeAll<Renderer>())
        {
            if (!r.gameObject.scene.IsValid()) continue;
            var source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(r);
            if (!source || AssetDatabase.GetAssetPath(source) != Model) continue;

            r.sharedMaterials = source.sharedMaterials.Select(m => MakeMaterial(m.name)).ToArray();
            PrefabUtility.RecordPrefabInstancePropertyModifications(r);
            EditorSceneManager.MarkSceneDirty(r.gameObject.scene);
            count++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log(count > 0 ? "Pirate textures fixed. Save the scene."
            : "No pirate found in the open scene.");
    }

    static Material MakeMaterial(string name)
    {
        var pipeline = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
        var shader = pipeline ? pipeline.defaultShader : Shader.Find("Standard");
        string path = "Assets/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = shader;

        string texture = null;
        Color color = new Color(0.1f, 0.1f, 0.1f);

        if (name == "MB_26_official_216") texture = "2528a";
        else if (name == "MB_24_official_806") texture = "3626d146";
        else if (name == "MB_26_official_734") texture = "3814d155";
        else if (name == "MB_24") color = new Color(0.97f, 0.78f, 0.09f);
        else if (name == "MB_192") color = new Color(0.38f, 0.19f, 0.1f);
        else if (name == "Sword_Gold") color = new Color(0.9f, 0.7f, 0.2f);
        else if (name == "Sword_Steel") color = new Color(0.75f, 0.78f, 0.82f);
        else if (name == "MB_2") color = new Color(0.63f, 0.58f, 0.46f);

        Texture2D image = null;
        if (texture != null)
        {
            color = Color.white;
            string file = "Assets/Textures/" + texture + ".png";
            image = AssetDatabase.LoadAssetAtPath<Texture2D>(file);
            if (!image) Debug.LogError("Missing texture: " + file);
        }

        // _BaseMap is used by URP, _MainTex by Built-in
        foreach (var slot in new[] { "_BaseMap", "_MainTex" })
            if (material.HasProperty(slot)) material.SetTexture(slot, image);
        material.color = color;
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.35f);
        if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", 0.35f);
        EditorUtility.SetDirty(material);
        return material;
    }
}
