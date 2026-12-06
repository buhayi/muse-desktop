using System;

namespace MuseDesktop
{
    internal enum NavigationRoute { Block, App, Browser }

    internal static class NavigationPolicy
    {
        internal const string Home = "https://muse.ai/";
        internal const string RuntimeDownload = "https://developer.microsoft.com/microsoft-edge/webview2/";

        internal static NavigationRoute Route(string address, bool userInitiated, bool redirected)
        {
            Uri uri;
            if (!TryGetWebUri(address, out uri)) return NavigationRoute.Block;
            if (IsSecure(uri) && (IsMuseHost(uri) || IsSignInAddress(uri))) return NavigationRoute.App;

            // Forward explicit links only. Don't launch the shell for an automatic redirect/popup.
            return userInitiated && !redirected ? NavigationRoute.Browser : NavigationRoute.Block;
        }

        internal static bool AllowAppPopup(string opener, string address, bool userInitiated)
        {
            if (Route(opener, false, false) != NavigationRoute.App && !(userInitiated && IsBlank(opener)))
                return false;

            if (IsBlank(address)) return userInitiated;
            if (Route(address, false, false) != NavigationRoute.App) return false;
            // A sign-in broker sometimes opens the provider after an async callback.
            return userInitiated || IsSignInAddress(new Uri(address));
        }

        internal static bool IsBlank(string address)
        {
            return string.Equals(address, "about:blank", StringComparison.OrdinalIgnoreCase);
        }

        internal static string BrowserFallback(string address)
        {
            // Authentication URLs can carry short-lived state that belongs to WebView2.
            return TryGetWebUri(address, out var uri) && IsSecure(uri) && IsMuseHost(uri) ? address : Home;
        }

        internal static bool TryGetWebUri(string address, out Uri uri)
        {
            return Uri.TryCreate(address, UriKind.Absolute, out uri) &&
                (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp) &&
                uri.Host.Length > 0 && uri.UserInfo.Length == 0;
        }

        private static bool IsSecure(Uri uri) => uri.Scheme == Uri.UriSchemeHttps && uri.IsDefaultPort;
        private static bool IsMuseHost(Uri uri) => uri.IdnHost == "muse.ai" || uri.IdnHost == "www.muse.ai";

        private static bool IsSignInAddress(Uri uri)
        {
            switch (uri.IdnHost)
            {
                case "auth.muse.ai":
                case "accounts.google.com":
                case "appleid.apple.com":
                case "account.apple.com":
                case "auth.meta.com":
                case "accountscenter.meta.com":
                case "accountscenter.facebook.com":
                case "accountscenter.instagram.com":
                    return true;
                case "agent.meta.ai":
                    return InPath(uri, "/oidc");
                case "www.facebook.com":
                    return IsSessionRelay(uri) || uri.AbsolutePath == "/login.php" ||
                        InPath(uri, "/login") || InPath(uri, "/dialog") || InPath(uri, "/checkpoint");
                case "www.instagram.com":
                    return IsSessionRelay(uri) || InPath(uri, "/accounts") || InPath(uri, "/oauth");
                case "meta.ai":
                case "www.meta.ai":
                case "www.meta.com":
                    return IsSessionRelay(uri);
                default:
                    return false;
            }
        }

        // The official AYMH session check, not a general allowlist for Meta websites.
        private static bool IsSessionRelay(Uri uri) => uri.AbsolutePath == "/aymh/redirect-cycle/";

        private static bool InPath(Uri uri, string path)
        {
            return uri.AbsolutePath == path || uri.AbsolutePath.StartsWith(path + "/", StringComparison.Ordinal);
        }
    }
}
