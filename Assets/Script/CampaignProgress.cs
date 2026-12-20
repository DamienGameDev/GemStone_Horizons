using UnityEngine;

public static class CampaignProgress
{
    public const int DefaultLevelCap = 20;
    private const string ClearedLevelKey = "GemStoneHorizon.HighestClearedLevel";

    private static int requestedLevel;
    private static int requestedCap;
    private static int mapFocus;

    public static int HighestCleared => Mathf.Max(0, PlayerPrefs.GetInt(ClearedLevelKey));
    public static bool IsUnlocked(int level) => level >= 1 && level - 1 <= HighestCleared;

    public static void RecordClear(int level)
    {
        if (!IsUnlocked(level) || level <= HighestCleared) return;
        PlayerPrefs.SetInt(ClearedLevelKey, level);
        PlayerPrefs.Save();
    }

    public static void RequestLevel(int level, int cap)
    {
        requestedLevel = level;
        requestedCap = cap;
    }

    public static (int level, int cap) TakeLevelRequest()
    {
        var request = (Mathf.Max(1, requestedLevel), requestedCap > 0 ? requestedCap : DefaultLevelCap);
        requestedLevel = requestedCap = 0;
        return request;
    }

    public static void RequestMapFocus(int level) => mapFocus = level;

    public static int TakeMapFocus(int cap)
    {
        int focus = mapFocus > 0 ? mapFocus : Mathf.Min(HighestCleared, cap - 1) + 1;
        mapFocus = 0;
        return Mathf.Clamp(focus, 1, cap);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRequests() => requestedLevel = requestedCap = mapFocus = 0;
}
