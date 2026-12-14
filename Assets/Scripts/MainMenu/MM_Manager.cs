using UIFeedback;
using UnityEngine;
using UnityEngine.SceneManagement;

public class MM_Manager : MonoBehaviour
{
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        
    }

    public void PlayButtonRequested()
    {
        UIScreenFader.Out(() => SceneManager.LoadScene(1), UISound.Start);
    }
    // Update is called once per frame
    void Update()
    {
        
    }
}
