## [Unreleased]

⚠️ Demande un Toolkit qui contient `ICanvasTransition` : mettre à jour le Toolkit avant ce package, sinon il ne compile pas.

### Ajouté
- `UIPanelTransition` à côté d'un `CanvasHelper` : le `Show()` / `Hide()` d'un écran `UI_Base` joue la transition, disparition comprise.
- `HitStop` : arrêt sur impact, seul à piloter `Time.timeScale`, avec fusion des appels et durée plafonnée.
- `SpriteFlash` + shader `MyUnityPackage/2D/Sprite Flash` (URP) : flash d'impact par matériau partagé, désactivable par le joueur.
- `CameraShake` (module compilé avec Cinemachine 3 ou plus) : secousse par Impulse, intensité réglable par le joueur.
- `UIGlow` + shader `MyUnityPackage/UI/Glow` : cadre lumineux, halo, rayons, anneau, volutes et aiguilles dessinés sans texture. Un matériau partagé, aucune reconstruction du Canvas au repos.
- `UIShine` + shader `MyUnityPackage/UI/Shine` : reflet qui balaie une `Image`, sprites découpés compris.
- `UIRaritySO` + `UIRarityFrame` : un niveau de rareté par asset, appliqué au cadre, aux étincelles et aux éléments teintés d'une carte.
- `UIRewardBurst` : célébration composée dans l'inspecteur (lumières et particules sur une même durée), recolorée par une seule couleur.
- `UIParticleBurst` : profils en boucle avec `StopLoops()`, `Tint`, `Play On Enable`. Profils : formes `RectEdge` et `RectArea`, orientation selon le mouvement, apparition progressive, matériau (`M_UIGlow` = particules de lumière).
- `UITextReveal` + `UITextRevealProfileSO` : apparition d'un texte TextMeshPro par lettre ou par mot (machine à écrire, fondu, montée, pop, vague), avec `Show`, `ShowAsync` et `Skip`. Six presets `Text_*`.
- `UIDropFeedback` : case de dépôt qui s'éclaire pour un objet compatible, grossit au survol, rebondit si c'est accepté et tremble si c'est refusé.
- `UIDragFeedback.SettleFrom(position)` : l'objet glisse du point de lâcher jusqu'à sa place, au retour comme à la pose.
- Sample `RewardEffects`, sur le thème d'un jardin de nuit : raretés, éclosion, montée de niveau, trouvaille, validation, accents, texte et glisser-déposer, avec prefabs et presets.
- Doc : transitions, retours d'interface, texte, glisser-déposer, impacts et récompenses dans `Docs/Effects.md`.

### Modifié
- `UITween` en temps non mis à l'échelle : une image lente retarde l'animation au lieu de la faire sauter (0,05 s au plus par image).

### Corrigé
- `UIPanelTransition` : la position de repos est relue avant chaque transition. Mémorisée à l'`Awake`, elle annulait le placement fait ensuite par un `SafeAreaFitter` ou un layout.
- `UIPanelTransition` : `Awake` n'écrase plus un `Show()` demandé avant lui.
- `UIParticleBurst` : annuler un feu d'artifice pendant la montée de la fusée ne laisse plus celle-ci affichée.
- `UIDragFeedback` : reprendre un objet pendant qu'il revient à sa taille ne le fait plus grossir un peu plus à chaque fois.

## [1.0.0] - 2026-12-09
### First Release
- Contrat unifié `IVisualEffect` (`Awaitable Play(target, ct)` / `Stop(target)`) et base `VisualEffectSO`.
- Presets `ScriptableObject` : Animation Clip (`AnimationEffectSO`) et Sequence (`EffectSequenceSO`).
- `VisualEffectService` (via le ServiceLocator du Toolkit) + `VisualEffectLibrarySO` pour jouer un effet par id.
- `VisualEffectPlayer` : setup inspector (liste d'effets, play on enable, séquentiel/parallèle, UnityEvents).
- Effets ambiants : `AmbientRotate`, `AmbientFloat`, `AmbientOscillate`, `ScrollingBackground`, `ParallaxLayer`.
- `UIButtonClickEffect` : le bouton grossit tant qu'on appuie dessus puis revient à sa taille, sans DOTween (temps non mis à l'échelle, ignoré si le Selectable n'est pas interactable).
- `UIPatchReveal` + shader `MyUnityPackage/UI/PatchReveal` : révèle une hiérarchie UI comme de l'encre qui imbibe le papier, sans DOTween.
- Occlusion 2D (Y-sort) : `OcclusionRevealTarget` sur le personnage efface les décors qu'il a devant lui, selon deux rendus : fondu global avec teinte optionnelle (`OcclusionFader` + `OcclusionFadeProfileSO`) ou trou doux 100 % shader (`MyUnityPackage/2D/Sprite Occlusion Reveal`, URP 2D, aucun script sur le décor).
- Module DOTween optionnel (`MyUnityPackage.VisualEffect.DOTween`) : presets Fade, Scale, Rotate, Move, Shake.
- Module FEEL optionnel : adaptateur `FeelEffect` (MMF_Player → IVisualEffect).
- Defines `DOTWEEN` et `MM_FEEL` gérés automatiquement par `OptionalModuleDefines`.
