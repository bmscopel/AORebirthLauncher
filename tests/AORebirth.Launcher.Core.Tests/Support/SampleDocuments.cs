using System.Text;
using AORebirth.Launcher.Core.Config;

namespace AORebirth.Launcher.Core.Tests.Support
{
    internal static class SampleDocuments
    {
        internal const string DimensionsV3 =
            "# This file holds all the timelines available at this time.\n"
            + "# All lines starting with # is ignored by parser...\n"
            + "#\n"
            + "\n"
            + "STARTINFO\n"
            + "description = Rubi-Ka\n"
            + "displayname = Rubi-Ka\n"
            + "connect = cm.d1.funcom.com\n"
            + "ports = 7505\n"
            + "url =\n"
            + "version = 18.8.62\n"
            + "ENDINFO\n"
            + "\n"
            + "STARTINFO\n"
            + "description = Rubi-Ka 2019\n"
            + "displayname = Rubi-Ka 2019\n"
            + "connect = cm.d1.funcom.com\n"
            + "ports = 7506\n"
            + "url =\n"
            + "version = 18.8.62\n"
            + "ENDINFO\n"
            + "\n"
            + "STARTINFO\n"
            + "description = AORebirth\n"
            + "displayname = AORebirth\n"
            + "connect = 2.24.96.30\n"
            + "ports = 7500\n"
            + "url =\n"
            + "version = 18.8.62\n"
            + "ENDINFO\n"
            + "\n"
            + "STARTINFO\n"
            + "description = AORebirth Local\n"
            + "displayname = AORebirth Local\n"
            + "connect = 127.0.0.1\n"
            + "ports = 7500\n"
            + "url =\n"
            + "version = 18.8.62\n"
            + "ENDINFO\n";

        internal const string LauncherUrls =
            "SHOWURL=http://ao-rebirth.com/launcher/index.html\n"
            + "ACCOUNTURL=http://ao-rebirth.com/account/\n"
            + "LOGINURL=http://ao-rebirth.com/launcher/index.html\n"
            + "ERRORURL=http://ao-rebirth.com/support/errors/\n";

        internal const string AnarchyCfg =
            "# client paths\n"
            + "[Anarchy]\n"
            + "ANARCHY_CD=cd_image\n"
            + "ANARCHY_SETUP=Setupf\n";

        internal static string Patch(string proxyHash, string n3Hash)
        {
            return "Product=AORebirth\n"
                + "Version=18.8.62_EP2\n"
                + "ProxySha256=" + proxyHash + "\n"
                + "N3Sha256=" + n3Hash + "\n"
                + "SourceSha=source-sha\n";
        }
    }

    internal static class HashSamples
    {
        internal static readonly byte[] ProxyBytes = Encoding.UTF8.GetBytes("aorebirth-proxy");
        internal static readonly byte[] N3Bytes = Encoding.UTF8.GetBytes("aorebirth-n3");
        internal static readonly string ProxyHash = Sha256Hex.Compute(ProxyBytes);
        internal static readonly string N3Hash = Sha256Hex.Compute(N3Bytes);
    }
}
