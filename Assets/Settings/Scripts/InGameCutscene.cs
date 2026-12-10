using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Video;

public class InGameCutscene : MonoBehaviour
{
    [Header("Vídeo")]
    [SerializeField] private VideoPlayer videoPlayer;
    [SerializeField] private GameObject videoScreen;      // Canvas/RawImage onde o vídeo aparece
    [SerializeField] private bool allowSkip = true;
    [SerializeField] private KeyCode skipKey = KeyCode.Escape;

    [Header("Bloqueio")]
    [SerializeField] private bool freezeWithTimeScale = true;
    [Tooltip("Scripts a desativar durante a cutscene (movimento do player, IA dos inimigos, etc.)")]
    [SerializeField] private Behaviour[] componentsToDisable;

    [Header("Eventos")]
    public UnityEvent onCutsceneEnd;

    private bool playing;
    private bool videoFinished;
    private float previousTimeScale = 1f;

    private void Awake()
    {
        if (videoScreen != null) videoScreen.SetActive(false);
        videoPlayer.playOnAwake = false;
        videoPlayer.isLooping = false;
        videoPlayer.loopPointReached += _ => videoFinished = true;
    }

    // Ligar ao onWin do HackingMinigame
    public void PlayCutscene()
    {
        if (playing) return;
        StartCoroutine(CutsceneRoutine());
    }

    private IEnumerator CutsceneRoutine()
    {
        playing = true;
        videoFinished = false;

        Freeze(true);
        videoScreen.SetActive(true);

        videoPlayer.Prepare();
        while (!videoPlayer.isPrepared) yield return null;

        videoPlayer.Play();

        while (!videoFinished)
        {
            if (allowSkip && Input.GetKeyDown(skipKey)) break;
            yield return null;
        }

        videoPlayer.Stop();
        videoScreen.SetActive(false);
        Freeze(false);

        playing = false;
        onCutsceneEnd.Invoke();
    }

    private void Freeze(bool freeze)
    {
        if (freezeWithTimeScale)
        {
            if (freeze)
            {
                previousTimeScale = Time.timeScale;
                Time.timeScale = 0f;
            }
            else
            {
                Time.timeScale = previousTimeScale;
            }
        }

        foreach (var c in componentsToDisable)
        {
            if (c != null) c.enabled = !freeze;
        }
    }
}