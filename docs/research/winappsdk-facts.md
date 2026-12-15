# WinUI 3 / Windows App SDK — Verified Facts (for a self-contained, unpackaged, .NET 10 app)

Researched: 2026-12-11 (session time). Scope: OFFICIAL Microsoft sources only
(`learn.microsoft.com`, `dotnet.microsoft.com`, `github.com/microsoft/*`, NuGet package metadata).
Local environment facts were **given** to this task and are not re-verified here except where a
local check was needed to resolve a documentation ambiguity (marked "Verified locally").

## How to read this document

- **Confidence** is one of:
  - **Documented** — the statement is on an official page, quoted below.
  - **Inferred** — follows from documented statements plus a documented mechanism, or from a
    Microsoft-owned sample/repo (not normative docs), or from a local build experiment.
  - **Unknown** — no official statement found; explicitly flagged rather than guessed.
- **App-implication** says what this means for building our app.
- Pages that could not be fetched are listed in [Appendix A](#appendix-a--pages-that-failed-to-fetch).

---

## 1. Windows App SDK 2.7 release status

### Answer

- `2.7.2` **is a STABLE release**, not preview and not experimental. It is the **latest stable**
  release as of 2026-12-11.
- Exact channel/version names on the release-channels page:
  - **Stable**: `2.7.2`, released **12/08/2026**. → this is our target.
  - **Preview**: `2.0 Preview2 (2.0.0-preview2)`, released 03/31/2026. (The Preview channel is
    *behind* Stable right now; it is not a newer 2.7 preview.)
  - **Experimental**: `2.7 Experimental (2.7.1-experimental)`, released 12/01/2026.
- 2.7.2 is a servicing update on top of `2.7.0` (released **11/17/2026**); it updates only the
  Windows ML dependency (2.5.103) and adds the WebGPU execution provider by default. It adds no
  WinUI/windowing APIs over 2.7.0.
- Lifecycle table row "2.0" (the 2.x family): original release 04/29/2026, latest patch **2.7.2**,
  patch date 12/08/2026, support level **Current**, **end of servicing 04/29/2027**.
- Independent corroboration that 2.7.2 is not a prerelease: the GitHub release object for tag
  `v2.7.2` has `"prerelease": false` (while `v2.7.1-exp` has `"prerelease": true`).
- **Is there a newer stable?** No. 2.7.2 is the newest entry on both the release-channels table and
  the downloads page (downloads list stops at 2.7.2 → 2.7.0 → 2.6.5 …).
- NuGet `Microsoft.WindowsAppSDK 2.7.2` is a metapackage depending on `2.7.2` of Base,
  Foundation, InteractiveExperiences, WinUI, DWrite, Widgets, AI, ML, Search, Runtime
  (verified from the package's `.nuspec`).

### Source URLs

- https://learn.microsoft.com/en-us/windows/apps/windows-app-sdk/release-channels
- https://learn.microsoft.com/en-us/windows/apps/windows-app-sdk/release-notes/windows-app-sdk-2-0?pivots=stable
- https://learn.microsoft.com/en-us/windows/apps/windows-app-sdk/downloads
- https://github.com/microsoft/WindowsAppSDK/releases/tag/v2.7.2 (API: `api.github.com/repos/microsoft/WindowsAppSDK/releases`)
- https://api.nuget.org/v3-flatcontainer/microsoft.windowsappsdk/2.7.2/microsoft.windowsappsdk.nuspec

### Quote

> | **✅** | **Stable** | Production-ready channel intended for apps in market. Includes only stable,
> supported APIs suitable for long-term use. | Major releases no more than every six months _(plus
> minor/patch servicing updates as needed)_ | Yes | **2.7.2** <br>Released: 12/08/2026 |

> ## Version 2.7.2
> Released: **December 8, 2026**
> Updated Windows ML
> > The Windows ML dependency has been updated to version 2.5.103. **ExecutionProviderCatalog.FindAllProviders**
> > now returns the WebGPU execution provider by default…

> | 2.0 | 04/29/2026 | 2.7.2 | 12/08/2026 | Current | 04/29/2027 |

### Confidence

**Documented.**

### App-implication

Pin `<PackageReference Include="Microsoft.WindowsAppSDK" Version="2.7.2" />`. Do not use
`-experimental`/`-preview` feeds. Note the family's end of servicing (2027-04-29) is *earlier*
than .NET 10's (2028-11-14), so a WinAppSDK upgrade will be needed within ~18 months of shipping.

---

## 2. Minimum supported Windows version (and "runs" vs "supported")

### Answer

Two different numbers, and the distinction matters:

1. **Technically runs:** Windows 10 version 1809 (build **17763**) is the floor. This is the
   `TargetPlatformMinVersion` / `SupportedOSPlatformVersion` to use for broad reach.
2. **Officially supported by Microsoft:** only Windows releases *still in support*. The WinAppSDK
   support matrix for 2.x lists Windows 11 26H2 / 25H2 / 24H2 / 23H2 / 22H2 / 21H2 and
   Windows 10 23H2 / 22H2 / 21H2 / 1809 — **but** that list is about API/OS compatibility, and the
   report explicitly conditions Microsoft support on the OS itself still being serviced.

**As of December 2026**, the practical support picture:

| OS | Status (Dec 2026) | Source |
| --- | --- | --- |
| Windows 10 Home/Pro (22H2 = final) | **End of support 2025-10-14** — unsupported | Windows 10 Home and Pro lifecycle |
| Windows 10 Enterprise/Education 21H2 | GA ending 2024-06-11; LTSC mainstream 2027-01-12 | WinAppSDK support page table |
| Windows 10 1809 | GA **past**; only LTSC Extended → 2029-01-09 | WinAppSDK support page table |
| Windows 11 24H2 | GA Home/Pro **End of updates** (2026-12); Enterprise 2027-10-12; LTSC 2029/2034 | Windows 11 release information |
| Windows 11 25H2 | supported to 2027-10-12 (Home/Pro), 2028-10-10 (Ent) | Windows 11 release information |
| Windows 11 26H2 | supported to 2028-10-10 (Home/Pro), 2029-10-09 (Ent) | Windows 11 release information |

So: **"technically runs on 17763+" ≠ "Microsoft supports it there".** Windows 10 (including 1809)
is *out of support* for consumer/Pro editions; 1809 survives only as LTSC/Server 2019. If we ship
to Windows 10 at all, we are shipping to an unsupported OS from Microsoft's servicing standpoint
even though WinUI 3 will launch (WinAppSDK keeps back-compat down to 17763).

Note also: this research machine reports OS build **10.0.26300** (Windows 11 26H2 family), which is
fully supported — the local success of the probe says nothing about Windows 10.

### Source URLs

- https://learn.microsoft.com/en-us/windows/apps/windows-app-sdk/support
- https://learn.microsoft.com/en-us/windows/apps/winui/winui3/
- https://learn.microsoft.com/en-us/windows/apps/get-started/versioning-overview
- https://learn.microsoft.com/en-us/lifecycle/products/windows-10-home-and-pro
- https://learn.microsoft.com/en-us/windows/release-health/windows11-release-information

### Quote

> ## Microsoft support for the Windows App SDK
> The Windows App SDK is governed by the [Microsoft Modern Lifecycle](…).
> Although the Windows App SDK is currently backward compatible to Windows 10 version 1809, the
> Windows App SDK is supported by Microsoft only on the [Windows releases still in support](…).
> Support is conditional on using the latest Windows App SDK patch update and a supported operating
> system.

> WinUI … enables you to create modern, polished, and responsive desktop experiences that run on
> Windows 10, version 1809 (build 17763) and later, including Windows 11.

> Windows 10 will reach end of support on October 14, 2025. The current version, 22H2, will be the
> final version of Windows 10 …

> | Win10 1809 | 17763 | Past | Past | Past | 2029-01-09 | 2029-01-09 |

### Confidence

**Documented** (both the 17763 floor and the "supported only on supported Windows" statement).
The cross-table synthesis (which exact OS is unsupported in Dec 2026) is **Documented** from the
lifecycle pages, but note the WinAppSDK support table is itself slightly stale (it lists Win10 22H2
while the Windows lifecycle page says Win10 is fully out of support).

### App-implication

Keep `TargetPlatformMinVersion=10.0.17763.0` so the app *runs* on old machines, but document that
Windows 10 is out of Microsoft support and untested by us. Every Win11-only feature (Mica, rounded
corners, modern caption buttons) must degrade gracefully on Win10.

---

## 3. .NET version requirement — is .NET 10 supported?

### Answer

- **WinAppSDK's documented requirement is ".NET 6 or later"**, and the NuGet `build` targets
  enforce it: the `WindowsAppSDKVerifyCsWinRtVersions` target errors out unless
  `TargetFrameworkVersion >= 6.0`. There is **no upper bound** documented anywhere, and no explicit
  "…and .NET 10" statement on any page I could reach.
- So `.NET 10` is supported **by construction of that "or later" clause**, not by a dedicated
  statement. I found no official page that names .NET 10 as a tested WinAppSDK configuration.
- The NuGet package's `lib` folder ships a **`net6.0-windows10.0.17763.0`** asset; `net10.0-windows*`
  consumes it via TFM compatibility. (Verified locally from the restored
  `microsoft.windowsappsdk.winui/2.7.2/lib` layout.)
- **Verified locally (not documentation):** the probe project
  `TargetFramework=net10.0-windows10.0.19041.0` + `Microsoft.WindowsAppSDK 2.7.2` builds with
  0 warnings / 0 errors and the .exe launches. That is empirical confirmation on this machine only.
- **.NET 10 is LTS**, released 2025-11-11, **supported until 2028-11-14** (three years).
- The .NET release index confirms `10.0` `"release-type": "lts"`, `"support-phase": "active"`,
  `"eol-date": "2028-11-14"`; latest release 10.0.16 (2026-12-08).

**Bottom line:** not "unsupported by WinAppSDK 2.7" — the docs say ".NET 6 or later". But treat
".NET 10 + WinAppSDK 2.7.2" as *supported-by-policy, verified-by-experiment*, not as a
specifically documented-and-tested combination.

### Source URLs

- https://learn.microsoft.com/en-us/windows/apps/windows-app-sdk/deploy-unpackaged-apps (Prerequisites)
- https://dotnet.microsoft.com/platform/support/policy/dotnet-core
- https://github.com/dotnet/core/blob/main/release-notes/10.0/README.md
- https://github.com/dotnet/core/blob/main/release-notes/releases-index.json
- Local: `~/.nuget/packages/microsoft.windowsappsdk.base/2.7.2/build/Microsoft.WindowsAppSDK.Base.targets`

### Quote

> ### Prerequisites
> -   [Download the latest installer & MSIX packages](downloads).
> -   The Visual C++ Redistributable is a requirement. …
> -   **C#**. .NET 6 or later is required. For more info, see [.NET Downloads](https://dotnet.microsoft.com/download/dotnet/).

> .NET 10 is a [Long Term Support (LTS)](../../release-policies.md) release and will be supported on
> [multiple operating systems](supported-os.md) for three years from November 11, 2025 to
> November 14, 2028.

> &lt;Error Condition="'$(_TargetFrameworkCompatible)'!='True'"
>     Text="This version of the Windows App SDK requires .NET $(_TargetFrameworkRequired).
>     Please update your TargetFramework to specify net$(_TargetFrameworkRequired) or later." /&gt;
>   (with `&lt;_TargetFrameworkRequired&gt;6.0&lt;/_TargetFrameworkRequired&gt;` — CHECKED FROM THE INSTALLED
>   NuGet TARGETS ON THIS MACHINE, not from a Learn page)

### Confidence

**Documented** for "C# .NET 6 or later", the LTS dates, and the `>= 6.0` build check.
**Inferred** (high confidence) that .NET 10 therefore works — plus **Verified locally** by the
working probe build.

### App-implication

`net10.0-windows10.0.19041.0` is acceptable. Do not use `net10.0-windows` (no platform version) —
the WinAppSDK targets *require* a target OS version in the TFM and emit a specific error telling you
so. .NET 10 LTS outlives WinAppSDK 2.x servicing, so only the WinAppSDK side needs planned upkeep.

---

## 4. Unpackaged + self-contained deployment

### Answer — the exact property set

For **self-contained, unpackaged** WinUI 3 (this is what the probe uses and it builds cleanly):

```xml
<PropertyGroup>
  <OutputType>WinExe</OutputType>
  <TargetFramework>net10.0-windows10.0.19041.0</TargetFramework>
  <TargetPlatformMinVersion>10.0.17763.0</TargetPlatformMinVersion>
  <UseWinUI>true</UseWinUI>
  <WindowsPackageType>None</WindowsPackageType>
  <WindowsAppSDKSelfContained>true</WindowsAppSDKSelfContained>
  <SelfContained>true</SelfContained>
  <Platforms>x64</Platforms>
  <RuntimeIdentifiers>win-x64</RuntimeIdentifiers>
  <!-- only needed for PublishSingleFile: -->
  <!-- <EnableMsixTooling>true</EnableMsixTooling> -->
  <!-- <IncludeAllContentForSelfExtract>true</IncludeAllContentForSelfExtract> -->
  <!-- <PublishSingleFile>true</PublishSingleFile> -->
</PropertyGroup>
```

Property-by-property status:

| Property | Required? | Documented evidence |
| --- | --- | --- |
| `WindowsPackageType=None` | **Yes**, marks the app unpackaged; also disables package-identity features and enables the Bootstrapper auto-initializer *only* in framework-dependent mode | unpackage-winui-app, project-properties |
| `WindowsAppSDKSelfContained=true` | **Yes** — copies Framework binaries app-local; removes the Framework MSIX dependency and Bootstrapper need | deploy-self-contained-apps |
| `SelfContained=true` (or `--self-contained`) | **Yes** for .NET to be fully self-contained: "NET apps need to be published as self-contained as well to be fully self-contained" | deploy-self-contained-apps |
| `RuntimeIdentifier`/`RuntimeIdentifiers` (`win-x64`) and/or `Platforms=x64` | **Effectively yes.** AnyCPU **fails**: build error `WindowsAppSDKSelfContained requires a supported Windows architecture.` x64 resolves only from `Platform` or `RuntimeIdentifier`. Also "WinUI doesn't support AnyCPU" in current docs | Microsoft.WindowsAppSDK.SelfContained.targets (installed NuGet, local), tutorial-unpackaged-deployment |
| `EnableMsixTooling` | **No** for plain unpackaged self-contained. `false` built fine in the probe (the single-project-MSIX import is gated on `'$(EnableMsixTooling)'=='true'`). **Required (=true) only when `PublishSingleFile=true`** | base targets import condition (local); unpackage-winui-app "Single-file EXE" |
| `IncludeAllContentForSelfExtract=true` | Only for `PublishSingleFile` (build **errors** if missing) | unpackage-winui-app; SingleFile.targets |

**Bootstrapper:** for **self-contained** unpackaged apps, "these app-local Framework binaries don't
require a Framework MSIX dependency or Bootstrapper initialization". The Bootstrapper
(`Microsoft.WindowsAppRuntime.Bootstrap.dll` / `…Bootstrap.Net.dll`) matters only for the
*framework-dependent* unpackaged case, where `<WindowsPackageType>None</WindowsPackageType>` turns on
the auto-initializer. Both DLLs are nevertheless present in our self-contained output (they are
copied, not needed).

### Answer — `PublishSingleFile` (correcting the premise)

**The docs say `PublishSingleFile` IS supported** — for exactly our configuration — since Windows App
SDK 1.5:

> "Unpackaged, self-contained WinUI 3 apps support `PublishSingleFile` (Windows App SDK 1.5 and
> later). This produces a single distributable EXE; dependencies are extracted to a temp directory
> at first launch. … Framework-dependent apps and packaged apps do not support `PublishSingleFile`."

Required properties: `WindowsPackageType=None`, `WindowsAppSDKSelfContained=true`,
`SelfContained=true`, `EnableMsixTooling=true`, `IncludeAllContentForSelfExtract=true`,
`PublishSingleFile=true`. The validation target `WindowsAppSDKSingleFileVerifyConfiguration` emits
**errors** if `EnableMsixTooling`, `WindowsPackageType=None`, or `IncludeAllContentForSelfExtract`
are missing, and **warnings** if `WindowsAppSDKSelfContained` or `SelfContained` are absent.

**But there is a documented contradiction** — the self-contained deployment article says the
opposite:

> "Note that `dotnet publish` bundles managed assemblies but **cannot produce a single-file EXE**
> for WinUI 3 apps — the native Windows App SDK runtime dependencies must remain as separate files."

Resolution (this is the honest reading): "single-file" here means *one distributable file that
self-extracts*, **not** a single self-contained binary. Even with `PublishSingleFile=true`,
`IncludeAllContentForSelfExtract=true` extracts dependencies to a temp directory at first launch;
the doc explicitly says "the app is not a zero-extraction binary". So:

- **"Single-file EXE for distribution" = supported** (with extraction).
- **"Single-file, zero-extraction binary" = not supported** for WinUI 3.

The user prompt's claim ("PublishSingleFile is NOT categorically impossible") is **correct**: the
categorical claim is false, but the practical caveat (extraction, many files at runtime) stands.

Also documented for single-file: if you opt out of `WindowsAppSdkUndockedRegFreeWinRTInitialize`,
you must set `MICROSOFT_WINDOWSAPPRUNTIME_BASE_DIRECTORY` to `AppContext.BaseDirectory` before
program entry (`Environment.SetEnvironmentVariable(...)`).

### Answer — what must ship next to the exe

For a self-contained build, "the Windows App SDK dependencies are copied next to the `.exe` in your
build output. You can xcopy-deploy the resulting files, or include them in a custom installer."
Documents also say to deploy the `.winmd` metadata files: "we recommend that you go ahead and deploy
Windows Metadata (.winmd) files … its absence can limit or break functionality."

**Verified locally** on the probe output
(`_probe\MinimalWinUI\bin\x64\Debug\net10.0-windows10.0.19041.0\win-x64`):

- **347 files, ≈229 MB** — that is the real shipping size of a Debug self-contained build.
- Native WinAppSDK payload includes: `Microsoft.ui.xaml.dll`, `Microsoft.UI.Xaml.Controls.dll`,
  `Microsoft.UI.Xaml.Internal.dll`, `Microsoft.UI.Xaml.Phone.dll`,
  `Microsoft.ui.xaml.resources.{common,19h1}.dll`, `Microsoft.UI.dll`, `Microsoft.UI.Input.dll`,
  `Microsoft.UI.Windowing.dll`, `Microsoft.UI.Windowing.Core.dll`,
  `Microsoft.UI.Composition.OSSupport.dll`, `Microsoft.WindowsAppRuntime.dll`, `MRM.dll`,
  `DWriteCore.dll`, `Microsoft.Windows.ApplicationModel.Resources.dll`, `WinUIEdit.dll`,
  `Microsoft.Windows.Widgets.dll`, AI/ML DLLs, `RestartAgent.exe`.
- Managed/interop: `WinRT.Runtime.dll`, `Microsoft.Windows.SDK.NET.dll`, `Microsoft.WinUI.dll`,
  `Microsoft.WindowsAppRuntime.Bootstrap.dll`, `…Bootstrap.Net.dll`,
  `Microsoft.Windows.ApplicationModel.WindowsAppRuntime.Projection.dll`.
- Metadata: `Microsoft.UI.Xaml.winmd`, `Microsoft.Windows.ApplicationModel.WindowsAppRuntime.winmd`.
- Resources: `*.pri` (e.g. `Microsoft.UI.Xaml.Controls.pri`, `Microsoft.WindowsAppRuntime.pri`),
  `App.xbf`, `MainWindow.xbf`, `Microsoft.UI.Xaml\Assets\map.html`.
- Per-locale `*.mui` folders (ar-SA, de-DE, …, ~100 cultures) — `Microsoft.ui.xaml.dll.mui`,
  `Microsoft.UI.Xaml.Phone.dll.mui`. **This is a size lever**: `SatelliteResourceLanguages` can
  prune them (documented MSBuild property).

### Source URLs

- https://learn.microsoft.com/en-us/windows/apps/windows-app-sdk/deploy-unpackaged-apps
- https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/self-contained-deploy/deploy-self-contained-apps
- https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/unpackage-winui-app
- https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/deploy-overview
- https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/project-properties
- https://learn.microsoft.com/en-us/windows/apps/windows-app-sdk/deployment-architecture
- https://learn.microsoft.com/en-us/windows/apps/windows-app-sdk/tutorial-unpackaged-deployment
- Local NuGet targets: `microsoft.windowsappsdk.base/2.7.2/build/Microsoft.WindowsAppSDK.{Base,SelfContained,SingleFile}.targets`

### Quote

> Having set the `WindowsAppSDKSelfContained` property to `true` in your project file, the contents
> of the Windows App SDK Framework package will be extracted to your build output, and deployed as
> part of your application.
> For packaged, packaged-with-external-location, and unpackaged apps, these app-local Framework
> binaries don't require a Framework MSIX dependency or Bootstrapper initialization.

> If your app is packaged with external location or unpackaged, then the Windows App SDK dependencies
> are copied next to the `.exe` in your build output. You can xcopy-deploy the resulting files, or
> include them in a custom installer.

> For a framework-dependent executable, setting `<WindowsPackageType>None</WindowsPackageType>` in
> the project file (`.csproj` or `.vcxproj`) enables the Bootstrapper auto-initializer by default.

> `PublishSingleFile` is **not** supported for packaged apps (MSIX or packaged with external
> location) or for framework-dependent apps. Both conditions — unpackaged **and** self-contained —
> are required.

> **Extraction behavior:** `IncludeAllContentForSelfExtract=true` means dependencies are extracted
> to a temp directory on the user's machine at first launch — the app is not a zero-extraction
> binary.

> [Error, from the installed targets] `WindowsAppSDKSelfContained requires a supported Windows architecture.`

### Confidence

**Documented** for every property, the PublishSingleFile support matrix, and the "copied next to the
exe" statement. The two docs **conflict** on single-file; that conflict is recorded verbatim above.
File inventory and 229 MB figure are **Verified locally**.

### App-implication

- Use `WindowsPackageType=None` + `WindowsAppSDKSelfContained=true` + `SelfContained=true` +
  `Platforms=x64` / `RuntimeIdentifier=win-x64`. Leave `EnableMsixTooling=false` unless we adopt
  `PublishSingleFile`.
- Shipping is **xcopy of ~229 MB / 347 files (Debug)**; expect similar in Release. Budget for that
  in the installer, and consider `SatelliteResourceLanguages` + `PublishTrimmed=false` (trimming is
  documented as a known crash source for WinAppSDK apps — see §Risks).
- Do not promise a single-file binary. If we want one distributable artifact, `PublishSingleFile`
  with extraction is the documented route, and it still extracts to `%TEMP%` on first launch.

---

## 5. Single instancing (unpackaged)

### Answer — namespaces and types (all confirmed)

Namespace **`Microsoft.Windows.AppLifecycle`**:

- `AppInstance.GetCurrent()`, `AppInstance.GetInstances()`
- `AppInstance.FindOrRegisterForKey(string key)` → `AppInstance`; `.IsCurrent`; `.Key`; `.ProcessId`
- `AppInstance.RedirectActivationToAsync(AppActivationArguments args)` (async, **must be awaited**)
- `AppInstance.Activated` event (args: `AppActivationArguments`)
- `AppInstance.GetActivatedEventArgs()` → `AppActivationArguments`
- `AppInstance.UnregisterKey()`
- `AppActivationArguments.Kind` → **`ExtendedActivationKind`** (`Launch`, `File`, `Protocol`,
  `StartupTask` for unpackaged apps)
- `ActivationRegistrationManager.*` (only for registering for the four rich activation kinds)

**Documented recommended pattern for WinUI 3 (C#):**

1. Define `DISABLE_XAML_GENERATED_MAIN` in the `.csproj`
   (`<DefineConstants>$(DefineConstants);DISABLE_XAML_GENERATED_MAIN</DefineConstants>`) so we can own
   `Main`.
2. Write `Program.Main` `[STAThread]`:
   ```csharp
   WinRT.ComWrappersSupport.InitializeComWrappers();
   bool isRedirect = DecideRedirection();
   if (!isRedirect)
   {
       Application.Start((p) =>
       {
           var context = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
           SynchronizationContext.SetSynchronizationContext(context);
           _ = new App();
       });
   }
   ```
3. `DecideRedirection()`: read `AppInstance.GetCurrent().GetActivatedEventArgs()`; call
   `FindOrRegisterForKey("<stable-key>")`; if `IsCurrent` → subscribe `Activated += OnActivated`;
   else → `RedirectActivationTo(args, keyInstance)` and **skip** `Application.Start`.
4. **Redirection must complete before `Application.Start`**, and must not block the STA. The
   documented/sample pattern runs the async redirect on a worker thread and waits with
   `CoWaitForMultipleObjects` (a non-blocking-for-COM wait) on an event created with `CreateEvent`,
   then calls `SetForegroundWindow` on the first instance's main window.
5. `OnActivated(object sender, AppActivationArguments args)` handles subsequent activations (e.g.
   second launch → activate existing window).

### Documented pitfalls

- **STA deadlock:** "For some app types, initialization logic runs on an STA thread, which must not be
  blocked. `AppInstance.RedirectActivationToAsync` … is asynchronous, and the calling app must wait
  for the method to complete, otherwise the redirection will fail. However, waiting on an async call
  will block the STA. In these situations, call `RedirectActivationToAsync` in another thread, and
  set an event when the call completes. Then wait on that event using non-blocking APIs."
- **Redirection is NOT terminal** in WinAppSDK (unlike UWP) — the app must decide to exit itself.
- **Circular redirection** is possible (A→B→C→A); app must guard.
- **Keys are auto-unregistered on process exit**, but races exist → call `UnregisterKey()` before
  exiting to give a chance to redirect elsewhere.
- **`GetInstances()` includes the current instance** and all instances using the API, whether or not
  they registered a key.
- `DISABLE_XAML_GENERATED_MAIN` generated-entry-point access modifier was buggy and fixed in
  WinAppSDK 2.4.0 (GitHub microsoft-ui-xaml#11245) — relevant only if we target older versions.

### Source URLs

- https://learn.microsoft.com/en-us/windows/apps/windows-app-sdk/applifecycle/applifecycle-single-instance
- https://learn.microsoft.com/en-us/windows/apps/windows-app-sdk/applifecycle/applifecycle-instancing
- https://learn.microsoft.com/en-us/windows/apps/windows-app-sdk/applifecycle/applifecycle-rich-activation
- https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.windows.applifecycle.appinstance

### Quote

> We need to check for redirection as early as possible, before creating any windows. To do this, we
> must define the symbol “DISABLE\_XAML\_GENERATED\_MAIN” in the project file.

> **AppInstance.RedirectActivationToAsync** method is asynchronous, and the calling app must wait for
> the method to complete, otherwise the redirection will fail. However, waiting on an async call will
> block the STA. In these situations, call **RedirectActivationToAsync** in another thread, and set an
> event when the call completes. Then wait on that event using non-blocking APIs.

> In the Windows App SDK, redirection is not a terminal operation. This in part reflects the potential
> problems in arbitrarily terminating a Win32 app that may have already allocated some memory …

> Windows App SDK apps taking advantage of this functionality must guard against circular redirection -
> if C redirects to A in the example above, there is a potential infinite activation loop.

### Confidence

**Documented** — API names, the `Main` template, `DISABLE_XAML_GENERATED_MAIN`, and all four pitfalls
are stated on the two applifecycle pages.

### App-implication

Single-instancing costs us the generated `Main`, so `Program.cs` must set up
`ComWrappersSupport.InitializeComWrappers()` + `DispatcherQueueSynchronizationContext` correctly or
the app deadlocks/hangs on second launch. `AppInstance` works in self-contained mode ("App Lifecycle
supports self-contained deployment"), but per-API packaging/OS restrictions still apply — notably
`ActivationRegistrationManager` registrations are manifest-based for packaged apps.

---

## 6. Backdrop / Mica

### Answer

**Recommended in 2.7 (documented as recommended since 1.3):**

- XAML property: **`Window.SystemBackdrop`** (`Microsoft.UI.Xaml.Window.SystemBackdrop`, type
  `Microsoft.UI.Xaml.Media.SystemBackdrop`).
- Built-in backdrops: **`MicaBackdrop`** and **`DesktopAcrylicBackdrop`**, both in namespace
  **`Microsoft.UI.Xaml.Media`**. `MicaBackdrop.Kind` is of type **`MicaKind`**, which lives in
  **`Microsoft.UI.Composition.SystemBackdrops`** (`MicaKind.Base`, `MicaKind.BaseAlt`).

```xml
<Window ...>
  <Window.SystemBackdrop>
    <MicaBackdrop Kind="BaseAlt"/>
  </Window.SystemBackdrop>
</Window>
```
```csharp
SystemBackdrop = new MicaBackdrop { Kind = MicaKind.BaseAlt };
```

**Older / advanced API — still documented, explicitly *not* the primary recommendation:**

- `Microsoft.UI.Composition.SystemBackdrops.MicaController` and `DesktopAcrylicController`
  (implement `ISystemBackdropController`), plus `SystemBackdropConfiguration`.
- Runtime detection: **`MicaController.IsSupported()`** and **`DesktopAcrylicController.IsSupported()`**
  — static, return `true` if the material is supported on the current OS. These are the *only*
  documented runtime support checks; there is **no documented `MicaBackdrop.IsSupported()`**.
  With `Window.SystemBackdrop`, unsupported systems silently fall back:
  "Mica isn't supported on all systems. Where it's not supported, a solid color is used instead of
  the Mica effect."
- `SystemBackdropElement` (in-page backdrop for a region, not the window) requires **WinAppSDK 2.0+**.

**Windows 10 behavior (documented fallback list):** Mica/Mica Alt degrade to a **solid color** when:

- transparency is off in Settings > Personalization > Color,
- Battery Saver is active,
- the app runs on low-end hardware,
- **the app window is deactivated**,
- **the Windows version is below 22000** (i.e. all of Windows 10 and Windows 11 21H2/build 22000 is
  actually allowed; anything below 22000 falls back),
- (also: High Contrast suppresses all materials).

Mica Alt specifically: "available for apps that use Windows App SDK 1.1 or later, while running on
Windows 11 version 22000 or later."

Also documented: "**Don't** apply backdrop material more than once in an application." and
"set the background to *transparent* for all layers where you want to see Mica".

### Source URLs

- https://learn.microsoft.com/en-us/windows/apps/develop/ui/system-backdrops
- https://learn.microsoft.com/en-us/windows/apps/design/style/mica
- https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.window.systembackdrop
- https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.media.micabackdrop
- https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.composition.systembackdrops.micacontroller.issupported
- https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.composition.systembackdrops.desktopacryliccontroller.issupported
- https://github.com/microsoft/WinUI-Gallery/blob/main/WinUIGallery/SampleSupport/SamplePages/SampleSystemBackdropsWindow.xaml.cs (Microsoft sample)

### Quote

> Starting with Windows App SDK 1.3, you can apply material by setting the `Window.SystemBackdrop`
> property to a XAML `SystemBackdrop` as described in the previous section. This is the recommended
> way to apply a material for most apps.

> Mica isn't supported on all systems. Where it's not supported, a solid color is used instead of the
> Mica effect.

> In High Contrast mode, users continue to see the familiar background color of their choosing in
> place of Mica or Mica Alt. In addition, the Mica materials will appear as a solid fallback color
> (`SolidBackgroundFillColorBase` for Mica, `SolidBackgroundFillColorBaseAlt` for Mica Alt) when:
> The user turns off transparency … Battery Saver mode is activated. The app runs on low-end
> hardware. An app window on desktop deactivates. The Windows version is below 22000.

> Mica Alt is available for apps that use Windows App SDK 1.1 or later, while running on Windows 11
> version 22000 or later.

### Confidence

**Documented.**

### App-implication

Use `Window.SystemBackdrop = new MicaBackdrop()` (or `<Window.SystemBackdrop><MicaBackdrop/></Window.SystemBackdrop>`).
Always set a sane opaque fallback color on the root element, because on Windows 10 / RDP / battery
saver / inactive window Mica vanishes. If we need an explicit capability gate
(e.g. to decide Mica vs Acrylic), use `MicaController.IsSupported()` — supported API even though we
don't use the controller. Beware the 2.6.x backdrop regressions with the System Composition Engine
(see Risks).

---

## 7. Title bar customization

### Answer — API surface confirmed

- **`Window.ExtendsContentIntoTitleBar`** (bool, `Microsoft.UI.Xaml.Window`) — hide the system title
  bar and extend content into it. **Must be set in code, not XAML**: "`ExtendsContentIntoTitleBar`
  shows in the XAML IntelliSense for `Window`, but setting it in XAML causes an error."
- **`Window.SetTitleBar(UIElement)`** — designate the drag region / custom title bar element. Passing
  `null` resets to the default `AppWindowTitleBar` drag regions.
- **`AppWindow.TitleBar`** → **`Microsoft.UI.Windowing.AppWindowTitleBar`** with
  `IsCustomizationSupported()`, `ExtendsContentIntoTitleBar`, `PreferredHeightOption`
  (`TitleBarHeightOption.Tall`), `LeftInset`/`RightInset`/`Height`, `IconShowOptions`,
  `ResetToDefault()`, and the color properties: `ForegroundColor`, `BackgroundColor`,
  `ButtonForegroundColor`, `ButtonBackgroundColor`, `ButtonHoverForegroundColor`,
  `ButtonHoverBackgroundColor`, `ButtonPressedForegroundColor`, `ButtonPressedBackgroundColor`,
  `InactiveForegroundColor`, `InactiveBackgroundColor`, `ButtonInactiveForegroundColor`,
  `ButtonInactiveBackgroundColor`.
- Since Windows App SDK **1.4**, the XAML `Window` and `AppWindow` share the same
  `AppWindowTitleBar` object, so `this.AppWindow.TitleBar...` from a `Window` works directly.
- A **`TitleBar` control** (`Microsoft.UI.Xaml.Controls.TitleBar`) was added in WinAppSDK **1.7** and
  "simplifies the process of title bar customization" — it also gained `IsDragRegion` /
  `AutoRefreshDragRegions` / `RecomputeDragRegions()` in 2.1.3.

### Answer — coloring caption buttons on light/dark theme change

Documented facts:

- **Color customization is ignored on Windows 10**: "Important — Color customization is ignored
  when the app runs on Windows 10." and "Note: No effect when app is running on Windows 10 because
  color customization is not supported." (Customization *support* itself returns true on Win10 since
  WinAppSDK 1.2 for the non-color parts.)
- Gate with **`AppWindowTitleBar.IsCustomizationSupported()`**.
- Alpha is ignored except for the four `Button*BackgroundColor` properties, and only when
  `ExtendsContentIntoTitleBar == true`.
- Close button hover/pressed always uses system colors.
- The accent-color note: "If you set any title bar color, we recommend that you explicitly set all
  the colors."
- `AppWindow` uses **physical pixels** for `LeftInset`/`RightInset`; divide by
  `XamlRoot.RasterizationScale` for XAML layout.
- Interaction with custom drag regions uses
  `Microsoft.UI.Input.InputNonClientPointerSource.GetForWindowId(...).SetRegionRects(NonClientRegionKind.Passthrough, rects)`.

**Recommended remedy (Microsoft sample code, not prose docs):** the WinUI Gallery applies a
`TitleBarHelper.ApplySystemThemeToCaptionButtons(window, theme)` on `ActualThemeChanged`, with the
comment:

> "// workaround as AppWindow TitleBar doesn't update caption button colors correctly when changed
> while app is running"

which sets `ButtonForegroundColor`, `ButtonHoverForegroundColor`, `ButtonHoverBackgroundColor` to
theme-appropriate values. Also relevant, and documented, is updating custom title-bar text color in
`Window.Activated` using resources `WindowCaptionForeground` / `WindowCaptionForegroundDisabled`.

### Source URLs

- https://learn.microsoft.com/en-us/windows/apps/develop/title-bar
- https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.windowing.appwindowtitlebar
- https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.windowing.appwindow.seticon
- https://github.com/microsoft/WinUI-Gallery/blob/main/WinUIGallery/Helpers/TitleBarHelper.cs (Microsoft sample)
- https://github.com/microsoft/WinUI-Gallery/blob/main/WinUIGallery/MainWindow.xaml.cs (Microsoft sample)

### Quote

> **Important** — Color customization is ignored when the app runs on Windows 10.

> Caution — `ExtendsContentIntoTitleBar` shows in the XAML IntelliSense for `Window`, but setting it in
> XAML causes an error. Set this property in code instead.

> **Warning** — `AppWindow` uses physical pixels for compatibility with UI frameworks that don't use
> logical coordinates. If you use WPF or WinUI, `RightInset`, `LeftInset`, and the values used to
> calculate regions need to be adjusted if the display scale is not 100%.

> [WinUI Gallery source] // workaround as AppWindow TitleBar doesn't update caption button colors
> correctly when changed while app is running

### Confidence

**Documented** for all APIs, the Windows 10 color limitation, the XAML restriction, and physical
pixel units. **Inferred** (from Microsoft's own sample workaround, not prose docs) that we must
re-apply caption-button colors manually on theme change.

### App-implication

Set `ExtendsContentIntoTitleBar = true` in the `MainWindow` constructor (before first activation, so
the default title bar doesn't flash), `SetTitleBar(<our grid>)`, then recompute passthrough regions on
`SizeChanged`/`Loaded`. On theme change: set `FrameworkElement.RequestedTheme` on the root **and**
re-apply `AppWindow.TitleBar.Button*Color` values. Skip all caption-color work on Windows 10.

---

## 8. Window placement / size persistence

### Answer — APIs and units

**Programmatic position/size** — namespace **`Microsoft.UI.Windowing`**, class `AppWindow`:

| Member | Units | Notes |
| --- | --- | --- |
| `AppWindow.Resize(SizeInt32)` | **physical pixels** | sizes the whole window including border + title bar |
| `AppWindow.ResizeClient(SizeInt32)` | **physical pixels** | sizes the client area |
| `AppWindow.Move(PointInt32)` | **physical pixels**, screen coords | |
| `AppWindow.MoveAndResize(RectInt32)` | **physical pixels** | moves + sizes |
| `AppWindow.MoveAndResize(RectInt32, DisplayArea)` | physical pixels, relative to a `DisplayArea` | clamps into that display |
| `AppWindow.Position` (get) | physical pixels, screen coords | `PointInt32` |
| `AppWindow.Size`, `AppWindow.ClientSize` (get) | physical pixels | |
| `AppWindow.Changed` event | — | check `AppWindowChangedEventArgs.DidPositionChange` / `DidSizeChange` / `DidPresenterChange` |

**Display info** — namespace **`Microsoft.UI.Windowing`**, class `DisplayArea`:
`DisplayArea.GetFromPoint(PointInt32, DisplayAreaFallback)`, `GetFromRect(RectInt32, …)`,
`GetFromWindowId(WindowId, …)`, `GetFromDisplayId(DisplayId)`, `DisplayArea.FindAll()`,
`DisplayArea.Primary`, and properties `WorkArea` (RectInt32, offsets **relative to the display
area**) and `OuterBounds` (RectInt32, offsets in **screen** coordinate space), `IsPrimary`,
`DisplayId`, plus `DisplayArea.CreateWatcher()`.

**Explicit documented statement that AppWindow is physical pixels:**

> "`AppWindow` uses physical pixels for compatibility with UI frameworks that don't use logical
> coordinates. If you use WPF or WinUI, `RightInset`, `LeftInset`, and the values used to calculate
> regions need to be adjusted if the display scale is not 100%."

and the units table: `AppWindow.Resize` = "The whole window, including the border and title bar." /
"**Physical pixels**"; `AppWindow.ResizeClient` = client area / "**Physical pixels**";
`Window.Bounds` = "Logical pixels"; `Window.Width/Height` = "Logical pixels" but **experimental**.

**DIP-sized window APIs are EXPERIMENTAL** (`Window.Width/Height/MinWidth/…`), introduced in
Windows App SDK **2.3 Experimental A**: "The APIs are marked experimental and might change or be
removed in a future release. Don't use them in production apps." **Not usable in 2.7.2 stable.**

**Persistence:** there is no documented stable built-in placement-persistence API in 2.7.2.
`AppWindow.PersistedStateId`, `GetCurrentPlacement()`, `SetCurrentPlacement()`,
`SaveCurrentPlacement()` appear on the 2.7 API index page but the `PersistedStateId` reference page
is served as **`windows-app-sdk-2.0-experimental`** and every member carries
`[Windows.Foundation.Metadata.Experimental]`. The 2.7.x Experimental release notes confirm:
"**Window placement persistence.** The new experimental `Window.PlacementId` property lets WinUI apps
persist and restore window placement across sessions." → **experimental only, not stable 2.7.2.**

So: save/restore is **app-implemented**. Microsoft's own WinUI Gallery implements its own
persistence and says so:

> "// Use a rudimenentary persistence mechanism to save the window size between app launches.
> // In the future we hope to have persistence APIs directly in WinUI/WinAppSDK."

### DPI-change correctness (how to save/restore)

Documented mechanics that make this correct:

1. AppWindow values are **physical pixels** → storing them raw is only valid for the same DPI/monitor.
2. Convert to/from DIPs with `XamlRoot.RasterizationScale` (documented for exactly this purpose in
   the title-bar/physical-pixel warning) — i.e. `dip = px / rasterizationScale`.
3. Or store the **`DisplayArea` + relative offset** using `MoveAndResize(RectInt32, DisplayArea)`,
   which lets the OS place the window inside a valid display even if the old coordinates are now
   off-screen.
4. `DisplayArea.GetFromPoint(point, DisplayAreaFallback.Nearest)` gives a documented "nearest display"
   fallback so a restored position never lands off-screen.

### Source URLs

- https://learn.microsoft.com/en-us/windows/apps/develop/ui/manage-app-windows
- https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.windowing.appwindow
- https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.windowing.displayarea
- https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.windowing.appwindow.persistedstateid
- https://learn.microsoft.com/en-us/windows/apps/windows-app-sdk/release-notes/windows-app-sdk-2-0?pivots=experimental
- https://github.com/microsoft/WinUI-Gallery/blob/main/WinUIGallery/MainWindow.xaml.cs

### Quote

> `AppWindow.Resize(new SizeInt32(1200, 800))` makes the whole window, including its border and title
> bar, 1200 by 800 physical pixels.

> | [AppWindow.Resize](…) | The whole window, including the border and title bar. | Physical pixels |
> | [AppWindow.ResizeClient](…) | The client area. | Physical pixels |

> **Important** — The Window sizing properties in this section are experimental APIs that were
> introduced in Windows App SDK 2.3 Experimental A … Don't use them in production apps.

> [2.7 Experimental release notes] **Window placement persistence.** The new experimental
> `Window.PlacementId` property lets WinUI apps persist and restore window placement across sessions.

### Confidence

**Documented** for every API, unit, and the experimental status. The save/restore *strategy*
(DIP conversion / DisplayArea-relative) is **Inferred** — Microsoft documents the primitives and
shows a size-only manual sample, not a normative recipe.

### App-implication

Implement placement persistence ourselves: listen to `AppWindow.Changed`, debounce, persist
`{DisplayArea DisplayId or monitor device name, RectInt32 in physical px, RasterizationScale}`, and on
restore call `AppWindow.MoveAndResize(rect, DisplayArea.GetFromPoint(...))` — or persist DIPs and
multiply by the current `XamlRoot.RasterizationScale`. Do **not** depend on `PersistedStateId` /
`Window.Width` in 2.7.2 stable.

---

## 9. Theme switching at runtime

### Answer — `Application.RequestedTheme` (confirmed limitation)

Cannot be changed after startup. Documented:

> The theme can only be set when the app is started, not while it's running. Attempting to set
> `RequestedTheme` while the app is running throws an exception (`NotSupportedException` for
> Microsoft .NET code).

The supported runtime approach is `FrameworkElement.RequestedTheme` on the root element:

> You can change the value of the `RequestedTheme` property for any given element at run-time. That's
> in contrast to the `Application.RequestedTheme` property, which throws an exception if you try to
> set it while the app's running.

Also documented: `RequestedTheme` is **ignored in High Contrast**; and "On Windows, setting
RequestedTheme to `ElementTheme.Default` will always result in "Dark" being the theme."

**Application-level alternative that *is* settable at startup**: set
`App.Current.RequestedTheme = ApplicationTheme.Dark/Light` **in `App`'s constructor** (documented
sample), i.e. read the persisted user choice before first window creation.

### Answer — `UISettings`

- **`UISettings.ColorValuesChanged`** — documented as "Occurs when color values have changed." The
  reference page documents only the signature: `TypedEventHandler<UISettings, object>`.
  **The docs do not state which thread it fires on.** (See confidence below.)
- **`UISettings.AnimationsEnabled`** — `bool`, get-only: "Gets whether animations are enabled for the
  user interface." A companion change event `AnimationsEnabledChanged` was added in Windows 10
  version 2004 (10.0.19041). Also `AdvancedEffectsEnabled` (transparency-effects setting) and
  `AdvancedEffectsEnabledChanged` (1703/15063), and `UISettings.GetColorValue(UIColorType)` /
  `UIElementColor(UIElementType)` for reading system colors.
- Because `UISettings` is `MarshalingBehavior(Agile)` and the event is a WinRT typed event, it is
  **not guaranteed to arrive on the XAML UI thread**. Independent corroboration: Microsoft's own
  WinUI Gallery–derived theme-change code comments in the wild say "This call comes off-thread, hence
  we will need to dispatch it to current app's thread"; and microsoft-ui-xaml issue #9372
  ("UISettings.ColorValuesChanged not fired", closed as completed) documents that a plain
  `+= handler` with only a `Debug.WriteLine` can appear to do nothing.

Practical, safe pattern (Inferred): capture `DispatcherQueue.GetForCurrentThread()` on the UI thread,
and inside the `ColorValuesChanged` handler re-read the theme and dispatch any UI mutation via
`dispatcherQueue.TryEnqueue(...)`. Re-evaluate light/dark each time (the event also fires for accent
color changes), and skip the work if the computed theme is unchanged.

An alternative in-app signal is `FrameworkElement.ActualThemeChanged` (used by the WinUI Gallery for
caption buttons) — but the widely-copied WinUI-Gallery theme code notes "cannot use
FrameworkElement.ActualThemeChanged event" for *system* theme changes, which is why `UISettings`
is used for the system-level change.

### Source URLs

- https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.application.requestedtheme
- https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.frameworkelement.requestedtheme
- https://learn.microsoft.com/en-us/uwp/api/windows.ui.viewmanagement.uisettings
- https://learn.microsoft.com/en-us/uwp/api/windows.ui.viewmanagement.uisettings.colorvalueschanged
- https://learn.microsoft.com/en-us/uwp/api/windows.ui.viewmanagement.uisettings.animationsenabled
- https://github.com/microsoft/microsoft-ui-xaml/issues/9372
- https://github.com/microsoft/WinUI-Gallery/blob/main/WinUIGallery/Helpers/ThemeHelper.cs

### Quote

> The theme can only be set when the app is started, not while it's running. Attempting to set
> `RequestedTheme` while the app is running throws an exception (`NotSupportedException` for
> Microsoft .NET code).

> You can change the value of the `RequestedTheme` property for any given element at run-time. That's
> in contrast to the `Application.RequestedTheme` property, which throws an exception if you try to
> set it while the app's running.

> Note — On Windows, setting RequestedTheme to `ElementTheme.Default` will always result in "Dark"
> being the theme.

> [UISettings.AnimationsEnabled] Gets whether animations are enabled for the user interface.

### Confidence

- `Application.RequestedTheme` immutability + `FrameworkElement.RequestedTheme` runtime change:
  **Documented**.
- `AnimationsEnabled` / `AnimationsEnabledChanged` / `AdvancedEffectsEnabled` existence and versions:
  **Documented**.
- **Thread on which `ColorValuesChanged` fires: NOT documented → Inferred** (WinRT agile event +
  Microsoft sample comments + the issue thread). Treat as "assume off-thread, marshal".

### App-implication

Persist the user's theme choice; apply it to the root `FrameworkElement.RequestedTheme` at runtime
(and to `App.RequestedTheme` at next startup). Subscribe to `UISettings.ColorValuesChanged` and
marshal to the UI thread before touching XAML; also re-apply caption-button colors (see §7) and the
backdrop's `SystemBackdropConfiguration.Theme`/HighContrast if we use controllers. Treat
`ElementTheme.Default` as dangerous — on Windows it resolves to Dark, so "follow system" must be
implemented by reading `Application.Current.RequestedTheme` / `UISettings`, not by assigning
`Default`.

---

## 10. Known Folder — Downloads path

### Answer

For an **unpackaged desktop app**, the correct API is:

**`SHGetKnownFolderPath(FOLDERID_Downloads, ...)`** from `Shell32.dll` (`shlobj_core.h`, `OneCore.Lib`),
with:

- `FOLDERID_Downloads` GUID = **`{374DE290-123F-4565-9164-39C4925E467B}`**, Display Name "Downloads",
  Folder Type **PERUSER**, *no CSIDL equivalent* (introduced with Known Folders / Vista).
- Caller must `CoTaskMemFree` the returned `PWSTR`; returned path has **no trailing backslash**.
- Honors redirection by design (it is the Known Folder API; the folder's actual path is whatever the
  user has redirected it to, including to another drive).
- **No package identity required** — it is a plain Win32 shell API with `Minimum supported client:
  Windows Vista [desktop apps only]`.

Rejected/incorrect alternatives:

- **`Windows.Storage.KnownFolders.Downloads` does not exist.** The `KnownFolders` class has *no*
  `Downloads` property (properties are AppCaptures, CameraRoll, DocumentsLibrary, HomeGroup,
  MediaServerDevices, MusicLibrary, Objects3D, PicturesLibrary, Playlists, RecordedCalls,
  RemovableDevices, SavedPictures, VideosLibrary). The reference URL
  `.../windows.storage.knownfolders.downloads` returns **HTTP 404**. There *is*
  `KnownFolders.GetFolderAsync(KnownFolderId.DownloadsFolder)` (Windows 10 2004 / 10.0.19041+), but
  it is a capability-gated WinRT API and requires manifest capabilities — and the docs say the call
  "will fail with access denied" if the app isn't manifested with the required capability. Not usable
  for unpackaged.
- **`Environment.GetFolderPath(Environment.SpecialFolder.*)` has no Downloads member.** The enum's
  documented members stop at CSIDL-era values (no `Downloads`). So there is no .NET BCL equivalent.
- `Windows.Storage.UserDataPaths.GetDefault().Downloads` *does* exist and is documented as returning
  "The full path to the user's Downloads folder", with the class remark "This class contains methods
  and properties that return paths consistent with those that a Desktop app would use." It is a
  viable second choice (no documented package-identity requirement), but it is a WinRT call requiring
  a Windows 10 1709+ (`10.0.16299.0`) API contract, and the docs say nothing about whether it honors
  policy/redirection the way the shell API does. Prefer `SHGetKnownFolderPath`.

### Source URLs

- https://learn.microsoft.com/en-us/windows/win32/api/shlobj_core/nf-shlobj_core-shgetknownfolderpath
- https://learn.microsoft.com/en-us/windows/win32/shell/knownfolderid
- https://learn.microsoft.com/en-us/uwp/api/windows.storage.knownfolders
- https://learn.microsoft.com/en-us/uwp/api/windows.storage.knownfolders.getfolderasync
- https://learn.microsoft.com/en-us/uwp/api/windows.storage.userdatapaths.downloads
- https://learn.microsoft.com/en-us/dotnet/api/system.environment.specialfolder?view=net-10.0

### Quote

> Retrieves the full path of a known folder identified by the folder's [KNOWNFOLDERID](…).

> | **FOLDERID\_Downloads** | GUID {374DE290-123F-4565-9164-39C4925E467B} · Display Name Downloads · Folder Type
> PERUSER · Default Path %USERPROFILE%\\Downloads · CSIDL Equivalent None |

> When this method returns, contains the address of a pointer to a null-terminated Unicode string that
> specifies the path of the known folder. The calling process is responsible for freeing this resource
> once it is no longer needed by calling [CoTaskMemFree](…), whether **SHGetKnownFolderPath** succeeds
> or not. The returned path does not include a trailing backslash.

> [KnownFolders.GetFolderAsync] If the app does not have access because it isn't manifested with the
> required capability, the user denied access from a prompt or the settings page, or a system
> administrator has disabled access, then this call will fail with access denied.

> [UserDataPaths] Returns full paths for common user data folders. User data folders are based on the
> [KNOWNFOLDERID](…) naming pattern. … This class contains methods and properties that return paths
> consistent with those that a Desktop app would use.

### Confidence

**Documented** for `SHGetKnownFolderPath`/`FOLDERID_Downloads`, for the absence of
`KnownFolders.Downloads` (the property list is exhaustive and the URL 404s), for the
capability requirement on `GetFolderAsync`, and for the absence of a `SpecialFolder.Downloads`.
The recommendation "use SHGetKnownFolderPath" is **Inferred** from those facts.

### App-implication

P/Invoke:
```csharp
[DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, PreserveSig = false)]
static extern IntPtr SHGetKnownFolderPath(ref Guid rfid, uint dwFlags, IntPtr hToken, out IntPtr ppszPath);
static readonly Guid FolderIdDownloads = new("374DE290-123F-4565-9164-39C4925E467B");
// ... marshal PtrToStringUni and CoTaskMemFree it in a finally block.
```
`dwFlags = 0`, `hToken = IntPtr.Zero` → current user. Re-resolve on each use (do not cache across
sessions) so redirection changes are picked up.

---

## 11. Win32 interop essentials

### Answer — exact signatures

**Global hot key** (`user32.dll`):
```c
BOOL RegisterHotKey(HWND hWnd, int id, UINT fsModifiers, UINT vk);
BOOL UnregisterHotKey(HWND hWnd, int id);
```
- `hWnd` may be `NULL` → `WM_HOTKEY` goes to the **calling thread's** message queue.
- `fsModifiers`: `MOD_ALT 0x0001`, `MOD_CONTROL 0x0002`, `MOD_SHIFT 0x0004`, `MOD_WIN 0x0008`,
  `MOD_NOREPEAT 0x4000`.
- `id` must be **0x0000–0xBFFF** for applications (0xC000–0xFFFF reserved for shared DLLs).
- Fails if the hot key is already registered → **`ERROR_HOTKEY_ALREADY_REGISTERED` = 1409 (0x581)**.
  (The whole 1300–1699 block is documented on the System Error Codes page; 1409 is listed there.)
  `ERROR_HOTKEY_NOT_REGISTERED` = 1419 (0x58B) applies to `UnregisterHotKey` failures.
- Fails if you "try to associate a hot key with a window created by another thread"; F12 is always
  reserved for the debugger.
- `RegisterHotKey`/`UnregisterHotKey` are **thread-affine**: a hot key registered with `hWnd=NULL`
  must be unregistered by the same thread. (Consequence: register/unregister on the XAML UI thread.)

**Window subclassing** (`comctl32.dll`):
```c
BOOL SetWindowSubclass(HWND hWnd, SUBCLASSPROC pfnSubclass, UINT_PTR uIdSubclass, DWORD_PTR dwRefData);
LRESULT DefSubclassProc(HWND hWnd, UINT uMsg, WPARAM wParam, LPARAM lParam);
```
Also available: `RemoveWindowSubclass`, `GetWindowSubclass`. Subclass is identified by the
**pair (callback address, uIdSubclass)**; only one `DWORD_PTR` of ref data per pair; repeat
`SetWindowSubclass` calls just update ref data (no ref counting).
- **Documented hard limit: "You cannot use the subclassing helper functions to subclass a window
  across threads."**
- `DefSubclassProc` "calls the next handler in a window's subclass chain … You do not need to call the
  default window procedure; this function calls it automatically." Return value is message-specific
  ("This value should be ignored" is the doc's own confusing wording — in practice you must return the
  value from `DefSubclassProc` when you don't handle a message).

**Tray icon** (`shell32.dll`):
```c
BOOL Shell_NotifyIconW(DWORD dwMessage, PNOTIFYICONDATAW lpData);
```
- `dwMessage`: `NIM_ADD 0x0`, `NIM_MODIFY 0x1`, `NIM_DELETE 0x2`, `NIM_SETFOCUS 0x3`,
  `NIM_SETVERSION 0x4`.
- **Version 4 protocol**: set `NOTIFYICONDATAW.uVersion = NOTIFYICON_VERSION_4` and send
  `NIM_SETVERSION` — and it "must be called every time a notification area icon is added (NIM_ADD)".
  With v4, `uCallbackMessage` carries `LOWORD(lParam)` = notification event, `HIWORD(lParam)` = icon
  id, and `GET_X_LPARAM(wParam)` / `GET_Y_LPARAM(wParam)` give the anchor coordinates; keyboard
  selection/activation yields `NIN_SELECT` / `NIN_KEYSELECT` / `WM_CONTEXTMENU` instead of
  `WM_RBUTTONDOWN/UP`.
- `NOTIFYICONDATAW` must have `cbSize` set (`sizeof(NOTIFYICONDATAW)`); icon identified by
  `(hWnd, uID)` or by `guidItem` with `NIF_GUID` (recommended on Win7+; must be set on *every* call
  that uses it).
- Flags: `NIF_MESSAGE 0x1`, `NIF_ICON 0x2`, `NIF_TIP 0x4`, `NIF_STATE 0x8`, `NIF_INFO 0x10`,
  `NIF_GUID 0x20`, `NIF_REALTIME 0x40`, `NIF_SHOWTIP 0x80`.
- Icon sizing guidance: provide both 16×16 and 32×32, and use **`LoadIconMetric`** for correct DPI
  scaling.
- On Windows 10 balloon messages appear as banner notifications that persist in Notification Center;
  on Windows 11 they behave more like the legacy transient behavior.

**HWND from a WinUI 3 `Window`** (`WinRT.Interop`):
```csharp
var hWnd = WinRT.Interop.WindowNative.GetWindowHandle(this); // IntPtr
Microsoft.UI.WindowId id = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(hWnd);
Microsoft.UI.Windowing.AppWindow aw = Microsoft.UI.Windowing.AppWindow.GetFromWindowId(id);
// Alternative (no HWND needed): Window.AppWindow  (WinAppSDK 1.3+)
// From a Page/visual: XamlRoot.ContentIslandEnvironment.AppWindowId
```

### Source URLs

- https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-registerhotkey
- https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-unregisterhotkey
- https://learn.microsoft.com/en-us/windows/win32/debug/system-error-codes--1300-1699-
- https://learn.microsoft.com/en-us/windows/win32/api/commctrl/nf-commctrl-setwindowsubclass
- https://learn.microsoft.com/en-us/windows/win32/api/commctrl/nf-commctrl-defsubclassproc
- https://learn.microsoft.com/en-us/windows/win32/api/shellapi/nf-shellapi-shell_notifyiconw
- https://learn.microsoft.com/en-us/windows/win32/api/shellapi/ns-shellapi-notifyicondataw
- https://learn.microsoft.com/en-us/windows/apps/develop/ui/retrieve-hwnd

### Quote

> **ERROR\_HOTKEY\_ALREADY\_REGISTERED** — 1409 (0x581) — Hot key is already registered.

> This function fails if you try to associate a hot key with a window created by another thread.

> An application must specify an id value in the range 0x0000 through 0xBFFF. A shared DLL must
> specify a value in the range 0xC000 through 0xFFFF …

> **Warning** — You cannot use the subclassing helper functions to subclass a window across threads.

> NIM\_SETVERSION must be called every time a notification area icon is added (NIM\_ADD).

> // MainWindow.xaml.cs
> private async void myButton_Click(object sender, RoutedEventArgs e)
> {
>     // Retrieve the window handle (HWND) of the current WinUI window.
>     var hWnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
> }

### Confidence

**Documented** — signatures, flags, ranges, the 1409 code, the cross-thread subclass warning, the
NIM_SETVERSION/v4 rules, and `WindowNative.GetWindowHandle`. The `DefSubclassProc` "ignore the return
value" phrasing is the doc's own wording and is **known to be misleading in practice (Inferred)**.

### App-implication

- Register hot keys on the UI thread with a windowed `hWnd` (so `WM_HOTKEY` arrives via the window
  message flow we hook), and always handle 1409 as a soft failure (another app owns the combo; offer
  to pick another).
- For subclassing the WinUI window (`WM_GETMINMAXINFO`, `WM_NCHITTEST`, `WM_HOTKEY`, tray callbacks),
  use `SetWindowSubclass` + `DefSubclassProc` on the UI thread only; never cross threads.
- Tray icon: build `NOTIFYICONDATAW` with `cbSize = Marshal.SizeOf<NOTIFYICONDATAW>()`, send
  `NIM_ADD` then `NIM_SETVERSION` with `uVersion = 4`, and `NIM_DELETE` on exit. Use `LoadIconMetric`
  with an embedded icon (see §12) rather than `LoadIcon` for DPI correctness.

---

## 12. App icon

### Answer

Three separate icon surfaces, three separate mechanisms:

1. **EXE file icon (Explorer / taskbar pin / shortcut)** — `<ApplicationIcon>` MSBuild property.
   Documented as "/win32icon": "The `.ico` icon file to pass to the compiler for embedding as a Win32
   icon. The property is equivalent to the `/win32icon` compiler switch."
   **Confirmed working on .NET 10 SDK (local experiment, see below).**
2. **Window/title-bar/taskbar icon at runtime** — `AppWindow.SetIcon(string icoPath)` or
   `AppWindow.SetIcon(IconId)`. `SetIcon(String)` "works only with .ico files" and needs a fully
   qualified path (use `Path.Combine(AppContext.BaseDirectory, "Assets\\MyAppIcon.ico")`); the `.ico`
   must have **Build Action = Content**. `SetIcon(IconId)` takes an `HICON` →
   `Microsoft.UI.Win32Interop.GetIconIdFromIcon(hIcon)`; the documented sample loads the icon with
   `LoadImage(..., IMAGE_ICON, 16, 16, LR_LOADFROMFILE)`.
   2.x adds `AppWindow.SetTaskbarIcon(...)` and `AppWindow.SetTitleBarIcon(...)` (both `IconId` and
   `string` overloads) — these appear on the 2.7 API index.
3. **Tray icon** — `Shell_NotifyIcon` + `NOTIFYICONDATAW.hIcon`; load the icon from the exe's
   resources with `LoadIcon`/`LoadIconMetric`, or from a file with `LoadImage(..., LR_LOADFROMFILE)`.
   `LoadIcon` is documented as "superseded by the LoadImage function (with LR_DEFAULTSIZE and
   LR_SHARED flags set)" and "can only load an icon whose size conforms to the SM_CXICON and
   SM_CYICON system metric values".

**Does `ApplicationIcon` still work with .NET 10 SDK projects?** — **Yes, verified locally.** I built
a `net10.0-windows10.0.19041.0` `WinExe` with `-p:ApplicationIcon=app.ico` using a synthetic 1×1 .ico
whose single BGRA pixel is a `EF BE AD FF` marker. The build succeeded
("Сборка успешно завершена" / Build succeeded) and the marker byte sequence **is present inside the
produced `IconProbe.exe`** (162,816 bytes) — i.e. the icon really is embedded as a Win32 resource.
A negative control (`ApplicationIcon=definitely-missing.ico`) fails the build with
`error CS7064: … Could not find file '…definitely-missing.ico'`, proving the property is wired through
to `csc` rather than silently ignored.

Caveat (documented elsewhere): when **cross-building on a non-Windows host** with
`EnableWindowsTargeting=true`, the output "won't have an icon embedded" — so build on Windows.

**Documented gap:** the docs do not state which **resource ordinal** `/win32icon` produces, so
"load the exe's embedded icon in the tray via `LoadIcon(hInstance, MAKEINTRESOURCE(n))`" has no
documented `n`. Safer tray paths: (a) `LoadImage` from the `.ico` **file** with
`LR_LOADFROMFILE | LR_DEFAULTSIZE | LR_SHARED`, or (b) `LoadIconMetric(hInstance, MAKEINTRESOURCE(...))`
against an `.rc`-defined icon, or (c) reuse `AppWindow.SetIcon`'s `IconId` machinery.

### Source URLs

- https://learn.microsoft.com/en-us/visualstudio/msbuild/common-msbuild-project-properties
- https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/compiler-options/resources
- https://learn.microsoft.com/en-us/dotnet/core/project-sdk/msbuild-props
- https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.windowing.appwindow.seticon
- https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-loadiconw
- Local build experiment (see below)

### Quote

> | ApplicationIcon | .NET | The `.ico` icon file to pass to the compiler for embedding as a Win32
> icon. The property is equivalent to the `/win32icon` compiler switch. |

> The **Win32Icon** option inserts an .ico file in the output file, which gives the output file the
> desired appearance in File Explorer.

> The `SetIcon(String)` method works only with .ico files. … The string you pass to this method is the
> fully qualified path to the .ico file.

> `LoadIcon` loads the icon resource only if it has not been loaded; … **LoadIcon** can only load an
> icon whose size conforms to the **SM\_CXICON** and **SM\_CYICON** system metric values. Use the
> [LoadImage](…) function to load icons of other sizes.

> Note — … when building on a non-Windows platform … the executable is not marked as a Windows
> application (which means that it will always launch a console window) and won't have an icon
> embedded.

### Confidence

**Documented** for `ApplicationIcon`, `AppWindow.SetIcon`, `LoadIcon`, and the non-Windows caveat.
**Verified locally** that `ApplicationIcon` embeds a real icon resource in a .NET 10 SDK `WinExe`
(positive + negative control). **Unknown/undocumented:** the resource ordinal produced by
`/win32icon`, and whether `SetTaskbarIcon`/`SetTitleBarIcon` are present in the 2.7.2 *stable*
surface (they are listed on the 2.7 API index page but I did not verify their contract version).

### App-implication

Set `<ApplicationIcon>Assets\app.ico</ApplicationIcon>` for Explorer/shortcut/pin icon, and call
`AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets\\app.ico"))` after window creation
for the live window/taskbar icon (ship the `.ico` as `Content`, `CopyToOutputDirectory=PreserveNewest`).
For the tray icon, `LoadImage` from that same `.ico` file with `LR_LOADFROMFILE | LR_DEFAULTSIZE |
LR_SHARED` — this avoids the undocumented resource-ordinal problem entirely.

---

## Appendix A — Pages that failed to fetch

Recorded for honesty; each was attempted and failed, so nothing above relies on it.

| URL | Result |
| --- | --- |
| `https://learn.microsoft.com/windows/apps/windows-app-sdk/release-notes/` | **HTTP 404** — no such index page; release notes live at `…/release-notes/windows-app-sdk-2-0?pivots=stable` |
| `https://learn.microsoft.com/windows/apps/windows-app-sdk/deployment-overview` | **HTTP 404** — moved to `…/package-and-deploy/deploy-overview` |
| `https://learn.microsoft.com/windows/apps/windows-app-sdk/project-properties` | **HTTP 404** — moved to `…/package-and-deploy/project-properties` |
| `https://learn.microsoft.com/windows/apps/windows-app-sdk/windowing/system-backdrops` | **HTTP 404** — actual page is `…/develop/ui/system-backdrops` |
| `https://learn.microsoft.com/windows/apps/develop/ui-input/titlebar` | **HTTP 404** — actual page is `…/develop/title-bar` |
| `https://learn.microsoft.com/windows/apps/develop/ui/set-the-theme` | **HTTP 404** — no such page found |
| `https://learn.microsoft.com/uwp/api/windows.storage.knownfolders.downloads` | **HTTP 404** — this member does not exist (which is itself the finding) |
| `https://learn.microsoft.com/windows-app-sdk/use-windows-app-sdk-run-time` | **HTTP 404** — the documented target of many links; subsumed by deployment-architecture + tutorial-unpackaged-deployment (both fetched successfully) |
| `https://learn.microsoft.com/windows/whats-new/end-of-servicing` | **HTTP 404** |
| `https://aka.ms/winappsdk.TFM` | cross-origin redirect not followed by the fetch tool; the same information was obtained from versioning-overview |
| `https://raw.githubusercontent.com/microsoft/WindowsAppSDK-Samples/main/Samples/SelfContainedDeployment/cs-winui-unpackaged/SelfContainedDeployment.csproj` | **HTTP 404** on `main` (sample lives on a release branch) |
| `https://raw.githubusercontent.com/microsoft/WindowsAppSDK-Samples/main/Samples/AppLifecycle/Instancing/…/SingleInstanceApp.cs` | **HTTP 404** |
| `https://api.github.com/search/code?q=…` | **HTTP 401** — GitHub code search needs auth |

`https://dotnet.microsoft.com/platform/support/policy/dotnet-core` returned HTTP 200 but the body was
rendered client-side and truncated to navigation; the authoritative equivalent was used instead
(`dotnet/core` release-notes + `releases-index.json`).

---

## Appendix B — Local environment cross-checks made during this research

These are *observations on this machine*, not documentation. They exist to resolve doc ambiguities.

1. **Windows App Runtime packages ARE installed here**, several versions, which means the probe's
   success does **not** prove a runtime-free machine would work:
   `Microsoft.WindowsAppRuntime.2` at 2.4.0.0, 2.5.1.0, 2.6.4.0, 2.6.5.0, **2.7.0.0, 2.7.2.0
   (x64 and x86)**, plus 1.4–1.8 families and `…CBS.2 2.5.1.100`.
2. **OS build 10.0.26300** → Windows 11 26H2 family. Mica, rounded corners, and caption-button colors
   are all supported *on this machine*; a Windows 10 test is a genuinely different code path.
3. **VC++ runtime present**: `vcruntime140.dll`, `vcruntime140_1.dll`, `msvcp140.dll` exist in
   `System32`; installed VC redist version `v14.52.37029.00`. That satisfies the documented
   "Visual C++ Redistributable is a requirement" for unpackaged apps — *this machine* is fine, a bare
   machine may not be.
4. **Self-contained output size**: 347 files ≈ 229.2 MB for a **Debug** build of a Hello-World-grade
   WinUI app.
5. **`ApplicationIcon` on .NET 10 SDK**: verified to embed the icon into the PE (marker-pixel test,
   positive + negative control). See §12.
6. **Probe csproj** (for reference):
   `OutputType=WinExe`, `TargetFramework=net10.0-windows10.0.19041.0`,
   `TargetPlatformMinVersion=10.0.17763.0`, `UseWinUI=true`, `EnableMsixTooling=false`,
   `WindowsPackageType=None`, `WindowsAppSDKSelfContained=true`, `SelfContained=true`,
   `Platforms=x64`, `RuntimeIdentifiers=win-x64`, `ApplicationManifest=app.manifest`.

---

# RISK LIST

Ordered by severity, for **building and shipping a self-contained, unpackaged WinUI 3 .NET 10 app**.
"Impact" describes what the user/we would see. Severity reflects (probability × blast radius).

### R1 — SEVERE — Target machines without the VC++ Redistributable cannot start the app at all

Unpackaged apps require the VC++ Redistributable ("For unpackaged apps, the Visual C++ Redistributable
is a requirement"). A self-contained .NET + self-contained WinAppSDK build **does not** remove that
dependency, because the WinAppSDK native DLLs link the VC runtime. On a clean Windows install without
the redist, the process dies at load time (missing `vcruntime140*.dll` / `msvcp140.dll`) — typically
before any of our error handling runs.
**Mitigation:** bundle/chain the VC++ redist in the installer; detect + install it; do not assume
"self-contained" means "dependency-free". *Our dev machine has it, so this will not be caught by
local testing.* Doc: deploy-unpackaged-apps / deployment-architecture "Additional requirements".

### R2 — SEVERE — A machine with no Windows App Runtime will only work if self-contained is truly ON

If `WindowsAppSDKSelfContained` is ever dropped (or the build taken from a framework-dependent
pipeline), the app requires the Windows App Runtime MSIX (Framework/Main/Singleton/DDLM) to be
installed. Failure mode is a hard startup failure — often just a silent exit or
"Class not registered" / `E_NOINTERFACE` when the first WinRT activation happens. Note the SDK
*defaults* `WindowsAppSDKSelfContained=true` when `OutputType != Library` **and** no
`Microsoft.WindowsAppSDK.Runtime` reference — a quiet default that can mask a mistaken
framework-dependent configuration. Also note this dev machine has runtimes 2.4.0–2.7.2 installed,
so **a framework-dependent build would appear to work here and fail everywhere else.**
**Mitigation:** assert `WindowsAppSDKSelfContained=true` and `SelfContained=true` in CI; publish to a
clean VM and test. Docs: deploy-self-contained-apps, deployment-architecture, and the installed
`Microsoft.WindowsAppSDK.Base.targets` error text.

### R3 — HIGH — Windows 10 is out of Microsoft support, and Mica/caption-colors silently degrade there

Windows 10 Home/Pro ended support 2025-10-14; WinAppSDK is "supported by Microsoft only on the
Windows releases still in support". Functionally, on Windows 10: Mica becomes a solid color (below
build 22000), and **all** `AppWindowTitleBar` color customization is ignored. The app will still
*run* (17763 floor) but looks wrong and is unsupported.
**Mitigation:** design for a solid-color fallback; gate all title-bar coloring behind
`AppWindowTitleBar.IsCustomizationSupported()` *and* an OS-build check; state Windows 10 as
"best-effort/unsupported" in the README.

### R4 — HIGH — `PublishSingleFile` is a trap if we treat it as "one binary"

Docs simultaneously say it *is* supported (unpackaged + self-contained, WinAppSDK 1.5+) and that
`dotnet publish` "*cannot* produce a single-file EXE for WinUI 3 apps". Reality: it works **only via
extraction** (`IncludeAllContentForSelfExtract=true` → files extracted to `%TEMP%` on first launch;
"the app is not a zero-extraction binary"). Consequences: slower first start, `%TEMP%` disk usage,
AV/AppLocker friction, and a hard requirement that `MICROSOFT_WINDOWSAPPRUNTIME_BASE_DIRECTORY` be set
if `WindowsAppSdkUndockedRegFreeWinRTInitialize` is disabled. Getting the property set slightly wrong
produces **build errors** (missing `EnableMsixTooling`/`WindowsPackageType=None`/
`IncludeAllContentForSelfExtract`) or **warnings** (missing self-contained flags) that are easy to
ignore.
**Mitigation:** prefer a normal folder + installer (WiX/Inno); only adopt `PublishSingleFile` with
the exact documented property set and an explicit first-launch test on a clean VM.

### R5 — HIGH — Shipping size / file count (~229 MB, 347 files) and per-locale `.mui` bloat

"Larger deployments (unpackaged apps only)" is explicitly called out as a self-contained downside.
Our measured Debug output is ~229 MB with ~100 locale folders. If the installer or updater assumes a
small payload (or the zip step drops directories), the app breaks in non-obvious ways (missing
`.mui`, `.pri`, `.xbf`, `.winmd`).
**Mitigation:** treat the **entire output folder** as the deliverable; set `SatelliteResourceLanguages`
to prune locales; verify the published folder with a checksum manifest; test on a clean VM.

### R6 — HIGH — Trimming/AOT will crash WinUI apps

Documented ("If you experience app crashes in release mode, there are some known issues with trimmed
apps in the Windows App SDK. You can disable trimming … `PublishTrimmed=false`") and re-emphasized by
an actual shipped bug class. `PublishAot` additionally requires `CsWinRTAotOptimizerEnabled`
(the package emits a warning otherwise) and is not a documented-supported WinUI configuration.
**Mitigation:** `PublishTrimmed=false`, no Native AOT in v1; if enabling AOT later, budget real
verification time.

### R7 — MEDIUM-HIGH — Single-instancing (`DISABLE_XAML_GENERATED_MAIN`) is all-or-nothing and easy to deadlock

Converting to a custom `Main` removes the generated entry point; if `WinRT.ComWrappersSupport.InitializeComWrappers()`,
the `DispatcherQueueSynchronizationContext`, or the STA-safe redirect wait (`CoWaitForMultipleObjects`)
is wrong, symptoms are: app that never shows a window, second launch that hangs both instances, or a
"silent redirect then exit". Documented traps: must wait for `RedirectActivationToAsync` or redirection
fails; waiting on the STA blocks it; redirection is not terminal; circular redirection possible;
`UnregisterKey()` race on exit.
**Mitigation:** copy the documented pattern verbatim; add an explicit "second launch activates first
window" test; guard against circular redirect with a redirect-count/loop check.

### R8 — MEDIUM-HIGH — Backdrop regressions in 2.6.x and the System Composition Engine

2.6.4 added and 2.6.5 **reverted** a system-backdrop change: "Reverted the system backdrop change
introduced in 2.6.4 to address wrong-thread exceptions. System backdrops for content islands and XAML
windows are not supported when using the System Composition Engine in this release." 2.7.0's
`SystemBackdrops_SwitcherCompatibility` fix addresses "missing system backdrops and crashes when adding
unsupported cross-thread backdrop targets across composition engines." So backdrop behavior is
actively churning across 2.6→2.7.
**Mitigation:** stay on 2.7.2 (not 2.6.x), set the backdrop exactly once on the UI thread (never
cross-thread), keep an opaque fallback background, and smoke-test Mica on Windows 11 + RDP + battery
saver.

### R9 — MEDIUM — Theme switching needs three coordinated updates or the UI goes half-themed

`Application.Current.RequestedTheme` **throws** if set at runtime (`NotSupportedException`), so the
naive "toggle the app theme" implementation crashes. The correct implementation must touch:
root `FrameworkElement.RequestedTheme`, caption-button colors via `AppWindow.TitleBar.Button*Color`
(Microsoft's own sample calls this a "workaround" because they "don't update … correctly when changed
while app is running"), and — if using controllers — `SystemBackdropConfiguration.Theme`. Plus
`ElementTheme.Default` means Dark on Windows, and High Contrast ignores all of it. And
`UISettings.ColorValuesChanged` is not documented as UI-thread, so touching XAML directly from it is a
latent cross-thread exception.
**Mitigation:** one `ApplyTheme(ElementTheme)` helper that does all three, invoked from a
`DispatcherQueue.TryEnqueue`-marshalled handler; never assign `ElementTheme.Default` for "follow
system".

### R10 — MEDIUM — Window placement has no stable persistence API; naive px restore lands off-screen

`PersistedStateId` / `Window.Width` etc. are **experimental** in 2.7.2 (`[Experimental]`, served from
`windows-app-sdk-2.0-experimental`, 2.7.x-experimental release notes only) — using them in stable
risks `NotImplementedException`/API removal. And because `AppWindow` is in **physical pixels**, a
placement saved at 150% scale on a monitor that no longer exists restores to a stale/off-screen
position or a wrong size.
**Mitigation:** hand-rolled persistence; convert via `XamlRoot.RasterizationScale`; restore with
`DisplayArea.GetFromPoint(point, DisplayAreaFallback.Nearest)` + `MoveAndResize(rect, displayArea)` so
the OS clamps into a real display.

### R11 — MEDIUM — Tray icon + hot key lifetime bugs (invisible failures)

`Shell_NotifyIcon(NIM_SETVERSION, v4)` **must** be re-sent on every `NIM_ADD`; a missing/incorrect
`cbSize` makes every call fail silently; a `NIF_GUID` used on one call but not the next makes the icon
"disappear". Hot keys are thread-affine, fail with **1409** when another app owns the combo, and
`MOD_WIN` combos are "reserved for use by the operating system". All of these fail with a boolean
return we can easily ignore.
**Mitigation:** always check `false` returns + `Marshal.GetLastWin32Error()`; treat 1409 as a
user-visible "shortcut in use" state; delete the tray icon in `Closed`/process-exit handler
(`AppWindow.Destroying`, `App.Exit`, and ideally a `CTRL_CLOSE`/`WM_ENDSESSION` path).

### R12 — MEDIUM — Native DLL / asset loss during publish because the app is "just files"

Because the deliverable is "copy this folder", any tooling that filters by extension (zip steps,
`Robocopy /XF`, installer component rules) can drop `.winmd`, `.pri`, `.xbf`, `.mui` or
`runtimes-framework\win-x64\native\*`. The docs explicitly warn that missing `.winmd` metadata
"can limit or break functionality".
**Mitigation:** ship the whole publish directory; add a post-publish file-count/size assertion in CI
(compare against a checked-in manifest); test the *installed* app, not the build output.

### R13 — LOW-MEDIUM — Undocumented `.NET 10 + WinAppSDK 2.7` combination

Documented requirement is only ".NET 6 or later", with no page naming .NET 10 as tested. The build
check enforces `>= 6.0` and the packages ship a `net6.0-windows10.0.17763.0` asset. Our probe works,
but we own any weird interaction (e.g. XAML compiler / CsWinRT behavior with new C# language
features, since `LangVersion=latest` on .NET 10 means C# 14).
**Mitigation:** pin the SDK (`global.json` → `10.0.100`), pin `Microsoft.WindowsAppSDK` to `2.7.2`,
and keep a smoke test that builds + launches; avoid exotic language features in XAML-heavy files.

### R14 — LOW-MEDIUM — WinAppSDK 2.x servicing ends 2027-04-29

The 2.x family reaches end of servicing **2027-04-29** — *before* .NET 10's 2028-11-14. After that
date we'd be running an out-of-support framework ("Your use of out-of-support Windows App SDK versions
may put your applications at risk").
**Mitigation:** plan a WinAppSDK minor/major upgrade cadence; keep the version in one place
(`Directory.Packages.props`/central package management).

### R15 — LOW — Icon surface inconsistencies

Three independent icon mechanisms (`ApplicationIcon`, `AppWindow.SetIcon`, tray `LoadImage`/`LoadIcon`);
`ApplicationIcon` is verified working on .NET 10 locally, but the resource ordinal it produces for
`LoadIcon` is **undocumented**, `SetIcon(String)` needs a fully-qualified path + Build Action=Content,
and building on a non-Windows host silently produces an EXE **without** an embedded icon.
**Mitigation:** `ApplicationIcon` for the exe, `AppWindow.SetIcon(AppContext.BaseDirectory + "\Assets\app.ico")`
for the window, `LoadImage(LR_LOADFROMFILE)` for the tray; build only on Windows.

### R16 — LOW — Folder-redirection edge cases if we hard-code `%USERPROFILE%\Downloads`

`Environment.GetFolderPath(SpecialFolder.*)` has **no** Downloads member, and
`Windows.Storage.KnownFolders` has **no** `Downloads` property; `KnownFolders.GetFolderAsync` requires
manifest capabilities and unit-identity-ish access. Hard-coding the profile path breaks for users who
redirected Downloads to another drive/OneDrive, or on domain profiles.
**Mitigation:** `SHGetKnownFolderPath(FOLDERID_Downloads)` only; re-resolve per use; handle `E_FAIL`
(KF_CATEGORY_VIRTUAL) / `E_INVALIDARG` (folder absent) gracefully.
