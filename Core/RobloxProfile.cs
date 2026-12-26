// Roblox profile lookup: turns a username, user ID or profile link into the
// public account data shown on the Settings card and on the home chip. The
// last result is cached in the app data folder so the card still shows the
// avatar and name when Roblox is offline or rate-limiting.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;

namespace BRStrap.Core
{
    public sealed class RobloxAccount
    {
        public long Id;
        public string Username = string.Empty;
        public string DisplayName = string.Empty;
        public bool Verified;
        public bool Banned;
        public DateTime Created = DateTime.MinValue;
    }

    public sealed class RobloxProfileResult
    {
        public RobloxAccount Account;
        public byte[] Avatar;
        public string Error;
        public bool FromCache;
    }

    public static class RobloxProfile
    {
        private const int TimeoutMs = 12000;
        private const int MaxAvatarBytes = 2 * 1024 * 1024;
        private static readonly TimeSpan CacheMaxAge = TimeSpan.FromHours(6);
        private static readonly object CacheGate = new object();

        private sealed class NotFoundException : Exception
        {
        }

        private sealed class CacheEntry
        {
            public string Query = string.Empty;
            public DateTime FetchedAtUtc = DateTime.MinValue;
            public RobloxAccount Account;
            public byte[] Avatar;
        }

        public static string CachePath
        {
            get { return Path.Combine(ClientSettings.AppDir, "roblox-profile.json"); }
        }

        // Accepts a plain username, an ID, a @username, or a roblox.com profile
        // link (users/<id>/profile or users/profile?username=<name>).
        public static string NormalizeInput(string input)
        {
            if (string.IsNullOrEmpty(input)) return string.Empty;

            string text = input.Trim();
            if (text.Length == 0) return string.Empty;
            if (text.StartsWith("@", StringComparison.Ordinal)) text = text.Substring(1).Trim();
            if (text.Length == 0) return string.Empty;

            long id;
            if (long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out id))
                return id > 0 ? id.ToString(CultureInfo.InvariantCulture) : string.Empty;

            string uriText = text;
            if (uriText.IndexOf("://", StringComparison.Ordinal) < 0 &&
                uriText.IndexOf("roblox.com", StringComparison.OrdinalIgnoreCase) >= 0)
                uriText = "https://" + uriText.TrimStart('/');

            Uri uri;
            if (Uri.TryCreate(uriText, UriKind.Absolute, out uri) &&
                (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp))
            {
                string host = (uri.Host ?? string.Empty).ToLowerInvariant();
                if (host != "roblox.com" && !host.EndsWith(".roblox.com", StringComparison.Ordinal))
                    return string.Empty;

                string path = uri.AbsolutePath ?? string.Empty;
                string[] parts = path.Split(new char[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
                bool usersPath = parts.Length > 0 &&
                    string.Equals(parts[0], "users", StringComparison.OrdinalIgnoreCase);

                if (usersPath && parts.Length >= 2 &&
                    string.Equals(parts[1], "profile", StringComparison.OrdinalIgnoreCase))
                {
                    string name = QueryValue(uri.Query, "username");
                    return name.Length > 0 && IsUsername(name) ? name : string.Empty;
                }

                if (usersPath && parts.Length >= 2 &&
                    long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out id) &&
                    id > 0)
                    return id.ToString(CultureInfo.InvariantCulture);
                return string.Empty;
            }

            return text;
        }

        public static bool IsValidQuery(string input)
        {
            string query = NormalizeInput(input);
            if (query.Length == 0) return false;

            long id;
            if (long.TryParse(query, NumberStyles.None, CultureInfo.InvariantCulture, out id))
                return id > 0;
            return IsUsername(query);
        }

        private static bool IsUsername(string value)
        {
            if (string.IsNullOrEmpty(value) || value.Length < 3 || value.Length > 20) return false;
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                bool ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') ||
                          (c >= '0' && c <= '9') || c == '_';
                if (!ok) return false;
            }
            return true;
        }

        private static string QueryValue(string query, string key)
        {
            if (string.IsNullOrEmpty(query)) return string.Empty;
            string[] pairs = query.TrimStart('?').Split('&');
            for (int i = 0; i < pairs.Length; i++)
            {
                string pair = pairs[i];
                int eq = pair.IndexOf('=');
                string name = eq >= 0 ? pair.Substring(0, eq) : pair;
                string value = eq >= 0 ? pair.Substring(eq + 1) : string.Empty;
                try
                {
                    name = Uri.UnescapeDataString(name.Replace('+', ' '));
                    value = Uri.UnescapeDataString(value.Replace('+', ' '));
                }
                catch (Exception)
                {
                    continue;
                }
                if (string.Equals(name, key, StringComparison.OrdinalIgnoreCase))
                    return value.Trim();
            }
            return string.Empty;
        }

        // Public page that works for both an ID and a username (Roblox redirects
        // the username form to /users/<id>/profile).
        public static string ProfileUrl(string input)
        {
            string query = NormalizeInput(input);
            long id;
            if (long.TryParse(query, NumberStyles.None, CultureInfo.InvariantCulture, out id) && id > 0)
                return "https://www.roblox.com/users/" + id.ToString(CultureInfo.InvariantCulture) + "/profile";
            return "https://www.roblox.com/users/profile?username=" + Uri.EscapeDataString(query);
        }

        public static bool OpenProfile(string input, out string error)
        {
            error = null;
            string query = NormalizeInput(input);
            if (!IsValidQuery(query))
            {
                error = Locale.L("perfil Roblox inválido", "invalid Roblox profile", "perfil de Roblox no válido");
                return false;
            }

            try
            {
                Process.Start(new ProcessStartInfo(ProfileUrl(query)) { UseShellExecute = true });
                return true;
            }
            catch (Exception ex)
            {
                error = Locale.L("não abriu o navegador: ", "could not open the browser: ", "no se abrió el navegador: ") +
                    ex.Message;
                return false;
            }
        }

        // Blocking: call from a background thread. force skips the fresh cache
        // and always asks Roblox; when the request fails the previous cache is
        // returned with the error attached so the card can show it as stale.
        public static RobloxProfileResult Lookup(string input, bool force)
        {
            RobloxProfileResult result = new RobloxProfileResult();
            string query = NormalizeInput(input);
            if (!IsValidQuery(query))
            {
                result.Error = Locale.L(
                    "digite um nome de usuário, ID ou link do perfil do Roblox",
                    "type a Roblox username, ID or profile link",
                    "escribe un nombre de usuario, ID o enlace del perfil de Roblox");
                return result;
            }

            CacheEntry cached = ReadCache(query);
            if (!force && cached != null && cached.Account != null && IsFresh(cached.FetchedAtUtc))
                return FromCache(cached);

            try
            {
                RobloxAccount account;
                long id;
                if (long.TryParse(query, NumberStyles.None, CultureInfo.InvariantCulture, out id))
                {
                    account = FetchAccount(id);
                }
                else
                {
                    account = FetchByUsername(query);
                }

                byte[] avatar = FetchAvatar(account.Id);

                CacheEntry fresh = new CacheEntry();
                fresh.Query = query;
                fresh.FetchedAtUtc = DateTime.UtcNow;
                fresh.Account = account;
                fresh.Avatar = avatar;
                WriteCache(fresh);

                result.Account = account;
                result.Avatar = avatar;
                return result;
            }
            catch (Exception ex)
            {
                result.Error = ReadableError(ex);
                if (cached != null && cached.Account != null)
                {
                    result.Account = cached.Account;
                    result.Avatar = cached.Avatar;
                    result.FromCache = true;
                }
                return result;
            }
        }

        // ---------- Roblox public API ----------

        private static RobloxAccount FetchByUsername(string username)
        {
            string body = "{\"usernames\":[\"" + EscapeJson(username) +
                "\"],\"excludeBannedUsers\":false}";
            string json = Request("POST", "https://users.roblox.com/v1/usernames/users", body);
            JObj root = ParseJson(json);
            List<object> data = root["data"] as List<object>;
            if (data == null || data.Count == 0) throw new NotFoundException();

            RobloxAccount account = ParseAccount(data[0] as JObj);
            if (account == null) throw new NotFoundException();

            // The username lookup omits the creation date; one extra call fills
            // it in, and failing that is not fatal.
            try
            {
                RobloxAccount details = FetchAccount(account.Id);
                if (details != null) account = details;
            }
            catch (Exception)
            {
            }
            return account;
        }

        private static RobloxAccount FetchAccount(long id)
        {
            string json = Request("GET",
                "https://users.roblox.com/v1/users/" + id.ToString(CultureInfo.InvariantCulture), null);
            RobloxAccount account = ParseAccount(ParseJson(json));
            if (account == null) throw new NotFoundException();
            return account;
        }

        private static byte[] FetchAvatar(long id)
        {
            string url = "https://thumbnails.roblox.com/v1/users/avatar-headshot?userIds=" +
                id.ToString(CultureInfo.InvariantCulture) + "&size=150x150&format=Png&isCircular=false";
            JObj root = ParseJson(Request("GET", url, null));
            List<object> data = root["data"] as List<object>;
            if (data == null) return null;

            for (int i = 0; i < data.Count; i++)
            {
                JObj item = data[i] as JObj;
                if (item == null) continue;
                string state = item["state"] as string;
                if (!string.Equals(state, "Completed", StringComparison.OrdinalIgnoreCase)) continue;

                string imageUrl = item["imageUrl"] as string;
                if (string.IsNullOrEmpty(imageUrl)) continue;

                Uri parsed;
                if (!Uri.TryCreate(imageUrl, UriKind.Absolute, out parsed) || !IsTrustedImageHost(parsed)) continue;
                try
                {
                    return DownloadBytes(parsed.AbsoluteUri);
                }
                catch (Exception)
                {
                    return null;
                }
            }
            return null;
        }

        private static bool IsTrustedImageHost(Uri uri)
        {
            if (uri == null || uri.Scheme != Uri.UriSchemeHttps) return false;
            string host = (uri.Host ?? string.Empty).ToLowerInvariant();
            return host == "rbxcdn.com" || host.EndsWith(".rbxcdn.com", StringComparison.Ordinal) ||
                   host == "roblox.com" || host.EndsWith(".roblox.com", StringComparison.Ordinal);
        }

        private static RobloxAccount ParseAccount(JObj item)
        {
            if (item == null) return null;

            long id = 0;
            object rawId = item["id"];
            if (rawId is long) id = (long)rawId;
            else if (rawId is double) id = (long)(double)rawId;
            if (id <= 0) return null;

            string username = ((item["name"] as string) ?? string.Empty).Trim();
            if (username.Length == 0) return null;

            RobloxAccount account = new RobloxAccount();
            account.Id = id;
            account.Username = username;
            account.DisplayName = ((item["displayName"] as string) ?? string.Empty).Trim();
            if (account.DisplayName.Length == 0) account.DisplayName = username;
            account.Verified = item["hasVerifiedBadge"] is bool && (bool)item["hasVerifiedBadge"];
            account.Banned = item["isBanned"] is bool && (bool)item["isBanned"];

            string created = item["created"] as string;
            DateTime when;
            if (!string.IsNullOrEmpty(created) &&
                DateTime.TryParse(created, CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind, out when))
                account.Created = when.ToUniversalTime();

            return account;
        }

        private static string Request(string method, string url, string body)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(url);
            request.Method = method;
            request.UserAgent = "BRstrap/" + AppIcon.Version + " (Roblox profile card)";
            request.Accept = "application/json";
            request.Timeout = TimeoutMs;
            request.ReadWriteTimeout = TimeoutMs;
            request.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;

            if (body != null)
            {
                byte[] payload = Encoding.UTF8.GetBytes(body);
                request.ContentType = "application/json";
                request.ContentLength = payload.Length;
                using (Stream stream = request.GetRequestStream())
                    stream.Write(payload, 0, payload.Length);
            }

            using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
            using (Stream stream = response.GetResponseStream())
            using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                return reader.ReadToEnd();
        }

        private static byte[] DownloadBytes(string url)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(url);
            request.UserAgent = "BRstrap/" + AppIcon.Version + " (Roblox profile card)";
            request.Timeout = TimeoutMs;
            request.ReadWriteTimeout = TimeoutMs;
            request.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;

            using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
            using (Stream stream = response.GetResponseStream())
            using (MemoryStream memory = new MemoryStream())
            {
                if (stream == null) return null;
                byte[] buffer = new byte[8192];
                int read;
                while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                {
                    if (memory.Length + read > MaxAvatarBytes) return null;
                    memory.Write(buffer, 0, read);
                }
                return memory.Length > 0 ? memory.ToArray() : null;
            }
        }

        private static JObj ParseJson(string text)
        {
            try
            {
                return Json.ParseObject(text);
            }
            catch (FormatException)
            {
                throw new FormatException("unexpected Roblox response");
            }
        }

        private static string EscapeJson(string text)
        {
            StringBuilder sb = new StringBuilder(text.Length + 8);
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '"' || c == '\\') sb.Append('\\').Append(c);
                else if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                else sb.Append(c);
            }
            return sb.ToString();
        }

        private static string ReadableError(Exception ex)
        {
            if (ex is NotFoundException)
                return Locale.L("conta não encontrada no Roblox", "account not found on Roblox",
                    "cuenta no encontrada en Roblox");
            if (ex is FormatException)
                return Locale.L("resposta inesperada do Roblox", "unexpected Roblox response",
                    "respuesta inesperada de Roblox");

            WebException web = ex as WebException;
            if (web != null)
            {
                HttpWebResponse response = web.Response as HttpWebResponse;
                if (response != null)
                {
                    if (response.StatusCode == HttpStatusCode.NotFound)
                        return Locale.L("conta não encontrada no Roblox", "account not found on Roblox",
                            "cuenta no encontrada en Roblox");
                    if ((int)response.StatusCode == 429)
                        return Locale.L("o Roblox limitou as consultas; tente de novo em instantes",
                            "Roblox rate-limited lookups; try again in a moment",
                            "Roblox limitó las consultas; inténtalo de nuevo en unos instantes");
                }
                if (web.Status == WebExceptionStatus.Timeout)
                    return Locale.L("tempo esgotado ao falar com o Roblox", "timed out talking to Roblox",
                        "tiempo agotado al hablar con Roblox");
                return Locale.L("sem conexão com o Roblox", "no connection to Roblox",
                    "sin conexión con Roblox");
            }
            return ex.Message;
        }

        // ---------- cache ----------

        private static RobloxProfileResult FromCache(CacheEntry entry)
        {
            RobloxProfileResult result = new RobloxProfileResult();
            result.Account = entry.Account;
            result.Avatar = entry.Avatar;
            result.FromCache = true;
            return result;
        }

        private static bool IsFresh(DateTime fetchedAtUtc)
        {
            if (fetchedAtUtc == DateTime.MinValue) return false;
            DateTime utc = fetchedAtUtc.Kind == DateTimeKind.Utc ? fetchedAtUtc : fetchedAtUtc.ToUniversalTime();
            TimeSpan age = DateTime.UtcNow - utc;
            return age >= TimeSpan.Zero && age < CacheMaxAge;
        }

        private static CacheEntry ReadCache(string query)
        {
            lock (CacheGate)
            {
                try
                {
                    if (!File.Exists(CachePath)) return null;
                    JObj root = Json.ParseObject(File.ReadAllText(CachePath));
                    string stored = NormalizeInput(root["query"] as string);
                    if (stored.Length == 0 || !string.Equals(stored, query, StringComparison.OrdinalIgnoreCase))
                        return null;

                    RobloxAccount account = ParseAccount(root["account"] as JObj);
                    if (account == null) return null;

                    CacheEntry entry = new CacheEntry();
                    entry.Query = stored;
                    entry.Account = account;
                    string fetched = root["fetchedAt"] as string;
                    DateTime when;
                    if (!string.IsNullOrEmpty(fetched) &&
                        DateTime.TryParse(fetched, CultureInfo.InvariantCulture,
                            DateTimeStyles.RoundtripKind, out when))
                        entry.FetchedAtUtc = when.ToUniversalTime();

                    string avatar = root["avatar"] as string;
                    if (!string.IsNullOrEmpty(avatar))
                    {
                        try { entry.Avatar = Convert.FromBase64String(avatar); }
                        catch (FormatException) { entry.Avatar = null; }
                    }
                    return entry;
                }
                catch (Exception)
                {
                    return null;
                }
            }
        }

        private static void WriteCache(CacheEntry entry)
        {
            if (entry == null || entry.Account == null) return;
            lock (CacheGate)
            {
                try
                {
                    Directory.CreateDirectory(ClientSettings.AppDir);

                    JObj account = new JObj();
                    account["id"] = entry.Account.Id;
                    account["name"] = entry.Account.Username;
                    account["displayName"] = entry.Account.DisplayName;
                    account["hasVerifiedBadge"] = entry.Account.Verified;
                    account["isBanned"] = entry.Account.Banned;
                    if (entry.Account.Created != DateTime.MinValue)
                        account["created"] = entry.Account.Created.ToUniversalTime().ToString("o",
                            CultureInfo.InvariantCulture);

                    JObj root = new JObj();
                    root["query"] = entry.Query;
                    root["fetchedAt"] = entry.FetchedAtUtc.ToString("o", CultureInfo.InvariantCulture);
                    root["account"] = account;
                    root["avatar"] = entry.Avatar != null && entry.Avatar.Length > 0
                        ? Convert.ToBase64String(entry.Avatar)
                        : string.Empty;

                    Library.WriteAtomic(CachePath, Json.Write(root, true));
                }
                catch (Exception)
                {
                    // A cache write must never break the profile card.
                }
            }
        }
    }
}
