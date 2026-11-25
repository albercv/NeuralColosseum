using ArenaDecision.Live;
using UnityEditor;
using UnityEngine;

namespace ArenaDecisionEditor
{
    /// <summary>Wires the KayKit prize/trap models onto the Bootstrap object (PickupPrefabs) when the scene is built.</summary>
    public static class PickupArt
    {
        private const string D = "Assets/ThirdParty/KayKit/Dungeon/";
        private static GameObject M(string n) => AssetDatabase.LoadAssetAtPath<GameObject>(D + n + ".fbx") ?? throw new System.InvalidOperationException("Missing " + n);

        public static void Assign(GameObject boot)
        {
            var a = boot.AddComponent<PickupPrefabs>();
            a.material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Arena/Live/Dungeon.mat") ?? throw new System.InvalidOperationException("Dungeon.mat missing: BoardArt.Assign runs first");
            a.potion = M(PickupView.PotionModel);
            a.energy = M(PickupView.EnergyModel);
            a.spikes = M("floor_tile_big_spikes");
            a.tile = M("floor_tile_small");
        }
    }
}
