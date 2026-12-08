using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(AudioSource))]
public class ObjectInteraction : MonoBehaviour
{
    [Header("Referências")]
    public Transform player;
    public Image interactionImage;

    [Header("Configurações")]
    public float interactionDistance = 3f;

    [Header("Som")]
    public AudioClip interactionSound;
    [Range(0f, 1f)]
    public float soundVolume = 1f;

    private bool imageOpen;
    private AudioSource audioSource;

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        audioSource.playOnAwake = false;
    }

    private void Start()
    {
        interactionImage.gameObject.SetActive(false);
    }

    private void Update()
    {
        float distance = Vector3.Distance(player.position, transform.position);

        if (distance <= interactionDistance && !imageOpen && Input.GetKeyDown(KeyCode.F))
        {
            interactionImage.gameObject.SetActive(true);
            imageOpen = true;
            PlaySound();
        }

        if (imageOpen && Input.GetKeyDown(KeyCode.Escape))
        {
            interactionImage.gameObject.SetActive(false);
            imageOpen = false;
        }
    }

    private void PlaySound()
    {
        if (interactionSound != null)
        {
            audioSource.PlayOneShot(interactionSound, soundVolume);
        }
    }
}