using UnityEngine;
using UnityEngine.SceneManagement;

namespace StandingWave.Core
{
    /// <summary>Entry point of the Boot scene: initialises global settings, then loads the Menu.</summary>
    public sealed class GameBoot : MonoBehaviour
    {
        [SerializeField] int targetFrameRate = 0;

        void Awake()
        {
            Application.targetFrameRate = targetFrameRate;
            QualitySettings.vSyncCount = 1;
            DontDestroyOnLoad(gameObject);
        }

        void Start()
        {
            SceneManager.LoadScene(SceneNames.Menu);
        }
    }
}
