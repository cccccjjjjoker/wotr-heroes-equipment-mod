using System;
using System.Collections.Generic;
using HarmonyLib;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Classes;
using Kingmaker.Blueprints.Classes.Spells;
using Kingmaker.Blueprints.Items.Components;
using Kingmaker.Items;
using Kingmaker.UnitLogic;

namespace HeroesEquipmentMod
{
    /// <summary>
    /// 《影钢护甲》(N13) 主方案三：保持 Heavy 重甲底材，有重甲熟练者正常可穿；
    /// 无重甲熟练者中，仅当穿戴者是“巫妖道途”或“持有可与巫妖合书的奥法书（动态兼容 SpellbookMerge）”时放行。
    /// 若需回退至备用方案二（纯蓝图全免熟练），将 Enabled 置 false（或由 manifest.json shadowsteel_scheme2 自动切换）。
    /// </summary>
    [HarmonyPatch(typeof(ItemEntityArmor), "CanBeEquippedInternal", new[] { typeof(UnitDescriptor) })]
    internal static class ShadowsteelArmorPatch
    {
        internal static bool Enabled = true;

        // emit.py guid_for("shadowsteel-armor", "item") 生成的真实 GUID（也可由 manifest 动态覆写）
        private static BlueprintGuid _shadowsteelArmorGuid = BlueprintGuid.Parse("ec15818295fe5149b8826824e39d30b3");

        // 原版实证 GUID（已从 blueprints.zip 核实）
        private static readonly BlueprintGuid LichMythicClassGuid = BlueprintGuid.Parse("5d501618a28bdc24c80007a5c937dcb7");
        private static readonly BlueprintGuid LichSpellbookGuid = BlueprintGuid.Parse("08a80074263809c4b9616aac05af90ae");
        private static readonly BlueprintGuid LichIncorporateFeatureGuid = BlueprintGuid.Parse("3f16e9caf7c683c40884c7c455ed26af");

        // 静态兜底原版 20 本可与巫妖合书的奥法法书 GUID（预解析为 BlueprintGuid，避免背包检查时反复分配字符串）
        private static readonly HashSet<BlueprintGuid> FallbackMergeSpellbookGuids = new HashSet<BlueprintGuid>
        {
            BlueprintGuid.Parse("5a38c9ac8607890409fcb8f6342da6f4"), // Wizard
            BlueprintGuid.Parse("5785f40e7b1bfc94ea078e7156aa9711"), BlueprintGuid.Parse("97cd3941ce333ce46ae09436287ed699"), // Thassilonian Trans/Necro
            BlueprintGuid.Parse("74b87962a97d56c4583979216631eb4c"), BlueprintGuid.Parse("05b105ddee654db4fb1547ba48ffa160"), // Thassilonian Illu/Evo
            BlueprintGuid.Parse("9e4b96d7b02f8c8498964aeee6eaef9b"), BlueprintGuid.Parse("cbc30bcc7b8adec48a53a6540f5596ae"), // Thassilonian Ench/Conj
            BlueprintGuid.Parse("58b15cc36ceda8942a7a29aafa755452"), // Thassilonian Abj
            BlueprintGuid.Parse("b3db3766a4b605040b366265e2af0e50"), BlueprintGuid.Parse("cc2052732997b654e93eac268a39a0a9"), // Sorcerer / Sage
            BlueprintGuid.Parse("cb9d75e5cb08572439a6b5cd562297a5"), BlueprintGuid.Parse("cb0be5988031ebe4c947086a1170eacc"), // Empyreal / Crossblooded
            BlueprintGuid.Parse("b897fe0947e4b804082b1a687c21e6e2"), BlueprintGuid.Parse("fb4e216b322d3924e9c7041016b46999"), // Accursed / LeyLine Witch
            BlueprintGuid.Parse("dd04f9239f655ea438976742728e4909"), // Witch
            BlueprintGuid.Parse("67b574abd845f3e42983ea6eb53a6f90"), BlueprintGuid.Parse("b242f991107095d41ae129f46ed5d97a"), // EldritchFont / Unlettered
            BlueprintGuid.Parse("33903fe5c4abeaa45bc249adb9d98848"), BlueprintGuid.Parse("3ed7e38dc8134af28e1a2b105f74fb7b"), // Arcanist / NatureMage
            BlueprintGuid.Parse("d09794fb6f93e4a40929a965b434070d"), // ExploiterWizard
        };

        private static BlueprintCharacterClass _cachedLichClass;
        private static BlueprintFeatureSelectMythicSpellbook _cachedMergeSelect;

        internal static void Init(ModData data)
        {
            if (data == null)
            {
                Enabled = true;
                return;
            }
            Enabled = !data.ShadowsteelUseFallbackScheme2;
            foreach (var item in data.Items)
            {
                if (item != null && string.Equals(item.Slug, "shadowsteel-armor", StringComparison.Ordinal)
                    && item.ItemGuid != BlueprintGuid.Empty)
                {
                    _shadowsteelArmorGuid = item.ItemGuid;
                    break;
                }
            }
        }

        private static void Postfix(ItemEntityArmor __instance, UnitDescriptor owner, ref bool __result)
        {
            if (__result || !Enabled || !Main.Enabled || __instance?.Blueprint == null || owner == null)
                return;
            if (__instance.Blueprint.AssetGuid != _shadowsteelArmorGuid)
                return;

            // 1. 严禁绕过护甲自身非熟练限制（如 DragonClass 变龙禁用等所有 EquipmentRestriction）
            foreach (var r in __instance.Blueprint.GetComponents<EquipmentRestriction>())
            {
                if (r != null && !r.CanBeEquippedBy(owner))
                    return;
            }

            // 2. 放行判断：巫妖道途 OR 持有可合书奥法法书
            if (IsLichOrMergeableArcane(owner))
                __result = true;
        }

        private static bool IsLichOrMergeableArcane(UnitDescriptor owner)
        {
            var lichClass = _cachedLichClass ?? (_cachedLichClass = ResourcesLibrary.TryGetBlueprint<BlueprintCharacterClass>(LichMythicClassGuid));
            if (lichClass != null && owner.Progression.GetClassLevel(lichClass) > 0)
                return true;

            foreach (var sb in owner.Spellbooks)
            {
                if (sb?.Blueprint == null) continue;
                if (sb.Blueprint.AssetGuid == LichSpellbookGuid || (sb.IsMythic && sb.Blueprint.IsArcane))
                    return true;
            }

            // 动态读取游戏内存中的 AllowedSpellbooks（自动兼容 SpellbookMerge 等 Mod）
            var mergeSelect = _cachedMergeSelect ?? (_cachedMergeSelect = ResourcesLibrary.TryGetBlueprint<BlueprintFeatureSelectMythicSpellbook>(LichIncorporateFeatureGuid));
            if (mergeSelect != null && mergeSelect.AllowedSpellbooks.Length > 0)
            {
                var allowedList = mergeSelect.AllowedSpellbooks;
                for (int i = 0; i < allowedList.Length; i++)
                {
                    var allowed = allowedList[i];
                    if (allowed != null && owner.GetSpellbook(allowed) != null)
                        return true;
                }
            }

            foreach (var sb in owner.Spellbooks)
            {
                if (sb?.Blueprint != null && FallbackMergeSpellbookGuids.Contains(sb.Blueprint.AssetGuid))
                    return true;
            }
            return false;
        }
    }
}
