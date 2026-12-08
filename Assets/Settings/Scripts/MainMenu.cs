using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenu : MonoBehaviour
{
    [SerializeField] private Animator transitionAnimator;
    [SerializeField] private float transitionTime = 2f;

    public void PlayGame()
    {
        StartCoroutine(LoadSceneWithFade(SceneManager.GetActiveScene().buildIndex + 1));
    }

    private IEnumerator LoadSceneWithFade(int sceneIndex)
    {
        transitionAnimator.SetTrigger("Start");

        yield return new WaitForSeconds(transitionTime);

        SceneManager.LoadScene(sceneIndex);
    }

    public void QuitGame()
    {
        Application.Quit();
    }
}