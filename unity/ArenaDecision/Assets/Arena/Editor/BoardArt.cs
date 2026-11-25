using ArenaDecision.Live;
using UnityEditor;
using UnityEngine;

namespace ArenaDecisionEditor
{
    /// <summary>Wires the KayKit dungeon models onto the Bootstrap object (BoardPrefabs) when the scene is built.</summary>
    public static class BoardArt
    {
        private const string D = "Assets/ThirdParty/KayKit/Dungeon/";
        private static GameObject M(string n) => AssetDatabase.LoadAssetAtPath<GameObject>(D + n + ".fbx") ?? throw new System.InvalidOperationException("Missing " + n);

        public static void Assign(GameObject boot)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Arena/Live/Dungeon.mat");
            if (mat == null)
            {
                mat = new Material(Shader.Find("Standard")) { mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(D + "dungeon_texture.png") };
                mat.SetFloat("_Glossiness", 0.05f);
                AssetDatabase.CreateAsset(mat, "Assets/Arena/Live/Dungeon.mat");
            }
            var a = boot.AddComponent<BoardPrefabs>();
            a.material = mat;
            a.floor = M("floor_tile_small");
            // Footprint scale (2 units/cell -> .5; 1.5 wide -> .667) and height factor: obstacles end ~1-1.3 cells tall so fighters stay visible from the diamond camera.
            a.obstacles = new[] { M("wall_corner_small"), M("box_large"), M("barrel_large"), M("crates_stacked") };
            a.obstacleScale = new[] { 0.667f, 0.667f, 0.55f, 0.45f };
            a.obstacleHeight = new[] { 0.45f, 1f, 1f, 1f };
            a.torch = M("torch_lit");
            a.props = new[] { M("barrel_small"), M("box_small"), M("column") };
        }
    }
}
