using System;
using System.Collections.Generic;

namespace ESportsClub.Simulation
{
    public static class LegacyMobaOrdering
    {
        // Unity 5 uses this partition order for List<T>.Sort(Comparison<T>).
        // Hero agility rolls on each comparison, so both the order and count of calls matter.
        public static void Sort<T>(List<T> items, Comparison<T> compare)
        {
            if (items == null)
                throw new ArgumentNullException(nameof(items));
            if (compare == null)
                throw new ArgumentNullException(nameof(compare));
            SortRange(items, 0, items.Count - 1, compare);
        }

        private static void SortRange<T>(List<T> items, int first, int last, Comparison<T> compare)
        {
            if (first >= last)
                return;

            int left = first;
            int right = last;
            T pivot = items[first + (last - first) / 2];
            while (true)
            {
                while (left < last && compare(items[left], pivot) < 0)
                    left++;
                while (right > first && compare(pivot, items[right]) < 0)
                    right--;

                if (left > right)
                    break;

                (items[left], items[right]) = (items[right], items[left]);
                left++;
                right--;
            }

            if (first < right)
                SortRange(items, first, right, compare);
            if (left < last)
                SortRange(items, left, last, compare);
        }
    }
}
