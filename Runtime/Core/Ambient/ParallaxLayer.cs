using MyUnityPackage.Toolkit;
using UnityEngine;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// Moves this layer relative to the camera to create a parallax depth illusion.
    /// Factor 0 = static in the world (foreground), 1 = locked to the camera (far background).
    /// </summary>
    // Reads the camera once everything has moved it: follow scripts (0), CinemachineBrain (100), IdleCameraDrift (200).
    [DefaultExecutionOrder(300)]
    public class ParallaxLayer : MonoBehaviour
    {
        [Tooltip("Camera driving the parallax. Defaults to Camera.main.")]
        [SerializeField] private Camera _camera;
        [Tooltip("Per-axis parallax factor: 0 = no movement, 1 = follows the camera exactly.")]
        [SerializeField] private Vector2 _parallaxFactor = new Vector2(0.5f, 0f);

        private Vector3 _startPosition;
        private Vector3 _cameraStartPosition;

        private void Start()
        {
            // Init-time lookup only (never per frame).
            if (_camera == null)
            {
                _camera = Camera.main;
            }
            if (_camera == null)
            {
                MUPLogger.Warning("ParallaxLayer disabled: no camera assigned and no MainCamera found.", this);
                enabled = false;
                return;
            }

            _startPosition = transform.position;
            _cameraStartPosition = _camera.transform.position;
        }

        private void LateUpdate()
        {
            if (_camera == null)
            {
                return; // camera destroyed (scene change)
            }

            Vector3 delta = _camera.transform.position - _cameraStartPosition;
            transform.position = new Vector3(
                _startPosition.x + delta.x * _parallaxFactor.x,
                _startPosition.y + delta.y * _parallaxFactor.y,
                _startPosition.z);
        }
    }
}
