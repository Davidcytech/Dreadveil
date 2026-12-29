using System.Collections;
using UnityEngine;
using UnityEngine.VFX;

public class Destroy : MonoBehaviour
{
    public GameObject objetoDestruidoPrefab;
    public GameObject dinamitePrefab;

    public float tempoParaExplodir = 3f;    // duração do fuse

    public Vector3 offsetDinamite = Vector3.zero;
    public float escalaDinamite = 2f;       

    [Header("Intensidade da explosão")]
    private const float intensidadeExplosao = 2f;

    [Header("Pedaços")]
    public float tempoAteDesfazer = 1.5f;     
    public float forcaProjecao = 15f;       
    public float raioProjecao = 20f;        
    public float levantar = 1f;            
    public float rotacaoAleatoria = 6f;     
    public bool pedacoQueFicaTambemVoa = false;

    [Header("Efeito da explosão")]
    public GameObject efeitoExplosaoPrefab; 
    public float escalaEfeito = 1f;
    public float duracaoEfeito = 4f;        

    [Header("Sons")]
    public AudioClip somDinamite;           
    public AudioClip somExplosao;           
    public AudioClip somExplosao2;          
    [Range(0f, 1f)] public float volumeSons = 1f;
    public float distanciaMinimaSom = 5f;   // até aqui ouve-se com volume total
    public float distanciaMaximaSom = 60f;  // a partir daqui já não se ouve

    // parede
    private const string nomePedacoQueFica = "31";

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

    private void OnDestroy()
    {
        if (promptVisivel)
            EsconderPrompt();
    }

    private GameObject TocarSom(AudioClip clip, Vector3 posicao)
    {
        if (clip == null)
            return null;

        GameObject go = new GameObject("Som_" + clip.name);
        go.transform.position = posicao;

        AudioSource a = go.AddComponent<AudioSource>();
        a.clip = clip;
        a.volume = volumeSons;
        a.spatialBlend = 1f;                    // som 3D: ouve-se mais alto quanto mais perto
        a.minDistance = distanciaMinimaSom;
        a.maxDistance = distanciaMaximaSom;
        a.Play();

        Destroy(go, clip.length + 0.1f);
        return go;
    }

    private void CriarEfeitoExplosao(Vector3 posicao)
    {
        if (efeitoExplosaoPrefab == null)
            return;

        GameObject efeito = Instantiate(efeitoExplosaoPrefab, posicao, Quaternion.identity);
        efeito.transform.localScale *= escalaEfeito * intensidadeExplosao;

        // Liga tudo e manda tocar
        efeito.SetActive(false);
        efeito.SetActive(true);

        foreach (Transform filho in efeito.GetComponentsInChildren<Transform>(true))
            filho.gameObject.SetActive(true);

        foreach (VisualEffect vfx in efeito.GetComponentsInChildren<VisualEffect>(true))
            vfx.Play();

        foreach (ParticleSystem ps in efeito.GetComponentsInChildren<ParticleSystem>(true))
            ps.Play();

        if (duracaoEfeito > 0f)
            Destroy(efeito, duracaoEfeito);
    }

    private void ProjetarPedacos(GameObject partida, Vector3 posicaoDinamite)
    {
        Rigidbody[] pedacos = partida.GetComponentsInChildren<Rigidbody>();

        if (pedacos.Length == 0)
        {
            Destroy(partida, tempoAteDesfazer);
            return;
        }

        bool encontrou = false;

        foreach (Rigidbody rb in pedacos)
        {
            bool eOQueFica = rb.name.EndsWith(nomePedacoQueFica);

            if (eOQueFica)
                encontrou = true;

            if (eOQueFica && !pedacoQueFicaTambemVoa)
            {
                // Este fica no sítio
                Destroy(rb);
                continue;
            }

            rb.isKinematic = false;
            rb.AddExplosionForce(forcaProjecao * intensidadeExplosao,posicaoDinamite,raioProjecao * intensidadeExplosao,levantar,ForceMode.VelocityChange);
            rb.AddTorque(Random.insideUnitSphere * rotacaoAleatoria * intensidadeExplosao, ForceMode.VelocityChange);

            if (eOQueFica)
            {
                Destroy(rb, tempoAteDesfazer);
            }
            else
            {
                Destroy(rb.gameObject, tempoAteDesfazer);
            }
        }

        if (!encontrou)
            Debug.LogWarning(name + ": não encontrei nenhum pedaço que termine em \"" + nomePedacoQueFica + "\"");
    }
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
        Vector3 centro = transform.position;

        if (col != null)
            centro = col.bounds.center;

        Vector3 posicaoDinamite = centro + offsetDinamite;
        GameObject dinamite = null;

        if (dinamitePrefab != null)
        {
            dinamite = Instantiate(dinamitePrefab,posicaoDinamite,transform.rotation);
            dinamite.transform.localScale *= escalaDinamite;
        }

        // fuse
        GameObject somRastilho = TocarSom(somDinamite, posicaoDinamite);

        yield return new WaitForSeconds(tempoParaExplodir);

        if (dinamite != null)
            Destroy(dinamite);

        // Corta o rastilho se ainda estiver a tocar
        if (somRastilho != null)
            Destroy(somRastilho);

        // Efeito visual da explosão, onde estava a dinamite
        CriarEfeitoExplosao(posicaoDinamite);

        // Os dois sons da explosão tocam ao mesmo tempo
        TocarSom(somExplosao, centro);
        TocarSom(somExplosao2, centro);

        if (objetoDestruidoPrefab != null)
        {
            GameObject partida = Instantiate(objetoDestruidoPrefab,transform.position,transform.rotation);
            ProjetarPedacos(partida, posicaoDinamite);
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
        Destroy(gameObject);
    }
}