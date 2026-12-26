using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace SellCheck {
// A network problem described in our own words, so nothing a server sends can end up in a message or the log.
class NetProblem : Exception {
    public NetProblem(string m) : base(m) {}
}

// Every request this program makes goes through here. Only two servers are allowed, always over HTTPS, and every answer has a size and time limit.
static class Net {
    public const string SageHost = "stashsage-serve.fly.dev", NinjaHost = "poe.ninja";
    public const int NinjaMax = 16 << 20, SageMax = 4 << 20, ErrorMax = 64 << 10;
    public static bool Approved(Uri u, string host) {
#if DEV_BUILD // test builds only: a stand-in server on this computer
        if (u != null && u.IsAbsoluteUri && u.Scheme == "http" && u.Host == "127.0.0.1" && u.UserInfo == "") return true;
#endif
        return u != null && u.IsAbsoluteUri && u.Scheme == Uri.UriSchemeHttps && u.IsDefaultPort && u.UserInfo == "" &&
            string.Equals(u.Host, host, StringComparison.OrdinalIgnoreCase);
    }
    public static HttpWebRequest Open(string url, string host, int ms) {
        Uri u;
        if (!Uri.TryCreate(url, UriKind.Absolute, out u) || !Approved(u, host)) throw new NetProblem("address not allowed");
        // TLS 1.2
        ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
        var r = (HttpWebRequest)WebRequest.Create(u);
        r.AllowAutoRedirect = false;
        r.UseDefaultCredentials = false;
        r.Timeout = ms;
        r.ReadWriteTimeout = ms;
        r.MaximumResponseHeadersLength = 64;
        r.UserAgent = "PoE2SellCheck/" + Program.Ver + " (+https://github.com/adamcaouette-code/poe2-sell-check)";
        r.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
        return r;
    }
    // Counts what arrives after it has been unpacked, so a small compressed answer can't grow into a huge one.
    public static string Body(HttpWebRequest req, WebResponse resp, int max, int ms) {
        if (resp.ContentLength > max) {
            req.Abort();
            throw new NetProblem("answer too big");
        }
        var sw = Stopwatch.StartNew();
        var buf = new byte[32768];
        int n;
        using (var s = resp.GetResponseStream()) using (var m = new MemoryStream()) {
            try {
                while ((n = s.Read(buf, 0, buf.Length)) > 0) {
                    if (m.Length + n > max) throw new NetProblem("answer too big");
                    if (sw.ElapsedMilliseconds > ms) throw new NetProblem("answer too slow");
                    m.Write(buf, 0, n);
                }
            } catch {
                req.Abort();
                throw;
            }
            return Encoding.UTF8.GetString(m.GetBuffer(), 0, (int)m.Length);
        }
    }
    // The whole exchange has to finish within this time, whatever the server does. Windows reads error pages by itself, so only ending the request can stop a slow one.
    internal static int Limit = 30000;
    static System.Threading.Timer Deadline(HttpWebRequest r) {
        return new System.Threading.Timer(
            _ => {
                try {
                    r.Abort();
                } catch (Exception) {}
            },
            null, Limit, System.Threading.Timeout.Infinite);
    }
    static bool Moved(HttpWebResponse r) {
        int c = (int)r.StatusCode;
        return c >= 300 && c < 400;
    }
    // poe.ninja needs no key. A redirect is only followed when it stays on poe.ninja.
    public static string Public(string url) {
        for (int hop = 0; hop < 3; hop++) {
            var req = Open(url, NinjaHost, 15000);
            using (Deadline(req)) using (var resp = (HttpWebResponse)req.GetResponse()) {
                if (!Moved(resp)) return Body(req, resp, NinjaMax, Limit);
                Uri to;
                if (!Uri.TryCreate(req.RequestUri, resp.Headers["Location"] ?? "", out to)) break;
                url = to.AbsoluteUri;
            }
        }
        throw new NetProblem("too many redirects");
    }
    // For requests that carry the StashSage key: a redirect is never followed.
    public static string Private(HttpWebRequest req, int max) {
        using (Deadline(req)) using (var resp = (HttpWebResponse)req.GetResponse()) {
            if (Moved(resp)) throw new NetProblem("unexpected redirect");
            return Body(req, resp, max, Limit);
        }
    }
    public static object Json(string s, int max) {
        if (string.IsNullOrEmpty(s)) throw new NetProblem("empty answer");
        try {
            return new JavaScriptSerializer { MaxJsonLength = max, RecursionLimit = 40 }.DeserializeObject(s);
        } catch (Exception) {
            throw new NetProblem("answer not readable");
        }
    }
    // What went wrong, in fixed words. The original message can quote the server's answer or a file path.
    public static string Why(Exception e) {
        var w = e as WebException;
        return e is NetProblem ? e.Message
            : w != null ? (w.Response is HttpWebResponse ? "error " + (int)((HttpWebResponse)w.Response).StatusCode : w.Status.ToString())
                        : e.GetType().Name;
    }
}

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

static class Files {
    // Reads a small text file. A missing, locked or oversized file gives no lines instead of an error.
    public static string[] Lines(string f, long max) {
        try {
            var i = new FileInfo(f);
            return i.Exists && i.Length <= max ? File.ReadAllLines(f) : new string[0];
        } catch (Exception) {
            return new string[0];
        }
    }
    // Writes a whole new file next to the old one, then swaps them in one step, so an interrupted save never leaves half a file.
    public static bool Save(string f, Action<string> write) {
        string tmp = f + ".new";
        try {
            write(tmp);
            if (File.Exists(f))
                File.Replace(tmp, f, null);
            else
                File.Move(tmp, f);
            return true;
        } catch (Exception) {
            try {
                File.Delete(tmp);
            } catch {}
            return false;
        }
    }
}
}
