using System;
using System.Collections.Generic;
using System.Threading;
using MyUnityPackage.Toolkit;
using TMPro;
using UnityEngine;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// Makes a TextMeshPro UI text appear letter by letter or word by word, in the style of a
    /// <see cref="UITextRevealProfileSO"/>. Rich text and sprites are supported; the layout is the final one from the start,
    /// so lines never jump. Costs nothing once the text is shown. Runs on unscaled time.
    /// </summary>
    [AddComponentMenu("MyUnityPackage/Visual Effects/UI Text Reveal")]
    [RequireComponent(typeof(TextMeshProUGUI))]
    public class UITextReveal : MonoBehaviour
    {
        // One letter or one word.
        private struct Unit
        {
            public float Start;
            public Bounds Bounds;
        }

        private const int VerticesPerCharacter = 4;
        private const int VerticesPerLine = 12;
        private const int Hidden = -1;

        [Tooltip("Style of the appearance.")]
        [SerializeField] private UITextRevealProfileSO _profile;
        [Tooltip("On: the text appears each time the object is enabled.")]
        [SerializeField] private bool _playOnEnable;

        private readonly List<Unit> _units = new List<Unit>();
        private TextMeshProUGUI _text;
        private int[] _unitOfCharacter = new int[0];
        // Final mesh computed by TextMeshPro, one array per material. Each frame starts again from it.
        private Vector3[][] _restVertices = new Vector3[0][];
        private Color32[][] _restColors = new Color32[0][];
        private float _length;
        private float _progress;
        private bool _revealing;
        // Show was called while disabled (from the OnEnable of a parent, for example): it plays on activation.
        private bool _showOnceEnabled;
        private CancellationTokenSource _cts;

        /// <summary>Style of the next appearance.</summary>
        public UITextRevealProfileSO Profile
        {
            get => _profile;
            set => _profile = value;
        }

        /// <summary>True while the text is appearing.</summary>
        public bool IsRevealing => _revealing;

        private TextMeshProUGUI Text => _text != null ? _text : _text = GetComponent<TextMeshProUGUI>();

        private void OnEnable()
        {
            Text.OnPreRenderText += OnTextGenerated;
            if (_playOnEnable || _showOnceEnabled) Show();
        }

        private void OnDisable()
        {
            Skip();
            Text.OnPreRenderText -= OnTextGenerated;
        }

        /// <summary>Makes the current text appear. A new call restarts it. While disabled, it plays on the next activation.</summary>
        public void Show() => Show(Text.text);

        /// <summary>Replaces the text and makes it appear.</summary>
        public void Show(string text) => _ = ShowAsync(text);

        /// <summary>
        /// Replaces the text, makes it appear and completes once it is fully shown. <see cref="Skip"/>, a newer call or a
        /// deactivation also completes it. A cancellation shows the whole text and throws <see cref="OperationCanceledException"/>.
        /// While disabled, it completes at once and the text appears on the next activation.
        /// </summary>
        public async Awaitable ShowAsync(string text, CancellationToken cancellationToken = default)
        {
            CancelRunning();
            _revealing = false;
            Text.text = text;
            _showOnceEnabled = !isActiveAndEnabled;
            if (_showOnceEnabled) return;
            if (_profile == null)
            {
                MUPLogger.Warning($"UITextReveal on '{name}' has no profile: the text is shown at once.", this);
                return;
            }

            var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, destroyCancellationToken);
            _cts = cts;
            _units.Clear();
            _length = 0f;
            _progress = 0f;
            _revealing = true;
            // Generates the letters now, already hidden by OnTextGenerated: the full text never flashes for a frame.
            Text.ForceMeshUpdate();
            try
            {
                // Not UITween.Run: the length changes if the game replaces the text while it is appearing.
                for (float time = 0f; time < _length; time += Mathf.Min(Time.unscaledDeltaTime, UITween.MaxUnscaledStep))
                {
                    _progress = time / _length;
                    Pose();
                    Upload();
                    await Awaitable.NextFrameAsync(cts.Token);
                }
            }
            catch (OperationCanceledException)
            {
                // Skipped, replaced by a newer call, disabled or cancelled. The caller resumes on the next frame, because Unity
                // refuses to change the hierarchy in the middle of a deactivation.
                await Awaitable.NextFrameAsync();
            }
            finally
            {
                if (_cts == cts) Skip();
                cts.Dispose();
            }
            cancellationToken.ThrowIfCancellationRequested();
        }

        /// <summary>Shows the whole text at once (tap to skip).</summary>
        public void Skip()
        {
            CancelRunning();
            _showOnceEnabled = false;
            if (!_revealing) return;
            _revealing = false;
            _progress = 1f;
            Pose();
            Upload();
        }

        private void CancelRunning()
        {
            CancellationTokenSource running = _cts;
            _cts = null;
            running?.Cancel();
        }

        // Called by TextMeshPro each time it rebuilds the letters, just before sending them to the canvas: our Show, but also a
        // resize or a language change while the text is appearing.
        private void OnTextGenerated(TMP_TextInfo info)
        {
            if (!_revealing) return;
            SaveRest(info);
            BuildUnits(info);
            Pose();
        }

        private void SaveRest(TMP_TextInfo info)
        {
            if (_restVertices.Length < info.materialCount)
            {
                Array.Resize(ref _restVertices, info.materialCount);
                Array.Resize(ref _restColors, info.materialCount);
            }
            for (int m = 0; m < info.materialCount; m++)
            {
                // TextMeshPro does it too, but only after this event: the letters of the previous text would come back. Not for
                // the first material, whose lines are stored past the vertex count.
                if (m > 0) info.meshInfo[m].ClearUnusedVertices();
                Vector3[] vertices = info.meshInfo[m].vertices;
                Color32[] colors = info.meshInfo[m].colors32;
                if (_restVertices[m] == null || _restVertices[m].Length != vertices.Length)
                {
                    _restVertices[m] = new Vector3[vertices.Length];
                    _restColors[m] = new Color32[colors.Length];
                }
                Array.Copy(vertices, _restVertices[m], vertices.Length);
                Array.Copy(colors, _restColors[m], colors.Length);
            }
        }

        private void BuildUnits(TMP_TextInfo info)
        {
            _units.Clear();
            if (_unitOfCharacter.Length < info.characterCount) _unitOfCharacter = new int[info.characterCount];

            float start = 0f;
            float pause = 0f;
            bool afterSpace = true;
            for (int c = 0; c < info.characterCount; c++)
            {
                ref TMP_CharacterInfo character = ref info.characterInfo[c];
                _unitOfCharacter[c] = Hidden;
                if (!character.isVisible)
                {
                    afterSpace |= char.IsWhiteSpace(character.character);
                    continue;
                }

                Vector3[] vertices = _restVertices[character.materialReferenceIndex];
                var bounds = new Bounds(vertices[character.vertexIndex], Vector3.zero);
                bounds.Encapsulate(vertices[character.vertexIndex + 2]);

                if (_units.Count == 0 || _profile.Unit == UITextRevealUnit.Character || afterSpace)
                {
                    if (_units.Count > 0) start += _profile.Interval + pause;
                    pause = 0f;
                    _units.Add(new Unit { Start = start, Bounds = bounds });
                }
                else
                {
                    Unit word = _units[_units.Count - 1];
                    word.Bounds.Encapsulate(bounds);
                    _units[_units.Count - 1] = word;
                }
                _unitOfCharacter[c] = _units.Count - 1;
                afterSpace = false;

                // Only at the end of a word: neither "3.5" nor the first dots of "..." make a pause.
                bool endsWord = c + 1 >= info.characterCount || char.IsWhiteSpace(info.characterInfo[c + 1].character);
                if (endsWord && char.IsPunctuation(character.character)) pause = _profile.PunctuationPause;
            }
            _length = start + _profile.Duration;
        }

        // An empty text leaves the letters of the previous one in the mesh: nothing to pose, nothing to send.
        private bool HasLetters => _units.Count > 0 && Text.textInfo.characterCount > 0;

        // Writes the letters as they are at _progress, starting from their final place.
        private void Pose()
        {
            if (!HasLetters) return;
            TMP_TextInfo info = Text.textInfo;

            // Everything first, which covers what belongs to no letter: a highlight fades with the whole text.
            for (int m = 0; m < info.materialCount; m++)
            {
                Array.Copy(_restVertices[m], info.meshInfo[m].vertices, _restVertices[m].Length);
                Color32[] colors = info.meshInfo[m].colors32;
                for (int v = 0; v < colors.Length; v++) colors[v] = Faded(_restColors[m][v], _progress);
            }

            float time = _progress * _length;
            for (int c = 0; c < info.characterCount; c++)
            {
                if (_unitOfCharacter[c] == Hidden) continue;
                ref TMP_CharacterInfo character = ref info.characterInfo[c];
                PoseCharacter(character, _units[_unitOfCharacter[c]], time, info.meshInfo[character.materialReferenceIndex]);
            }
        }

        private void PoseCharacter(in TMP_CharacterInfo character, in Unit unit, float time, in TMP_MeshInfo mesh)
        {
            float t = _progress >= 1f ? 1f
                    : _profile.Duration > 0f ? Mathf.Clamp01((time - unit.Start) / _profile.Duration)
                    : time >= unit.Start ? 1f : 0f;
            float alpha = _profile.Fade > 0f ? Mathf.Clamp01(t / _profile.Fade) : t > 0f ? 1f : 0f;
            float eased = UITween.Evaluate(_profile.Ease, t);
            float scale = Mathf.LerpUnclamped(_profile.StartScale, 1f, eased);
            Quaternion rotation = Quaternion.Euler(0f, 0f, _profile.StartRotation * (1f - eased));
            Vector3 offset = _profile.Offset * (1f - eased);
            offset.y += _profile.Hop * Mathf.Sin(Mathf.PI * t);
            Vector3 center = unit.Bounds.center + offset * character.pointSize;

            Vector3[] restVertices = _restVertices[character.materialReferenceIndex];
            Color32[] restColors = _restColors[character.materialReferenceIndex];
            for (int v = character.vertexIndex; v < character.vertexIndex + VerticesPerCharacter; v++)
            {
                mesh.vertices[v] = center + rotation * (restVertices[v] - unit.Bounds.center) * scale;
                mesh.colors32[v] = Faded(restColors[v], alpha);
            }

            if ((character.style & FontStyles.Underline) != 0) FadeLine(character.underlineVertexIndex, alpha);
            if ((character.style & FontStyles.Strikethrough) != 0) FadeLine(character.strikethroughVertexIndex, alpha);
        }

        // A line is shared by the letters it covers and always belongs to the first material. The last letter is posed last,
        // so the line comes with it.
        private void FadeLine(int firstVertex, float alpha)
        {
            Color32[] colors = Text.textInfo.meshInfo[0].colors32;
            int end = Mathf.Min(firstVertex + VerticesPerLine, colors.Length);
            for (int v = firstVertex; v < end; v++) colors[v] = Faded(_restColors[0][v], alpha);
        }

        private static Color32 Faded(Color32 color, float alpha)
        {
            color.a = (byte)(color.a * alpha);
            return color;
        }

        private void Upload()
        {
            if (!HasLetters) return;
            Text.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices | TMP_VertexDataUpdateFlags.Colors32);
        }
    }
}
