using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Teleport : MonoBehaviour
{
    [SerializeField] private Camera playerCamera;
    [SerializeField] private Player playerStats;
    [SerializeField] private float teleportDistance = 20f;
    [SerializeField] private float maxGroundDistance = 30f;
    [SerializeField] private LayerMask teleportMask = ~0;
    [SerializeField] private GameObject indicatorPrefab;
    [SerializeField] private float spinSpeed = 45f;
    [SerializeField] private float energyCost = 50f;

    [Header("Efeito Teleporte")]
    [SerializeField] private GameObject puffPrefab;      // sistema de partículas do fumo
    [SerializeField] private AudioClip bamfSound;
    [SerializeField] private Renderer[] hideRenderers;   // se vazio, apanha todos os filhos

    [Header("Dissolve (Shader Graph)")]
    [SerializeField] private float dissolveOutTime = 0.12f;  // tempo a desaparecer na origem
    [SerializeField] private float dissolveInTime = 0.3f;    // tempo a aparecer no destino

    private static readonly int DissolveId = Shader.PropertyToID("_Dissolve");

    private Rigidbody rb;
    private Collider ownCollider;
    private vThirdPersonCamera tpCamera;
    private Material[] dissolveMats;
    private bool isTeleporting;
    private bool isAiming;
    private bool hasTarget;
    private Vector3 currentTarget;

    private GameObject indicator;
    private Vector3 indicatorOffset;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        ownCollider = GetComponent<Collider>();

        if (playerCamera == null)
            playerCamera = Camera.main;

        if (playerStats == null)
            playerStats = GetComponentInParent<Player>();

        if (playerStats == null)
            playerStats = GetComponentInChildren<Player>();

        if (hideRenderers == null || hideRenderers.Length == 0)
            hideRenderers = GetComponentsInChildren<Renderer>();

        CacheDissolveMaterials();
        CreateIndicator();
    }

    // guarda as instâncias dos materiais que têm a propriedade _Dissolve
    private void CacheDissolveMaterials()
    {
        List<Material> mats = new List<Material>();

        foreach (Renderer r in hideRenderers)
        {
            if (r == null) continue;

            foreach (Material m in r.materials) // .materials cria instâncias só deste player
            {
                if (m != null && m.HasProperty(DissolveId))
                    mats.Add(m);
            }
        }

        dissolveMats = mats.ToArray();
        SetDissolve(0f);

        if (dissolveMats.Length == 0)
            Debug.LogWarning("Teleport: nenhum material com a propriedade _Dissolve. A usar desaparecer/aparecer simples.");
    }

    private void OnDisable()
    {
        isTeleporting = false;
        SetDissolve(0f);
        SetRenderers(true);
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.E))
        {
            if (!isTeleporting && playerStats != null && playerStats.energy >= energyCost)
            {
                isAiming = true;
                hasTarget = false;
            }
        }

        if (isAiming && Input.GetKey(KeyCode.E))
        {
            hasTarget = TryGetTarget(out currentTarget);

            if (hasTarget)
                ShowIndicator(currentTarget);
            else if (indicator != null)
                indicator.SetActive(false);
        }

        if (isAiming && Input.GetKeyUp(KeyCode.E))
        {
            isAiming = false;

            if (indicator != null)
                indicator.SetActive(false);

            if (hasTarget)
                ApplyPosition(currentTarget);

            hasTarget = false;
        }
    }

    private void CreateIndicator()
    {
        Bounds b = ownCollider.bounds;
        indicatorOffset = b.center - transform.position;

        if (indicatorPrefab != null)
        {
            indicator = Instantiate(indicatorPrefab);
        }
        else
        {
            indicator = GameObject.CreatePrimitive(PrimitiveType.Cube);
            indicator.transform.localScale = b.size;
        }

        indicator.name = "Teleport Indicator";

        foreach (Collider c in indicator.GetComponentsInChildren<Collider>())
            Destroy(c);

        indicator.SetActive(false);
    }

    private void ShowIndicator(Vector3 pivotTarget)
    {
        indicator.SetActive(true);
        indicator.transform.position = pivotTarget + indicatorOffset;
        indicator.transform.Rotate(
            Vector3.up,
            spinSpeed * Time.deltaTime,
            Space.World
        );
    }

    private void OnDestroy()
    {
        if (indicator != null)
            Destroy(indicator);
    }

    private bool TryGetTarget(out Vector3 target)
    {
        target = default;

        float feetOffset =
            transform.position.y - ownCollider.bounds.min.y;

        Ray ray = playerCamera.ViewportPointToRay(
            new Vector3(0.5f, 0.5f, 0f)
        );

        Vector3 aimPoint;

        if (RaycastIgnoreSelf(
            ray.origin,
            ray.direction,
            teleportDistance,
            out RaycastHit hit))
        {
            aimPoint = hit.point + hit.normal * 0.4f;
        }
        else
        {
            aimPoint = ray.origin + ray.direction * teleportDistance;
        }

        if (!RaycastIgnoreSelf(
            aimPoint + Vector3.up,
            Vector3.down,
            maxGroundDistance,
            out RaycastHit groundHit))
        {
            return false;
        }

        target = groundHit.point + Vector3.up * (feetOffset + 0.05f);

        if (IsPathBlocked(target))
            return false;

        if (!IsPositionValid(target))
            return false;

        return true;
    }

    private bool IsPathBlocked(Vector3 target)
    {
        Vector3 start = ownCollider.bounds.center;

        Vector3 destination =
            target + (ownCollider.bounds.center - transform.position);

        Vector3 direction = destination - start;
        float distance = direction.magnitude;

        if (distance <= 0.01f)
            return false;

        direction.Normalize();

        RaycastHit[] hits = Physics.RaycastAll(
            start,
            direction,
            distance,
            teleportMask,
            QueryTriggerInteraction.Ignore
        );

        foreach (RaycastHit hit in hits)
        {
            if (hit.transform.root == transform.root)
                continue;

            return true;
        }

        return false;
    }

    private bool IsPositionValid(Vector3 target)
    {
        Bounds bounds = ownCollider.bounds;
        Vector3 offset = bounds.center - transform.position;
        Vector3 newCenter = target + offset;

        Collider[] overlaps = Physics.OverlapBox(
            newCenter,
            bounds.extents,
            transform.rotation,
            teleportMask,
            QueryTriggerInteraction.Ignore
        );

        foreach (Collider collider in overlaps)
        {
            if (collider.transform.root == transform.root)
                continue;

            return false;
        }

        return true;
    }

    private bool RaycastIgnoreSelf(
        Vector3 origin,
        Vector3 dir,
        float dist,
        out RaycastHit result)
    {
        result = default;

        RaycastHit[] hits = Physics.RaycastAll(
            origin,
            dir,
            dist,
            teleportMask,
            QueryTriggerInteraction.Ignore
        );

        float closest = float.MaxValue;
        bool found = false;

        foreach (RaycastHit hit in hits)
        {
            if (hit.transform.root == transform.root)
                continue;

            if (hit.distance < closest)
            {
                closest = hit.distance;
                result = hit;
                found = true;
            }
        }

        return found;
    }

    private void ApplyPosition(Vector3 position)
    {
        if (isTeleporting)
            return;

        if (playerStats == null || !playerStats.TryUseEnergy(energyCost))
            return;

        StartCoroutine(TeleportRoutine(position));
    }

    private IEnumerator TeleportRoutine(Vector3 position)
    {
        isTeleporting = true;

        Vector3 centerOffset = ownCollider.bounds.center - transform.position;

        // 1) fumo + dissolve na origem
        SpawnPuff(ownCollider.bounds.center);
        yield return DissolveRoutine(0f, 1f, dissolveOutTime);

        // 2) a câmara é criada em runtime pelo Invector, por isso procura-se só agora
        if (tpCamera == null)
        {
#if UNITY_6000_0_OR_NEWER
            tpCamera = FindFirstObjectByType<vThirdPersonCamera>();
#else
            tpCamera = FindObjectOfType<vThirdPersonCamera>();
#endif
        }

        if (tpCamera != null)
            tpCamera.BeginTeleportLag();
        else
            Debug.LogWarning("Teleport: vThirdPersonCamera não encontrada na cena!");

        // 3) mover o player
        if (rb != null)
        {
            rb.position = position;

#if UNITY_6000_0_OR_NEWER
            rb.linearVelocity = Vector3.zero;
#else
            rb.velocity = Vector3.zero;
#endif

            rb.angularVelocity = Vector3.zero;
        }

        transform.position = position;

        // 4) fumo + dissolve inverso no destino
        SpawnPuff(position + centerOffset);
        yield return DissolveRoutine(1f, 0f, dissolveInTime);

        isTeleporting = false;
    }

    private IEnumerator DissolveRoutine(float from, float to, float time)
    {
        // fallback: sem material com _Dissolve, só liga/desliga os renderers
        if (dissolveMats == null || dissolveMats.Length == 0)
        {
            SetRenderers(to < 0.5f);
            yield return new WaitForSeconds(time);
            yield break;
        }

        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            SetDissolve(Mathf.Lerp(from, to, t / time));
            yield return null;
        }

        SetDissolve(to);
    }

    private void SetDissolve(float value)
    {
        if (dissolveMats == null) return;

        foreach (Material m in dissolveMats)
            if (m != null) m.SetFloat(DissolveId, value);
    }

    private void SetRenderers(bool visible)
    {
        foreach (Renderer r in hideRenderers)
            if (r != null) r.enabled = visible;
    }

    private void SpawnPuff(Vector3 pos)
    {
        if (puffPrefab != null)
        {
            GameObject fx = Instantiate(puffPrefab, pos, Quaternion.identity);
            Destroy(fx, 3f);
        }

        if (bamfSound != null)
            AudioSource.PlayClipAtPoint(bamfSound, pos);
    }
}