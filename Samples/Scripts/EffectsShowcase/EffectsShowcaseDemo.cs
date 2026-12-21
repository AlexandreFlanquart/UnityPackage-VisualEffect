using System;
using System.Collections.Generic;
using System.Threading;
using MyUnityPackage.Toolkit;
using MyUnityPackage.VisualEffect;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Showcase of the reward effects: compares every Fly and Reveal preset and plays the full chain
/// (stars revealed, XP flying from each star, counter, flower to the next free slot).
/// Core contract shown here: the animation plays first, the gain is applied when it has arrived.
/// </summary>
public class EffectsShowcaseDemo : MonoBehaviour
{
    private const string XpTargetId = "xp";
    private const string FlowerTargetPrefix = "flower_";
    private const string FlyLabelFormat = "Fly : {0}";
    private const string RevealLabelFormat = "Reveal : {0}";
    private const string StarsLabelFormat = "Étoiles : {0}/3";
    private const string LevelLabelFormat = "Niv. {0}";
    private const string XpLabelFormat = "{0} / {1} XP";
    private const int FlowerIconCount = 1;
    private const int TapsBeforeSkip = 2;

    [Header("Services")]
    [Tooltip("Fly service of the scene (full-screen layer above the HUD).")]
    [SerializeField] private UIFlyService _flyService;

    [Header("Presets")]
    [Tooltip("Fly presets listed in the left panel, one button each.")]
    [SerializeField] private List<UIFlyProfileSO> _flyPresets = new List<UIFlyProfileSO>();
    [Tooltip("Reveal presets listed in the right panel, one button each.")]
    [SerializeField] private List<UIRevealProfileSO> _revealPresets = new List<UIRevealProfileSO>();
    [Tooltip("Inactive button cloned for each preset; its first TMP child receives the preset name.")]
    [SerializeField] private Button _presetButtonTemplate;
    [Tooltip("Parent of the Fly preset buttons (vertical layout).")]
    [SerializeField] private RectTransform _flyButtonsContainer;
    [Tooltip("Parent of the Reveal preset buttons (vertical layout).")]
    [SerializeField] private RectTransform _revealButtonsContainer;
    [Tooltip("Shows the Fly preset used by the full chain.")]
    [SerializeField] private TMP_Text _selectedFlyText;
    [Tooltip("Shows the Reveal preset used by the full chain.")]
    [SerializeField] private TMP_Text _selectedRevealText;

    [Header("Sprites")]
    [Tooltip("Icon flying to the XP bar.")]
    [SerializeField] private Sprite _xpIcon;
    [Tooltip("Icon flying to a flower slot.")]
    [SerializeField] private Sprite _flowerIcon;
    [Tooltip("Flower slot sprite before the flower has arrived.")]
    [SerializeField] private Sprite _flowerEmptySprite;
    [Tooltip("Flower slot sprite once the flying flower has arrived.")]
    [SerializeField] private Sprite _flowerFoundSprite;

    [Header("HUD")]
    [Tooltip("Filled image of the XP bar (Image Type = Filled, Horizontal).")]
    [SerializeField] private Image _xpFill;
    [Tooltip("Level label of the XP bar.")]
    [SerializeField] private TMP_Text _levelText;
    [Tooltip("Value label of the XP bar.")]
    [SerializeField] private TMP_Text _xpValueText;
    [Tooltip("Flower slots, in filling order. Each carries a UIFlyTarget with id flower_<index>.")]
    [SerializeField] private List<Image> _flowerSlots = new List<Image>();

    [Header("Pickup (left panel)")]
    [Tooltip("Area where pickups appear at random (transparent window over the world).")]
    [SerializeField] private RectTransform _playArea;
    [Tooltip("ON: the pickup is a world SpriteRenderer seen by the camera. OFF: a UI marker in the play area.")]
    [SerializeField] private Toggle _fromWorldToggle;
    [Tooltip("ON: the pickup sends one flower to the next free slot. OFF: it sends XP.")]
    [SerializeField] private Toggle _flowerPickupToggle;
    [Tooltip("World object standing for a pickup on the map.")]
    [SerializeField] private SpriteRenderer _worldPickup;
    [Tooltip("Camera rendering the world pickup.")]
    [SerializeField] private Camera _worldCamera;
    [Tooltip("UI marker standing for a pickup when the origin is a UI point.")]
    [SerializeField] private Image _uiPickup;
    [Tooltip("Seconds the pickup stays visible before its icons burst out.")]
    [SerializeField, Min(0f)] private float _pickupShowDuration = 0.35f;
    [Tooltip("Margin kept between a random pickup and the play area edges, in canvas pixels.")]
    [SerializeField, Min(0f)] private float _playAreaMargin = 80f;

    [Header("Reveal (right panel)")]
    [Tooltip("Star reveal of the result panel.")]
    [SerializeField] private UIRevealSequence _reveal;
    [Tooltip("Stars earned selector (whole numbers 0..3).")]
    [SerializeField] private Slider _starsSlider;
    [Tooltip("Label of the stars selector.")]
    [SerializeField] private TMP_Text _starsText;
    [Tooltip("Counter of the XP won in the result panel.")]
    [SerializeField] private UICountUpText _xpRewardText;
    [Tooltip("Button covering the result panel: first tap speeds the reveal up, second tap skips it.")]
    [SerializeField] private Button _resultPanelButton;
    [Tooltip("Origin of the flower flying from the result panel.")]
    [SerializeField] private RectTransform _resultFlowerOrigin;
    [Tooltip("Plays the whole reward chain.")]
    [SerializeField] private Button _fullChainButton;
    [Tooltip("Clears XP, flowers and stars.")]
    [SerializeField] private Button _resetButton;

    [Header("Rewards")]
    [Tooltip("XP needed for one level.")]
    [SerializeField, Min(1)] private int _xpPerLevel = 100;
    [Tooltip("XP given by one pickup.")]
    [SerializeField, Min(1)] private int _xpPerPickup = 15;
    [Tooltip("Icons flying for one XP pickup (clamped by the profile).")]
    [SerializeField, Min(1)] private int _iconsPerPickup = 6;
    [Tooltip("XP given by one earned star in the full chain.")]
    [SerializeField, Min(1)] private int _xpPerStar = 20;
    [Tooltip("Icons flying from one earned star (clamped by the profile).")]
    [SerializeField, Min(1)] private int _iconsPerStar = 4;
    [Tooltip("Seconds of the XP bar fill animation (per level crossed).")]
    [SerializeField, Min(0f)] private float _barFillDuration = 0.5f;
    [Tooltip("Ease of the XP bar fill.")]
    [SerializeField] private EaseType _barFillEase = EaseType.OutCubic;

    private readonly List<Button> _spawnedButtons = new List<Button>();
    private readonly List<Awaitable> _chainFlies = new List<Awaitable>();

    private CancellationTokenSource _runCts;
    private CancellationTokenSource _barCts;
    private UIFlyProfileSO _selectedFly;
    private UIRevealProfileSO _selectedReveal;
    private int _generation;
    private int _xp;
    private int _shownXp;
    private int _flowersReserved;
    private int _revealTaps;

    /// <summary>Total XP applied to the bar (gains already arrived).</summary>
    public int Xp => _xp;

    /// <summary>Flower slots already showing the found sprite.</summary>
    public int FlowersFound
    {
        get
        {
            int found = 0;
            for (int i = 0; i < _flowerSlots.Count; i++)
            {
                if (_flowerSlots[i].sprite == _flowerFoundSprite) found++;
            }
            return found;
        }
    }

    private int SelectedStars => Mathf.RoundToInt(_starsSlider.value);

    private void Awake()
    {
        _runCts = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
    }

    private void Start()
    {
        if (_flyService == null)
        {
            _flyService = ServiceLocator.GetService<UIFlyService>();
        }

        for (int i = 0; i < _flyPresets.Count; i++)
        {
            int index = i;
            SpawnPresetButton(_flyButtonsContainer, _flyPresets[i].name, () => PlayFlyPreset(index));
        }
        for (int i = 0; i < _revealPresets.Count; i++)
        {
            int index = i;
            SpawnPresetButton(_revealButtonsContainer, _revealPresets[i].name, () => PlayRevealPreset(index));
        }

        _starsSlider.onValueChanged.AddListener(OnStarsChanged);
        _resultPanelButton.onClick.AddListener(OnResultPanelTapped);
        _fullChainButton.onClick.AddListener(PlayFullChain);
        _resetButton.onClick.AddListener(ResetDemo);

        SelectFly(_flyPresets.Count > 0 ? _flyPresets[0] : null);
        SelectReveal(_revealPresets.Count > 0 ? _revealPresets[0] : null);
        OnStarsChanged(_starsSlider.value);
        ResetDemo();
        MUPLogger.Info($"EffectsShowcase ready: {_flyPresets.Count} fly / {_revealPresets.Count} reveal presets.", this);
    }

    private void OnDestroy()
    {
        for (int i = 0; i < _spawnedButtons.Count; i++)
        {
            if (_spawnedButtons[i] != null) _spawnedButtons[i].onClick.RemoveAllListeners();
        }
        if (_starsSlider != null) _starsSlider.onValueChanged.RemoveListener(OnStarsChanged);
        if (_resultPanelButton != null) _resultPanelButton.onClick.RemoveListener(OnResultPanelTapped);
        if (_fullChainButton != null) _fullChainButton.onClick.RemoveListener(PlayFullChain);
        if (_resetButton != null) _resetButton.onClick.RemoveListener(ResetDemo);
        if (_reveal != null) _reveal.IconRevealed -= OnChainStarRevealed;

        _barCts?.Cancel();
        _barCts?.Dispose();
        _runCts?.Dispose();
    }

    #region Buttons

    private void SpawnPresetButton(RectTransform container, string label, UnityEngine.Events.UnityAction onClick)
    {
        Button button = Instantiate(_presetButtonTemplate, container);
        button.name = $"{label} - Button";
        button.GetComponentInChildren<TMP_Text>(true).text = label;
        button.onClick.AddListener(onClick);
        button.gameObject.SetActive(true);
        _spawnedButtons.Add(button);
    }

    /// <summary>Selects a Fly preset and plays one pickup with it.</summary>
    public void PlayFlyPreset(int index)
    {
        SelectFly(_flyPresets[index]);
        _ = PlayPickup(_flyPresets[index], _flowerPickupToggle.isOn, _fromWorldToggle.isOn);
    }

    /// <summary>Selects a Reveal preset and plays the star reveal alone (no gain).</summary>
    public void PlayRevealPreset(int index)
    {
        SelectReveal(_revealPresets[index]);
        _ = PlayRevealOnly();
    }

    /// <summary>Plays the whole reward chain with the selected presets.</summary>
    public void PlayFullChain() => _ = RunFullChain(SelectedStars);

    /// <summary>Sets the stars earned (0..3).</summary>
    public void SetStars(int stars) => _starsSlider.value = stars;

    private void SelectFly(UIFlyProfileSO profile)
    {
        _selectedFly = profile;
        _selectedFlyText.text = string.Format(FlyLabelFormat, profile != null ? profile.name : "-");
    }

    private void SelectReveal(UIRevealProfileSO profile)
    {
        _selectedReveal = profile;
        _selectedRevealText.text = string.Format(RevealLabelFormat, profile != null ? profile.name : "-");
    }

    private void OnStarsChanged(float value) => _starsText.SetText(StarsLabelFormat, Mathf.RoundToInt(value));

    private void OnResultPanelTapped()
    {
        if (!_reveal.IsPlaying) return;

        _revealTaps++;
        if (_revealTaps >= TapsBeforeSkip)
        {
            _reveal.Skip();
        }
        else
        {
            _reveal.SpeedUp();
        }
    }

    /// <summary>Cancels every running effect (gains in flight are dropped) and clears the HUD.</summary>
    public void ResetDemo()
    {
        _generation++;
        _runCts.Cancel();
        _runCts.Dispose();
        _runCts = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
        _reveal.IconRevealed -= OnChainStarRevealed;
        _chainFlies.Clear();

        _xp = 0;
        SetBarImmediate(0);
        _flowersReserved = 0;
        for (int i = 0; i < _flowerSlots.Count; i++)
        {
            _flowerSlots[i].sprite = _flowerEmptySprite;
        }

        _reveal.ResetVisuals();
        _xpRewardText.SetValue(0);
        _worldPickup.enabled = false;
        _uiPickup.enabled = false;
    }

    #endregion

    #region Pickup (Fly panel)

    private async Awaitable PlayPickup(UIFlyProfileSO profile, bool flower, bool fromWorld)
    {
        int generation = _generation;
        CancellationToken token = _runCts.Token;
        int flowerSlot = flower ? ReserveFlowerSlot() : -1;
        if (flower && flowerSlot < 0)
        {
            MUPLogger.Info("EffectsShowcase: every flower slot is full, press Reset.", this);
            return;
        }

        Sprite icon = flower ? _flowerIcon : _xpIcon;
        string targetId = flower ? FlowerTargetPrefix + flowerSlot : XpTargetId;
        int count = flower ? FlowerIconCount : _iconsPerPickup;
        Vector2 screenPoint = RandomScreenPointInPlayArea();
        bool arrived = false;

        try
        {
            if (fromWorld)
            {
                Vector3 worldPosition = ScreenToWorld(screenPoint);
                await ShowPickup(_worldPickup, icon, worldPosition, token);
                await _flyService.Fly(icon, worldPosition, _worldCamera, targetId, count, profile,
                                      i => OnPickupIconArrived(flowerSlot, generation), token);
            }
            else
            {
                RectTransform marker = _uiPickup.rectTransform;
                marker.position = screenPoint;
                _uiPickup.sprite = icon;
                await ShowPickup(_uiPickup, token);
                await _flyService.Fly(icon, marker, targetId, count, profile,
                                      i => OnPickupIconArrived(flowerSlot, generation), token);
            }
            arrived = true;
        }
        catch (OperationCanceledException)
        {
            // Reset or scene unloaded: the finally block decides whether the gain is kept
        }
        finally
        {
            // Gain after the animation (also kept when the effect is interrupted, unless the demo was reset)
            if (generation == _generation)
            {
                if (flower)
                {
                    SetFlowerFound(flowerSlot);
                }
                else
                {
                    AddXp(_xpPerPickup, animate: arrived);
                }
            }
        }
    }

    private void OnPickupIconArrived(int flowerSlot, int generation)
    {
        // Flowers swap their slot on the very arrival frame; XP waits for the last icon (Fly completion)
        if (flowerSlot >= 0 && generation == _generation)
        {
            SetFlowerFound(flowerSlot);
        }
    }

    private async Awaitable ShowPickup(SpriteRenderer pickup, Sprite icon, Vector3 worldPosition, CancellationToken token)
    {
        pickup.sprite = icon;
        pickup.transform.position = worldPosition;
        pickup.enabled = true;
        try
        {
            await PopIn(pickup.transform, token);
        }
        finally
        {
            pickup.enabled = false;
        }
    }

    private async Awaitable ShowPickup(Image pickup, CancellationToken token)
    {
        pickup.enabled = true;
        try
        {
            await PopIn(pickup.transform, token);
        }
        finally
        {
            pickup.enabled = false;
        }
    }

    private async Awaitable PopIn(Transform target, CancellationToken token)
    {
        await UITween.Run(_pickupShowDuration, t => target.localScale = Vector3.one * t, EaseType.OutBack, true, token);
    }

    private Vector2 RandomScreenPointInPlayArea()
    {
        Rect rect = _playArea.rect;
        float x = UnityEngine.Random.Range(rect.xMin + _playAreaMargin, rect.xMax - _playAreaMargin);
        float y = UnityEngine.Random.Range(rect.yMin + _playAreaMargin, rect.yMax - _playAreaMargin);
        // The demo canvas is Screen Space Overlay: no camera for the conversion
        return RectTransformUtility.WorldToScreenPoint(null, _playArea.TransformPoint(new Vector3(x, y, 0f)));
    }

    private Vector3 ScreenToWorld(Vector2 screenPoint)
    {
        float depth = Mathf.Abs(_worldCamera.transform.position.z - _worldPickup.transform.position.z);
        return _worldCamera.ScreenToWorldPoint(new Vector3(screenPoint.x, screenPoint.y, depth));
    }

    #endregion

    #region Reveal and full chain

    private async Awaitable PlayRevealOnly()
    {
        _revealTaps = 0;
        _reveal.Profile = _selectedReveal;
        _xpRewardText.SetValue(0);
        try
        {
            await _reveal.Play(SelectedStars, _runCts.Token);
            await _xpRewardText.CountTo(0, SelectedStars * _xpPerStar, _runCts.Token);
        }
        catch (OperationCanceledException)
        {
            // Reset, a new reveal or scene unloaded
        }
    }

    private async Awaitable RunFullChain(int stars)
    {
        int generation = _generation;
        CancellationToken token = _runCts.Token;
        int xpGain = stars * _xpPerStar;
        int flowerSlot = ReserveFlowerSlot();
        bool flowerArrived = false;

        _fullChainButton.interactable = false;
        _revealTaps = 0;
        _reveal.Profile = _selectedReveal;
        _xpRewardText.SetValue(0);
        _chainFlies.Clear();
        _reveal.IconRevealed -= OnChainStarRevealed;
        _reveal.IconRevealed += OnChainStarRevealed;
        MUPLogger.Info($"EffectsShowcase: full chain, {stars} star(s), {xpGain} XP, flower slot {flowerSlot}.", this);

        try
        {
            try
            {
                await _reveal.Play(stars, token);
            }
            finally
            {
                _reveal.IconRevealed -= OnChainStarRevealed;
            }

            Awaitable flowerFly = null;
            if (flowerSlot >= 0)
            {
                flowerFly = _flyService.Fly(_flowerIcon, _resultFlowerOrigin, FlowerTargetPrefix + flowerSlot, FlowerIconCount,
                                            _selectedFly, i =>
                                            {
                                                flowerArrived = true;
                                                if (generation == _generation) SetFlowerFound(flowerSlot);
                                            }, token);
                _chainFlies.Add(flowerFly);
            }

            await _xpRewardText.CountTo(0, xpGain, token);
            await AwaitableUtility.WhenAll(_chainFlies);
        }
        catch (OperationCanceledException)
        {
            // Reset or scene unloaded: the finally block decides whether the gains are kept
        }
        finally
        {
            _chainFlies.Clear();
            if (_fullChainButton != null) _fullChainButton.interactable = true;
            // Gains after every icon has arrived; an interrupted chain still pays, a reset does not
            if (generation == _generation)
            {
                AddXp(xpGain, animate: !token.IsCancellationRequested);
                if (flowerSlot >= 0 && !flowerArrived) SetFlowerFound(flowerSlot);
            }
        }
    }

    private void OnChainStarRevealed(int index, RectTransform star)
    {
        _chainFlies.Add(_flyService.Fly(_xpIcon, star, XpTargetId, _iconsPerStar, _selectedFly, null, _runCts.Token));
    }

    #endregion

    #region HUD

    private int ReserveFlowerSlot()
    {
        if (_flowersReserved >= _flowerSlots.Count) return -1;
        return _flowersReserved++;
    }

    private void SetFlowerFound(int slot)
    {
        _flowerSlots[slot].sprite = _flowerFoundSprite;
    }

    private void AddXp(int amount, bool animate)
    {
        int from = _shownXp;
        _xp += amount;
        MUPLogger.Info($"EffectsShowcase: +{amount} XP applied (total {_xp}).", this);

        _barCts?.Cancel();
        _barCts?.Dispose();
        _barCts = null;
        if (!animate || !isActiveAndEnabled)
        {
            SetBarImmediate(_xp);
            return;
        }

        _barCts = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
        _ = AnimateBar(from, _xp, _barCts.Token);
    }

    private async Awaitable AnimateBar(int from, int to, CancellationToken token)
    {
        try
        {
            // One fill segment per level crossed: fill to the end, level up, restart from empty
            int current = from;
            while (current < to)
            {
                int levelEnd = (current / _xpPerLevel + 1) * _xpPerLevel;
                int segmentEnd = Mathf.Min(levelEnd, to);
                int segmentStart = current;
                float duration = _barFillDuration * (segmentEnd - segmentStart) / _xpPerLevel;
                await UITween.Run(Mathf.Max(duration, Time.unscaledDeltaTime),
                                  t => SetBarImmediate(Mathf.RoundToInt(Mathf.LerpUnclamped(segmentStart, segmentEnd, t))),
                                  _barFillEase, true, token);
                current = segmentEnd;
            }
        }
        catch (OperationCanceledException)
        {
            // A newer gain restarted the bar from the shown value
        }
    }

    private void SetBarImmediate(int xp)
    {
        _shownXp = xp;
        int level = xp / _xpPerLevel;
        int inLevel = xp - level * _xpPerLevel;
        // Exactly on a level boundary after a gain, show the bar full rather than empty
        if (inLevel == 0 && xp > 0)
        {
            level--;
            inLevel = _xpPerLevel;
        }
        _xpFill.fillAmount = (float)inLevel / _xpPerLevel;
        _levelText.SetText(LevelLabelFormat, level + 1);
        _xpValueText.SetText(XpLabelFormat, inLevel, _xpPerLevel);
    }

    #endregion
}
