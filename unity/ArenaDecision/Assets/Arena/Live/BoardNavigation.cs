using System.Runtime.CompilerServices;
using UnityEngine;

[assembly: InternalsVisibleTo("ArenaDecision.EditorTests")]

namespace ArenaDecision.Live
{
    // Offset is in fitted viewport units, relative to the centre of the camera.
    internal readonly struct BoardFraming
    {
        private static readonly Vector2 Centre = Vector2.one * 0.5f;
        public static readonly BoardFraming Fitted = new BoardFraming(1f, Vector2.zero);
        public readonly float Zoom;
        public readonly Vector2 Offset;

        private BoardFraming(float zoom, Vector2 offset) { Zoom = zoom; Offset = offset; }

        public static float ClampZoom(float zoom) => Mathf.Clamp(zoom, 1f, 4f);

        public Vector2 ToFittedViewport(Vector2 pointer) => Centre + Offset + (pointer - Centre) / Zoom;

        public BoardFraming ZoomAt(float zoom, Vector2 pointer, Rect board)
        {
            zoom = ClampZoom(zoom);
            return Clamp(zoom, Offset + (pointer - Centre) * (1f / Zoom - 1f / zoom), board);
        }

        public BoardFraming Drag(Vector2 delta, Rect board) => Clamp(Zoom, Offset - delta / Zoom, board);

        private static BoardFraming Clamp(float zoom, Vector2 offset, Rect board)
        {
            // Pan towards the fitted board's edges, with no travel when fully zoomed out.
            float travel = 1f - 1f / zoom;
            var min = (board.min - Centre) * travel;
            var max = (board.max - Centre) * travel;
            return new BoardFraming(zoom, new Vector2(Mathf.Clamp(offset.x, min.x, max.x), Mathf.Clamp(offset.y, min.y, max.y)));
        }
    }

    internal sealed class BoardNavigation
    {
        private const float ScrollRate = 0.09f, ZoomResponse = 20f;
        private const float DoubleClickTime = 0.32f, ClickSlop = 8f;

        public BoardFraming View { get; private set; } = BoardFraming.Fitted;
        private float _target = 1f, _lastClickAt = float.NegativeInfinity;
        private Vector2 _anchor, _pressAt, _previous, _lastClick;
        private bool _pressed, _dragging;

        public void Reset()
        {
            View = BoardFraming.Fitted;
            StopInput();
        }

        public void StopInput()
        {
            _target = View.Zoom;
            _pressed = _dragging = false;
            _lastClickAt = float.NegativeInfinity;
        }

        public void Refit(Rect board) => View = View.Drag(Vector2.zero, board);

        public void Poll(Camera cam, HudView hud, Rect board)
        {
            Vector2 mouse = Input.mousePosition;
            var pointer = (Vector2)cam.ScreenToViewportPoint(mouse);
            bool overViewport = hud.IsBoardArea(mouse);
            bool overBoard = overViewport && board.Contains(View.ToFittedViewport(pointer));
            if (!overViewport || (!overBoard && !_pressed)) { StopInput(); return; }

            if (overBoard && (Input.GetKeyDown(KeyCode.Alpha0) || Input.GetKeyDown(KeyCode.Keypad0)))
            {
                Reset();
                return;
            }
            if (overBoard && Input.GetMouseButtonDown(0))
            {
                _pressed = true;
                _pressAt = mouse;
                _previous = pointer;
                _target = View.Zoom;
            }
            if (_pressed)
            {
                if (!_dragging && (mouse - _pressAt).sqrMagnitude > ClickSlop * ClickSlop)
                {
                    _dragging = true;
                    _lastClickAt = float.NegativeInfinity;
                }
                bool held = Input.GetMouseButton(0);
                if (held && _dragging)
                    View = View.Drag(pointer - _previous, board);
                _previous = pointer;
                if (!held)
                {
                    if (overBoard && !_dragging && Input.GetMouseButtonUp(0)) Click(mouse, Time.unscaledTime);
                    _pressed = _dragging = false;
                }
                return;
            }

            float scroll = Input.mouseScrollDelta.y;
            if (scroll != 0f)
            {
                _anchor = pointer;
                _target = BoardFraming.ClampZoom(_target * Mathf.Exp(scroll * ScrollRate));
                _lastClickAt = float.NegativeInfinity;
            }
            if (_target == View.Zoom) return;
            float zoom = Mathf.Lerp(View.Zoom, _target, 1f - Mathf.Exp(-ZoomResponse * Time.unscaledDeltaTime));
            View = View.ZoomAt(Mathf.Abs(zoom - _target) < 0.001f ? _target : zoom, _anchor, board);
        }

        private void Click(Vector2 mouse, float now)
        {
            if (now - _lastClickAt <= DoubleClickTime && (mouse - _lastClick).sqrMagnitude <= ClickSlop * ClickSlop)
                Reset();
            else { _lastClick = mouse; _lastClickAt = now; }
        }
    }
}
