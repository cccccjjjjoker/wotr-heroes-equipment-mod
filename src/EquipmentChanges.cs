using System.Collections.Generic;

// Events raised by a grant/removal during a pass belong to the next pass.
internal sealed class EquipmentChanges<T>
{
    private HashSet<T> pending = new(), current = new();
    private bool full = true, check;
    internal bool Pending => full || check || pending.Count != 0;
    internal bool FullPass { get; private set; }

    internal void Mark(T unit) => pending.Add(unit);
    internal void CheckRoster() => check = true;
    internal void RefreshAll() => full = true;

    internal void Begin()
    {
        (current, pending) = (pending, current);
        FullPass = full;
        full = check = false;
    }

    internal bool Includes(T unit) => FullPass || current.Contains(unit);
    internal void End() => current.Clear();

    internal static bool UpdateParty(List<T> previous, List<T> roster, int activeCount)
    {
        bool changed = previous.Count != activeCount;
        for (int i = 0; !changed && i < activeCount; i++)
            changed = !EqualityComparer<T>.Default.Equals(previous[i], roster[i]);
        if (changed)
        {
            previous.Clear();
            for (int i = 0; i < activeCount; i++) previous.Add(roster[i]);
        }
        return changed;
    }

    internal void Reset()
    {
        pending.Clear();
        current.Clear();
        full = true;
        check = false;
    }
}
