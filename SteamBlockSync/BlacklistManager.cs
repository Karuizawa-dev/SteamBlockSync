using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using Steamworks;

namespace SteamBlockSync
{
    public static class BlacklistManager
    {
        private static string _configDir;
        private static string _manualBlacklistPath;
        private static string _steamSyncedPath;
        private static ManualLogSource _logger;

        private static readonly HashSet<ulong> ManualBlacklist = new HashSet<ulong>();
        private static readonly HashSet<ulong> SteamSyncedBlacklist = new HashSet<ulong>();

        public static int ManualCount => ManualBlacklist.Count;
        public static int SteamSyncedCount => SteamSyncedBlacklist.Count;
        public static int TotalPersonalCount => ManualBlacklist.Union(SteamSyncedBlacklist).Count();

        public static void Initialize(string configDir, ManualLogSource logger)
        {
            _configDir = configDir;
            _logger = logger;
            Directory.CreateDirectory(_configDir);

            _manualBlacklistPath = Path.Combine(_configDir, "personal_blacklist.txt");
            _steamSyncedPath = Path.Combine(_configDir, "steam_synced_blacklist.txt");

            if (!File.Exists(_manualBlacklistPath))
                File.WriteAllText(_manualBlacklistPath, "# Add manual SteamID64 entries below (one per line)\n");

            if (!File.Exists(_steamSyncedPath))
                File.WriteAllText(_steamSyncedPath, "");

            LoadManualBlacklist();
            LoadCachedSteamBlacklist();
        }
        public static void LoadManualBlacklist()
        {
            ManualBlacklist.Clear();
            if (!File.Exists(_manualBlacklistPath)) return;
            foreach (string rawLine in File.ReadAllLines(_manualBlacklistPath))
            {
                string line = rawLine.Trim();
                if (string.IsNullOrEmpty(line) || line.StartsWith("#")) continue;
                if (ulong.TryParse(line, out ulong steamId) && steamId > 76561197960265728UL)
                    ManualBlacklist.Add(steamId);
            }
        }

        private static void LoadCachedSteamBlacklist()
        {
            SteamSyncedBlacklist.Clear();
            if (!File.Exists(_steamSyncedPath)) return;
            foreach (string rawLine in File.ReadAllLines(_steamSyncedPath))
            {
                string line = rawLine.Trim();
                if (ulong.TryParse(line, out ulong steamId) && steamId > 76561197960265728UL)
                    SteamSyncedBlacklist.Add(steamId);
            }
        }

        public static bool SyncFromSteam(out int added, out int removed, out string error)
        {
            added = 0;
            removed = 0;
            error = null;

            try
            {
                if (!SteamClient.IsValid)
                {
                    error = "SteamClient is not initialized yet.";
                    return false;
                }

                var currentBlocked = new HashSet<ulong>();
                var relCounts = new Dictionary<string, int>();

                MethodInfo getWithFlag = AccessTools.Method(typeof(SteamFriends), "GetFriendsWithFlag");
                Type flagType = typeof(SteamFriends).Assembly.GetType("Steamworks.FriendFlags");

                if (getWithFlag != null && flagType != null)
                {
                    object allFlag = Enum.ToObject(flagType, 0xFFFF);
                    if (getWithFlag.Invoke(null, new object[] { allFlag }) is IEnumerable friends)
                    {
                        foreach (object item in friends)
                        {
                            if (item is Friend f)
                            {
                                string relName = f.Relationship.ToString();
                                relCounts[relName] = relCounts.ContainsKey(relName) ? relCounts[relName] + 1 : 1;

                                if (f.IsBlocked ||
                                    f.Relationship == Relationship.Blocked ||
                                    f.Relationship == Relationship.Ignored ||
                                    f.Relationship == Relationship.IgnoredFriend)
                                {
                                    if (f.Id.Value > 76561197960265728UL)
                                        currentBlocked.Add(f.Id.Value);
                                }
                            }
                        }
                    }
                }

                string breakdown = string.Join(", ", relCounts.Select(kv => $"{kv.Key}={kv.Value}"));
                _logger.LogInfo($"Steam relationships breakdown: {breakdown}");

                added = currentBlocked.Count(id => !SteamSyncedBlacklist.Contains(id));
                removed = SteamSyncedBlacklist.Count(id => !currentBlocked.Contains(id));

                SteamSyncedBlacklist.Clear();
                foreach (ulong id in currentBlocked)
                    SteamSyncedBlacklist.Add(id);

                File.WriteAllLines(_steamSyncedPath, SteamSyncedBlacklist.Select(id => id.ToString()));
                _logger.LogInfo($"Steam sync complete: {SteamSyncedBlacklist.Count} blocked (+{added} added, -{removed} removed).");
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                _logger.LogError($"Failed to sync Steam blocked list: {ex}");
                return false;
            }
        }

        public static bool IsBlacklisted(ulong steamId)
        {
            return ManualBlacklist.Contains(steamId) || SteamSyncedBlacklist.Contains(steamId);
        }
    }
}
