using UnityEngine;
using UnityEngine.UI;

public enum TileType
{
    Straight,
    Corner
}

public enum CircuitDirection
{
    Up,
    Right,
    Down,
    Left
}

public class CircuitTile : MonoBehaviour
{
    public Image image;
    public TileType type;

    [Header("Sprites (um por tipo de peça)")]
    [Tooltip("Desenhada na orientação base: liga Esquerda + Direita")]
    public Sprite straightSprite;
    [Tooltip("Desenhada na orientação base: liga Esquerda + Baixo")]
    public Sprite cornerSprite;

    public int rotation;

    public Color poweredColor = new Color(0.2f, 1f, 0.4f);
    public Color unpoweredColor = Color.white;

    public bool isPowered;

    private CircuitPuzzle puzzle;
    private Outline glow;

    private int initialRotation;
    private bool initialSaved;

    private void Awake()
    {
        // Guarda a rotacao inicial UMA so vez (nunca e sobrescrita).
        if (!initialSaved)
        {
            rotation = NormalizeRotation(rotation);
            initialRotation = rotation;
            initialSaved = true;
        }

        if (image == null)
            image = GetComponent<Image>();

        if (image != null)
        {
            glow = image.GetComponent<Outline>();

            if (glow == null)
                glow = image.gameObject.AddComponent<Outline>();

            glow.effectColor = poweredColor;
            glow.effectDistance = new Vector2(5, 5);
            glow.enabled = false;
        }

        // peças postas à mão também ficam com o sprite certo para o seu tipo
        ApplySprite();
    }

    // Define o tipo e a rotação inicial da peça (usar na geração procedural).
    // Também atualiza a rotação a que o ResetTile volta.
    public void Setup(TileType newType, int newRotation)
    {
        if (image == null)
            image = GetComponent<Image>();

        type = newType;

        rotation = NormalizeRotation(newRotation);
        initialRotation = rotation;
        initialSaved = true;

        ApplySprite();
        UpdateRotation();
        SetPowered(false);
    }

    // Muda só o tipo (e o sprite correspondente), mantendo a rotação
    public void SetType(TileType newType)
    {
        type = newType;
        ApplySprite();
    }

    // Liga a imagem ao tipo da peça
    private void ApplySprite()
    {
        if (image == null)
            return;

        Sprite sprite = type == TileType.Straight ? straightSprite : cornerSprite;

        // se não houver sprite para este tipo, deixa a imagem como está
        if (sprite != null)
            image.sprite = sprite;
    }

    public void SetPuzzle(CircuitPuzzle circuitPuzzle)
    {
        puzzle = circuitPuzzle;

        // Ja nao mexe no initialRotation.
        rotation = NormalizeRotation(rotation);
        UpdateRotation();
    }

    public void Rotate()
    {
        if (puzzle != null && puzzle.IsSolved)
            return;

        rotation = NormalizeRotation(rotation + 90);

        UpdateRotation();
        puzzle?.CheckPower();
    }

    private static int NormalizeRotation(int value)
    {
        return ((value % 360) + 360) % 360;
    }

    private void UpdateRotation()
    {
        if (image != null)
        {
            image.rectTransform.localRotation =
                Quaternion.Euler(0, 0, -rotation);
        }
    }

    public bool[] GetConnections()
    {
        return ComputeConnections(type, rotation);
    }

    // Ligacoes de uma peca de um dado tipo e rotacao (usado tambem pelo gerador do puzzle)
    public static bool[] ComputeConnections(TileType tileType, int tileRotation)
    {
        // Indices: 0 = Cima, 1 = Direita, 2 = Baixo, 3 = Esquerda
        bool[] connections = new bool[4];

        // Orientacao base (rotation = 0):
        //   Reta  -> Esquerda + Direita
        //   Curva -> Esquerda + Baixo
        if (tileType == TileType.Straight)
        {
            connections[3] = true;
            connections[1] = true;
        }
        else
        {
            connections[3] = true;
            connections[2] = true;
        }

        bool[] rotated = new bool[4];

        // Rotation em sentido horario, igual ao visual (Euler 0,0,-rotation).
        int turns = (NormalizeRotation(tileRotation) / 90) % 4;

        for (int i = 0; i < 4; i++)
        {
            if (connections[i])
                rotated[(i + turns) % 4] = true;
        }

        return rotated;
    }

    public void SetPowered(bool powered)
    {
        isPowered = powered;

        if (image != null)
            image.color = powered ? poweredColor : unpoweredColor;

        if (glow != null)
            glow.enabled = powered;
    }

    public void ResetTile()
    {
        rotation = initialRotation;

        UpdateRotation();
        SetPowered(false);
    }
}