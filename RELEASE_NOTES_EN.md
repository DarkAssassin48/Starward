# Starward 0.19.5 fix mod

- Includes upstream fixes for repeated Genshin Impact cutscene downloads during maintenance and launching test clients with different executable names.
- Updates bindings while preserving the fork's adaptive Star Rail record and wish statistics layouts and localized duration units.
- Windows archives include the portable fork widget installer `Install-StarwardForkWidgets.bat`. Use `--check` to validate the package without installing it.

## Archive: Starward 0.19.4 fix mod

- Includes upstream Petit Planet announcements and Planet Card, the fullscreen cursor option, the HoYoverse Pass authorized launch fix, and HDD installation concurrency limits.
- Applies the upstream day-start correction to the fork's precise local-time aggregation and year picker.
- Preserves HoYoLAB scheduling, Nexus Anima, localization, Star Rail changes, and the separately signed Windows 11 widgets package.

## Archive: Starward 0.19.3 fix mod

- Includes the upstream game-update fixes and the Windows 11 Daily Note widget.
- Preserves the fork's HoYoLAB scheduling, Nexus Anima support, playtime calendar, localization, Star Rail interface changes, and warp statistics.
- HoYoverse Pass sign-in still uses the upstream implementation.

## Archive: Starward 0.19.2 fix mod

- Includes the upstream fixes for international HSR `-10001`, Genshin HDR settings, and the Pass account display when switching games.
- Preserves the 0.19.1 fork features and fixes for legacy wish imports, startup backgrounds, saved-session selection, and the public Genshin manifest request.

## Archive: Starward 0.19.1 fix mod

- Based on [upstream Starward 0.19.1](https://github.com/Scighost/Starward/releases/tag/0.19.1), including its fixes for international sign-in, Honkai Impact 3rd pre-download, and playtime tracking.
- Uses only the upstream HoYoverse Pass implementation. The experimental hotfix remains in Git history and is not built.
- Retains Nexus Anima, HoYoLAB auto-refresh, the yearly playtime calendar, localized durations, HSR and gacha layout fixes, and Genshin spending-history URL compatibility.
- Preserves existing HoYoLAB auto-refresh settings and timestamps when migrating an older database. It does not recover settings lost in an earlier migration.

## Archive: Starward 0.18.2 fix mod

Based on the official **Starward 0.18.2** release.

## Ported modifications

- Fully ported HoYoLAB Toolbox automatic game-record refresh for Genshin Impact, Honkai: Star Rail and Zenless Zone Zero.
- Preserved independent per-game schedules: disabled, on startup, daily, weekly and monthly.
- Preserved manual refresh for one/all games, last/next refresh status, and the two-hour retry cooldown after failed scheduled attempts.
- Background refresh uses the API client associated with each role and does not change the state of the currently opened HoYoLAB Toolbox page.
- Expired HoYoLAB `cookie_token_v2` values are refreshed automatically through a saved `stoken_v2`, then the failed HSR calendar request is retried once.
- Preserved localized time units and related time-display fixes.
- Preserved Honkai: Star Rail record improvements: long-name wrapping, Pure Fiction and Apocalyptic Shadow buff cards, Fighting Spirit mechanism support, and related layout fixes.
- Preserved both new and legacy Genshin account spending-history URLs.
- Preserved gacha statistics layout fixes and related UI corrections.

## Starward 0.18.2 compatibility

- Preserved the official detailed playtime statistics, charts, merged official/Bilibili records, and elapsed-time display on the launch button.
- The new playtime button and statistics dialog keep the mod's localized duration units.
- Preserved the official 0.18.2 Shiyu Defense layout fix together with localized completion-time formatting.
- Preserved the official new Deadly Assault trial/adversity hard-mode support.
- Preserved the `HasHard`, `HardTotalScore`, `HardTotalStar` fields and their official database migration.
- Official 0.18.2 Crowdin resource files are not replaced by old versions. Auto-refresh text and time units use safe code fallbacks, including complete Russian fallbacks.
- All other official 0.18.2 files remain on the upstream version unless explicitly modified by the mod.

## Build verification

GitHub Actions successfully built all four configurations:

- Debug x64
- Release x64
- Debug ARM64
- Release ARM64

CI run: `33355533420`.
