![](https://raw.githubusercontent.com/jfversluis/Plugin.Maui.UITestHelpers/main/nuget.png)
# Plugin.Maui.UITestHelpers

`Plugin.Maui.UITestHelpers` provides a set of helpers to support UI testing your .NET MAUI app with Appium and migration from Xamarin.UITest to Appium. It consists of three packages, see below for more information.

The set of helpers are extracted from the .NET MAUI codebase ([here](https://github.com/dotnet/maui/tree/main/src/TestUtils/src), the folders prefixed UITest) this code can help with writing UI tests with Appium and/or transition your existing Xamarin.UITest tests to Appium.

> [!WARNING]  
> At this time this project is not officially supported and experimental.
> Feel free to let us know your feedback and provide pull requests to make it even better.
> There is no guarantee this will become something more official.

<sub>But if you like what you see and help make it better... It might! </sub>

## Install Plugin

This project consists of four packages. please find the details below. All packages are available on NuGet.

| Package Name | Description | NuGet Package |
|----------|------------|---------------|
| Plugin.Maui.UITestHelpers.Core   | Shared, core types that are used across the different projects | [![NuGet Version](https://img.shields.io/nuget/vpre/Plugin.Maui.UITestHelpers.Core)](https://www.nuget.org/packages/Plugin.Maui.UITestHelpers.Core/1.0.0-preview1) |
| Plugin.Maui.UITestHelpers.Appium | This package contains code specific to UI testing with Appium. It's filled with helpers that will make writing UI tests easier, as well as methods that (mostly) mimic Xamarin.UITest to make transitioning your current UI tests easier | [![NuGet Version](https://img.shields.io/nuget/vpre/Plugin.Maui.UITestHelpers.Appium)](https://www.nuget.org/packages/Plugin.Maui.UITestHelpers.Appium/1.0.0-preview1) |
| Plugin.Maui.UITestHelpers.NUnit | This package contains helpers that will make it easier to write UI tests based on NUnit | [![NuGet Version](https://img.shields.io/nuget/vpre/Plugin.Maui.UITestHelpers.NUnit)](https://www.nuget.org/packages/Plugin.Maui.UITestHelpers.NUnit/1.0.0-preview1) |
| Plugin.Maui.UITestHelpers.Repl | An interactive REPL for your UI tests, like the one in Xamarin.UITest. Explore your running app and try out test code live | [![NuGet Version](https://img.shields.io/nuget/vpre/Plugin.Maui.UITestHelpers.Repl)](https://www.nuget.org/packages/Plugin.Maui.UITestHelpers.Repl/) |

Install with the dotnet CLI, for example: `dotnet add package Plugin.Maui.UITestHelpers.Appium`, or through the NuGet Package Manager in Visual Studio.

### Supported Platforms

All platforms that are supported by the cross section of the support of Appium and .NET MAUI.

<!--## API Usage

TBD -->

On Android, app data is preserved by default when `AppId` is set. Set `FullReset` to `true`
and provide an `AppPath` to reinstall the app when the Appium session starts. Do not enable
`NoReset` and `FullReset` together.

`FullReset` applies when an Appium session starts, not before each test. `UITestBase` reuses one
session across tests and only starts a new one when `Reset()` is called, for example after a crash.
To start every test from a freshly launched app, add a `[SetUp]` method to your test class that
derives from `UITestBase`:

```csharp
using NUnit.Framework;
using Plugin.Maui.UITestHelpers.Appium;

[SetUp]
public void RestartApp() => App.ResetApp();
```

`ResetApp()` closes and relaunches the app, but keeps its data. Leave the app running at the end
of a test: if the app is closed when the test finishes, `UITestBase` treats it as a crash and fails
the test.

### Clearing app data

`ResetApp(clearAppData: true)` closes the app, clears its data and launches it again, e.g. to start
a test from a fresh installation. `ClearAppData()` clears the data of a closed app, and
`GrantAllPermissions()` grants the runtime permissions the app requests.

| Platform | Behavior |
|----------|----------|
| Android | Clears all app data, like `adb shell pm clear`. This also revokes the runtime permissions, so `ResetApp(clearAppData: true)` grants them again. |
| iOS | Deletes the app's data files; only supported on simulators. On real devices, `ClearAppData()` returns `false`. |
| Windows | Deletes the content of the app's data folders; only works when the tests run on the same machine as the app. |
| Mac Catalyst | Not supported: the Mac2 driver has no command for it, so a `NotSupportedException` is thrown. |

On Windows, the data folders of a packaged app are derived from its AppId
(`PackageFamilyName!App`). For an unpackaged app, set the config property `WindowsAppDataFolder`;
`WindowsAppData.GetUnpackagedAppDataFolder()` returns the folder .NET MAUI uses for it:

```csharp
config.SetProperty(
    WindowsAppData.AppDataFolderConfigProperty,
    WindowsAppData.GetUnpackagedAppDataFolder("My Company", "com.mycompany.myapp"));
```

The publisher name and package name are the `PublisherDisplayName` and the `Identity Name` in the
app's `Package.appxmanifest`. `WindowsAppData.Clear()` also works without an Appium session, e.g.
to clear the data before the first test starts the app.

## REPL

Call `App.Repl()` from a test to pause it and open an interactive prompt that is connected to your running app. Anything you type is C#, with `app` being the app, so you can try `app.Tap("CounterBtn")` or look at the screen with `tree`, and `copy` what worked into your test. It works on every platform Appium does.

```csharp
using Plugin.Maui.UITestHelpers.Core;

[Test, Explicit]
public void ExploreTheApp()
{
    App.WaitForElement("CounterBtn");
    App.Repl(); // continues when you type 'exit'
}
```

Install `Plugin.Maui.UITestHelpers.Repl` to use it. See the [REPL guide](https://github.com/jfversluis/Plugin.Maui.UITestHelpers/blob/main/docs/REPL.md) for everything it can do.

While debugging, call `App.Repl()` from code (or step over that line) rather than from Visual Studio's Immediate Window, where the debugger freezes the threads the REPL needs. See [While debugging](https://github.com/jfversluis/Plugin.Maui.UITestHelpers/blob/main/docs/REPL.md#while-debugging).

## Passing other Appium capabilities

To set an Appium capability that doesn't have its own config property, add it to the
`AdditionalCapabilities` dictionary in your test config:

```csharp
config.SetProperty("AdditionalCapabilities", new Dictionary<string, object>
{
    ["systemPort"] = 8201,
    ["disableWindowAnimation"] = true,
});
```

Names without a vendor prefix get the `appium:` prefix. These capabilities are applied last, so
they also override values the library sets itself, such as `newCommandTimeout`. For capabilities
that have their own config property, such as `AppId` (`appPackage`/`bundleId`), use that property:
the library also relies on it after the session has started. Standard W3C capabilities (like
`platformName`), `automationName` (set by the library for each platform) and `app`, `deviceName`
and `platformVersion` (use `AppPath`, `DeviceName` and `PlatformVersion`) can't be set this way.
See the driver documentation for the available capabilities, for example the
[UiAutomator2 capabilities](https://github.com/appium/appium-uiautomator2-driver#capabilities).

## Testing webview content

On Android and iOS you can interact with the content of a `WebView` (or a Blazor Hybrid
`BlazorWebView`) by switching to its webview context:

```csharp
App.SwitchContextToWebview();
App.TapWebviewButtonByText("Sign in");
App.ScrollWebview(down: true);
App.SwitchContextToNative();
```

For Appium to find the webview, your app has to make it debuggable: on Android call
`Android.Webkit.WebView.SetWebContentsDebuggingEnabled(true)`, on iOS 16.4 and later set
`Inspectable = true` on the `WKWebView` (see the sample's `MauiProgram.cs`). Only do this in
builds you test, not in production builds. On Android, Appium also needs a Chromedriver that
matches the WebView version on the device, for example by starting Appium with
`--allow-insecure uiautomator2:chromedriver_autodownload`.

To find HTML elements and their position on the screen, use `QueryWebViewCss()` or
`QueryWebViewXPath()`. They switch to the webview context and back themselves, and return the
matching elements with their `Id`, `Text` and bounds (`Rect`, `CenterX`, `CenterY`) in device
coordinates, so you can tap them like native elements. Elements that aren't rendered, e.g. with
`display: none`, are skipped unless you pass `includeHidden: true`. Elements that are rendered but
scrolled out of view are returned with bounds outside of the webview, so scroll them into view
before tapping them. The methods support a single webview on screen; with several webviews, they
throw a `NotSupportedException`:

```csharp
App.WaitForElement(App.WebView());

var button = App.QueryWebViewCss("button#signIn").Single();
App.TapCoordinates(button.CenterX, button.CenterY);

string version = App.QueryWebViewXPath("//div[@id='version']").First().Text;
```

These replace Xamarin.UITest's `app.Query(x => x.WebView().Css(...))` and
`app.Query(x => x.WebView().XPath(...))`. `App.WebView()` returns a query for the native
webview control, which you can use instead of the webview's AutomationId (not exposed on
Android).

# Related resources

To make it easier to add UI test projects to your existing solution, I also have a template that you can use: https://github.com/jfversluis/Template.Maui.UITesting/

Additionally, please find some blog posts and samples that we have made available to get you started:

* https://devblogs.microsoft.com/dotnet/dotnet-maui-ui-testing-appium/
* https://devblogs.microsoft.com/dotnet/browserstack-appium-dotnet-maui/
* https://learn.microsoft.com/samples/dotnet/maui-samples/uitest-appium-nunit/ 
* https://learn.microsoft.com/samples/dotnet/maui-samples/uitest-browserstack/ 

# Acknowledgements

This project could not have came to be without these projects and people, thank you! <3

The original source was extracted from the [.NET MAUI codebase](https://github.com/dotnet/maui) so all credit goes out to that team, namely @sbanni, @mattleibow, @PureWeen, @MartyIX, @jsuarezruiz, @jfversluis and @rmarinho.
