using StandingWave.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace StandingWave.UI
{
    /// <summary>Placeholder until the real menu (M8): any key or button starts the Game scene.</summary>
    public sealed class MenuStub : MonoBehaviour
    {
        void Update()
        {
            var kb = Keyboard.current;
            var pad = Gamepad.current;
            bool pressed = (kb != null && kb.anyKey.wasPressedThisFrame)
                        || (pad != null && pad.buttonSouth.wasPressedThisFrame);
            if (pressed) SceneManager.LoadScene(SceneNames.Game);
        }
    }
}
