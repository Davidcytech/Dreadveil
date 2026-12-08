using System.Collections;
using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class MinaProximidade : MonoBehaviour
{
    public float triggerRadius = 3f;
    public float explosionRadius = 4f;
    public float fuseTime = 0.5f;
    public float damage = 10000f;

    [Header("Som")]
    public AudioClip beepClip;
    public float beepInterval = 3f;
    public float hearRadius = 5f;       // a partir daqui comeca a ouvir-se
    [Range(0f, 1f)]
    public float maxVolume = 1f;        // volume quando o player esta mesmo em cima
    public AnimationCurve volumeCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);
    // eixo X: 0 = longe (hearRadius), 1 = perto (na mina) | eixo Y: volume (0 a 1)

    private bool triggered;
    private AudioSource audioSource;

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;  // 2D: o volume e controlado so pelo codigo
    }

    private void Start()
    {
        StartCoroutine(BeepLoop());
    }

    private void Update()
    {
        if (triggered)
        {
            return;
        }

        if (GetPlayerDistance(triggerRadius) >= 0f)
        {
            StartCoroutine(Explosion());
        }
    }

    private IEnumerator BeepLoop()
    {
        while (!triggered)
        {
            float distance = GetPlayerDistance(hearRadius);

            // distance < 0 significa que o player nao esta no raio
            if (beepClip != null && distance >= 0f)
            {
                // 0 = no limite do raio, 1 = em cima da mina
                float closeness = 1f - Mathf.Clamp01(distance / hearRadius);
                float volume = volumeCurve.Evaluate(closeness) * maxVolume;

                audioSource.PlayOneShot(beepClip, volume);
            }
            yield return new WaitForSeconds(beepInterval);
        }
    }

    // devolve a distancia ao player se ele estiver dentro do raio, ou -1 se nao estiver
    private float GetPlayerDistance(float radius)
    {
        Collider[] hits = Physics.OverlapSphere(transform.position, radius);
        foreach (Collider col in hits)
        {
            Player p = col.GetComponentInParent<Player>();
            if (p != null)
            {
                return Vector3.Distance(transform.position, p.transform.position);
            }
        }
        return -1f;
    }

    private IEnumerator Explosion()
    {
        triggered = true;
        yield return new WaitForSeconds(fuseTime);

        Collider[] hits = Physics.OverlapSphere(transform.position, explosionRadius);
        foreach (Collider col in hits)
        {
            Player p = col.GetComponentInParent<Player>();
            if (p != null)
            {
                p.TakeDamage(damage);
            }
        }
        Destroy(gameObject);
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, triggerRadius);

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, explosionRadius);

        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, hearRadius);
    }
}