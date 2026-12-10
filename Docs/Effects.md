# 🎬 Système d'Effets Visuels

## Vue d'ensemble

Le package fournit une architecture unifiée pour tous les effets visuels (UI, 2D, 3D) :

- **DOTween** est optionnel : les presets de tween (Fade, Scale, Rotate, Move, Shake) vivent dans le
  module `MyUnityPackage.VisualEffect.DOTween`, compilé seulement si DOTween est installé.
- Les effets sont des **presets `ScriptableObject`** réutilisables et composables.
- Tout effet implémente **`IVisualEffect`** : l'appelant ne sait pas si l'effet est un tween,
  un clip d'animation Unity ou un `MMF_Player` FEEL.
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
par id, par `VisualEffectPlayer` ou par code.

---

## 🎞️ Voie « par animation »

`AnimationEffectSO` conserve le setup par animation Unity :
un `RuntimeAnimatorController` de base (avec un state nommé `Default`) + un `AnimationClip`
remplacé à l'exécution via `AnimatorOverrideController`. Le `Play` attend la durée réelle du clip.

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

`ScrollingBackground` : la texture doit être en wrap mode **Repeat**.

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
| **Trou doux** : un cercle au bord fondu creuse le décor autour du personnage | seulement un matériau avec le shader `MyUnityPackage/2D/Sprite Occlusion Reveal` (URP 2D) | 2 globales shader par frame, quel que soit le nombre de décors ; aucun script, SRP Batcher conservé |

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
(Fade, Scale, Rotate, Move, Shake), ainsi que l'extension `Tween.ToAwaitable`.
Sans DOTween, le module ne compile pas et le reste du package fonctionne normalement.

---

## 🧩 Module FEEL (optionnel)

Si l'asset **FEEL** (MoreMountains) est présent dans le projet, le define `MM_FEEL`
est ajouté automatiquement (voir `Editor/OptionalModuleDefines.cs`) et le composant
**`FeelEffect`** devient disponible : il adapte un `MMF_Player` en `IVisualEffect`.
Un stack de feedbacks FEEL peut ainsi être joué (et attendu) partout où le package
attend un effet — y compris dans un `VisualEffectPlayer`.

Sans FEEL, le module ne compile pas et le reste du package fonctionne normalement.

---
