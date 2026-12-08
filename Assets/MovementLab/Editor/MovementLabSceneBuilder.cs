#if UNITY_EDITOR
using System.IO;
using Aschente.MovementLab;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aschente.MovementLabEditor
{
    public static class MovementLabSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/MovementLab.unity";
        private const string ArtPath = "Assets/MovementLab/Generated";

        [MenuItem("Tools/Aschente/Build Movement Lab 01")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            EnsureFolder("Assets/MovementLab", "Generated");
            Sprite whiteSprite = GetOrCreateWhiteSprite();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            scene.name = "MovementLab";

            Color background = new Color(0.035f, 0.047f, 0.075f);
            Color ground = new Color(0.18f, 0.31f, 0.38f);
            Color accent = new Color(0.2f, 0.72f, 0.74f);

            Transform environment = new GameObject("Environment").transform;
            CreatePlatform("Runway", new Vector3(-3f, -1f, 0f), new Vector2(18f, 1f), ground, whiteSprite, environment);
            CreatePlatform("Gap Landing", new Vector3(9.5f, -0.5f, 0f), new Vector2(5f, 1f), accent, whiteSprite, environment);
            CreatePlatform("Elevated Landing", new Vector3(16f, 1f, 0f), new Vector2(6f, 1f), ground, whiteSprite, environment);
            CreatePlatform("High Return", new Vector3(23f, 2.5f, 0f), new Vector2(6f, 1f), accent, whiteSprite, environment);
            CreatePlatform("Lower Recovery", new Vector3(7f, -5f, 0f), new Vector2(42f, 0.75f), new Color(0.1f, 0.16f, 0.2f), whiteSprite, environment);

            GameObject player = new GameObject("Apprentice Player");
            player.transform.position = new Vector3(-8f, 0.55f, 0f);
            CapsuleCollider capsule = player.AddComponent<CapsuleCollider>();
            capsule.direction = 1;
            capsule.height = 2f;
            capsule.radius = 0.5f;

            Rigidbody body = player.AddComponent<Rigidbody>();
            body.mass = 1f;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.Continuous;
            body.constraints = RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotation;

            player.AddComponent<MovementInputCollector>();
            player.AddComponent<MovementMotor>();
            player.AddComponent<MovementDiagnostics>();
            LabRespawn respawn = player.AddComponent<LabRespawn>();
            respawn.SetSpawnPoint(player.transform.position);

            GameObject visual = new GameObject("Capsule Visual");
            visual.transform.SetParent(player.transform, false);
            SpriteRenderer playerRenderer = visual.AddComponent<SpriteRenderer>();
            playerRenderer.sprite = whiteSprite;
            playerRenderer.color = new Color(0.94f, 0.63f, 0.25f);
            playerRenderer.size = new Vector2(0.9f, 1.9f);
            playerRenderer.drawMode = SpriteDrawMode.Sliced;
            playerRenderer.sortingOrder = 10;

            GameObject cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 5.5f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = background;
            cameraObject.AddComponent<AudioListener>();
            SideViewCameraFollow follow = cameraObject.AddComponent<SideViewCameraFollow>();
            follow.SetTarget(player.transform);
            cameraObject.transform.position = new Vector3(-6f, 1f, -10f);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuildSettings(ScenePath);
            Selection.activeGameObject = player;
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"Movement Lab 01 scene rebuilt with Prototype 02 capabilities OFF by default at {ScenePath}. Press Play to begin.");
        }

        private static void CreatePlatform(string name, Vector3 position, Vector2 size, Color color,
            Sprite sprite, Transform parent)
        {
            GameObject platform = new GameObject(name);
            platform.transform.SetParent(parent);
            platform.transform.position = position;

            BoxCollider collider = platform.AddComponent<BoxCollider>();
            collider.size = new Vector3(size.x, size.y, 2f);

            SpriteRenderer renderer = platform.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = color;
            renderer.size = size;
            renderer.drawMode = SpriteDrawMode.Sliced;
        }

        private static Sprite GetOrCreateWhiteSprite()
        {
            string texturePath = ArtPath + "/WhiteSprite.asset";
            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            if (texture == null)
            {
                texture = new Texture2D(8, 8, TextureFormat.RGBA32, false)
                {
                    name = "WhiteSpriteTexture",
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp
                };
                Color[] pixels = new Color[64];
                for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.white;
                texture.SetPixels(pixels);
                texture.Apply();
                AssetDatabase.CreateAsset(texture, texturePath);
            }

            string spritePath = ArtPath + "/WhiteSprite.sprite.asset";
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
            if (sprite == null)
            {
                sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height),
                    new Vector2(0.5f, 0.5f), 8f, 0, SpriteMeshType.FullRect,
                    new Vector4(2f, 2f, 2f, 2f));
                sprite.name = "WhiteSprite";
                AssetDatabase.CreateAsset(sprite, spritePath);
            }
            return sprite;
        }

        private static void EnsureFolder(string parent, string child)
        {
            string path = parent + "/" + child;
            if (!AssetDatabase.IsValidFolder(path))
                AssetDatabase.CreateFolder(parent, child);
        }

        private static void AddSceneToBuildSettings(string scenePath)
        {
            EditorBuildSettingsScene[] current = EditorBuildSettings.scenes;
            foreach (EditorBuildSettingsScene entry in current)
            {
                if (entry.path == scenePath)
                    return;
            }

            EditorBuildSettingsScene[] updated = new EditorBuildSettingsScene[current.Length + 1];
            current.CopyTo(updated, 0);
            updated[updated.Length - 1] = new EditorBuildSettingsScene(scenePath, true);
            EditorBuildSettings.scenes = updated;
        }
    }
}
#endif
