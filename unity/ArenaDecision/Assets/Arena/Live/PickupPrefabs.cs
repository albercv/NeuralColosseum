using UnityEngine;

namespace ArenaDecision.Live
{
    /// <summary>KayKit models for prizes and traps, wired by PickupArt (Editor) onto the Bootstrap object so they ship in the player. Absent: PickupView draws plain primitives.</summary>
    public sealed class PickupPrefabs : MonoBehaviour
    {
        public GameObject potion;  // bottle_A_green
        public GameObject energy;  // bottle_B_green (drawn flat yellow)
        public GameObject spikes;  // floor_tile_big_spikes: only its "spikes" mesh is used
        public GameObject tile;    // floor_tile_small: tinted floor decal under a trap
        public Material material;  // dungeon_texture atlas
    }
}
