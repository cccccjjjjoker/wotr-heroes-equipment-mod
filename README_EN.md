# Heroes of Might and Magic Equipment

[简体中文](README.md) | English

An equipment expansion mod for *Pathfinder: Wrath of the Righteous* inspired by the *Heroes of Might and Magic* series. Includes both English and Simplified Chinese localization.

**[Download v0.3.6.1 for UMM](https://github.com/cccccjjjjoker/wotr-heroes-equipment-mod/releases/download/v0.3.6.1/HeroesEquipmentMod-0.3.6.1.zip)** · [Release notes](https://github.com/cccccjjjjoker/wotr-heroes-equipment-mod/releases/tag/v0.3.6.1)

## Resonance guide and weapon fixes

This patch adds the missing in-hand enchantment effects for Shroomwood Bow, Armageddon's Blade, Titan Storm Fauchard, Titan's Gladius, Blackshard of the Dead Knight, and Sword of Judgement. Damage, critical hits and activation conditions are unchanged.

Open UMM (Ctrl + F10) and expand “Resonance and equipment sources” in the mod settings. Filter by set, act or keyword. Choose a set to see every tier. At the main menu you can look up vendors. After loading a save you can also see who wears each item or whether it is in inventory or a shared stash. Select “Refresh ownership” after buying or changing gear.

This build also corrects bonus damage displays for 13 weapons and preserves elemental enchantments on three scaling weapons at tiers IV and V. Cleansing uses the game’s combat log. Wilcer’s stock no longer lists the internal armor component of Celestial Shield as a separate item.

[Latest release](https://github.com/cccccjjjjoker/wotr-heroes-equipment-mod/releases/latest) · [All Releases](https://github.com/cccccjjjjoker/wotr-heroes-equipment-mod/releases) · [Changelog (ZH)](CHANGELOG.md) · [Item List & Vendors (ZH)](docs/equipment-035.md)

---

## Overview

This mod adds classic artifacts and weapons from *Heroes of Might and Magic* to *Pathfinder: Wrath of the Righteous*, distributed across merchants from the Prologue through the late game.

- **153 Items with Custom Icons**: Includes 32 Ashan Dynasty weapons that scale with character level, alongside weapons, armor, shields, accessories, and quick-slot items for martial, caster, ranged, and support builds.
- **Set Resonance & Tooltip Preview**: Combine items from 10 sets to unlock 44 tiers of bonuses. Shop and inventory tooltips display active and inactive tiers directly (filled vs. hollow diamonds; items in inactive weapon sets show previews without granting points).
- **Custom Visuals**: Core weapons, shields, headwear, and armor feature dedicated icons, 3D models, or custom tints.
- **Configurable Options**: Built-in toggles (such as Necromancy Chain Casting) can be managed from the Unity Mod Manager menu (`Ctrl + F10`).

---

## Installation & Updating

**Requirement**: [Unity Mod Manager (UMM)](https://www.nexusmods.com/site/mods/21)

### Fresh Install

1. Exit the game and download [HeroesEquipmentMod-0.3.6.1.zip](https://github.com/cccccjjjjoker/wotr-heroes-equipment-mod/releases/download/v0.3.6.1/HeroesEquipmentMod-0.3.6.1.zip).
2. Extract into the game’s `Mods/` folder. The single `HeroesEquipmentMod/` folder contains Info.json, HeroesEquipmentMod.dll, blueprints/, data/ and AssetBundles/.
3. Launch the game, open the UMM menu (`Ctrl + F10`), and confirm `Heroes of Might and Magic Equipment` shows version `0.3.6.1` and is enabled.

### Updating

- To update from 0.3.x, exit the game, back up your saves and mod folder, then extract into Mods/ over the existing package. Keep Settings.xml. The loader ignores any old Expansion/ subfolder left inside the main package.
- **Migrating from older split-package versions / Rollback**:

<details>
<summary>Show legacy migration & rollback steps</summary>

- **Legacy dual-package migration**: Back up your saves, mod folders, and `Settings.xml`. Remove the old main package, disable the standalone `HeroesEquipmentExpansion` in UMM and restart (or remove its folder), then install the current unified package. Make sure only one main package is active in UMM.
- **Standalone Chain Casting mod**: Disable `HeroesEquipmentChainCasting` and restart the game. When both are active, the built-in chain casting pauses automatically.
- **Rollback**: Exit the game, remove the new version, and restore your backed-up mod folder, settings, and pre-update saves ([v0.3.0](https://github.com/cccccjjjjoker/wotr-heroes-equipment-mod/releases/tag/v0.3.0) / [v0.3.4.1](https://github.com/cccccjjjjoker/wotr-heroes-equipment-mod/releases/tag/v0.3.4.1)).

</details>

---

## Compatibility

- **Save Compatibility**: All `0.3.x` releases preserve existing item and blueprint GUIDs, allowing upgrades on existing saves (backing up saves beforehand is still recommended).
- **WeaponFocusPlus / FeatTaxStandalone**: Set-granted weapon feats and prerequisite feats check existing facts and weapon groups to avoid duplicate stacking.
- **TabletopTweaks-Base**: Optional. *Staff of Oblivion*'s *Mage's Disjunction* requires resources from `TabletopTweaks-Base`; *Dispel Magic* and *Greater Dispel Magic* work without it.
- **Major Overhauls (e.g. WorldCrawl)**: Can be loaded together, though interactions involving spell slot restoration, automatic metamagic, and bonus attacks may need in-game verification.

---

## Advanced Settings & Building

<details>
<summary>Performance Troubleshooting Flags (Settings.xml)</summary>

All flags below default to `true`. To isolate a compatibility or display issue, exit the game, set the relevant key to `false` in `Mods/HeroesEquipmentMod/Settings.xml`, and restart (missing keys default to `true`):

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
