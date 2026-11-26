using System;
using System.IO;
using ArenaDecision.Core.Game;
using ArenaDecision.Live;
using ArenaDecision.Storage;
using NUnit.Framework;
using UnityEngine.UIElements;

namespace ArenaDecision.EditorTests
{
    public class PointsModalTests
    {
        private string _db;
        [SetUp] public void Up() => _db = Path.Combine(Path.GetTempPath(), "pm-" + Guid.NewGuid().ToString("N") + ".db");
        [TearDown] public void Down() { foreach (var f in new[] { _db, _db + "-wal", _db + "-shm" }) if (File.Exists(f)) File.Delete(f); }

        private PointsModal Open(Action onClose = null) { var m = new PointsModal(_db, onClose); m.Open(); return m; }

        private string Raw(string key) { using (var s = new SqliteSettings(_db)) return s.Get(key); }

        [Test]
        public void Opens_WithDefaults_SaveEnabled()
        {
            var m = Open();
            CollectionAssert.AreEqual(new[] { "50", "50", "1", "50", "50", "150", "25", "50", "100" }, Array.ConvertAll(m.Fields, f => f.value));
            Assert.IsTrue(m.Save.enabledSelf);
        }

        [TestCase("")] [TestCase("abc")] [TestCase("-1")] [TestCase("1001")] [TestCase("1.5")]
        public void InvalidField_RedAndSaveDisabled(string bad)
        {
            var m = Open();
            m.Fields[1].value = bad; m.Validate();
            Assert.IsTrue(m.Fields[1].ClassListContains("points-bad"));
            Assert.IsFalse(m.Save.enabledSelf);
            m.Fields[1].value = "1000"; m.Validate();
            Assert.IsFalse(m.Fields[1].ClassListContains("points-bad"));
            Assert.IsTrue(m.Save.enabledSelf);
        }

        [Test]
        public void Reset_FillsDefaults_WithoutSaving()
        {
            var m = Open();
            m.Fields[0].value = "7"; m.Fields[1].value = "x";
            m.DoReset();
            Assert.AreEqual("50", m.Fields[0].value);
            Assert.IsTrue(m.Save.enabledSelf);
            Assert.IsNull(Raw("points.surviveEnd"));
        }

        [Test]
        public void Save_Persists_NewModalLoadsIt_AndCloses()
        {
            int closed = 0;
            var m = Open(() => closed++);
            for (int i = 0; i < m.Fields.Length; i++) m.Fields[i].value = (i + 3).ToString();
            m.DoSave();
            Assert.AreEqual(1, closed);
            CollectionAssert.AreEqual(new[] { "3", "4", "5", "6", "7", "8", "9", "10", "11" }, Array.ConvertAll(Open().Fields, f => f.value));
            Assert.AreEqual("3", Raw("points.surviveEnd"));
            Assert.AreEqual("8", Raw("points.chestTreasure"));
            Assert.AreEqual("9", Raw("points.pactPerRound"));
            Assert.AreEqual("10", Raw("points.alliance"));
            Assert.AreEqual("11", Raw("points.allianceFail"));
        }

        [Test]
        public void TreasureAndDiplomacyRows_AreLabelled_AndRangeChecked()
        {
            var m = Open();
            Assert.AreEqual(9, m.Fields.Length);
            m.Fields[5].value = "1000"; m.Validate();
            Assert.IsTrue(m.Save.enabledSelf);
            m.Fields[5].value = "1001"; m.Validate();
            Assert.IsTrue(m.Fields[5].ClassListContains("points-bad"));
            Assert.IsFalse(m.Save.enabledSelf);
            var labels = m.Root.Query<UnityEngine.UIElements.Label>(className: "points-label").ToList();
            Assert.AreEqual("Cofre: tesoro", labels[5].text);
            Assert.AreEqual("Seguir vivo al final", labels[0].text);
            Assert.AreEqual("Pacto (por ronda)", labels[6].text);
            Assert.AreEqual("Alianza contra el líder", labels[7].text);
            Assert.AreEqual("Incumplir la alianza", labels[8].text);
            m.Fields[5].value = "1000";
            m.Fields[8].value = "-1";
            Assert.IsFalse(m.Validate());
        }

        [Test]
        public void Save_StartsFromTheLoadedConfig_NothingElseIsReset()
        {
            using (var st = new SqliteSettings(_db)) { st.Set("points.crystal", "77"); st.Set("points.chestTreasure", "400"); }
            var m = Open();
            m.Fields[0].value = "9"; // only this one is edited
            m.DoSave();
            Assert.AreEqual("9", Raw("points.surviveEnd"));
            Assert.AreEqual("77", Raw("points.crystal"));
            Assert.AreEqual("400", Raw("points.chestTreasure"));
            Assert.AreEqual("50", Raw("points.kill"));
        }

        [Test]
        public void Cancel_DiscardsEdits()
        {
            int closed = 0;
            var m = Open(() => closed++);
            m.Fields[0].value = "999";
            m.DoCancel();
            Assert.AreEqual(1, closed);
            Assert.AreEqual("50", Open().Fields[0].value);
        }

        [Test]
        public void SaveWhileInvalid_DoesNothing()
        {
            int closed = 0;
            var m = Open(() => closed++);
            m.Fields[2].value = "zz"; m.Validate();
            m.DoSave();
            Assert.AreEqual(0, closed);
            Assert.IsNull(Raw("points.damage"));
        }

        [Test]
        public void IsOpen_TracksOpenAndClose()
        {
            var m = new PointsModal(_db, null);
            Assert.IsFalse(m.IsOpen);
            m.Open(); Assert.IsTrue(m.IsOpen);
            m.DoCancel(); Assert.IsFalse(m.IsOpen);
        }

        [Test]
        public void StoredBadValue_ShowsDefault_AndZeroIsAccepted()
        {
            using (var st = new SqliteSettings(_db)) { st.Set("points.crystal", "5000"); st.Set("points.kill", "abc"); }
            var m = Open();
            Assert.AreEqual("50", m.Fields[1].value); Assert.AreEqual("50", m.Fields[3].value);
            Assert.IsTrue(m.Save.enabledSelf);
            m.Fields[0].value = "0"; m.Validate();
            Assert.IsTrue(m.Save.enabledSelf);
        }

        [Test]
        public void UnreadableDb_OpensWithDefaultsAndMessage_SaveKeepsOpen()
        {
            var m = new PointsModal(Path.GetTempPath(), null); // a directory is not a database file
            m.Open();
            StringAssert.StartsWith("No se pudieron leer", m.Message);
            Assert.AreEqual("50", m.Fields[0].value);
            m.DoSave();
            StringAssert.StartsWith("No se pudieron guardar", m.Message);
            Assert.IsTrue(m.IsOpen);
        }
    }
}
