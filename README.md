# CS2 Bot Improver - Windows Fairplay Edition

**v1.4.10-fairplay.8, 2026-12-29.** Independent maintenance of [ed0ard/CS2-Bot-Improver v1.4.10](https://github.com/ed0ard/CS2-Bot-Improver/releases/tag/v1.4.10), for local Windows bot matches.

The original pack provides the panel, runtime, native modules and cosmetics. This fork adds fair smoke/flash handling, actual grenade inventory and realistic throws, approximate hearing/spacing, humanized reactions and checked stuck recovery. Upstream game-mode behavior and improvements are retained.

## Latest update

Bots stalled on an active route can try two, four, then eight steps back and to the side, where clearance and ground support permit. After three unsuccessful attempts, they can move away from the obstruction and ask CS2 for a new route. This recovery applies across maps. `bot_crouch_recovery` reports the number of backoffs started and route recalculations requested.

The grenade module now selects map-specific lineups using the map-start event and checks the selection at round boundaries. Ancient Night can use Ancient's 505 recorded lineups when dedicated night records are unavailable. The existing inventory and throw-safety checks apply to these records. A local test on Ancient Night confirmed smoke, HE, flash and Molotov use.

The installer allows additional CounterStrikeSharp plugins in their own directories while keeping their files. Compatibility warnings identify plugins outside the Fairplay package.

Updates the audited Windows game binaries for CS2 build 2000954. The five guarded modules were rebuilt after static checks of their native signatures, patch locations and relevant engine and networking interfaces.

Stationary guards that keep looking into a nearby wall can receive a short look request toward a clear direction. The correction yields to combat, sound cues, smoke and planted-bomb play. A Vertigo test confirmed that the correction issued requests. Some wall-facing behavior can still occur.

`Start-CompatiblePanel.cmd` opens a companion Fairplay window that shows the installed version and checks for stable releases. When an update is available, close CS2 and the original panel, leave the Fairplay window open, and click **Update to…**. The updater downloads and verifies the release ZIP, then runs the installer with backup and restore support.

The five Fairplay modules and the installer accept new Steam build numbers when the audited game binaries are unchanged. The local update passed a game test on build 2000951.

Official **CSS 381, BotHider and BotController** supersede all our local native DLL adapters, including the voice-message fix. They are used unmodified. BotAI now uses official 1.9.1's JSON/overlap/memory-protection implementation. Its corrected planted-site getter is enabled; the old crash-safety exclusion is removed. Seven deliberate notice/fire/knowledge fairness exclusions remain. Only one data-only weapon-removal signature narrowing is still needed.

The new original mode cfgs and source-pinned catalog are included: 773 new stickers and 8 music kits. The accepted local rebase completed one full Inferno match, about 15 rounds.

## Install

1. Install **original v1.4.10 Windows with bundled CSS 381** first. Existing v1.4.9 Fairplay users must upgrade that original base, including native/API/shared/implementation files. The accepted local v1.4.10 integration already has them.
2. Extract the Fairplay Update ZIP outside the game. Installations without the Fairplay updater need this manual step once.
3. Close CS2/panel, run **Install.cmd** and select **game\csgo**.
4. Start the installed **Start-CompatiblePanel.cmd**, choose Bot Mode. Default population is 8v8 including humans.

Target: **Windows x64, audited 1.42.0.2 game binaries (builds 2000954 and 2000955), API 381** with exact dependencies. Native DLLs must match original v1.4.10; this release neither edits nor accepts the retired old adapters. A narrow gamedata text update accepts the original or exact corrected known data. Backups, settings/difficulty preservation, reinstall and restore are supported. See [installation](docs/INSTALLATION.md).

## Fairplay behavior

- Medium/High reaction profiles are humanized; our behavior no longer erases native perception/fire/surprise timers. Profile reaction values are not a guaranteed minimum notice-to-shot interval.
- Scripted grenades consume actually owned purchased/picked-up inventory, with release geometry/range/speed/heading/pitch/obstruction checks.
- Native flash blindness remains active; blind aim does not track live targets. Smoke concealment permits blind fire toward limited remembered/approximate information.
- Sound, movement and spacing assistance is bounded. Stuck recovery checks clearance and ground support, measures progress and gives native ladder movement priority.
- Official corrected T bomb-site getter is restored. Five CT/global knowledge shortcuts remain excluded; this is not a complete human bomb-search model.

## Diagnostics and validation

Detailed diagnostics are **off by default** and bounded. Counters remain available. Four loggers retain at most 8 MiB detail plus 1 MiB own errors when enabled; other software's logs have separate policies. No personal logs/dumps are included. See [diagnostics](docs/DIAGNOSTICS.md).

The private integration completed one full de_inferno match (about 15 rounds). Public managed modules have automated validation and disabled logging defaults, without a separate live acceptance. Every map/mode, another PC, Linux and dedicated/public servers are not validated. Navigation stalls/chance hits/unrelated crashes can remain. See [test results](docs/TEST-RESULTS.md) and [known issues](docs/KNOWN-ISSUES.md).

Cobblestone (`de_cbble`) ships with navigation, but this release does not add recorded grenade lineups for it. Grenade use also depends on stock, money, lineups and safety checks. Bot Mode uses -insecure; use Online mode for ordinary online play.

See [changes](CHANGELOG.md), [building](docs/BUILDING.md), [profiles](docs/REACTION-PROFILES.md), [behavior](docs/FAIR-AWARENESS.md), [compatibility](docs/NATIVE-COMPATIBILITY.md) and [attribution](NOTICE.md). Native/game/runtime/shared DLLs, the original panel and VPK assets are obtained separately. This is not an official Valve/upstream release.

The five guarded Fairplay modules and the installer check SHA-256 fingerprints of the audited Windows server, engine, networking, tier0 and schema binaries. A different Steam build number with identical audited binaries is accepted. Missing, unreadable or changed files stop the guarded modules before they register native hooks. This check covers those five modules and does not guarantee compatibility of the original pack's native components.
