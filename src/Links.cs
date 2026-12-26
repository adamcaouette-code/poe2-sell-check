using System;
using System.Diagnostics;

namespace SellCheck {
// The browser is only ever sent to the official trade site, or to StashSage's own help page.
static class Links {
    public const string SageHelp = "https://rheinze08.github.io/StashSage/#api-access";
    const string Trade = "www.pathofexile.com";
    public static bool Ok(string url) {
        if (string.IsNullOrEmpty(url) || url.Length > 16000) return false;
        if (url == SageHelp) return true;
        foreach (char c in url)
            if (c <= ' ' || c > '~' || c == '"' || c == '<' || c == '>' || c == '\\') return false;
        Uri u;
        return Uri.TryCreate(url, UriKind.Absolute, out u) && u.Scheme == Uri.UriSchemeHttps && u.Host == Trade && u.IsDefaultPort &&
            u.UserInfo == "" && u.AbsolutePath.StartsWith("/trade2/search/poe2/", StringComparison.Ordinal);
    }
    public static bool Open(string url) {
        if (!Ok(url)) return false;
        try {
            using (Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })) return true;
        } catch {
            return false;
        }
    }
}
}
