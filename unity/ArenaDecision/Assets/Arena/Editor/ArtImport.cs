using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace ArenaDecisionEditor
{
    /// <summary>Import settings and inventory for the KayKit/Kenney art (batchmode: -executeMethod ArenaDecisionEditor.ArtImport.X).</summary>
    public static class ArtImport
    {
        private const string Root = "Assets/ThirdParty/KayKit/";
        // Clips that must loop; everything else stays one-shot. Refine against the Report listing.
        private static readonly Regex Loops = new Regex(@"^(Idle_|Walking_|Running_|Crouching|Crawling|Sneaking|Skeletons_(Idle|Walking))|(_Idle|_Blocking|_Aiming)$", RegexOptions.IgnoreCase);

        private static string[] Fbx(string sub) =>
            AssetDatabase.FindAssets("t:Model", new[] { Root + sub }).Select(AssetDatabase.GUIDToAssetPath).Where(p => p.EndsWith(".fbx")).OrderBy(p => p).ToArray();

        [MenuItem("Arena/Art/Set Humanoid Rigs")]
        public static void SetRigs()
        {
            foreach (var p in Fbx("Characters").Where(p => !p.Contains("/Weapons/")).Concat(Fbx("Animations")))
            {
                var mi = (ModelImporter)AssetImporter.GetAtPath(p);
                mi.animationType = ModelImporterAnimationType.Human;
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                if (p.Contains("/Animations/")) mi.materialImportMode = ModelImporterMaterialImportMode.None;
                mi.importAnimation = true;
                mi.SaveAndReimport();
            }
        }

        [MenuItem("Arena/Art/Set Loop Flags")]
        public static void SetLoops()
        {
            foreach (var p in Fbx("Animations"))
            {
                var mi = (ModelImporter)AssetImporter.GetAtPath(p);
                var clips = mi.defaultClipAnimations;
                foreach (var c in clips)
                {
                    c.loopTime = Loops.IsMatch(c.name);
                    c.loopPose = c.loopTime;
                    // no root motion: bake root into pose
                    c.lockRootRotation = true; c.lockRootHeightY = true; c.lockRootPositionXZ = true;
                    c.keepOriginalOrientation = true; c.keepOriginalPositionY = true; c.keepOriginalPositionXZ = true;
                }
                mi.clipAnimations = clips;
                mi.SaveAndReimport();
            }
        }

        private static Bounds Merge(System.Collections.Generic.List<Mesh> meshes)
        {
            var b = new Bounds(); bool first = true;
            foreach (var m in meshes) { if (first) { b = m.bounds; first = false; } else b.Encapsulate(m.bounds); }
            return b;
        }

        public static void Report()
        {
            var path = Environment.GetCommandLineArgs().SkipWhile(a => a != "-reportPath").Skip(1).FirstOrDefault() ?? "art-report.txt";
            var sb = new StringBuilder();
            sb.AppendLine("## Animation clips (Rig_Medium FBX)");
            foreach (var p in Fbx("Animations"))
            {
                var mi = (ModelImporter)AssetImporter.GetAtPath(p);
                var av = AssetDatabase.LoadAllAssetsAtPath(p).OfType<Avatar>().FirstOrDefault();
                sb.AppendLine($"### {Path.GetFileName(p)}  type={mi.animationType} avatar(human={av != null && av.isHuman}, valid={av != null && av.isValid})");
                foreach (var c in AssetDatabase.LoadAllAssetsAtPath(p).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).OrderBy(c => c.name))
                    sb.AppendLine($"- {c.name} | {c.length:0.00}s | loop={(c.isLooping ? "yes" : "no")} | humanMotion={c.humanMotion}");
            }
            sb.AppendLine("\n## Character FBX");
            foreach (var p in Fbx("Characters").Where(p => !p.Contains("/Weapons/")))
            {
                var mi = (ModelImporter)AssetImporter.GetAtPath(p);
                var all = AssetDatabase.LoadAllAssetsAtPath(p);
                var av = all.OfType<Avatar>().FirstOrDefault();
                var meshes = all.OfType<Mesh>().ToList();
                var mats = all.OfType<Material>().Select(m => m.name + (m.mainTexture ? "(tex:" + m.mainTexture.name + ")" : "(no tex)"));
                var clips = all.OfType<AnimationClip>().Count(c => !c.name.StartsWith("__preview"));
                sb.AppendLine($"- {p.Substring(Root.Length)} | rig={mi.animationType} | avatar(human={av != null && av.isHuman}, valid={av != null && av.isValid}) | meshes=[{string.Join(", ", meshes.Select(m => m.name))}] tris={meshes.Sum(m => m.triangles.Length / 3)} boundsSize={Merge(meshes).size:F2} | materials=[{string.Join(", ", mats)}] | ownClips={clips}");
            }
            sb.AppendLine("\n## Dungeon FBX (mesh names | tris | bounds size)");
            foreach (var p in Fbx("Dungeon"))
            {
                var meshes = AssetDatabase.LoadAllAssetsAtPath(p).OfType<Mesh>().ToList();
                sb.AppendLine($"- {Path.GetFileNameWithoutExtension(p)} | meshes=[{string.Join(", ", meshes.Select(m => m.name))}] | tris={meshes.Sum(m => m.triangles.Length / 3)} | size={Merge(meshes).size:F2}");
            }
            sb.AppendLine("\n## Weapons FBX");
            foreach (var p in Fbx("Characters").Where(p => p.Contains("/Weapons/")))
            {
                var meshes = AssetDatabase.LoadAllAssetsAtPath(p).OfType<Mesh>().ToList();
                sb.AppendLine($"- {Path.GetFileNameWithoutExtension(p)} | size={Merge(meshes).size:F2}");
            }
            sb.AppendLine("\n## Particle sprites");
            foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/ThirdParty/Kenney/Particles" }))
            { var p = AssetDatabase.GUIDToAssetPath(g); var t = AssetDatabase.LoadAssetAtPath<Texture2D>(p); sb.AppendLine($"- {Path.GetFileName(p)} {t.width}x{t.height}"); }
            File.WriteAllText(path, sb.ToString());
        }
    }
}
