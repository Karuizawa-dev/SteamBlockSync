# SteamBlockSync

> **AI Disclosure:** This mod's C# source code and documentation were created with the assistance of AI tools.

**SteamBlockSync** is a host-only BepInEx mod for Lethal Company that reads your local Steam blocked users list (`SteamFriends.GetBlocked()`) and automatically kicks those players when they join a lobby you are hosting.

## How It Works
1. **Startup Sync:** When the main menu loads (`MenuManager.Start`), the mod reads your blocked Steam users via Facepunch.Steamworks and saves their SteamID64s locally to `BepInEx/config/SteamBlockSync/steam_synced_blacklist.txt`.
2. **Lobby Join Check:** When you are the lobby host (`NetworkManager.Singleton.IsHost`) and a player joins (`GameNetworkManager.SteamMatchmaking_OnLobbyMemberJoined`), the mod checks their SteamID64 against your synced list and kicks them using `StartOfRound.Instance.KickPlayer`.
3. **Optional Local Custom List:** Disabled by default (`CustomBlacklist -> Enabled = false`). If enabled in `BepInEx/config/com.steamblocksync.plugin.cfg`, the mod also reads SteamID64s from `BepInEx/config/SteamBlockSync/custom_blacklist.txt`.
4. **Chat Commands:** Typing `/sbs` or `/sbs r` in the in-game chat box intercepts the message and prints the current blocked count or refreshes the local lists in the BepInEx log console.

## Configuration (`com.steamblocksync.plugin.cfg`)
- `PersonalBlacklist -> Enabled` (default: `true`): Enable kicking players from your synced Steam blocked list.
- `PersonalBlacklist -> AutoSyncSteam` (default: `true`): Sync your Steam blocked list when the main menu loads.
- `CustomBlacklist -> Enabled` (default: `false`): Enable kicking SteamID64s listed in `BepInEx/config/SteamBlockSync/custom_blacklist.txt`.
- `Protection -> AutoKick` (default: `true`): Automatically kick matching players when they join your hosted lobby.
