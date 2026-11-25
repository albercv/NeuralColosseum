using System.Linq;
using ArenaDecision.Live;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ArenaDecision.EditorTests
{
    public class BoardViewTests
    {
        // Golden values: editing the hash constants would silently reshuffle the look of every map.
        [Test] public void Hash_GoldenValues()
        {
            Assert.AreEqual(191930, BoardStyle.Hash(1, 1));
            Assert.AreEqual(281522, BoardStyle.Hash(5, 9));
            Assert.AreEqual(514712, BoardStyle.Hash(13, 2));
            Assert.AreEqual(2, BoardStyle.Pick(1, 1, 4));
            Assert.AreEqual(0, BoardStyle.Pick(13, 2, 4));
        }

        [Test] public void Pick_DiffersBetweenCellsAndStaysInRange()
        {
            Assert.AreNotEqual(BoardStyle.Pick(13, 2, 4), BoardStyle.Pick(1, 1, 4));
            for (int x = 0; x < 20; x++) for (int y = 0; y < 20; y++) Assert.That(BoardStyle.Pick(x, y, 4), Is.InRange(0, 3));
        }

        // Every obstacle model, after its BoardArt scale, fills at most one cell (+2 cm of mesh slack) and is at most 1.25 tall; its footprint is centred by BoardView.Place.
        [Test] public void ObstacleScaleTable_FitsOneCell()
        {
            Assert.AreEqual(BoardStyle.ObstacleNames.Length, BoardStyle.ObstacleScale.Length);
            Assert.AreEqual(BoardStyle.ObstacleNames.Length, BoardStyle.ObstacleHeight.Length);
            for (int i = 0; i < BoardStyle.ObstacleNames.Length; i++)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/KayKit/Dungeon/" + BoardStyle.ObstacleNames[i] + ".fbx");
                Assert.IsNotNull(prefab, BoardStyle.ObstacleNames[i]);
                var go = Object.Instantiate(prefab);
                try
                {
                    float xz = BoardStyle.ObstacleScale[i];
                    go.transform.localScale = new Vector3(xz, BoardStyle.ObstacleHeight[i] * xz, xz);
                    var rs = go.GetComponentsInChildren<Renderer>();
                    var b = rs[0].bounds;
                    foreach (var r in rs) b.Encapsulate(r.bounds);
                    Assert.LessOrEqual(b.size.x, 1.02f, BoardStyle.ObstacleNames[i] + " width");
                    Assert.LessOrEqual(b.size.z, 1.02f, BoardStyle.ObstacleNames[i] + " depth");
                    Assert.LessOrEqual(b.size.y, 1.25f, BoardStyle.ObstacleNames[i] + " height");
                }
                finally { Object.DestroyImmediate(go); }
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
