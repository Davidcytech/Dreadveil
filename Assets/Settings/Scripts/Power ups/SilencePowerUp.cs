using UnityEngine;

public class SilencePowerUp : MonoBehaviour
{
    [Header("PowerUp Settings")]
    public float silenceDuration = 10f;

    [Header("Checkpoint")]                                 
    public string id;                                      

    private bool collected;

    private void Start()                                    
    {

        if (CheckpointData.IsDone(id))
        {
            Destroy(gameObject);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (collected)
            return;

        if (other.GetComponentInParent<vCrouchController>() == null)
            return;

        collected = true;

        Enemy.ActivateSilence(silenceDuration);

        CheckpointData.MarkDone(id);                        

        Destroy(gameObject);
    }
}