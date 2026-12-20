using System;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class DynamicDifficultySystem : MonoBehaviour
{
    private const string ProfilePrefix = "GemStoneHorizon.Difficulty.v1.Level.";
    private const string PerformanceKey = "GemStoneHorizon.Difficulty.v1.Performance";
    private const int HighestTier = 5;

    [Serializable]
    private sealed class Preset
    {
        [Range(0, HighestTier)] public int Tier;
        [Range(4, 7)] public int GemTypes;
        [Range(10, 35)] public int Moves;
        [Min(1)] public int Seconds;
        public int[] TargetCounts;

        public Preset(int tier, int gemTypes, int moves, int seconds, params int[] targets)
        {
            Tier = tier;
            GemTypes = gemTypes;
            Moves = moves;
            Seconds = seconds;
            TargetCounts = targets;
        }
    }

    [Serializable]
    public struct Target
    {
        public GemType Gem;
        public int Count;
    }

    [Serializable]
    public sealed class LevelSetup
    {
        public int Seed;
        public int Tier;
        public GemType[] GemPool;
        public Target[] Targets;
        public bool Timed;
        public int Moves;
        public int Seconds;
    }

    [Serializable]
    private struct Attempt
    {
        public bool Won;
        public float Score;
    }

    [Serializable]
    private sealed class Performance
    {
        public int Tier;
        public List<Attempt> Recent = new();
    }

    [Header("Player Adjustment")]
    [SerializeField, Range(0, HighestTier)] private int startingTier = 2;
    [SerializeField, Range(3, 8)] private int recentAttempts = 4;
    [SerializeField, Range(0, 0.15f)] private float lowLivesWeight = 0.08f;

    [Header("Timed Levels")]
    [SerializeField, Min(1)] private int firstTimedLevel = 4;
    [SerializeField, Range(0, 1)] private float timedLevelChance = 0.25f;

    [Header("Level Presets")]
    [SerializeField] private Preset[] presets =
    {
        new(0, 4, 35, 155, 15),
        new(1, 4, 30, 145, 20), new(1, 5, 35, 150, 15),
        new(2, 5, 20, 120, 15), new(2, 4, 25, 135, 15, 15),
        new(3, 5, 15, 105, 15), new(3, 5, 25, 125, 15, 20), new(3, 6, 30, 130, 15, 15, 15),
        new(4, 4, 10, 90, 15), new(4, 6, 25, 115, 25, 15), new(4, 5, 35, 140, 40),
        new(5, 4, 10, 80, 20), new(5, 7, 30, 115, 15, 15, 15), new(5, 5, 35, 140, 45), new(5, 6, 20, 105, 25)
    };

    private Performance performance;

    public LevelSetup GetLevelSetup(int level, int campaignSeed)
    {
        string key = ProfilePrefix + level;
        LevelSetup saved = Read<LevelSetup>(key);
        if (IsValid(saved)) return saved;
        // Campaigns completed before difficulty profiles existed can still replay their scene defaults.
        if (level <= CampaignProgress.HighestCleared) return null;

        var setup = Generate(level, campaignSeed, GetPerformance().Tier);
        PlayerPrefs.SetString(key, JsonUtility.ToJson(setup));
        PlayerPrefs.Save();
        return setup;
    }

    public void RecordAttempt(bool won, float limitRemaining, float goalProgress, int livesRemaining = -1, int maxLives = 5)
    {
        Performance state = GetPerformance();
        float score = won ? 0.48f + 0.52f * Mathf.Clamp01(limitRemaining) : 0.45f * Mathf.Clamp01(goalProgress) - 0.25f;
        if (livesRemaining >= 0 && maxLives > 0)
        {
            score -= lowLivesWeight * (1f - Mathf.Clamp01((float)livesRemaining / maxLives));
        }

        state.Recent.Add(new Attempt { Won = won, Score = score });
        int window = Mathf.Clamp(recentAttempts, 3, 8);
        if (state.Recent.Count > window) state.Recent.RemoveRange(0, state.Recent.Count - window);
        if (state.Recent.Count == window) AdjustTier(state, window);
        PlayerPrefs.SetString(PerformanceKey, JsonUtility.ToJson(state));
        PlayerPrefs.Save();
    }

    private static void AdjustTier(Performance state, int window)
    {
        float sum = 0;
        int wins = 0;
        foreach (Attempt attempt in state.Recent)
        {
            sum += attempt.Score;
            if (attempt.Won) wins++;
        }

        float average = sum / window;
        int before = state.Tier;
        if (wins >= Mathf.CeilToInt(window * 0.75f) && average >= 0.72f) state.Tier = Mathf.Min(HighestTier, before + 1);
        else if (window - wins >= Mathf.CeilToInt(window * 0.5f) && average <= 0.33f) state.Tier = Mathf.Max(0, before - 1);
        if (state.Tier != before) state.Recent.Clear();
    }

    private LevelSetup Generate(int level, int campaignSeed, int tier)
    {
        int seed = unchecked(campaignSeed + level - 1);
        var random = new System.Random(unchecked(seed * 397 + tier));
        var options = new List<Preset>();
        if (presets != null)
        {
            foreach (Preset preset in presets)
            {
                if (preset != null && preset.Tier == tier && preset.TargetCounts != null && preset.TargetCounts.Length is >= 1 and <= 3)
                    options.Add(preset);
            }
        }

        var pick = options.Count == 0 ? new Preset(tier, 5, 20, 120, 15) : options[level == 1 ? 0 : random.Next(options.Count)];
        var shuffled = new GemType[MatchThreeBoard.GemTypeCount];
        for (int i = 0; i < shuffled.Length; i++) shuffled[i] = (GemType)i;
        for (int i = shuffled.Length - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (shuffled[i], shuffled[j]) = (shuffled[j], shuffled[i]);
        }

        int poolSize = Mathf.Clamp(pick.GemTypes, 4, MatchThreeBoard.GemTypeCount);
        var pool = new GemType[poolSize];
        Array.Copy(shuffled, pool, poolSize);
        var targets = new Target[pick.TargetCounts.Length];
        for (int i = 0; i < targets.Length; i++) targets[i] = new Target { Gem = pool[i], Count = Mathf.Clamp(pick.TargetCounts[i], 15, 45) };

        return new LevelSetup
        {
            Seed = seed,
            Tier = tier,
            GemPool = pool,
            Targets = targets,
            Timed = level >= firstTimedLevel && random.NextDouble() < timedLevelChance,
            Moves = Mathf.Clamp(Mathf.RoundToInt(pick.Moves / 5f) * 5, 10, 35),
            Seconds = Mathf.Max(1, pick.Seconds)
        };
    }

    private Performance GetPerformance()
    {
        if (performance != null) return performance;
        performance = Read<Performance>(PerformanceKey) ?? new Performance { Tier = startingTier };
        performance.Tier = Mathf.Clamp(performance.Tier, 0, HighestTier);
        performance.Recent ??= new List<Attempt>();
        return performance;
    }

    private static bool IsValid(LevelSetup setup)
    {
        if (setup?.GemPool == null || setup.Targets == null || setup.Tier < 0 || setup.Tier > HighestTier
            || setup.GemPool.Length is < 4 or > 7 || setup.Targets.Length is < 1 or > 3
            || setup.Moves is < 10 or > 35 || setup.Moves % 5 != 0 || setup.Seconds < 1) return false;

        var pool = new HashSet<GemType>();
        foreach (GemType gem in setup.GemPool)
            if ((int)gem < 0 || (int)gem >= MatchThreeBoard.GemTypeCount || !pool.Add(gem)) return false;

        var targets = new HashSet<GemType>();
        foreach (Target target in setup.Targets)
            if (target.Count is < 15 or > 45 || !pool.Contains(target.Gem) || !targets.Add(target.Gem)) return false;

        return true;
    }

    private static T Read<T>(string key) where T : class
    {
        string json = PlayerPrefs.GetString(key);
        if (string.IsNullOrEmpty(json)) return null;
        try { return JsonUtility.FromJson<T>(json); }
        catch (ArgumentException) { return null; }
    }
}
