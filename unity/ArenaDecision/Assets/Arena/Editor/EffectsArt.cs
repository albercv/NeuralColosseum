using System.IO;
using ArenaDecision.Live;
using UnityEditor;
using UnityEngine;

namespace ArenaDecisionEditor
{
    /// <summary>
    /// Bakes the Kenney particle sprites EffectsView uses into Resources/Arena/Fx as white + alpha (tinted at runtime; small, no mipmaps) so the player ships them.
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
                // White RGB, alpha kept: the Kenney sprites carry grey RGB made for additive blending, which dims every tint under alpha blending.
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                tex.LoadImage(File.ReadAllBytes(Src + n + ".png"));
                var px = tex.GetPixels32();
                for (int i = 0; i < px.Length; i++) { px[i].r = 255; px[i].g = 255; px[i].b = 255; }
                tex.SetPixels32(px);
                File.WriteAllBytes(Out + n + ".png", tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(Out + n + ".png", ImportAssetOptions.ForceUpdate);
                var imp = (TextureImporter)AssetImporter.GetAtPath(Out + n + ".png");
                imp.maxTextureSize = 128; imp.mipmapEnabled = false; imp.alphaIsTransparency = true;
                imp.SaveAndReimport();
            }
            AssetDatabase.SaveAssets();
            Debug.Log("EffectsArt: " + EffectsMap.Textures.Length + " textures in " + Out);
        }
    }
}
