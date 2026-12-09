// Latest Roblox WindowsPlayer builds from the public deploy history. Recent
// hashes are hidden in DeployHistory.txt, so the history JSON is the practical
// way to list the last few version-<hash> folders. The result is cached so the
// settings page still works when the network is down.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;

namespace BRStrap.Core
{
    public sealed class RobloxVersion
    {
        public string Version;
        public string Guid;
        public bool Installed;
        public bool Active;
    }

    public sealed class VersionCatalogResult
    {
        public readonly List<RobloxVersion> Versions = new List<RobloxVersion>();
        public string Source = string.Empty;
        public DateTime FetchedAt = DateTime.MinValue;
        public string Error;
        public bool FromCache;
    }

    public static class VersionCatalog
    {
        private const string HistoryUrl =
            "https://setup-rbxcdn.github.io/version-history/Windows/WindowsPlayer.json";

        private const string CurrentUrl =
            "https://clientsettingscdn.roblox.com/v2/client-version/WindowsPlayer";

        public static string CachePath
        {
            get { return Path.Combine(ClientSettings.AppDir, "versions.json"); }
        }

        public static VersionCatalogResult Refresh(int count)
        {
            VersionCatalogResult result = new VersionCatalogResult();
            string historyError = null;

            try
            {
                string text = Get(HistoryUrl);
                result.Versions.AddRange(ParseHistory(text, count));
                result.Source = "CDN do Roblox";
                result.FetchedAt = DateTime.UtcNow;
            }
            catch (Exception ex)
            {
                historyError = ex.Message;
            }

            if (result.Versions.Count == 0)
            {
                try
                {
                    string text = Get(CurrentUrl);
                    result.Versions.AddRange(ParseCurrent(text));
                    result.Source = "CDN do Roblox (versão atual)";
                    result.FetchedAt = DateTime.UtcNow;
                }
                catch (Exception ex)
                {
                    result.Error = "histórico: " + historyError + " · atual: " + ex.Message;
                }
            }

            if (result.Versions.Count > 0)
            {
                SaveCache(result);
                return result;
            }

            VersionCatalogResult cached = Cached(count);
            cached.Error = result.Error;
            cached.FromCache = true;
            return cached;
        }

        public static VersionCatalogResult Cached(int count)
        {
            VersionCatalogResult result = new VersionCatalogResult();
            result.FromCache = true;

            try
            {
                if (!File.Exists(CachePath))
                {
                    result.Error = "sem cache local";
                    return result;
                }

                JObj root = Json.ParseObject(File.ReadAllText(CachePath));
                result.Source = root["source"] as string ?? "cache local";
                result.FetchedAt = ParseDate(root["fetchedAt"] as string);

                List<object> items = root["versions"] as List<object>;
                if (items != null)
                {
                    for (int i = 0; i < items.Count && result.Versions.Count < count; i++)
                    {
                        JObj item = items[i] as JObj;
                        if (item == null) continue;

                        string version = item["version"] as string;
                        string guid = item["guid"] as string;
                        if (string.IsNullOrEmpty(version) || string.IsNullOrEmpty(guid)) continue;

                        result.Versions.Add(new RobloxVersion
                        {
                            Version = version,
                            Guid = guid
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                result.Error = "cache inválido: " + ex.Message;
                result.Versions.Clear();
            }

            return result;
        }

        public static int CompareVersions(string a, string b)
        {
            if (string.Equals(a, b, StringComparison.OrdinalIgnoreCase)) return 0;
            if (string.IsNullOrEmpty(a)) return -1;
            if (string.IsNullOrEmpty(b)) return 1;

            string[] left = a.Split('.');
            string[] right = b.Split('.');
            int length = Math.Max(left.Length, right.Length);

            for (int i = 0; i < length; i++)
            {
                long l = 0, r = 0;
                bool ln = i < left.Length && long.TryParse(left[i], NumberStyles.Integer,
                    CultureInfo.InvariantCulture, out l);
                bool rn = i < right.Length && long.TryParse(right[i], NumberStyles.Integer,
                    CultureInfo.InvariantCulture, out r);

                if (ln && rn)
                {
                    if (l != r) return l < r ? -1 : 1;
                }
                else
                {
                    string ls = i < left.Length ? left[i] : string.Empty;
                    string rs = i < right.Length ? right[i] : string.Empty;
                    int cmp = string.Compare(ls, rs, StringComparison.OrdinalIgnoreCase);
                    if (cmp != 0) return cmp < 0 ? -1 : 1;
                }
            }

            return string.Compare(a, b, StringComparison.OrdinalIgnoreCase);
        }

        private static List<RobloxVersion> ParseHistory(string text, int count)
        {
            JObj map = Json.ParseObject(text);
            List<RobloxVersion> all = new List<RobloxVersion>();

            foreach (KeyValuePair<string, object> pair in map)
            {
                string guid = pair.Value as string;
                if (string.IsNullOrEmpty(pair.Key) || string.IsNullOrEmpty(guid)) continue;
                if (!guid.StartsWith("version-", StringComparison.OrdinalIgnoreCase)) continue;

                all.Add(new RobloxVersion
                {
                    Version = pair.Key,
                    Guid = guid
                });
            }

            all.Sort(delegate(RobloxVersion x, RobloxVersion y)
            {
                return CompareVersions(x.Version, y.Version);
            });

            int take = count <= 0 ? 4 : count;
            List<RobloxVersion> latest = new List<RobloxVersion>();
            for (int i = all.Count - 1; i >= 0 && latest.Count < take; i--)
                latest.Add(all[i]);
            return latest;
        }

        private static List<RobloxVersion> ParseCurrent(string text)
        {
            List<RobloxVersion> list = new List<RobloxVersion>();
            JObj root = Json.ParseObject(text);

            string version = root["version"] as string;
            string guid = root["clientVersionUpload"] as string;
            if (!string.IsNullOrEmpty(version) && !string.IsNullOrEmpty(guid))
            {
                list.Add(new RobloxVersion
                {
                    Version = version,
                    Guid = guid
                });
            }
            return list;
        }

        private static void SaveCache(VersionCatalogResult result)
        {
            try
            {
                ClientSettings.EnsureFolders();

                JObj root = new JObj();
                root["fetchedAt"] = result.FetchedAt.ToString("o", CultureInfo.InvariantCulture);
                root["source"] = result.Source;

                List<object> items = new List<object>();
                for (int i = 0; i < result.Versions.Count; i++)
                {
                    JObj item = new JObj();
                    item["version"] = result.Versions[i].Version;
                    item["guid"] = result.Versions[i].Guid;
                    items.Add(item);
                }
                root["versions"] = items;

                string temp = CachePath + ".tmp";
                File.WriteAllText(temp, Json.Write(root, true), new UTF8Encoding(false));
                if (File.Exists(CachePath))
                    File.Replace(temp, CachePath, null);
                else
                    File.Move(temp, CachePath);
            }
            catch (Exception)
            {
                // A cache write must never break the version list.
            }
        }

        private static DateTime ParseDate(string text)
        {
            DateTime value;
            if (!string.IsNullOrEmpty(text) &&
                DateTime.TryParse(text, CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind, out value))
                return value;
            return DateTime.MinValue;
        }

        private static string Get(string url)
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;

            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(url);
            request.UserAgent = "BRstrap/2.0";
            request.Timeout = 15000;
            request.ReadWriteTimeout = 15000;
            request.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;

            using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
            using (Stream stream = response.GetResponseStream())
            using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                return reader.ReadToEnd();
        }
    }
}
