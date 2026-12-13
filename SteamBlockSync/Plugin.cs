using System.IO;
using BepInEx;

namespace SteamBlockSync
{
    [BepInPlugin(
        "com.steamblocksync.plugin",
        "SteamBlockSync",
        "0.1.0"
    )]
    public class Plugin : BaseUnityPlugin
    {
        private void Awake()
        {
            Logger.LogInfo("SteamBlockSync 0.1.0 is loading!");

            string configDirectory = Path.Combine(
                Paths.ConfigPath,
                "SteamBlockSync"
            );

            Directory.CreateDirectory(configDirectory);

            string blacklistPath = Path.Combine(
                configDirectory,
                "personal_blacklist.txt"
            );

            if (!File.Exists(blacklistPath))
            {
                File.WriteAllText(blacklistPath, "");
            }

            Logger.LogInfo("Personal blacklist initialized.");
            Logger.LogInfo("Blacklist location: " + blacklistPath);

            Logger.LogInfo("SteamBlockSync loaded successfully!");
        }
    }
}
