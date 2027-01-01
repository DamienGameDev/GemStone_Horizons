using System;
using System.Collections.Generic;
using UnityEngine;

public enum GemType { Ruby, Emerald, Sapphire, Amethyst, Topaz, Aquamarine, RoseQuartz }
public enum GemSpecial { None, HorizontalStrip, VerticalStrip, Ripple, Joker }

public sealed class MatchThreeBoard
{
    public const int GemTypeCount = 7;

    public readonly struct Gem
    {
        public Gem(GemType type, GemSpecial special = GemSpecial.None)
        {
            Type = type;
            Special = special;
        }

        public GemType Type { get; }
        public GemSpecial Special { get; }
    }

    public readonly struct Fall
    {
        public Fall(Vector2Int destination, int fromRow)
        {
            Destination = destination;
            FromRow = fromRow;
        }

        public Vector2Int Destination { get; }
        public int FromRow { get; }
    }

    private readonly Gem?[,] cells;
    private readonly System.Random random;
    private readonly GemType[] gemPool;
    private const int RippleRadius = 1;
    private const int CombinedRippleRadius = 2;
    private enum ComboKind { Cross, TripleRows, TripleColumns, LargeRipple }

    private readonly List<(Vector2Int Centre, int Radius)> pendingRipples = new();
    private (Vector2Int Position, GemType Type)? pendingJoker;
    private (Vector2Int First, Vector2Int Second, ComboKind Kind)? pendingCombo;

    public MatchThreeBoard(int columns, int rows, int seed, GemType[] gemPool = null)
    {
        if (columns < 3 || rows < 3) throw new ArgumentException("The board must be at least 3 by 3.");
        if (gemPool != null)
        {
            var unique = new HashSet<GemType>(gemPool);
            if (unique.Count < 3 || unique.Count != gemPool.Length || Array.Exists(gemPool, gem => (int)gem < 0 || (int)gem >= GemTypeCount))
                throw new ArgumentException("A gem pool must contain at least three distinct, valid gem types.", nameof(gemPool));
            this.gemPool = (GemType[])gemPool.Clone();
        }
        Columns = columns;
        Rows = rows;
        cells = new Gem?[columns, rows];
        random = new System.Random(seed);
        Regenerate();
    }

    public int Columns { get; }
    public int Rows { get; }
    public Gem? this[Vector2Int position] => cells[position.x, position.y];

    public bool Contains(Vector2Int position) => position.x >= 0 && position.x < Columns && position.y >= 0 && position.y < Rows;

    public void Regenerate()
    {
        pendingRipples.Clear();
        pendingJoker = null;
        pendingCombo = null;
        do
        {
            for (int y = 0; y < Rows; y++)
            {
                for (int x = 0; x < Columns; x++)
                {
                    Gem gem;
                    do
                    {
                        gem = RandomGem();
                    } while ((x >= 2 && cells[x - 1, y]?.Type == gem.Type && cells[x - 2, y]?.Type == gem.Type)
                        || (y >= 2 && cells[x, y - 1]?.Type == gem.Type && cells[x, y - 2]?.Type == gem.Type));
                    cells[x, y] = gem;
                }
            }
        } while (!TryFindMove(out _, out _));
    }

    public bool TryFindMove(out Vector2Int first, out Vector2Int second)
    {
        for (int y = 0; y < Rows; y++)
        {
            for (int x = 0; x < Columns; x++)
            {
                first = new Vector2Int(x, y);
                second = first + Vector2Int.right;
                if (WouldMatch(first, second)) return true;
                second = first + Vector2Int.up;
                if (WouldMatch(first, second)) return true;
            }
        }

        first = second = default;
        return false;
    }

    public bool TrySwap(Vector2Int first, Vector2Int second)
    {
        if (!WouldMatch(first, second)) return false;

        Gem a = this[first].Value;
        Gem b = this[second].Value;
        Swap(first, second);

        // Capture the ordinary gem's type and the Joker's destination.
        if (a.Special == GemSpecial.Joker) pendingJoker = (second, b.Type);
        else if (b.Special == GemSpecial.Joker) pendingJoker = (first, a.Type);
        else if (GetCombo(a.Special, b.Special) is ComboKind kind)
            pendingCombo = (first, second, kind);
        return true;
    }

    private bool WouldMatch(Vector2Int first, Vector2Int second)
    {
        Vector2Int offset = first - second;
        if (!Contains(first) || !Contains(second) || Mathf.Abs(offset.x) + Mathf.Abs(offset.y) != 1
            || !this[first].HasValue || !this[second].HasValue) return false;

        Gem a = this[first].Value;
        Gem b = this[second].Value;
        if (a.Special == GemSpecial.Joker || b.Special == GemSpecial.Joker)
        {
            // Joker + ordinary gem is valid regardless of colour or match.
            // Joker + any special gem is explicitly disallowed.
            return (a.Special == GemSpecial.Joker && b.Special == GemSpecial.None)
                || (b.Special == GemSpecial.Joker && a.Special == GemSpecial.None);
        }
        // A supported pair is a legal swap regardless of colour or match.
        if (GetCombo(a.Special, b.Special).HasValue) return true;
        if (a.Type == b.Type) return false;
        Swap(first, second);
        bool matched = IsMatched(first) || IsMatched(second);
        Swap(first, second);
        return matched;
    }

    private static bool IsStrip(GemSpecial special) =>
        special == GemSpecial.HorizontalStrip || special == GemSpecial.VerticalStrip;

    private static ComboKind? GetCombo(GemSpecial a, GemSpecial b)
    {
        if (IsStrip(a) && IsStrip(b)) return ComboKind.Cross;
        if (a == GemSpecial.Ripple && b == GemSpecial.Ripple) return ComboKind.LargeRipple;
        if (a != GemSpecial.Ripple && b != GemSpecial.Ripple) return null;

        GemSpecial other = a == GemSpecial.Ripple ? b : a;
        return other switch
        {
            GemSpecial.HorizontalStrip => ComboKind.TripleRows,
            GemSpecial.VerticalStrip => ComboKind.TripleColumns,
            _ => (ComboKind?)null
        };
    }

    private void Swap(Vector2Int first, Vector2Int second)
    {
        (cells[first.x, first.y], cells[second.x, second.y]) = (cells[second.x, second.y], cells[first.x, first.y]);
    }

    private bool IsMatched(Vector2Int cell)
    {
        GemType? type = MatchableType(cell);
        return type.HasValue && (CountInDirection(cell, Vector2Int.left, type.Value) + CountInDirection(cell, Vector2Int.right, type.Value) >= 2
            || CountInDirection(cell, Vector2Int.down, type.Value) + CountInDirection(cell, Vector2Int.up, type.Value) >= 2);
    }

    private int CountInDirection(Vector2Int cell, Vector2Int direction, GemType type)
    {
        int count = 0;
        for (Vector2Int position = cell + direction; Contains(position) && MatchableType(position) == type; position += direction) count++;
        return count;
    }

    // Joker retains its source type for rendering only; it is not a regular match colour.
    // Its wildcard ability is triggered only by a valid swap.
    private GemType? MatchableType(Vector2Int cell)
    {
        Gem? gem = this[cell];
        return gem.HasValue && gem.Value.Special != GemSpecial.Joker ? gem.Value.Type : (GemType?)null;
    }

    private static readonly Vector2Int[] Neighbours =
    {
        Vector2Int.left, Vector2Int.right, Vector2Int.down, Vector2Int.up
    };

    public int ResolveMatches(int[] collected, Vector2Int? preferred = null, Vector2Int? alternate = null)
    {
        // Each special pair combines into one effect at the swipe destination.
        if (pendingCombo.HasValue)
        {
            var pair = pendingCombo.Value;
            pendingCombo = null;
            Vector2Int centre = pair.Second;
            var consumed = new HashSet<Vector2Int> { pair.First, pair.Second };
            var targets = new HashSet<Vector2Int>(consumed);

            switch (pair.Kind)
            {
                case ComboKind.Cross:
                    AddRow(targets, centre.y);
                    AddColumn(targets, centre.x);
                    break;
                case ComboKind.TripleRows:
                    for (int y = centre.y - 1; y <= centre.y + 1; y++)
                        AddRow(targets, y);
                    break;
                case ComboKind.TripleColumns:
                    for (int x = centre.x - 1; x <= centre.x + 1; x++)
                        AddColumn(targets, x);
                    break;
                case ComboKind.LargeRipple:
                    // Consume the pair now; the 5x5 blast follows the refill.
                    pendingRipples.Add((centre, CombinedRippleRadius));
                    break;
            }

            // The pair is consumed by the combo, rather than firing twice.
            // Any other special caught by its area still triggers normally.
            return ClearWithAbilities(targets, collected, suppressedActivations: consumed);
        }

        // Wildcard swaps resolve before ordinary matches.
        if (pendingJoker.HasValue)
        {
            var joker = pendingJoker.Value;
            pendingJoker = null;
            var targets = new HashSet<Vector2Int> { joker.Position };
            for (int y = 0; y < Rows; y++)
                for (int x = 0; x < Columns; x++)
                {
                    var cell = new Vector2Int(x, y);
                    if (MatchableType(cell) == joker.Type) targets.Add(cell);
                }
            return ClearWithAbilities(targets, collected, activatedJoker: joker.Position);
        }

        // The level calls Collapse and animates the refill before returning here.
        // Ripple centres remain fixed at the original activation coordinates.
        if (pendingRipples.Count > 0)
        {
            var targets = new HashSet<Vector2Int>();
            foreach (var ripple in pendingRipples)
                for (int y = Mathf.Max(0, ripple.Centre.y - ripple.Radius); y <= Mathf.Min(Rows - 1, ripple.Centre.y + ripple.Radius); y++)
                    for (int x = Mathf.Max(0, ripple.Centre.x - ripple.Radius); x <= Mathf.Min(Columns - 1, ripple.Centre.x + ripple.Radius); x++)
                        targets.Add(new Vector2Int(x, y));

            pendingRipples.Clear();
            return ClearWithAbilities(targets, collected);
        }

        // Only horizontal/vertical runs containing at least three gems qualify.
        var runs = new List<List<Vector2Int>>();
        for (int y = 0; y < Rows; y++)
        {
            for (int x = 0; x < Columns; x++)
            {
                var position = new Vector2Int(x, y);
                GemType? type = MatchableType(position);
                if (!type.HasValue) continue;
                FindRun(position, Vector2Int.right, type.Value, runs);
                FindRun(position, Vector2Int.up, type.Value, runs);
            }
        }

        var cleared = new HashSet<Vector2Int>();
        foreach (List<Vector2Int> run in runs) cleared.UnionWith(run);
        var remaining = new HashSet<Vector2Int>(cleared);
        var upgrades = new Dictionary<Vector2Int, Gem>();
        Vector2Int? swapDirection = null;
        if (preferred.HasValue && alternate.HasValue)
        {
            Vector2Int delta = preferred.Value - alternate.Value;
            if (Mathf.Abs(delta.x) + Mathf.Abs(delta.y) == 1) swapDirection = delta;
        }

        // Flood-fill ONLY matched, orthogonally connected cells of the same type.
        // Intersecting runs, T/L shapes and touching parallel runs become one group.
        // Unmatched neighbours and diagonally touching runs never connect groups.
        foreach (List<Vector2Int> seedRun in runs)
        {
            Vector2Int seed = seedRun[0];
            if (!remaining.Remove(seed)) continue;
            GemType type = this[seed].Value.Type;
            var group = new List<Vector2Int> { seed };
            for (int i = 0; i < group.Count; i++)
            {
                foreach (Vector2Int direction in Neighbours)
                {
                    Vector2Int next = group[i] + direction;
                    if (!Contains(next) || MatchableType(next) != type || !remaining.Remove(next)) continue;
                    group.Add(next);
                }
            }

            List<Vector2Int> longestRun = seedRun;
            foreach (List<Vector2Int> run in runs)
            {
                if (run.Count > longestRun.Count && group.Contains(run[0]))
                    longestRun = run;
            }

            GemSpecial special = GemSpecial.None;
            if (longestRun.Count >= 5) special = GemSpecial.Joker;
            else if (group.Count >= 5) special = GemSpecial.Ripple;
            else if (group.Count == 4 && longestRun.Count == 4)
            {
                // The original swipe (or tap-to-tap direction) determines the stripes.
                // Cascades have no swipe: use the matched line's orientation instead.
                Vector2Int direction = swapDirection ?? (longestRun[1] - longestRun[0]);
                special = direction.x != 0 ? GemSpecial.HorizontalStrip : GemSpecial.VerticalStrip;
            }

            if (special == GemSpecial.None) continue;

            // Preserve the moved gem where possible. Existing specials activate
            // instead of being overwritten by newly created specials.
            Vector2Int? at = ChooseUpgradeCell(group, longestRun, preferred, alternate);
            if (at.HasValue) upgrades.Add(at.Value, new Gem(type, special));
        }

        // A newly created special survives the current match/ability wave.
        cleared.ExceptWith(upgrades.Keys);
        int removed = ClearWithAbilities(cleared, collected, upgrades);
        foreach (KeyValuePair<Vector2Int, Gem> upgrade in upgrades)
            cells[upgrade.Key.x, upgrade.Key.y] = upgrade.Value;
        return removed;
    }

    private void AddRow(HashSet<Vector2Int> targets, int y)
    {
        if (y < 0 || y >= Rows) return;
        for (int x = 0; x < Columns; x++) targets.Add(new Vector2Int(x, y));
    }

    private void AddColumn(HashSet<Vector2Int> targets, int x)
    {
        if (x < 0 || x >= Columns) return;
        for (int y = 0; y < Rows; y++) targets.Add(new Vector2Int(x, y));
    }

    private int ClearWithAbilities(HashSet<Vector2Int> targets, int[] collected,
        Dictionary<Vector2Int, Gem> protectedUpgrades = null,
        HashSet<Vector2Int> suppressedActivations = null,
        Vector2Int? activatedJoker = null)
    {
        bool CanClear(Vector2Int cell)
        {
            if (!Contains(cell) || this[cell] is not Gem gem
                || (protectedUpgrades != null && protectedUpgrades.ContainsKey(cell))) return false;

            // Only the specific Joker deliberately activated by a swap can clear.
            return gem.Special != GemSpecial.Joker || (activatedJoker.HasValue && activatedJoker.Value == cell);
        }

        // Filter initial areas and every subsequent chain target using the same rule.
        targets.RemoveWhere(cell => !CanClear(cell));
        var queue = new Queue<Vector2Int>(targets);

        void AddTarget(Vector2Int cell)
        {
            if (CanClear(cell) && targets.Add(cell)) queue.Enqueue(cell);
        }

        // Expand the clear before removing anything. The set ensures every
        // affected gem is destroyed, activated and counted at most once per wave.
        while (queue.Count > 0)
        {
            Vector2Int cell = queue.Dequeue();
            if (!this[cell].HasValue || (suppressedActivations != null && suppressedActivations.Contains(cell))) continue;
            switch (this[cell].Value.Special)
            {
                case GemSpecial.HorizontalStrip:
                    for (int x = 0; x < Columns; x++) AddTarget(new Vector2Int(x, cell.y));
                    break;
                case GemSpecial.VerticalStrip:
                    for (int y = 0; y < Rows; y++) AddTarget(new Vector2Int(cell.x, y));
                    break;
                case GemSpecial.Ripple:
                    pendingRipples.Add((cell, RippleRadius));
                    break;
                // Inactive Jokers are excluded by CanClear.
            }
        }

        int removed = 0;
        foreach (Vector2Int cell in targets)
        {
            if (this[cell] is not Gem gem) continue;
            // A Joker's source colour is cosmetic, not a collectible gem type.
            if (gem.Special != GemSpecial.Joker) collected[(int)gem.Type]++;
            cells[cell.x, cell.y] = null;
            removed++;
        }
        return removed;
    }

    private Vector2Int? ChooseUpgradeCell(List<Vector2Int> group, List<Vector2Int> longestRun,
        Vector2Int? preferred, Vector2Int? alternate)
    {
        bool CanUpgrade(Vector2Int cell) => this[cell]?.Special == GemSpecial.None;
        if (preferred.HasValue && group.Contains(preferred.Value) && CanUpgrade(preferred.Value))
            return preferred;
        if (alternate.HasValue && group.Contains(alternate.Value) && CanUpgrade(alternate.Value))
            return alternate;

        Vector2Int middle = longestRun[longestRun.Count / 2];
        if (CanUpgrade(middle)) return middle;
        foreach (Vector2Int cell in group)
            if (CanUpgrade(cell)) return cell;

        return null;
    }

    private void FindRun(Vector2Int start, Vector2Int direction, GemType type, List<List<Vector2Int>> runs)
    {
        Vector2Int previous = start - direction;
        if (Contains(previous) && MatchableType(previous) == type) return;
        int count = CountInDirection(start, direction, type) + 1;
        if (count < 3) return;

        var run = new List<Vector2Int>(count);
        for (int offset = 0; offset < count; offset++) run.Add(start + direction * offset);
        runs.Add(run);
    }

    public List<Fall> Collapse()
    {
        var falls = new List<Fall>();
        for (int x = 0; x < Columns; x++)
        {
            int to = 0;
            for (int from = 0; from < Rows; from++)
            {
                if (cells[x, from] is not Gem gem) continue;
                cells[x, to] = gem;
                if (from != to) falls.Add(new Fall(new Vector2Int(x, to), from));
                to++;
            }

            int spawnRow = Rows;
            for (; to < Rows; to++)
            {
                cells[x, to] = RandomGem();
                falls.Add(new Fall(new Vector2Int(x, to), spawnRow++));
            }
        }

        return falls;
    }

    private Gem RandomGem() => new(gemPool == null ? (GemType)random.Next(GemTypeCount) : gemPool[random.Next(gemPool.Length)]);
}
