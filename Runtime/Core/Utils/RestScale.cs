using System.Collections.Generic;
using UnityEngine;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// Scale an object goes back to after a short effect (click, punch, wiggle), shared by every component scaling that
    /// object: playing together, they never take each other's scale for the rest one. The object may be popping in when the
    /// first of them starts: what the game writes is followed until it stays put, then the rest scale no longer changes.
    /// </summary>
    internal sealed class RestScale
    {
        // Longer than one slow frame (Maximum Allowed Timestep, 0.33 s by default), which is not a scale that stays put.
        private const float SettleSeconds = 0.5f;

        private static readonly Dictionary<Transform, RestScale> Shared = new Dictionary<Transform, RestScale>();

        private readonly Transform _target;
        private Vector3 _value;
        private Vector3 _written;
        private bool _settled;
        private float _changedAt;
        private int _users;

        private RestScale(Transform target)
        {
            _target = target;
            _value = _written = target.localScale;
            _changedAt = Time.time;
        }

        /// <summary>Starts using the rest scale of the target. Each call needs its <see cref="Release"/>.</summary>
        public static RestScale Share(Transform target)
        {
            if (!Shared.TryGetValue(target, out RestScale rest))
            {
                rest = new RestScale(target);
                Shared.Add(target, rest);
            }
            rest._users++;
            return rest;
        }

        public void Release()
        {
            if (--_users == 0) Shared.Remove(_target);
        }

        /// <summary>Scales the target from its rest scale; 1 puts it back at rest.</summary>
        public void Apply(float factor) => Apply(Vector3.one * factor);

        /// <summary>Same, with a factor per axis.</summary>
        public void Apply(Vector3 factor)
        {
            if (_target == null) return;
            Follow();
            _written = Vector3.Scale(_value, factor);
            _target.localScale = _written;
        }

        /// <summary>To call on idle frames, if the component has some. Does nothing once the scale stayed put.</summary>
        public void Follow()
        {
            if (_settled || _target == null) return;

            Vector3 current = _target.localScale;
            if (current != _written)
            {
                // Written by the game, not by one of these effects.
                _value = _written = current;
                _changedAt = Time.time;
                return;
            }
            // Scaled time: a pop-in stopped by a pause is not over.
            _settled = !IsFlat(_value) && Time.time > _changedAt + SettleSeconds;
        }

        // Some pop-ins unfold on one axis only.
        private static bool IsFlat(Vector3 scale) => Mathf.Approximately(scale.x * scale.y, 0f);
    }
}
