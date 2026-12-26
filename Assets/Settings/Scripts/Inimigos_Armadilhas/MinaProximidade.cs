using System.Collections;
using UnityEngine;
using UnityEngine.VFX;

[RequireComponent(typeof(AudioSource))]
public class MinaProximidade : MonoBehaviour
{
    public float triggerRadius = 3f;
    public float explosionRadius = 4f;
    public float fuseTime = 0.5f;
    public float damage = 10000f;

    [Header("Efeito Visual")]
    [SerializeField] private GameObject explosionVfxPrefab;
    [SerializeField] private Vector3 explosionVfxOffset = new Vector3(0f, 0.5f, 0f);
    [SerializeField] private float explosionVfxLifetime = 5f;

    [Header("Som")]
    public AudioClip beepClip;
    public float beepInterval = 3f;
    public float hearRadius = 5f;
    [Range(0f, 1f)]
    public float maxVolume = 1f;
    public AnimationCurve volumeCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);

    private bool triggered;
    private AudioSource audioSource;

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;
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

            if (beepClip != null && distance >= 0f)
            {
                float closeness = 1f - Mathf.Clamp01(distance / hearRadius);
                float volume = volumeCurve.Evaluate(closeness) * maxVolume;

                audioSource.PlayOneShot(beepClip, volume);
            }

            yield return new WaitForSeconds(beepInterval);
        }
    }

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

        // 1. Criar o efeito visual na posição da mina.
        if (explosionVfxPrefab != null)
        {
            GameObject explosionInstance = Instantiate(
                explosionVfxPrefab,
                transform.position + explosionVfxOffset,
                Quaternion.identity
            );

            // 2. Iniciar a animação do VFX Graph.
            VisualEffect visualEffect =
                explosionInstance.GetComponentInChildren<VisualEffect>();

            if (visualEffect != null)
            {
                visualEffect.SendEvent("OnPlay");
            }
            else
            {
                Debug.LogError(
                    "O Prefab Explosion não contém um componente VisualEffect."
                );
            }

            // 3. Destruir o efeito depois de terminar.
            Destroy(explosionInstance, explosionVfxLifetime);
        }
        else
        {
            Debug.LogWarning("Explosion VFX Prefab não foi atribuído!");
        }

        // 4. Aplicar dano ao jogador.
        Collider[] hits = Physics.OverlapSphere(
            transform.position,
            explosionRadius
        );

        foreach (Collider col in hits)
        {
            Player p = col.GetComponentInParent<Player>();

            if (p != null)
            {
                p.TakeDamage(damage, Player.DamageSource.Mine);
            }
        }

        // 5. Destruir a mina.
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