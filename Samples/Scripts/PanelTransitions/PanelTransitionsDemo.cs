using System;
using System.Collections.Generic;
using System.Threading;
using MyUnityPackage.Toolkit;
using MyUnityPackage.VisualEffect;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Compares every panel transition preset on one demo panel: one button per preset (hide then show
/// with it), plus Show / Hide / Toggle / Replay. A toast slides in from the top to name the preset.
/// </summary>
public class PanelTransitionsDemo : MonoBehaviour
{
    private const string SelectedLabelFormat = "Preset : {0}";

    [Header("Presets")]
    [Tooltip("Presets listed in the left column, one button each.")]
    [SerializeField] private List<UIPanelTransitionProfileSO> _presets = new List<UIPanelTransitionProfileSO>();
    [Tooltip("Inactive button cloned for each preset; its first TMP child receives the preset name.")]
    [SerializeField] private Button _presetButtonTemplate;
    [Tooltip("Parent of the preset buttons (vertical layout).")]
    [SerializeField] private RectTransform _presetButtonsContainer;

    [Header("Panels")]
    [Tooltip("Demo panel driven by the selected preset.")]
    [SerializeField] private UIPanelTransition _panel;
    [Tooltip("Toast naming the selected preset; keeps its own profile.")]
    [SerializeField] private UIPanelTransition _toast;
    [Tooltip("Text of the toast.")]
    [SerializeField] private TMP_Text _toastText;
    [Tooltip("Seconds the toast stays fully shown before hiding.")]
    [SerializeField, Min(0f)] private float _toastHoldSeconds = 1.5f;

    [Header("Controls")]
    [Tooltip("Shows the panel.")]
    [SerializeField] private Button _showButton;
    [Tooltip("Hides the panel.")]
    [SerializeField] private Button _hideButton;
    [Tooltip("Shows the panel if hidden, hides it otherwise (try it mid-transition).")]
    [SerializeField] private Button _toggleButton;
    [Tooltip("Hides the panel instantly and shows it again.")]
    [SerializeField] private Button _replayButton;
    [Tooltip("Shows the name of the selected preset.")]
    [SerializeField] private TMP_Text _selectedText;

    private readonly List<Button> _presetButtons = new List<Button>();
    private CancellationTokenSource _toastCts;

    private void Start()
    {
        BuildPresetButtons();
        _showButton.onClick.AddListener(OnShowClicked);
        _hideButton.onClick.AddListener(OnHideClicked);
        _toggleButton.onClick.AddListener(OnToggleClicked);
        _replayButton.onClick.AddListener(OnReplayClicked);

        if (_presets.Count > 0)
        {
            SelectPreset(_presets[0]);
        }
    }

    private void OnDestroy()
    {
        _showButton.onClick.RemoveListener(OnShowClicked);
        _hideButton.onClick.RemoveListener(OnHideClicked);
        _toggleButton.onClick.RemoveListener(OnToggleClicked);
        _replayButton.onClick.RemoveListener(OnReplayClicked);
        for (int i = 0; i < _presetButtons.Count; i++)
        {
            _presetButtons[i].onClick.RemoveAllListeners();
        }
        CancelToast();
    }

    private void BuildPresetButtons()
    {
        for (int i = 0; i < _presets.Count; i++)
        {
            UIPanelTransitionProfileSO preset = _presets[i];
            if (preset == null) continue;

            Button button = Instantiate(_presetButtonTemplate, _presetButtonsContainer);
            button.name = $"{preset.name} - Button";
            button.gameObject.SetActive(true);
            TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                label.text = preset.name;
            }
            button.onClick.AddListener(() => SelectPreset(preset));
            _presetButtons.Add(button);
        }
    }

    private async void SelectPreset(UIPanelTransitionProfileSO preset)
    {
        MUPLogger.Info($"[PanelTransitionsDemo] Preset '{preset.name}'.", this, editorOnly: true);
        _panel.Profile = preset;
        _selectedText.text = string.Format(SelectedLabelFormat, preset.name);
        ShowToast(preset.name);

        try
        {
            if (_panel.IsVisible)
            {
                await _panel.Hide(destroyCancellationToken);
            }
            // Another click may have taken over during the hide.
            if (_panel.Profile == preset && !_panel.IsVisible)
            {
                await _panel.Show(destroyCancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async void ShowToast(string message)
    {
        if (_toast == null) return;

        CancelToast();
        var cts = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
        _toastCts = cts;
        _toastText.text = message;
        try
        {
            await _toast.Show(cts.Token);
            await Awaitable.WaitForSecondsAsync(_toastHoldSeconds, cts.Token);
            await _toast.Hide(cts.Token);
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            if (_toastCts == cts)
            {
                _toastCts = null;
            }
            cts.Dispose();
        }
    }

    private void CancelToast()
    {
        if (_toastCts == null) return;
        _toastCts.Cancel();
        _toastCts = null;
    }

    private void OnShowClicked() => Run(_panel.Show(destroyCancellationToken));

    private void OnHideClicked() => Run(_panel.Hide(destroyCancellationToken));

    private void OnToggleClicked() => Run(_panel.IsVisible ? _panel.Hide(destroyCancellationToken) : _panel.Show(destroyCancellationToken));

    private void OnReplayClicked()
    {
        _panel.HideImmediate();
        Run(_panel.Show(destroyCancellationToken));
    }

    private static async void Run(Awaitable transition)
    {
        try
        {
            await transition;
        }
        catch (OperationCanceledException)
        {
        }
    }
}
