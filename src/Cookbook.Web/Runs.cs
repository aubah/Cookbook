namespace Cookbook.Web;

internal static class Runs
{
    /// <summary>Splits an ordered sequence into runs of consecutive items sharing the same key (groups, sections).</summary>
    public static IEnumerable<(TKey Key, List<T> Items)> Consecutive<T, TKey>(IEnumerable<T> items, Func<T, TKey> key)
    {
        List<T>? run = null;
        TKey current = default!;
        foreach (var item in items)
        {
            var k = key(item);
            if (run is null || !EqualityComparer<TKey>.Default.Equals(k, current))
            {
                if (run is not null)
                {
                    yield return (current, run);
                }

                run = [];
                current = k;
            }

            run.Add(item);
        }

        if (run is not null)
        {
            yield return (current, run);
        }
    }
}
