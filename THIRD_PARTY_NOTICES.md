# Third-party notices / Уведомления о сторонних компонентах

This file lists the projects and components that **Yoinks for Windows** builds upon, draws
inspiration from, or ships with. **Yoinks for Windows** is an independent, unofficial project.
It is not affiliated with, endorsed by, sponsored by, or connected to any of the people or
projects listed below.

## 1. Original project — `yoinks` by Pablo Stanley (MIT)

The application's idea, name and user flow ("paste a link → pick a format → yoink") are based on
the open-source terminal app **yoinks** by Pablo Stanley:

- Repository: <https://github.com/pablostanley/yoinks> (npm: `yoinks`, v0.3.1)
- Author: Pablo Stanley
- License: MIT
- Copyright: `Copyright (c) 2026 Pablo Stanley`
- Description: "yoink any video from your terminal — YouTube, X, Instagram, Threads & 1800+ sites,
  powered by yt-dlp". The original project is a Node.js command-line tool; it also fetches or bundles
  yt-dlp/FFmpeg automatically.

**Yoinks for Windows** is a separate, clean-room **graphical (WinUI 3 / C#) re-imagining** of that
idea for Windows. It does **not** contain the original JavaScript/TypeScript source code; only the
concept, the name and the general workflow are shared. The original project's license text is
reproduced below, as required by its MIT license because this work is based on the original's
idea and behaviour:

```
MIT License

Copyright (c) 2026 Pablo Stanley

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## 2. Visual / motion inspiration — DynamicIsland by mihailkotovski

The top-centre "completion pill" notification (a dynamic-island-style pill that drops from the
top of the screen) was inspired by:

- Repository: <https://github.com/mihailkotovski/DynamicIsland>
- Author: mihailkotovski (<https://github.com/mihailkotovski>)
- License: **none declared** — as of 2026-12-15 the repository has no `LICENSE` file and the
  GitHub API reports no license. Therefore **no code, assets or text from that project are
  included or copied** in this repository.

Only the general *idea* of a top-centre, morphing notification island is used. The implementation
here is independent: a separate WinUI 3 window, an original closed-form damped-spring integrator
(`Yoinks.Core/Animation/Spring.cs`), and XAML layouts written for this app. "Dynamic Island" is a
term associated with Apple's iPhone feature and is used here **descriptively only**; Apple Inc. is
not affiliated with this project. If the DynamicIsland author wishes to add a licence and ask for
a specific credit line, that is welcome — please open an issue in this repository.

## 3. Bundled runtime and libraries (shipped inside the installer)

The self-contained build bundles the following Microsoft components next to `Yoinks.exe`. They
are redistributed under their own licences; the text of those licences is installed alongside the
application where required.

| Component | Version | Licence / terms | Role |
|---|---|---|---|
| .NET Runtime and Windows Desktop runtime | 10.0.0 | MIT (Microsoft) | runtime that executes the app |
| Windows App SDK / WinUI 3 (incl. `Microsoft.ui.xaml.dll`, `Microsoft.WinUI.dll`, Windows App SDK runtime DLLs) | 2.7.2 | Microsoft Software License Terms for the Windows App SDK (redistributable binaries, self-contained deployment) | UI framework |
| Microsoft.Extensions.DependencyInjection, Logging, Options and their abstractions | 10.0.6 | MIT (Microsoft) | dependency injection / logging |
| Microsoft.Web.WebView2 SDK runtime files | bundled by Windows App SDK | Microsoft Software License Terms | transitive dependency of Windows App SDK |
| Microsoft.Windows.SDK.NET, Microsoft.Windows.AI.* / DirectML / onnxruntime (Windows App SDK "AI" dependencies) | — | Microsoft Software License Terms / MIT (onnxruntime) | transitive dependencies shipped with the Windows App SDK self-contained runtime |

The Windows App SDK is distributed as "Distributable Code" under its own Microsoft Software
License Terms (`license.txt` in the `Microsoft.WindowsAppSDK` NuGet package). Nothing in this
repository's MIT licence limits Microsoft's terms for those files. The full licence texts for the
Microsoft packages are available from the NuGet packages referenced in the project files and from
<https://www.nuget.org/>. Full texts of the Microsoft terms are also copied next to the installed
app: see `THIRD_PARTY_NOTICES.txt`, `MS-LICENSE-WindowsAppSDK.txt` and `LICENSE-NET.txt` after
installation.

Test-only packages (not shipped in the installer): xUnit 2.9.3, xunit.runner.visualstudio 3.1.4
(Apache-2.0), Microsoft.NET.Test.Sdk 17.14.1 (MIT).

## 4. External tools downloaded or supplied by the user (NOT bundled)

The app is a front-end **for yt-dlp**. It does not bundle these tools in the installer; the app
may download yt-dlp/Deno at the user's request, and the user selects FFmpeg.

| Tool | Licence | How it is used |
|---|---|---|
| [yt-dlp](https://github.com/yt-dlp/yt-dlp) | The Unlicense (public domain) | downloads the media; downloaded by the app on demand or located on PATH |
| [FFmpeg](https://ffmpeg.org/) / ffprobe | LGPL/GPL (depending on build); FFmpeg is a trademark of Fabrice Bellard | merging streams and extracting MP3; **not** redistributed here — the user points the app at their own FFmpeg build |
| [Deno](https://deno.com/) | MIT | optional JavaScript runtime for YouTube support in yt-dlp; downloaded by the app on demand |
| Python (if the user supplies yt-dlp as a Python script) | PSF License | optional, user-provided |

yt-dlp downloads content from third-party services. It is **the user's responsibility** to use
the app only for content they have the right to save and to respect the terms of service and
copyright laws of their jurisdiction. Yoinks for Windows does not host, provide or endorse any
content or bypass any paywall or DRM.

## 5. Fonts and icons

- Fonts: the UI uses **Segoe UI Variable** and **Cascadia Mono** (Windows system fonts, not
  bundled), via font family names.
- Application icon: an original mark (downward arrow in a rounded square) generated by
  `tools/make-icon.ps1` for this project. No third-party icon assets are used.
- Emoji: rendered by the Windows `Segoe UI Emoji` font.
- Design brief: `DESIGN.md` documents the interface in the spirit of an Apple-inspired editorial
  layout; it is a design document only. Apple, iPhone, Dynamic Island and SF Pro are trademarks of
  Apple Inc.; none of their fonts or assets are distributed here.

## 6. What "Yoinks for Windows" itself is licensed under

The **original code and documentation of this Windows application** (everything not listed as a
third-party component above) are released under the **MIT License** — see [`LICENSE`](LICENSE),
`Copyright (c) 2026 VAKESA`.

The installer is built with [Inno Setup](https://jrsoftware.org/isinfo.php) (© Jordan Russell,
license: Inno Setup License); Inno Setup itself is not included in the source tree or redistributed
as a separate component — only the compiled installer produced with it is distributed.

If you are the owner of a project listed here and believe the attribution is inaccurate or want
changes, please open an issue.
