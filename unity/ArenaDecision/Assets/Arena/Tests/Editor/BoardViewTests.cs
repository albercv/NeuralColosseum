using System.Linq;
using ArenaDecision.Live;
using NUnit.Framework;

namespace ArenaDecision.EditorTests
{
    public class BoardViewTests
    {
        [Test] public void Pick_IsDeterministicAndInRange()
        {
            for (int x = 0; x < 20; x++) for (int y = 0; y < 20; y++)
            {
                int p = BoardStyle.Pick(x, y, 4);
                Assert.AreEqual(p, BoardStyle.Pick(x, y, 4));
                Assert.That(p, Is.InRange(0, 3));
            }
        }

        [Test] public void Pick_UsesEveryVariant() =>
            Assert.AreEqual(4, Enumerable.Range(0, 400).Select(i => BoardStyle.Pick(i % 20, i / 20, 4)).Distinct().Count());

        [Test] public void FloorTones_AlternateBetweenNeighbours()
        {
            Assert.AreNotEqual(BoardStyle.ToneA(3, 4), BoardStyle.ToneA(4, 4));
            Assert.AreNotEqual(BoardStyle.ToneA(3, 4), BoardStyle.ToneA(3, 5));
            Assert.AreEqual(BoardStyle.ToneA(3, 4), BoardStyle.ToneA(4, 5));
        }

        [Test] public void EdgeLabels_ExistAndAreDistinctFor20x20()
        {
            var cols = Enumerable.Range(0, 20).Select(ArenaView.ColumnLabel).ToArray();
            var rows = Enumerable.Range(0, 20).Select(ArenaView.RowLabel).ToArray();
            Assert.That(cols.Concat(rows), Has.None.Empty);
            Assert.AreEqual(20, cols.Distinct().Count());
            Assert.AreEqual(20, rows.Distinct().Count());
        }
    }
}
