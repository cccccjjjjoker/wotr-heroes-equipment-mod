using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Text;
using HarmonyLib;
using Kingmaker;
using Kingmaker.Controllers.Clicks;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.RuleSystem.Rules.Abilities;
using Kingmaker.TurnBasedMode;
using Kingmaker.UI.UnitSettings;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Abilities;
using Kingmaker.UnitLogic.Commands;
using Kingmaker.UnitLogic.Commands.Base;
using TurnBased.Controllers;
using UnityEngine;
using Book = Kingmaker.UnitLogic.Spellbook;
using Result = Kingmaker.UnitLogic.Commands.Base.UnitCommand.ResultType;

namespace HeroesEquipmentMod;

// All mutable diagnostic state belongs to an opt-in session. Never call IsAvailable,
// CanSpend or Rulebook here. A dash means that the corresponding gate was not visited.
internal static class CastDiagnostics
{
    static Session session;
    internal static bool Enabled => session != null;
    internal static void Configure(bool enabled) => session = enabled ? new Session() : null;
    internal static void Reset() { if (Enabled) session = new Session(); }

    sealed class Observation
    {
        internal int Frame = -1;
        internal bool? Spendable, Before, Available;
        internal UnitCommand.CommandType? Runtime;
        internal int? Cost;
        internal void Clear(int frame)
        {
            Frame = frame;
            Spendable = Before = Available = null;
            Runtime = null;
            Cost = null;
        }
    }

    sealed class SlotState
    {
        internal AbilityData Spell;
        internal bool Available;
    }

    sealed class Attempt
    {
        internal AbilityData Original;
        internal UnitUseAbility Command;
        internal Attempt Parent;
        internal long? Generation;
        internal double? Age;
        internal bool? Reserved;
        internal bool Entered, Rule, Spent, Reported, AwaitingSpend;
    }

    sealed class Session
    {
        internal readonly ConditionalWeakTable<AbilityData, Observation> Observed = new();
        internal readonly ConditionalWeakTable<MechanicActionBarSlotSpell, SlotState> Slots = new();
        internal readonly ConditionalWeakTable<UnitUseAbility, Attempt> Commands = new();
        internal Attempt Current;
        internal ClickHistory Clicks = new();

        internal Observation For(AbilityData spell)
        {
            var sample = Observed.GetOrCreateValue(spell);
            int frame = Time.frameCount;
            if (sample.Frame != frame) sample.Clear(frame);
            return sample;
        }
    }

    internal static void Before(AbilityData spell, bool before)
    {
        if (PointerController.SimulatingClick) return;
        var o = session.For(spell);
        o.Before = before;
        o.Cost = null;
    }

    internal static void Quote(AbilityData spell, int cost)
    {
        if (!PointerController.SimulatingClick) session.For(spell).Cost = cost;
    }

    [HarmonyPatch(typeof(AbilityData), nameof(AbilityData.RuntimeActionType), MethodType.Getter)]
    static class ObserveAction
    {
        static void Postfix(AbilityData __instance, UnitCommand.CommandType __result)
        {
            if (Enabled && !PointerController.SimulatingClick) session.For(__instance).Runtime = __result;
        }
    }

    [HarmonyPatch(typeof(AbilityData), nameof(AbilityData.IsAvailable), MethodType.Getter)]
    static class ObserveAvailable
    {
        static void Postfix(AbilityData __instance, bool __result)
        {
            if (Enabled && !PointerController.SimulatingClick) session.For(__instance).Available = __result;
        }
    }

    [HarmonyPatch(typeof(Book), nameof(Book.CanSpend), new[] { typeof(AbilityData), typeof(bool) })]
    static class ObserveSpendable
    {
        [HarmonyPriority(Priority.Last)]
        static void Postfix(AbilityData __0, bool __result)
        {
            if (Enabled && !PointerController.SimulatingClick && __0 is not null) session.For(__0).Spendable = __result;
        }
    }

    [HarmonyPatch(typeof(MechanicActionBarSlotSpell), nameof(MechanicActionBarSlotSpell.IsPossibleActive))]
    static class SlotAvailability
    {
        static void Postfix(MechanicActionBarSlotSpell __instance, bool __result)
        {
            if (!Enabled || PointerController.SimulatingClick) return;
            try
            {
                var a = __instance.Spell;
                if (a == null) return;
                var slot = session.Slots.GetOrCreateValue(__instance);
                bool changed = ReferenceEquals(a, slot.Spell) && slot.Available != __result;
                slot.Spell = a;
                slot.Available = __result;
                if (changed) WriteCast(a, null, __result, "availability");
            }
            catch (Exception) { } // A UI slot may be disposed while changing characters.
        }
    }

    internal static void Created(UnitUseAbility command, AbilityData original)
    {
        session.Commands.GetOrCreateValue(command).Original = original;
    }

    internal static void Enter(UnitUseAbility command)
    {
        var a = session.Commands.GetOrCreateValue(command);
        a.Command = command;
        a.Entered = true;
        a.Parent = session.Current;
        session.Current = a;
    }

    internal static void Reservation(UnitUseAbility command, long generation, ChainWindow window, string reason)
    {
        var a = session.Current;
        if (a == null || !ReferenceEquals(a.Command, command)) return;
        a.Generation = generation;
        if (Game.Instance?.TimeController is { } clock) a.Age = window.Age(clock.GameTime);
        a.Reserved = reason == null;
        if (reason != null) Report(command, a, reason);
    }

    internal static void Rule(RuleCastSpell rule)
    {
        var a = session.Current;
        if (a != null && !rule.IsDuplicateSpellApplied && ReferenceEquals(a.Command.Ability, rule.Spell))
            a.Rule = true;
    }

    [HarmonyPatch(typeof(Book), nameof(Book.Spend), new[] { typeof(AbilityData), typeof(bool) })]
    static class ObserveSpend
    {
        static void Postfix(AbilityData __0, bool __result)
        {
            if (!Enabled || !__result || session.Current is not { } a) return;
            for (var spell = a.Original ?? a.Command.Ability; spell is not null; spell = spell.ConvertedFrom)
            {
                if (!ReferenceEquals(spell, __0)) continue;
                a.Spent = true;
                break;
            }
        }
    }

    internal static void Leave(UnitUseAbility command, Exception error)
    {
        var a = session.Current;
        if (a == null || !ReferenceEquals(a.Command, command)) return;
        session.Current = a.Parent;
        a.Parent = null;
        if (error != null && !a.Reported) Report(command, a, error.GetType().Name);
    }

    [HarmonyPatch(typeof(UnitUseAbility), "OnEnded", new[] { typeof(bool) })]
    static class Ended
    {
        static void Prefix(UnitUseAbility __instance, bool __0)
        {
            if (!Enabled || !__0 || PointerController.SimulatingClick || __instance.Cutscene ||
                !session.Commands.TryGetValue(__instance, out var a) || a.Reported) return;
            // ForceFinish precedes Ability.Spend on concentration failure, even on a pre-action tick.
            if (__instance.Result == Result.Fail && __instance.ConcentrationCheckFailed)
            {
                a.AwaitingSpend = true;
                if (!ReferenceEquals(session.Current, a))
                {
                    a.Command = __instance;
                    a.Parent = session.Current;
                    session.Current = a;
                }
                return;
            }
            if (!a.Entered || __instance.Result is Result.Fail or Result.Interrupt)
                Report(__instance, a, !a.Entered ? "beforeOnAction/" + __instance.Result : __instance.Result.ToString());
        }
    }

    [HarmonyPatch(typeof(UnitUseAbility), "FailIfConcentrationCheckFailed")]
    static class Concentration
    {
        static void Finalizer(UnitUseAbility __instance)
        {
            if (!Enabled || session.Current is not { AwaitingSpend: true } a ||
                !ReferenceEquals(a.Command, __instance)) return;
            a.AwaitingSpend = false;
            if (!a.Entered)
            {
                session.Current = a.Parent;
                a.Parent = null;
            }
            Report(__instance, a, "concentrationFailed");
        }
    }

    static void Report(UnitUseAbility cmd, Attempt a, string reason)
    {
        a.Reported = true;
        a.Command = cmd;
        WriteCast(a.Original ?? cmd.Ability, a, null, reason);
    }

    static string SpellId(AbilityData spell) => spell?.Blueprint?.name ?? "-";
    static string Value(object value) => value?.ToString() ?? "-";
    static void Log(string message) => Main.ModEntry?.Logger.Log(message.Replace('\r',' ').Replace('\n',' '));

    static void WriteCast(AbilityData spell, Attempt a, bool? available, string reason)
    {
        try
        {
            var unit = spell?.Caster?.Unit;
            if (unit == null || !unit.IsPlayerFaction) return;
            var book = spell.Spellbook;
            var level = spell.SpellLevelInSpellbook;
            int active = 0, matches = 0;
            int effective = book?.GetSpellLevel(spell) ?? -1;
            if (effective >= 0 && effective <= 10 && book.GetMemorizedSpellSlots(effective) is { } slots)
                foreach (var slot in slots)
                {
                    active++;
                    if (slot.Available && spell.Equals(slot.SpellShell)) matches++;
                }
            var o = session.For(spell);
            var actual = a?.Command.Ability ?? spell;
            var execution = session.For(actual);
            var cooldown = unit.CombatState?.Cooldown;
            var turn = Game.Instance?.TurnBasedCombatController?.CurrentTurn;
            Log($"[CAST] frame={Time.frameCount} unit={unit.CharacterName} spell={SpellId(spell)}" +
                $" mask={(long)(spell.MetamagicData?.MetamagicMask ?? 0)} book={book?.Blueprint?.name ?? "-"}" +
                $" level={Value(level)} effective={effective} maxLevel={Value(book?.MaxSpellLevel)}" +
                $" freeTop={ResonanceMagic.Free(book,level ?? -1)} activeSlots={active} exactMatches={matches}" +
                $" canSpend={Value(o.Spendable)} availBeforeReval={Value(o.Before)} revalCost={Value(o.Cost)}" +
                $" availFinal={Value(available ?? execution.Available)} cmdType={Value(a?.Command.Type)} runtimeActionType={Value(execution.Runtime ?? o.Runtime)}" +
                $" swiftCd={Value(cooldown?.SwiftAction)} stdCd={Value(cooldown?.StandardAction)} turnStatus={Value(turn?.Status)}" +
                $" chainGen={Value(a?.Generation)} windowAge={Value(a?.Age)} reserveOk={Value(a?.Reserved)}" +
                $" origSpell={SpellId(spell)} actualSpell={SpellId(actual)} enteredOnAction={Value(a?.Entered)}" +
                $" ruleCast={Value(a?.Rule)} slotSpent={Value(a?.Spent)} reason={reason}");
        }
        catch (Exception) { } // Never interfere with the action or its finalizer.
    }

    // Capture one sample per frame; replace the tick sample with the actual denied click.
    internal sealed class ClickHistory
    {
        internal const int Capacity = 16;
        internal readonly string[] Frames = new string[Capacity];
        internal int Count, Next;
        internal string Source = "-", Clear = "-";
        internal bool Dirty;
        internal UnitCommand.CommandType? Predicted;
        internal TurnController Turn;
        int last = -1, streak;
        bool dumped, lastDirty;
        int lastDenied = -1;

        internal bool Add(int frame, bool dirty, bool denied, string sample)
        {
            if (frame != last)
            {
                if (frame != last + 1 || !lastDirty) { streak = 0; dumped = false; }
                last = frame;
                Next = (Next + 1) % Capacity;
                Count = Math.Min(Count + 1, Capacity);
                if (dirty) streak++;
            }
            else if (dirty && !lastDirty) streak++;
            lastDirty = dirty;
            Frames[(Next + Capacity - 1) % Capacity] = sample;
            bool emit = (denied && lastDenied != frame) || (dirty && streak >= 4 && !dumped);
            if (denied) lastDenied = frame;
            if (emit) dumped = true;
            return emit;
        }

        internal string Dump()
        {
            var line = new StringBuilder("[CLICK]");
            for (int i = Count; i > 0; i--)
                line.Append(" | ").Append(Frames[(Next + Capacity - i) % Capacity]);
            return line.ToString();
        }
    }

    static ClickHistory History(TurnController turn)
    {
        var h = session.Clicks;
        if (!ReferenceEquals(h.Turn, turn))
        {
            h = session.Clicks = new ClickHistory { Turn = turn };
        }
        return h;
    }

    // Observe only stores to the prediction flag. Duplicate the value, leaving the original
    // receiver/value pair and every branch intact. No patches to the path solver or input logic.
    [HarmonyPatch]
    internal static class DirtyWrites
    {
        internal static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (var name in new[] {
                "Tick", "ModifyMovementLimit", "TryChangeMovementLimit", "HandleUnitCommandDidEnd",
                "TryChangeSmartAction", "SetHighlighted", "UpdateActionPredictions", "CalculatePredictionForAbility",
                "UpdatePredictionsOnCursorMoved",
                "Kingmaker.PubSubSystem.IAbilityTargetSelectionUIHandler.HandleAbilityTargetSelectionStart",
                "Kingmaker.PubSubSystem.IAbilityTargetSelectionUIHandler.HandleAbilityTargetSelectionEnd",
                "HandleSwitchSelectionUnitInGroup" })
                yield return AccessTools.DeclaredMethod(typeof(TurnController), name);
        }

        internal static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
        {
            var flag = AccessTools.Field(typeof(TurnController), "m_NeedNewPredictions");
            var observe = AccessTools.Method(typeof(DirtyWrites), nameof(Record));
            string name = __originalMethod.Name.Substring(__originalMethod.Name.LastIndexOf('.') + 1);
            foreach (var code in instructions)
            {
                if (code.StoresField(flag))
                {
                    yield return new CodeInstruction(OpCodes.Dup).MoveLabelsFrom(code);
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return new CodeInstruction(OpCodes.Ldstr, name);
                    yield return new CodeInstruction(OpCodes.Call, observe);
                }
                yield return code;
            }
        }

        static void Record(bool dirty, TurnController turn, string name)
        {
            if (!Enabled) return;
            var h = History(turn);
            // SetHighlighted ORs the previous flag into its result. Preserve the cause
            // when it simply rewrites an already dirty flag.
            if (dirty && (name != "SetHighlighted" || !h.Dirty)) h.Source = name;
            else if (!dirty && name == "UpdateActionPredictions") h.Predicted = null;
            h.Dirty = dirty;
        }
    }

    [HarmonyPatch(typeof(PointerController), nameof(PointerController.ClearPointerMode))]
    static class PointerClear
    {
        static void Prefix()
        {
            if (!Enabled || PointerController.SimulatingClick) return;
            try
            {
                var turn = Game.Instance?.TurnBasedCombatController?.CurrentTurn;
                if (turn == null) return;
                var trace = new StackTrace(1, false);
                for (int i = 0; i < trace.FrameCount; ++i)
                {
                    var method = trace.GetFrame(i)?.GetMethod();
                    if (method?.DeclaringType == null || method.Name.Contains("ClearPointerMode")) continue;
                    History(turn).Clear = method.DeclaringType.Name + "." + method.Name + "@" + Time.frameCount;
                    break;
                }
            }
            catch (Exception) { }
        }
    }

    [HarmonyPatch(typeof(UnitUseAbility), nameof(UnitUseAbility.OnRun))]
    static class PredictedCommand
    {
        static void Postfix(UnitUseAbility __instance)
        {
            if (Enabled && PointerController.SimulatingClick &&
                Game.Instance?.TurnBasedCombatController?.CurrentTurn is { } turn)
                History(turn).Predicted = __instance.Type;
        }
    }

    [HarmonyPatch(typeof(TurnController), "Tick")]
    static class Sample
    {
        static void Prefix(TurnController __instance, bool ___m_NeedNewPredictions)
        {
            if (Enabled) Capture(__instance, ___m_NeedNewPredictions, false);
        }
    }

    [HarmonyPatch(typeof(TurnController), nameof(TurnController.IgnoreClick))]
    static class Denied
    {
        static void Postfix(TurnController __instance, bool __result, bool ___m_NeedNewPredictions)
        {
            if (Enabled && __result) Capture(__instance, ___m_NeedNewPredictions, true);
        }
    }

    static class Fields
    {
        internal static readonly FieldInfo Highlight = AccessTools.Field(typeof(TurnController), "m_HighlightedUnit");
        internal static readonly FieldInfo Attack = AccessTools.Field(typeof(TurnController), "m_AttackMode");
        internal static readonly FieldInfo Sim = AccessTools.Field(typeof(PointerController), "m_WorldPositionForSimulation");
        internal static readonly FieldInfo Path = AccessTools.Field(typeof(PathVisualizer), "m_CurrentPath");
        internal static readonly FieldInfo Points = AccessTools.Field(Path.FieldType, "vectorPath");
    }

    static void Capture(TurnController turn, bool dirty, bool denied)
    {
        try
        {
            var unit = turn.SelectedUnit;
            if (unit == null || !unit.IsDirectlyControllable) return;
            var h = History(turn);
            var pointer = Game.Instance.DefaultPointerController;
            var ability = turn.CurrentAbility;
            var state = turn.GetActionsStates(unit);
            var target = Fields.Highlight.GetValue(turn) as UnitEntityData;
            var path = PathVisualizer.Instance == null ? null : Fields.Path.GetValue(PathVisualizer.Instance);
            var points = path == null ? null : Fields.Points?.GetValue(path) as List<Vector3>;
            var end = points?.Count > 0 ? points[points.Count - 1].ToString("F3") : "-";
            string why = !denied ? "-" :
                (!turn.Rider.Commands.Empty || turn.Mount?.Commands.Empty == false) ? "commandsNotEmpty" :
                dirty ? "NeedNewPredictions" : "pathNotCurrent";
            int frame = Time.frameCount;
            string sample = $"frame={frame} unit={unit.CharacterName} ability={SpellId(ability)} pointerMode={pointer.Mode}" +
                $" highlightedUnit={target?.CharacterName ?? "-"} targetAnchor={Value(ability?.TargetAnchor)}" +
                $" canTargetPoint={Value(ability?.CanTargetPoint)} simPos={((Vector3)Fields.Sim.GetValue(pointer)).ToString("F3")}" +
                $" realPos={pointer.WorldPosition.ToString("F3")} dirtySource={h.Source} needNewPredictions={dirty}" +
                $" attackMode={Fields.Attack.GetValue(turn)} moveLimit={turn.CurrentMovementLimit} cmdType={Value(h.Predicted)}" +
                $" overused={state.Overused} outOfRange={state.IsOutOfRange} pathEnd={end}" +
                $" approachPoint={state.ApproachPoint.ToString("F3")} approachRadius={state.ApproachRadius:F3}" +
                $" ignoreReason={why} clearPointerSource={h.Clear}";
            if (h.Add(frame, dirty, denied, sample)) Log(h.Dump());
        }
        catch (Exception) { } // Partial view/area teardown must not block a click.
    }
}
