using System.Collections;
using NUnit.Framework;
using StandingWave.Core;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StandingWave.Tests
{
    public class BootSmokeTest
    {
        [UnityTest]
        public IEnumerator Boot_LoadsMenu()
        {
            SceneManager.LoadScene(SceneNames.Boot);
            yield return null;
            yield return null;
            yield return null;
            Assert.AreEqual(SceneNames.Menu, SceneManager.GetActiveScene().name);
        }
    }
}
