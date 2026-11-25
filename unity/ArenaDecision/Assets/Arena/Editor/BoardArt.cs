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
            a.obstacles = System.Array.ConvertAll(BoardStyle.ObstacleNames, M);
            a.obstacleScale = BoardStyle.ObstacleScale;
            a.obstacleHeight = BoardStyle.ObstacleHeight;
            a.torch = M("torch_lit");
            a.chest = M("chest_gold"); a.key = M("key");
            a.props = new[] { M("barrel_small"), M("box_small"), M("column") };
        }
    }
}
