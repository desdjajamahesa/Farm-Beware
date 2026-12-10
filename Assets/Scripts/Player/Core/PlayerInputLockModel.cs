using System;
using System.Collections.Generic;

namespace FarmBeware.Player.Core
{
    /// <summary>
    /// Pure C# Zero-GC multi-token input lock tracker preserving overlapping source semantics
    /// and legacy boolean SetControlLock parity.
    /// </summary>
    public sealed class PlayerInputLockModel
    {
        public const string LegacyGenericSource = "LegacyGeneric";
        public const string DefaultSource = "Generic";

        private readonly List<string> _sources = new List<string>(8);

        public bool IsLocallyLocked => _sources.Count > 0;
        public int ActiveLockCount => _sources.Count;

        public bool IsEffectivelyLocked(bool hasActiveModal)
        {
            return _sources.Count > 0 || hasActiveModal;
        }

        public bool SetControlLock(bool locked)
        {
            if (locked)
            {
                AddSourceInternal(LegacyGenericSource);
                return true;
            }

            RemoveSourceInternal(LegacyGenericSource);
            return _sources.Count > 0;
        }

        public bool AddLock(string source)
        {
            string normalized = string.IsNullOrEmpty(source) ? DefaultSource : source;
            AddSourceInternal(normalized);
            return true;
        }

        public bool RemoveLock(string source)
        {
            string normalized = string.IsNullOrEmpty(source) ? DefaultSource : source;
            RemoveSourceInternal(normalized);
            return _sources.Count > 0;
        }

        public void ClearAll()
        {
            _sources.Clear();
        }

        public bool HasLock(string source)
        {
            if (string.IsNullOrEmpty(source))
            {
                return _sources.Count > 0;
            }

            return IndexOfSource(source) >= 0;
        }

        public bool HasLockOtherThan(string excludedSource)
        {
            for (int i = 0; i < _sources.Count; i++)
            {
                if (!string.Equals(_sources[i], excludedSource, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private void AddSourceInternal(string source)
        {
            if (IndexOfSource(source) < 0)
            {
                _sources.Add(source);
            }
        }

        private void RemoveSourceInternal(string source)
        {
            int idx = IndexOfSource(source);
            if (idx >= 0)
            {
                int last = _sources.Count - 1;
                if (idx != last)
                {
                    _sources[idx] = _sources[last];
                }
                _sources.RemoveAt(last);
            }
        }

        private int IndexOfSource(string source)
        {
            for (int i = 0; i < _sources.Count; i++)
            {
                if (string.Equals(_sources[i], source, StringComparison.Ordinal))
                {
                    return i;
                }
            }

            return -1;
        }
    }
}
