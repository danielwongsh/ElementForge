using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace GameCore
{
    /// <summary>
    /// Immutable multiset of 1–3 elements, e.g. Fire+Fire+Wind.
    /// Used both for a player's chosen elements and for the elements inside one skill.
    /// </summary>
    public sealed class ElementSet : IEquatable<ElementSet>
    {
        public const int MaxElements = 3;

        private readonly int[] _counts;

        public int Total { get; }

        public ElementSet(params Element[] elements) : this((IEnumerable<Element>)elements) { }

        public ElementSet(IEnumerable<Element> elements)
        {
            _counts = new int[ElementInfo.Count];
            foreach (var e in elements) _counts[(int)e]++;
            Total = _counts.Sum();
            Validate();
        }

        private ElementSet(int[] counts)
        {
            _counts = counts;
            Total = counts.Sum();
            Validate();
        }

        private void Validate()
        {
            if (Total < 1 || Total > MaxElements)
                throw new ArgumentException($"An element set must hold 1–{MaxElements} elements, got {Total}.");
        }

        public int Count(Element e) => _counts[(int)e];

        public float Share(Element e) => (float)_counts[(int)e] / Total;

        public IEnumerable<(Element element, int count)> Counts
        {
            get
            {
                for (int i = 0; i < _counts.Length; i++)
                    if (_counts[i] > 0) yield return ((Element)i, _counts[i]);
            }
        }

        public IEnumerable<Element> Distinct => Counts.Select(c => c.element);

        public int SharedDistinctCount(ElementSet other) => Distinct.Count(e => other.Count(e) > 0);

        public bool IsSubsetOf(ElementSet other)
        {
            for (int i = 0; i < _counts.Length; i++)
                if (_counts[i] > other._counts[i]) return false;
            return true;
        }

        /// <summary>All non-empty sub-multisets, e.g. F,F,W → F, FF, W, FW, FFW. These are the player's skills per weapon.</summary>
        public IEnumerable<ElementSet> NonEmptySubsets()
        {
            var result = new List<ElementSet>();
            var current = new int[ElementInfo.Count];
            Recurse(0);
            return result;

            void Recurse(int index)
            {
                if (index == ElementInfo.Count)
                {
                    if (current.Sum() > 0) result.Add(new ElementSet((int[])current.Clone()));
                    return;
                }
                for (int c = 0; c <= _counts[index]; c++)
                {
                    current[index] = c;
                    Recurse(index + 1);
                }
                current[index] = 0;
            }
        }

        /// <summary>Every possible player element pick of the given size (repeats allowed) using the first N elements.</summary>
        public static IEnumerable<ElementSet> AllSets(int size, int elementCount = ElementInfo.Count)
        {
            var result = new List<ElementSet>();
            var pick = new int[size];
            Recurse(0, 0);
            return result;

            void Recurse(int position, int minElement)
            {
                if (position == size)
                {
                    result.Add(new ElementSet(pick.Select(i => (Element)i)));
                    return;
                }
                for (int e = minElement; e < elementCount; e++)
                {
                    pick[position] = e;
                    Recurse(position + 1, e); // e, not e+1: repeats allowed
                }
            }
        }

        /// <summary>Pure (A,A,A), Mixed (A,A,B) or Triple (A,B,C) — only meaningful for 3-element sets.</summary>
        public string Pattern
        {
            get
            {
                int distinct = Distinct.Count();
                if (Total < 3) return $"{Total}-element";
                return distinct switch { 1 => "Pure", 2 => "Mixed", _ => "Triple" };
            }
        }

        public bool Equals(ElementSet other) => other != null && _counts.SequenceEqual(other._counts);
        public override bool Equals(object obj) => Equals(obj as ElementSet);

        public override int GetHashCode()
        {
            int h = 17;
            foreach (var c in _counts) h = h * 31 + c;
            return h;
        }

        public override string ToString()
        {
            var sb = new StringBuilder();
            foreach (var (element, count) in Counts)
                for (int i = 0; i < count; i++)
                {
                    if (sb.Length > 0) sb.Append('+');
                    sb.Append(element);
                }
            return sb.ToString();
        }
    }
}
