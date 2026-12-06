using UnityEngine;

public class powerupescudo : MonoBehaviour
{
    public string id;

    private void Start()
    {
        // já foi apanhado antes do último checkpoint, não aparece outra vez
        if (CheckpointData.IsDone(id))
        {
            Destroy(gameObject);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        Player player = other.GetComponentInParent<Player>();

        if (player == null)
        {
            return;
        }

        player.ShieldPowerup();
        CheckpointData.MarkDone(id);
        Destroy(gameObject);
    }
}