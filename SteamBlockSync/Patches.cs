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
            _initialSyncDone = true;

            string error = null;
            if (ModConfig.AutoSyncSteam.Value && BlacklistManager.SyncFromSteam(out _, out _, out error))
                _logger.LogInfo($"Startup Steam sync finished. Total Steam blocked: {BlacklistManager.SteamSyncedCount}");
            else if (ModConfig.AutoSyncSteam.Value)
                _logger.LogWarning($"Startup Steam sync skipped: {error}");
        }

        [HarmonyPatch(typeof(GameNetworkManager), "SteamMatchmaking_OnLobbyMemberJoined")]
        [HarmonyPostfix]
        private static void OnLobbyMemberJoined_Postfix(GameNetworkManager __instance, Lobby lobby, Friend friend)
        {
            try
            {
                if (!ModConfig.AutoKick.Value) return;
                if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsHost) return;

                ulong joiningSteamId = friend.Id.Value;
                if (!BlacklistManager.IsBlacklisted(joiningSteamId, out string reason)) return;

                _logger.LogWarning($"[BLOCKED] Rejecting {friend.Name} ({joiningSteamId}) - Reason: {reason}");

                if (__instance.steamIdsInLobby != null && __instance.steamIdsInLobby.Contains(friend.Id))
                    __instance.steamIdsInLobby.Remove(friend.Id);

                if (StartOfRound.Instance != null && StartOfRound.Instance.allPlayerScripts != null)
                {
                    for (int i = 1; i < StartOfRound.Instance.allPlayerScripts.Length; i++)
                    {
                        var player = StartOfRound.Instance.allPlayerScripts[i];
                        if (player != null && player.playerSteamId == joiningSteamId)
                        {
                            StartOfRound.Instance.KickPlayer(i);
                            break;
                        }
                    }
                }
            }
            catch (Exception ex) { _logger.LogError($"Error checking joining lobby member: {ex}"); }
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
                return true;

            __instance.chatTextField.text = "";
            __instance.chatTextField.DeactivateInputField();
            if (__instance.localPlayer != null) __instance.localPlayer.isTypingChat = false;

            string arg = text.Length > 4 ? text.Substring(4).Trim().ToLowerInvariant() : "";
            if (arg == "r" || arg == "refresh")
            {
                BlacklistManager.LoadCustomBlacklistFile();
                if (BlacklistManager.SyncFromSteam(out int added, out int removed, out string error))
                    SendLocalMessage(__instance, $"Synced: {BlacklistManager.SteamSyncedCount} Steam blocked (+{added}/-{removed}), {BlacklistManager.CustomCount} custom.");
                else
                    SendLocalMessage(__instance, $"Steam sync failed: {error}");
            }
            else
            {
                SendLocalMessage(__instance, $"SteamBlockSync v1.0.1 | Steam Blocked: {BlacklistManager.SteamSyncedCount} | Custom: {BlacklistManager.CustomCount} | Use /sbs r to refresh.");
            }
            return false;
        }

        private static void SendLocalMessage(HUDManager hud, string message)
        {
            _logger.LogInfo($"[Chat] {message}");
            AddChatMessageMethod?.Invoke(hud, new object[] { message, "SteamBlockSync", -1, false });
        }
    }
}
