using System.Collections;
using UnityEngine;

public class Destroy : MonoBehaviour
{
    public GameObject objetoDestruidoPrefab;
    public GameObject dinamitePrefab;

    public float tempoParaExplodir = 3f;

    public Vector3 offsetDinamite = Vector3.zero;

    public float tempoParaLimpar = 5f;

    public bool jaExplodiu = false;
    public float distanciaInteracao = 3f;

    public string id = "ParedeBoss";
    public Checkpoint checkpointAoExplodir;

    public string textoDetonar = "F para detonar a parede";
    public string textoSemDinamite = "Esta parede parece frágil. Precisas de explosivos.";
    private Player player;
    private Collider col;
    private bool promptVisivel;
    private string textoMostrado;

    // checkpoint
    private void Start()
    {
        if (CheckpointData.IsDone(id))
        {
            Destroy(gameObject);
            return;
        }

        player = FindFirstObjectByType<Player>();
        col = GetComponent<Collider>();
    }

    private void Update()
    {
        if (jaExplodiu || player == null)
            return;

        // Distância até ao ponto mais próximo da parede (a parede é grande, o pivô pode estar longe)
        Vector3 pontoMaisProximo = col != null
            ? col.bounds.ClosestPoint(player.transform.position)
            : transform.position;

        float distancia = Vector3.Distance(player.transform.position, pontoMaisProximo);

        bool perto = distancia <= distanciaInteracao;

        // Se tem dinamite mostra "detonar", se não tem avisa que precisa de explosivos
        string texto = player.hasdynamite ? textoDetonar : textoSemDinamite;

        if (perto && (!promptVisivel || texto != textoMostrado))
        {
            promptVisivel = true;
            textoMostrado = texto;

            if (ObjectiveHints.Instance != null)
                ObjectiveHints.Instance.MostrarPrompt(this, texto);
        }
        else if (!perto && promptVisivel)
        {
            EsconderPrompt();
        }
    }

    private void EsconderPrompt()
    {
        promptVisivel = false;
        textoMostrado = null;

        if (ObjectiveHints.Instance != null)
            ObjectiveHints.Instance.EsconderPrompt(this);
    }

    // Não deixa o prompt preso se a parede desaparecer
    private void OnDestroy()
    {
        if (promptVisivel)
            EsconderPrompt();
    }

    // Chamado pelo Player: coloca a dinamite e explode passado o tempo.
    public void ExplodirParede()
    {
        if (jaExplodiu)
            return;

        jaExplodiu = true;
        EsconderPrompt();

        StartCoroutine(ExplodirComDelay());
    }

    private IEnumerator ExplodirComDelay()
    {
        GameObject dinamite = null;

        if (dinamitePrefab != null)
        {
            // Centro real da parede (usa o collider, não o pivô).
            Vector3 centro = transform.position;

            if (col != null)
                centro = col.bounds.center;

            dinamite = Instantiate(
                dinamitePrefab,
                centro + offsetDinamite,
                transform.rotation
            );
        }

        yield return new WaitForSeconds(tempoParaExplodir);

        if (dinamite != null)
            Destroy(dinamite);

        if (objetoDestruidoPrefab != null)
        {
            GameObject partida = Instantiate(
                objetoDestruidoPrefab,
                transform.position,
                transform.rotation
            );

            // Apaga os pedaços passado o tempo.
            if (tempoParaLimpar > 0f)
                Object.Destroy(partida, tempoParaLimpar);
        }

        // Repõe as portas na posição inicial.
        if (BigDoorManager.Instance != null)
        {
            BigDoorManager.Instance.ResetarPortas();
        }

        // checkpoint
        CheckpointData.MarkDone(id);

        if (checkpointAoExplodir != null)
        {
            Player p = FindFirstObjectByType<Player>();

            if (p != null)
                checkpointAoExplodir.Activate(p);
        }
        else
        {
            Debug.LogWarning(name + ": falta o Checkpoint Ao Explodir, o progresso não fica guardado!");
        }
        // Destrói a parede original.
        Destroy(gameObject);
    }
}