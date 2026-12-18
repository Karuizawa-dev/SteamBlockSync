# SteamBlockSync

A host-only Lethal Company mod that syncs your personal Steam blocked communication list and prevents those blocked users from joining your hosted lobbies.

## Features
- **Steam Block Sync (Enabled by default):** Reads your local Steam blocked users list on startup and blocks them from joining your hosted lobbies.
- **Optional Local Custom Blacklist (Disabled by default):** Hosts can optionally enable `CustomBlacklist` in the BepInEx config and add their own SteamID64s to `BepInEx/config/SteamBlockSync/custom_blacklist.txt`.
- **In-Game Refresh Command:** Type `/sbs` in chat to check status, or `/sbs r` to refresh your Steam block list and local custom list.
