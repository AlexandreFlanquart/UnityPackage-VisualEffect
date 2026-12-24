using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using UnityEngine;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// Helpers missing from the built-in Awaitable API (Unity 6.0 has no WhenAll).
    /// </summary>
    public static class AwaitableUtility
    {
        /// <summary>
        /// Completes when every awaitable has completed. Awaitables are already running when
        /// passed in, so awaiting them one by one still only waits for the longest overall.
        /// The first exception encountered is rethrown after all awaitables have finished; a cancellation only if
        /// there is no other error.
        /// </summary>
        public static async Awaitable WhenAll(IReadOnlyList<Awaitable> awaitables)
        {
            if (awaitables == null || awaitables.Count == 0)
            {
                return;
            }

            ExceptionDispatchInfo first = null;
            for (int i = 0; i < awaitables.Count; i++)
            {
                try
                {
                    await awaitables[i];
                }
                catch (Exception exception)
                {
                    if (first == null || (first.SourceException is OperationCanceledException && !(exception is OperationCanceledException)))
                    {
                        first = ExceptionDispatchInfo.Capture(exception);
                    }
                }
            }

            first?.Throw();
        }
    }
}
