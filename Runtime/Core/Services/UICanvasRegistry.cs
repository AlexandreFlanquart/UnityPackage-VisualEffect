using System;
using System.Collections.Generic;
using MyUnityPackage.Toolkit;
using UnityEngine;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// Legacy canvas registry migrated from the old UIManager.
    /// Scheduled to move to the Toolkit package: prefer ServiceLocator for new code.
    /// </summary>
    [Obsolete("Canvas registration will move to the Toolkit package. Prefer ServiceLocator for new code.")]
    public static class UICanvasRegistry
    {
        // Registered UI components by type (a destroyed entry is cleaned up lazily).
        private static readonly Dictionary<Type, UnityEngine.Object> _canvasUI = new Dictionary<Type, UnityEngine.Object>();

        /// <summary>
        /// Registers the component of type T found on the given GameObject.
        /// </summary>
        public static void AddCanvasUI<T>(GameObject go) where T : UnityEngine.Object
        {
            if (go == null)
            {
                MUPLogger.Warning("UICanvasRegistry.AddCanvasUI called with a null GameObject.");
                return;
            }

            T component = go.GetComponent<T>();
            if (component == null)
            {
                MUPLogger.Warning($"UICanvasRegistry: no '{typeof(T).Name}' component on '{go.name}'.", go);
                return;
            }

            _canvasUI[typeof(T)] = component; // replaces stale/destroyed entries
        }

        /// <summary>
        /// Returns the registered component of type T, or null when missing or destroyed.
        /// </summary>
        public static T GetCanvasUI<T>() where T : UnityEngine.Object
        {
            if (_canvasUI.TryGetValue(typeof(T), out UnityEngine.Object stored) && stored != null)
            {
                return (T)stored;
            }

            _canvasUI.Remove(typeof(T)); // drop the stale entry, if any
            MUPLogger.Warning($"UICanvasRegistry: no '{typeof(T).Name}' registered.");
            return null;
        }
    }
}
