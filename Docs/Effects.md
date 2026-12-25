# 🎬 Système d'Effets Visuels

## Vue d'ensemble

Le package fournit une architecture unifiée pour tous les effets visuels (UI, 2D, 3D) :

- **DOTween** est optionnel : les presets de tween (Fade, Scale, Rotate, Move, Shake) vivent dans le
  module `MyUnityPackage.VisualEffect.DOTween`, compilé seulement si DOTween est installé.
- Les effets sont des **presets `ScriptableObject`** réutilisables et composables.
- Tout effet implémente **`IVisualEffect`** : l'appelant ne sait pas si l'effet est un tween,
  un clip d'animation Unity ou, par code, un `MMF_Player` FEEL.
- API asynchrone **`Awaitable`** (Unity 6) : `await effect.Play(target, ct)`.

```
IVisualEffect                        ← contrat commun (Play / Stop)
└── VisualEffectSO                   ← base des presets (effectId)
    ├── TweenEffectSO                ← base DOTween, module optionnel (durée, delay, ease, loops, timescale)
    │   ├── FadeEffectSO             ← CanvasGroup / Graphic / SpriteRenderer
    │   ├── ScaleEffectSO            ← To / From / Punch
    │   ├── RotateEffectSO           ← To / By / Punch
    │   ├── MoveEffectSO             ← Local / World / Anchored (UI)
    │   └── ShakeEffectSO            ← Position / Rotation / Scale
    ├── AnimationEffectSO            ← voie « par animation » (AnimatorOverrideController)
    └── EffectSequenceSO             ← composition séquentielle / parallèle d'effets
```

---

## 🚀 Utilisation

### 1. Par code, avec un preset référencé

```csharp
[SerializeField] private VisualEffectSO _fadeIn;

private async void Show()
{
    await _fadeIn.Play(gameObject, destroyCancellationToken);
    // suite du flow une fois l'effet terminé
}
```

### 2. Par id, via le service

1. Créez une bibliothèque : `Create → MyUnityPackage → Visual Effects → Library`,
   remplissez-la avec vos presets (le champ `effectId` sert de clé, sinon le nom de l'asset).
2. Placez un `VisualEffectService` dans la scène et assignez la bibliothèque
   (ou placez la bibliothèque dans `Resources/VisualEffectLibrary`).
3. Jouez par id :

```csharp
var service = ServiceLocator.GetService<VisualEffectService>();
await service.Play("FadeIn", menuCanvas, destroyCancellationToken);
```

### 3. Par l'inspecteur, sans code

Ajoutez un **`VisualEffectPlayer`** sur l'objet :
- liste d'effets (avec cible optionnelle par entrée),
- `Play On Enable`, mode séquentiel ou parallèle,
- `UnityEvent` `onStarted` / `onCompleted`,
- méthodes `Play()` / `Stop()` bindables sur un Button.

### 4. Composer une transition complète (asset seulement)

`Create → MyUnityPackage → Visual Effects → Sequence` : chaque étape référence un effet,
avec un delay optionnel et un flag *join with previous* pour le jouer en parallèle
de l'étape précédente. Une séquence est elle-même un `VisualEffectSO` : elle se joue
par id, par `VisualEffectPlayer` ou par code. Dans un menu de pause, cocher `Ignore Time Scale` sur la séquence
(pour ses délais) **et** sur chaque effet.

### 5. Arrêter, remplacer, annuler

| Ce qui arrive | Sur la cible | Pour le code qui attend `Play` |
|---|---|---|
| l'effet se termine | pose finale | la suite s'exécute |
| `Stop(target)`, ou un effet du **même type** joué sur la même cible | l'effet s'arrête, les autres effets de la cible continuent | la suite s'exécute, à l'image suivante |
| le jeton passé à `Play` est annulé | l'effet s'arrête | `OperationCanceledException` |

- **Dernier appelé, dernier gagnant** : un fondu d'ouverture lancé pendant un fondu de fermeture le remplace. Le `CanvasGroup`
  redevient cliquable selon l'opacité atteinte.
- **Punch, Shake et From interrompus** reviennent à la pose de repos. Un `To` reste où il en est.
- **Séquence** : `Stop` arrête l'étape en cours et ne lance pas la suivante. Une étape arrêtée ou remplacée de l'extérieur arrête
  aussi toute la séquence : une fermeture ne continue pas après une ouverture. La liste d'un `VisualEffectPlayer` séquentiel, elle,
  passe à l'entrée suivante : préférer une séquence pour une transition qui peut être interrompue.
- Deux étapes du même type lancées ensemble dans une séquence : la seconde remplace la première. Exception : un Shake de
  position, un Shake de rotation et un Shake d'échelle jouent ensemble.
- **Effet maison** (classe fille de `VisualEffectSO`) : une séquence l'arrête en annulant le jeton reçu par `Play`. L'effet doit
  donc s'arrêter quand ce jeton est annulé, sinon il continue après le `Stop` de la séquence.

---

## 🎞️ Voie « par animation »

`AnimationEffectSO` conserve le setup par animation Unity :
un `RuntimeAnimatorController` de base (avec un state nommé `Default`) + un `AnimationClip`
remplacé à l'exécution via `AnimatorOverrideController`. Le `Play` attend la durée réelle du clip,
en temps réel si l'`Animator` est en `Unscaled Time`.

À la fin comme à l'arrêt, l'objet prend la pose finale du clip. Un `Animator` qui avait son propre contrôleur le retrouve,
relancé depuis son état d'entrée : ses paramètres sont à redonner.

---

## 🪟 Transitions d'écran et de panneau

`UIPanelTransition` anime l'apparition et la disparition, selon un `UIPanelTransitionProfileSO`
(`Create → MyUnityPackage → Visual Effects → Panel Transition Profile`, ou un profil `Panel_*` des Samples).
Interruptible : fermer pendant l'ouverture repart de la pose en cours, sans saut.

### Sur un écran `UI_Base`
1. Ajouter `UIPanelTransition` sur la racine, à côté du `CanvasHelper`.
2. `Profile` : le profil. `Content` : la `SafeArea` ou la fenêtre. Il est **obligatoire sur un canvas racine**, dont Unity
   pilote lui-même le RectTransform : sans lui, seul le fondu se voit.
3. Rien d'autre : le `Show()` et le `Hide()` de l'écran jouent la transition. Ne pas appeler ceux du composant.

```
UI_Base.Hide() → CanvasHelper → ICanvasTransition.PlayHide → UIPanelTransition
                      ↑                                             │ fin de l'animation
                      └──────── Canvas.enabled = false ◄────────────┘
```

`IsVisible`, `Shown`, `Hidden` et le blocage des clics changent dès l'appel ; seule la coupure du Canvas attend la fin.
Désactiver le composant rend l'écran instantané. Demande un Toolkit qui contient `ICanvasTransition`.

### Sur un sous-panneau sans `CanvasHelper`
Appeler `Show()` / `Hide()` du composant, ou `ShowImmediate()` / `HideImmediate()`.

`UIClipReveal` ouvre et ferme un volet en le découvrant (`Show()`, `Hide()`, `Toggle()`).

`await Show()` remplacé par un autre `Show()` ou `Hide()` se termine normalement, à l'image suivante : tester `IsVisible` avant
d'enchaîner. Le jeton annulé lève `OperationCanceledException`, pour les deux composants.

---

## 👆 Retours d'interface

| Composant | Usage | Appel |
|---|---|---|
| `UIButtonClickEffect` | le bouton grossit tant qu'on appuie | aucun, à poser à côté du `Button` |
| `UIPunchEffect` | choc : écrasement puis retour élastique (UI ou objet du monde) | `Play()` |
| `UIDragFeedback` | l'élément tenu grossit et s'incline, puis glisse jusqu'à sa place | à poser à côté du script de glisser, puis `SettleFrom(position)` au lâcher |
| `UIDropFeedback` | case de dépôt : éclairée, survolée, acceptée, refusée | `SetCandidate(bool)`, `Accept()`, `Reject()` |
| `UITextReveal` | texte qui apparaît par lettre ou par mot | `Show("…")`, `await ShowAsync("…", ct)`, `Skip()` |
| `AttentionWiggle` | petit rappel périodique pour attirer l'œil, ou une secousse à la demande (mauvaise réponse) | automatique ; `Play()` pour une seule secousse, avec `Repeat` décoché si rien ne doit se répéter |
| `UICountdown` | « 3, 2, 1 » avant une manche ; un son par chiffre avec `On Step` | `await Play(3, ct)`, `Stop()` |
| `UICountUpText` | compteur qui défile ; un nouvel appel remplace le décompte en cours | `CountTo(from, to)`, `SetValue(value)` |
| `UIRevealSequence` | étoiles ou médailles révélées une à une | `Play(earned)`, `SpeedUp()`, `Skip()` |
| `UIFlyService` + `UIFlyTarget` | icônes qui volent vers le HUD ; se termine à l'arrivée de la dernière | `Fly(...)` |
| `UIParticleBurst` | confettis, étoiles, feux d'artifice en `Image` réutilisées | `Play(...)` |
| `IdleCameraDrift` | légère dérive de la caméra au repos | automatique |

`UIButtonClickEffect`, `UIPunchEffect`, `UIFlyTarget`, `UICountUpText`, `UICountdown`, `UIDropFeedback` et `AttentionWiggle` peuvent
être posés sur le même objet : ils partagent son échelle de repos. Un autre effet d'échelle (`UIDragFeedback`, preset *Scale*) va sur un objet enfant.

**`AttentionWiggle.Play()` sur le clic du même bouton** : décocher `Repeat` ou `Stop On Click`, sinon ce clic arrête aussitôt la secousse.

**`UICountdown`** se pose sur le TextMeshPro du compte à rebours, qu'il affiche et masque lui-même. Contrairement aux autres composants,
`Play` ne se termine normalement que si le compte arrive au bout. `Stop()`, un nouveau `Play`, une désactivation ou le jeton lèvent
`OperationCanceledException` : la manche ne démarre pas si le joueur est parti.

```csharp
try { await _countdown.Play(3, destroyCancellationToken); }
catch (OperationCanceledException) { return; }
StartRound();
```

Dans une coroutine, `yield return _countdown.Play(3);` marche aussi : arrêter la coroutine **avant** d'appeler `Stop()`, sinon
l'exception s'affiche dans la Console.

`UITween.Run` est la brique commune, sans DOTween. En temps non mis à l'échelle, une image lente (ouverture d'un écran lourd)
**retarde** l'animation au lieu de la faire sauter : une image avance de 0,05 s au plus. Les particules suivent la même règle.

- **`UIFlyService` et le gain** : donner le gain au joueur tout de suite, et n'utiliser `onIconArrived` que pour l'affichage. Un
  changement de scène annule le vol. Si le gain dépend de la fin du vol, le mettre dans un `finally`.
- **`UIRevealSequence.Play`** lève `OperationCanceledException` si l'objet est désactivé ou si un autre `Play` le remplace.

### Texte qui apparaît
Poser `UITextReveal` sur le TextMeshPro et choisir un profil (`Create → MyUnityPackage → Visual Effects → UI Text Reveal Profile`,
ou un preset `Text_*` des Samples).

- La mise en page est la définitive dès le départ : les lignes ne bougent pas pendant l'apparition. Balises et sprites compris.
- Dialogue : `await _text.ShowAsync(ligne, ct)`, et `Skip()` quand le joueur touche l'écran. `IsRevealing` dit lequel des deux faire.
- Les longueurs du profil sont en tailles de police : le même style sert à un titre et à une petite étiquette.
- **Coût** : les lettres sont renvoyées au Canvas à chaque image pendant l'apparition, rien ensuite. Un long texte va sur un Canvas à part.
- **Limite** : pas sur le même texte que `UICountUpText`, qui réécrit le texte à chaque valeur.

### Glisser-déposer
Le jeu garde la règle et le rangement ; le package anime. Exemple complet : `ShowcaseDraggable` et `ShowcaseDropSlot` des Samples.

```csharp
public void OnEndDrag(PointerEventData eventData)
{
    Vector3 releasedAt = transform.position;
    ReturnHome();                              // parent, position, échelle finales
    _ = _dragFeedback.SettleFrom(releasedAt);  // puis l'objet y glisse
}
```

- **Prise** : `SetCandidate(true)` sur chaque case qui accepte l'objet, `SetCandidate(false)` au lâcher. Si trouver la bonne case est
  le but du jeu, les allumer toutes.
- **Dépôt** : `await SettleFrom(...)`, puis `Accept()` pour que le choc tombe à l'arrivée. `Reject()` tout de suite.
- **Dans un `LayoutGroup`** : le layout impose la position. Mettre l'image dans un enfant et l'assigner à `Target`.
- **Ordre d'affichage** : pendant le trajet, l'objet est déjà rangé dans la hiérarchie. Il peut passer derrière un élément placé
  après sa case, ou être coupé par un masque.

---

## 🎁 Récompenses : lumière, reflet, rareté

Exemples prêts à copier : scène `Samples/Scenes/RewardEffects`, prefabs dans `Samples/Prefabs/RewardEffects`.

| Composant | Usage | Appel |
|---|---|---|
| `UIGlow` | une lumière : `Frame`, `Halo`, `Rays`, `Ring`, `Aura` ou `Streaks` | aucun |
| `UIShine` | reflet qui balaie une `Image` à intervalle régulier | aucun, à poser sur l'`Image` |
| `UIRarityFrame` + `UIRaritySO` | carte aux couleurs de sa rareté | `SetRarity(rarity)` |
| `UIRewardBurst` | célébration : flash, anneau, rayons et particules enchaînés | `Play()`, `Play(color)`, `await PlayAsync(color, ct)`, `Stop()` |
| `UIParticleBurst` avec un profil `Loop` | étincelles au repos | `Play On Enable` coché, ou `Play(...)` puis `StopLoops()` |

```
UIRaritySO --inspecteur ou SetRarity()--> UIRarityFrame --> UIGlow (cadre), UIParticleBurst (bords), Graphic teintés
Jeu --Play(couleur)--> UIRewardBurst --> UIGlow (Back et Front) + UIParticleBurst
UIGlow --variable globale _MUPUnscaledTime--> shaders Glow et Shine
```

- **Devant ou derrière** : uGUI n'a pas de profondeur, seul l'ordre dans la hiérarchie compte. Les prefabs `Burst_*` ont trois
  enfants : `Back`, `Content`, `Front`. Placer l'élément fêté dans `Content`.
- **Nouvelle célébration** : dupliquer un prefab `Burst_*` et régler ses calques (délai, durée, échelle, opacité). Une courbe
  `Alpha` qui finit au-dessus de 0 laisse la lumière allumée ; `Stop()` l'éteint.
- **Montée de niveau** : relier `On Level Crossed` de `LevelBarUI` (package ProgressionSystem) à `UIRewardBurst.Play` dans l'inspecteur.
- **Nouvelle rareté** : `Create → MyUnityPackage → Visual Effects → UI Rarity`. Faire monter l'épaisseur, la portée et les
  étincelles avec le niveau, pas seulement la couleur.
- **Écran clair** : ajouter de la lumière à du blanc ne se voit pas. Monter `Solid` vers 1 sur les `UIGlow`, et retirer
  le matériau `M_UIGlow` des profils de particules.
- **Coût** : au repos, le mouvement vient du shader et le Canvas n'est pas reconstruit. Pendant un `UIRewardBurst` et avec des
  particules, il l'est à chaque image : les mettre sur un Canvas à part si l'écran est chargé. `Rays` et `Halo` en plein
  écran coûtent en remplissage sur mobile.
- **Limites** : `UIShine` ne marche pas sur un texte TextMeshPro, qui a son propre shader. Les lumières utilisent
  `TexCoord1` à `TexCoord3` : le composant active ces canaux sur son Canvas.

---

## 💥 Impacts de gameplay

| Pièce | Usage | Appel |
|---|---|---|
| `HitStop` (statique) | fige le jeu un instant ; seul à toucher `Time.timeScale` | `HitStop.Play()` |
| `SpriteFlash` | les sprites passent en couleur unie un instant | `Play()` |
| `CameraShake` | secousse par Cinemachine Impulse | `Play()` ou `Play(force)` |

```csharp
public void OnHit()
{
    _flash.Play();
    HitStop.Play();
    _shake.Play(0.3f);
}
```

- **`HitStop`** : 0,06 s à x0,05 par défaut, 0,2 s au plus. Deux appels qui se chevauchent fusionnent. Ignoré en pause.
  Appeler `HitStop.Cancel()` **avant** de mettre le jeu en pause : sinon une pause qui mémorise `timeScale` retiendrait 0,05.
- **`SpriteFlash`** : assigner un matériau au shader `MyUnityPackage/2D/Sprite Flash` (URP 17.3 ou plus), par exemple `M_SpriteFlash_White`
  des Samples. Un matériau par couleur, partagé par tous : pas de `MaterialPropertyBlock`, batching conservé. Pendant
  le flash, le sprite n'est pas éclairé.
- **`CameraShake`** : compilé seulement avec Cinemachine 3 ou plus. L'ajouter crée le `CinemachineImpulseSource` (forme, durée, direction).
  La `CinemachineCamera` doit porter l'extension **Cinemachine Impulse Listener**, sinon rien ne bouge. La secousse suit
  `Time.timeScale` : elle ralentit pendant un `HitStop` et s'arrête en pause.
- **Options du joueur** : `CameraShake.Intensity` (0 à 1) et `SpriteFlash.FlashEnabled`. Le jeu les sauvegarde et les restaure.

---

## 🌊 Effets ambiants (procéduraux)

Composants `Update`-based pour le mouvement continu (là où un tween n'apporte rien) :

| Composant | Usage |
|---|---|
| `AmbientRotate` | rotation continue + bruit de Perlin optionnel |
| `AmbientFloat` | flottement sinusoïdal + rotation optionnelle |
| `AmbientOscillate` | aller-retour le long d'un axe |
| `ScrollingBackground` | défilement de texture (RawImage UI ou Renderer via MaterialPropertyBlock) |
| `ParallaxLayer` | parallaxe relative à la caméra (fond multi-couches) |

`ScrollingBackground` : la texture doit être en wrap mode **Repeat**. Pas sur un `SpriteRenderer`, dont le shader ignore le
défilement : utiliser un Quad avec un `MeshRenderer`.

Les composants ambiants partent de la position qu'a l'objet à leur première image, puis à chaque réactivation : un objet peut être
instancié puis placé. `IdleCameraDrift` ajoute sa dérive après le suivi de caméra et la retire en fin d'image : le suivi ne la voit pas.

---

## 🧾 Révélation à l'encre (UI)

`UIPatchReveal` fait apparaître toute une hiérarchie UI (images, textes TMP…) comme de l'encre qui
imbibe le papier : de fines taches surgissent partout, grossissent et se rejoignent jusqu'au contenu entier. Sans DOTween.

- Le placer sur la **racine du contenu**, qui ne doit pas porter de `Graphic` elle-même.
- `await reveal.Play(ct)` : masque le contenu puis le révèle en `Duration` secondes.
  `Stop()`, l'annulation ou la désactivation affichent tout immédiatement.
- Fonctionnement : au premier `Play`, une `Image` + `Mask` utilisant le shader
  `MyUnityPackage/UI/PatchReveal` sont ajoutés à la racine et activés seulement pendant la révélation.
- Réglages : `Duration`, `Patches Across` (finesse du bruit), `Curve`, `Random Order`, `Unscaled Time`.

---

## 🏠 Voir le personnage derrière un décor (2D, Y-sort)

Quand le personnage passe derrière un bâtiment ou sous un pont, le décor s'efface. Deux rendus, pilotés par
un seul `OcclusionRevealTarget` sur le personnage (un par scène). Il examine chaque frame une zone circulaire
autour du corps (`Body Offset` au-dessus des pieds, `Radius`).

**Convention requise** : le pivot de chaque sprite est son point de contact au sol, pieds du personnage compris
(c'est aussi ce qu'exige le tri par Y). Un décor ne s'efface que si les pieds sont **derrière** sa base
(`pieds.y > base.y`) : rien ne se passe quand le personnage est devant.

| Rendu | Sur le décor | Coût |
|---|---|---|
| **Fondu global** : tout le décor devient semi-transparent, avec une teinte en option | composant `OcclusionFader` + un profil `OcclusionFadeProfileSO` partagé | test rectangle/cercle par décor et par frame ; couleur du `SpriteRenderer`, matériau et batching inchangés |
| **Trou doux** : un cercle au bord fondu creuse le décor autour du personnage | seulement un matériau avec le shader `MyUnityPackage/2D/Sprite Occlusion Reveal` (URP 17.3 ou plus) | 2 globales shader par frame, quel que soit le nombre de décors ; aucun script, SRP Batcher conservé |

### Fondu global
1. `Create → MyUnityPackage → Visual Effects → Occlusion Fade Profile` : `Faded Alpha`, `Faded Tint` (couleur multipliée,
   blanc = inchangée, gris clair = légèrement assombri), durées d'entrée et de sortie.
2. Ajouter `OcclusionFader` au décor (multi-sélection possible) : les `SpriteRenderer` de l'objet et de ses enfants
   sont repris automatiquement. Assigner le profil.
3. La base est la position du transform. Pour un décor en plusieurs morceaux, mettre le composant sur la racine,
   placée au centre de l'empreinte au sol.

Le déclenchement utilise les bounds des sprites, qui sont rectangulaires : sur un sprite très irrégulier, le fondu
démarre un peu tôt. Réduire `Radius` si besoin. Les bounds sont calculées à l'activation, car le décor est supposé statique.

### Trou doux
1. Créer un matériau avec le shader `MyUnityPackage/2D/Sprite Occlusion Reveal` et l'assigner aux décors.
   C'est une copie du Sprite-Lit-Default d'URP 17 : rendu identique quand le personnage est loin ou devant.
2. Laisser `Push Shader Globals` coché sur `OcclusionRevealTarget`.
3. Réglages du matériau : `Alpha In Hole`, `Hole Edge Softness` (largeur du bord fondu), `Depth Blend`
   (distance derrière la base pour une ouverture complète : le trou s'ouvre progressivement, sans animation).

Le shader lit la position de l'objet. Elle n'est fiable que si le sprite est SRP-batché, ce qui est le cas
par défaut en URP 2D (Unity 6). Ne pas poser de `MaterialPropertyBlock` sur ces renderers : le repli en batching
dynamique perdrait cette position. À vérifier au Frame Debugger.

---

## 🧩 Module DOTween (optionnel)

Si **DOTween** est installé, le define `DOTWEEN` est ajouté automatiquement et le module
`MyUnityPackage.VisualEffect.DOTween` compile `TweenEffectSO` et ses presets
(Fade, Scale, Rotate, Move, Shake), ainsi que l'extension `Tween.ToAwaitable`. Le define est posé sur toutes les
plateformes, et retiré si DOTween est supprimé.
Sans DOTween, le module ne compile pas et le reste du package fonctionne normalement.

---

## 🧩 Module FEEL (optionnel)

Si l'asset **FEEL** (MoreMountains, version 5 comprise) est présent dans le projet, le define `MM_FEEL`
est ajouté automatiquement (voir `Editor/OptionalModuleDefines.cs`) et le composant
**`FeelEffect`** devient disponible : il adapte un `MMF_Player` en `IVisualEffect`.
Un stack de feedbacks FEEL se joue, s'attend et s'annule alors **par code** comme tout effet. C'est un composant, pas un preset :
il ne s'assigne pas dans un `VisualEffectPlayer`, une séquence ou la bibliothèque.

Projet cloné sans FEEL (asset payant hors de git) : il ne compile pas tant que le define est là. Le retirer dans
`Project Settings > Player > Scripting Define Symbols`, ou importer FEEL.

Sans FEEL, le module ne compile pas et le reste du package fonctionne normalement.

---
