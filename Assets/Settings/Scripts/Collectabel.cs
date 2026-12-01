using UnityEngine;

public class Collectabel : MonoBehaviour
{
    public string id = "Collectable_01_Level2";    // NOVO: único em cada coletável

    // NOVO: se já foi apanhado antes do último checkpoint, desaparece
    private void Start()
    {
        if (CheckpointData.IsDone(id))
            Destroy(gameObject);
    }

    private void OnTriggerEnter(Collider other)
    {
        Player player = other.GetComponentInParent<Player>();

        if (player == null){
            return;
        }

        player.AddCollecatbel();
        CheckpointData.MarkDone(id);               // NOVO: regista que foi apanhado
        Destroy(gameObject);
    }
    
}