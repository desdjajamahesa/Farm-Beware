using System;

namespace FarmBeware.Core.Runtime
{
    /// <summary>
    /// Idempotent subscription helpers for ITimeService events so adapters track and unsubscribe
    /// from the exact service instance they bound to.
    /// </summary>
    public static class TimeEventSubscriptionHelper
    {
        public static ITimeService BindDayChanged(ref ITimeService subscribed, Action<int> handler)
        {
            UnbindDayChanged(ref subscribed, handler);
            if (handler == null) return null;

            ITimeService current = ServiceLocator.Resolve<ITimeService>();
            if (current == null) return null;

            current.OnDayChanged -= handler;
            current.OnDayChanged += handler;
            subscribed = current;
            return current;
        }

        public static void UnbindDayChanged(ref ITimeService subscribed, Action<int> handler)
        {
            if (subscribed != null && handler != null)
                subscribed.OnDayChanged -= handler;
            subscribed = null;
        }

        public static ITimeService BindPhaseChanged(ref ITimeService subscribed, Action<int, DayPhase> handler)
        {
            UnbindPhaseChanged(ref subscribed, handler);
            if (handler == null) return null;

            ITimeService current = ServiceLocator.Resolve<ITimeService>();
            if (current == null) return null;

            current.OnPhaseChanged -= handler;
            current.OnPhaseChanged += handler;
            subscribed = current;
            return current;
        }

        public static void UnbindPhaseChanged(ref ITimeService subscribed, Action<int, DayPhase> handler)
        {
            if (subscribed != null && handler != null)
                subscribed.OnPhaseChanged -= handler;
            subscribed = null;
        }

        public static ITimeService BindDayAndPhase(
            ref ITimeService subscribed,
            Action<int> onDayChanged,
            Action<int, DayPhase> onPhaseChanged)
        {
            UnbindDayAndPhase(ref subscribed, onDayChanged, onPhaseChanged);
            ITimeService current = ServiceLocator.Resolve<ITimeService>();
            if (current == null) return null;

            if (onDayChanged != null)
            {
                current.OnDayChanged -= onDayChanged;
                current.OnDayChanged += onDayChanged;
            }
            if (onPhaseChanged != null)
            {
                current.OnPhaseChanged -= onPhaseChanged;
                current.OnPhaseChanged += onPhaseChanged;
            }
            subscribed = current;
            return current;
        }

        public static void UnbindDayAndPhase(
            ref ITimeService subscribed,
            Action<int> onDayChanged,
            Action<int, DayPhase> onPhaseChanged)
        {
            if (subscribed != null)
            {
                if (onDayChanged != null) subscribed.OnDayChanged -= onDayChanged;
                if (onPhaseChanged != null) subscribed.OnPhaseChanged -= onPhaseChanged;
                subscribed = null;
            }
        }
    }
}
