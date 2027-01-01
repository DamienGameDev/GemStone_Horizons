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

    private sealed class CellView
    {
        public Image Frame;
        public RawImage Icon;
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

    [Header("Special Gem Appearance")]
    [SerializeField] private Material horizontalStripMaterial;
    [SerializeField] private Material verticalStripMaterial;
    [SerializeField] private Material rippleMaterial;
    [SerializeField] private Material jokerMaterial;
    [SerializeField, Tooltip("Optional unique Joker texture. When empty, the gem's original silhouette is used.")]
    private Texture jokerTexture;

    [Header("Animation")]
    [SerializeField, Range(0.08f, 0.25f)] private float clearSeconds = 0.15f;
    [SerializeField, Range(0.12f, 0.35f)] private float singleRowFallSeconds = 0.23f;

    [Header("Scene References")]
    [SerializeField] private GemRenderTextures gemPreviews;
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

    private void Start()
    {
        (currentLevel, levelCap) = CampaignProgress.TakeLevelRequest();
        grid = (RectTransform)transform;
        GetComponent<Image>().color = cellColor;
        GetComponent<AspectRatioFitter>().aspectRatio = (float)columns / rows;
        views = new CellView[columns, rows];
        for (int y = 0; y < rows; y++)
        {
            for (int x = 0; x < columns; x++) BuildCell(x, y);
        }

        ApplySafeArea();
        Restart();
    }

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
        StopAllCoroutines();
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
        if (resolving || finished || leaving || pointer.HasValue || eventData.button != PointerEventData.InputButton.Left) return;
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
        var displacement = new Vector2((second.x - first.x) * CellWidth, (second.y - first.y) * CellHeight);
        yield return AnimateSwap(first, second, displacement, false);
        if (!board.TrySwap(first, second))
        {
            message.text = "Make a match, combine two stripes or Ripples, or swap a Joker with an ordinary gem.";
            yield return AnimateSwap(first, second, displacement, true);
            resolving = false;
            yield break;
        }

        if (activeLimitMode == LimitMode.Moves) moves--;
        UpdateLimit();
        message.text = string.Empty;
        RefreshCells();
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

    private IEnumerator AnimateSwap(Vector2Int first, Vector2Int second, Vector2 offset, bool reverse)
    {
        const float duration = 0.13f;
        for (float elapsed = 0; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            float progress = Mathf.SmoothStep(0, 1, elapsed / duration);
            Vector2 delta = offset * (reverse ? 1 - progress : progress);
            View(first).Icon.rectTransform.anchoredPosition = delta;
            View(second).Icon.rectTransform.anchoredPosition = -delta;
            yield return null;
        }
        View(first).Icon.rectTransform.anchoredPosition = reverse ? Vector2.zero : offset;
        View(second).Icon.rectTransform.anchoredPosition = reverse ? Vector2.zero : -offset;
    }

    private IEnumerator AnimateClear()
    {
        var removed = new System.Collections.Generic.List<RectTransform>();
        for (int y = 0; y < rows; y++)
        {
            for (int x = 0; x < columns; x++)
            {
                var position = new Vector2Int(x, y);
                if (board[position] is MatchThreeBoard.Gem gem)
                    ApplyGemVisual(View(position), gem);
                else
                    removed.Add(View(position).Icon.rectTransform);
            }
        }

        float start = Time.unscaledTime;
        for (float elapsed = 0; elapsed < clearSeconds; elapsed = Time.unscaledTime - start)
        {
            float scale = 1f - Mathf.SmoothStep(0, 1, elapsed / clearSeconds);
            foreach (RectTransform icon in removed) icon.localScale = Vector3.one * scale;
            yield return null;
        }
        foreach (RectTransform icon in removed) icon.gameObject.SetActive(false);
    }

    private IEnumerator AnimateFalls(System.Collections.Generic.List<MatchThreeBoard.Fall> falls)
    {
        RefreshCells();
        float longest = 0;
        var durations = new float[falls.Count];
        for (int i = 0; i < falls.Count; i++)
        {
            var fall = falls[i];
            int distance = fall.FromRow - fall.Destination.y;
            durations[i] = Mathf.Min(0.55f, singleRowFallSeconds * Mathf.Sqrt(distance));
            longest = Mathf.Max(longest, durations[i]);
        }

        float start = Time.unscaledTime;
        for (float elapsed = 0; elapsed < longest; elapsed = Time.unscaledTime - start)
        {
            float height = CellHeight;
            for (int i = 0; i < falls.Count; i++)
            {
                var fall = falls[i];
                float distance = (fall.FromRow - fall.Destination.y) * height;
                float eased = Mathf.SmoothStep(0, 1, elapsed / durations[i]);
                View(fall.Destination).Icon.rectTransform.anchoredPosition = Vector2.up * Mathf.Lerp(distance, 0, eased);
            }
            yield return null;
        }
        foreach (var fall in falls) View(fall.Destination).Icon.rectTransform.anchoredPosition = Vector2.zero;
    }

    private float CellWidth => grid.rect.width / columns;
    private float CellHeight => grid.rect.height / rows;
    private CellView View(Vector2Int position) => views[position.x, position.y];

    private void BuildCell(int x, int y)
    {
        RectTransform cell = AddRect(grid, $"Cell {x + 1}, {y + 1}", new Vector2((x + 0.035f) / columns, (y + 0.035f) / rows), new Vector2((x + 0.965f) / columns, (y + 0.965f) / rows));
        Image frame = cell.gameObject.AddComponent<Image>();
        frame.raycastTarget = false;
        RectTransform iconRect = AddRect(cell, "Gem", new Vector2(0.015f, 0.015f), new Vector2(0.985f, 0.985f));
        RawImage icon = iconRect.gameObject.AddComponent<RawImage>();
        icon.raycastTarget = false;

        views[x, y] = new CellView { Frame = frame, Icon = icon };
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
        for (int y = 0; y < rows; y++)
        {
            for (int x = 0; x < columns; x++)
            {
                var position = new Vector2Int(x, y);
                var view = View(position);
                var gem = board[position];
                view.Icon.gameObject.SetActive(gem.HasValue);
                view.Icon.rectTransform.anchoredPosition = Vector2.zero;
                view.Icon.rectTransform.localScale = Vector3.one;
                if (!gem.HasValue)
                {
                    view.Icon.material = null;
                    continue;
                }
                ApplyGemVisual(view, gem.Value);
            }
        }
        UpdateHighlights();
    }

    private void ApplyGemVisual(CellView view, MatchThreeBoard.Gem gem)
    {
        view.Icon.texture = gem.Special == GemSpecial.Joker && jokerTexture != null
            ? jokerTexture : gemPreviews.TextureFor(gem.Type);
        view.Icon.color = view.Icon.texture != null ? Color.white : GemRenderTextures.ColorFor(gem.Type);

        // Assign shared material assets, never allocate per-gem materials.
        view.Icon.material = gem.Special switch
        {
            GemSpecial.HorizontalStrip => horizontalStripMaterial,
            GemSpecial.VerticalStrip => verticalStripMaterial,
            GemSpecial.Ripple => rippleMaterial,
            GemSpecial.Joker => jokerMaterial,
            _ => null
        };
    }

    private void UpdateHighlights()
    {
        for (int y = 0; y < rows; y++)
            for (int x = 0; x < columns; x++)
                views[x, y].Frame.color = selected == new Vector2Int(x, y) ? SelectedCell : cellColor;
    }

    private void UpdateTargets()
    {
        var text = new System.Text.StringBuilder();
        foreach (Goal goal in activeGoals)
        {
            if (text.Length > 0) text.AppendLine();
            string color = ColorUtility.ToHtmlStringRGB(gemPreviews.LabelColorFor(goal.Gem));
            text.Append($"<color=#{color}>{gemPreviews.DisplayNameFor(goal.Gem)}</color>  {Mathf.Min(collected[(int)goal.Gem], goal.Count)}/{goal.Count}");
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
