using System;
using System.Collections.Generic;
using HeroesEquipmentMod;

// A nested Rulebook.Trigger must never reuse the outer snapshot. Only empty lists
// are pooled, with an upper bound for unusually large scenes.
internal readonly struct CombatBuffer<T> : IDisposable
{
    [ThreadStatic] private static Stack<List<T>> pool;
    [ThreadStatic] private static HashSet<T> seen;
    internal readonly List<T> Items;
    private CombatBuffer(List<T> items) => Items = items;
    internal static CombatBuffer<T> Rent()
    {
        var list = ChainCasting.Options.ReuseCombatBuffers && pool?.Count > 0 ? pool.Pop() : new List<T>(8);
        return new CombatBuffer<T>(list);
    }
    internal static CombatBuffer<T> Copy(IEnumerable<T> source)
    {
        var result = Rent();
        result.Items.AddRange(source);
        return result;
    }
    internal static CombatBuffer<T> CopyDistinct(IEnumerable<T> source)
    {
        var result = Rent();
        var unique = seen ?? new HashSet<T>();
        seen = null;
        try
        {
            foreach (var item in source)
                if (unique.Add(item)) result.Items.Add(item);
            return result;
        }
        finally
        {
            bool keep = ChainCasting.Options.ReuseCombatBuffers && unique.Count <= 1024;
            unique.Clear();
            if (keep) seen = unique;
        }
    }
    public void Dispose()
    {
        if (Items == null) return;
        Items.Clear();
        if (!ChainCasting.Options.ReuseCombatBuffers || Items.Capacity > 1024) return;
        pool ??= new Stack<List<T>>();
        if (pool.Count < 8) pool.Push(Items);
    }
}

internal readonly struct PerRoundKey : IEquatable<PerRoundKey>
{
    private readonly string kind, slug;
    private readonly int index;
    internal PerRoundKey(string kind, string slug = null, int index = -1)
    {
        this.kind = kind;
        this.slug = slug;
        this.index = index;
    }
    public bool Equals(PerRoundKey other) => kind == other.kind && slug == other.slug && index == other.index;
    public override bool Equals(object other) => other is PerRoundKey key && Equals(key);
    public override int GetHashCode() => unchecked(((kind?.GetHashCode() ?? 0) * 397 ^ (slug?.GetHashCode() ?? 0)) * 397 ^ index);
}

internal sealed class RoundFlags<T>
{
    private readonly Dictionary<T, HashSet<PerRoundKey>> flags = new();
    internal void Clear() => flags.Clear();
    internal void Reset(T unit)
    {
        if (flags.TryGetValue(unit, out var set)) set.Clear();
    }
    internal bool Contains(T unit, PerRoundKey key) => flags.TryGetValue(unit, out var set) && set.Contains(key);
    internal bool Add(T unit, PerRoundKey key)
    {
        if (!flags.TryGetValue(unit, out var set)) flags[unit] = set = new HashSet<PerRoundKey>();
        return set.Add(key);
    }
}
