using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// Mostra o objetivo no início do nível e quantos terminais faltam a cada minigame ganho.
public class ObjectiveHints : MonoBehaviour
{
    public static ObjectiveHints Instance { get; private set; }

    // Número total de objetivos, os PCs a hackear no caso
    public int minigamesTotal = 3;

    //Mensagem inical
    public string mensagemInicio = "O portão está fechado, precisas de hackear os 3 terminais espalhados pela zona.";

    // Tempo até a mensagem aparecer
    public float atrasoInicio = 1.5f;

    // Duração da mensagem e tamanho da fonte
    public float duracao = 5f;
    public int tamanhoFonte = 26;

    private string textoAtual;
    private float fimDoTexto;
    private GUIStyle estilo;

    // NOVO: prompt de interação (ex: "F para apanhar"), fica visível enquanto alguém o pedir
    private object promptDono;
    private string promptTexto;

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        // Verifica se estamos a dar respawn num checkpoint para nao mostrar sempre a mensagem
        bool voltouDeCheckpoint = CheckpointData.hasCheckpoint
            && CheckpointData.sceneName == SceneManager.GetActiveScene().name;

        if (!voltouDeCheckpoint)
            StartCoroutine(MostrarInicio());
    }

    IEnumerator MostrarInicio()
    {
        yield return new WaitForSeconds(atrasoInicio);
        Mostrar(mensagemInicio);
    }

    // Chamado pelo Player quando ganhas um minigame.
    public void MinigameConcluido(int total)
    {
        int faltam = minigamesTotal - total;

        if (faltam > 1)
            Mostrar("Terminal hackeado! Faltam " + faltam + ".");
        else if (faltam == 1)
            Mostrar("Terminal hackeado! Falta 1.");
        else
            Mostrar("Todos os terminais hackeados! O portão está aberto.");
    }

    public void Mostrar(string texto)
    {
        textoAtual = texto;
        fimDoTexto = Time.unscaledTime + duracao;
    }

    // NOVO: mostra um prompt até alguém o esconder
    public void MostrarPrompt(object dono, string texto)
    {
        promptDono = dono;
        promptTexto = texto;
    }

    // NOVO: só esconde se o prompt for do mesmo dono
    public void EsconderPrompt(object dono)
    {
        if (promptDono == dono)
        {
            promptDono = null;
            promptTexto = null;
        }
    }

    void OnGUI()
    {
        if (estilo == null)
        {
            estilo = new GUIStyle(GUI.skin.label);
            estilo.alignment = TextAnchor.MiddleCenter;
            estilo.fontStyle = FontStyle.Bold;
            estilo.wordWrap = true;
        }

        estilo.fontSize = tamanhoFonte;

        // Mensagem temporária (objetivo, terminais, dicas)
        if (!string.IsNullOrEmpty(textoAtual) && Time.unscaledTime <= fimDoTexto)
        {
            Rect area = new Rect(Screen.width * 0.2f, Screen.height * 0.75f, Screen.width * 0.6f, 80f);
            DesenharTexto(area, textoAtual);
        }

        // NOVO: prompt de interação, um pouco abaixo da mensagem
        if (!string.IsNullOrEmpty(promptTexto))
        {
            Rect areaPrompt = new Rect(Screen.width * 0.2f, Screen.height * 0.85f, Screen.width * 0.6f, 60f);
            DesenharTexto(areaPrompt, promptTexto);
        }
    }

    // NOVO: texto branco com sombra para ler bem em qualquer fundo
    void DesenharTexto(Rect area, string texto)
    {
        estilo.normal.textColor = Color.black;
        GUI.Label(new Rect(area.x + 2f, area.y + 2f, area.width, area.height), texto, estilo);

        estilo.normal.textColor = Color.white;
        GUI.Label(area, texto, estilo);
    }
}