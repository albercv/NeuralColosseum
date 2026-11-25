using ArenaDecision.Core.Grid;
using UnityEngine;

namespace ArenaDecision.Live
{
    /// <summary>The static board: floor tiles, walls, edge coordinate labels and the north marker.</summary>
    internal sealed class BoardView
    {
        private static readonly Color FloorA = Palette.Hex("#3f7d3a"), FloorB = Palette.Hex("#4c9145"), Wall = Palette.Hex("#6b7280");
        private readonly ViewKit _k;

        public BoardView(ViewKit kit) { _k = kit; }

        public void BuildTiles(ArenaMap map)
        {
            for (int x = 0; x < map.Size; x++)
            for (int y = 0; y < map.Height; y++)
            {
                bool wall = map.IsWall(new Coord(x, y));
                var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
                c.transform.SetParent(_k.Root);
                c.transform.localScale = wall ? new Vector3(1f, 1.2f, 1f) : new Vector3(1f, 0.1f, 1f);
                c.transform.position = new Vector3(x, wall ? 0.6f : 0f, y);
                c.GetComponent<Renderer>().sharedMaterial = _k.Mat(wall ? Wall : (x + y) % 2 == 0 ? FloorA : FloorB);
            }
        }

        // Column letters on the south edge, row numbers on the west edge (both face the camera), and an «N» with an arrow on the north edge.
        public void AddLabels(ArenaMap map)
        {
            var grey = new Color(0.92f, 0.94f, 0.97f);
            for (int x = 0; x < map.Size; x++) _k.AddText(_k.Root, ArenaView.ColumnLabel(x), new Vector3(x, 0.3f, -0.95f), 0.084f, grey);
            for (int y = 0; y < map.Height; y++) _k.AddText(_k.Root, ArenaView.RowLabel(y), new Vector3(-0.95f, 0.3f, y), 0.084f, grey);

            var gold = new Color(1f, 0.85f, 0.3f);
            float cx = (map.Size - 1) / 2f, edge = map.Height - 0.5f; // z of the north edge
            AddBar3D(new Vector3(cx, 0.06f, edge + 0.3f), new Vector3(0.1f, 0.04f, 0.6f), 0f, gold);                        // shaft, pointing +Z (north)
            AddBar3D(new Vector3(cx - 0.11f, 0.06f, edge + 0.49f), new Vector3(0.1f, 0.04f, 0.34f), 45f, gold);            // arrow head
            AddBar3D(new Vector3(cx + 0.11f, 0.06f, edge + 0.49f), new Vector3(0.1f, 0.04f, 0.34f), -45f, gold);
            _k.AddText(_k.Root, "↑", new Vector3(cx, 0.35f, edge + 1.05f), 0.126f, gold).fontStyle = FontStyle.Bold;
        }

        private void AddBar3D(Vector3 pos, Vector3 scale, float yaw, Color c)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(_k.Root);
            go.transform.position = pos; go.transform.localScale = scale; go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            go.GetComponent<Renderer>().sharedMaterial = _k.Mat(c);
        }
    }
}
