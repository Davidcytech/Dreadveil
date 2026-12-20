using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Gera e gere o puzzle de circuitos (entrada à esquerda, saída à direita).
///
/// Geração:
///  1. Caminho da solução: DFS aleatório com backtracking (sem cruzamentos) da entrada até à saída,
///     com relaxamento progressivo de comprimento e fallback garantido.
///  2. Peças de enchimento: TODAS as casas da grelha recebem peça. Os cantos de enchimento
///     são espalhados de forma uniforme (best-candidate).
///  3. Anti-atalho: um solver (BFS) calcula o caminho mais curto possível com os tipos de
///     peça gerados e repara layouts com atalhos.
///  4. Mistura inicial: roda as peças do caminho (e as de enchimento) e garante que o puzzle
///     não começa resolvido.
/// </summary>
public class CircuitPuzzle : MonoBehaviour
{
    // Direcoes (iguais ao indice usado no CircuitTile): 0 = Cima, 1 = Direita, 2 = Baixo, 3 = Esquerda
    private const int DirUp = 0;
    private const int DirRight = 1;
    private const int DirDown = 2;
    private const int DirLeft = 3;

    private static readonly int[] DR = { -1, 0, 1, 0 };
    private static readonly int[] DC = { 0, 1, 0, -1 };

    /* ===========================================
    Grelha
    =============================================*/

    [Header("Grelha")]
    [Tooltip("Prefab de uma peça (CircuitTile + Image).")]
    public CircuitTile tilePrefab;
    [Min(2)] public int columns = 6;
    [Min(2)] public int rows = 5;
    [Tooltip("Se ativo, lê o nº de colunas e linhas das peças que já estão na grelha (ignora Columns/Rows acima).")]
    public bool detectGridFromScene = true;
    [Tooltip("Linha da entrada (0 = topo). -1 = aleatória. Ignorado se o Start Marker estiver atribuído.")]
    public int startRow = -1;
    [Tooltip("Linha da saída (0 = topo). -1 = aleatória. Ignorado se o End Marker estiver atribuído.")]
    public int endRow = -1;
    [Tooltip("Ajusta o tamanho das células ao tamanho da grelha. Se a grelha ainda não tiver GridLayoutGroup, é sempre ajustado.")]
    public bool autoFitCellSize = false;

    [Header("Sprites (opcional)")]
    [Tooltip("Se vazio, usa o sprite que está no prefab da peça.")]
    public Sprite straightSprite;
    public Sprite cornerSprite;

    /* ===========================================
    Caminho da solução
    =============================================*/

    [Header("Caminho da solução")]
    [Tooltip("Comprimento mínimo do caminho, em % das casas da grelha.")]
    [Range(0.2f, 0.9f)] public float minPathPercent = 0.45f;
    [Tooltip("Comprimento ideal do caminho, em % das casas da grelha.")]
    [Range(0.2f, 0.95f)] public float idealPathPercent = 0.6f;
    [Tooltip("Percentagem de curvas desejada no caminho.")]
    [Range(0.1f, 0.9f)] public float targetCornerRatio = 0.5f;
    [Tooltip("Máximo de curvas seguidas (evita escadas enormes).")]
    [Min(1)] public int maxConsecutiveCorners = 3;
    [Tooltip("Penaliza o caminho por colar a si próprio (0 = indiferente).")]
    [Range(0f, 3f)] public float compactnessPenalty = 1f;
    [Tooltip("Quantos caminhos candidatos gera para escolher o melhor.")]
    [Min(1)] public int pathCandidates = 40;

    [Header("Debug / Visualização")]
    public bool showSolutionInEditor = false;
    public Color solutionGizmoColor = new Color(0.2f, 0.9f, 1f, 0.9f);

    /* ===========================================
    Peças de enchimento
    =============================================*/

    [Header("Peças de enchimento")]
    [Tooltip("Percentagem de cantos nas peças que não fazem parte do caminho.")]
    [Range(0f, 1f)] public float decoyCornerRatio = 0.5f;
    [Tooltip("A solução mais curta possível tem de ter pelo menos esta fração do caminho desenhado (evita atalhos).")]
    [Range(0.3f, 1f)] public float minShortcutRatio = 0.75f;
    [Tooltip("Quantos layouts de enchimento tenta até não haver atalhos.")]
    [Min(1)] public int decoyAttempts = 40;
    [Tooltip("Quantas posições testa para espalhar cada canto (mais = mais uniforme).")]
    [Min(1)] public int spreadSamples = 6;

    /* ===========================================
    Mistura inicial
    =============================================*/

    [Header("Mistura inicial")]
    [Tooltip("Mínimo de peças do caminho que começam mal rodadas.")]
    [Range(0.3f, 1f)] public float minWrongPathPercent = 0.6f;

    /* ===========================================
    Geral
    =============================================*/

    [Header("Geral")]
    public bool generateOnAwake = true;
    [Tooltip("0 = aleatório em cada geração. Outro valor = sempre o mesmo puzzle.")]
    public int seed = 0;
    [Tooltip("O quadrado/objeto da ENTRADA que está na cena. A entrada do puzzle fica na linha mais próxima dele.")]
    public RectTransform startMarker;
    [Tooltip("O quadrado/objeto da SAÍDA que está na cena. A saída do puzzle fica na linha mais próxima dele.")]
    public RectTransform endMarker;
    public bool debugLog = false;

    public event Action OnSolved;
    public bool IsSolved { get; private set; }

    public int StartRow { get { return startR; } }
    public int EndRow { get { return endR; } }

    /* ===========================================
    Estado interno
    =============================================*/

    private struct Step
    {
        public int r, c;
        public int inDir;       // direcao em que se entra na peca
        public int outDir;      // direcao em que se sai da peca
        public TileType type;
    }

    private class PathResult
    {
        public List<Step> steps;
        public float score;
    }

    private CircuitTile[,] tiles;
    private bool[,] powered;
    private List<float> detectedRowYs;
    private Sprite learnedStraight;
    private Sprite learnedCorner;
    private System.Random rng;

    private int startR;
    private int endR;

    private List<Step> path;
    private bool[][] solutionMasks;

    private void Awake()
    {
        if (generateOnAwake)
            Generate();
    }

    /* ===========================================
    API publica
    =============================================*/

    [ContextMenu("Gerar novo puzzle")]
    public void Generate()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning(name + ": a geração só funciona em Play Mode.", this);
            return;
        }

        List<GameObject> oldRoots = CollectOldTileRoots();
        CircuitTile template = tilePrefab != null ? tilePrefab : GetComponentInChildren<CircuitTile>(true);

        if (template == null)
        {
            Debug.LogError(name + ": atribui o Tile Prefab (ou deixa pelo menos uma peça CircuitTile na grelha).", this);
            return;
        }

        LearnSprites();
        DetectGridFromScene();

        columns = Mathf.Max(2, columns);
        rows = Mathf.Max(2, rows);

        rng = seed != 0 ? new System.Random(seed) : new System.Random();
        IsSolved = false;
        tiles = null;

        powered = new bool[rows, columns];

        SetupGridLayout();
        PickStartAndEnd();

        path = BuildPath();
        TileType[,] types = BuildTypes(path);

        SpawnTiles(types, template);
        RemoveOldTiles(oldRoots);
        ScrambleTiles();
        AlignMarkers();

        CheckPower();
    }

    public void ResetPuzzle()
    {
        if (tiles == null)
            return;

        IsSolved = false;

        foreach (CircuitTile tile in tiles)
        {
            if (tile != null)
                tile.ResetTile();
        }

        CheckPower();
    }

    public void CheckPower()
    {
        if (tiles == null)
            return;

        bool solved = Evaluate(powered);

        for (int r = 0; r < rows; r++)
        {
            for (int c = 0; c < columns; c++)
                tiles[r, c].SetPowered(powered[r, c]);
        }

        if (solved && !IsSolved)
        {
            IsSolved = true;
            if (OnSolved != null)
                OnSolved();
        }
    }

    /* ===========================================
    Energia
    =============================================*/

    private bool Evaluate(bool[,] result)
    {
        Array.Clear(result, 0, result.Length);

        bool[][] conn = new bool[rows * columns][];

        for (int r = 0; r < rows; r++)
        {
            for (int c = 0; c < columns; c++)
                conn[r * columns + c] = tiles[r, c].GetConnections();
        }

        if (!conn[startR * columns][DirLeft])
            return false;

        Queue<Vector2Int> queue = new Queue<Vector2Int>();
        result[startR, 0] = true;
        queue.Enqueue(new Vector2Int(0, startR));

        while (queue.Count > 0)
        {
            Vector2Int cell = queue.Dequeue();
            bool[] here = conn[cell.y * columns + cell.x];

            for (int d = 0; d < 4; d++)
            {
                if (!here[d])
                    continue;

                int nr = cell.y + DR[d];
                int nc = cell.x + DC[d];

                if (!InBounds(nr, nc) || result[nr, nc])
                    continue;

                if (!conn[nr * columns + nc][(d + 2) % 4])
                    continue;

                result[nr, nc] = true;
                queue.Enqueue(new Vector2Int(nc, nr));
            }
        }

        return result[endR, columns - 1] && conn[endR * columns + (columns - 1)][DirRight];
    }

    /* ===========================================
    Grelha / pecas
    =============================================*/

    private List<GameObject> CollectOldTileRoots()
    {
        List<GameObject> roots = new List<GameObject>();

        foreach (CircuitTile t in GetComponentsInChildren<CircuitTile>(true))
        {
            Transform root = t.transform;

            while (root.parent != null && root.parent != transform)
                root = root.parent;

            if (root.parent == transform && !roots.Contains(root.gameObject))
                roots.Add(root.gameObject);
        }

        return roots;
    }

    private void RemoveOldTiles(List<GameObject> roots)
    {
        foreach (GameObject go in roots)
        {
            if (go == null)
                continue;

            go.SetActive(false);
            Destroy(go);
        }
    }

    private void LearnSprites()
    {
        learnedStraight = null;
        learnedCorner = null;

        CircuitTile[] existing = GetComponentsInChildren<CircuitTile>(true);

        foreach (CircuitTile t in existing)
        {
            if (learnedStraight == null && t.straightSprite != null)
                learnedStraight = t.straightSprite;

            if (learnedCorner == null && t.cornerSprite != null)
                learnedCorner = t.cornerSprite;
        }

        foreach (CircuitTile t in existing)
        {
            Image img = t.image != null ? t.image : t.GetComponent<Image>();
            Sprite sprite = img != null ? img.sprite : null;

            if (sprite == null)
                continue;

            if (t.type == TileType.Straight && learnedStraight == null)
                learnedStraight = sprite;
            else if (t.type == TileType.Corner && learnedCorner == null)
                learnedCorner = sprite;
        }
    }

    private void DetectGridFromScene()
    {
        detectedRowYs = null;

        if (!detectGridFromScene)
            return;

        CircuitTile[] old = GetComponentsInChildren<CircuitTile>(true);

        if (old.Length < 4)
            return;

        GridLayoutGroup layout = GetComponent<GridLayoutGroup>();
        Vector3 scale = transform.lossyScale;

        float tolX;
        float tolY;

        if (layout != null && layout.cellSize.x > 0f && layout.cellSize.y > 0f)
        {
            tolX = layout.cellSize.x * scale.x * 0.5f;
            tolY = layout.cellSize.y * scale.y * 0.5f;
        }
        else
        {
            RectTransform first = (RectTransform)old[0].transform;
            tolX = first.rect.width * scale.x * 0.5f;
            tolY = first.rect.height * scale.y * 0.5f;
        }

        List<float> xs = new List<float>();
        List<float> ys = new List<float>();

        foreach (CircuitTile t in old)
        {
            xs.Add(t.transform.position.x);
            ys.Add(t.transform.position.y);
        }

        List<float> columnCenters = ClusterValues(xs, tolX);
        List<float> rowCenters = ClusterValues(ys, tolY);

        if (columnCenters.Count * rowCenters.Count != old.Length)
        {
            if (debugLog)
                Debug.LogWarning(name + ": não consegui ler a grelha das peças existentes, uso Columns/Rows do Inspector.", this);

            return;
        }

        columns = columnCenters.Count;
        rows = rowCenters.Count;

        rowCenters.Reverse();
        detectedRowYs = rowCenters;
    }

    private static List<float> ClusterValues(List<float> values, float tol)
    {
        values.Sort();

        List<float> centers = new List<float>();
        float sum = 0f;
        int n = 0;
        float last = 0f;

        foreach (float v in values)
        {
            if (n > 0 && v - last > tol)
            {
                centers.Add(sum / n);
                sum = 0f;
                n = 0;
            }

            sum += v;
            n++;
            last = v;
        }

        if (n > 0)
            centers.Add(sum / n);

        return centers;
    }

    private int RowFromMarker(RectTransform marker)
    {
        float y = marker.position.y;

        if (detectedRowYs != null && detectedRowYs.Count == rows)
        {
            int best = 0;
            float bestDist = float.MaxValue;

            for (int r = 0; r < rows; r++)
            {
                float d = Math.Abs(detectedRowYs[r] - y);

                if (d < bestDist)
                {
                    bestDist = d;
                    best = r;
                }
            }

            return best;
        }

        Vector3[] corners = new Vector3[4];
        ((RectTransform)transform).GetWorldCorners(corners);

        float top = corners[1].y;
        float bottom = corners[0].y;
        float t = Mathf.InverseLerp(top, bottom, y);

        return Mathf.Clamp(Mathf.FloorToInt(t * rows), 0, rows - 1);
    }

    private void SetupGridLayout()
    {
        GridLayoutGroup layout = GetComponent<GridLayoutGroup>();
        bool fit = autoFitCellSize;

        if (layout == null)
        {
            layout = gameObject.AddComponent<GridLayoutGroup>();
            fit = true;
        }

        layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        layout.constraintCount = columns;

        if (fit)
        {
            RectTransform rt = (RectTransform)transform;

            float w = (rt.rect.width - layout.padding.horizontal - layout.spacing.x * (columns - 1)) / columns;
            float h = (rt.rect.height - layout.padding.vertical - layout.spacing.y * (rows - 1)) / rows;
            float size = Mathf.Max(1f, Mathf.Min(w, h));

            layout.cellSize = new Vector2(size, size);
        }
    }

    private void PickStartAndEnd()
    {
        if (startMarker != null)
            startR = RowFromMarker(startMarker);
        else
            startR = (startRow >= 0 && startRow < rows) ? startRow : rng.Next(rows);

        if (endMarker != null)
            endR = RowFromMarker(endMarker);
        else
            endR = (endRow >= 0 && endRow < rows) ? endRow : rng.Next(rows);

        bool bothRandom = startMarker == null && endMarker == null && startRow < 0 && endRow < 0;

        if (bothRandom && startR == endR && rng.NextDouble() < 0.6)
            endR = (startR + 1 + rng.Next(rows - 1)) % rows;
    }

    private void SpawnTiles(TileType[,] types, CircuitTile template)
    {
        tiles = new CircuitTile[rows, columns];

        Sprite sSprite = straightSprite != null ? straightSprite : (template.straightSprite != null ? template.straightSprite : learnedStraight);
        Sprite cSprite = cornerSprite != null ? cornerSprite : (template.cornerSprite != null ? template.cornerSprite : learnedCorner);

        int[,] rotations = new int[rows, columns];
        solutionMasks = new bool[rows * columns][];

        for (int r = 0; r < rows; r++)
        {
            for (int c = 0; c < columns; c++)
                rotations[r, c] = rng.Next(4) * 90;
        }

        foreach (Step step in path)
        {
            bool[] mask = new bool[4];
            mask[(step.inDir + 2) % 4] = true;
            mask[step.outDir] = true;

            solutionMasks[step.r * columns + step.c] = mask;
            rotations[step.r, step.c] = SolutionRotation(step.type, mask);
        }

        for (int r = 0; r < rows; r++)
        {
            for (int c = 0; c < columns; c++)
            {
                CircuitTile tile = Instantiate(template, transform);
                tile.name = "Tile_" + r + "_" + c;

                if (sSprite != null) tile.straightSprite = sSprite;
                if (cSprite != null) tile.cornerSprite = cSprite;

                tile.Setup(types[r, c], rotations[r, c]);
                tile.SetPuzzle(this);

                EnsureClickable(tile);
                tiles[r, c] = tile;
            }
        }
    }

    private void EnsureClickable(CircuitTile tile)
    {
        Button button = tile.GetComponent<Button>();

        if (button == null)
        {
            button = tile.gameObject.AddComponent<Button>();
            button.targetGraphic = tile.image;
            button.transition = Selectable.Transition.None;
        }

        if (button.onClick.GetPersistentEventCount() == 0)
            button.onClick.AddListener(tile.Rotate);
    }

    private void AlignMarkers()
    {
        if (startMarker == null && endMarker == null)
            return;

        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)transform);

        if (startMarker != null)
        {
            Vector3 p = startMarker.position;
            p.y = tiles[startR, 0].transform.position.y;
            startMarker.position = p;
        }

        if (endMarker != null)
        {
            Vector3 p = endMarker.position;
            p.y = tiles[endR, columns - 1].transform.position.y;
            endMarker.position = p;
        }
    }

    /* ===========================================
    Mistura inicial
    =============================================*/

    private void ScrambleTiles()
    {
        int pathLen = path.Count;
        int needWrong = Mathf.Clamp(Mathf.CeilToInt(pathLen * minWrongPathPercent), 1, pathLen);

        for (int attempt = 0; attempt < 30; attempt++)
        {
            List<int> order = new List<int>(pathLen);
            for (int i = 0; i < pathLen; i++)
                order.Add(i);

            Shuffle(order);

            for (int k = 0; k < pathLen; k++)
            {
                Step step = path[order[k]];
                bool mustBeWrong = k < needWrong;

                int rot = mustBeWrong
                    ? RandomWrongRotation(step)
                    : rng.Next(4) * 90;

                tiles[step.r, step.c].Setup(step.type, rot);
            }

            if (!Evaluate(powered))
                return;
        }

        Step first = path[0];
        tiles[first.r, first.c].Setup(first.type, RandomWrongRotation(first));
    }

    private int RandomWrongRotation(Step step)
    {
        bool[] mask = solutionMasks[step.r * columns + step.c];
        List<int> wrong = new List<int>(3);

        for (int turns = 0; turns < 4; turns++)
        {
            if (!SameMask(CircuitTile.ComputeConnections(step.type, turns * 90), mask))
                wrong.Add(turns * 90);
        }

        return wrong.Count > 0 ? wrong[rng.Next(wrong.Count)] : 0;
    }

    private int SolutionRotation(TileType type, bool[] mask)
    {
        List<int> valid = new List<int>(2);

        for (int turns = 0; turns < 4; turns++)
        {
            if (SameMask(CircuitTile.ComputeConnections(type, turns * 90), mask))
                valid.Add(turns * 90);
        }

        return valid.Count > 0 ? valid[rng.Next(valid.Count)] : 0;
    }

    private static bool SameMask(bool[] a, bool[] b)
    {
        for (int i = 0; i < 4; i++)
        {
            if (a[i] != b[i])
                return false;
        }

        return true;
    }

    /* ===========================================
    Caminho da solucao (DFS + Backtracking)
    =============================================*/

    private List<Step> BuildPath()
    {
        int total = rows * columns;
        int minimal = Math.Abs(startR - endR) + columns;

        int minLen0 = Mathf.Clamp(Mathf.RoundToInt(total * minPathPercent), minimal, total);
        int idealLen = Mathf.Clamp(Mathf.RoundToInt(total * Mathf.Max(idealPathPercent, minPathPercent)), minLen0, total);

        for (int relax = 0; relax < 6; relax++)
        {
            int minLen = relax == 5
                ? 1
                : Mathf.Max(minimal, Mathf.RoundToInt(minLen0 * (1f - 0.14f * relax)));

            PathResult best = null;

            for (int i = 0; i < pathCandidates; i++)
            {
                List<Vector2Int> cells = TryDfsPath(minLen, idealLen, maxNodes: 4000);
                if (cells == null || cells.Count == 0)
                    continue;

                List<Step> steps = CellsToSteps(cells);
                int corners = CountCorners(steps);
                PathResult result = ScorePath(steps, corners, idealLen);

                if (best == null || result.score > best.score)
                    best = result;
            }

            if (best != null)
                return best.steps;
        }

        if (debugLog)
            Debug.LogWarning(name + ": a usar caminho fallback garantido.", this);

        return BuildFallbackPath();
    }

    private List<Vector2Int> TryDfsPath(int minLen, int idealLen, int maxNodes)
    {
        bool[,] visited = new bool[rows, columns];
        List<Vector2Int> current = new List<Vector2Int>(rows * columns);
        int budget = maxNodes;

        bool found = DfsWalk(startR, 0, endR, columns - 1, minLen, idealLen, visited, current, ref budget);
        return found ? current : null;
    }

    private bool DfsWalk(
        int r, int c, int gr, int gc,
        int minLen, int idealLen,
        bool[,] visited, List<Vector2Int> current, ref int budget)
    {
        if (budget-- <= 0)
            return false;

        visited[r, c] = true;
        current.Add(new Vector2Int(c, r));

        if (r == gr && c == gc)
        {
            if (current.Count >= minLen)
                return true;

            current.RemoveAt(current.Count - 1);
            visited[r, c] = false;
            return false;
        }

        int[] dirs = { DirRight, DirUp, DirDown, DirLeft };
        Shuffle(dirs);

        float wander = Mathf.Clamp01((idealLen - current.Count) / (float)Math.Max(1, idealLen));
        Array.Sort(dirs, (a, b) =>
        {
            int ra = r + DR[a], ca = c + DC[a];
            int rb = r + DR[b], cb = c + DC[b];

            int da = Math.Abs(gr - ra) + Math.Abs(gc - ca);
            int db = Math.Abs(gr - rb) + Math.Abs(gc - cb);

            float sa = da * (1f - 1.5f * wander) + (float)rng.NextDouble() * 2.2f;
            float sb = db * (1f - 1.5f * wander) + (float)rng.NextDouble() * 2.2f;
            return sa.CompareTo(sb);
        });

        for (int i = 0; i < dirs.Length; i++)
        {
            int d = dirs[i];
            int nr = r + DR[d];
            int nc = c + DC[d];

            if (!InBounds(nr, nc) || visited[nr, nc])
                continue;

            if (nr == gr && nc == gc && current.Count + 1 < minLen)
                continue;

            int touches = CountVisitedNeighbours(visited, nr, nc) - 1;
            if (touches > 1 && compactnessPenalty > 1.5f && rng.NextDouble() < 0.75)
                continue;

            if (DfsWalk(nr, nc, gr, gc, minLen, idealLen, visited, current, ref budget))
                return true;
        }

        current.RemoveAt(current.Count - 1);
        visited[r, c] = false;
        return false;
    }

    private List<Step> CellsToSteps(List<Vector2Int> cells)
    {
        List<Step> steps = new List<Step>(cells.Count);

        for (int i = 0; i < cells.Count; i++)
        {
            Vector2Int cur = cells[i];
            int inDir = (i == 0) ? DirRight : DirectionBetween(cells[i - 1], cur);
            int outDir = (i == cells.Count - 1) ? DirRight : DirectionBetween(cur, cells[i + 1]);

            bool isCorner = ((outDir - inDir + 4) % 4) != 0;

            steps.Add(new Step
            {
                r = cur.y,
                c = cur.x,
                inDir = inDir,
                outDir = outDir,
                type = isCorner ? TileType.Corner : TileType.Straight
            });
        }

        return steps;
    }

    private static int CountCorners(List<Step> steps)
    {
        int count = 0;
        for (int i = 0; i < steps.Count; i++)
            if (steps[i].type == TileType.Corner) count++;
        return count;
    }

    private PathResult ScorePath(List<Step> steps, int corners, int idealLen)
    {
        int len = steps.Count;
        int total = rows * columns;

        float lenScore = 1f - Math.Abs(len - idealLen) / (float)total * 3f;
        float ratio = corners / (float)Math.Max(1, len);
        float ratioScore = 1f - Math.Abs(ratio - targetCornerRatio) * 2f;

        HashSet<int> rowsTouched = new HashSet<int>();
        foreach (Step s in steps)
            rowsTouched.Add(s.r);

        float spread = rowsTouched.Count / (float)rows;

        return new PathResult { steps = steps, score = lenScore + ratioScore + spread };
    }

    private List<Step> BuildFallbackPath()
    {
        List<Vector2Int> cells = new List<Vector2Int>();

        for (int c = 0; c < columns; c++)
            cells.Add(new Vector2Int(c, startR));

        int dir = endR > startR ? 1 : -1;
        for (int r = startR + dir; r != endR + dir && r != startR; r += dir)
            cells.Add(new Vector2Int(columns - 1, r));

        return CellsToSteps(cells);
    }

    private static int DirectionBetween(Vector2Int from, Vector2Int to)
    {
        for (int d = 0; d < 4; d++)
        {
            if (from.y + DR[d] == to.y && from.x + DC[d] == to.x)
                return d;
        }

        return DirRight;
    }

    /* ===========================================
    Pecas de enchimento
    =============================================*/

    private TileType[,] BuildTypes(List<Step> steps)
    {
        TileType[,] baseTypes = new TileType[rows, columns];
        bool[,] onPath = new bool[rows, columns];

        foreach (Step s in steps)
        {
            baseTypes[s.r, s.c] = s.type;
            onPath[s.r, s.c] = true;
        }

        List<Vector2Int> decoyCells = new List<Vector2Int>();
        List<Vector2Int> pathCorners = new List<Vector2Int>();

        for (int r = 0; r < rows; r++)
        {
            for (int c = 0; c < columns; c++)
            {
                if (!onPath[r, c])
                    decoyCells.Add(new Vector2Int(c, r));
                else if (baseTypes[r, c] == TileType.Corner)
                    pathCorners.Add(new Vector2Int(c, r));
            }
        }

        int wantCorners = Mathf.RoundToInt(decoyCells.Count * decoyCornerRatio);
        int minShortcut = Mathf.RoundToInt(steps.Count * minShortcutRatio);

        TileType[,] best = (TileType[,])baseTypes.Clone();
        int bestShortest = -1;

        for (int attempt = 0; attempt < decoyAttempts; attempt++)
        {
            TileType[,] layout = PlaceDecoys(baseTypes, decoyCells, pathCorners, wantCorners);
            int shortest = ShortestSolution(layout);

            if (shortest > bestShortest)
            {
                bestShortest = shortest;
                best = layout;
            }

            if (bestShortest >= minShortcut)
                break;
        }

        bestShortest = RepairShortcuts(best, onPath, minShortcut, bestShortest);

        if (debugLog)
        {
            int corners = CountCorners(steps);
            Debug.Log(name + ": caminho " + steps.Count + " peças (" + corners + " cantos) | " +
                      "solução mais curta possível: " + bestShortest + " | enchimento: " + decoyCells.Count + " peças");
        }

        return best;
    }

    private TileType[,] PlaceDecoys(TileType[,] baseTypes, List<Vector2Int> decoyCells, List<Vector2Int> pathCorners, int wantCorners)
    {
        TileType[,] t = (TileType[,])baseTypes.Clone();

        List<Vector2Int> cornerCells = new List<Vector2Int>(pathCorners);
        List<Vector2Int> remaining = new List<Vector2Int>(decoyCells);

        foreach (Vector2Int d in decoyCells)
            t[d.y, d.x] = TileType.Straight;

        int count = Math.Min(wantCorners, remaining.Count);

        for (int i = 0; i < count; i++)
        {
            int bestIndex = -1;
            float bestScore = -1f;

            for (int s = 0; s < spreadSamples; s++)
            {
                int index = rng.Next(remaining.Count);
                Vector2Int cell = remaining[index];

                float score = MinDistance(cell, cornerCells) + (float)rng.NextDouble() * 0.9f;

                if (score > bestScore)
                {
                    bestScore = score;
                    bestIndex = index;
                }
            }

            Vector2Int chosen = remaining[bestIndex];
            t[chosen.y, chosen.x] = TileType.Corner;
            cornerCells.Add(chosen);

            remaining[bestIndex] = remaining[remaining.Count - 1];
            remaining.RemoveAt(remaining.Count - 1);
        }

        return t;
    }

    private static float MinDistance(Vector2Int cell, List<Vector2Int> others)
    {
        if (others.Count == 0)
            return 99f;

        int best = int.MaxValue;

        foreach (Vector2Int o in others)
        {
            int d = Math.Abs(o.x - cell.x) + Math.Abs(o.y - cell.y);
            if (d < best)
                best = d;
        }

        return best;
    }

    private int RepairShortcuts(TileType[,] t, bool[,] onPath, int minShortcut, int shortest)
    {
        List<Vector2Int> route = new List<Vector2Int>();

        for (int i = 0; i < 200 && shortest < minShortcut; i++)
        {
            ShortestRoute(t, route);

            List<Vector2Int> flippable = new List<Vector2Int>();
            foreach (Vector2Int cell in route)
            {
                if (!onPath[cell.y, cell.x])
                    flippable.Add(cell);
            }

            if (flippable.Count == 0)
                break;

            Vector2Int pick = flippable[rng.Next(flippable.Count)];
            TileType old = t[pick.y, pick.x];
            t[pick.y, pick.x] = old == TileType.Straight ? TileType.Corner : TileType.Straight;

            int now = ShortestSolution(t);

            if (now >= shortest)
                shortest = now;
            else
                t[pick.y, pick.x] = old;
        }

        return shortest;
    }

    private void ShortestRoute(TileType[,] t, List<Vector2Int> route)
    {
        route.Clear();

        int[,,] dist = new int[rows, columns, 4];
        Vector3Int[,,] parent = new Vector3Int[rows, columns, 4];

        for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
                for (int d = 0; d < 4; d++)
                    dist[r, c, d] = -1;

        Queue<Vector3Int> queue = new Queue<Vector3Int>();
        dist[startR, 0, DirRight] = 1;
        parent[startR, 0, DirRight] = new Vector3Int(-1, -1, -1);
        queue.Enqueue(new Vector3Int(startR, 0, DirRight));

        while (queue.Count > 0)
        {
            Vector3Int s = queue.Dequeue();
            int r = s.x;
            int c = s.y;
            int d = s.z;

            bool straight = t[r, c] == TileType.Straight;
            int outs = straight ? 1 : 2;

            for (int k = 0; k < outs; k++)
            {
                int o = straight ? d : (k == 0 ? (d + 1) % 4 : (d + 3) % 4);
                int nr = r + DR[o];
                int nc = c + DC[o];

                if (!InBounds(nr, nc))
                {
                    if (r == endR && c == columns - 1 && o == DirRight)
                    {
                        Vector3Int cur = s;
                        while (cur.x >= 0)
                        {
                            route.Add(new Vector2Int(cur.y, cur.x));
                            cur = parent[cur.x, cur.y, cur.z];
                        }

                        return;
                    }

                    continue;
                }

                if (dist[nr, nc, o] != -1)
                    continue;

                dist[nr, nc, o] = dist[r, c, d] + 1;
                parent[nr, nc, o] = s;
                queue.Enqueue(new Vector3Int(nr, nc, o));
            }
        }
    }

    private int ShortestSolution(TileType[,] t)
    {
        int[,,] dist = new int[rows, columns, 4];

        for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
                for (int d = 0; d < 4; d++)
                    dist[r, c, d] = -1;

        Queue<Vector3Int> queue = new Queue<Vector3Int>();
        dist[startR, 0, DirRight] = 1;
        queue.Enqueue(new Vector3Int(startR, 0, DirRight));

        while (queue.Count > 0)
        {
            Vector3Int s = queue.Dequeue();
            int r = s.x;
            int c = s.y;
            int d = s.z;
            int cur = dist[r, c, d];

            bool straight = t[r, c] == TileType.Straight;
            int outs = straight ? 1 : 2;

            for (int k = 0; k < outs; k++)
            {
                int o = straight ? d : (k == 0 ? (d + 1) % 4 : (d + 3) % 4);
                int nr = r + DR[o];
                int nc = c + DC[o];

                if (!InBounds(nr, nc))
                {
                    if (r == endR && c == columns - 1 && o == DirRight)
                        return cur;

                    continue;
                }

                if (dist[nr, nc, o] != -1)
                    continue;

                dist[nr, nc, o] = cur + 1;
                queue.Enqueue(new Vector3Int(nr, nc, o));
            }
        }

        return int.MaxValue;
    }

    /* ===========================================
    Auxiliares
    =============================================*/

    private bool InBounds(int r, int c)
    {
        return r >= 0 && r < rows && c >= 0 && c < columns;
    }

    private int CountVisitedNeighbours(bool[,] visited, int r, int c)
    {
        int count = 0;

        for (int d = 0; d < 4; d++)
        {
            int nr = r + DR[d];
            int nc = c + DC[d];

            if (InBounds(nr, nc) && visited[nr, nc])
                count++;
        }

        return count;
    }

    private void Shuffle<T>(IList<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            T tmp = list[i];
            list[i] = list[j];
            list[j] = tmp;
        }
    }

    private void OnDrawGizmos()
    {
        if (!showSolutionInEditor || tiles == null || path == null || path.Count == 0)
            return;

        Gizmos.color = solutionGizmoColor;
        for (int i = 0; i < path.Count - 1; i++)
        {
            Step a = path[i];
            Step b = path[i + 1];

            if (tiles[a.r, a.c] != null && tiles[b.r, b.c] != null)
            {
                Gizmos.DrawLine(
                    tiles[a.r, a.c].transform.position,
                    tiles[b.r, b.c].transform.position
                );
            }
        }
    }
}