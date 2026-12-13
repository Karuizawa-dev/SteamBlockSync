using System.IO;
using BepInEx;
using HarmonyLib;

namespace SteamBlockSync
{
    [BepInPlugin("com.steamblocksync.plugin", "SteamBlockSync", "0.2.0")]
    public class Plugin : BaseUnityPlugin
    {
        private Harmony _harmony;

        private void Awake()
        {
            Logger.LogInfo("SteamBlockSync 0.2.0 is loading...");

            string configDirectory = Path.Combine(Paths.ConfigPath, "SteamBlockSync");
            BlacklistManager.Initialize(configDirectory, Logger);

            Patches.Initialize(Logger);
            _harmony = new Harmony("com.steamblocksync.plugin");
            _harmony.PatchAll();

            Logger.LogInfo("SteamBlockSync 0.2.0 loaded successfully!");
        }
    }
}
