using System.Collections;
using NUnit.Framework;
using StandingWave.Core;
using StandingWave.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StandingWave.Tests
{
    public class BootSmokeTest
    {
        static IEnumerator WaitFor(System.Func<bool> cond, float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!cond() && Time.realtimeSinceStartup < end) yield return null;
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Boot_LoadsMenu_WithoutErrors()
        {
            SceneManager.LoadScene(SceneNames.Boot);
            yield return WaitFor(() => SceneManager.GetActiveScene().name == SceneNames.Menu, 60f);
            Assert.AreEqual(SceneNames.Menu, SceneManager.GetActiveScene().name);
            yield return new WaitForSeconds(1f);
        }

        /// <summary>Start a run, let the scripted bot play Movement 1 at 4x, and require a clean clear with no error logs.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator Run_ClearsMovementOne_WithScriptedBot()
        {
            RunRequest.Pending = new RunRequest { Seed = 12345 };
            SceneManager.LoadScene(SceneNames.Game);
            GameController ctl = null;
            yield return WaitFor(() => (ctl = Object.FindAnyObjectByType<GameController>()) != null && ctl.S != null && ctl.S.Tuner != null, 90f);
            Assert.IsNotNull(ctl, "game bootstrapped");
            TunerBot.Attach(ctl.S, 1f);
            ctl.S.Feel.DebugScale = 4f;
            ctl.S.Tuner.Health = ctl.S.Tuner.MaxHealth = 20;       // the smoke test checks the loop, not the difficulty
            yield return WaitFor(() => ctl.S.Phase == Phase.Pick || ctl.S.Phase == Phase.Dead, 200f);
            Assert.AreEqual(Phase.Pick, ctl.S.Phase, "Movement 1 cleared and the tuning pick opened");
            Assert.Greater(ctl.S.Kills, 0);
            Assert.AreEqual(3, ctl.Offers.Length);
            ctl.ChooseTuning(0);
            yield return null;
            Assert.AreEqual(2, ctl.S.Movement.Index, "advanced to Movement 2");
            Time.timeScale = 1f;
        }
    }
}
