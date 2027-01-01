using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Screen = UnityEngine.Device.Screen;

public sealed class MatchThreeLevel : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    public enum LimitMode { Moves, Timer }

    [Serializable]
    private struct Goal
    {
        public GemType Gem;
        [Min(1)] public int Count;
    }

    [Serializable]
    private sealed class GemDefinition
    {
        public GameObject Prefab;
        [Tooltip("Optional objective label. Defaults to the prefab's name.")]
        public string DisplayName;
        [Tooltip("Optional objective colour. Alpha 0 automatically uses the prefab's material colour.")]
        public Color LabelColor = Color.clear;
    }

    private sealed class CellView
    {
        public Image Frame;
        public PhysicalGemBoardView.Actor PhysicalGem;
    }

    [Header("Level Rules")]
    [SerializeField, Range(5, 12)] private int columns = 8;
    [SerializeField, Range(5, 14)] private int rows = 10;
    [SerializeField] private int seed = 173;
    [SerializeField] private Goal[] goals = { new() { Gem = GemType.Ruby, Count = 5 }, new() { Gem = GemType.Sapphire, Count = 5 } };
    [SerializeField] private LimitMode limitMode;
    [SerializeField, Min(1)] private int moveLimit = 20;
    [SerializeField, Min(1)] private int timeLimitSeconds = 120;

    [Header("Board Appearance")]
    [SerializeField] private Color cellColor = new Color32(35, 28, 51, 255);

    [Header("Physical Gem Rendering (PRA)")]
    [SerializeField, Tooltip("Seven definitions, one per GemType ID in array order. Keep the order consistent with your board.")]
    private GemDefinition[] gemDefinitions = new GemDefinition[MatchThreeBoard.GemTypeCount];

    // Keep the old serialized field name for one-time migration of scenes that
    // already assigned the PRA prefabs. Migrate them without changing array order.
    [SerializeField, HideInInspector] private GameObject[] gemPrefabs;
    [SerializeField] private GameObject jokerPrefab;
    [SerializeField] private Camera boardCamera;
    [SerializeField, Range(8, 31)] private int physicalGemLayer = 30;
    [SerializeField, Range(0.4f, 0.95f)] private float gemFill = 0.78f;
    [SerializeField, Tooltip("Optional transparent mesh effect drawn over the original gem material.")]
    private Material physicalHorizontalMaterial;
    [SerializeField] private Material physicalVerticalMaterial;
    [SerializeField] private Material physicalRippleMaterial;

    [Header("Animation")]
    [SerializeField, Range(0.08f, 0.25f)] private float clearSeconds = 0.15f;
    [SerializeField, Range(0.12f, 0.35f)] private float singleRowFallSeconds = 0.23f;

    [Header("Scene References")]
    [SerializeField] private DynamicDifficultySystem difficultySystem;
    [SerializeField] private TMP_FontAsset font;
    [SerializeField] private RectTransform portraitLayout;
    [SerializeField] private TMP_Text levelHeading;
    [SerializeField] private TMP_Text targetText;
    [SerializeField] private TMP_Text limitText;
    [SerializeField] private TMP_Text message;
    [SerializeField] private GameObject resultPanel;
    [SerializeField] private TMP_Text resultTitle;
    [SerializeField] private TMP_Text resultMessage;
    [SerializeField] private Button nextLevelButton;

    private static readonly Color SelectedCell = new Color32(109, 79, 69, 255);
    private const string MapPath = "Assets/Scenes/Map.unity";
    private readonly int[] collected = new int[MatchThreeBoard.GemTypeCount];
    private RectTransform grid;
    private MatchThreeBoard board;
    private CellView[,] views;
    private PhysicalGemBoardView physicalView;
    private readonly string[] gemDisplayNames = new string[MatchThreeBoard.GemTypeCount];
    private readonly Color[] gemLabelColors = new Color[MatchThreeBoard.GemTypeCount];
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private Vector2Int? selected;
    private Vector2Int pressedCell;
    private Vector2 pressedPoint;
    private int? pointer;
    private int moves;
    private float seconds;
    private int shownSeconds;
    private int currentLevel;
    private int levelCap;
    private Goal[] activeGoals;
    private LimitMode activeLimitMode;
    private int activeMoveLimit;
    private int activeTimeLimit;
    private bool adaptiveSetup;
    private bool won;
    private bool resolving;
    private bool finished;
    private bool leaving;
    private Vector2Int previousScreen;
    private Rect previousSafeArea;

    private void OnValidate() => EnsureGemDefinitions();

    private void EnsureGemDefinitions()
    {
        int count = MatchThreeBoard.GemTypeCount;
        if (gemDefinitions == null || gemDefinitions.Length != count)
            Array.Resize(ref gemDefinitions, count);

        for (int i = 0; i < count; i++)
        {
            if (gemDefinitions[i] == null) gemDefinitions[i] = new GemDefinition();

            // ReferenceEquals only inspects managed references; OnValidate can
            // run during deserialization, so avoid Unity API calls in this method.
            if (ReferenceEquals(gemDefinitions[i].Prefab, null) && gemPrefabs != null && i < gemPrefabs.Length)
                gemDefinitions[i].Prefab = gemPrefabs[i];
        }

        // Leave legacy data intact during editor deserialization.
    }

    private void MigrateLegacyPrefabs()
    {
        EnsureGemDefinitions();
        if (gemPrefabs == null || gemPrefabs.Length == 0) return;
        for (int i = 0; i < gemDefinitions.Length && i < gemPrefabs.Length; i++)
            if (gemDefinitions[i].Prefab == null && gemPrefabs[i] != null)
                gemDefinitions[i].Prefab = gemPrefabs[i];
        gemPrefabs = Array.Empty<GameObject>();
    }

    private GameObject[] BuildGemCatalog()
    {
        MigrateLegacyPrefabs();
        var prefabs = new GameObject[gemDefinitions.Length];
        for (int i = 0; i < gemDefinitions.Length; i++)
        {
            GemDefinition definition = gemDefinitions[i];
            GameObject prefab = definition.Prefab;
            prefabs[i] = prefab;

            // User-specified labels override the automatically inferred values.
            string displayName = definition.DisplayName;
            if (string.IsNullOrWhiteSpace(displayName))
            {
                displayName = prefab != null ? prefab.name : ((GemType)i).ToString();
                int open = displayName.LastIndexOf('(');
                int close = displayName.LastIndexOf(')');
                if (open >= 0 && close > open + 1)
                    displayName = displayName.Substring(open + 1, close - open - 1);
            }
            gemDisplayNames[i] = displayName;
            gemLabelColors[i] = definition.LabelColor.a > 0f
                ? definition.LabelColor
                : GetPrefabLabelColor(prefab);
        }
        return prefabs;
    }

    private static Color GetPrefabLabelColor(GameObject prefab)
    {
        if (prefab != null)
        {
            foreach (Renderer renderer in prefab.GetComponentsInChildren<Renderer>(true))
            {
                foreach (Material material in renderer.sharedMaterials)
                {
                    if (material == null) continue;
                    Color color;
                    if (material.HasProperty(BaseColorId)) color = material.GetColor(BaseColorId);
                    else if (material.HasProperty(ColorId)) color = material.GetColor(ColorId);
                    else continue;
                    // A slightly brighter label is easier to read on the dark HUD.
                    color.a = 1f;
                    return Color.Lerp(color, Color.white, 0.20f);
                }
            }
        }
        return Color.white;
    }

#if UNITY_EDITOR
    [ContextMenu("Assign PRA Gem Prefabs")]
    private void AssignPraGemPrefabs()
    {
        UnityEditor.Undo.RecordObject(this, "Assign PRA Gem Prefabs");
        string[] names =
        {
            "Gem 1 (Cuboid)", "Gem 2 (Diamond)", "Gem 3 (CubieB)", "Gem 4 (Sphere)",
            "Gem 5 (Ruby2)", "Gem 6 (Hexagon)", "Gem 7 (Penta)"
        };
        // Match the current PRA scene's existing prefab order.
        MigrateLegacyPrefabs();

        for (int i = 0; i < names.Length; i++)
        {
            if (gemDefinitions[i].Prefab != null) continue;
            gemDefinitions[i].Prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                $"Assets/Prefabs/{names[i]}.prefab");
        }
        if (jokerPrefab == null)
            jokerPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Prefabs/Joker Gem (Thunder).prefab");

        // The custom Penta currently exists in the Level scene as an object.
        // Use that exact source if its prefab asset has not yet been created.
        foreach (GameObject sceneRoot in gameObject.scene.GetRootGameObjects())
            foreach (Transform child in sceneRoot.GetComponentsInChildren<Transform>(true))
            {
                if (gemDefinitions[6].Prefab == null && child.name == "Gem 7 (Penta)")
                    gemDefinitions[6].Prefab = child.gameObject;
                if (boardCamera == null && child.name == "Level Display Camera")
                    boardCamera = child.GetComponent<Camera>();
            }

        UnityEditor.EditorUtility.SetDirty(this);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
        for (int i = 0; i < gemDefinitions.Length; i++)
            if (gemDefinitions[i].Prefab == null) Debug.LogWarning($"Missing gem source: {names[i]}", this);
        if (jokerPrefab == null || boardCamera == null)
            Debug.LogWarning("Assign the Joker prefab and Level Display Camera.", this);
    }
#endif

    private void Start()
    {
        (currentLevel, levelCap) = CampaignProgress.TakeLevelRequest();
        grid = (RectTransform)transform;
        GetComponent<Image>().color = cellColor;
        GetComponent<AspectRatioFitter>().aspectRatio = (float)columns / rows;
        try
        {
            GameObject[] prefabs = BuildGemCatalog();
            physicalView = new PhysicalGemBoardView(grid, prefabs, jokerPrefab, columns, rows,
                physicalGemLayer, gemFill, physicalHorizontalMaterial, physicalVerticalMaterial, physicalRippleMaterial);
            ConfigurePhysicalCamera();
        }
        catch (Exception exception)
        {
            Debug.LogError($"Physical board setup failed: {exception.Message}", this);
            enabled = false;
            return;
        }
        views = new CellView[columns, rows];
        for (int y = 0; y < rows; y++)
        {
            for (int x = 0; x < columns; x++) BuildCell(x, y);
        }

        ApplySafeArea();
        Canvas.ForceUpdateCanvases();
        Restart();
    }

    private void ConfigurePhysicalCamera()
    {
        Canvas canvas = GetComponentInParent<Canvas>().rootCanvas;
        if (boardCamera == null) throw new InvalidOperationException("Assign the Level Display Camera.");
        boardCamera.orthographic = true;
        boardCamera.cullingMask = (1 << canvas.gameObject.layer) | (1 << physicalGemLayer);
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = boardCamera;
        canvas.planeDistance = 10f;

        // Stop any remaining preview cameras from the previous RTA scene.
        foreach (Camera cam in FindObjectsByType<Camera>())
            if (cam != boardCamera && cam.gameObject.scene == gameObject.scene && cam.targetTexture != null)
                cam.enabled = false;

        var key = new GameObject("Physical Gem Key Light").AddComponent<Light>();
        key.transform.SetParent(transform, false);
        key.transform.rotation = boardCamera.transform.rotation * Quaternion.Euler(35f, -35f, 0f);
        key.type = LightType.Directional;
        key.intensity = 1.5f;
        key.shadows = LightShadows.None;
        key.cullingMask = 1 << physicalGemLayer;
    }

    private void LateUpdate() => physicalView?.RelayoutIfNeeded();

    private void Update()
    {
        ApplySafeArea();
        if (activeLimitMode != LimitMode.Timer || finished || board == null) return;
        seconds = Mathf.Max(0, seconds - Time.unscaledDeltaTime);
        int remaining = Mathf.CeilToInt(seconds);
        if (remaining != shownSeconds) UpdateLimit();
        if (seconds <= 0 && !resolving) Finish(false);
    }

    public void Restart()
    {
        if (physicalView == null || views == null) return;
        StopAllCoroutines();
        physicalView.SetVisible(true);
        Array.Clear(collected, 0, collected.Length);
        DynamicDifficultySystem.LevelSetup setup = difficultySystem != null ? difficultySystem.GetLevelSetup(currentLevel, seed) : null;
        adaptiveSetup = setup != null;
        activeGoals = adaptiveSetup ? Array.ConvertAll(setup.Targets, target => new Goal { Gem = target.Gem, Count = target.Count }) : goals;
        activeLimitMode = adaptiveSetup ? (setup.Timed ? LimitMode.Timer : LimitMode.Moves) : limitMode;
        activeMoveLimit = adaptiveSetup ? setup.Moves : moveLimit;
        activeTimeLimit = adaptiveSetup ? setup.Seconds : timeLimitSeconds;
        board = new MatchThreeBoard(columns, rows, setup?.Seed ?? unchecked(seed + currentLevel - 1), setup?.GemPool);
        moves = activeMoveLimit;
        seconds = activeTimeLimit;
        pointer = null;
        selected = null;
        resolving = finished = won = false;
        resultPanel.SetActive(false);
        levelHeading.text = $"Level {currentLevel}";
        message.text = "Swipe a gem or tap two neighbours.";
        UpdateTargets();
        UpdateLimit();
        RefreshCells();
        if (activeGoals.Length == 0) Finish(true);
    }

    public void NextLevel()
    {
        if (!finished || !won || leaving || currentLevel >= levelCap) return;
        currentLevel++;
        Restart();
    }

    public void ReturnToMap()
    {
        if (leaving) return;
        int index = SceneUtility.GetBuildIndexByScenePath(MapPath);
        if (index < 0)
        {
            message.text = "Map is missing from the active build profile.";
            return;
        }
        leaving = true;
        CampaignProgress.RequestMapFocus(won && currentLevel < levelCap ? currentLevel + 1 : currentLevel);
        SceneManager.LoadSceneAsync(index);
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (board == null || resolving || finished || leaving || pointer.HasValue || eventData.button != PointerEventData.InputButton.Left) return;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(grid, eventData.position, eventData.pressEventCamera, out pressedPoint)) return;
        Vector2 relative = pressedPoint - grid.rect.min;
        pressedCell = new Vector2Int(Mathf.FloorToInt(relative.x / grid.rect.width * columns), Mathf.FloorToInt(relative.y / grid.rect.height * rows));
        if (board.Contains(pressedCell)) pointer = eventData.pointerId;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (pointer != eventData.pointerId) return;
        pointer = null;
        if (resolving || finished || leaving) return;

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(grid, eventData.position, eventData.pressEventCamera, out Vector2 end))
        {
            Vector2 swipe = end - pressedPoint;
            if (swipe.sqrMagnitude > CellWidth * CellWidth * 0.0625f)
            {
                var direction = Mathf.Abs(swipe.x) >= Mathf.Abs(swipe.y)
                    ? new Vector2Int(swipe.x > 0 ? 1 : -1, 0)
                    : new Vector2Int(0, swipe.y > 0 ? 1 : -1);
                RequestSwap(pressedCell, pressedCell + direction);
                return;
            }
        }

        if (selected is Vector2Int other && Adjacent(other, pressedCell)) RequestSwap(other, pressedCell);
        else
        {
            selected = selected == pressedCell ? null : pressedCell;
            UpdateHighlights();
        }
    }

    private static bool Adjacent(Vector2Int first, Vector2Int second) => Mathf.Abs(first.x - second.x) + Mathf.Abs(first.y - second.y) == 1;

    private void RequestSwap(Vector2Int first, Vector2Int second)
    {
        if (!board.Contains(second)) return;
        selected = null;
        UpdateHighlights();
        resolving = true;
        StartCoroutine(SwapAndResolve(first, second));
    }

    private IEnumerator SwapAndResolve(Vector2Int first, Vector2Int second)
    {
        yield return AnimateSwap(first, second, false);
        if (!board.TrySwap(first, second))
        {
            message.text = "Make a match, combine two stripes or Ripples, or swap a Joker with an ordinary gem.";
            yield return AnimateSwap(first, second, true);
            resolving = false;
            yield break;
        }

        if (activeLimitMode == LimitMode.Moves) moves--;
        UpdateLimit();
        message.text = string.Empty;
        (View(first).PhysicalGem, View(second).PhysicalGem) =
            (View(second).PhysicalGem, View(first).PhysicalGem);
        int cleared = board.ResolveMatches(collected, second, first);
        while (cleared > 0)
        {
            yield return AnimateClear();
            UpdateTargets();
            yield return AnimateFalls(board.Collapse());
            cleared = board.ResolveMatches(collected);
        }

        resolving = false;
        if (GoalsMet()) Finish(true);
        else if (activeLimitMode == LimitMode.Moves ? moves <= 0 : seconds <= 0) Finish(false);
        else if (!board.TryFindMove(out _, out _))
        {
            board.Regenerate();
            RefreshCells();
            message.text = "No available swaps. The board has refreshed.";
        }
    }

    private IEnumerator AnimateSwap(Vector2Int first, Vector2Int second, bool reverse)
    {
        const float duration = 0.13f;
        var a = View(first).PhysicalGem;
        var b = View(second).PhysicalGem;
        for (float elapsed = 0; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            float t = Mathf.SmoothStep(0, 1, elapsed / duration);
            if (reverse) t = 1f - t;
            physicalView.SetPosition(a, Vector2.Lerp(first, second, t));
            physicalView.SetPosition(b, Vector2.Lerp(second, first, t));
            yield return null;
        }
        physicalView.SetPosition(a, reverse ? first : second);
        physicalView.SetPosition(b, reverse ? second : first);
    }

    private IEnumerator AnimateClear()
    {
        var removed = new System.Collections.Generic.List<PhysicalGemBoardView.Actor>();
        for (int y = 0; y < rows; y++)
        {
            for (int x = 0; x < columns; x++)
            {
                var position = new Vector2Int(x, y);
                var actor = views[x, y].PhysicalGem;
                if (board[position] is MatchThreeBoard.Gem gem)
                    views[x, y].PhysicalGem = physicalView.UpdateGem(actor, gem, position);
                else if (actor != null)
                {
                    removed.Add(actor);
                    views[x, y].PhysicalGem = null;
                }
            }
        }
        UpdateHighlights();

        for (float elapsed = 0; elapsed < clearSeconds; elapsed += Time.unscaledDeltaTime)
        {
            float scale = 1f - Mathf.SmoothStep(0, 1, elapsed / clearSeconds);
            foreach (var actor in removed) physicalView.SetScale(actor, scale);
            yield return null;
        }
        foreach (var actor in removed) physicalView.Release(actor);
    }

    private IEnumerator AnimateFalls(System.Collections.Generic.List<MatchThreeBoard.Fall> falls)
    {
        // Capture every moving reference before changing any cell. A source cell
        // may also be another gem's destination during this gravity wave.
        var moving = new PhysicalGemBoardView.Actor[falls.Count];
        var durations = new float[falls.Count];
        float longest = 0f;
        for (int i = 0; i < falls.Count; i++)
        {
            var fall = falls[i];
            var to = fall.Destination;
            var from = new Vector2Int(to.x, fall.FromRow);
            var actor = fall.FromRow < rows
                ? View(from).PhysicalGem
                : physicalView.Acquire(board[to].Value, from);

            if (actor == null) actor = physicalView.Acquire(board[to].Value, from);
            moving[i] = actor;
            physicalView.SetPosition(actor, from);
            durations[i] = Mathf.Min(0.55f, singleRowFallSeconds * Mathf.Sqrt(fall.FromRow - to.y));
            longest = Mathf.Max(longest, durations[i]);
        }

        // Clear moving references only after every source has been captured.
        foreach (var fall in falls)
            if (fall.FromRow < rows) views[fall.Destination.x, fall.FromRow].PhysicalGem = null;
        for (int i = 0; i < falls.Count; i++)
            View(falls[i].Destination).PhysicalGem = moving[i];

        for (float elapsed = 0; elapsed < longest; elapsed += Time.unscaledDeltaTime)
        {
            for (int i = 0; i < falls.Count; i++)
            {
                var fall = falls[i];
                float t = Mathf.Clamp01(elapsed / durations[i]);
                // Smoothly move the existing physical actor into the destination.
                float eased = Mathf.SmoothStep(0f, 1f, t);
                physicalView.SetPosition(moving[i],
                    new Vector2(fall.Destination.x, Mathf.Lerp(fall.FromRow, fall.Destination.y, eased)));
            }
            yield return null;
        }
        for (int i = 0; i < falls.Count; i++)
            physicalView.SetPosition(moving[i], falls[i].Destination);
        UpdateHighlights();
    }

    private float CellWidth => grid.rect.width / columns;

    private CellView View(Vector2Int position) => views[position.x, position.y];

    private void BuildCell(int x, int y)
    {
        RectTransform cell = AddRect(grid, $"Cell {x + 1}, {y + 1}", new Vector2((x + 0.035f) / columns, (y + 0.035f) / rows), new Vector2((x + 0.965f) / columns, (y + 0.965f) / rows));
        Image frame = cell.gameObject.AddComponent<Image>();
        frame.raycastTarget = false;
        views[x, y] = new CellView { Frame = frame };
    }

    private RectTransform AddRect(Transform parent, string name, Vector2 minimum, Vector2 maximum)
    {
        var obj = new GameObject(name, typeof(RectTransform)) { layer = gameObject.layer };
        var rect = (RectTransform)obj.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = minimum;
        rect.anchorMax = maximum;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }

    private void RefreshCells()
    {
        // A restart can interrupt a clear coroutine; reclaim every actor,
        // including actors temporarily removed from the cell mapping.
        physicalView.ReleaseAll();
        for (int y = 0; y < rows; y++)
            for (int x = 0; x < columns; x++)
            {
                var position = new Vector2Int(x, y);
                views[x, y].PhysicalGem = board[position] is MatchThreeBoard.Gem gem
                    ? physicalView.Acquire(gem, position)
                    : null;
            }
        UpdateHighlights();
    }

    private void UpdateHighlights()
    {
        for (int y = 0; y < rows; y++)
            for (int x = 0; x < columns; x++)
            {
                var cell = new Vector2Int(x, y);
                views[x, y].Frame.color = selected == cell ? SelectedCell : cellColor;
            }
    }

    private void UpdateTargets()
    {
        var text = new System.Text.StringBuilder();
        foreach (Goal goal in activeGoals)
        {
            if (text.Length > 0) text.AppendLine();
            int index = (int)goal.Gem;
            string color = ColorUtility.ToHtmlStringRGB(gemLabelColors[index]);
            text.Append($"<color=#{color}>{gemDisplayNames[index]}</color>  {Mathf.Min(collected[index], goal.Count)}/{goal.Count}");
        }
        targetText.text = text.ToString();
    }

    private void UpdateLimit()
    {
        shownSeconds = Mathf.CeilToInt(seconds);
        limitText.text = activeLimitMode == LimitMode.Timer ? $"TIME\n{shownSeconds / 60}:{shownSeconds % 60:00}" : $"MOVES\n{moves}";
    }

    private bool GoalsMet()
    {
        foreach (Goal goal in activeGoals)
            if (collected[(int)goal.Gem] < goal.Count) return false;
        return true;
    }

    private void Finish(bool clearedLevel)
    {
        if (finished) return;
        won = clearedLevel;
        finished = true;
        if (adaptiveSetup && currentLevel > CampaignProgress.HighestCleared)
        {
            float remaining = activeLimitMode == LimitMode.Timer ? seconds / Mathf.Max(1, activeTimeLimit) : (float)moves / Mathf.Max(1, activeMoveLimit);
            int required = 0;
            int completed = 0;
            foreach (Goal goal in activeGoals)
            {
                required += goal.Count;
                completed += Mathf.Min(goal.Count, collected[(int)goal.Gem]);
            }
            difficultySystem.RecordAttempt(won, remaining, (float)completed / Mathf.Max(1, required));
        }
        if (won) CampaignProgress.RecordClear(currentLevel);
        nextLevelButton.gameObject.SetActive(won && currentLevel < levelCap);
        resultTitle.text = won ? (currentLevel == levelCap ? "Campaign complete" : "Level cleared") : activeLimitMode == LimitMode.Timer ? "Time’s up" : "Out of moves";
        resultMessage.text = won ? "All gem targets collected." : "Try another route to collect the remaining gems.";
        physicalView.SetVisible(false);
        resultPanel.SetActive(true);
    }

    private void ApplySafeArea()
    {
        var dimensions = new Vector2Int(Screen.width, Screen.height);
        Rect area = Screen.safeArea;
        if (dimensions.x <= 0 || dimensions.y <= 0 || (dimensions == previousScreen && area == previousSafeArea)) return;
        previousScreen = dimensions;
        previousSafeArea = area;
        float margin = Mathf.Max(area.width * 0.045f, (area.width - area.height * 0.66f) * 0.5f);
        portraitLayout.anchorMin = new Vector2((area.xMin + margin) / dimensions.x, area.yMin / dimensions.y);
        portraitLayout.anchorMax = new Vector2((area.xMax - margin) / dimensions.x, area.yMax / dimensions.y);
    }
}
