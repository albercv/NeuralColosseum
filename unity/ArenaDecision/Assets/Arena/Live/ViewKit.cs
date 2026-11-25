using System.Collections.Generic;
using UnityEngine;

namespace ArenaDecision.Live
{
    /// <summary>Shared by BoardView, FighterView and CameraRig: scene references, shared materials, tint block, text/bar factories, billboard list.</summary>
    internal sealed class ViewKit
    {
        public readonly ArenaView Host;
        public readonly List<Transform> Faces = new List<Transform>(); // texts and bars that always face the camera, whatever its yaw
        private readonly Dictionary<Color, Material> _mats = new Dictionary<Color, Material>(); // shared per color: no material per tile or per match
        private MaterialPropertyBlock _mpb; // created lazily: not allowed in a field initializer
        private Sprite _white;

        public ViewKit(ArenaView host) { Host = host; }

        public Camera Cam => Host.cam;
        public Transform Root => Host.transform;

        public Material Mat(Color c)
        {
            if (!_mats.TryGetValue(c, out var m)) _mats[c] = m = new Material(Host.lit) { color = c };
            return m;
        }

        public void Tint(Renderer r, Color c) { if (_mpb == null) _mpb = new MaterialPropertyBlock(); _mpb.SetColor("_Color", c); r.SetPropertyBlock(_mpb); }

        /// <summary>Texts and bars face the camera, whatever its yaw. Runs after the camera moved.</summary>
        public void Billboard()
        {
            for (int i = Faces.Count - 1; i >= 0; i--)
            {
                if (Faces[i] == null) Faces.RemoveAt(i); // a floating damage number that expired, or an object destroyed with its match
                else Faces[i].rotation = Cam.transform.rotation;
            }
        }

        public void DestroyMaterials() { foreach (var m in _mats.Values) Object.Destroy(m); }

        public SpriteRenderer AddBar(Transform parent, Vector3 local, Vector3 scale, Color c, int order)
        {
            if (_white == null) _white = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4);
            var go = new GameObject("bar");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.transform.localScale = scale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = _white; sr.sharedMaterial = Host.sprite; sr.color = c; sr.sortingOrder = order;
            return sr;
        }

        public TextMesh AddText(Transform parent, string s, Vector3 local, float size, Color c)
        {
            var go = new GameObject("text");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.transform.rotation = Cam.transform.rotation; Faces.Add(go.transform);
            var t = go.AddComponent<TextMesh>();
            t.font = Host.font; t.fontSize = 64; t.characterSize = size; t.anchor = TextAnchor.MiddleCenter;
            t.text = s; t.color = c;
            go.GetComponent<MeshRenderer>().sharedMaterial = Host.font.material;
            return t;
        }
    }
}
