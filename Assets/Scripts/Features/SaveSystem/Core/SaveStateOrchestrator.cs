using System;
using System.Collections.Generic;

namespace FeaturesSaveSystem.Core
{
    /// <summary>
    /// Deterministic pure C# orchestrator managing modular <see cref="ISaveStateContributor"/> instances.
    /// Maintains pre-sorted capture and hydration sequences without single-slot ServiceLocator collisions
    /// and with zero per-save/load sorting allocations.
    /// </summary>
    public sealed class SaveStateOrchestrator
    {
        private static readonly Comparison<ISaveStateContributor> CaptureComparison = CompareCaptureOrder;
        private static readonly Comparison<ISaveStateContributor> HydrationComparison = CompareHydrationOrder;

        private readonly List<ISaveStateContributor> _captureOrder = new List<ISaveStateContributor>(8);
        private readonly List<ISaveStateContributor> _hydrationOrder = new List<ISaveStateContributor>(8);
        private readonly HashSet<string> _registeredIds = new HashSet<string>(StringComparer.Ordinal);
        private bool _isSortDirty;

        public int ContributorCount => _captureOrder.Count;

        public bool Register(ISaveStateContributor contributor)
        {
            if (contributor == null || string.IsNullOrEmpty(contributor.ContributorId))
            {
                return false;
            }

            if (!_registeredIds.Add(contributor.ContributorId))
            {
                return false;
            }

            _captureOrder.Add(contributor);
            _hydrationOrder.Add(contributor);
            _isSortDirty = true;
            return true;
        }

        public bool Unregister(string contributorId)
        {
            if (string.IsNullOrEmpty(contributorId) || !_registeredIds.Remove(contributorId))
            {
                return false;
            }

            for (int i = _captureOrder.Count - 1; i >= 0; i--)
            {
                if (string.Equals(_captureOrder[i].ContributorId, contributorId, StringComparison.Ordinal))
                {
                    _captureOrder.RemoveAt(i);
                }
            }

            for (int i = _hydrationOrder.Count - 1; i >= 0; i--)
            {
                if (string.Equals(_hydrationOrder[i].ContributorId, contributorId, StringComparison.Ordinal))
                {
                    _hydrationOrder.RemoveAt(i);
                }
            }

            return true;
        }

        public void CaptureAll(GameSaveData data, SaveContributorContext context)
        {
            if (data == null)
            {
                return;
            }

            EnsureSorted();
            for (int i = 0; i < _captureOrder.Count; i++)
            {
                _captureOrder[i].Capture(data, context);
            }
        }

        public void HydrateAll(GameSaveData data, SaveContributorContext context)
        {
            if (data == null)
            {
                return;
            }

            EnsureSorted();
            for (int i = 0; i < _hydrationOrder.Count; i++)
            {
                _hydrationOrder[i].Hydrate(data, context);
            }
        }

        public void ClearAllCaches(SaveContributorContext context)
        {
            for (int i = 0; i < _captureOrder.Count; i++)
            {
                _captureOrder[i].ClearCaches();
            }

            if (context != null)
            {
                context.ClearCaches();
            }
        }

        public void GetCaptureOrderSnapshot(List<string> targetIds)
        {
            if (targetIds == null) return;
            targetIds.Clear();
            EnsureSorted();
            for (int i = 0; i < _captureOrder.Count; i++)
            {
                targetIds.Add(_captureOrder[i].ContributorId);
            }
        }

        public void GetHydrationOrderSnapshot(List<string> targetIds)
        {
            if (targetIds == null) return;
            targetIds.Clear();
            EnsureSorted();
            for (int i = 0; i < _hydrationOrder.Count; i++)
            {
                targetIds.Add(_hydrationOrder[i].ContributorId);
            }
        }

        private void EnsureSorted()
        {
            if (!_isSortDirty)
            {
                return;
            }

            _captureOrder.Sort(CaptureComparison);
            _hydrationOrder.Sort(HydrationComparison);
            _isSortDirty = false;
        }

        private static int CompareCaptureOrder(ISaveStateContributor a, ISaveStateContributor b)
        {
            int cmp = a.CaptureOrder.CompareTo(b.CaptureOrder);
            return cmp != 0 ? cmp : string.CompareOrdinal(a.ContributorId, b.ContributorId);
        }

        private static int CompareHydrationOrder(ISaveStateContributor a, ISaveStateContributor b)
        {
            int cmp = a.HydrationOrder.CompareTo(b.HydrationOrder);
            return cmp != 0 ? cmp : string.CompareOrdinal(a.ContributorId, b.ContributorId);
        }
    }
}
