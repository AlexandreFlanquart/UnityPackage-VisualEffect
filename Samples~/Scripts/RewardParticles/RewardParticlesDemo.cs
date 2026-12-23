using MyUnityPackage.VisualEffect;
using UnityEngine;

/// <summary>
/// Sample: one button per particle preset, plus a full result where the stars reveal with a confetti burst on each.
/// </summary>
public class RewardParticlesDemo : MonoBehaviour
{
    [Tooltip("Particle layer playing the presets.")]
    [SerializeField] private UIParticleBurst _particles;
    [Tooltip("Presets, in button order.")]
    [SerializeField] private UIParticleBurstProfileSO[] _presets;
    [Tooltip("Where point-shaped bursts start (center of the play area).")]
    [SerializeField] private RectTransform _origin;
    [Tooltip("Star reveal used by the full result.")]
    [SerializeField] private UIRevealSequence _reveal;
    [Tooltip("Burst played on each revealed star.")]
    [SerializeField] private UIParticleBurstProfileSO _starBurst;
    [Tooltip("Rain played once every star is revealed.")]
    [SerializeField] private UIParticleBurstProfileSO _finale;
    [Tooltip("Stars earned in the full result.")]
    [SerializeField, Range(0, 4)] private int _earned = 3;

    private void Awake()
    {
        if (_reveal == null) return;
        _reveal.IconRevealed += OnIconRevealed;
        _reveal.Completed += OnRevealCompleted;
    }

    private void OnDestroy()
    {
        if (_reveal == null) return;
        _reveal.IconRevealed -= OnIconRevealed;
        _reveal.Completed -= OnRevealCompleted;
    }

    public void PlayPreset(int index)
    {
        if (_presets == null || index < 0 || index >= _presets.Length) return;
        _ = _particles.Play(_origin, _presets[index]);
    }

    public void PlayFullResult()
    {
        if (_reveal == null) return;
        _reveal.ResetVisuals();
        _ = _reveal.Play(_earned);
    }

    private void OnIconRevealed(int index, RectTransform icon) => _ = _particles.Play(icon, _starBurst);

    private void OnRevealCompleted()
    {
        if (_earned > 0) _ = _particles.Play(_finale);
    }
}
