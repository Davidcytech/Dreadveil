using UnityEngine;

public class Checkpoint : MonoBehaviour
{
    public Transform respawnPoint;      // onde o player reaparece (vazio = este objeto)
    public bool triggerOnEnter = false; // true = também guarda ao passar pela zona (ex.: boss)
    private bool used;

    private void OnTriggerEnter(Collider other)
    {
        if (!triggerOnEnter) return;

        Player player = other.GetComponentInParent<Player>();
        if (player != null) Activate(player);
    }

    public void Activate(Player player)
    {
        if (used) return;
        used = true;

        Transform t = respawnPoint != null ? respawnPoint : transform;
        player.SaveCheckpoint(t.position, t.rotation);
    }
}