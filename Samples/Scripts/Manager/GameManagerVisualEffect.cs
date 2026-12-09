using System;
using MyUnityPackage.Toolkit;
using MyUnityPackage.VisualEffect;
using UnityEngine;

/// <summary>
/// Sample: plays effects through a direct preset reference or by id through the service.
/// </summary>
public class GameManagerVisualEffect : MonoBehaviour
{
    [Tooltip("Effect preset played at startup (e.g. a FadeEffectSO or an EffectSequenceSO).")]
    [SerializeField] private VisualEffectSO _introEffect;
    [Tooltip("Object receiving the effects (e.g. the menu canvas).")]
    [SerializeField] private GameObject _effectTarget;

    private async void Start()
    {
        try
        {
            // Option A: direct preset reference.
            if (_introEffect != null && _effectTarget != null)
            {
                await _introEffect.Play(_effectTarget, destroyCancellationToken);
                MUPLogger.Info("Sample: intro effect finished.");
            }

            // Option B: by id, through the service (needs a VisualEffectService in the scene
            // with a VisualEffectLibrarySO containing an effect whose id is "FadeIn").
            VisualEffectService service = ServiceLocator.GetService<VisualEffectService>();
            if (service != null && _effectTarget != null)
            {
                await service.Play("FadeIn", _effectTarget, destroyCancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
            // Scene unloaded or object destroyed while playing: nothing to do.
        }
    }
}
