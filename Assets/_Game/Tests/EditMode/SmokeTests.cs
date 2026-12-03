using NUnit.Framework;
using StandingWave.Core;
using StandingWave.Gameplay;
using UnityEngine;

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

        [Test]
        public void SkyMaterial_ReturnsRuntimeClone()
        {
            var source = Resources.Load<Material>("Sky");

            Assert.IsNotNull(source);
            Assert.AreNotSame(source, MaterialLib.Sky());
        }
    }
}
