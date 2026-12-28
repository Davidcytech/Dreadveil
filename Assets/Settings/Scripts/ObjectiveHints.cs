using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Mostra os objetivos num gadget improvisado (abre com uma tecla) e prompts de interação.
// O gadget é só visual: não tem botões nem reage ao rato.
public class ObjectiveHints : MonoBehaviour
{
    public static ObjectiveHints Instance { get; private set; }

    /* ===========================================
    Objetivos
    =============================================*/

    public enum TipoObjetivo
    {
        Minigames,   // concluído quando todos os terminais estão hackeados
        Dinamite,    // concluído quando a dinamite é apanhada
        Parede,      // concluído quando a parede explode
        Manual       // concluído por código: CompletarObjetivo(indice)
    }

    [System.Serializable]
    public class Objetivo
    {
        public string texto;
        [TextArea] public string dica;
        public TipoObjetivo tipo;
        public bool concluidoManual;    // só usado no tipo Manual
    }

    public List<Objetivo> objetivos = new List<Objetivo>();

    // Número total de terminais a hackear
    public int minigamesTotal = 3;

    // Ids usados nos scripts da dinamite e da parede (CheckpointData)
    public string idDinamite = "Dinamite";
    public string idParede = "ParedeBoss";

    /* ===========================================
    Gadget
    =============================================*/

    public KeyCode teclaAbrir = KeyCode.J;
    public float velocidadeAnimacao = 6f;                       // velocidade de abrir/fechar
    public float rotacaoGadget = -2.5f;                         // inclinação (parece mal montado)

    // Nome fixo no código (private, o Inspector não o altera)
    private string nomeSistema = "GAT DEVICE V2.07";

    // Cores (private: o Inspector deixa de guardar valores antigos)
    private Color corNeon = new Color(0.25f, 1f, 0.4f);         // verde fósforo
    private Color corFeito = new Color(0.3f, 0.55f, 0.35f);     // objetivos concluídos (verde apagado)
    private Color corAlerta = new Color(0.7f, 1f, 0.3f);        // bateria a piscar (verde lima)
    private Color corFundo = new Color(0.01f, 0.06f, 0.02f);    // fundo do ecrã (verde muito escuro)
    private Color corCorpo = new Color(0.04f, 0.08f, 0.05f);    // corpo do gadget (verde escuro)

    /* ===========================================
    Falhas (glitch)
    =============================================*/

    public bool falhasAtivas = true;
    [Range(0f, 2f)] public float intensidadeFalhas = 1f;
    public float intervaloMin = 1.5f;                           // tempo entre falhas
    public float intervaloMax = 4.5f;

    /* ===========================================
    Prompts
    =============================================*/

    public int tamanhoFonte = 26;

    // Prompt de interação (ex: "F para apanhar"), fica visível enquanto alguém o pedir
    private object promptDono;
    private string promptTexto;

    private bool aberto;
    private float abertura;         // 0 = fechado, 1 = aberto (para a animação)
    private float alphaGeral = 1f;
    private Player player;

    // Estado das falhas
    private float proximaFalha;
    private float fimFalha;
    private int sementeFalha;
    private float desvioFalha;
    private float tremer = 1f;
    private float proximoTremer;

    private const string simbolos = "#@%&$01<>/\\?!*";

    private GUIStyle estiloAviso;
    private GUIStyle estiloLabel;

    private const float TrocaMensagemTerminal = 1.35f;
    private const float DuracaoResultadoTerminal = 3.65f;
    private const float DuracaoEntradaTerminal = 0.24f;
    private const float DuracaoFadeTexto = 0.16f;
    private const float DuracaoSaidaTerminal = 0.25f;
    private const float PiscadelasPorSegundo = 2f;
    private static readonly Vector2 Centro = new Vector2(0.5f, 0.5f);

    private static readonly Color FundoTerminal = new Color32(9, 22, 27, 249);
    private static readonly Color BordaTerminal = new Color32(54, 118, 112, 255);
    private static readonly Color DestaqueTerminal = new Color32(129, 241, 196, 255);

    private CanvasGroup resultadoTerminal;
    private RectTransform areaResultadoTerminal;
    private RectTransform painelTerminal;
    private RectTransform barraTerminal;
    private TextMeshProUGUI tituloTerminal;
    private TextMeshProUGUI estadoPortao;
    private float inicioResultadoTerminal = float.NegativeInfinity;
    private string textoTerminaisRestantes;
    private bool todosTerminaisHackeados;

    void Awake()
    {
        Instance = this;

        if (objetivos == null || objetivos.Count == 0)
            objetivos = CriarObjetivosPorDefeito();
    }

    void Start()
    {
        player = FindFirstObjectByType<Player>();
        proximaFalha = Time.unscaledTime + 1f;
    }

    List<Objetivo> CriarObjetivosPorDefeito()
    {
        return new List<Objetivo>
        {
            new Objetivo
            {
                texto = "Hackear os terminais espalhados pela zona",
                dica = "O portão está fechado. Os terminais podem abri-lo.",
                tipo = TipoObjetivo.Minigames
            },
            new Objetivo
            {
                texto = "Encontrar explosivos",
                dica = "Procura dinamite pela zona. Prima F perto dela para a apanhar.",
                tipo = TipoObjetivo.Dinamite
            },
            new Objetivo
            {
                texto = "Destruir a parede fragilizada",
                dica = "Esta dinamite poderia destruir uma parede fragilizada. Aproxima-te e prima F.",
                tipo = TipoObjetivo.Parede
            }
        };
    }

    void Update()
    {
        // Só a tecla abre e fecha o gadget
        if (Input.GetKeyDown(teclaAbrir))
            aberto = !aberto;

        // Animação de abrir/fechar
        abertura = Mathf.MoveTowards(abertura, aberto ? 1f : 0f, Time.unscaledDeltaTime * velocidadeAnimacao);

        AtualizarFalhas();
        AtualizarResultadoTerminal();
    }

    // Chamado pelo Player quando ganhas um minigame.
    public void MinigameConcluido(int total)
    {
        int faltam = Mathf.Max(0, minigamesTotal - total);
        textoTerminaisRestantes = faltam switch
        {
            0 => "0 TERMINAIS EM FALTA",
            1 => "FALTA 1 TERMINAL",
            _ => $"FALTAM {faltam} TERMINAIS"
        };
        todosTerminaisHackeados = faltam == 0;
        if (resultadoTerminal == null)
            CriarPainelTerminal();
        tituloTerminal.text = "TERMINAL HACKEADO";
        estadoPortao.gameObject.SetActive(false);
        inicioResultadoTerminal = Time.unscaledTime;
        resultadoTerminal.gameObject.SetActive(true);
        AtualizarPainelTerminal(0f);
    }

    private void AtualizarResultadoTerminal()
    {
        if (resultadoTerminal == null || !resultadoTerminal.gameObject.activeSelf)
            return;

        float tempo = Time.unscaledTime - inicioResultadoTerminal;
        if (tempo >= DuracaoResultadoTerminal)
            resultadoTerminal.gameObject.SetActive(false);
        else
            AtualizarPainelTerminal(tempo);
    }

    void OnDisable()
    {
        if (resultadoTerminal != null)
            resultadoTerminal.gameObject.SetActive(false);
    }

    void OnDestroy()
    {
        if (resultadoTerminal != null)
            Destroy(resultadoTerminal.gameObject);

        if (Instance == this)
            Instance = null;
    }

    private void CriarPainelTerminal()
    {
        var overlay = new GameObject("Resultado do terminal", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(CanvasGroup));
        SceneManager.MoveGameObjectToScene(overlay, gameObject.scene);
        var canvas = overlay.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        var scaler = overlay.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = 0.5f;

        resultadoTerminal = overlay.GetComponent<CanvasGroup>();
        resultadoTerminal.alpha = 0f;
        resultadoTerminal.interactable = false;
        resultadoTerminal.blocksRaycasts = false;
        areaResultadoTerminal = (RectTransform)overlay.transform;

        CriarElementoTerminal<Image>("Escurecimento", areaResultadoTerminal, Vector2.zero, Vector2.one)
            .color = new Color(0f, 0f, 0f, 0.45f);

        var borda = CriarElementoTerminal<Image>("Painel", areaResultadoTerminal, Centro, Centro);
        borda.color = BordaTerminal;
        painelTerminal = borda.rectTransform;
        painelTerminal.pivot = Centro;

        var fundo = CriarElementoTerminal<Image>("Fundo", painelTerminal, Vector2.zero, Vector2.one);
        fundo.color = FundoTerminal;
        fundo.rectTransform.offsetMin = Vector2.one;
        fundo.rectTransform.offsetMax = -Vector2.one;

        CriarElementoTerminal<Image>("Friso superior", painelTerminal, new Vector2(0f, 0.982f),
            new Vector2(0.10f, 1f)).color = DestaqueTerminal;
        CriarElementoTerminal<Image>("Friso inferior", painelTerminal, new Vector2(0.90f, 0f),
            new Vector2(1f, 0.018f)).color = DestaqueTerminal;
        var barra = CriarElementoTerminal<Image>("Tempo restante", painelTerminal, Vector2.zero,
            new Vector2(1f, 0.009f));
        barra.color = new Color(DestaqueTerminal.r, DestaqueTerminal.g, DestaqueTerminal.b, 0.45f);
        barraTerminal = barra.rectTransform;

        tituloTerminal = CriarElementoTerminal<TextMeshProUGUI>("Mensagem", painelTerminal,
            Vector2.zero, Vector2.one);
        tituloTerminal.alignment = TextAlignmentOptions.Center;
        tituloTerminal.fontStyle = FontStyles.Bold;
        tituloTerminal.textWrappingMode = TextWrappingModes.NoWrap;
        tituloTerminal.enableAutoSizing = true;
        tituloTerminal.fontSizeMin = 10f;
        tituloTerminal.fontSizeMax = 50f;
        tituloTerminal.margin = Vector4.zero;
        tituloTerminal.rectTransform.offsetMin = new Vector2(18f, 0f);
        tituloTerminal.rectTransform.offsetMax = new Vector2(-18f, 0f);

        estadoPortao = CriarElementoTerminal<TextMeshProUGUI>("Estado do portão", painelTerminal,
            new Vector2(0f, 0.08f), new Vector2(1f, 0.25f));
        estadoPortao.alignment = TextAlignmentOptions.Center;
        estadoPortao.fontSize = 17f;
        estadoPortao.color = new Color32(156, 191, 186, 255);
        estadoPortao.text = "O PORTÃO ESTÁ ABERTO";
    }

    private void AtualizarPainelTerminal(float tempo)
    {
        float entrada = Mathf.SmoothStep(0f, 1f, tempo / DuracaoEntradaTerminal);
        float saida = Mathf.Clamp01((DuracaoResultadoTerminal - tempo) / DuracaoSaidaTerminal);
        resultadoTerminal.alpha = entrada * saida;
        Rect area = areaResultadoTerminal.rect;
        float largura = Mathf.Min(620f, Mathf.Min(area.width * 0.86f, area.height * 2.4f));
        painelTerminal.sizeDelta = new Vector2(largura * Mathf.Lerp(0.7f, 1f, entrada), largura * 0.25f);

        float progresso = Mathf.Clamp01(tempo / DuracaoResultadoTerminal);
        barraTerminal.anchorMax = new Vector2(1f - progresso, 0.009f);

        bool mostrarContagem = tempo >= TrocaMensagemTerminal;
        float fadeTexto = Mathf.Clamp01(Mathf.Abs(tempo - TrocaMensagemTerminal) / DuracaoFadeTexto);
        float tempoDaMensagem = mostrarContagem ? tempo - TrocaMensagemTerminal : tempo;
        float pulso = 0.5f + 0.5f * Mathf.Cos(tempoDaMensagem * PiscadelasPorSegundo * 2f * Mathf.PI);
        float piscar = Mathf.Lerp(0.18f, 1f, Mathf.SmoothStep(0f, 1f, pulso));
        if (mostrarContagem && tituloTerminal.text != textoTerminaisRestantes)
            tituloTerminal.text = textoTerminaisRestantes;
        tituloTerminal.color = new Color(DestaqueTerminal.r, DestaqueTerminal.g, DestaqueTerminal.b,
            fadeTexto * piscar);

        bool mostrarPortao = mostrarContagem && todosTerminaisHackeados;
        if (estadoPortao.gameObject.activeSelf != mostrarPortao)
            estadoPortao.gameObject.SetActive(mostrarPortao);
        estadoPortao.alpha = fadeTexto;
    }

    private static T CriarElementoTerminal<T>(string nome, RectTransform pai, Vector2 minimo, Vector2 maximo)
        where T : Graphic
    {
        var objeto = new GameObject(nome, typeof(RectTransform));
        var rect = (RectTransform)objeto.transform;
        rect.SetParent(pai, false);
        rect.anchorMin = minimo;
        rect.anchorMax = maximo;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        var elemento = objeto.AddComponent<T>();
        elemento.raycastTarget = false;
        return elemento;
    }

    // Decide quando o ecrã falha e faz a luz tremer
    void AtualizarFalhas()
    {
        if (!falhasAtivas || abertura < 0.5f)
            return;

        float agora = Time.unscaledTime;

        if (agora >= proximaFalha)
        {
            fimFalha = agora + Random.Range(0.08f, 0.25f);
            sementeFalha = Random.Range(0, 100000);
            desvioFalha = Random.Range(-14f, 14f) * intensidadeFalhas;
            proximaFalha = agora + Random.Range(intervaloMin, intervaloMax);
        }

        // Pequeno tremor de brilho
        if (agora >= proximoTremer)
        {
            tremer = Random.Range(0.82f, 1f);
            proximoTremer = agora + 0.06f;
        }
    }

    bool FalhaAtiva()
    {
        return falhasAtivas && Time.unscaledTime < fimFalha;
    }

    bool EstaConcluido(Objetivo o)
    {
        switch (o.tipo)
        {
            case TipoObjetivo.Minigames:
                return player != null && player.minigamesCompletos >= minigamesTotal;

            case TipoObjetivo.Dinamite:
                return CheckpointData.IsDone(idDinamite)
                    || CheckpointData.IsDone(idParede)
                    || (player != null && player.hasdynamite);

            case TipoObjetivo.Parede:
                return CheckpointData.IsDone(idParede);

            default:
                return o.concluidoManual;
        }
    }

    // Para objetivos do tipo Manual
    public void CompletarObjetivo(int indice)
    {
        if (indice >= 0 && indice < objetivos.Count)
            objetivos[indice].concluidoManual = true;
    }

    /* ===========================================
    Prompts de interação
    =============================================*/

    public void MostrarPrompt(object dono, string texto)
    {
        promptDono = dono;
        promptTexto = texto;
    }

    // Só esconde se o prompt for do mesmo dono
    public void EsconderPrompt(object dono)
    {
        if (promptDono == dono)
        {
            promptDono = null;
            promptTexto = null;
        }
    }

    /* ===========================================
    Desenho
    =============================================*/

    void CriarEstilos()
    {
        if (estiloAviso != null)
            return;

        estiloAviso = new GUIStyle(GUI.skin.label);
        estiloAviso.alignment = TextAnchor.MiddleCenter;
        estiloAviso.fontStyle = FontStyle.Bold;
        estiloAviso.wordWrap = true;

        estiloLabel = new GUIStyle(GUI.skin.label);
        estiloLabel.wordWrap = true;
        estiloLabel.richText = false;
    }

    // Mesma cor em todos os estados (assim o rato por cima não muda nada)
    void DefinirCor(GUIStyle s, Color c)
    {
        s.normal.textColor = c;
        s.hover.textColor = c;
        s.active.textColor = c;
        s.focused.textColor = c;
        s.onNormal.textColor = c;
        s.onHover.textColor = c;
        s.onActive.textColor = c;
        s.onFocused.textColor = c;
    }

    void OnGUI()
    {
        CriarEstilos();

        // Só desenha: ignora todos os eventos de rato/teclado do IMGUI
        if (Event.current.type != EventType.Repaint)
            return;

        // Prompt de interação
        if (!string.IsNullOrEmpty(promptTexto))
        {
            estiloAviso.fontSize = tamanhoFonte;
            Rect areaPrompt = new Rect(Screen.width * 0.2f, Screen.height * 0.85f, Screen.width * 0.6f, 60f);
            DesenharTextoAviso(areaPrompt, promptTexto);
        }

        if (abertura > 0.01f && (resultadoTerminal == null || !resultadoTerminal.gameObject.activeSelf))
            DesenharGadget();
    }

    // Texto branco com sombra para ler bem em qualquer fundo
    void DesenharTextoAviso(Rect area, string texto)
    {
        DefinirCor(estiloAviso, Color.black);
        GUI.Label(new Rect(area.x + 2f, area.y + 2f, area.width, area.height), texto, estiloAviso);

        DefinirCor(estiloAviso, Color.white);
        GUI.Label(area, texto, estiloAviso);
    }

    /* ---------- Helpers de desenho ---------- */

    void Caixa(Rect r, Color c)
    {
        c.a *= alphaGeral;
        GUI.color = c;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    void Contorno(Rect r, Color c, float e)
    {
        Caixa(new Rect(r.x, r.y, r.width, e), c);
        Caixa(new Rect(r.x, r.yMax - e, r.width, e), c);
        Caixa(new Rect(r.x, r.y, e, r.height), c);
        Caixa(new Rect(r.xMax - e, r.y, e, r.height), c);
    }

    // Cantos em L, como num HUD
    void Cantos(Rect r, Color c, float tam, float e)
    {
        Caixa(new Rect(r.x, r.y, tam, e), c);
        Caixa(new Rect(r.x, r.y, e, tam), c);

        Caixa(new Rect(r.xMax - tam, r.y, tam, e), c);
        Caixa(new Rect(r.xMax - e, r.y, e, tam), c);

        Caixa(new Rect(r.x, r.yMax - e, tam, e), c);
        Caixa(new Rect(r.x, r.yMax - tam, e, tam), c);

        Caixa(new Rect(r.xMax - tam, r.yMax - e, tam, e), c);
        Caixa(new Rect(r.xMax - e, r.yMax - tam, e, tam), c);
    }

    // Linha entre dois pontos (racha no ecrã)
    void Linha(Vector2 a, Vector2 b, Color c, float espessura)
    {
        Vector2 d = b - a;
        float angulo = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;

        Matrix4x4 anterior = GUI.matrix;
        GUIUtility.RotateAroundPivot(angulo, a);
        Caixa(new Rect(a.x, a.y - espessura / 2f, d.magnitude, espessura), c);
        GUI.matrix = anterior;
    }

    // Parafuso
    void Parafuso(Vector2 centro)
    {
        Caixa(new Rect(centro.x - 4f, centro.y - 4f, 8f, 8f), new Color(0.3f, 0.3f, 0.28f));
        Caixa(new Rect(centro.x - 3f, centro.y - 0.5f, 6f, 1f), new Color(0.05f, 0.05f, 0.05f));
        Caixa(new Rect(centro.x - 0.5f, centro.y - 3f, 1f, 6f), new Color(0.05f, 0.05f, 0.05f));
    }

    void Texto(Rect r, string texto, Color c, TextAnchor alinhamento, int tamanho, FontStyle estilo)
    {
        estiloLabel.alignment = alinhamento;
        estiloLabel.fontSize = tamanho;
        estiloLabel.fontStyle = estilo;

        c.a *= alphaGeral;
        DefinirCor(estiloLabel, c);
        GUI.Label(r, texto, estiloLabel);
    }

    // Durante uma falha, troca alguns caracteres por lixo
    string Corromper(string s)
    {
        if (!FalhaAtiva() || string.IsNullOrEmpty(s))
            return s;

        System.Random r = new System.Random(sementeFalha + s.Length);
        char[] c = s.ToCharArray();

        for (int i = 0; i < c.Length; i++)
        {
            if (c[i] != ' ' && r.NextDouble() < 0.06 * intensidadeFalhas)
                c[i] = simbolos[r.Next(simbolos.Length)];
        }

        return new string(c);
    }

    /* ---------- Gadget ---------- */

    void DesenharGadget()
    {
        GUI.depth = -900;

        float t = Mathf.SmoothStep(0f, 1f, abertura);
        alphaGeral = t * (FalhaAtiva() ? 0.7f : tremer);

        float altura = Mathf.Min(Screen.height * 0.85f, 720f);
        float largura = Mathf.Min(altura * 0.62f, Screen.width * 0.9f);
        Rect corpo = new Rect((Screen.width - largura) / 2f, (Screen.height - altura) / 2f, largura, altura);

        Matrix4x4 matrizAnterior = GUI.matrix;

        // Inclinado (mal montado) e a abrir na vertical
        GUIUtility.RotateAroundPivot(rotacaoGadget, corpo.center);
        GUIUtility.ScaleAroundPivot(new Vector2(1f, Mathf.Lerp(0.6f, 1f, t)), corpo.center);

        // Brilho verde à volta
        Caixa(new Rect(corpo.x - 8f, corpo.y - 8f, corpo.width + 16f, corpo.height + 16f), new Color(corNeon.r, corNeon.g, corNeon.b, 0.05f));
        Caixa(new Rect(corpo.x - 4f, corpo.y - 4f, corpo.width + 8f, corpo.height + 8f), new Color(corNeon.r, corNeon.g, corNeon.b, 0.09f));

        // Corpo
        Caixa(corpo, corCorpo);
        Contorno(corpo, new Color(corNeon.r, corNeon.g, corNeon.b, 0.55f), 2f);

        // Câmara / sensor no topo
        Caixa(new Rect(corpo.center.x - 28f, corpo.y + 9f, 56f, 6f), new Color(0f, 0f, 0f, 0.8f));
        Caixa(new Rect(corpo.center.x + 36f, corpo.y + 9f, 6f, 6f), new Color(corNeon.r, corNeon.g, corNeon.b, 0.8f));

        // Barra inferior
        Caixa(new Rect(corpo.center.x - 35f, corpo.yMax - 16f, 70f, 4f), new Color(corNeon.r, corNeon.g, corNeon.b, 0.5f));

        // Parafusos
        Parafuso(new Vector2(corpo.x + 8f, corpo.y + 8f));
        Parafuso(new Vector2(corpo.xMax - 8f, corpo.y + 8f));
        Parafuso(new Vector2(corpo.x + 8f, corpo.yMax - 8f));
        Parafuso(new Vector2(corpo.xMax - 8f, corpo.yMax - 8f));

        // Ecrã
        Rect ecra = new Rect(corpo.x + 14f, corpo.y + 26f, corpo.width - 28f, corpo.height - 26f - 34f);
        Caixa(ecra, corFundo);

        // Conteúdo do ecrã (coordenadas relativas ao ecrã), com desvio durante falhas
        Matrix4x4 antesEcra = GUI.matrix;
        float desvio = FalhaAtiva() ? desvioFalha * 0.5f : 0f;
        GUI.matrix = GUI.matrix * Matrix4x4.TRS(new Vector3(ecra.x + desvio, ecra.y, 0f), Quaternion.identity, Vector3.one);
        DesenharEcra(ecra.width, ecra.height);
        GUI.matrix = antesEcra;

        Contorno(ecra, new Color(corNeon.r, corNeon.g, corNeon.b, 0.35f), 1f);
        Cantos(ecra, corNeon, 18f, 2f);

        GUI.matrix = matrizAnterior;
        GUI.color = Color.white;
        alphaGeral = 1f;
    }

    // Conteúdo do ecrã (coordenadas relativas ao ecrã)
    void DesenharEcra(float w, float h)
    {
        Color neonFraco = new Color(corNeon.r, corNeon.g, corNeon.b, 0.55f);
        bool falha = FalhaAtiva();

        // Linhas de scanner
        for (float yy = 0f; yy < h; yy += 4f)
            Caixa(new Rect(0f, yy, w, 1f), new Color(corNeon.r, corNeon.g, corNeon.b, 0.06f));

        // Barra de varrimento a descer
        float yBarra = Mathf.Repeat(Time.unscaledTime * 70f, h + 40f) - 40f;
        Caixa(new Rect(0f, yBarra, w, 40f), new Color(corNeon.r, corNeon.g, corNeon.b, 0.05f));

        float m = 16f;
        float y = 10f;

        // Cabeçalho
        Texto(new Rect(m, y, w * 0.65f, 20f), Corromper(nomeSistema), neonFraco, TextAnchor.MiddleLeft, 13, FontStyle.Normal);

        bool piscar = Mathf.Repeat(Time.unscaledTime, 1f) < 0.6f;

        Texto(new Rect(w - m - 90f, y, 90f, 20f), "BAT 17%", piscar ? neonFraco : new Color(corAlerta.r, corAlerta.g, corAlerta.b, 0.8f), TextAnchor.MiddleRight, 13, FontStyle.Normal);

        y += 26f;
        Caixa(new Rect(m, y, w - m * 2f, 1f), neonFraco);
        y += 12f;

        // Título (com separação de cores durante falhas)
        Rect rTitulo = new Rect(m, y, w - m * 2f, 32f);
        string titulo = Corromper("MISSÃO ATIVA");

        if (falha)
        {
            Texto(new Rect(rTitulo.x - 3f, rTitulo.y, rTitulo.width, rTitulo.height), titulo, new Color(0.7f, 1f, 0.3f, 0.6f), TextAnchor.MiddleLeft, 26, FontStyle.Bold);
            Texto(new Rect(rTitulo.x + 3f, rTitulo.y, rTitulo.width, rTitulo.height), titulo, new Color(0.1f, 0.6f, 0.4f, 0.6f), TextAnchor.MiddleLeft, 26, FontStyle.Bold);
        }

        Texto(rTitulo, titulo, corNeon, TextAnchor.MiddleLeft, 26, FontStyle.Bold);
        y += 36f;

        // Progresso
        int feitos = 0;

        foreach (Objetivo o in objetivos)
            if (EstaConcluido(o))
                feitos++;

        float prog = objetivos.Count > 0 ? (float)feitos / objetivos.Count : 0f;

        Caixa(new Rect(m, y, w - m * 2f, 8f), new Color(corNeon.r, corNeon.g, corNeon.b, 0.15f));
        Caixa(new Rect(m, y, (w - m * 2f) * prog, 8f), corNeon);
        y += 10f;

        Texto(new Rect(m, y, w - m * 2f, 18f), "PROGRESSO " + Mathf.RoundToInt(prog * 100f) + "%  [" + feitos + "/" + objetivos.Count + "]", neonFraco, TextAnchor.MiddleRight, 12, FontStyle.Normal);
        y += 30f;

        // Lista de objetivos
        float xTexto = m + 30f;
        float larguraTexto = w - xTexto - m;

        foreach (Objetivo o in objetivos)
        {
            // Não deixa sair do ecrã
            if (y > h - 80f)
                break;

            bool feito = EstaConcluido(o);
            Color cor = feito ? corFeito : corNeon;

            string texto = o.texto;

            if (o.tipo == TipoObjetivo.Minigames && player != null)
                texto += " (" + Mathf.Min(player.minigamesCompletos, minigamesTotal) + "/" + minigamesTotal + ")";

            // Altura do texto
            estiloLabel.fontSize = 17;
            estiloLabel.fontStyle = FontStyle.Bold;
            float hTexto = estiloLabel.CalcHeight(new GUIContent(texto), larguraTexto);

            // Checkbox (só desenho, não é clicável)
            Rect caixa = new Rect(m, y + 2f, 18f, 18f);
            Contorno(caixa, cor, 2f);

            if (feito)
                Caixa(new Rect(caixa.x + 5f, caixa.y + 5f, 8f, 8f), cor);

            Texto(new Rect(xTexto, y, larguraTexto, hTexto), Corromper(texto), cor, TextAnchor.UpperLeft, 17, FontStyle.Bold);

            // Risca o texto quando concluído
            if (feito)
            {
                float larg = Mathf.Min(estiloLabel.CalcSize(new GUIContent(texto)).x, larguraTexto);
                Caixa(new Rect(xTexto, y + 10f, larg, 2f), cor);
            }

            y += hTexto + 2f;

            // A dica só aparece enquanto o objetivo não está concluído
            if (!feito && !string.IsNullOrEmpty(o.dica))
            {
                string dica = "> DICA: " + o.dica;

                estiloLabel.fontSize = 14;
                estiloLabel.fontStyle = FontStyle.Italic;
                float hDica = estiloLabel.CalcHeight(new GUIContent(dica), larguraTexto);

                Texto(new Rect(xTexto, y, larguraTexto, hDica), Corromper(dica), neonFraco, TextAnchor.UpperLeft, 14, FontStyle.Italic);
                y += hDica;
            }
            else if (feito)
            {
                Texto(new Rect(xTexto, y, larguraTexto, 18f), "> CONCLUÍDO", new Color(corFeito.r, corFeito.g, corFeito.b, 0.8f), TextAnchor.UpperLeft, 13, FontStyle.Normal);
                y += 18f;
            }

            y += 10f;
            Caixa(new Rect(m, y, w - m * 2f, 1f), new Color(corNeon.r, corNeon.g, corNeon.b, 0.12f));
            y += 14f;
        }

        // Racha no ecrã
        Color racha = new Color(corNeon.r, corNeon.g, corNeon.b, 0.5f);
        Vector2 r0 = new Vector2(w - 70f, 0f);
        Vector2 r1 = new Vector2(w - 56f, 38f);
        Vector2 r2 = new Vector2(w - 74f, 72f);
        Vector2 r3 = new Vector2(w - 48f, 118f);

        Linha(r0, r1, racha, 1.5f);
        Linha(r1, r2, racha, 1.5f);
        Linha(r2, r3, racha, 1.5f);
        Linha(r1, new Vector2(w - 30f, 52f), racha, 1f);

        // Faixas de interferência durante a falha
        if (falha)
        {
            System.Random rnd = new System.Random(sementeFalha);

            for (int i = 0; i < 3; i++)
            {
                float by = (float)rnd.NextDouble() * (h - 20f);
                float bh = 3f + (float)rnd.NextDouble() * 9f;
                float bx = (float)rnd.NextDouble() * w * 0.5f;
                float bw = w * (0.3f + (float)rnd.NextDouble() * 0.7f);

                Caixa(new Rect(bx, by, Mathf.Min(bw, w - bx), bh), new Color(corNeon.r, corNeon.g, corNeon.b, 0.3f));
            }
        }

        // Rodapé
        string cursor = piscar ? "_" : " ";
        Texto(new Rect(0f, h - 28f, w, 22f), "[" + teclaAbrir + "] FECHAR" + cursor, neonFraco, TextAnchor.MiddleCenter, 13, FontStyle.Normal);
    }
}