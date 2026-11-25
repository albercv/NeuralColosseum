using ArenaDecision.Core.Grid;
using UnityEngine;

namespace ArenaDecision.Live
{
    /// <summary>Deterministic per-cell choices (cell coordinates, never UnityEngine.Random): the same map always looks the same.</summary>
    public static class BoardStyle
    {
        public static int Hash(int x, int y) => (int)(((uint)(x * 73856093) ^ (uint)(y * 19349663)) % 1000003u);
        public static int Pick(int x, int y, int count) => Hash(x, y) % count;
        public static bool ToneA(int x, int y) => (x + y) % 2 == 0;
    }

    /// <summary>The static board: floor tiles, walls, edge coordinate labels and the north marker.</summary>
    internal sealed class BoardView
    {
        private static readonly Color FloorA = Palette.Hex("#3f7d3a"), FloorB = Palette.Hex("#4c9145"), Wall = Palette.Hex("#6b7280");
        private static readonly Color ToneA = new Color(1f, 1f, 1f), ToneB = new Color(0.78f, 0.78f, 0.82f);
        private readonly ViewKit _k;

        public BoardView(ViewKit kit) { _k = kit; }

        public void BuildTiles(ArenaMap map)
        {
            var art = _k.Host.GetComponent<BoardPrefabs>();
            for (int x = 0; x < map.Size; x++)
            for (int y = 0; y < map.Height; y++)
            {
                bool wall = map.IsWall(new Coord(x, y));
                if (art == null || art.floor == null) { Cube(x, y, wall); continue; }
                var f = Place(art.floor, art, new Vector3(x, 0f, y), 0.5f, 1f);
                if (f != null) _k.Tint(f, BoardStyle.ToneA(x, y) ? ToneA : ToneB);
                if (wall)
                {
                    int i = BoardStyle.Pick(x, y, art.obstacles.Length);
                    Place(art.obstacles[i], art, new Vector3(x, 0f, y), art.obstacleScale[i], art.obstacleHeight[i], 90f * (BoardStyle.Hash(y, x) % 4));
                }
            }
            if (art != null && art.torch != null) AddEdgeDressing(map, art);
        }

        private void Cube(int x, int y, bool wall)
        {
            var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
            c.transform.SetParent(_k.Root);
            c.transform.localScale = wall ? new Vector3(1f, 1.2f, 1f) : new Vector3(1f, 0.1f, 1f);
            c.transform.position = new Vector3(x, wall ? 0.6f : 0f, y);
            c.GetComponent<Renderer>().sharedMaterial = _k.Mat(wall ? Wall : (x + y) % 2 == 0 ? FloorA : FloorB);
        }

        // Instances a model with the atlas material; `xz` scales the footprint, `h` the extra height factor.
        private Renderer Place(GameObject prefab, BoardPrefabs art, Vector3 pos, float xz, float h, float yaw = 0f)
        {
            var go = Object.Instantiate(prefab, _k.Root);
            go.transform.position = pos; go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            go.transform.localScale = new Vector3(xz, h * xz, xz);
            foreach (var c in go.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            Renderer first = null;
            foreach (var r in go.GetComponentsInChildren<Renderer>()) { if (art.material != null) r.sharedMaterial = art.material; if (first == null) first = r; }
            return first;
        }

        // Torches (with warm lights) and a few props on the north and east outside edges only: the south/west edges carry the labels, the camera looks from there.
        private void AddEdgeDressing(ArenaMap map, BoardPrefabs art)
        {
            float cx = (map.Size - 1) / 2f, ex = map.Size - 0.5f + 0.9f, ey = map.Height - 0.5f + 0.9f;
            var torches = new[] { new Vector3(ex, 0, ey), new Vector3(-1.1f, 0, ey), new Vector3(ex, 0, -1.1f),
                new Vector3(map.Size * 0.25f, 0, ey), new Vector3(map.Size * 0.75f, 0, ey), new Vector3(ex, 0, map.Height * 0.3f), new Vector3(ex, 0, map.Height * 0.7f) };
            foreach (var p in torches)
            {
                Place(art.torch, art, p, 1f, 1f);
                var l = new GameObject("torch light").AddComponent<Light>();
                l.transform.SetParent(_k.Root); l.transform.position = p + new Vector3(0, 1.0f, 0);
                l.type = LightType.Point; l.color = new Color(1f, 0.62f, 0.28f); l.intensity = 1.6f; l.range = 7f; l.shadows = LightShadows.None;
            }
            if (art.props == null || art.props.Length == 0) return;
            for (int x = 0; x < map.Size; x++)
                if (Mathf.Abs(x - cx) > 2f && BoardStyle.Hash(x, 999) % 4 == 0)
                    Place(art.props[BoardStyle.Pick(x, 999, art.props.Length)], art, new Vector3(x, 0, ey + 0.1f), 0.8f, 1f, 90f * (BoardStyle.Hash(x, 7) % 4));
            for (int y = 0; y < map.Height; y++)
                if (BoardStyle.Hash(999, y) % 4 == 0)
                    Place(art.props[BoardStyle.Pick(999, y, art.props.Length)], art, new Vector3(ex + 0.1f, 0, y), 0.8f, 1f, 90f * (BoardStyle.Hash(7, y) % 4));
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
