# UnityPackage-VisualEffect
Unified visual effects library for Unity (UI, 2D, 3D): scale, rotate, move, fade, shake,
scrolling backgrounds, parallax, UI patch reveal... Effects are reusable `ScriptableObject` presets with an
awaitable API (`Awaitable`, Unity 6), playable by code, by id through a service, or from
the inspector without code. See [Docs/Effects.md](Docs/Effects.md).

## ⚙️ Requirements
- **Unity 6000.0+**
- **[DOTween](http://dotween.demigiant.com/) (free)** — optional. When present, the `DOTWEEN` define is added
  automatically and the tween presets (Fade, Scale, Rotate, Move, Shake) become available.
- **[UnityPackage-Toolkit](https://github.com/AlexandreFlanquart/UnityPackage-Toolkit) 1.0.14+** — required
  (ServiceLocator, MUPLogger, ICanvasTransition). Install it first: Unity does not install it for you.
- **[FEEL](https://feel.moremountains.com/)** — optional, FEEL 5 included. When present, the `MM_FEEL` define is added
  automatically and the `FeelEffect` component plays any `MMF_Player` from code like a package effect.
- **Cinemachine 3+** — optional, for `CameraShake`.
- **URP 17.3+ (Unity 6000.3)** — only for the two 2D shaders, *Sprite Flash* and *Sprite Occlusion Reveal*.
- **Input System** — only for the sample scenes.

<br>

## 📦 How to install in Unity
This guide explains how to install this Unity package using the **Unity Package Manager**.

### 🔹 1. Open the Package Manager
1. In Unity, go to the **top menu**.
2. Click **Window > Package Manager**.
3. The **Package Manager** window will open, showing the list of installed packages.

### 🔹 2. Add the Git Package
1. In the **Package Manager**, click the **➕** button (top left corner).
2. Select **"Add package from git URL..."**.
3. Enter the following Git repository URL: <br>
   https://github.com/AlexandreFlanquart/UnityPackage-VisualEffect.git
4. Click **"Add"**, and Unity will download and install the package.

### 🔹 3. Install a Specific Version (Optional)
If you want to install a specific release, **append the tag** at the end of the URL: <br>
https://github.com/AlexandreFlanquart/UnityPackage-VisualEffect.git#v1.0.1

This ensures you get the exact version you need.

### 🔹 4. That's it! ✅
Your package is now installed and ready to use in your Unity project. 🎮🚀

<br>

## 🛠️ Troubleshooting
- **`MoreMountains` or `DG` not found when opening a cloned project**: the project has the `MM_FEEL` or `DOTWEEN` define
  but not the asset (paid assets are often left out of git). Import the asset, or remove the define in
  **Project Settings > Player > Scripting Define Symbols**. Once the Editor is open, the package does it by itself.
- **`ICanvasTransition` not found**: update the Toolkit to 1.0.14 or newer.
- Anything else: report it to a dev.
