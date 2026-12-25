# CLAUDE.md

Guidance for Claude Code when working in this package. Conventions shared by every package live in the UnityPackages root `CLAUDE.md`: do not repeat them here.

## Package identity

- **UPM name:** `com.myunitypackage.visualeffect`
- **Namespace:** `MyUnityPackage.VisualEffect`, for every assembly
- **Assemblies:** `MyUnityPackage.VisualEffect` (`Runtime/Core`), plus one per optional module: `.DOTween` (define `DOTWEEN`), `.FEEL` (define `MM_FEEL`), `.Cinemachine` (Cinemachine 3 or newer)
- **Min Unity version:** 6000.0. The two shaders of `Runtime/URP2D` need URP 17.3 (Unity 6000.3): `PackageRequirements` skips them before, the sprite then uses their `Fallback`
- **Dependencies:** `com.myunitypackage.toolkit` 1.0.14 or newer (MUPLogger, ServiceLocator, ICanvasTransition), not declared in `package.json` because UPM does not resolve git URLs
- **CHANGELOG:** in French (Ajouté / Modifié / Corrigé)

## Project layout

```
Runtime/Core/Effects/     Presets (VisualEffectSO), RunningEffects, sequence, animation clip
Runtime/Core/Components/  VisualEffectPlayer, UI feedbacks (click, drag, drop, punch), UIPatchReveal
Runtime/Core/...          One folder per family: Panels, Text, Reveal, Fly, Rewards, Particles, Ambient, Gameplay, Occlusion
Runtime/DOTween/          Tween presets and Tween.ToAwaitable
Runtime/FEEL/             FeelEffect. FEEL is not in the host project: this module is never compiled here
Runtime/Cinemachine/      CameraShake
Runtime/URP2D/            2D shaders (flash, occlusion hole)
Editor/                   OptionalModuleDefines: adds and removes DOTWEEN and MM_FEEL on every platform
Tests/Editor/             EditMode tests; `DOTween/` has its own assembly
Samples~/                 6 scenes, no asmdef: compiled in Assembly-CSharp. They need the Input System
```

## Core patterns

- **A preset keeps no state.** It is an asset shared by every target. `RunningEffects` holds what is playing, with its target: `Play` and `Stop` of a new `VisualEffectSO` go through it.
- **How a play ends.** Finished, stopped, or replaced by an effect of the same type (`TweenEffectSO.Channel`) on the same target: the await completes normally. Only the caller's own token throws `OperationCanceledException`. Exception: `UICountdown.Play` throws whenever the count does not reach the end, because the code after it starts a round. A step stopped or replaced from outside ends its whole sequence.
- **Cancelling a token resumes the awaiting code at once**, inside `Cancel()`. A replaced `Show()` or `CountTo()` awaits `Awaitable.NextFrameAsync()` before it returns, otherwise its caller runs in the middle of the newer call.
- **Rest pose.** Position: read it when the animation starts from rest, never in `Awake` or `OnEnable`, because a layout or a safe area moves the object afterwards. Scale: go through `RestScale`, shared by every component scaling the same object, because a click, a punch and a wiggle do play together; it also follows an object still popping in. An interrupted punch, shake or "from" goes back to it (`TweenEffectSO.ReturnsToRest`).
- **Before `Awake`.** The ServiceLocator and inactive screens hand components over before their `Awake`: public methods initialize on demand.
- **Shared materials.** One material per look, no `MaterialPropertyBlock` on sprites: it would break the SRP Batcher and the occlusion hole.
- **Tests.** In EditMode, Unity messages never run and frames do not advance: `EffectTestBase.Send` calls `Awake`, `OnEnable`... and a test checks the first step or the cancellation. DOTween is advanced by hand (`TweenEffectTests.Advance`). What needs frames is checked in Play mode.
