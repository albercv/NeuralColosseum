using System.Collections.Concurrent;
using ArenaDecision.Live;
using NUnit.Framework;

namespace ArenaDecision.EditorTests
{
    public class EventPlayerTests
    {
        [Test]
        public void TryDequeueCurrent_DropsItemsOfOldGenerations()
        {
            var q = new ConcurrentQueue<LiveItem>();
            q.Enqueue(new LiveItem { Gen = 1, Text = "old" });
            q.Enqueue(new LiveItem { Gen = 2, Text = "old2" });
            q.Enqueue(new LiveItem { Gen = 3, Text = "now" });
            q.Enqueue(new LiveItem { Gen = 3, Text = "now2" });
            q.Enqueue(new LiveItem { Gen = 2, Text = "late" });
            Assert.IsTrue(EventPlayer.TryDequeueCurrent(q, 3, out var it));
            Assert.AreEqual("now", it.Text);
            Assert.IsTrue(EventPlayer.TryDequeueCurrent(q, 3, out it));
            Assert.AreEqual("now2", it.Text);
            Assert.IsFalse(EventPlayer.TryDequeueCurrent(q, 3, out it)); // the late item of the old match is dropped, not returned
            Assert.IsNull(it);
            Assert.IsTrue(q.IsEmpty);
        }

        [Test]
        public void BoardLabels_FollowCoordName()
        {
            for (int x = 0; x < 20; x++)
            for (int y = 0; y < 20; y++)
                Assert.AreEqual(new ArenaDecision.Core.Grid.Coord(x, y), ArenaDecision.Core.Grid.Coord.Parse(ArenaView.ColumnLabel(x) + ArenaView.RowLabel(y)));
        }
    }
}
