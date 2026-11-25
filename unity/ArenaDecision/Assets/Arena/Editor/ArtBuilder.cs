using System.IO;
using System.Linq;
using ArenaDecision.Live;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;

namespace ArenaDecisionEditor
{
    /// <summary>
    /// Generates what the player loads with Resources: one AnimatorController (a state per clip, driven by CrossFade from code),
    /// the character prefabs and the prop prefabs. Batchmode: -executeMethod ArenaDecisionEditor.ArtBuilder.Build -quit.
    /// </summary>
    public static class ArtBuilder
    {
        private const string Kay = "Assets/ThirdParty/KayKit/";
        private const string Out = "Assets/Arena/Art/Resources/Arena/";
        private const string Portraits = "Assets/Arena/Resources/Arena/Portraits/";
        private const int PortraitSize = 256;

        [MenuItem("Arena/Art/Build Characters")]
        public static void Build()
        {
            Directory.CreateDirectory(Out + "Characters"); Directory.CreateDirectory(Out + "Props");
            AssetDatabase.Refresh();

            var clips = AssetDatabase.FindAssets("t:Model", new[] { Kay + "Animations" })
                .SelectMany(g => AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GUIDToAssetPath(g)).OfType<AnimationClip>())
                .Where(c => !c.name.StartsWith("__preview")).GroupBy(c => c.name).ToDictionary(g => g.Key, g => g.First());

            string ctrlPath = Out + "Fighter.controller";
            AssetDatabase.DeleteAsset(ctrlPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            var sm = ctrl.layers[0].stateMachine;
            foreach (var n in AnimationMap.Clips)
            {
                if (!clips.TryGetValue(n, out var clip)) throw new System.InvalidOperationException("ArtBuilder: clip not found: " + n);
                var st = sm.AddState(n);
                st.motion = clip;
                if (n == "Idle_A") sm.defaultState = st;
            }

            foreach (var spec in CharacterRoster.Order)
            {
                string fbx = Kay + "Characters/" + spec.Name + ".fbx";
                var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(fbx));
                var anim = go.GetComponent<Animator>() ?? go.AddComponent<Animator>();
                anim.avatar = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Avatar>().First();
                anim.runtimeAnimatorController = ctrl;
                anim.applyRootMotion = false;
                PrefabUtility.SaveAsPrefabAsset(go, Out + "Characters/" + spec.Name + ".prefab");
                Object.DestroyImmediate(go);
            }

            foreach (var n in CharacterRoster.AllProps())
            {
                var src = AssetDatabase.LoadAssetAtPath<GameObject>(Kay + "Characters/Weapons/" + n + ".fbx");
                if (src == null) throw new System.InvalidOperationException("ArtBuilder: prop not found: " + n);
                var go = (GameObject)PrefabUtility.InstantiatePrefab(src);
                PrefabUtility.SaveAsPrefabAsset(go, Out + "Props/" + n + ".prefab");
                Object.DestroyImmediate(go);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("ArtBuilder: " + AnimationMap.Clips.Length + " clips, " + CharacterRoster.Order.Length + " characters, " + CharacterRoster.AllProps().Count() + " props.");
        }

        /// <summary>Renders the generated fighters in an isolated preview scene. Batchmode: -executeMethod ArenaDecisionEditor.ArtBuilder.BuildPortraits -quit.</summary>
        [MenuItem("Arena/Art/Build Portraits")]
        public static void BuildPortraits()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                throw new System.InvalidOperationException("ArtBuilder: portrait rendering requires a graphics device (omit -nographics).");
            var controller = LoadPortraitAsset<RuntimeAnimatorController>("Fighter.controller");
            Directory.CreateDirectory(Portraits);
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var camera = PreviewObject<Camera>(scene, "Portrait camera");
                camera.enabled = false;
                camera.scene = scene;
                camera.orthographic = true;
                camera.aspect = 1f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color32(21, 25, 34, 255);
                camera.nearClipPlane = 0.01f;
                camera.farClipPlane = 100f;
                camera.useOcclusionCulling = false;
                camera.transform.rotation = Quaternion.LookRotation(new Vector3(-0.55f, -0.24f, -1f));
                PortraitLight(scene, "Warm key", new Vector3(0.45f, -0.65f, -1f), new Color(1f, 0.9f, 0.75f), 1.15f);
                PortraitLight(scene, "Cool fill", new Vector3(-1f, -0.25f, -0.55f), new Color(0.7f, 0.82f, 1f), 0.75f);
                PortraitLight(scene, "Rim", new Vector3(0.1f, -0.65f, 1f), new Color(1f, 0.86f, 0.69f), 0.9f);

                foreach (var spec in CharacterRoster.Order)
                {
                    var idle = controller.animationClips.First(c => c.name == AnimationMap.Idle(spec.Skeleton));
                    RenderPortrait(scene, camera, spec, idle);
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Debug.Log("ArtBuilder: " + CharacterRoster.Order.Length + " portraits written to " + Portraits);
        }

        private static T LoadPortraitAsset<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(Out + path);
            if (asset == null) throw new System.InvalidOperationException("ArtBuilder: missing " + Out + path + " (run Build first).");
            return asset;
        }

        private static T PreviewObject<T>(Scene scene, string name) where T : Component
        {
            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, scene);
            return go.AddComponent<T>();
        }

        private static void PortraitLight(Scene scene, string name, Vector3 direction, Color color, float intensity)
        {
            var light = PreviewObject<Light>(scene, name);
            light.type = LightType.Directional;
            light.transform.rotation = Quaternion.LookRotation(direction);
            light.color = color;
            light.intensity = intensity;
        }

        private static void RenderPortrait(Scene scene, Camera camera, CharacterSpec spec, AnimationClip idle)
        {
            var model = (GameObject)PrefabUtility.InstantiatePrefab(LoadPortraitAsset<GameObject>("Characters/" + spec.Name + ".prefab"), scene);
            var graph = PlayableGraph.Create("Portrait idle");
            try
            {
                var animator = model.GetComponent<Animator>();
                animator.runtimeAnimatorController = null;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.updateWhenOffscreen = true;
                AttachPortraitProp(scene, model, "handslot.r", spec.Right);
                AttachPortraitProp(scene, model, "handslot.l", spec.Left);

                // Evaluate the same humanoid idle clip as the match without entering Play Mode.
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                var playable = AnimationClipPlayable.Create(graph, idle);
                AnimationPlayableOutput.Create(graph, "Idle", animator).SetSourcePlayable(playable);
                graph.Play();
                playable.SetTime(idle.length * 0.25f);
                graph.Evaluate();

                FramePortrait(camera, model);
                File.WriteAllBytes(Portraits + spec.Name + ".png", CapturePortrait(camera));
            }
            finally
            {
                graph.Destroy();
                Object.DestroyImmediate(model);
            }
        }

        private static void AttachPortraitProp(Scene scene, GameObject model, string slotName, string prop)
        {
            if (prop == null) return;
            var slot = model.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == slotName);
            if (slot == null) return;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(LoadPortraitAsset<GameObject>("Props/" + prop + ".prefab"), scene);
            go.transform.SetParent(slot, false);
            go.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        }

        private static void FramePortrait(Camera camera, GameObject model)
        {
            var rotation = camera.transform.rotation;
            var inverse = Quaternion.Inverse(rotation);
            var bounds = new Bounds();
            bool first = true;
            var mesh = new Mesh();
            try
            {
                foreach (var renderer in model.GetComponentsInChildren<Renderer>())
                {
                    if (!renderer.enabled) continue;
                    var local = renderer.localBounds;
                    if (renderer is SkinnedMeshRenderer skin)
                    {
                        skin.BakeMesh(mesh);
                        local = mesh.bounds;
                    }
                    // Project the posed mesh bounds into the camera's axes before fitting the square.
                    for (int i = 0; i < 8; i++)
                    {
                        var corner = new Vector3((i & 1) == 0 ? local.min.x : local.max.x,
                            (i & 2) == 0 ? local.min.y : local.max.y, (i & 4) == 0 ? local.min.z : local.max.z);
                        var point = inverse * renderer.transform.TransformPoint(corner);
                        if (first) { bounds = new Bounds(point, Vector3.zero); first = false; }
                        else bounds.Encapsulate(point);
                    }
                }
            }
            finally { Object.DestroyImmediate(mesh); }
            if (first) throw new System.InvalidOperationException("ArtBuilder: no visible meshes for " + model.name);
            camera.orthographicSize = Mathf.Max(bounds.extents.x, bounds.extents.y) * 1.12f;
            camera.transform.position = rotation * (bounds.center - Vector3.forward * (bounds.extents.z + 4f));
        }

        private static byte[] CapturePortrait(Camera camera)
        {
            var previous = RenderTexture.active;
            var large = RenderTexture.GetTemporary(PortraitSize * 2, PortraitSize * 2, 24, RenderTextureFormat.ARGB32);
            var small = RenderTexture.GetTemporary(PortraitSize, PortraitSize, 0, RenderTextureFormat.ARGB32);
            var texture = new Texture2D(PortraitSize, PortraitSize, TextureFormat.RGB24, false);
            try
            {
                large.filterMode = FilterMode.Bilinear;
                camera.targetTexture = large;
                camera.Render();
                Graphics.Blit(large, small);
                RenderTexture.active = small;
                texture.ReadPixels(new Rect(0, 0, PortraitSize, PortraitSize), 0, 0);
                return texture.EncodeToPNG();
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(small);
                RenderTexture.ReleaseTemporary(large);
                Object.DestroyImmediate(texture);
            }
        }
    }
}
