## [1.0.0] - 2026-12-09
### First Release
- Contrat unifié `IVisualEffect` (`Awaitable Play(target, ct)` / `Stop(target)`) et base `VisualEffectSO`.
- Presets `ScriptableObject` : Animation Clip (`AnimationEffectSO`) et Sequence (`EffectSequenceSO`).
- `VisualEffectService` (via le ServiceLocator du Toolkit) + `VisualEffectLibrarySO` pour jouer un effet par id.
- `VisualEffectPlayer` : setup inspector (liste d'effets, play on enable, séquentiel/parallèle, UnityEvents).
- Effets ambiants : `AmbientRotate`, `AmbientFloat`, `AmbientOscillate`, `ScrollingBackground`, `ParallaxLayer`.
- `UIPatchReveal` + shader `MyUnityPackage/UI/PatchReveal` : révèle une hiérarchie UI comme de l'encre qui imbibe le papier, sans DOTween.
- Module DOTween optionnel (`MyUnityPackage.VisualEffect.DOTween`) : presets Fade, Scale, Rotate, Move, Shake.
- Module FEEL optionnel : adaptateur `FeelEffect` (MMF_Player → IVisualEffect).
- Defines `DOTWEEN` et `MM_FEEL` gérés automatiquement par `OptionalModuleDefines`.
