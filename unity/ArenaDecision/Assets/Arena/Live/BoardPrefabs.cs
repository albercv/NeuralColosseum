using UnityEngine;

namespace ArenaDecision.Live
{
    /// <summary>Dungeon models for the board, wired by BoardArt (Editor) onto the Bootstrap object so they ship in the player. Absent: BoardView draws plain cubes.</summary>
    public sealed class BoardPrefabs : MonoBehaviour
    {
        public GameObject floor;         // floor_tile_small (2x2)
        public GameObject[] obstacles;   // wall cells: picked per cell, see BoardStyle.Pick
        public float[] obstacleScale;    // footprint scale of each obstacle so it fills one cell
        public float[] obstacleHeight;   // extra height factor on top of the footprint scale
        public GameObject torch;         // torch_lit
        public GameObject chest, key;    // chest_gold and key (ChestView)
        public GameObject[] props;       // outside edge dressing
        public Material material;        // dungeon_texture atlas
    }
}
