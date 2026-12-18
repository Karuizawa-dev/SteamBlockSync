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
        private static string _steamSyncedPath;
        private static string _customBlacklistPath;
        private static ManualLogSource _logger;

        // Maps SteamID64 -> First-detected UTC timestamp (ISO-8601)
        private static readonly Dictionary<ulong, string> SteamSyncedEntries = new Dictionary<ulong, string>();
        private static readonly HashSet<ulong> CustomBlacklist = new HashSet<ulong>();

        public static int SteamSyncedCount => SteamSyncedEntries.Count;
        public static int CustomCount => CustomBlacklist.Count;

        public static void Initialize(string configDir, ManualLogSource logger)
        {
            _configDir = configDir;
            _logger = logger;
            Directory.CreateDirectory(_configDir);

            _steamSyncedPath = Path.Combine(_configDir, "steam_synced_blacklist.txt");
            _customBlacklistPath = Path.Combine(_configDir, "custom_blacklist.txt");

            if (!File.Exists(_steamSyncedPath))
                File.WriteAllText(_steamSyncedPath, "# Auto-generated from your Steam blocked communication list.\n");

            if (!File.Exists(_customBlacklistPath))
                File.WriteAllText(_customBlacklistPath, "# Add one 17-digit SteamID64 per line (lines starting with # are ignored).\n");

            LoadSteamSyncedFile();
            LoadCustomBlacklistFile();
        }

        private static void LoadSteamSyncedFile()
        {
            SteamSyncedEntries.Clear();
            if (!File.Exists(_steamSyncedPath)) return;

            string fallbackTime = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
            foreach (string rawLine in File.ReadAllLines(_steamSyncedPath))
            {
                string line = rawLine.Trim();
                if (string.IsNullOrEmpty(line) || line.StartsWith("#")) continue;

                string[] parts = line.Split(',');
                if (ulong.TryParse(parts[0].Trim(), out ulong steamId) && steamId > 76561197960265728UL)
                {
                    string timestamp = parts.Length > 1 && !string.IsNullOrWhiteSpace(parts[1])
                        ? parts[1].Trim()
                        : fallbackTime;
                    SteamSyncedEntries[steamId] = timestamp;
                }
            }
        }

        public static void LoadCustomBlacklistFile()
        {
            CustomBlacklist.Clear();
            if (!File.Exists(_customBlacklistPath)) return;

            foreach (string rawLine in File.ReadAllLines(_customBlacklistPath))
            {
                string line = rawLine.Trim();
                if (string.IsNullOrEmpty(line) || line.StartsWith("#")) continue;

                string[] parts = line.Split(',');
                if (ulong.TryParse(parts[0].Trim(), out ulong steamId) && steamId > 76561197960265728UL)
                    CustomBlacklist.Add(steamId);
            }
        }

        public static bool SyncFromSteam(out int added, out int removed, out string error)
        {
            added = 0; removed = 0; error = null;
            try
            {
                if (!SteamClient.IsValid) { error = "SteamClient not ready."; return false; }

                var currentBlocked = new HashSet<ulong>();
                MethodInfo getWithFlag = AccessTools.Method(typeof(SteamFriends), "GetFriendsWithFlag");
                Type flagType = typeof(SteamFriends).Assembly.GetType("Steamworks.FriendFlags");

                if (getWithFlag != null && flagType != null)
                {
                    object allFlag = Enum.ToObject(flagType, 0xFFFF);
                    if (getWithFlag.Invoke(null, new object[] { allFlag }) is IEnumerable friends)
                    {
                        foreach (object item in friends)
                        {
                            if (item is Friend f && f.Id.Value > 76561197960265728UL &&
                                (f.IsBlocked || f.Relationship == Relationship.Blocked || f.Relationship == Relationship.Ignored || f.Relationship == Relationship.IgnoredFriend))
                            {
                                currentBlocked.Add(f.Id.Value);
                            }
                        }
                    }
                }

                string nowUtc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
                var updatedEntries = new Dictionary<ulong, string>();

                foreach (ulong id in currentBlocked)
                {
                    if (SteamSyncedEntries.TryGetValue(id, out string existingTimestamp))
                    {
                        updatedEntries[id] = existingTimestamp;
                    }
                    else
                    {
                        updatedEntries[id] = nowUtc;
                        added++;
                    }
                }

                removed = SteamSyncedEntries.Keys.Count(id => !currentBlocked.Contains(id));

                SteamSyncedEntries.Clear();
                foreach (var kv in updatedEntries)
                    SteamSyncedEntries[kv.Key] = kv.Value;

                var lines = new List<string> { "# Auto-generated from your Steam blocked communication list." };
                lines.AddRange(SteamSyncedEntries.Select(kv => $"{kv.Key},{kv.Value}"));
                File.WriteAllLines(_steamSyncedPath, lines);

                _logger.LogInfo($"Steam sync complete: {SteamSyncedEntries.Count} blocked (+{added} added, -{removed} removed).");
                return true;
            }
            catch (Exception ex) { error = ex.Message; return false; }
        }

        public static bool IsBlacklisted(ulong steamId, out string reason)
        {
            if (ModConfig.EnablePersonalBlacklist.Value && SteamSyncedEntries.ContainsKey(steamId))
            {
                reason = "Personal Steam Blacklist";
                return true;
            }
            if (ModConfig.EnableCustomBlacklist.Value && CustomBlacklist.Contains(steamId))
            {
                reason = "Local Custom Blacklist";
                return true;
            }
            reason = null;
            return false;
        }
    }
}
