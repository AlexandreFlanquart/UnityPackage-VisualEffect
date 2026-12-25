## [1.0.2] - 2026-12-25

### Ajouté
- `UICountdown` : « 3, 2, 1 » animé sur un texte TextMeshPro. `await Play(3, ct)` ne se termine normalement que si le compte arrive au bout ; `On Step` / `Step` donne chaque chiffre, pour le son. Suit la pause du jeu, sauf si `Ignore Time Scale` est coché.
- `AttentionWiggle.Play()` : une seule secousse à la demande, par exemple pour une mauvaise réponse. La case `Repeat`, cochée par défaut, garde le rappel périodique.
- Sample `EffectsShowcase` : bouton « 3 - 2 - 1 » dans l'onglet Interactions.

### Corrigé
- `UIDropFeedback` partage l'échelle de repos de l'objet : une case qui est aussi la cible d'un `UIFlyTarget`, ou qui porte un effet de clic, ne reste plus agrandie.
- `AttentionWiggle` : un élément tourné après son activation garde sa rotation. Avant, une secousse en rotation le ramenait à celle de l'activation.

## [1.0.1] - 2026-12-24

⚠️ Breaking:
- **Toolkit 1.0.14 ou plus obligatoire** (`ICanvasTransition`) : le mettre à jour avant ce package, sinon il ne compile pas.
- **Presets DOTween** : `Stop(target)` n'arrête plus que son propre effet, et jouer un effet remplace celui du même type sur la même cible. Pour tout arrêter, appeler `Stop` sur chaque effet. Punch, Shake et From interrompus reviennent à la pose de repos. Un Shake de position, un de rotation et un d'échelle jouent toujours ensemble.
- **`EffectSequenceSO.Stop`** arrête la séquence entière : avant, elle passait à l'étape suivante. Il n'arrête plus un effet de la liste joué à part. Ses étapes sont arrêtées par leur jeton, plus par leur `Stop` : un `VisualEffectSO` maison doit s'arrêter quand le jeton reçu par `Play` est annulé.
- **`AnimationEffectSO`** rend à l'`Animator` son contrôleur d'origine à la fin du clip. Un jeu qui comptait sur le clip en boucle après `Play` doit l'assigner lui-même.
- **`UIClipReveal.Show` / `Hide`** : si le jeton passé est annulé, l'appel lève `OperationCanceledException`, comme les autres composants. Sans jeton, rien ne change.
- **Shaders 2D** (*Sprite Flash*, *Sprite Occlusion Reveal*) : URP 17.3 (Unity 6000.3) au minimum. Avant, ils ne compilaient pas ; le sprite est maintenant dessiné normalement, sans l'effet.

### Ajouté
- `UIPanelTransition` à côté d'un `CanvasHelper` : le `Show()` / `Hide()` d'un écran `UI_Base` joue la transition, disparition comprise.
- `UIClipReveal` : volet qui s'ouvre et se ferme en se découvrant.
- `UIFlyService` + `UIFlyTarget` : icônes qui volent vers le HUD, avec cinq presets `Fly_*`.
- `UIRevealSequence` : étoiles ou médailles révélées une à une, avec les presets `Reveal_*`.
- `UICountUpText` : compteur qui défile.
- `UIPunchEffect` : choc élastique d'un élément d'interface ou d'un objet du monde.
- `UIDragFeedback` : l'élément tenu grossit et s'incline. `SettleFrom(position)` le fait glisser du point de lâcher jusqu'à sa place, au retour comme à la pose.
- `UIDropFeedback` : case de dépôt qui s'éclaire pour un objet compatible, grossit au survol, rebondit si c'est accepté et tremble si c'est refusé.
- `AttentionWiggle` : petit rappel périodique pour attirer l'œil. `IdleCameraDrift` : légère dérive de la caméra au repos.
- `HitStop` : arrêt sur impact, seul à piloter `Time.timeScale`, avec fusion des appels et durée plafonnée.
- `SpriteFlash` + shader `MyUnityPackage/2D/Sprite Flash` (URP 17.3) : flash d'impact par matériau partagé, désactivable par le joueur.
- `CameraShake` (module compilé avec Cinemachine 3 ou plus) : secousse par Impulse, intensité réglable par le joueur.
- `UIGlow` + shader `MyUnityPackage/UI/Glow` : cadre lumineux, halo, rayons, anneau, volutes et aiguilles dessinés sans texture. Un matériau partagé, aucune reconstruction du Canvas au repos.
- `UIShine` + shader `MyUnityPackage/UI/Shine` : reflet qui balaie une `Image`, sprites découpés compris.
- `UIRaritySO` + `UIRarityFrame` : un niveau de rareté par asset, appliqué au cadre, aux étincelles et aux éléments teintés d'une carte.
- `UIRewardBurst` : célébration composée dans l'inspecteur (lumières et particules sur une même durée), recolorée par une seule couleur.
- `UIParticleBurst` : confettis, étoiles et feux d'artifice en `Image` réutilisées. Profils en boucle avec `StopLoops()`, `Tint`, `Play On Enable`, formes `RectEdge` et `RectArea`, orientation selon le mouvement, apparition progressive, matériau (`M_UIGlow` = particules de lumière).
- `UITextReveal` + `UITextRevealProfileSO` : apparition d'un texte TextMeshPro par lettre ou par mot (machine à écrire, fondu, montée, pop, vague), avec `Show`, `ShowAsync` et `Skip`. Six presets `Text_*`.
- `EffectSequenceSO` : case `Ignore Time Scale`, pour que les délais avancent en pause.
- Samples : panneaux, particules, volet, récompenses sur le thème d'un jardin de nuit, démonstration des interactions, avec prefabs et presets. Ils demandent l'Input System.
- Doc : transitions, retours d'interface, texte, glisser-déposer, impacts, récompenses, et arrêt ou remplacement d'un effet dans `Docs/Effects.md`.
- 140 tests EditMode, et un `CLAUDE.md` pour le package.

### Modifié
- `UITween` et les particules en temps non mis à l'échelle : une image lente retarde l'animation au lieu de la faire sauter (0,05 s au plus par image).
- `UICountUpText` : `CountTo` et `SetValue` remplacent le décompte en cours. Avant, les deux écrivaient le texte à tour de rôle.
- Defines `DOTWEEN` et `MM_FEEL` : posés sur toutes les plateformes, plus seulement sur celle qui est active.

### Corrigé

Panneaux et textes
- `UIPanelTransition`, `UIClipReveal` : un `Show()` demandé par le code qui attendait un `Hide()` remplacé ne laisse plus le panneau affiché mais non cliquable, ou à moitié ouvert.
- `UIPanelTransition` : un panneau déplacé par un layout ou un `SafeAreaFitter` pendant son ouverture n'est plus ramené à son ancienne place. La position de repos est relue avant chaque transition.
- `UIPanelTransition` : la cascade prend en compte les enfants ajoutés après l'`Awake`. Sans cascade, l'échelle donnée aux enfants par le jeu n'est plus écrasée.
- `UIPanelTransition`, `UIClipReveal` : un `Show()` demandé avant leur `Awake` est animé.
- `UIPanelTransition` : l'exception d'un abonné à `Shown` ou `Hidden` arrive dans la Console.
- `UIClipReveal` : la bande laissée visible à l'état fermé disparaissait avec certaines origines.
- `UITextReveal` : un texte changé juste après `Show` gardait la durée de l'ancien. Un texte plus court laissait des lettres ou des sprites du précédent. `Show()` appelé pendant l'activation d'un parent était ignoré.
- `UICountUpText` : utilisable avant son `Awake`, et les grands nombres sont exacts.
- `UIRevealSequence` : `ShowImmediate` demandé avant l'activation est conservé, et les étincelles ne poussent plus les emplacements d'un `LayoutGroup`.

Récompenses et vol
- `UIFlyService` : cible détruite pendant le vol, service utilisé avant son `Awake`, cible conservée d'une scène à l'autre et canvas *World Space* sans caméra sont gérés. Les trajets `Spiral` et `FloatWobble` partent bien du point de départ.
- `UIParticleBurst` : la gerbe partait au mauvais endroit depuis un canvas en mode *Camera*. Annuler un feu d'artifice pendant la montée de la fusée ne laisse plus celle-ci affichée.
- `UIRewardBurst.Stop` arrête aussi les particules en boucle, qui s'accumulaient à chaque `Play`.
- `UIShine` : visible même si son Canvas était désactivé à la création, et découpé par un `Mask`.

Interactions, ambiance et gameplay
- `UIButtonClickEffect`, `UIFlyTarget`, `UICountUpText`, `AttentionWiggle` : un objet activé à l'échelle 0, ou en pleine apparition, n'est plus ramené à cette échelle.
- Ces composants et `UIPunchEffect` posés sur le même objet partagent son échelle de repos : un `UIPunchEffect` lancé par le clic d'un bouton ne le laisse plus agrandi.
- `AttentionWiggle`, `AmbientFloat`, `AmbientOscillate` : l'objet n'est plus ramené là où il était à son activation, s'il a été placé ensuite par un layout ou par le jeu.
- `UIDragFeedback` : l'inclinaison restait après le lâcher, une rotation donnée par le jeu était perdue, et reprendre un objet pendant son retour le faisait grossir un peu plus à chaque fois.
- `UIDropFeedback` : une case déclarée compatible pendant qu'elle était inactive s'éclaire à l'activation.
- `UIPatchReveal` : l'effacement était figé, et la copie d'un objet déjà révélé ne pouvait plus être révélée.
- `AttentionWiggle` fonctionne quand le jeu est en pause.
- `IdleCameraDrift` : ne perturbe plus un suivi de caméra et ne saute plus à la mise en pause. `ParallaxLayer` lit la caméra après son suivi.
- `HitStop` : une mise en pause pendant l'arrêt sur impact n'est plus annulée à sa fin.
- `SpriteFlash` : un matériau changé par le jeu pendant le flash est conservé, lire `renderer.material` pendant le flash ne laisse plus le sprite blanc, et deux `SpriteFlash` sur les mêmes sprites ne laissent plus l'ennemi blanc.
- `OcclusionFader` : la couleur donnée par le jeu au décor est conservée. `CameraShake.Play()` fonctionne avant son `Awake`.
- `Sprite Occlusion Reveal` : le shader ne compilait pas quand le package était copié dans `Assets`.

Presets d'effets
- Un fondu d'ouverture lancé pendant un fondu de fermeture gagne toujours. Avant, le dernier à finir décidait.
- Punch, Shake et From rejoués ou interrompus ne déforment plus l'objet pour toujours.
- `FadeEffectSO` interrompu rend le `CanvasGroup` cliquable, et un clignotement qui finit opaque aussi.
- Un jeton déjà annulé ne joue plus l'effet. `DOKill` dans le `catch` d'une annulation ne bloque plus les autres tweens du jeu.
- `Tween.ToAwaitable` garde le `OnKill` posé par le jeu. `Play` se termine aussi quand `AutoKill` ou `AutoPlay` est coupé dans les réglages de DOTween.
- `AnimationEffectSO` : un clip en boucle s'arrête, et un seul `AnimatorOverrideController` est créé par preset.
- `EffectSequenceSO` : une boucle indirecte entre séquences bloquait l'Éditeur. Une cible détruite n'est plus une erreur.
- `VisualEffectService` : répond avant son `Awake`. `AwaitableUtility.WhenAll` : une annulation ne cache plus une vraie erreur.

Modules optionnels
- FEEL 5 est détecté : `FeelEffect` n'y était jamais compilé.
- `FeelEffect` : annuler le jeton arrête le `MMF_Player`, et l'attente se termine si son objet est désactivé.
- Supprimer DOTween ou FEEL retire leur define : avant, le projet restait en erreur de compilation.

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
