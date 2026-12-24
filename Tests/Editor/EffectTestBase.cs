using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MyUnityPackage.VisualEffect.Tests
{
    /// <summary>
    /// Builds the objects under test. In EditMode, Unity messages (Awake, OnEnable...) never run: tests send them by
    /// reflection. Frames do not advance either: a test checks the first step of an animation, or its cancellation.
    /// </summary>
    public abstract class EffectTestBase
    {
        private const BindingFlags Declared =
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void DestroyCreated()
        {
            foreach (Object created in _created)
                if (created != null) Object.DestroyImmediate(created);
            _created.Clear();
        }

        protected GameObject NewObject(string name, Transform parent = null)
        {
            var created = new GameObject(name, typeof(RectTransform));
            created.transform.SetParent(parent, false);
            _created.Add(created);
            return created;
        }

        protected T Create<T>(Transform parent = null) where T : Component => NewObject(typeof(T).Name, parent).AddComponent<T>();

        protected T CreateAsset<T>() where T : ScriptableObject => Track(ScriptableObject.CreateInstance<T>());

        protected T Track<T>(T created) where T : Object
        {
            _created.Add(created);
            return created;
        }

        protected static object Send(object target, string message, params object[] args)
        {
            for (Type type = target.GetType(); type != null; type = type.BaseType)
            {
                MethodInfo method = type.GetMethod(message, Declared);
                if (method != null) return method.Invoke(target, args);
            }
            throw new MissingMethodException(target.GetType().Name, message);
        }

        protected static void Set(object target, string field, object value)
        {
            FieldInfo info = Field(target, field);
            info.SetValue(target, info.FieldType.IsEnum ? Enum.ToObject(info.FieldType, value) : value);
        }

        /// <summary>Same as leaving the object alone long enough: its current scale becomes the rest scale for good.</summary>
        protected static void SettleScale(object effect)
        {
            var rest = Get<object>(effect, "_restScale");
            Set(rest, "_changedAt", -1f);
            Send(rest, "Follow");
        }

        protected static T Get<T>(object target, string field) => (T)Field(target, field).GetValue(target);

        /// <summary>Exception an awaitable ended with, null if it completed normally. Fails if it is still running.</summary>
        protected static Exception ErrorOf(Awaitable awaitable)
        {
            Awaitable.Awaiter awaiter = awaitable.GetAwaiter();
            Assert.IsTrue(awaiter.IsCompleted, "still running");
            try
            {
                awaiter.GetResult();
                return null;
            }
            catch (Exception exception)
            {
                return exception;
            }
        }

        private static FieldInfo Field(object target, string field)
        {
            for (Type type = target.GetType(); type != null; type = type.BaseType)
            {
                FieldInfo info = type.GetField(field, Declared);
                if (info != null) return info;
            }
            throw new MissingFieldException(target.GetType().Name, field);
        }

        protected EffectSequenceSO CreateSequence(params VisualEffectSO[] effects)
        {
            var sequence = CreateAsset<EffectSequenceSO>();
            foreach (VisualEffectSO effect in effects) AddStep(sequence, effect);
            return sequence;
        }

        protected static void AddStep(EffectSequenceSO sequence, VisualEffectSO effect, bool joinWithPrevious = false)
        {
            object step = Activator.CreateInstance(typeof(EffectSequenceSO).GetNestedType("Step", BindingFlags.NonPublic), true);
            Set(step, "effect", effect);
            Set(step, "joinWithPrevious", joinWithPrevious);
            Get<System.Collections.IList>(sequence, "_steps").Add(step);
        }
    }
}
