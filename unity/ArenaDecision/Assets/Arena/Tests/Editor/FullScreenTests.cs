using ArenaDecision.Live;
using NUnit.Framework;

namespace ArenaDecision.EditorTests
{
    public class FullScreenTests
    {
        [Test] public void PlainLaunch_Forces() => Assert.IsTrue(ArenaBootstrap.ShouldForceFullScreen(false, new[] { "app" }));
        [Test] public void BatchMode_DoesNot() => Assert.IsFalse(ArenaBootstrap.ShouldForceFullScreen(true, new[] { "app" }));

        [TestCase("-screen-width")]
        [TestCase("-screen-height")]
        [TestCase("-screen-fullscreen")]
        [TestCase("-window-mode")]
        public void ExplicitSize_DoesNot(string arg) => Assert.IsFalse(ArenaBootstrap.ShouldForceFullScreen(false, new[] { "app", arg, "1" }));
    }
}
