using BepInEx.Configuration;

namespace SteamBlockSync
{
    public static class ModConfig
    {
        public static ConfigEntry<bool> EnablePersonalBlacklist;
        public static ConfigEntry<bool> AutoSyncSteam;
        public static ConfigEntry<bool> EnableCustomBlacklist;
        public static ConfigEntry<bool> AutoKick;

        public static void Initialize(ConfigFile config)
        {
            EnablePersonalBlacklist = config.Bind("PersonalBlacklist", "Enabled", true, "Block players on your Steam blocked communication list.");
            AutoSyncSteam = config.Bind("PersonalBlacklist", "AutoSyncSteam", true, "Automatically sync your Steam blocked users at startup.");
            EnableCustomBlacklist = config.Bind("CustomBlacklist", "Enabled", false, "Enable blocking SteamID64s you manually add to BepInEx/config/SteamBlockSync/custom_blacklist.txt.");
            AutoKick = config.Bind("Protection", "AutoKick", true, "Automatically reject and kick blacklisted players who join your lobby.");
        }
    }
}
