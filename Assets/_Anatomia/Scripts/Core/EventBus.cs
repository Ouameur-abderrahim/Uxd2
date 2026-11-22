using System;
using UnityEngine;

namespace Anatomia.Core
{
    /// <summary>
    /// Minimal typed publish/subscribe bus used for decoupled communication between modules
    /// (AR, Anatomy, Simulation, Education, UI). Events are value types to avoid GC churn.
    /// A throwing handler never prevents the other handlers from running.
    /// </summary>
    public static class EventBus<T> where T : struct
    {
        static Action<T> s_Handlers;

        public static void Subscribe(Action<T> handler)
        {
            if (handler == null) return;
            s_Handlers -= handler; // guarantees no duplicate subscription
            s_Handlers += handler;
        }

        public static void Unsubscribe(Action<T> handler)
        {
            if (handler == null) return;
            s_Handlers -= handler;
        }

        public static void Publish(T evt)
        {
            var handlers = s_Handlers;
            if (handlers == null) return;
            foreach (var d in handlers.GetInvocationList())
            {
                try { ((Action<T>)d).Invoke(evt); }
                catch (Exception e) { Debug.LogException(e); }
            }
        }

        public static int HandlerCount => s_Handlers?.GetInvocationList().Length ?? 0;

        /// <summary>Removes all handlers (used by tests and when the app root is destroyed).</summary>
        public static void Clear() => s_Handlers = null;
    }
}
