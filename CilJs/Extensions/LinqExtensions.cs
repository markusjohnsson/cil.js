using System;
using System.Collections.Generic;
using System.Linq;

namespace CilJs
{
    public static class LinqExtensions
    {
        public static IEnumerable<T> EndWith<T>(this IEnumerable<T> source, T end)
        {
            return source.Concat(new[] { end });
        }

        public static IEnumerable<T> StartWith<T>(this IEnumerable<T> source, T start)
        {
            return new[] { start }.Concat(source);
        }

        public static bool IsEmpty<T>(this IEnumerable<T> source)
        {
            foreach (var x in source)
                return false;
            return true;
        }

        public static int IndexOf<T>(this IEnumerable<T> source, T needle)
        {
            var i = 0;
            foreach (var s in source)
            {
                if (EqualityComparer<T>.Default.Equals(s, needle))
                {
                    return i;
                }

                i++;
            }

            return -1;
        }

        public static int IndexOf<T>(this IEnumerable<T> source, Predicate<T> predicate)
        {
            var i = 0;
            foreach (var s in source)
            {
                if (predicate(s))
                {
                    return i;
                }

                i++;
            }

            return -1;
        }

        public static IEnumerable<(int Index, T Value)> Indexed<T>(this IEnumerable<T> source)
        {
            return source.Select((item, index) => (index, item));
        }

        public static void ReplaceRange<T>(this List<T> source, T from, T to, IEnumerable<T> replacement)
        {
            var fromIndex = source.IndexOf(from);
            var toIndex = source.IndexOf(to) + 1;
            source.RemoveRange(fromIndex, toIndex - fromIndex);
            source.InsertRange(fromIndex, replacement);
        }

        public static void Replace<T>(this List<T> source, T from, T replacement)
        {
            var fromIndex = source.IndexOf(from);
            source[fromIndex] = replacement;
        }

        public static IEnumerable<T> GetRange<T>(this List<T> source, T from, T to)
        {
            var fromIndex = source.IndexOf(from);
            var toIndex = source.IndexOf(to);
            for (var i = fromIndex; i < source.Count && i <= toIndex; i++)
            {
                yield return source[i];
            }
        }

        public static IEnumerable<T> Unless<T>(this IEnumerable<T> source, Predicate<T> predicate)
        {
            return source.Where(s => !predicate(s));
        }

        public static IEnumerable<IGrouping<TKey, T>> SequentialGroupBy<T, TKey>(this IEnumerable<T> source, Func<T, TKey> keySelector)
        {
            using var enumerator = source.GetEnumerator();
            if (!enumerator.MoveNext()) yield break;

            var currentKey = keySelector(enumerator.Current);
            var currentGroup = new List<T> { enumerator.Current };

            while (enumerator.MoveNext())
            {
                var key = keySelector(enumerator.Current);
                if (!EqualityComparer<TKey>.Default.Equals(key, currentKey))
                {
                    yield return new Grouping<TKey, T>(currentKey, currentGroup);
                    currentKey = key;
                    currentGroup = new List<T>();
                }
                currentGroup.Add(enumerator.Current);
            }

            if (currentGroup.Count > 0)
            {
                yield return new Grouping<TKey, T>(currentKey, currentGroup);
            }
        }

        class Grouping<TKey, T> : IGrouping<TKey, T>
        {
            private readonly TKey key;
            private readonly IEnumerable<T> elements;

            public Grouping(TKey key, IEnumerable<T> elements)
            {
                this.key = key;
                this.elements = elements;
            }

            public TKey Key => key;

            public IEnumerator<T> GetEnumerator() => elements.GetEnumerator();

            System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
        }
    }
}
