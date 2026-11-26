using ArenaDecision.Live;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace ArenaDecision.EditorTests
{
    public class BoardNavigationTests
    {
        private static readonly Rect Board = Rect.MinMaxRect(0.2f, 0.3f, 0.8f, 0.9f);

        [Test]
        public void EasedZoomKeepsTheBoardPointUnderThePointer()
        {
            var pointer = new Vector2(0.67f, 0.7f);
            var view = BoardFraming.Fitted;
            var point = view.ToFittedViewport(pointer);
            foreach (float zoom in new[] { 1.05f, 1.3f, 2f, 4f, 2f, 1f })
            {
                view = view.ZoomAt(zoom, pointer, Board);
                Assert.That(view.ToFittedViewport(pointer).x, Is.EqualTo(point.x).Within(0.000001f));
                Assert.That(view.ToFittedViewport(pointer).y, Is.EqualTo(point.y).Within(0.000001f));
            }
        }

        [Test]
        public void ZoomAndPanClampToTheBoard()
        {
            var view = BoardFraming.Fitted.ZoomAt(10f, Board.center, Board);
            Assert.AreEqual(4f, view.Zoom);
            var min = view.Drag(Vector2.one * 10f, Board);
            var max = view.Drag(Vector2.one * -10f, Board);
            Assert.That(min.Offset.x, Is.EqualTo(-0.225f).Within(0.000001f));
            Assert.That(min.Offset.y, Is.EqualTo(-0.15f).Within(0.000001f));
            Assert.That(max.Offset.x, Is.EqualTo(0.225f).Within(0.000001f));
            Assert.That(max.Offset.y, Is.EqualTo(0.3f).Within(0.000001f));
            Assert.IsTrue(Board.Contains(min.ToFittedViewport(Board.center)));
            Assert.IsTrue(Board.Contains(max.ToFittedViewport(Board.center)));
        }

        [Test]
        public void ZoomingOutFromAPannedViewRestoresTheFittedPose()
        {
            var view = BoardFraming.Fitted.ZoomAt(3f, Board.center, Board).Drag(Vector2.one * 0.3f, Board);
            var reset = view.ZoomAt(0f, new Vector2(0.6f, 0.7f), Board);
            Assert.AreEqual(1f, reset.Zoom);
            Assert.AreEqual(Vector2.zero, reset.Offset);
            Assert.AreEqual(BoardFraming.Fitted, reset.Drag(Vector2.one, Board));
        }

        [TestCase(900f, 169f, false)]
        [TestCase(900f, 400f, true)]
        [TestCase(900f, 880f, false)]
        [TestCase(-1f, 400f, false)]
        public void BoardAreaStaysBetweenScoreboardAndCard(float x, float y, bool expected)
        {
            var middle = Rect.MinMaxRect(0f, 170f, 1920f, 730f);
            Assert.AreEqual(expected, HudView.IsBoardArea(new Vector2(x, y), middle, null, null));
        }

        [Test]
        public void PickingAnOverlayOrControlBlocksBoardInput()
        {
            var middle = Rect.MinMaxRect(0f, 170f, 1920f, 730f);
            var root = new VisualElement();
            var area = new VisualElement();
            root.Add(area);
            var notice = new Label();
            area.Add(notice);
            var modal = new VisualElement();
            root.Add(modal);

            var point = new Vector2(500f, 400f);
            Assert.IsTrue(HudView.IsBoardArea(point, middle, root, area));
            Assert.IsTrue(HudView.IsBoardArea(point, middle, area, area));
            Assert.IsFalse(HudView.IsBoardArea(point, middle, notice, area));
            Assert.IsFalse(HudView.IsBoardArea(point, middle, modal, area));
        }
    }
}
