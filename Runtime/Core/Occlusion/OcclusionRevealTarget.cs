using System.Collections.Generic;
using UnityEngine;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// Put on the character that must stay visible (one per scene). Each frame it checks a circle around its body:
    /// <list type="bullet">
    /// <item>every enabled <see cref="OcclusionFader"/> whose bounds overlap the circle and whose base is in front of
    /// the feet (feet.y above the occluder's base, Y-sorting rule) is faded, the others are restored;</item>
    /// <item>optionally, the feet and circle are pushed as shader globals for the "Sprite Occlusion Reveal" shader,
    /// which cuts a soft hole in occluders with no script on them.</item>
    /// </list>
    /// The transform position must be the feet (sprite pivot at the ground contact point).
    /// </summary>
    [DisallowMultipleComponent]
    public class OcclusionRevealTarget : MonoBehaviour
    {
        private static readonly int FeetId = Shader.PropertyToID("_OcclusionFeet");
        private static readonly int CenterId = Shader.PropertyToID("_OcclusionCenter");

        [Tooltip("Offset from the feet (transform position) to the center of the body, in world units.")]
        [SerializeField] private Vector2 _bodyOffset = new Vector2(0f, 0.5f);
        [Tooltip("Radius of the zone around the body, in world units: occluders overlapping it fade, and it is the radius of the shader hole.")]
        [Min(0f)]
        [SerializeField] private float _radius = 0.6f;
        [Tooltip("Push the feet and zone as shader globals, needed only by materials using the Sprite Occlusion Reveal shader.")]
        [SerializeField] private bool _pushShaderGlobals = true;

        private void LateUpdate()
        {
            Vector2 feet = transform.position;
            Vector2 center = feet + _bodyOffset;

            if (_pushShaderGlobals)
            {
                Shader.SetGlobalVector(FeetId, new Vector4(feet.x, feet.y, 0f, 0f));
                Shader.SetGlobalVector(CenterId, new Vector4(center.x, center.y, _radius, 0f));
            }

            List<OcclusionFader> faders = OcclusionFader.Enabled;
            for (int i = 0; i < faders.Count; i++)
            {
                OcclusionFader fader = faders[i];
                bool hidden = feet.y > fader.BaseY && CircleOverlaps(fader.Bounds, center, _radius);
                if (hidden != fader.IsRevealed) fader.SetRevealed(hidden);
            }
        }

        private void OnDisable()
        {
            // Zero radius closes every shader hole.
            if (_pushShaderGlobals) Shader.SetGlobalVector(CenterId, Vector4.zero);

            List<OcclusionFader> faders = OcclusionFader.Enabled;
            for (int i = 0; i < faders.Count; i++)
                faders[i].SetRevealed(false);
        }

        private static bool CircleOverlaps(Bounds bounds, Vector2 center, float radius)
        {
            float closestX = Mathf.Clamp(center.x, bounds.min.x, bounds.max.x);
            float closestY = Mathf.Clamp(center.y, bounds.min.y, bounds.max.y);
            float dx = center.x - closestX;
            float dy = center.y - closestY;
            return dx * dx + dy * dy <= radius * radius;
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            Vector3 center = transform.position + (Vector3)_bodyOffset;
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(center, _radius);
        }
#endif
    }
}
