using System.Collections;
using UnityEngine;

public class BossAttacks : MonoBehaviour
{
    private Boss boss;
    private Transform player;
    private Player playerScript;

    // Bomba de espinhos
    [Header("Spike Attack")]
    public float spikeRange = 12f;
    public int spikeCount = 6;
    public float spikeInterval = 0.6f;
    public float spikeDelay = 1f;
    public float spikeRadius = 1f;
    public float spikeDamage = 2000f;
    public float spikeAnimDuration = 1.5f;

    [Header("Spike Prefab")]
    [SerializeField] private GameObject spikePrefab;
    [SerializeField] private float spikeHeightOffset = 0.75f;
    [SerializeField] private float spikeLifetime = 0.4f;
    [SerializeField] private Vector3 spikeScale = Vector3.one;

    // Slam attack
    [Header("Slam Attack")]
    public float slamTriggerRange = 4.5f;
    public float slamRadius = 3.5f;
    public float slamWindup = 1.2f;
    public float slamDamage = 200f;
    public float jumpDodgeHeight = 0.8f;

    // Sons
    [Header("Sons - Spike")]
    [Tooltip("Rugido: toca no início do ataque")]
    [SerializeField] private AudioClip spikeRoarClip;
    [Range(0f, 1f)][SerializeField] private float spikeRoarVolume = 1f;

    [Tooltip("Impacto: toca quando o boss aterra do salto")]
    [SerializeField] private AudioClip spikeLandClip;
    [Range(0f, 1f)][SerializeField] private float spikeLandVolume = 1f;
    [Tooltip("Segundos de atraso do impacto (e do início do terramoto) depois de acabar o Spike Anim Duration. Aumenta se o impacto estiver a tocar cedo demais")]
    [SerializeField] private float spikeLandSoundDelay = 0.5f;

    [Tooltip("Terramoto: começa depois do impacto e toca em loop até acabar a sequência de espinhos")]
    [SerializeField] private AudioClip spikeRumbleClip;
    [Range(0f, 1f)][SerializeField] private float spikeRumbleVolume = 1f;

    [Tooltip("Toca cada vez que um espinho aparece (na posição do espinho)")]
    [SerializeField] private AudioClip spikeSpawnClip;
    [Range(0f, 1f)][SerializeField] private float spikeSpawnVolume = 1f;

    [Header("Sons - Slam")]
    [Tooltip("Toca quando o boss começa o Slam")]
    [SerializeField] private AudioClip slamStartClip;
    [Range(0f, 1f)][SerializeField] private float slamStartVolume = 1f;
    [Tooltip("Toca quando o boss aterra no chão (impacto do Slam)")]
    [SerializeField] private AudioClip slamLandClip;
    [Range(0f, 1f)][SerializeField] private float slamLandVolume = 1f;

    [Header("Sons - Distância")]
    [Tooltip("Até esta distância os sons estão ao volume máximo")]
    [SerializeField] private float soundMinDistance = 5f;
    [Tooltip("A partir desta distância os sons deixam de se ouvir")]
    [SerializeField] private float soundMaxDistance = 40f;

    private AudioSource sfxSource;        // sons pontuais (Slam)
    private AudioSource rumbleSource;     // tremor dos espinhos (loop)
    private bool spikeSequenceActive;     // true enquanto a sequência de espinhos decorre

    private void Awake()
    {
        boss = GetComponent<Boss>();

        GameObject p = GameObject.Find("vBasicController_character");

        if (p != null)
        {
            player = p.transform;
            playerScript = p.GetComponent<Player>();
        }

        SetupAudio();
    }

    private void OnDisable()
    {
        StopSpikeRumble();
    }

    // ---------------- SOM ----------------

    // AudioSources próprios (não mexem em nenhum que já exista no boss)
    private void SetupAudio()
    {
        sfxSource = CreateAudioSource(false);
        rumbleSource = CreateAudioSource(true);
    }

    private AudioSource CreateAudioSource(bool loop)
    {
        AudioSource src = gameObject.AddComponent<AudioSource>();
        ConfigureSource(src, loop);
        return src;
    }

    private void ConfigureSource(AudioSource src, bool loop)
    {
        src.playOnAwake = false;
        src.loop = loop;

        // 3D: quanto mais perto o player está, mais alto se ouve
        src.spatialBlend = 1f;
        src.rolloffMode = AudioRolloffMode.Linear;
        src.minDistance = soundMinDistance;
        src.maxDistance = soundMaxDistance;
    }

    // Toca um som numa posição do mundo (ex.: no sítio onde o espinho aparece)
    private void PlaySfxAt(AudioClip clip, float volume, Vector3 position)
    {
        if (clip == null)
            return;

        GameObject go = new GameObject("BossSfx");
        go.transform.position = position;

        AudioSource src = go.AddComponent<AudioSource>();
        ConfigureSource(src, false);
        src.clip = clip;
        src.volume = volume;
        src.Play();

        Destroy(go, clip.length + 0.1f);
    }

    private void PlaySfx(AudioClip clip, float volume)
    {
        if (sfxSource == null || clip == null)
            return;

        sfxSource.PlayOneShot(clip, volume);
    }

    private void StartSpikeRumble()
    {
        if (rumbleSource == null || spikeRumbleClip == null)
            return;

        rumbleSource.clip = spikeRumbleClip;
        rumbleSource.volume = spikeRumbleVolume;
        rumbleSource.Play();
    }

    private void StopSpikeRumble()
    {
        spikeSequenceActive = false;

        if (rumbleSource != null && rumbleSource.isPlaying)
            rumbleSource.Stop();
    }

    // Impacto da aterragem e, logo depois, o terramoto
    private IEnumerator SpikeImpactSounds()
    {
        if (spikeLandSoundDelay > 0f)
            yield return new WaitForSeconds(spikeLandSoundDelay);

        // a sequência pode ter acabado (ou o boss morrido) durante o atraso
        if (!spikeSequenceActive || boss.IsDead)
            yield break;

        PlaySfx(spikeLandClip, spikeLandVolume);
        StartSpikeRumble();
    }

    // ---------------- SPIKE ----------------

    public IEnumerator SpikeAttack()
    {
        boss.SetChasingDuringAttack(false);
        FaceTarget(player.position);
        boss.PlayAttackAnimation();

        // rugido no início do ataque (salto)
        PlaySfx(spikeRoarClip, spikeRoarVolume);

        yield return new WaitForSeconds(spikeAnimDuration);

        if (boss.IsDead || player == null)
            yield break;

        boss.SetChasingDuringAttack(true);

        // impacto da aterragem + terramoto (começa depois do impacto e dura até acabar a sequência)
        spikeSequenceActive = true;
        StartCoroutine(SpikeImpactSounds());

        for (int i = 0; i < spikeCount; i++)
        {
            if (boss.IsDead || player == null)
            {
                StopSpikeRumble();
                yield break;
            }

            StartCoroutine(SpikeRoutine(player.position));
            yield return new WaitForSeconds(spikeInterval);
        }

        yield return new WaitForSeconds(spikeDelay);

        // fim da sequência: pára o tremor
        StopSpikeRumble();
    }

    private IEnumerator SpikeRoutine(Vector3 pos)
    {
        GameObject warning = CreateDisc(
            pos,
            spikeRadius,
            new Color(1f, 0.2f, 0.2f)
        );

        yield return new WaitForSeconds(spikeDelay);

        if (warning != null)
            Destroy(warning);

        if (boss.IsDead || player == null)
            yield break;

        // Instancia o prefab escolhido no Inspector
        GameObject spike = null;

        if (spikePrefab != null)
        {
            spike = Instantiate(
                spikePrefab,
                pos + Vector3.up * spikeHeightOffset,
                Quaternion.identity
            );

            spike.transform.localScale = spikeScale;
        }
        else
        {
            Debug.LogWarning("BossAttacks: Não foi atribuído um Spike Prefab!");
        }

        // som do espinho a aparecer
        PlaySfxAt(spikeSpawnClip, spikeSpawnVolume, pos);

        // Aplica dano
        if (playerScript != null &&
            FlatDistance(player.position, pos) <= spikeRadius)
        {
            playerScript.TakeDamage(spikeDamage);
        }

        yield return new WaitForSeconds(spikeLifetime);

        if (spike != null)
            Destroy(spike);
    }

    // ---------------- SLAM ----------------

    public IEnumerator SlamAttack()
    {
        if (player != null)
            FaceTarget(player.position);

        boss.PlayAttackAnimation();

        // som do início do ataque
        PlaySfx(slamStartClip, slamStartVolume);

        GameObject warning = CreateDisc(
            transform.position,
            slamRadius,
            new Color(1f, 0.5f, 0f)
        );

        float t = 0f;

        while (t < slamWindup)
        {
            if (boss.IsDead)
            {
                if (warning != null)
                    Destroy(warning);

                yield break;
            }

            t += Time.deltaTime;

            float s = Mathf.Lerp(0.2f, 1f, t / slamWindup) * slamRadius * 2f;

            if (warning != null)
                warning.transform.localScale = new Vector3(s, 0.02f, s);

            yield return null;
        }

        if (warning != null)
            Destroy(warning);

        // som da aterragem (impacto)
        PlaySfx(slamLandClip, slamLandVolume);

        if (player == null)
            yield break;

        bool inRadius = FlatDistance(player.position, transform.position) <= slamRadius;

        bool jumped = jumpDodgeHeight > 0f &&
                      player.position.y - transform.position.y > jumpDodgeHeight;

        if (playerScript != null && inRadius && !jumped)
            playerScript.TakeDamage(slamDamage);

        yield return new WaitForSeconds(0.3f);
    }

    private void FaceTarget(Vector3 target)
    {
        Vector3 dir = target - transform.position;
        dir.y = 0f;

        if (dir != Vector3.zero)
            transform.rotation = Quaternion.LookRotation(dir);
    }

    private float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;

        return Vector3.Distance(a, b);
    }

    private GameObject CreateDisc(Vector3 pos, float radius, Color color)
    {
        GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);

        Destroy(disc.GetComponent<Collider>());

        disc.transform.position = pos + Vector3.up * 0.05f;
        disc.transform.localScale = new Vector3(radius * 2f, 0.02f, radius * 2f);

        SetColor(disc, color);

        return disc;
    }

    private void SetColor(GameObject go, Color color)
    {
        Renderer rend = go.GetComponent<Renderer>();

        if (rend != null)
            rend.material.color = color;
    }
}