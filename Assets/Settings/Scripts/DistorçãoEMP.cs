using UnityEngine;

// Estática de TV nas bordas do ecrã quando o player é atingido pela EMP (inibição).
public class InhibitionStatic : MonoBehaviour
{
    public static InhibitionStatic Instance { get; private set; }

    // Força da estática nas bordas (0 a 1)
    public float maxAlpha = 0.25f;

    // Onde a estática começa a aparecer (0 = desde o centro, 1 = só nos cantos)
    // Quanto maior, mais vazio fica o centro
    [Range(0f, 0.95f)] public float centerClear = 0.4f;

    // Rapidez a aparecer e a desaparecer (1 / segundos)
    public float fadeInSpeed = 6f;
    public float fadeOutSpeed = 4f;

    // Duração mínima da estática de cada vez que é atingido
    public float minDuration = 0.6f;

    // Resolução do ruído (maior = grão mais fino) e frequência com que muda
    public int noiseWidth = 320;
    public int noiseHeight = 180;
    public float noiseInterval = 0.08f;

    private Texture2D noise;
    private Color32[] pixels;
    private float[] mask;               // 0 no centro, 1 nas bordas
    private float builtCenterClear = -1f;
    private float nextNoiseUpdate;

    private float endTime;
    private float fade;                 // 0 a 1

    void Awake()
    {
        Instance = this;

        noise = new Texture2D(noiseWidth, noiseHeight, TextureFormat.RGBA32, false);
        noise.filterMode = FilterMode.Bilinear;   // mistura os pixels, sem aspeto de quadrados
        noise.wrapMode = TextureWrapMode.Clamp;

        pixels = new Color32[noiseWidth * noiseHeight];
        mask = new float[noiseWidth * noiseHeight];

        BuildMask();
    }

    // Calcula a máscara: transparente no centro, mais forte para as bordas
    void BuildMask()
    {
        for (int y = 0; y < noiseHeight; y++)
        {
            for (int x = 0; x < noiseWidth; x++)
            {
                float dx = (x / (float)(noiseWidth - 1)) * 2f - 1f;
                float dy = (y / (float)(noiseHeight - 1)) * 2f - 1f;

                // distância ao centro: 0 no meio, 1 nos cantos
                float d = Mathf.Sqrt(dx * dx + dy * dy) / 1.4142f;

                mask[y * noiseWidth + x] = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(centerClear, 1f, d));
            }
        }

        builtCenterClear = centerClear;
    }

    // Chamado pelo Player quando é inibido
    public void Show(float duration)
    {
        endTime = Mathf.Max(endTime, Time.unscaledTime + Mathf.Max(duration, minDuration));
    }

    void Update()
    {
        bool active = Time.unscaledTime < endTime;
        float speed = active ? fadeInSpeed : fadeOutSpeed;

        fade = Mathf.MoveTowards(fade, active ? 1f : 0f, speed * Time.unscaledDeltaTime);
    }

    void OnGUI()
    {
        if (fade <= 0.001f || Event.current.type != EventType.Repaint)
            return;

        GUI.depth = -1000;   // por cima de tudo

        // Se mudares o Center Clear no Inspector, refaz a máscara
        if (!Mathf.Approximately(builtCenterClear, centerClear))
            BuildMask();

        // Gera ruído novo de tempos a tempos
        if (Time.unscaledTime >= nextNoiseUpdate)
        {
            for (int i = 0; i < pixels.Length; i++)
            {
                byte v = (byte)Random.Range(0, 256);
                byte a = (byte)(mask[i] * maxAlpha * 255f);
                pixels[i] = new Color32(v, v, v, a);
            }

            noise.SetPixels32(pixels);
            noise.Apply(false);

            nextNoiseUpdate = Time.unscaledTime + noiseInterval;
        }

        Color previous = GUI.color;

        GUI.color = new Color(1f, 1f, 1f, fade);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), noise, ScaleMode.StretchToFill);

        GUI.color = previous;
    }
}