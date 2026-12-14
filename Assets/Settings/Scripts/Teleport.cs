using System.Collections;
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

    [Header("Efeito Nightcrawler")]
    [SerializeField] private GameObject puffPrefab;      // sistema de partículas do fumo
    [SerializeField] private AudioClip bamfSound;
    [SerializeField] private float hiddenTime = 0.12f;   // tempo invisível entre as duas nuvens
    [SerializeField] private Renderer[] hideRenderers;   // se vazio, apanha todos os filhos

    private Rigidbody rb;
    private Collider ownCollider;
    private vThirdPersonCamera tpCamera;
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

        CreateIndicator();
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.E))
        {
            if (playerStats != null && playerStats.energy >= energyCost)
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
        if (playerStats == null || !playerStats.TryUseEnergy(energyCost))
            return;

        // a câmara do Invector é criada em runtime, por isso procura-se só agora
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

        // calcular antes de mexer na posição
        Vector3 centerOffset = ownCollider.bounds.center - transform.position;
        Vector3 oldCenter = ownCollider.bounds.center;
        Vector3 newCenter = position + centerOffset;

        SpawnPuff(oldCenter);               // fumo na origem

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

        SpawnPuff(newCenter);               // fumo no destino

        StopAllCoroutines();
        StartCoroutine(VanishRoutine());
    }

    private IEnumerator VanishRoutine()
    {
        SetRenderers(false);
        yield return new WaitForSeconds(hiddenTime);
        SetRenderers(true);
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