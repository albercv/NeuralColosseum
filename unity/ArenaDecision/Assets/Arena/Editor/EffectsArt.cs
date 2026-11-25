using System.IO;
using ArenaDecision.Live;
using UnityEditor;
using UnityEngine;

namespace ArenaDecisionEditor
{
    /// <summary>
    /// Copies the Kenney particle sprites EffectsView uses into Resources/Arena/Fx (small, no mipmaps) so the player ships them.
    /// Run after changing EffectsMap.Textures: -executeMethod ArenaDecisionEditor.EffectsArt.Build -quit.
    /// </summary>
    public static class EffectsArt
    {
        private const string Src = "Assets/ThirdParty/Kenney/Particles/", Out = "Assets/Arena/Art/Resources/Arena/Fx/";

        [MenuItem("Arena/Art/Build Effects")]
        public static void Build()
        {
            Directory.CreateDirectory(Out);
            AssetDatabase.Refresh();
            foreach (var n in EffectsMap.Textures)
            {
                if (!File.Exists(Out + n + ".png") && !AssetDatabase.CopyAsset(Src + n + ".png", Out + n + ".png"))
                    throw new System.InvalidOperationException("EffectsArt: could not copy " + n);
                var imp = (TextureImporter)AssetImporter.GetAtPath(Out + n + ".png");
                imp.maxTextureSize = 128; imp.mipmapEnabled = false; imp.alphaIsTransparency = true;
                imp.SaveAndReimport();
            }
            AssetDatabase.SaveAssets();
            Debug.Log("EffectsArt: " + EffectsMap.Textures.Length + " textures in " + Out);
        }
    }
}
