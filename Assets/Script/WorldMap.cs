using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Screen = UnityEngine.Device.Screen;

public sealed class WorldMap : MonoBehaviour
{
    private const int Columns = 7;
    private const int Rows = 9;
    private const string SoundEnabledPreference = "GemStoneHorizon.SoundEnabled";

    [Header("Campaign")]
    [SerializeField, Min(1)] private int levelCap = CampaignProgress.DefaultLevelCap;
    [SerializeField] private int worldSeed = 4826;
    [SerializeField, Range(5, 9)] private int minimumLevelsPerMap = 5;
    [SerializeField, Range(5, 9)] private int maximumLevelsPerMap = 9;

    [Header("Tileset")]
    [SerializeField] private Texture2D[] groundTiles;
    [SerializeField] private Texture2D[] decorationTiles;
    [SerializeField, Range(0, 8)] private int decorationsPerMap = 3;
    [SerializeField] private Texture2D verticalPath;
    [SerializeField] private Texture2D horizontalPath;
    [SerializeField] private Texture2D cornerPath;
    [SerializeField] private Texture2D pathEnd;
    [SerializeField] private Sprite levelMarker;
    [SerializeField] private TMP_FontAsset labelFont;

    [Header("Screen")]
    [SerializeField] private RectTransform safeArea;
    [SerializeField] private RectTransform board;
    [SerializeField] private TMP_Text mapTitle;
    [SerializeField] private TMP_Text levelRange;
    [SerializeField] private Button previousButton;
    [SerializeField] private Button nextButton;
    [SerializeField] private GameObject levelOverlay;
    [SerializeField] private TMP_Text levelTitle;
    [SerializeField] private TMP_Text levelDetails;
    [SerializeField] private Button playLevelButton;
    [SerializeField] private GameObject navigationMenu;
    [SerializeField] private GameObject accountOverlay;
    [SerializeField] private GameObject settingsOverlay;
    [SerializeField] private Toggle soundToggle;

    private readonly List<(int first, int count)> maps = new();
    private readonly List<GameObject> markers = new();
    private readonly RawImage[,] tiles = new RawImage[Columns, Rows];
    private int currentMap;
    private int selectedLevel;
    private Rect lastSafeArea;
    private Vector2Int lastScreenSize;
    private bool leaving;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void ApplySavedSoundPreference()
    {
        AudioListener.pause = PlayerPrefs.GetInt(SoundEnabledPreference, 1) == 0;
    }

    private void Start()
    {
        int cap = Mathf.Max(1, levelCap);
        int minimum = Mathf.Clamp(minimumLevelsPerMap, 5, Rows);
        int maximum = Mathf.Clamp(maximumLevelsPerMap, minimum, Rows);
        var random = new System.Random(worldSeed);
        for (int first = 1; first <= cap;)
        {
            int count = Mathf.Min(random.Next(minimum, maximum + 1), cap - first + 1);
            maps.Add((first, count));
            if (count == cap - first + 1)
            {
                break;
            }

            first += count;
        }

        for (int y = 0; y < Rows; y++)
        {
            for (int x = 0; x < Columns; x++)
            {
                RectTransform cell = AddCell("Terrain", new Vector2Int(x, y), Vector2.zero, Vector2.one);
                RawImage image = cell.gameObject.AddComponent<RawImage>();
                image.raycastTarget = false;
                tiles[x, y] = image;
            }
        }

        Update();
        soundToggle.SetIsOnWithoutNotify(!AudioListener.pause);
        int focus = CampaignProgress.TakeMapFocus(cap);
        ShowMap(maps.FindIndex(map => focus >= map.first && focus - map.first < map.count));
    }

    private void Update()
    {
        var screen = new Vector2Int(Screen.width, Screen.height);
        Rect area = Screen.safeArea;
        if (screen.x == 0 || screen.y == 0 || (screen == lastScreenSize && area == lastSafeArea))
        {
            return;
        }

        lastScreenSize = screen;
        lastSafeArea = area;
        float margin = Mathf.Max(area.width * 0.05f, (area.width - area.height * 0.63f) * 0.5f);
        safeArea.anchorMin = new Vector2((area.xMin + margin) / screen.x, area.yMin / screen.y);
        safeArea.anchorMax = new Vector2((area.xMax - margin) / screen.x, area.yMax / screen.y);
    }

    public void PreviousMap() => ShowMap(currentMap - 1);
    public void NextMap() => ShowMap(currentMap + 1);
    public void CloseLevelDetails() => levelOverlay.SetActive(false);
    public void OpenNavigation() => ShowNavigationPanel(navigationMenu);
    public void OpenAccount() => ShowNavigationPanel(accountOverlay);
    public void OpenSettings() => ShowNavigationPanel(settingsOverlay);
    public void CloseNavigation() => ShowNavigationPanel(null);

    public void SetSoundEnabled(bool enabled)
    {
        AudioListener.pause = !enabled;
        PlayerPrefs.SetInt(SoundEnabledPreference, enabled ? 1 : 0);
        PlayerPrefs.Save();
    }

    public void GoHome()
    {
        if (!leaving)
        {
            leaving = true;
            MainMenuNavigationPanel.OpenMainMenu();
        }
    }

    private void ShowNavigationPanel(GameObject panel)
    {
        navigationMenu.SetActive(panel == navigationMenu);
        accountOverlay.SetActive(panel == accountOverlay);
        settingsOverlay.SetActive(panel == settingsOverlay);
    }

    private void ShowMap(int index)
    {
        if (index < 0 || index >= maps.Count)
        {
            return;
        }

        currentMap = index;
        foreach (GameObject marker in markers)
        {
            marker.SetActive(false);
            Destroy(marker);
        }

        markers.Clear();
        CloseLevelDetails();
        var random = new System.Random(unchecked(worldSeed * 31 + index));
        for (int y = 0; y < Rows; y++)
        {
            for (int x = 0; x < Columns; x++)
            {
                tiles[x, y].texture = groundTiles[random.Next(groundTiles.Length)];
                tiles[x, y].rectTransform.localRotation = Quaternion.identity;
            }
        }

        var route = new List<Vector2Int>();
        var rowMarkers = new Vector2Int[Rows];
        var point = new Vector2Int(Columns / 2, 0);
        route.Add(point);
        rowMarkers[0] = point;
        for (int y = 1; y < Rows; y++)
        {
            int nextX = Mathf.Clamp(point.x + random.Next(-1, 2), 1, Columns - 2);
            if (nextX != point.x)
            {
                route.Add(new Vector2Int(nextX, point.y));
            }

            point = new Vector2Int(nextX, y);
            route.Add(point);
            rowMarkers[y] = point;
        }

        DecorateTerrain(route, index);
        for (int step = 0; step < route.Count; step++)
        {
            Vector2Int position = route[step];
            Vector2Int incoming = step > 0 ? route[step - 1] - position : Vector2Int.zero;
            Vector2Int outgoing = step + 1 < route.Count ? route[step + 1] - position : Vector2Int.zero;
            PlacePathTile(tiles[position.x, position.y], incoming, outgoing);
        }

        (int first, int count) = maps[index];
        for (int marker = 0; marker < count; marker++)
        {
            int row = count > 1 ? Mathf.RoundToInt(marker * (Rows - 1f) / (count - 1)) : Rows / 2;
            AddLevelMarker(rowMarkers[row], first + marker);
        }

        mapTitle.text = $"Map {index + 1} / {maps.Count}";
        levelRange.text = count == 1 ? $"Level {first}" : $"Levels {first}–{first + count - 1}";
        previousButton.interactable = index > 0;
        nextButton.interactable = index + 1 < maps.Count;
    }

    private void DecorateTerrain(List<Vector2Int> route, int mapIndex)
    {
        if (decorationTiles == null || decorationTiles.Length == 0 || decorationsPerMap <= 0)
        {
            return;
        }

        var path = new HashSet<Vector2Int>(route);
        var candidates = new List<Vector2Int>();
        for (int y = 0; y < Rows; y++)
        {
            for (int x = 0; x < Columns; x++)
            {
                var position = new Vector2Int(x, y);
                if (!path.Contains(position))
                {
                    candidates.Add(position);
                }
            }
        }

        var random = new System.Random(unchecked(worldSeed * 83 + mapIndex));
        int count = Mathf.Min(decorationsPerMap, candidates.Count);
        for (int index = 0; index < count; index++)
        {
            int pick = random.Next(index, candidates.Count);
            Vector2Int position = candidates[pick];
            candidates[pick] = candidates[index];
            Texture2D decoration = decorationTiles[random.Next(decorationTiles.Length)];
            if (decoration != null)
            {
                tiles[position.x, position.y].texture = decoration;
            }
        }
    }

    private void PlacePathTile(RawImage tile, Vector2Int incoming, Vector2Int outgoing)
    {
        bool north = incoming.y > 0 || outgoing.y > 0;
        bool south = incoming.y < 0 || outgoing.y < 0;
        bool east = incoming.x > 0 || outgoing.x > 0;
        bool west = incoming.x < 0 || outgoing.x < 0;

        if (incoming == Vector2Int.zero || outgoing == Vector2Int.zero)
        {
            tile.texture = pathEnd;
            float rotation = north ? 270 : south ? 90 : east ? 180 : 0;
            tile.rectTransform.localRotation = Quaternion.Euler(0, 0, rotation);
        }
        else if (north && south)
        {
            tile.texture = verticalPath;
        }
        else if (east && west)
        {
            tile.texture = horizontalPath;
        }
        else
        {
            tile.texture = cornerPath;
            float rotation = north ? (east ? 90 : 180) : (east ? 0 : 270);
            tile.rectTransform.localRotation = Quaternion.Euler(0, 0, rotation);
        }
    }

    private RectTransform AddCell(string title, Vector2Int position, Vector2 insetMin, Vector2 insetMax)
    {
        var cell = new GameObject(title, typeof(RectTransform));
        cell.layer = board.gameObject.layer;
        var rect = (RectTransform)cell.transform;
        rect.SetParent(board, false);
        rect.anchorMin = new Vector2((position.x + insetMin.x) / Columns, (position.y + insetMin.y) / Rows);
        rect.anchorMax = new Vector2((position.x + insetMax.x) / Columns, (position.y + insetMax.y) / Rows);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }

    private void AddLevelMarker(Vector2Int position, int level)
    {
        RectTransform rect = AddCell($"Level {level}", position, new Vector2(0.06f, 0.06f), new Vector2(0.94f, 0.94f));
        markers.Add(rect.gameObject);
        Image face = rect.gameObject.AddComponent<Image>();
        face.sprite = levelMarker;
        bool unlocked = CampaignProgress.IsUnlocked(level);
        bool cleared = level <= CampaignProgress.HighestCleared;
        face.color = cleared ? new Color32(127, 230, 157, 255) : unlocked ? new Color32(255, 211, 132, 255) : new Color32(47, 34, 61, 255);
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = face;
        button.onClick.AddListener(() => ShowLevel(level));

        var text = new GameObject("Number", typeof(RectTransform), typeof(TextMeshProUGUI));
        text.layer = rect.gameObject.layer;
        var textRect = (RectTransform)text.transform;
        textRect.SetParent(rect, false);
        textRect.anchorMin = new Vector2(0.08f, 0.08f);
        textRect.anchorMax = new Vector2(0.92f, 0.92f);
        textRect.offsetMin = textRect.offsetMax = Vector2.zero;
        var label = text.GetComponent<TextMeshProUGUI>();
        label.font = labelFont;
        label.fontStyle = FontStyles.Bold;
        label.enableAutoSizing = true;
        label.fontSizeMin = 15;
        label.fontSizeMax = 48;
        label.color = unlocked ? new Color32(36, 22, 40, 255) : new Color32(250, 243, 255, 255);
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        label.text = level.ToString();
    }

    private void ShowLevel(int level)
    {
        selectedLevel = level;
        levelTitle.text = $"Level {level}";
        bool available = CampaignProgress.IsUnlocked(level);
        levelDetails.text = level <= CampaignProgress.HighestCleared ? "Completed. You can play this level again."
            : available ? "Match gems to complete the level targets." : $"Clear Level {level - 1} to unlock this level.";
        playLevelButton.gameObject.SetActive(available);
        levelOverlay.SetActive(true);
    }

    public void PlaySelectedLevel()
    {
        if (leaving || !CampaignProgress.IsUnlocked(selectedLevel)) return;
        int index = SceneUtility.GetBuildIndexByScenePath("Assets/Scenes/Level.unity");
        if (index < 0)
        {
            levelDetails.text = "Level is missing from the active build profile.";
            return;
        }
        leaving = true;
        CampaignProgress.RequestLevel(selectedLevel, Mathf.Max(1, levelCap));
        SceneManager.LoadSceneAsync(index);
    }
}
