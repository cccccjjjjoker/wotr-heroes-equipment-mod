using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Kingmaker;
using Kingmaker.UnitLogic;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Classes.Spells;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.Localization;
using Kingmaker.Localization.Shared;
using Kingmaker.RuleSystem.Rules.Abilities;
using Kingmaker.UnitLogic.Abilities;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using Kingmaker.UnitLogic.ActivatableAbilities;
using Kingmaker.UnitLogic.Commands;
using Kingmaker.UnitLogic.Commands.Base;
using Kingmaker.Utility;
using TurnBased.Controllers;
using UnityModManagerNet;
using CommandType = Kingmaker.UnitLogic.Commands.Base.UnitCommand.CommandType;
using ResultType = Kingmaker.UnitLogic.Commands.Base.UnitCommand.ResultType;

namespace HeroesEquipmentMod
{
    public sealed class Settings : UnityModManager.ModSettings
    {
        public bool EnableChainCasting = true;
        public int StaffEffects = 2;
        public bool IndexTintItems = true;
        public bool FilterEquipmentEvents = true;
        public bool ReuseCombatBuffers = true;
        public bool EventDrivenLocalization = true;
        public bool ReusePreviewScores = true;

        public override void Save(ModEntry entry) => Save(this, entry);
    }

    internal static class ChainCasting
    {
        internal const string TierId = "4d9340136b3a5e10840d90ae968f2898";
        private const string LegacyId = "HeroesEquipmentChainCasting";
        private static Settings settings = new();
        internal static Settings Options => settings;
        private static ModEntry legacy;
        private static bool warned;
        private static readonly BlueprintGuid SetFeature = BlueprintGuid.Parse(TierId);
        private static readonly Dictionary<UnitEntityData, ChainWindow> Windows = new();
        private static readonly ConditionalWeakTable<UnitUseAbility, ChainWindow> FreeCommands = new();
        [ThreadStatic] private static bool checkingNativeAction;
        [ThreadStatic] private static CastAttempt currentCast;

        private sealed class CastAttempt
        {
            public CastAttempt Parent;
            public AbilityData Spell;
            public ChainWindow Reservation;
            public bool Priming;
            public bool Succeeded;
            public bool Spent;
        }

        internal static bool Allowed(bool main, bool setting, bool standaloneActive) =>
            main && setting && !standaloneActive;

        internal static bool Enabled => Allowed(Main.Enabled, settings?.EnableChainCasting == true, legacy?.Active == true);

        // LichMythicSpelllist also contains a regular spell. Match the exclusive blueprints only,
        // including when the caster has merged spellbooks.
        private static readonly HashSet<BlueprintGuid> LichSpells = new()
        {
            BlueprintGuid.Parse("bbbcaa880ac0fa0479ce3ee8ac937d50"), // CorruptedBlood
            BlueprintGuid.Parse("921ed6a6751d71140b4e75ab7bcb9890"), // MasteryOfFlesh
            BlueprintGuid.Parse("9c2c85a3782af804880c81c1712e3a7b"), // PowerFromDeath
            BlueprintGuid.Parse("0e633cc133207a849915e4d15dec8410"), // ConsumeUndead
            BlueprintGuid.Parse("e9c9a61b81a297942a326c91da2af8ca"), // EyesOfTheBodak
            BlueprintGuid.Parse("81ac91fe92240a8478b5d2512c9fbec2"), // VampiricBlade
            BlueprintGuid.Parse("cc51242ff01192b49a2e25adf096e2d0"), // BoneExplosion
            BlueprintGuid.Parse("1098095d7a88c6747aee67f8d449fa06"), // DenyDeath
            BlueprintGuid.Parse("291524731e8b8f440b44915be833ae07"), // Exsanguinate
            BlueprintGuid.Parse("de5f875a5f98d99459e45e6af8ce5dcd"), // Repurpose
            BlueprintGuid.Parse("0093fc0098c984c43ac239d1211d1311"), // BoneShield
            BlueprintGuid.Parse("d6b8099f8c7be8f4492b14da84dc06d4"), // FalseGrace
            BlueprintGuid.Parse("7bd52a86498c7854ebe99bc3cfb85bfe"), // SiphonLife
            BlueprintGuid.Parse("e346cc550c5bfdf428faa7cdb4849d8e"), // SiphonTime
            BlueprintGuid.Parse("2abf1b69cec760d4ebc73d5ce8d79f0a"), // BlessingOfUnlife
            BlueprintGuid.Parse("edf6e91ca5a468849b8326bcc9c569b2"), // FeastOfBlood
            BlueprintGuid.Parse("a9dbff7a630003d4eafa6c9dd203cb7e"), // RestoreUndead
            BlueprintGuid.Parse("ca8bc7d438e6b004a87222f3c32572f2"), // BoneSpearConjure
            BlueprintGuid.Parse("0d820abda7693a9418546a47eea62ea2"), // DomainOfTheHungryFlesh
            BlueprintGuid.Parse("41e229444616fc045a9da02f19e47f76"), // EmbraceOfDeath
            BlueprintGuid.Parse("6fd7bdd6dfa9dd943b36d65faf97ac41"), // CorruptMagic
            BlueprintGuid.Parse("a5481866babd5214bb3ccf0710fe4d20"), // FlayForPurpose
            BlueprintGuid.Parse("5c377ad96e3fc4f4d9b74eba9d38f4f8"), // NegativeEruption
            BlueprintGuid.Parse("7d721be6d74f07f4d952ee8d6f8f44a0"), // AbsoluteDeath
            BlueprintGuid.Parse("24067ba8e0e69a14e83ff397826f6c6d"), // DoomOfServitude
            BlueprintGuid.Parse("cc74245ba989480488925214dd925100"), // PitOfDespair
            BlueprintGuid.Parse("16c3fe873538010459a8a3fd61304825"), // DeathRealm
        };

        internal static bool IsLichSpell(BlueprintGuid id) => LichSpells.Contains(id);

        internal static bool Eligible(int channel, bool divine) => channel is 0 or 1 || (channel == 2 && divine);

        // Active charges always belong to the native pool. Save only spent uses while unequipped.
        private static readonly BlueprintGuid[] Pools = Array.ConvertAll(new[] {
            "8d8a8e7b0698518ea78a74160269a618", "00e6e11c10d95075b552be9a70cd1298",
            "092eec78c4a15d6ca13563329c6c766a" }, id => BlueprintGuid.Parse(id));
        private static readonly BlueprintGuid[] Abilities = Array.ConvertAll(new[] {
            "6b68cd04982f59c3acb2f0f2fa8509e3", "87561d0584fc5618b3afa2781067ba4c",
            "4644109bfcda5153a40fb44f51d721c7" }, id => BlueprintGuid.Parse(id));
        private static readonly string[] Toggles = { "GraveChainBuff", "ArcaneChainBuff", "DivineChainBuff" };

        internal static int Channel(BlueprintGuid ability)
        {
            for (int i = 0; i < Abilities.Length; i++)
                if (Abilities[i] == ability) return i;
            return -1;
        }
        private static string SpentKey(UnitEntityData unit, int i) =>
            $"HeroesEquipmentMod.037.chain.{unit.UniqueId}.{i}";

        internal static void Rest(UnitEntityData unit)
        {
            if (Game.Instance?.Player?.SettingsList is not { } settings) return;
            for (int i = 0; i < Pools.Length; i++) settings.Remove(SpentKey(unit,i));
        }
        private static bool Qualified(UnitEntityData unit, int i) => i switch
        {
            0 => Resonance.Live(unit, SetFeature),
            1 => Resonance.At(unit, 2, 10),
            _ => Resonance.At(unit, 8, 6)
        };

        internal static void Sync(UnitEntityData unit)
        {
            for (int i = 0; i < 3; ++i)
            {
                var pool = ResourcesLibrary.TryGetBlueprint<BlueprintAbilityResource>(Pools[i]);
                if (pool == null) continue;
                bool has = unit.Resources.ContainsResource(pool);
                if (Qualified(unit, i))
                {
                    if (has) continue;
                    unit.Resources.Add(pool, true);
                    var settings = Game.Instance.Player.SettingsList;
                    var key = SpentKey(unit,i);
                    if (settings.TryGetValue(key, out var saved) && int.TryParse(saved?.ToString(), out int spent) && spent > 0)
                        unit.Resources.Spend(pool, Math.Min(spent, unit.Resources.GetResourceAmount(pool)));
                    settings.Remove(key);
                }
                else
                {
                    if (Windows.TryGetValue(unit, out var window) && window.Channel == i) window.Expire();
                    if (has)
                    {
                        // The tier's bonus is already detached when reconciling a downgrade.
                        int spent = Math.Max(0, 3 + unit.Progression.MythicLevel - unit.Resources.GetResourceAmount(pool));
                        if (spent > 0) Game.Instance.Player.SettingsList[SpentKey(unit,i)] = spent;
                        unit.Resources.Remove(pool);
                    }
                    if (Resonance.LiveFact(unit, Resonance.Effect(Toggles[i])) is { } buff)
                        unit.Descriptor.RemoveFact(buff);
                }
            }
        }

        private static bool Active(UnitEntityData unit, int channel, AbilityData spell) =>
            Eligible(channel, SacredArms.Divine(spell.Spellbook)) && Qualified(unit, channel)
            && Resonance.Live(unit, Resonance.Effect(Toggles[channel]));

        internal static bool DivineFollow(AbilityData spell) =>
            currentCast?.Reservation?.Channel == 2 && currentCast.Spell == spell && Resonance.At(spell.Caster.Unit, 8, 10);

        private static void Prime(UnitEntityData unit, AbilityData spell, object turn, TimeSpan now)
        {
            Windows.TryGetValue(unit, out var window);
            // Prefer the restricted divine toggle on divine spells. All channels share one round lock.
            for (int i = 2; i >= 0; --i)
            {
                if (!Active(unit, i, spell)) continue;
                var pool = ResourcesLibrary.TryGetBlueprint<BlueprintAbilityResource>(Pools[i]);
                bool free = i == 1 && window?.ArcaneUsed != true && Resonance.At(unit, 2, 12);
                if (pool == null || !unit.Resources.ContainsResource(pool) || !free && unit.Resources.GetResourceAmount(pool) < 1) continue;
                window ??= Windows[unit] = new ChainWindow();
                if (!window.Offer(turn, now)) return;
                window.Channel = i;
                if (i == 1) window.ArcaneUsed = true;
                if (!free) unit.Resources.Spend(pool, 1);
                return;
            }
        }

        internal static void Initialize(ModEntry entry)
        {
            settings = UnityModManager.ModSettings.Load<Settings>(entry) ?? new Settings();
            entry.OnGUI = DrawSettings;
            entry.OnSaveGUI = mod => settings.Save(mod);
            // LoadAfter puts the add-on after us. Presence alone does not mean active.
            legacy = UnityModManager.FindMod(LegacyId);
            UnityModManager.toggleModsListen += OnModChanged;
            Refresh();
        }

        private static void OnModChanged(ModEntry mod, bool active)
        {
            if (mod?.Info?.Id != LegacyId) return;
            legacy = mod;
            Refresh();
        }

        internal static void Refresh()
        {
            bool conflict = legacy?.Active == true;
            if (conflict && !warned)
                Main.ModEntry.Logger.Warning("请关闭独立版「冥法连咏」并重启游戏。Disable standalone HeroesEquipmentChainCasting and restart. Built-in casting is suspended.");
            warned = conflict;
            if (!Enabled)
                foreach (var window in Windows.Values) window.Expire();
            Resonance.RefreshChainText();
        }

        private static void DrawSettings(ModEntry entry)
        {
            bool zh = LocalizationManager.CurrentPack?.Locale == Locale.zhCN;
            bool next = UnityEngine.GUILayout.Toggle(settings.EnableChainCasting,
                zh ? "启用三系连咏" : "Enable Chain Casting");
            UnityEngine.GUILayout.Label(zh
                ? "在角色能力栏开启冥法、奥术或神谕连咏。三系共用每轮一次的限制，神术优先使用神谕连咏。"
                : "Enable a toggle on the action bar. All three share one use per round. Divine spells prefer Divine Chain Casting.");
            if (legacy?.Active == true)
                UnityEngine.GUILayout.Label(zh ? "请关闭独立版「冥法连咏」并重启游戏。" : "Disable the standalone add-on and restart the game.");
            StaffEffects.Draw(settings, entry, zh);
            Arsinoe.Draw(zh);
            CodexPanel.Draw(zh);
            if (next == settings.EnableChainCasting) return;
            settings.EnableChainCasting = next;
            Refresh();
            settings.Save(entry);
        }

        internal static void ResetCombat() => Windows.Clear();

        private static bool SpellbookSpell(AbilityData spell)
        {
            return spell?.Blueprint?.Type == AbilityType.Spell
                && spell.SourceItem == null && spell.Spellbook != null && spell.StickyTouch == null;
        }

        private static bool CombatMoment(UnitEntityData unit, out object turn, out TimeSpan now)
        {
            turn = null;
            now = default;
            if (!Enabled || unit == null || !unit.IsPlayerFaction || !unit.IsInCombat)
                return false;

            var game = Game.Instance;
            if (game?.Player?.IsInCombat != true)
                return false;

            now = game.TimeController.GameTime;
            if (!CombatController.IsInTurnBasedCombat())
                return true;

            var current = game.TurnBasedCombatController?.CurrentTurn;
            if (current == null || current.Status != TurnController.TurnStatus.Acting
                || (!ReferenceEquals(current.Rider, unit) && !ReferenceEquals(current.Mount, unit)))
                return false;

            turn = current;
            return true;
        }

        private static ChainWindow Ready(AbilityData spell)
        {
            if (Windows.Count == 0 || !Enabled || spell == null) return null;
            var unit = spell.Caster?.Unit;
            if (unit == null || !Windows.TryGetValue(unit, out var window) || !window.Pending || !SpellbookSpell(spell)
                || !CombatMoment(unit, out var turn, out var now)
                || !window.IsAvailable(turn, now) || !Active(unit, window.Channel, spell))
                return null;

            return window;
        }

        private static void ActionTypePostfix(AbilityData __instance, ref CommandType __result)
        {
            if (__result == CommandType.Standard && HeroesEquipmentExpansion.ExpansionMechanics.SwiftWord(__instance))
                __result = CommandType.Swift;
            if (Windows.Count != 0 && !checkingNativeAction && __result != CommandType.Free && Ready(__instance) != null)
                __result = CommandType.Free;
        }

        private static void CommandCreated(UnitUseAbility __instance, CommandType __0, AbilityData __1)
        {
            if (__0 != CommandType.Free || __1 == null || __instance.Cutscene)
                return;

            var window = Ready(__1);
            if (window == null)
                return;

            checkingNativeAction = true;
            try
            {
                if (__1.RuntimeActionType != CommandType.Free)
                    FreeCommands.Add(__instance, window);
            }
            finally
            {
                checkingNativeAction = false;
            }
        }

        private static bool BeginCast(UnitUseAbility __instance, ref ResultType __result, out CastAttempt __state)
        {
            __state = null;
            var spell = __instance.Ability;
            var unit = __instance.Executor;
            if (FreeCommands.TryGetValue(__instance, out var window))
            {
                if (__instance.Cutscene || !ReferenceEquals(unit, spell?.Caster?.Unit) || !ReferenceEquals(Ready(spell), window) || !CombatMoment(unit, out var turn, out var now)
                    || !window.TryReserve(turn, now))
                {
                    __result = ResultType.Fail;
                    return false;
                }
                __state = new CastAttempt { Parent = currentCast, Spell = spell, Reservation = window };
            }
            else if (Enabled && !__instance.Cutscene && SpellbookSpell(spell)
                && ReferenceEquals(unit, spell.Caster?.Unit) && !spell.IsChildSpell
                && CombatMoment(unit, out _, out _))
            {
                __state = new CastAttempt { Parent = currentCast, Spell = spell, Priming = true };
            }

            if (__state != null)
                currentCast = __state;
            return true;
        }

        private static void RecordCast(RuleCastSpell __instance)
        {
            var cast = currentCast;
            if (cast == null || __instance.IsCutscene || !ReferenceEquals(cast.Spell, __instance.Spell) || __instance.IsDuplicateSpellApplied)
                return;

            cast.Succeeded = __instance.Success;
            cast.Spent = __instance.Success || __instance.ShouldSpendResource;
        }

        private static Exception EndCast(UnitUseAbility __instance, CastAttempt __state, Exception __exception)
        {
            if (__state == null)
                return __exception;

            currentCast = __state.Parent;
            __state.Reservation?.Finish(__state.Spent);
            var unit = __instance.Executor;
            if (__exception == null && __state.Priming && __state.Succeeded
                && CombatMoment(unit, out var turn, out var now))
            {
                Prime(unit, __state.Spell, turn, now);
            }
            return __exception;
        }

        [HarmonyPatch(typeof(AbilityData), nameof(AbilityData.ActionType), MethodType.Getter)]
        private static class ActionCost
        {
            [HarmonyPriority(Priority.Last)]
            static void Postfix(AbilityData __instance, ref CommandType __result) =>
                ActionTypePostfix(__instance, ref __result);
        }

        [HarmonyPatch(typeof(UnitUseAbility), MethodType.Constructor,
            new Type[] { typeof(CommandType), typeof(AbilityData), typeof(TargetWrapper) })]
        private static class Command
        {
            static void Postfix(UnitUseAbility __instance, CommandType __0, AbilityData __1) =>
                CommandCreated(__instance, __0, __1);
        }

        [HarmonyPatch(typeof(UnitUseAbility), "OnAction", new Type[] { })]
        private static class Execute
        {
            static bool Prefix(UnitUseAbility __instance, ref ResultType __result, out CastAttempt __state) =>
                BeginCast(__instance, ref __result, out __state);

            static Exception Finalizer(UnitUseAbility __instance, CastAttempt __state, Exception __exception) =>
                EndCast(__instance, __state, __exception);
        }

        [HarmonyPatch(typeof(RuleCastSpell), nameof(RuleCastSpell.OnTrigger),
            new Type[] { typeof(Kingmaker.RuleSystem.RulebookEventContext) })]
        private static class CastResult
        {
            static void Postfix(RuleCastSpell __instance) => RecordCast(__instance);
        }

        // SpendType.None suppresses automatic charge consumption on toggle-on, which also makes
        // vanilla ActivatableAbility.ResourceCount return null; expose the live pool count for UI badges.
        [HarmonyPatch(typeof(ActivatableAbility), nameof(ActivatableAbility.ResourceCount), MethodType.Getter)]
        private static class ResourceBadge
        {
            static void Postfix(ActivatableAbility __instance, ref int? __result)
            {
                if (__result != null || !Main.Enabled || __instance?.Blueprint == null) return;
                int i = Channel(__instance.Blueprint.AssetGuid);
                if (i < 0) return;
                var unit = __instance.Owner?.Unit;
                var pool = unit == null ? null : ResourcesLibrary.TryGetBlueprint<BlueprintAbilityResource>(Pools[i]);
                if (pool == null) return;
                if (!unit.Resources.ContainsResource(pool) && Qualified(unit, i)) Sync(unit);
                if (unit.Resources.ContainsResource(pool))
                    __result = Math.Max(0, unit.Resources.GetResourceAmount(pool));
            }
        }
    }
}
