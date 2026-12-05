using System.Diagnostics;
using OpenQA.Selenium;
using OpenQA.Selenium.Appium;

namespace Plugin.Maui.UITestHelpers.Appium
{
    /// <summary>
    /// Selects and switches the webview contexts and pages for the webview helper methods, e.g.
    /// <see cref="HelperExtensions.SwitchContextToWebview"/> and <see cref="HelperExtensions.QueryWebViewCss"/>.
    /// </summary>
    internal static class WebViewContextHelper
    {
        /// <summary>
        /// Returns the preferred webview context, see <see cref="OrderWebviewContexts"/>.
        /// </summary>
        /// <param name="contexts">The contexts reported by the driver.</param>
        /// <param name="appId">The AppId of the app under test, or <c>null</c>.</param>
        /// <returns>The preferred webview context, or <c>null</c> when there's none.</returns>
        internal static string? SelectWebviewContext(IEnumerable<string>? contexts, string? appId)
        {
            return OrderWebviewContexts(contexts, appId).FirstOrDefault();
        }

        /// <summary>
        /// Returns the webview contexts in order of preference: the context belonging to the AppId first (e.g.
        /// <c>WEBVIEW_com.mycompany.myapp</c> on Android), then the other webview contexts in the listed order.
        /// The only exception are iOS page contexts of the same process (<c>WEBVIEW_&lt;pid&gt;.&lt;page&gt;</c>),
        /// which are ordered by page number, newest first: pages of webviews that were already closed, e.g. after
        /// navigating back, can still be listed until they're released, and don't execute scripts anymore.
        /// </summary>
        /// <param name="contexts">The contexts reported by the driver.</param>
        /// <param name="appId">The AppId of the app under test, or <c>null</c>.</param>
        /// <returns>The webview contexts, most preferred first.</returns>
        internal static IReadOnlyList<string> OrderWebviewContexts(IEnumerable<string>? contexts, string? appId)
        {
            var webviewContexts = contexts?
                .Where(c => c.StartsWith("WEBVIEW", StringComparison.OrdinalIgnoreCase))
                .ToList() ?? new List<string>();

            var ordered = new List<string>();

            if (!string.IsNullOrWhiteSpace(appId))
            {
                ordered.AddRange(webviewContexts.Where(c => c.Equals($"WEBVIEW_{appId}", StringComparison.OrdinalIgnoreCase)));
            }

            var handledProcesses = new HashSet<string>();
            foreach (var context in webviewContexts)
            {
                if (ordered.Contains(context))
                {
                    continue;
                }

                if (TryParseIosPageContext(context, out string process, out _))
                {
                    // at the position of the first page of a process, add all its pages, newest first
                    if (handledProcesses.Add(process))
                    {
                        ordered.AddRange(webviewContexts
                            .Select(c => (Context: c, IsPage: TryParseIosPageContext(c, out string p, out long page), Process: p, Page: page))
                            .Where(c => c.IsPage && c.Process == process)
                            .OrderByDescending(c => c.Page)
                            .Select(c => c.Context));
                    }
                }
                else
                {
                    ordered.Add(context);
                }
            }

            return ordered;
        }

        /// <summary>
        /// Parses an iOS webview page context of the form <c>WEBVIEW_&lt;pid&gt;.&lt;page&gt;</c>, e.g.
        /// <c>WEBVIEW_501.2</c>.
        /// </summary>
        /// <param name="context">The context.</param>
        /// <param name="process">The process part, e.g. "501".</param>
        /// <param name="page">The page number, e.g. 2.</param>
        /// <returns><c>true</c> when the context has this form.</returns>
        internal static bool TryParseIosPageContext(string context, out string process, out long page)
        {
            const string prefix = "WEBVIEW_";
            int separatorIndex = context.LastIndexOf('.');

            if (context.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) &&
                separatorIndex > prefix.Length &&
                long.TryParse(context.AsSpan(separatorIndex + 1), out page))
            {
                process = context.Substring(prefix.Length, separatorIndex - prefix.Length);
                return true;
            }

            process = string.Empty;
            page = 0;
            return false;
        }

        /// <summary>
        /// Makes sure the webview context's current window (page) still exists. The webview context keeps
        /// its current window when the app destroys the webview, e.g. after navigating back, and creates a
        /// new one; commands then fail with "no such window: target window already closed". In that case
        /// this switches to an open window (the most recently listed one).
        /// </summary>
        /// <param name="driver">The driver, already in the webview context.</param>
        internal static void SwitchToOpenWindow(IWebDriver driver)
        {
            IReadOnlyCollection<string> windowHandles;
            try
            {
                windowHandles = driver.WindowHandles;
            }
            catch (WebDriverException)
            {
                // window handles aren't supported in this context
                return;
            }

            if (windowHandles.Count == 0)
            {
                return;
            }

            try
            {
                if (windowHandles.Contains(driver.CurrentWindowHandle))
                {
                    return;
                }
            }
            catch (NoSuchWindowException)
            {
                // the current window was closed
            }

            // WebDriver doesn't guarantee an order of the window handles; Chromedriver lists them in the order
            // of its webview pages, where a newly created webview is usually listed last. This is only used when
            // the current window is gone, i.e. the webview of the current page was closed.
            driver.SwitchTo().Window(windowHandles.Last());
        }

        internal static bool IsNativeContext(string? context) =>
            context?.Equals("NATIVE_APP", StringComparison.OrdinalIgnoreCase) == true;

        internal static string? TryGetCurrentWindow(AppiumDriver driver)
        {
            try
            {
                return driver.CurrentWindowHandle;
            }
            catch (WebDriverException)
            {
                return null;
            }
        }

        /// <summary>
        /// Restores the context (and in a webview context, the window) that was active before a query. Errors are
        /// only logged, so that they don't mask an exception of the query itself.
        /// </summary>
        internal static void RestoreContext(AppiumDriver driver, string previousContext, string? previousWindow)
        {
            try
            {
                if (driver.Context != previousContext)
                {
                    driver.Context = previousContext;
                }

                if (previousWindow is not null && TryGetCurrentWindow(driver) != previousWindow)
                {
                    driver.SwitchTo().Window(previousWindow);
                }
            }
            catch (WebDriverException ex)
            {
                // e.g. the previous webview page is gone
                Debug.WriteLine($"RestoreContext: couldn't restore the context {previousContext}: {ex.Message}");
            }
        }
    }
}
