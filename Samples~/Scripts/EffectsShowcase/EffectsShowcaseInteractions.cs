using System;
using System.Collections.Generic;
using MyUnityPackage.Toolkit;
using MyUnityPackage.VisualEffect;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// "Interactions" tab of the showcase: drag and drop into a slot (UIDragFeedback + UIPunchEffect),
/// a wiggling grimoire button (AttentionWiggle), a 3-2-1 (UICountdown) and the idle camera drift (IdleCameraDrift).
/// </summary>
public class EffectsShowcaseInteractions : MonoBehaviour
{
    private const int CountdownStart = 3;
    private const string CameraLabelFormat = "Caméra : immobile depuis {{0:1}} s - style {0}";

    [Header("Tabs")]
    [Tooltip("Shows the reward panels.")]
    [SerializeField] private Button _rewardsTabButton;
    [Tooltip("Shows the interaction panels.")]
    [SerializeField] private Button _interactionsTabButton;
    [Tooltip("Reward panels hidden while the Interactions tab is shown (kept active so running effects go on).")]
    [SerializeField] private List<CanvasGroup> _rewardGroups = new List<CanvasGroup>();
    [Tooltip("Root of the interaction panels.")]
    [SerializeField] private GameObject _interactionsRoot;
    [Tooltip("World objects (player, decor) only shown with the Interactions tab.")]
    [SerializeField] private GameObject _worldRoot;

    [Header("Drag and drop")]
    [Tooltip("Flower the player drags.")]
    [SerializeField] private ShowcaseDraggable _draggable;
    [Tooltip("Drop slots of the puzzle.")]
    [SerializeField] private List<ShowcaseDropSlot> _slots = new List<ShowcaseDropSlot>();
    [Tooltip("Puts the flower back and empties the slots.")]
    [SerializeField] private Button _resetPuzzleButton;

    [Header("Attention wiggle")]
    [Tooltip("Wiggle of the grimoire button.")]
    [SerializeField] private AttentionWiggle _wiggle;
    [Tooltip("Restarts the wiggle after a click stopped it.")]
    [SerializeField] private Button _restartWiggleButton;

    [Header("Countdown")]
    [Tooltip("Big 3-2-1 above the panels.")]
    [SerializeField] private UICountdown _countdown;
    [Tooltip("Starts the countdown, or starts it over.")]
    [SerializeField] private Button _countdownButton;

    [Header("Idle camera")]
    [Tooltip("One drift per style on the camera; only the selected one is enabled.")]
    [SerializeField] private List<IdleCameraDrift> _drifts = new List<IdleCameraDrift>();
    [Tooltip("Buttons selecting the drift of the same index.")]
    [SerializeField] private List<Button> _styleButtons = new List<Button>();
    [Tooltip("World object watched by the drifts (moved with the arrow keys / WASD).")]
    [SerializeField] private Transform _player;
    [Tooltip("Player speed in world units per second.")]
    [SerializeField, Min(0f)] private float _playerSpeed = 3f;
    [Tooltip("Moves the player a bit (for touch screens).")]
    [SerializeField] private Button _nudgeButton;
    [Tooltip("World distance of one nudge.")]
    [SerializeField] private float _nudgeDistance = 0.5f;
    [Tooltip("Shows the still time and the drift style.")]
    [SerializeField] private TMP_Text _cameraText;
    [Tooltip("Still speed used for the label (world units per second).")]
    [SerializeField, Min(0f)] private float _stillSpeed = 0.05f;

    private string _cameraFormat;
    private Vector3 _lastPlayerPosition;
    private float _stillTime;
    private float _nudgeSign = 1f;

    private void Start()
    {
        _rewardsTabButton.onClick.AddListener(ShowRewards);
        _interactionsTabButton.onClick.AddListener(ShowInteractions);
        _resetPuzzleButton.onClick.AddListener(ResetPuzzle);
        _restartWiggleButton.onClick.AddListener(RestartWiggle);
        _countdownButton.onClick.AddListener(StartCountdown);
        _nudgeButton.onClick.AddListener(NudgePlayer);
        for (int i = 0; i < _styleButtons.Count; i++)
        {
            int index = i;
            _styleButtons[i].onClick.AddListener(() => SelectDrift(index));
        }

        _lastPlayerPosition = _player.position;
        SelectDrift(0);
        ShowRewards();
    }

    private void OnDestroy()
    {
        if (_rewardsTabButton != null) _rewardsTabButton.onClick.RemoveListener(ShowRewards);
        if (_interactionsTabButton != null) _interactionsTabButton.onClick.RemoveListener(ShowInteractions);
        if (_resetPuzzleButton != null) _resetPuzzleButton.onClick.RemoveListener(ResetPuzzle);
        if (_restartWiggleButton != null) _restartWiggleButton.onClick.RemoveListener(RestartWiggle);
        if (_countdownButton != null) _countdownButton.onClick.RemoveListener(StartCountdown);
        if (_nudgeButton != null) _nudgeButton.onClick.RemoveListener(NudgePlayer);
        for (int i = 0; i < _styleButtons.Count; i++)
        {
            if (_styleButtons[i] != null) _styleButtons[i].onClick.RemoveAllListeners();
        }
    }

    private void Update()
    {
        MovePlayerFromKeyboard();

        float deltaTime = Time.deltaTime;
        if (deltaTime <= 0f) return;
        Vector3 position = _player.position;
        float speed = (position - _lastPlayerPosition).magnitude / deltaTime;
        _lastPlayerPosition = position;
        _stillTime = speed > _stillSpeed ? 0f : _stillTime + deltaTime;
        _cameraText.SetText(_cameraFormat, _stillTime);
    }

    /// <summary>Shows the reward panels and hides the interactions.</summary>
    public void ShowRewards() => SetTab(false);

    /// <summary>Shows the interactions and hides the reward panels.</summary>
    public void ShowInteractions() => SetTab(true);

    /// <summary>Enables the drift of the given index (0 Float, 1 FigureEight, 2 Breathe).</summary>
    public void SelectDrift(int index)
    {
        for (int i = 0; i < _drifts.Count; i++)
        {
            _drifts[i].enabled = i == index;
        }
        // IdleCameraDrift exposes no style getter: the button label names it.
        string style = _styleButtons[index].GetComponentInChildren<TMP_Text>(true).text;
        _cameraFormat = string.Format(CameraLabelFormat, style);
        MUPLogger.Info($"EffectsShowcase: camera drift {style}.", this);
    }

    /// <summary>Puts the flower back and empties every slot.</summary>
    public void ResetPuzzle()
    {
        for (int i = 0; i < _slots.Count; i++)
        {
            _slots[i].ResetSlot();
        }
        _draggable.ResetItem();
    }

    /// <summary>Restarts the wiggle from its initial delay.</summary>
    public void RestartWiggle()
    {
        _wiggle.enabled = false;
        _wiggle.enabled = true;
    }

    /// <summary>Counts 3-2-1, then "starts the round": here, the grimoire wiggles once.</summary>
    public async void StartCountdown()
    {
        try
        {
            await _countdown.Play(CountdownStart);
        }
        catch (OperationCanceledException)
        {
            // Started over, or the tab was closed: no round.
            return;
        }
        _wiggle.Play();
    }

    /// <summary>Moves the player one step, alternating sides.</summary>
    public void NudgePlayer()
    {
        _player.position += Vector3.right * (_nudgeDistance * _nudgeSign);
        _nudgeSign = -_nudgeSign;
    }

    private void SetTab(bool interactions)
    {
        for (int i = 0; i < _rewardGroups.Count; i++)
        {
            _rewardGroups[i].alpha = interactions ? 0f : 1f;
            _rewardGroups[i].interactable = !interactions;
            _rewardGroups[i].blocksRaycasts = !interactions;
        }
        _interactionsRoot.SetActive(interactions);
        _worldRoot.SetActive(interactions);
        _rewardsTabButton.interactable = interactions;
        _interactionsTabButton.interactable = !interactions;
    }

    private void MovePlayerFromKeyboard()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return;

        Vector2 input = Vector2.zero;
        if (keyboard.leftArrowKey.isPressed || keyboard.aKey.isPressed) input.x -= 1f;
        if (keyboard.rightArrowKey.isPressed || keyboard.dKey.isPressed) input.x += 1f;
        if (keyboard.downArrowKey.isPressed || keyboard.sKey.isPressed) input.y -= 1f;
        if (keyboard.upArrowKey.isPressed || keyboard.wKey.isPressed) input.y += 1f;
        if (input == Vector2.zero) return;

        _player.position += (Vector3)(input.normalized * (_playerSpeed * Time.deltaTime));
    }
}
