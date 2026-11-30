using UnityEngine;
using UnityEngine.SceneManagement;

namespace ArenaGameplay
{
    /// <summary>
    /// Handles Play and Quit actions in the Main Menu scene.
    /// </summary>
    public class MainMenuManager : MonoBehaviour
    {
        [Header("Scene Navigation")]
        [SerializeField] private int gameplaySceneIndex = 1;

        public void PlayGame()
        {
            SceneManager.LoadScene(gameplaySceneIndex);
        }

        public void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
