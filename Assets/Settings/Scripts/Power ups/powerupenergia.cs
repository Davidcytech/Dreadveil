using UnityEngine;

public class powerupenergia : MonoBehaviour
{
    public float duration = 60f;
    public string id; 

    private void Start()                                    
    {
        
    if (CheckpointData.IsDone(id)){
            Destroy(gameObject);
    }
    } 

    private void OnTriggerEnter(Collider other)
    {
        Player player = other.GetComponentInParent<Player>();
        if (player == null){
            return;
        }
        CheckpointData.MarkDone(id);
        player.EnergyPowerup(duration);
        Destroy(gameObject);
    }
    
}
