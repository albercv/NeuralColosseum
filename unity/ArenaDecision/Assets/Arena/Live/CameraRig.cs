using ArenaDecision.Core.Grid;
using UnityEngine;

namespace ArenaDecision.Live
{
    /// <summary>Diamond overview, north-up player view, layout-driven fit/refit, and the eased camera application.</summary>
    internal sealed class CameraRig
    {
        // HUD sizes in UI reference px (1920x1080 reference): estimates until HudView reports the measured layout through Refit.
        private const float TopRef = 110f, TopRef2Rows = 170f, CardRef = 225f, PanelRef = 608f; // PanelRef: choice panel 600 + 8 margin
        private const float CamTime = 0.6f, PlayerPitch = 50f, PlayerCells = 7.5f; // 7 cells around the fighter + half of its own

        private struct Pose { public Vector3 Pos; public Quaternion Rot; public float Size; }

        private readonly ViewKit _k;
        private readonly FighterView _fighters;
        private readonly BoardNavigation _navigation = new BoardNavigation();
        private ArenaMap _map;
        private bool _twoRows, _dock;
        private int _maxName; // longest nameplate in characters
        private float _topF = -1, _bottomF = -1, _panelF = -1; // measured HUD fractions of the screen; -1 = not measured yet
        private Quaternion _overviewRot = Quaternion.identity;
        private bool _rotKnown;
        private Pose _over, _from;
        private Rect _boardBounds;
        private int _follow = -1; // fighter the camera follows (player view), -1 = overview
        private float _t0 = -99, _shakeT0 = -99, _shakeDur = 0.25f, _shakeAmp;

        public CameraRig(ViewKit kit, FighterView fighters) { _k = kit; _fighters = fighters; }

        private Camera Cam => _k.Cam;

        /// <summary>Before the board is built: labels are created facing the scene's isometric rotation, never a player view.</summary>
        public void ResetRotation()
        {
            if (!_rotKnown) { _overviewRot = Cam.transform.rotation; _rotKnown = true; }
            Cam.transform.rotation = _overviewRot;
        }

        public void Clear()
        {
            _follow = -1;
            _t0 = _shakeT0 = -99f;
            _navigation.Reset();
            Apply();
            _map = null;
        }

        public void PollBoard(HudView hud, bool matchOnScreen)
        {
            // Leave the human's following camera and its transition to the existing rig.
            bool overview = matchOnScreen && _map != null && _follow < 0 && Time.time - _t0 >= CamTime;
            hud.ShowBoardHint(overview);
            if (overview && Application.isFocused) _navigation.Poll(Cam, hud, _boardBounds);
            else _navigation.StopInput();
        }

        /// <summary>A short camera jolt (heavy strike): an offset applied on top of the fitted pose each frame, so the fit itself never moves.</summary>
        public void Shake(float amp, float dur, float now) { _shakeAmp = amp; _shakeDur = dur; _shakeT0 = now; }

        public void Setup(ArenaMap map, string[] names, bool dockRight)
        {
            _t0 = -99;
            _map = map; _twoRows = names.Length > 4; _dock = dockRight;
            _maxName = 0;
            foreach (var n in names) _maxName = Mathf.Max(_maxName, n.Length); // nickname only
            FitCamera();
        }

        /// <summary>HudView layout changed: fractions of the screen taken by the scoreboard (top), the model card (bottom) and the choice panel (right, only used while a human is seated).</summary>
        public void Refit(float top, float bottom, float panel)
        {
            if (top > 0) _topF = top;
            if (bottom > 0) _bottomF = bottom;
            if (panel > 0) _panelF = panel;
            if (_map != null) FitCamera();
        }

        public void MoveCamera(int follow)
        {
            if (_map == null || _follow == follow) return;
            _from = new Pose { Pos = Cam.transform.position, Rot = Cam.transform.rotation, Size = Cam.orthographicSize };
            _follow = follow; _t0 = Time.time;
        }

        public void Snap(int follow)
        {
            _follow = follow;
            _t0 = _shakeT0 = -99f;
            Apply();
        }

        /// <summary>Camera for a point of the ground: the screen area the HUD leaves free is centred on it (plus `above` for what stands over the ground).</summary>
        private Pose Frame(Vector3 centre, Quaternion rot, float size, float above, float top, float bottom, float panel)
        {
            float lift = 0.5f - (top + 1f - bottom) / 2f; // the free band's centre is above (+) or below the screen centre
            var fwd = rot * Vector3.forward;
            return new Pose
            {
                Rot = rot, Size = size,
                Pos = centre - fwd * 40f + rot * Vector3.up * (above / 2f - lift * 2f * size) + rot * Vector3.right * (panel * size * Cam.aspect),
            };
        }

        private void HudFractions(out float top, out float bottom, out float panel)
        {
            float w = Mathf.Max(1, Screen.width), h = Mathf.Max(1, Screen.height);
            float scale = Mathf.Sqrt(w * h / (1920f * 1080f)); // UI scale of PanelSettings: reference 1920x1080, match 0.5
            top = _topF >= 0 ? _topF : (_twoRows ? TopRef2Rows : TopRef) * scale / h;
            bottom = _bottomF >= 0 ? _bottomF : CardRef * scale / h;
            panel = !_dock ? 0f : _panelF >= 0 ? _panelF : PanelRef * scale / w; // fraction of the screen width under the choice panel
        }

        /// <summary>Overview: orthographic camera (rotation set by the scene, 30°/45°) framing the board in the screen area the HUD leaves free: below the scoreboard, above the card and left of the choice panel.</summary>
        private void FitCamera()
        {
            var map = _map;
            HudFractions(out float top, out float bottom, out float panel);
            float side = Mathf.Max(map.Size, map.Height) + 2f;    // + coordinate labels and the north marker
            const float above = ChestView.KeyTop + 0.05f;            // nameplates (and a carried key over them) stand above the ground: extra height on top only
            float needV = 0.7071f * side + above;
            float orthoV = needV / (2f * (1f - top - bottom));
            float halfPlate = 0.135f * _maxName;                   // half the widest nameplate: ~0.27 world units per character
            float orthoH = (0.7071f * side + halfPlate) / (Cam.aspect * (1f - panel));
            float size = Mathf.Max(orthoV, orthoH) * 1.03f;
            var centre = new Vector3((map.Size - 1) / 2f, 0.5f, (map.Height - 1) / 2f);
            _over = Frame(centre, _overviewRot, size, above, top, bottom, panel);

            // Project the board and its edge labels into the fitted viewport for hit testing and pan limits.
            var inverse = Quaternion.Inverse(_over.Rot);
            var at = inverse * (centre - _over.Pos);
            var x = inverse * (Vector3.right * (map.Size / 2f + 0.5f));
            var z = inverse * (Vector3.forward * (map.Height / 2f + 0.5f));
            var scale = new Vector2(1f / (2f * size * Cam.aspect), 1f / (2f * size));
            var mid = Vector2.one * 0.5f + Vector2.Scale(at, scale);
            var half = Vector2.Scale(new Vector2(Mathf.Abs(x.x) + Mathf.Abs(z.x), Mathf.Abs(x.y) + Mathf.Abs(z.y)), scale);
            _boardBounds = new Rect(mid - half, 2f * half);
            _navigation.Refit(_boardBounds);
            Apply();
        }

        private Pose OverviewPose()
        {
            var view = _navigation.View;
            var offset = view.Offset * (2f * _over.Size);
            return new Pose
            {
                Pos = _over.Pos + _over.Rot * new Vector3(offset.x * Cam.aspect, offset.y, 0f),
                Rot = _over.Rot,
                Size = _over.Size / view.Zoom,
            };
        }

        private Pose PlayerPose()
        {
            HudFractions(out float top, out float bottom, out float panel);
            float sin = Mathf.Sin(PlayerPitch * Mathf.Deg2Rad);
            const float plate = FighterView.PlateHeight; // the northern row's nameplates stand this high: room in the size, the ground stays centred
            float size = Mathf.Max((PlayerCells * sin * 1.03f + plate * Mathf.Cos(PlayerPitch * Mathf.Deg2Rad)) / (1f - top - bottom), PlayerCells / (Cam.aspect * (1f - panel)) * 1.03f); // ≥ 7 cells each way in the free area
            var at = _fighters.PositionOf(_follow);
            return Frame(new Vector3(at.x, 0f, at.z), Quaternion.Euler(PlayerPitch, 0f, 0f), size, 0f, top, bottom, panel);
        }

        /// <summary>Eases the camera towards its goal (overview, or the followed fighter, which keeps moving).</summary>
        public void Apply()
        {
            if (_map == null) return;
            var goal = _follow >= 0 && _follow < _fighters.Count ? PlayerPose() : OverviewPose();
            float m = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Time.time - _t0) / CamTime));
            var t = Cam.transform;
            if (m >= 1f) { t.SetPositionAndRotation(goal.Pos, goal.Rot); Cam.orthographicSize = goal.Size; }
            else
            {
                t.SetPositionAndRotation(Vector3.Lerp(_from.Pos, goal.Pos, m), Quaternion.Slerp(_from.Rot, goal.Rot, m));
                Cam.orthographicSize = Mathf.Lerp(_from.Size, goal.Size, m);
            }
            float k = 1f - (Time.time - _shakeT0) / _shakeDur;
            if (k > 0f) t.position += (t.right * Mathf.Sin(Time.time * 90f) + t.up * Mathf.Cos(Time.time * 70f)) * (_shakeAmp * k);
        }
    }
}
