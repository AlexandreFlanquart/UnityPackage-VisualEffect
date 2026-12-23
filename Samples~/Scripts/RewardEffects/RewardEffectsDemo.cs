using System;
using System.Threading;
using MyUnityPackage.VisualEffect;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Sample: one section per moment (rarities, bud, level up, popup, success, accents, text, drag and drop). Each one only
/// calls components of the package; the look comes from the prefabs and the presets.
/// </summary>
public class RewardEffectsDemo : MonoBehaviour
{
    /// <summary>Element that appears together with its burst.</summary>
    [Serializable]
    private class Reveal
    {
        [Tooltip("Appearance of the element.")]
        public UIPanelTransition panel;
        [Tooltip("Lights and particles around it.")]
        public UIRewardBurst burst;

        public void Hide()
        {
            burst.Stop();
            panel.HideImmediate();
        }

        public void Show(Color color)
        {
            _ = panel.Show();
            burst.Play(color);
        }
    }

    private const int LevelUpSection = 2;
    private const int PopupSection = 3;
    private const int SuccessSection = 4;
    private const int TextSection = 6;

    [Tooltip("Sections, in the order of the tabs: rarities, bud, level up, popup, success, accents, text, drag and drop.")]
    [SerializeField] private GameObject[] _sections;
    [Tooltip("Seconds before an effect starts, once its section is shown.")]
    [SerializeField] private float _startDelay = 0.35f;

    [Header("Bud")]
    [Tooltip("Image of the bud.")]
    [SerializeField] private Image _bud;
    [Tooltip("Sprite while the bud waits.")]
    [SerializeField] private Sprite _budClosed;
    [Tooltip("Sprite once open. Same size and footprint as the closed one, so the swap does not move it.")]
    [SerializeField] private Sprite _budOpen;
    [Tooltip("Sparkles looping while the bud waits.")]
    [SerializeField] private UIParticleBurst _budIdle;
    [Tooltip("Glow breathing behind the bud while it waits.")]
    [SerializeField] private UIGlow _budGlow;
    [Tooltip("Shock played before and at the opening.")]
    [SerializeField] private UIPunchEffect _budPunch;
    [Tooltip("Celebration of the opening.")]
    [SerializeField] private UIRewardBurst _budBurst;
    [Tooltip("Seconds between the punch and the opening: a short wait makes the burst stronger.")]
    [SerializeField] private float _budAnticipation = 0.3f;

    [Header("Level up")]
    [Tooltip("XP bar, Image of type Filled. In a game, LevelBarUI (ProgressionSystem) does this and raises onLevelCrossed.")]
    [SerializeField] private Image _xpBar;
    [Tooltip("Fill of the bar before the gain (X), then in the next level (Y).")]
    [SerializeField] private Vector2 _xpFill = new Vector2(0.4f, 0.25f);
    [Tooltip("Seconds of each fill.")]
    [SerializeField] private float _xpDuration = 0.6f;
    [Tooltip("Level badge and its burst.")]
    [SerializeField] private Reveal _badge;
    [Tooltip("Checks ticked one by one on the rewards.")]
    [SerializeField] private Reveal[] _checks;
    [Tooltip("Color of the level up burst.")]
    [SerializeField] private Color _levelUpColor = new Color(0.15f, 0.95f, 0.85f);
    [Tooltip("Color of the success checks.")]
    [SerializeField] private Color _successColor = new Color(0.75f, 0.95f, 0.3f);
    [Tooltip("Seconds between the badge and the first check.")]
    [SerializeField] private float _checksDelay = 0.9f;
    [Tooltip("Seconds between two checks.")]
    [SerializeField] private float _checksStagger = 0.18f;

    [Header("Popup")]
    [Tooltip("Reward window and its burst.")]
    [SerializeField] private Reveal _popup;
    [Tooltip("Card in the window: its rarity gives the color of the burst.")]
    [SerializeField] private UIRarityFrame _popupCard;

    [Header("Success")]
    [Tooltip("Success check and its burst.")]
    [SerializeField] private Reveal _success;

    [Header("Accents")]
    [Tooltip("Card whose rarity changes at each click.")]
    [SerializeField] private UIRarityFrame _changingCard;
    [Tooltip("Rarities given in turn to the card.")]
    [SerializeField] private UIRaritySO[] _rarities;

    [Header("Text")]
    [Tooltip("Text that appears.")]
    [SerializeField] private UITextReveal _text;
    [Tooltip("Styles, in the order of the buttons.")]
    [SerializeField] private UITextRevealProfileSO[] _textStyles;

    [Header("Drag and drop")]
    [Tooltip("Items to drag.")]
    [SerializeField] private ShowcaseDraggable[] _items;
    [Tooltip("Slots to fill.")]
    [SerializeField] private ShowcaseDropSlot[] _slots;

    private int _current;
    private int _rarityIndex;
    private CancellationTokenSource _cts;

    private void Start() => ShowSection(0);

    private void OnDestroy()
    {
        _cts?.Cancel();
        _cts?.Dispose();
    }

    public void Replay() => ShowSection(_current);

    public void ShowSection(int index)
    {
        CancellationToken token = Restart();
        _current = index;
        foreach (GameObject section in _sections) section.SetActive(false);
        CloseBud();
        _badge.Hide();
        _popup.Hide();
        _success.Hide();
        foreach (Reveal check in _checks) check.Hide();
        foreach (ShowcaseDropSlot slot in _slots) slot.ResetSlot();
        foreach (ShowcaseDraggable item in _items) item.ResetItem();
        _xpBar.fillAmount = _xpFill.x;
        _sections[index].SetActive(true);

        if (index == LevelUpSection) _ = RunSafely(PlayLevelUp(token));
        else if (index == PopupSection) _ = RunSafely(ShowAfterDelay(_popup, _popupCard.Rarity.Color, token));
        else if (index == SuccessSection) _ = RunSafely(ShowAfterDelay(_success, _successColor, token));
        else if (index == TextSection) ShowTextStyle(0);
    }

    public void OpenBud()
    {
        if (_bud.sprite == _budOpen) Replay();
        _ = RunSafely(PlayBud(Restart()));
    }

    public void NextRarity()
    {
        _rarityIndex = (_rarityIndex + 1) % _rarities.Length;
        _changingCard.SetRarity(_rarities[_rarityIndex]);
    }

    public void ShowTextStyle(int index)
    {
        _text.Profile = _textStyles[index];
        _text.Show();
    }

    private void CloseBud()
    {
        _bud.sprite = _budClosed;
        _budGlow.enabled = true;
        _budBurst.Stop();
    }

    private async Awaitable PlayBud(CancellationToken token)
    {
        _budPunch.Play();
        await Wait(_budAnticipation, token);
        _bud.sprite = _budOpen;
        _budGlow.enabled = false;
        _budIdle.StopLoops();
        _budPunch.Play();
        _budBurst.Play();
    }

    private async Awaitable PlayLevelUp(CancellationToken token)
    {
        await Wait(_startDelay, token);
        await FillXp(_xpFill.x, 1f, token);
        _badge.Show(_levelUpColor);
        await FillXp(0f, _xpFill.y, token);
        await Wait(_checksDelay, token);
        foreach (Reveal check in _checks)
        {
            check.Show(_successColor);
            await Wait(_checksStagger, token);
        }
    }

    private Awaitable FillXp(float from, float to, CancellationToken token) =>
        UITween.Run(_xpDuration, t => _xpBar.fillAmount = Mathf.Lerp(from, to, t), EaseType.InOutQuad, cancellationToken: token);

    private async Awaitable ShowAfterDelay(Reveal reveal, Color color, CancellationToken token)
    {
        await Wait(_startDelay, token);
        reveal.Show(color);
    }

    private static Awaitable Wait(float seconds, CancellationToken token) =>
        UITween.Run(seconds, _ => { }, EaseType.Linear, cancellationToken: token);

    private CancellationToken Restart()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = new CancellationTokenSource();
        return _cts.Token;
    }

    // Changing section cancels the running one: expected, nothing to report.
    private static async Awaitable RunSafely(Awaitable sequence)
    {
        try
        {
            await sequence;
        }
        catch (OperationCanceledException)
        {
        }
    }
}
