# UnityPackage-VisualEffect
Unified visual effects library for Unity (UI, 2D, 3D): scale, rotate, move, fade, shake,
scrolling backgrounds, parallax, UI patch reveal... Effects are reusable `ScriptableObject` presets with an
awaitable API (`Awaitable`, Unity 6), playable by code, by id through a service, or from
the inspector without code. See [Docs/Effects.md](Docs/Effects.md).

## ⚙️ Requirements
- **Unity 6000.0+**
- **[DOTween](http://dotween.demigiant.com/) (free)** — optional. When present, the `DOTWEEN` define is added
  automatically and the tween presets (Fade, Scale, Rotate, Move, Shake) become available.
- **[UnityPackage-Toolkit](https://github.com/AlexandreFlanquart)** — required (ServiceLocator, MUPLogger).
- **[FEEL](https://feel.moremountains.com/)** — optional. When present, the `MM_FEEL` define is added
  automatically and the `FeelEffect` adapter exposes any `MMF_Player` as a package effect.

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
   https://github.com/name/package.git
4. Click **"Add"**, and Unity will download and install the package.

### 🔹 3. Install a Specific Version (Optional)
If you want to install a specific release, **append the tag** at the end of the URL: <br>
https://github.com/name/package.git#v1.0.0

This ensures you get the exact version you need.

### 🔹 4. That's it! ✅
Your package is now installed and ready to use in your Unity project. 🎮🚀

<br>

## 🛠️ Troubleshouting
If there is an issue, report it to a dev.
