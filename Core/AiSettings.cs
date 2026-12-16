// Optional online AI configuration. Kept in its own file so the local
// assistant works without any provider configured.
using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace BRStrap.Core
{
    public sealed class AiSettings
    {
        public bool Online = false;
        public string Endpoint = "https://api.openai.com/v1/chat/completions";
        public string Model = "gpt-4o-mini";
        public string ApiKey = string.Empty;

        private const string SecretPrefix = "dpapi:";

        public static string FilePath
        {
            get { return Path.Combine(ClientSettings.AppDir, "ai-settings.json"); }
        }

        public static AiSettings Load()
        {
            AiSettings settings = new AiSettings();
            try
            {
                if (!File.Exists(FilePath)) return settings;

                JObj root = Json.ParseObject(File.ReadAllText(FilePath));
                if (root["online"] is bool) settings.Online = (bool)root["online"];

                string endpoint = root["endpoint"] as string;
                if (!string.IsNullOrEmpty(endpoint) && endpoint.Trim().Length > 0)
                    settings.Endpoint = endpoint.Trim();

                string model = root["model"] as string;
                if (!string.IsNullOrEmpty(model) && model.Trim().Length > 0)
                    settings.Model = model.Trim();

                settings.ApiKey = Unprotect(root["apiKeyProtected"] as string);
            }
            catch (FormatException)
            {
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
            catch (CryptographicException)
            {
            }
            catch (System.Security.SecurityException)
            {
            }
            return settings;
        }

        public void Save()
        {
            try
            {
                ClientSettings.EnsureFolders();
                JObj root = new JObj();
                root["online"] = Online;
                root["endpoint"] = Endpoint ?? string.Empty;
                root["model"] = Model ?? string.Empty;
                root["apiKeyProtected"] = Protect(ApiKey ?? string.Empty);
                Library.WriteAtomic(FilePath, Json.Write(root, true));
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
            catch (CryptographicException)
            {
            }
            catch (System.Security.SecurityException)
            {
            }
        }

        // DPAPI keeps the key readable only by the current Windows user.
        private static string Protect(string plain)
        {
            if (string.IsNullOrEmpty(plain)) return string.Empty;
            try
            {
                byte[] data = ProtectedData.Protect(Encoding.UTF8.GetBytes(plain), null,
                    DataProtectionScope.CurrentUser);
                return SecretPrefix + Convert.ToBase64String(data);
            }
            catch (CryptographicException)
            {
                return string.Empty;
            }
        }

        private static string Unprotect(string value)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            try
            {
                if (!value.StartsWith(SecretPrefix, StringComparison.Ordinal))
                    return value;
                byte[] data = Convert.FromBase64String(value.Substring(SecretPrefix.Length));
                byte[] plain = ProtectedData.Unprotect(data, null, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(plain);
            }
            catch (FormatException)
            {
                return string.Empty;
            }
            catch (CryptographicException)
            {
                return string.Empty;
            }
        }
    }
}
