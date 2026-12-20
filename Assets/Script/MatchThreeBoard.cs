using System;
using System.Collections.Generic;
using UnityEngine;

public enum GemType { Ruby, Emerald, Sapphire, Amethyst, Topaz, Aquamarine, RoseQuartz }
public enum GemSpecial { None, MatchFour, MatchFive }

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
        Swap(first, second);
        return true;
    }

    private bool WouldMatch(Vector2Int first, Vector2Int second)
    {
        Vector2Int offset = first - second;
        if (!Contains(first) || !Contains(second) || Mathf.Abs(offset.x) + Mathf.Abs(offset.y) != 1
            || this[first]?.Type == this[second]?.Type) return false;
        Swap(first, second);
        bool matched = IsMatched(first) || IsMatched(second);
        Swap(first, second);
        return matched;
    }

    private void Swap(Vector2Int first, Vector2Int second)
    {
        (cells[first.x, first.y], cells[second.x, second.y]) = (cells[second.x, second.y], cells[first.x, first.y]);
    }

    private bool IsMatched(Vector2Int cell)
    {
        GemType? type = this[cell]?.Type;
        return type.HasValue && (CountInDirection(cell, Vector2Int.left, type.Value) + CountInDirection(cell, Vector2Int.right, type.Value) >= 2
            || CountInDirection(cell, Vector2Int.down, type.Value) + CountInDirection(cell, Vector2Int.up, type.Value) >= 2);
    }

    private int CountInDirection(Vector2Int cell, Vector2Int direction, GemType type)
    {
        int count = 0;
        for (Vector2Int position = cell + direction; Contains(position) && this[position]?.Type == type; position += direction) count++;
        return count;
    }

    public int ResolveMatches(int[] collected, Vector2Int? preferred = null, Vector2Int? alternate = null)
    {
        var runs = new List<List<Vector2Int>>();
        for (int y = 0; y < Rows; y++)
        {
            for (int x = 0; x < Columns; x++)
            {
                var position = new Vector2Int(x, y);
                if (this[position] is not Gem gem) continue;
                FindRun(position, Vector2Int.right, gem.Type, runs);
                FindRun(position, Vector2Int.up, gem.Type, runs);
            }
        }

        var cleared = new HashSet<Vector2Int>();
        var upgrades = new Dictionary<Vector2Int, Gem>();
        runs.Sort((first, second) => second.Count.CompareTo(first.Count));
        foreach (List<Vector2Int> run in runs)
        {
            cleared.UnionWith(run);
            if (run.Count < 4 || run.Exists(upgrades.ContainsKey)) continue;
            Vector2Int at = run[run.Count / 2];
            if (preferred.HasValue && run.Contains(preferred.Value)) at = preferred.Value;
            else if (alternate.HasValue && run.Contains(alternate.Value)) at = alternate.Value;

            GemSpecial special = run.Count >= 5 ? GemSpecial.MatchFive : GemSpecial.MatchFour;
            upgrades.Add(at, new Gem(this[at].Value.Type, special));
        }

        foreach (Vector2Int cell in cleared)
        {
            if (!upgrades.ContainsKey(cell)) collected[(int)this[cell].Value.Type]++;
            cells[cell.x, cell.y] = null;
        }
        foreach (KeyValuePair<Vector2Int, Gem> upgrade in upgrades) cells[upgrade.Key.x, upgrade.Key.y] = upgrade.Value;
        return cleared.Count - upgrades.Count;
    }

    private void FindRun(Vector2Int start, Vector2Int direction, GemType type, List<List<Vector2Int>> runs)
    {
        Vector2Int previous = start - direction;
        if (Contains(previous) && this[previous]?.Type == type) return;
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
