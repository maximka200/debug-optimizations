using System;
using System.Collections.Generic;

namespace JPEG.Utilities;

static class IEnumerableExtensions
{
    public static T MinOrDefault<T>(this IEnumerable<T> enumerable, Func<T, int> selector)
    {
        using var e = enumerable.GetEnumerator();
        if (!e.MoveNext())
            return default;

        var min = e.Current;
        var minValue = selector(min);

        while (e.MoveNext())
        {
            var value = selector(e.Current);
            if (value < minValue)
            {
                minValue = value;
                min = e.Current;
            }
        }

        return min;
    }

    public static IEnumerable<T> Without<T>(this IEnumerable<T> enumerable, params T[] elements)
    {
        var set = new HashSet<T>(elements);
        foreach (var x in enumerable)
            if (!set.Contains(x))
                yield return x;
    }

    public static IEnumerable<T> ToEnumerable<T>(this T element)
    {
        yield return element;
    }
}