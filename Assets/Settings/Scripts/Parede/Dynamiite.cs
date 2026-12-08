using UnityEngine;

public class Dynamite : MonoBehaviour
{
    public float distanciaInteracao = 3f; 
    private Transform player;

    [Header("Checkpoint")]
    public string id = "Dinamite";

    [Header("Textos")]                                                         // NOVO
    public string textoApanhar = "[F] Dinamite";                             // NOVO
    [TextArea]
    public string dicaDepoisDeApanhar = "Esta dinamite pode destruir uma parede fragilizada.";  // NOVO

    private bool promptVisivel;                                                // NOVO

    void Start()
    {
        if (CheckpointData.IsDone(id))
        {
            Destroy(gameObject);
            return;
        }

        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p != null) player = p.transform;
    }

    void Update()
    {
        if (player == null) return;

        float distancia = Vector3.Distance(transform.position, player.position);
        bool perto = distancia <= distanciaInteracao;

        // NOVO: mostra/esconde o "F para apanhar"
        if (perto && !promptVisivel)
        {
            promptVisivel = true;
            if (ObjectiveHints.Instance != null)
                ObjectiveHints.Instance.MostrarPrompt(this, textoApanhar);
        }
        else if (!perto && promptVisivel)
        {
            EsconderPrompt();
        }

        if (perto && Input.GetKeyDown(KeyCode.F))
        {
            Player scriptPlayer = player.GetComponentInParent<Player>();
            if (scriptPlayer != null)
            {
                scriptPlayer.ApanharDinamite();
                CheckpointData.MarkDone(id);

                EsconderPrompt();                                              // NOVO
                if (ObjectiveHints.Instance != null)                           // NOVO
                    ObjectiveHints.Instance.Mostrar(dicaDepoisDeApanhar);

                Destroy(gameObject); 
            }
        }
    }

    // NOVO
    void EsconderPrompt()
    {
        promptVisivel = false;
        if (ObjectiveHints.Instance != null)
            ObjectiveHints.Instance.EsconderPrompt(this);
    }

    // NOVO: garante que o prompt não fica preso se o objeto desaparecer
    void OnDestroy()
    {
        if (promptVisivel)
            EsconderPrompt();
    }
}