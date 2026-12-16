using UIFeedback;
using UnityEngine;
using UnityEngine.SceneManagement;

public class MM_Manager : MonoBehaviour
{
    public void PlayButtonRequested()
    {
        UIScreenFader.Out(() => SceneManager.LoadScene(1), UISound.Start);
    }

    public void ExitButtonRequested()
    {
        UIScreenFader.Out(() =>
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        });
    }
}
