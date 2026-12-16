// Self-update: reads the latest GitHub release and prepares its installer.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;

namespace BRStrap.Core
{
    public sealed class AppRelease
    {
        public string Tag = string.Empty;
        public string Version = string.Empty;
        public string Name = string.Empty;
        public string Notes = string.Empty;
        public string PageUrl = string.Empty;
        public string AssetName = string.Empty;
        public string AssetUrl = string.Empty;
        public long AssetSize;
    }

    public static class AppUpdater
    {
        // Sync gating: while false, the automatic check (startup and every time
        // the update page opens) never runs. The manual "Verificar agora"
        // button and the "verificar ao abrir" toggle keep working, so this is
        // one flag to flip, not a rebuild of the page.
        public const bool AutoSyncEnabled = false;

        public const string Repository = "S7hu/BRstrap";
        public const string LatestApi = "https://api.github.com/repos/S7hu/BRstrap/releases/latest";
        public const string ReleasesPage = "https://github.com/S7hu/BRstrap/releases";
        public const string UserAgent = "BRstrap-Updater";

        // "v2.1.0" vs "2.0": numeric segments, missing ones count as zero.
        public static int CompareVersions(string left, string right)
        {
            long[] a = Segments(left);
            long[] b = Segments(right);
            int count = Math.Max(a.Length, b.Length);
            for (int i = 0; i < count; i++)
            {
                long x = i < a.Length ? a[i] : 0;
                long y = i < b.Length ? b[i] : 0;
                if (x != y) return x < y ? -1 : 1;
            }
            return 0;
        }

        private static long[] Segments(string text)
        {
            text = (text ?? string.Empty).Trim();
            if (text.StartsWith("v", StringComparison.OrdinalIgnoreCase))
                text = text.Substring(1);

            List<long> parts = new List<long>();
            string[] pieces = text.Split('.');
            for (int i = 0; i < pieces.Length; i++)
            {
                long value;
                if (!long.TryParse(pieces[i].Trim(), NumberStyles.Integer,
                        CultureInfo.InvariantCulture, out value))
                    break;
                parts.Add(value);
            }
            return parts.ToArray();
        }

        public static AppRelease ParseRelease(string json)
        {
            JObj root = Json.ParseObject(json);

            AppRelease release = new AppRelease();
            release.Tag = (root["tag_name"] as string ?? string.Empty).Trim();
            release.Version = release.Tag;
            if (release.Version.StartsWith("v", StringComparison.OrdinalIgnoreCase))
                release.Version = release.Version.Substring(1);
            release.Name = root["name"] as string ?? string.Empty;
            release.Notes = root["body"] as string ?? string.Empty;
            release.PageUrl = root["html_url"] as string ?? ReleasesPage;

            List<object> assets = root["assets"] as List<object>;
            if (assets != null)
            {
                for (int i = 0; i < assets.Count; i++)
                {
                    JObj asset = assets[i] as JObj;
                    if (asset == null) continue;

                    string name = asset["name"] as string ?? string.Empty;
                    string url = asset["browser_download_url"] as string ?? string.Empty;
                    if (url.Length == 0 || name.Length == 0) continue;
                    if (!name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) continue;

                    bool setup = name.IndexOf("setup", StringComparison.OrdinalIgnoreCase) >= 0;
                    bool keep = release.AssetUrl.Length == 0 ||
                        (setup && release.AssetName.IndexOf("setup",
                            StringComparison.OrdinalIgnoreCase) < 0);
                    if (!keep) continue;

                    release.AssetName = name;
                    release.AssetUrl = url;
                    object size = asset["size"];
                    release.AssetSize = size is long ? (long)size : 0;
                    if (setup) break;
                }
            }

            return release;
        }

        // Blocking; the update page runs it on a background thread.
        public static AppRelease FetchLatest()
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;

            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(LatestApi);
            request.UserAgent = UserAgent;
            request.Accept = "application/vnd.github+json";
            request.Timeout = 20000;
            request.ReadWriteTimeout = 20000;
            request.AllowAutoRedirect = true;

            try
            {
                using (WebResponse response = request.GetResponse())
                using (Stream stream = response.GetResponseStream())
                using (StreamReader reader = new StreamReader(stream, new UTF8Encoding(false)))
                    return ParseRelease(reader.ReadToEnd());
            }
            catch (WebException ex)
            {
                using (HttpWebResponse response = ex.Response as HttpWebResponse)
                {
                    if (response != null && response.StatusCode == HttpStatusCode.NotFound)
                        throw new InvalidOperationException("nenhuma release publicada ainda");
                    if (response != null && (int)response.StatusCode == 403)
                        throw new InvalidOperationException(
                            "GitHub limitou as consultas; tente de novo mais tarde");
                }
                throw new InvalidOperationException("GitHub: " + ex.Message);
            }
        }

        // The setup exe keeps the asset name, so repeated downloads overwrite
        // the same file instead of filling the temp folder.
        public static string InstallerPath(AppRelease release)
        {
            string name = release == null ? string.Empty : Path.GetFileName(release.AssetName);
            if (string.IsNullOrEmpty(name)) name = "BRstrap-Setup.exe";
            return Path.Combine(Path.GetTempPath(), name);
        }
    }
}
