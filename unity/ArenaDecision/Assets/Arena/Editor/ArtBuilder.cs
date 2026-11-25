using System.IO;
using System.Linq;
using ArenaDecision.Live;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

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
    }
}
