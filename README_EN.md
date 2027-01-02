# Heroes of Might and Magic Equipment

**0.3.8.3** · [Latest release](https://github.com/cccccjjjjoker/wotr-heroes-equipment-mod/releases/latest) · [Changelog](CHANGELOG.md)

[简体中文](README.md) | English

[![Game Version](https://img.shields.io/badge/WotR-2.7.0x-blue.svg)](https://store.steampowered.com/app/1184370/Pathfinder_Wrath_of_the_Righteous/)
[![Mod Loader](https://img.shields.io/badge/Loader-UMM%20%2B%20Harmony-orange.svg)](https://www.nexusmods.com/site/mods/21)
[![Latest Release](https://img.shields.io/github/v/release/cccccjjjjoker/wotr-heroes-equipment-mod?color=brightgreen&label=Release)](https://github.com/cccccjjjjoker/wotr-heroes-equipment-mod/releases/latest)
[![Total Downloads](https://img.shields.io/github/downloads/cccccjjjjoker/wotr-heroes-equipment-mod/total?color=purple&label=Downloads)](https://github.com/cccccjjjjoker/wotr-heroes-equipment-mod/releases)
[![Language](https://img.shields.io/badge/Lang-%E7%AE%80%E4%B8%AD%20%2F%20EN-lightgrey.svg)](README.md)

[![Download Latest Release](https://img.shields.io/badge/Download-Latest%20Release-blue?style=for-the-badge)](https://github.com/cccccjjjjoker/wotr-heroes-equipment-mod/releases/latest) [![All Releases](https://img.shields.io/badge/GitHub-Releases-24292e?style=for-the-badge)](https://github.com/cccccjjjjoker/wotr-heroes-equipment-mod/releases)

[Latest release notes](https://github.com/cccccjjjjoker/wotr-heroes-equipment-mod/releases/latest) · [Changelog (ZH)](CHANGELOG.md) · [Item List & Vendors (ZH)](docs/equipment-035.md)

This mod brings **158 artifacts, weapons, shields, and armor pieces** from the *Heroes of Might and Magic* series into *Pathfinder: Wrath of the Righteous* — including **32 level-scaling Ashan Dynasty weapons**, **10 themed equipment sets**, custom icons, standalone 3D models, custom armor/weapon tints, and a built-in bilingual (English / Simplified Chinese) item codex in the UMM menu (`Ctrl + F10`).

> [!WARNING]
> **Once a game is saved with this mod enabled, keep the mod installed to load that save.** Back up your saves and `Mods/HeroesEquipmentMod/Settings.xml` before installing or updating.

> [!TIP]
> Available via [ModFinder](https://github.com/Pathfinder-WOTR-Modding-Community/ModFinder) under `Heroes of Might and Magic Equipment` for one-click install and updates. Press `Ctrl + F10` in-game to search vendor locations for all 158 items by chapter or keyword.

---

## 📊 Overview

| Category | Count | Details |
| --- | :---: | --- |
| **Ashan Dynasty Weapons** | `32` | 15 staves + 17 blades that scale and awaken with character level, with standalone 3D models |
| **Classic Artifacts & Weapons** | `25` | Swords, axes, polearms, scythes, staves, bows, and crossbows across Prologue to late-game vendors |
| **Equipment Sets & Relics** | `10 sets + relics` | 158 total items with custom icons, custom tints, and hidden synergies to discover in-game |
| **Codex & Localization** | `EN / ZH-CN` | Built-in read-only vendor codex in the UMM menu with chapter and keyword filtering |

### Set resonance

Each tier takes effect when you reach its point threshold. ◆ marks an active tier and ◇ an inactive one.

- **Top tiers** also require a core. For Armor of the Damned, Guardians of Heaven and Angelic Alliance, Warlord, Shadow Assassin, and Shantiri and Titan Regalia, wield a weapon worth at least 1 point in that set. For the other five sets, equip a core item from the set. Ribcage Armor is a core item for both King of the Undead and Armor of the Damned.
- **Weapons** count only in the active weapon set. Two melee weapons contribute up to 4 points per set combined. With a shield or any other setup, only the higher weapon value counts.
- **Linked items** contribute up to 3 points per set. In quick slots, the Tear of Asha and Shantiri Moon Disc each add 1 point to every set that already has points.

---

## 📦 Installation & Upgrading

**Requirement**: [Unity Mod Manager (UMM)](https://www.nexusmods.com/site/mods/21)

1. Exit the game and download the mod from [Latest Release](https://github.com/cccccjjjjoker/wotr-heroes-equipment-mod/releases/latest).
2. Drop the zip into the UMM **Mods** tab, or extract it into the game’s `Mods/` directory so that `Mods/HeroesEquipmentMod/` contains `Info.json` and `HeroesEquipmentMod.dll`.
3. Launch the game and press `Ctrl + F10` to confirm the mod is enabled. Keep your existing `Settings.xml` when updating from `0.3.x`.

<details>
<summary>Migrating from older split-package versions / Rollback</summary>

- **Legacy dual-package migration**: Back up your saves, mod folders, and `Settings.xml`. Remove the old main package, disable the standalone `HeroesEquipmentExpansion` in UMM and restart (or remove its folder), then install the unified package.
- **Standalone Chain Casting mod**: Disable `HeroesEquipmentChainCasting` and restart. When both are active, the built-in chain casting pauses automatically.
- **Rollback**: Exit the game, remove the new version, and restore your backed-up mod folder, settings, and pre-update saves ([v0.3.0](https://github.com/cccccjjjjoker/wotr-heroes-equipment-mod/releases/tag/v0.3.0) / [v0.3.4.1](https://github.com/cccccjjjjoker/wotr-heroes-equipment-mod/releases/tag/v0.3.4.1)).

</details>

---

## ⚔️ Weapons

57 weapons distributed across merchants from the Prologue through the late game (browse vendor locations in-game via the UMM codex):

* **Ashan Dynasty Weapons (32)** — scale and awaken with character level, with standalone 3D models
  * **Staves (15)**: Staff of the Netherworld, Staff of Sandro, Thunder Staff, Heartrending Song, Staff of Crystal Roses, Will of Urgash, Soulreaver Staff, Dragonbone Staff, Batu's Totem, Staff of the Tides, Nameless Staff, The Oblivion, Staff of Sar-Aggreth, Staff of Asha's Eightfold, Staff of Cleansing
  * **Blades (17)**: Sword of the Griffin, Sword of the Wolf, Iron Feather, Angelic Alliance, Souldrinker, Blade of Binding, Edge of Chaos, Arachne, Sword of Whistlebone, Malathua's Cleaver, Sword of the Pirate King, Silksword of the Kirin, Perfect Silksword, Assassin's Blade, Edge of Balance, Sword of Nemesis, Dragon Flame Tongue
* **Classic Artifacts & Weapons (25)**
  * **Melee Weapons**: Armageddon's Blade, Titan's Gladius, Sword of Judgement, Blackshard of the Dead Knight, Moonblade, Axe of the Mountain Lords, Minotaur's Axe, Shadow Axe, Knight's Honor, Titan Storm Fauchard, Avatar of War, Elrath's Judgment Glaive, Titan's Trident, Hollow Reaper's Scythe, Crimson Scythe
  * **Staves**: Celestial Staff, Staff of Sar-Issus
  * **Bows & Crossbows**: Unicorn Horn Bow, Centaur's Bow, Emerald Yumi, Shroomwood Bow, Marksman's Crossbow, Dwarven Crossbow, Ideal Crossbow, Pirate Crossbow

---

## 🛡️ Equipment Sets & Artifacts

10 themed equipment sets plus classic standalone artifacts (discover hidden synergies in-game):

* **King of the Undead**: Cloak of Sandro, Cloak of the Lich, Libram of Last Rites, Boots of the Walking Dead, Hourglass of Order, Necromancer's Chasuble, Ring of the Unrepentant, Amulet of Necromancy, Heart of Darkness, Blood Scarf, Skull Ring, Ribcage Armor, Bone Boots, Ring of Conjuring
* **Armor of the Damned**: Bone Spaulders, Spiders Helm, Shadowsteel Armor
* **Magister and Prophet**: Crystal Eyeglass, Sandals of the Prophet, Gauntlets of the Archmage, Archmage's Codex, Supreme Crown of the Magister, Robe of Sar-Issus
* **Guardians of Heaven and Angelic Alliance**: Crest of Courage, Crest of Honor, Lion's Shield, Celestial Shield, Flamegold Shield, Guardian's Helm, Guardian's Breastplate, Cloak of Elrath, Sun Cross, Armor of the Legendary Hero
* **Warlord**: Amulet of the Jaguar, Crag Hack's Helmet, Belt of Primal Rage, Gauntlets of the Cyclops, Gauntlets of the Minotaur, Bracers of the Avenger, Dwarven Shield, Shackles of the Last Man, Legion's War Banner, Legion's War Drums, Legion's War Horn
* **Shadow Assassin**: Cloak of Darkness, Shadow Double, Vial of Poison, Assassin's Gloves, Assassin's Boots, Assassin's Mask, Ring of Celerity, Pirate Armor
* **Dragon’s Blessing**: Dragon Eye Pendant, Dragonscale Armor, Helmet of the Naga Lord, Cloak of Shalassa, Cloak of Arkath, Cloak of Malassa, Cloak of Ylath, Elemental Ring, Cup of Thunder, Lifeblood Pendant
* **Elven Archer**: Cloak of Sylanna, All-Seeing Crown, Boots of the Wayfarer, Ring of Swiftness, Sea Elf's Charm, Winterwind Bracers, Four-Leaf Clover, Sextant of the Sea Elves, Kieran's Armor, Captain's Hat, Snatching Gloves, Treeborn Quiver
* **Prophet of the Word**: Robe of the Prophet, Angelic Voice, Spaulders of the Prophet, Humble Coif of the Prophet, Sandals of the Blessed, Libram of the Prophet
* **Shantiri and Titan Regalia**: Shantiri Titan Plate, Gauntlets of the Giant Slayer, Thunderblade's Helmet, Ring of Haste, Titan's Guardian Bracers, Horn of Plenty
* **Standalone Relics & Utility**: Tear of Asha, Shantiri Moon Disc, Dragon Skull, Tuidhana's Ashes, Sacred Seed, Madman's Mask, Mask of False Face, Bracelet of the Druid, Amber of Brythigga, Purse / Bag / Chest of Endless Gold, Boots of the Explorer, Dwarven Pickaxe, Golden Horseshoe

---

## 🧩 Compatibility

| Mod / Scope | Notes |
| --- | --- |
| **Save Compatibility (`0.3.x`)** | All `0.3.x` releases preserve item and blueprint GUIDs for safe in-place updates |
| **WeaponFocusPlus / FeatTaxStandalone** | Set-granted weapon feats and prerequisites deduplicate against existing facts and weapon groups |
| **TabletopTweaks-Base** | Optional: *The Oblivion*'s *Mage's Disjunction* uses resources from `TabletopTweaks-Base`; all other effects work standalone |
| **Major Overhauls (e.g. WorldCrawl)** | Compatible to load together; interactions involving spell slot restoration, metamagic, and extra attacks should be verified in-game |

---

## 🛠️ Advanced Settings & Building

<details>
<summary>Troubleshooting & Performance Flags (UMM Menu / Settings.xml)</summary>

- **Cast and targeting diagnostics (`EnableCastDiagnostics`, default `false`)**: Toggleable in the UMM menu (`Ctrl + F10`); leave off during normal play and enable only when troubleshooting casting or turn-based targeting issues.
- All performance flags below default to `true`. To isolate a compatibility or display issue, exit the game, set the relevant key to `false` in `Mods/HeroesEquipmentMod/Settings.xml`, and restart (missing keys default to `true`):

| Setting | Behavior when `false` |
| --- | --- |
| `IndexTintItems` | Compares helmet blueprint GUIDs directly while preserving tinting |
| `FilterEquipmentEvents` | Skips wearer pre-filtering and lets each rule evaluate directly |
| `ReuseCombatBuffers` | Allocates fresh temporary combat lists instead of pooling them |
| `EventDrivenLocalization` | Refreshes localization during periodic equipment checks |
| `ReusePreviewScores` | Allocates a new scoring object for each tooltip preview |

</details>

<details>
<summary>Building from Source</summary>

- Docs: [Development Notes (ZH)](docs/development.md) · [WotR API & Blueprint Index (ZH)](docs/wotr-index.md) · [Pre-0.3.0 Archive (ZH)](docs/README-before-0.3.0.md)
- Requirements: Windows, .NET SDK with C# 11 support, .NET Framework 4.8.1 Developer Pack, Python 3.10+, and a game installation with UMM.
- Run from the repository root (packaged zips are written to `dist/` without modifying your game directory):

```powershell
.\build.ps1 -GameManaged "<GameDir>\Wrath_Data\Managed"
```

</details>
