using System;
using System.IO;
using System.Reflection;
using System.Windows.Media.Imaging;

namespace BRStrap
{
    internal static class AppIcon
    {
        private const string IconName = "app.ico";
        private const string LogoName = "logo.png";
        private const string MarkName = "mark.png";

        public static BitmapFrame Window()
        {
            return Load(IconName);
        }

        // Full wordmark, transparent, white ink. Sized by the caller.
        public static BitmapSource Logo()
        {
            return Load(LogoName);
        }

        // The "BR" letters alone: reads at 16 px, used on the top bar and the tray.
        public static BitmapSource Mark()
        {
            return Load(MarkName);
        }

        // Real icons of the three BR Rankings servers, shown on the support
        // page instead of coloured initials.
        public static BitmapSource ServerBlr()
        {
            return Load("server-blr.png");
        }

        public static BitmapSource ServerDr()
        {
            return Load("server-dr.png");
        }

        public static BitmapSource ServerSr()
        {
            return Load("server-sr.png");
        }

        public static string Version
        {
            get
            {
                Version version = Assembly.GetExecutingAssembly().GetName().Version;
                string text = version.Major + "." + version.Minor;
                if (version.Build > 0) text += "." + version.Build;
                if (version.Revision > 0) text += "." + version.Revision;
                return text;
            }
        }

        public static System.Drawing.Icon TrayIcon()
        {
            try
            {
                using (Stream stream = Open(IconName))
                {
                    if (stream == null) return System.Drawing.SystemIcons.Application;
                    // The embedded .ico contains multiple sizes; 32px reads well in the tray.
                    return new System.Drawing.Icon(stream, 32, 32);
                }
            }
            catch (Exception)
            {
                return System.Drawing.SystemIcons.Application;
            }
        }

        private static BitmapFrame Load(string resourceName)
        {
            using (Stream stream = Open(resourceName))
            {
                if (stream == null) return null;
                return BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            }
        }

        private static Stream Open(string resourceName)
        {
            Assembly assembly = Assembly.GetExecutingAssembly();
            string[] names = assembly.GetManifestResourceNames();
            for (int i = 0; i < names.Length; i++)
            {
                if (names[i].EndsWith(resourceName, StringComparison.OrdinalIgnoreCase))
                    return assembly.GetManifestResourceStream(names[i]);
            }
            return null;
        }
    }
}
