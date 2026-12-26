// Self-update: reads the latest GitHub release, downloads its installer and
// verifies it (GitHub asset digest and/or Authenticode) before it is run.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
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
        public string AssetDigest = string.Empty;
        public long AssetSize;
    }

    // Result of checking a downloaded installer against the release metadata.
    public sealed class UpdateVerification
    {
        public bool Ok;
        public bool Signed;
        public string Signer = string.Empty;
        public string Summary = string.Empty;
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
                    // GitHub publishes "sha256:<hex>" for uploaded assets; older
                    // releases may not carry it, so it is optional.
                    release.AssetDigest = (asset["digest"] as string ?? string.Empty).Trim();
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
                        throw new InvalidOperationException(Locale.L("nenhuma release publicada ainda",
                    "no release published yet", "ninguna release publicada aún"));
                    if (response != null && (int)response.StatusCode == 403)
                        throw new InvalidOperationException(Locale.L(
                            "GitHub limitou as consultas; tente de novo mais tarde",
                            "GitHub rate-limited the check; try again later",
                            "GitHub limitó las consultas; inténtalo de nuevo más tarde"));
                }
                throw new InvalidOperationException(Locale.L("GitHub: ", "GitHub: ", "GitHub: ") + ex.Message);
            }
        }

        // The setup exe keeps the asset name, so repeated downloads overwrite
        // the same file instead of filling the temp folder. It lives inside the
        // app data folder (per-user) instead of the shared temp directory.
        public static string InstallerPath(AppRelease release)
        {
            string name = release == null ? string.Empty : Path.GetFileName(release.AssetName);
            if (string.IsNullOrEmpty(name)) name = "BRstrap-Setup.exe";
            return Path.Combine(ClientSettings.AppDir, "updates", name);
        }

        public static bool IsHttpsUrl(string url)
        {
            Uri parsed;
            return !string.IsNullOrEmpty(url) &&
                   Uri.TryCreate(url, UriKind.Absolute, out parsed) &&
                   string.Equals(parsed.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) &&
                   parsed.Host.Length > 0;
        }

        // Checks the downloaded installer before it is executed:
        //  - file size must match the asset size published by GitHub;
        //  - SHA-256 must match the GitHub asset digest ("sha256:<hex>") when present;
        //  - otherwise (or additionally) the Authenticode signature must be valid.
        // If none of those can be confirmed the installer is rejected.
        public static UpdateVerification VerifyInstaller(string path, AppRelease release)
        {
            UpdateVerification result = new UpdateVerification();

            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                result.Summary = Locale.L("arquivo do instalador não encontrado",
                    "installer file not found", "archivo del instalador no encontrado");
                return result;
            }

            long length = new FileInfo(path).Length;
            if (length <= 0)
            {
                result.Summary = Locale.L("instalador vazio", "empty installer", "instalador vacío");
                return result;
            }
            if (release != null && release.AssetSize > 0 && length != release.AssetSize)
            {
                result.Summary = Locale.L("tamanho diferente do publicado (baixado ",
                    "size differs from the published one (downloaded ", "tamaño distinto del publicado (descargado ") +
                    length + Locale.L(", esperado ", ", expected ", ", esperado ") + release.AssetSize + ")";
                return result;
            }

            string signer;
            result.Signed = VerifyAuthenticode(path, out signer);
            result.Signer = signer ?? string.Empty;

            string digest = release == null ? string.Empty : (release.AssetDigest ?? string.Empty).Trim();
            bool hasDigest = digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase);
            bool digestOk = false;
            if (hasDigest)
            {
                string expected = digest.Substring("sha256:".Length).Trim();
                string actual = Sha256Hex(path);
                digestOk = expected.Length > 0 &&
                    string.Equals(expected, actual, StringComparison.OrdinalIgnoreCase);
                if (!digestOk)
                {
                    result.Summary = Locale.L("SHA-256 não confere com o publicado pela release",
                        "SHA-256 does not match the one published by the release",
                        "SHA-256 no coincide con el publicado por la release");
                    return result;
                }
            }

            if (result.Signed)
                result.Summary = Locale.L("assinatura digital válida (", "valid digital signature (",
                        "firma digital válida (") + (result.Signer.Length > 0
                    ? result.Signer : Locale.L("certificado confiável", "trusted certificate", "certificado confiable")) + ")";
            else if (digestOk)
                result.Summary = Locale.L("SHA-256 confere com a release (instalador sem assinatura digital)",
                    "SHA-256 matches the release (installer without a digital signature)",
                    "SHA-256 coincide con la release (instalador sin firma digital)");
            else
            {
                result.Summary = Locale.L("sem assinatura digital e sem SHA-256 na release para conferir",
                    "no digital signature and no SHA-256 in the release to check",
                    "sin firma digital y sin SHA-256 en la release para comprobar");
                return result;
            }

            result.Ok = true;
            return result;
        }

        public static string Sha256Hex(string path)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                FileShare.Read))
            {
                byte[] hash = sha.ComputeHash(stream);
                StringBuilder hex = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                    hex.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
                return hex.ToString();
            }
        }

        private static string SignerSubject(string path)
        {
            try
            {
                X509Certificate cert = X509Certificate.CreateFromSignedFile(path);
                if (cert == null) return string.Empty;
                X509Certificate2 cert2 = new X509Certificate2(cert);
                return (cert2.Subject ?? string.Empty).Trim();
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        // WinVerifyTrust with WINTRUST_ACTION_GENERIC_VERIFY_V2: returns true only
        // for a signature whose chain is trusted by Windows. Revocation checks
        // are disabled and URL retrieval is cache-only so an offline machine
        // does not block or delay the check.
        private static bool VerifyAuthenticode(string path, out string signer)
        {
            signer = SignerSubject(path);
            if (signer.Length == 0) return false; // unsigned or not a PE image

            IntPtr fileInfoPtr = IntPtr.Zero;
            IntPtr dataPtr = IntPtr.Zero;
            try
            {
                WINTRUST_FILE_INFO fileInfo = new WINTRUST_FILE_INFO();
                fileInfo.cbStruct = Marshal.SizeOf(typeof(WINTRUST_FILE_INFO));
                fileInfo.pcwszFilePath = path;
                fileInfo.hFile = IntPtr.Zero;
                fileInfo.pgKnownSubject = IntPtr.Zero;

                fileInfoPtr = Marshal.AllocHGlobal(fileInfo.cbStruct);
                Marshal.StructureToPtr(fileInfo, fileInfoPtr, false);

                WINTRUST_DATA data = new WINTRUST_DATA();
                data.cbStruct = Marshal.SizeOf(typeof(WINTRUST_DATA));
                data.dwUIChoice = 2;            // WTD_UI_NONE
                data.fdwRevocationChecks = 0;   // WTD_REVOKE_NONE
                data.dwUnionChoice = 1;         // WTD_CHOICE_FILE
                data.pFile = fileInfoPtr;
                data.dwStateAction = 1;         // WTD_STATEACTION_VERIFY
                data.dwProvFlags = 0x00001000;  // WTD_CACHE_ONLY_URL_RETRIEVAL

                dataPtr = Marshal.AllocHGlobal(data.cbStruct);
                Marshal.StructureToPtr(data, dataPtr, false);

                Guid action = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
                uint status = WinVerifyTrust(IntPtr.Zero, ref action, dataPtr);

                // Always close the state opened by WTD_STATEACTION_VERIFY.
                data.dwStateAction = 2;         // WTD_STATEACTION_CLOSE
                Marshal.StructureToPtr(data, dataPtr, false);
                WinVerifyTrust(IntPtr.Zero, ref action, dataPtr);

                return status == 0;
            }
            catch (Exception)
            {
                return false;
            }
            finally
            {
                if (dataPtr != IntPtr.Zero) Marshal.FreeHGlobal(dataPtr);
                if (fileInfoPtr != IntPtr.Zero) Marshal.FreeHGlobal(fileInfoPtr);
            }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WINTRUST_FILE_INFO
        {
            public int cbStruct;
            [MarshalAs(UnmanagedType.LPWStr)]
            public string pcwszFilePath;
            public IntPtr hFile;
            public IntPtr pgKnownSubject;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WINTRUST_DATA
        {
            public int cbStruct;
            public IntPtr pPolicyCallbackData;
            public IntPtr pSIPClientData;
            public int dwUIChoice;
            public int fdwRevocationChecks;
            public int dwUnionChoice;
            public IntPtr pFile;
            public int dwStateAction;
            public IntPtr hWVTStateData;
            public IntPtr pwszURLReference;
            public int dwProvFlags;
            public int dwUIContext;
            public IntPtr pSignatureSettings;
        }

        [DllImport("wintrust.dll", ExactSpelling = true, SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern uint WinVerifyTrust(IntPtr hwnd, ref Guid pgActionID, IntPtr pWVTData);
    }
}
