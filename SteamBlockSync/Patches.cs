using System;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using Steamworks;
using Steamworks.Data;
using Unity.Netcode;
using UnityEngine.InputSystem;

namespace SteamBlockSync
{
    [HarmonyPatch]
    public static class Patches
    {
        private static ManualLogSource _logger;
        private static bool _initialSyncDone = false;
        private static readonly MethodInfo AddChatMessageMethod = AccessTools.Method(typeof(HUDManager), "AddChatMessage");

        public static void Initialize(ManualLogSource logger)
        {
            _logger = logger;
        }

        [HarmonyPatch(typeof(MenuManager), "Start")]
        [HarmonyPostfix]
        private static void MenuManager_Start_Postfix()
        {
            if (_initialSyncDone) return;

            BlacklistManager.LoadManualBlacklist();
            if (BlacklistManager.SyncFromSteam(out int added, out int removed, out string error))
            {
                _initialSyncDone = true;
                _logger.LogInfo($"Startup Steam sync finished. Total personal blacklist: {BlacklistManager.TotalPersonalCount}");
            }
            else
            {
                _logger.LogWarning($"Startup Steam sync skipped: {error}");
            }
        }

        [HarmonyPatch(typeof(GameNetworkManager), "SteamMatchmaking_OnLobbyMemberJoined")]
        [HarmonyPostfix]
        private static void OnLobbyMemberJoined_Postfix(GameNetworkManager __instance, Lobby lobby, Friend friend)
        {
            try
            {
                if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsHost)
                    return;

                ulong joiningSteamId = friend.Id.Value;
                if (!BlacklistManager.IsBlacklisted(joiningSteamId))
                    return;

                _logger.LogWarning($"[BLOCKED] Rejecting blacklisted player {friend.Name} ({joiningSteamId}) from lobby.");

                if (__instance.steamIdsInLobby != null && __instance.steamIdsInLobby.Contains(friend.Id))
                    __instance.steamIdsInLobby.Remove(friend.Id);

                if (StartOfRound.Instance != null && StartOfRound.Instance.allPlayerScripts != null)
                {
                    for (int i = 0; i < StartOfRound.Instance.allPlayerScripts.Length; i++)
                    {
                        var player = StartOfRound.Instance.allPlayerScripts[i];
                        if (player != null && player.playerSteamId == joiningSteamId && i != 0)
                        {
                            StartOfRound.Instance.KickPlayer(i);
                            _logger.LogInfo($"Kicked blacklisted player slot {i} ({joiningSteamId}).");
                            break;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error checking joining lobby member: {ex}");
            }
        }

        [HarmonyPatch(typeof(HUDManager), "SubmitChat_performed")]
        [HarmonyPrefix]
        private static bool SubmitChat_Prefix(HUDManager __instance, InputAction.CallbackContext context)
        {
            if (__instance.chatTextField == null) return true;

            string text = __instance.chatTextField.text?.Trim();
            if (string.IsNullOrEmpty(text)) return true;

            if (!text.Equals("/sbs", StringComparison.OrdinalIgnoreCase) &&
                !text.StartsWith("/sbs ", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            __instance.chatTextField.text = "";
            __instance.chatTextField.DeactivateInputField();
            if (__instance.localPlayer != null)
                __instance.localPlayer.isTypingChat = false;

            HandleCommand(__instance, text);
            return false;
        }

        private static void HandleCommand(HUDManager hud, string input)
        {
            string arg = input.Length > 4 ? input.Substring(4).Trim().ToLowerInvariant() : "";

            switch (arg)
            {
                case "":
                    SendLocalMessage(hud, $"SteamBlockSync v0.2.0 active. Total blocked: {BlacklistManager.TotalPersonalCount} (Steam: {BlacklistManager.SteamSyncedCount}, Manual: {BlacklistManager.ManualCount}).");
                    break;

                case "r":
                case "refresh":
                    BlacklistManager.LoadManualBlacklist();
                    if (BlacklistManager.SyncFromSteam(out int added, out int removed, out string error))
                        SendLocalMessage(hud, $"Steam blacklist synced: {BlacklistManager.SteamSyncedCount} Steam blocks (+{added} / -{removed}). Total active: {BlacklistManager.TotalPersonalCount}.");
                    else
                        SendLocalMessage(hud, $"Steam sync failed: {error}");
                    break;

                case "list":
                    SendLocalMessage(hud, $"Personal Blacklist: {BlacklistManager.TotalPersonalCount} total ({BlacklistManager.SteamSyncedCount} Steam-synced, {BlacklistManager.ManualCount} manual).");
                    break;

                case "help":
                default:
                    SendLocalMessage(hud, "Commands: /sbs (status), /sbs r (sync Steam blocks), /sbs list (counts), /sbs help");
                    break;
            }
        }

        private static void SendLocalMessage(HUDManager hud, string message)
        {
            _logger.LogInfo($"[Chat] {message}");
            AddChatMessageMethod?.Invoke(hud, new object[] { message, "SteamBlockSync", -1, false });
        }
    }
}
