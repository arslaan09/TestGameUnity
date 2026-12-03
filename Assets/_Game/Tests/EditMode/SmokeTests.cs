using NUnit.Framework;
using StandingWave.Core;

namespace StandingWave.Tests
{
    public class SmokeTests
    {
        [Test]
        public void SceneNames_AreDistinct()
        {
            var names = new[] { SceneNames.Boot, SceneNames.Menu, SceneNames.Game, SceneNames.WaveLab };
            CollectionAssert.AllItemsAreUnique(names);
        }
    }
}
