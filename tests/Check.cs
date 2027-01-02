using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Reflection;
using Kingmaker.Blueprints.Classes.Spells;
using Kingmaker.Enums.Damage;
using Metamagic = Kingmaker.UnitLogic.Abilities.Metamagic;
using HarmonyLib;
using Dual = HeroesEquipmentExpansion.ExpansionMechanics;
using Kingmaker.UI.UnitSettings;
using Kingmaker.UnitLogic.ActivatableAbilities;
using Kingmaker.EntitySystem.Stats;
using HeroesEquipmentMod;
using EntityFact = Kingmaker.EntitySystem.EntityFact;
using UnitEntityData = Kingmaker.EntitySystem.Entities.UnitEntityData;
using Feature = Kingmaker.UnitLogic.Feature;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Loot;
using Kingmaker.Blueprints.Items;
using Kingmaker.Blueprints.Items.Weapons;
using Kingmaker.Items;
using Kingmaker.UnitLogic.Parts;
using Kingmaker.RuleSystem;
using Kingmaker.RuleSystem.Rules;
using Kingmaker.RuleSystem.Rules.Damage;
using Kingmaker.UI.Common;
using Kingmaker.Blueprints.Items.Ecnchantments;
using Newtonsoft.Json.Linq;

class Check
{
    const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic |
        BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;

    static void Require(bool ok, string reason)
    {
        if (!ok) throw new Exception(reason);
    }

    static ActivatableAbility TestToggle()
    {
        var ability = (ActivatableAbility)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(ActivatableAbility));
        typeof(ActivatableAbility).GetProperty("HasActionBarSlot", All).SetValue(ability, new Kingmaker.Utility.CountableFlag(), null);
        return ability;
    }

    static void CheckColdBar()
    {
        var ui = new UnitUISettings(null);
        var stale = TestToggle();
        var live = TestToggle();
        var other = TestToggle();
        var old = new MechanicActionBarSlotActivableAbility { ActivatableAbility = stale };
        var neighbor = new MechanicActionBarSlotActivableAbility { ActivatableAbility = other };
        ui.SetSlot(old, 30);
        ui.SetSlot(neighbor, 31);
        Require(!Driver.RebindShortcut(ui, stale, null, false) && stale.HasActionBarSlot, "Keep backup shortcut");
        Require(Driver.RebindShortcut(ui, stale, live, true) && !stale.HasActionBarSlot && live.HasActionBarSlot
            && ReferenceEquals(old.ActivatableAbility, live), "Reconnect disabled shortcut");
        ui.SetSlot(new MechanicActionBarSlotActivableAbility { ActivatableAbility = stale }, 29);
        Require(Driver.RebindShortcut(ui, stale, live, true), "Remove stale duplicate");
        var slots = (MechanicActionBarSlot[])typeof(UnitUISettings).GetField("m_Slots", All).GetValue(ui);
        Require(slots[29] is MechanicActionBarSlotEmpty && ReferenceEquals(slots[30], old) && ReferenceEquals(slots[31], neighbor)
            && !stale.HasActionBarSlot && live.HasActionBarSlot && other.HasActionBarSlot
            && !Driver.RebindShortcut(ui, stale, live, true), "Preserve neighbor and avoid repeat updates");
        ui.SetSlot(null, 30);
        Require(!live.HasActionBarSlot, "Shortcut reference count balanced");

        var cold = TestToggle();
        typeof(EntityFact).GetProperty("IsActive", All).SetValue(cold, true, null);
        cold.TemporarilyDisabled = true;
        Require(!Driver.KeepColdShortcut(cold, true), "no unbound cold placeholder");
        ui.SetSlot(new MechanicActionBarSlotActivableAbility { ActivatableAbility = cold }, 30);
        Require(Driver.KeepColdShortcut(cold, true) && !Driver.KeepColdShortcut(cold, false),
            "only a retained staff may keep a disabled shortcut");
        cold.TemporarilyDisabled = false;
        Require(Driver.KeepColdShortcut(cold, true), "bound but turned off between sets");
        typeof(EntityFact).GetProperty("IsTurnedOn", All).SetValue(cold, true, null);
        Require(!Driver.KeepColdShortcut(cold, true), "live orphan cannot sustain cold conversion");
        Require(Driver.RebindShortcut(ui, cold, null, true) && !cold.HasActionBarSlot &&
            !Driver.KeepColdShortcut(cold, true), "release stale cold toggle before detach");
        Console.WriteLine("PASS HEM-0383 cold switch: unbound, disabled, retained, missing staff, live orphan, detach");
    }

    static void Check0351()
    {
        CheckColdBar();
        Require(!Driver.LiveColdToggle(true, false, true, false, true), "Disabled shortcut");
        Require(!Driver.LiveColdToggle(true, false, false, false, true), "Shortcut already off");
        Require(!Driver.LiveColdToggle(false, false, false, false, false), "Inactive cold toggle");
        Require(!Driver.LiveColdToggle(true, true, false, true, false), "Disposed cold toggle");
        Require(Driver.LiveColdToggle(true, false, false, true, true), "Re-equipped cold toggle");
        Require(Driver.LiveColdToggle(true, false, false, false, false), "Unbound orphan");

        var desc = Kingmaker.Enums.ModifierDescriptor.Profane;
        var stat = new ModifiableValue(null, StatType.Strength);
        var old = new ModifiableValue.Modifier { ModValue = 6, ModDescriptor = desc };
        var foreign = new ModifiableValue.Modifier { ModValue = 6, ModDescriptor = desc, SourceComponent = "other" };
        typeof(ModifiableValue).GetProperty("PersistentModifierList", All).SetValue(stat,
            new List<ModifiableValue.Modifier> { old, foreign }, null);
        EquipmentMechanics.SyncUndeadStat(stat, 6, desc, true);
        for (int i = 0; i < 10; ++i) EquipmentMechanics.SyncUndeadStat(stat, 6, desc, false);
        Require(stat.GetModifiers(desc).Count == 2 && old.SourceComponent == EquipmentMechanics.UndeadSource
            && foreign.SourceComponent == "other", "Reuse existing undead bonus on reload");
        // Actual removal calls Unity's native profiler. Exercise the decision separately.
        Require(EquipmentMechanics.OwnedUndeadBonus(old) && !EquipmentMechanics.OwnedUndeadBonus(foreign)
            && !EquipmentMechanics.KeepUndeadBonus(old, 0, false)
            && !EquipmentMechanics.KeepUndeadBonus(old, 6, true)
            && !EquipmentMechanics.KeepUndeadBonus(old, 4, false)
            && EquipmentMechanics.KeepUndeadBonus(old, 6, false), "Undead cleanup and replacement");
        var copy = old.GetCopy();
        Require(EquipmentMechanics.OwnedUndeadBonus(copy), "Preserve origin on copy");
        Console.WriteLine("PASS: cold shortcut lifecycle and persisted undead bonus reconciliation");
    }

    static void Check035(string path, JObject cfg)
    {
        Require(cfg["sets"].Count() == 10 && cfg["tiers"].Count() == 61 && cfg["items"].Count() == 158, "Resonance dimensions");
        Require(((JObject)cfg["party"]).Properties().Select(p => (string)p.Value).Distinct().Count() == 22, "13 old and 9 new party effects");
        Require((string)cfg["tiers"][6]["id"] == "7e39bc5bfe2b56ed826802c4c61eb9cd", "Eternal");
        Require(Enumerable.Range(1, 10).Select(HeroesEquipmentExpansion.ExpansionMechanics.RecoveryLimit)
            .SequenceEqual(new[] { 4,4,4,3,3,3,2,2,2,2 }), "Eternal limits");
        Require(new[] { "CureLightWoundsMass", "CureModerateWounds", "CureSeriousWoundsMass", "CureCriticalWounds",
            "Heal", "HealMass", "ChannelPositiveEnergy", "LayOnHands" }
            .Select(HeroesEquipmentExpansion.ExpansionMechanics.HealingRank)
            .SequenceEqual(new[] { 1,2,3,4,4,4,1,1 }), "Healing tiers");
        Require(HeroesEquipmentExpansion.ExpansionMechanics.GoldAtRest(true,true,true) == 18000 &&
            HeroesEquipmentExpansion.ExpansionMechanics.GoldAtRest(false,true,false) == 4500 &&
            HeroesEquipmentExpansion.ExpansionMechanics.GoldAtRest(false,false,false) == 0, "Rest income");

        var images = Directory.GetFiles(Path.Combine(path,"data/icons"), "*.png")
            .Where(x => Path.GetFileName(Path.GetDirectoryName(x)) == "icons").ToArray();
        Require(images.Length == 158, "Icon coverage");
        var hashes = new HashSet<string>();
        using (var sha = System.Security.Cryptography.SHA256.Create())
        foreach (string file in images)
        {
            Require(hashes.Add(Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(file)))), "Duplicate icon " + file);
            using (var bitmap = new System.Drawing.Bitmap(file))
            {
                Require(bitmap.Width == 128 && bitmap.Height == 128 && System.Drawing.Image.IsAlphaPixelFormat(bitmap.PixelFormat), file);
                bool clear = false, visible = false;
                for (int x = 0; x < 128 && (!clear || !visible); x++)
                    for (int y = 0; y < 128; y++)
                    {
                        var alpha = bitmap.GetPixel(x,y).A;
                        clear |= alpha == 0;
                        visible |= alpha > 128;
                    }
                Require(clear && visible, "Icon alpha " + file);
            }
        }
        Console.WriteLine("PASS: 158 distinct transparent icons, 10 sets, 61 tiers, 22 party effects, spell recovery, healing and rest income");
    }


    static void Check0353(string path)
    {
        Require(!Dual.ChooseDex(18,19) && Dual.ChooseDex(18,20) && !Dual.ChooseDex(21,18), "route and ties");
        Require(Dual.ExtraOffhand(-2)==0 && Dual.ExtraOffhand(1)==0 && Dual.ExtraOffhand(7)==3, "off-hand rounding");
        Require(Dual.PenaltyRefund(0,3)==0 && Dual.PenaltyRefund(-2,3)==2 && Dual.PenaltyRefund(-4,1)==1, "penalty cap");
        for(int mask=0;mask<65536;mask++)
        {
            int missing = Arsinoe.Missing(0,mask);
            Require(missing==(65535 ^ mask) && Arsinoe.Missing(mask,missing)==0 &&
                Arsinoe.Missing(mask,0)==missing, "migration retry");
        }
        var items = JObject.Parse(File.ReadAllText(Path.Combine(path,"data/resonance.json")))["items"].ToObject<Resonance.Item[]>();
        foreach(var staff in items.Where(i=>new[]{"悲歌法杖","萨-艾格里忒法杖","净化法杖","天界法杖"}.Contains(i.name)))
        {
            foreach(var backup in new[]{true,false})
            {
                var tip = string.Join(" ",Resonance.Preview(staff,new Resonance.Scores(),backup,true,true,t=>false));
                Require(!tip.Contains("圣堂守护与天使联盟") && tip.Contains("魔导师与先知") && tip.Contains("圣言先知"),staff.name);
            }
            foreach(int set in new[]{2,3,8})
            {
                var ids = new HashSet<BlueprintGuid>();
                var scores = new Resonance.Scores();
                foreach(var core in items.Where(i=>i.IsCore(set) && i.p[set]>0 && !i.weapon && !i.universal))
                {
                    ids.Add(BlueprintGuid.Parse(core.id));
                    int initial=scores.Calculate(ids,BlueprintGuid.Empty,BlueprintGuid.Empty,false)[set];
                    ids.Add(BlueprintGuid.Parse(staff.id));
                    Require(scores.Calculate(ids,BlueprintGuid.Parse(staff.id),BlueprintGuid.Empty,false)[set]==initial+staff.p[set],staff.name+" core");
                    ids.Remove(BlueprintGuid.Parse(staff.id));
                }
            }
        }
        Require(AccessTools.PropertyGetter(typeof(Kingmaker.EntitySystem.EntityFactComponentDelegate<Kingmaker.EntitySystem.Entities.UnitEntityData,Kingmaker.UnitLogic.FactLogic.AddFactsData>),"Runtime")!=null, "legacy component accessor");
        Console.WriteLine("PASS 0353: dual wield, all 65536 stock masks, staff preview and scores, native migration accessor");
    }

    static void CheckHooks(Assembly asm)
    {
        int classes = 0, hooks = 0, attach = 0, detach = 0, locale = 0;
        var names = new[] { "Prefix", "Postfix", "Finalizer", "Transpiler" };
        foreach (var type in asm.GetTypes())
        {
            var methods = type.GetMethods(All).Where(p => names.Contains(p.Name)).ToArray();
            var attr = type.GetCustomAttributes(typeof(HarmonyPatch), false).Cast<HarmonyPatch>().SingleOrDefault();
            if (methods.Length == 0 && attr == null) continue;
            Require(attr != null && methods.Length != 0, "Incomplete patch " + type);
            if (type == typeof(CastDiagnostics.DirtyWrites))
            {
                Require(methods.Length == 1 && methods[0].Name == "Transpiler" && methods[0].IsStatic, "prediction observer");
                var targets = CastDiagnostics.DirtyWrites.TargetMethods().ToArray();
                Require(targets.Length == 12 && targets.Distinct().Count() == 12, "prediction writer count");
                int writes = 0;
                foreach (var writer in targets)
                {
                    Require(writer != null && writer.GetMethodBody() != null && !writer.IsStatic &&
                        writer.DeclaringType == typeof(TurnBased.Controllers.TurnController) &&
                        writer.Name != "IgnoreClick", "prediction target");
                    var original = PatchProcessor.GetOriginalInstructions(writer);
                    var observed = CastDiagnostics.DirtyWrites.Transpiler(original, writer).ToArray();
                    var stores = original.Count(x => x.StoresField(AccessTools.Field(writer.DeclaringType, "m_NeedNewPredictions")));
                    Require(stores > 0 && observed.Length == original.Count + 4 * stores, "dirty writes " + writer.Name);
                    int offset = 0;
                    foreach (var op in original)
                    {
                        if (op.StoresField(AccessTools.Field(writer.DeclaringType, "m_NeedNewPredictions")))
                        {
                            Require(observed[offset].opcode == System.Reflection.Emit.OpCodes.Dup &&
                                observed[offset+1].opcode == System.Reflection.Emit.OpCodes.Ldarg_0 &&
                                observed[offset+2].opcode == System.Reflection.Emit.OpCodes.Ldstr &&
                                observed[offset+3].opcode == System.Reflection.Emit.OpCodes.Call, "observer stack");
                            offset += 4;
                        }
                        Require(Object.ReferenceEquals(observed[offset++], op), "preserve original instructions");
                    }
                    writes += stores;
                }
                Require(writes == 16, "all prediction-flag stores " + writes);
                Console.WriteLine("PASS: 12 prediction writers, 16 read-only probes, original instructions retained");
                classes++;
                hooks++;
                continue;
            }
            var info = attr.info;
            var custom = type.GetMethod("TargetMethod", All);
            MethodBase target;
            if (custom != null)
                target = (MethodBase)custom.Invoke(null, null);
            else if (info.methodType == MethodType.Constructor)
                target = AccessTools.DeclaredConstructor(info.declaringType, info.argumentTypes);
            else if (info.methodType == MethodType.Getter)
                target = AccessTools.DeclaredPropertyGetter(info.declaringType, info.methodName);
            else
                target = AccessTools.DeclaredMethod(info.declaringType, info.methodName, info.argumentTypes);
            Require(target != null && target.GetMethodBody() != null, "Missing target for " + type);
            if (target.Name == "AddItemEquipment") attach++;
            if (target.Name == "RemoveItemEquipment") detach++;
            if (target.Name == "OnLocaleChanged")
            {
                Require(target.IsStatic && target.GetParameters().Length == 0 &&
                    ((MethodInfo)target).ReturnType == typeof(void), "locale event signature");
                locale++;
            }
            var pars = target.GetParameters();
            foreach (var hook in methods)
            {
                Require(hook.IsStatic, hook.ToString());
                foreach (var par in hook.GetParameters())
                {
                    string name = par.Name;
                    var expected = par.ParameterType;
                    if (expected.IsByRef) expected = expected.GetElementType();
                    Type actual;
                    if (name == "__instance") actual = target.DeclaringType;
                    else if (name == "__result") actual = ((MethodInfo)target).ReturnType;
                    else if (name.StartsWith("___"))
                        actual = AccessTools.Field(target.DeclaringType, name.Substring(3)).FieldType;
                    else if (name == "__state" || name == "__exception" || hook.Name == "Transpiler") continue;
                    else if (name.StartsWith("__"))
                        actual = pars[int.Parse(name.Substring(2))].ParameterType;
                    else
                    {
                        var match = pars.SingleOrDefault(p => p.Name == name);
                        Require(match != null, type + " missing parameter " + name + " on " + target);
                        actual = match.ParameterType;
                    }
                    if (actual.IsByRef) actual = actual.GetElementType();
                    Require(expected.IsAssignableFrom(actual), type + " bad parameter " + name);
                }
                hooks++;
            }
            classes++;
        }
        Console.WriteLine("Harmony: " + classes + " classes, " + hooks + " hooks resolved.");
        Require(classes == 84 && hooks == 91 && attach == 1 && detach == 1 && locale == 1, "Patch inventory");
        var handlers = asm.GetTypes().Where(t => t.GetInterfaces().Any(i =>
            i.Name.StartsWith("IGlobalRulebookHandler"))).ToArray();
        Require(handlers.Length == 1 && handlers[0] == typeof(EquipmentRules) &&
            handlers[0].GetInterfaces().Count(i => i.Name.StartsWith("IGlobalRulebookHandler")) == 19,
            "Expected a single dispatcher for 19 rule types");
    }

    static void CheckEquipmentUpdates()
    {
        Require(typeof(UnityEngine.MonoBehaviour).IsAssignableFrom(typeof(HeroesEquipmentMod.Driver))
            && typeof(Driver).Assembly.GetType("HeroesEquipmentExpansion.Driver") == null,
            "one equipment update loop");
        var party = new List<int>();
        var roster = new List<int> { 1, 2, 3 };
        Require(EquipmentChanges<int>.UpdateParty(party, roster, 2) && party.Count == 2 &&
            !EquipmentChanges<int>.UpdateParty(party, roster, 2), "stable active party");
        roster[2] = 4;
        Require(!EquipmentChanges<int>.UpdateParty(party, roster, 2), "reserve replacement");
        roster[1] = 4;
        roster[2] = 2;
        Require(EquipmentChanges<int>.UpdateParty(party, roster, 2) && party[1] == 4, "active reserve swap");
        Require(EquipmentChanges<int>.UpdateParty(party, roster, 0) && party.Count == 0, "clear active party");
        var changes = new EquipmentChanges<int>();
        changes.Begin();
        Require(changes.Includes(1) && changes.Includes(2), "full sync at startup");
        changes.End();
        Require(!changes.Pending, "idle");
        changes.Mark(1);
        changes.Mark(1);
        changes.CheckRoster();
        changes.Begin();
        Require(changes.Includes(1) && !changes.Includes(2), "local change and UI close");
        changes.Mark(2);
        Require(!changes.Includes(2), "reentrant event isolation");
        changes.End();
        Require(changes.Pending, "preserve events during sync");
        changes.Begin();
        Require(changes.Includes(2) && !changes.Includes(1), "next pass");
        changes.RefreshAll();
        changes.End();
        changes.Begin();
        Require(changes.Includes(3), "unknown owner invalidates all");
        changes.End();
        changes.CheckRoster();
        changes.Begin();
        Require(!changes.Includes(1) && !changes.Includes(2), "roster check alone does not force a rebuild");
        changes.End();
        changes.Mark(1);
        changes.Reset();
        changes.Begin();
        Require(changes.Includes(2), "first pass after area transition");
        changes.End();
        changes.Begin();
        Require(!changes.Includes(1), "no stale dirty units after area unload");
        changes.End();
    }

    static void CheckRules()
    {
        var config = new System.Xml.Serialization.XmlSerializer(typeof(Settings));
        using (var xml = new MemoryStream())
        {
            config.Serialize(xml, new Settings { EnableChainCasting = false });
            xml.Position = 0;
            Require(!((Settings)config.Deserialize(xml)).EnableChainCasting, "UMM settings round trip");
        }
        Require(!HeroesEquipmentMod.Main.BlocksLegacy(false,false) &&
            HeroesEquipmentMod.Main.BlocksLegacy(false,true) && HeroesEquipmentMod.Main.BlocksLegacy(true,false)
            && HeroesEquipmentMod.Main.BlocksLegacy(true,true), "legacy expansion");
        Require(EquipmentMechanics.CanBurn(false,false,false,true) &&
            !EquipmentMechanics.CanBurn(true,false,false,true) && !EquipmentMechanics.CanBurn(false,true,false,true) &&
            !EquipmentMechanics.CanBurn(false,false,true,true) && !EquipmentMechanics.CanBurn(false,false,false,false),
            "flame burst target filter");
        var turn = new object();
        var time = TimeSpan.Zero;
        var w = new ChainWindow();
        Require(!w.IsAvailable(turn, time) && w.Offer(turn, time), "opening");
        Require(w.Pending && w.TryReserve(turn, time) && !w.Pending && !w.TryReserve(turn, time), "queue");
        w.Finish(false);
        Require(w.Pending && w.TryReserve(turn, time), "cancel");
        w.Finish(true);
        Require(!w.Pending && !w.IsAvailable(turn, time) && !w.Offer(turn,time) && w.Offer(new object(),time), "one per round");
        w = new ChainWindow();
        w.Offer(turn, time);
        Require(!w.IsAvailable(new object(), time) && !w.IsAvailable(null, time), "turn expiry");
        Require(w.IsAvailable(turn, time), "same turn");
        Require(!w.CanUse(turn, time, false) && w.CanUse(turn, time, true), "re-equip within turn");
        w.Expire();
        Require(!w.IsAvailable(turn, time) && !w.Offer(turn, time), "toggle off");
        w = new ChainWindow();
        w.Offer(null, time);
        Require(w.IsAvailable(null, TimeSpan.FromMilliseconds(5999)) &&
            !w.IsAvailable(null, TimeSpan.FromSeconds(6)) && !w.IsAvailable(turn, time), "real time");
        Require(new Settings().EnableChainCasting && ChainCasting.Allowed(true,true,false) &&
            !ChainCasting.Allowed(true,true,true) && !ChainCasting.Allowed(true,false,false) &&
            !ChainCasting.Allowed(false,true,false), "settings");
        Require(ChainCasting.Eligible(0,false) && ChainCasting.Eligible(1,false) &&
            !ChainCasting.Eligible(2,false) && ChainCasting.Eligible(2,true), "chain channels");
        Require(w.Offer(null,TimeSpan.FromSeconds(6)), "real-time next round");
        Require(ChainCasting.IsLichSpell(BlueprintGuid.Parse("bbbcaa880ac0fa0479ce3ee8ac937d50")) &&
            !ChainCasting.IsLichSpell(BlueprintGuid.Parse("03944622fbe04824684ec29ff2cec6a7")), "exclusive lich spells");
        var t = Resonance.Tiers.Single(x => x.s == 0 && x.need == 8);
        Require(t.id == ChainCasting.TierId && Resonance.Description(t,true,true).Contains("自由动作") &&
            !Resonance.Description(t,true,false).Contains("冥法连咏") &&
            Resonance.Description(t,false,true).Contains("free action") &&
            !Resonance.Description(t,false,false).Contains("Chain Casting"), "chain text");
        var core = new Resonance.Item { core = 0, p = new int[] {2,0,0,0,0,0,0} };
        var any = new Resonance.Item { core = -1, universal = true, p = new int[] {1,1,1,1,1,1,1} };
        var score = new Resonance.Scores();
        score.Points[0] = 8;
        score.CanUnlockTop[0] = true;
        Func<Resonance.Tier,bool> lit = tier => tier.need <= 8;
        var shop = Resonance.Preview(core,null,false,true,true,lit).ToArray();
        var worn = Resonance.Preview(core,score,false,true,false,lit).ToArray();
        Require(shop.Count(line => line.Contains("◇")) == 7 && shop.Any(line => line.Contains("不限环级"))
            && worn.First().Contains("8 / 14") && worn.Count(line => line.Contains("◆")) == 4 &&
            worn.Count(line => line.Contains("◇")) == 3 && !worn.Any(line => line.Contains("冥法连咏")), "shop and equipped");
        Require(Resonance.Preview(core,null,true,false,true,lit).First().Contains("not counted") &&
            Resonance.Preview(any,null,false,true,true,lit).Count() == 2 &&
            Resonance.Preview(any,new Resonance.Scores(),false,true,true,lit).Count() == 2 &&
            Resonance.Preview(any,score,false,false,true,lit).Count(line => line.Contains("[Resonance")) == 1, "universal and backup");
        // Both shields are Sanctuary core items, not weapons. A backup shield only previews tiers.
        var shield = new Resonance.Item { weapon = false, core = 3, p = new int[] {0,0,0,1,0,0,0} };
        var shieldScore = new Resonance.Scores();
        shieldScore.Points[3] = 8;
        foreach (bool zh in new[] { true, false })
        {
            var inactive = Resonance.Preview(shield, null, true, zh, true, lit).ToArray();
            var equipped = Resonance.Preview(shield, shieldScore, false, zh, true, lit).ToArray();
            int tiers = Resonance.Tiers.Count(tier => tier.s == 3);
            Require(inactive.First().Contains(zh ? "位于备用武器栏（当前未计分）" : "Inactive weapon set (not counted)")
                && !inactive.First().Contains(" / ") && !inactive.Any(line => line.Contains("◆"))
                && inactive.Count(line => line.Contains("◇") && line.Contains("#7A7168")) == tiers
                && equipped.First().Contains("8 / 12") && equipped.Count(line => line.Contains("◆")) == 4,
                "shield preview in active and inactive hand sets");
        }
        var health = (ModifiableValue)System.Runtime.Serialization.FormatterServices
            .GetUninitializedObject(typeof(ModifiableValue));
        var entry = new TrackedModifier { Tag = "ShalassaAbsorb",
            Mod = new ModifiableValue.Modifier { ModValue = 80, AppliedTo = health } };
        var list = new List<TrackedModifier> { entry };
        var now = TimeSpan.FromMinutes(35);
        Require(TemporaryHealth.Renew(list,entry.Tag,60,80,now) &&
            entry.ExpireGameTime == new DateTime(TimeSpan.FromMinutes(95).Ticks) &&
            entry.Mod.ModValue == 80, "renew higher shield");
        Require(!TemporaryHealth.Renew(list,"Other",60,80,now) &&
                !TemporaryHealth.Renew(list,entry.Tag,90,90,now) &&
                !TemporaryHealth.Renew(list,entry.Tag,60,40,now), "replace depleted or weaker shield");
        Require(TemporaryHealth.Duration("Lich4pcShield").TotalHours == 24, "lich duration");
        foreach (var tag in new[] {"AshaBlessingTempHp", "ShalassaAbsorb", "TuidhanaTempHP", "SandroStaffShield"})
            Require(TemporaryHealth.Duration(tag).TotalHours == 1, "duration " + tag);
    }

    static void CheckFields(IEnumerable rows)
    {
        foreach (object row in rows)
        {
            var type = row.GetType();
            var raw = (JObject)type.GetField("Raw").GetValue(row);
            Require((string)raw["kind"] == (string)type.GetField("Kind").GetValue(row), "kind");
            foreach (var pair in raw.Properties())
            {
                var v = pair.Value.Type == JTokenType.String ? (string)pair.Value : null;
                if (v == null || v.Length != 32 || !v.All(Uri.IsHexDigit)) continue;
                var id = BlueprintGuid.Parse(v);
                var parsed = (BlueprintGuid)type.GetMethod("GuidField").Invoke(row, new object[] { pair.Name });
                Require(id == parsed, type + " did not parse " + pair.Name);
                string name = pair.Name == "per_combat_res" ? "PerCombatRes" :
                    char.ToUpperInvariant(pair.Name[0]) + pair.Name.Substring(1);
                var field = type.GetField(name + "Guid");
                if (field != null)
                    Require((BlueprintGuid)field.GetValue(row) == id, "field " + name);
            }
        }
    }

    static void CheckPerformance(HeroesEquipmentMod.ModData main, HeroesEquipmentExpansion.AshanRules extra)
    {
        var settings = ChainCasting.Options;
        Require(settings.IndexTintItems && settings.ReuseCombatBuffers && settings.FilterEquipmentEvents &&
            settings.EventDrivenLocalization && settings.ReusePreviewScores, "performance defaults");
        EquipmentVisualTintPatch.Init(main);
        Require(EquipmentVisualTintPatch.Bind(), "equipment delegates");
        foreach (var item in main.PrimaryItems.Values)
            Require(EquipmentVisualTintPatch.Style(item.ItemGuid) == (item.Slug == "spiders-helm" ? 1 : 0), item.Slug);
        foreach (var item in extra.Items)
            Require(EquipmentVisualTintPatch.Style(item.ItemGuid) == (item.Slug == "crag-hack-helmet" ? 2 : 0), item.Slug);
        Require(EquipmentVisualTintPatch.Style(BlueprintGuid.Empty) == 0, "unrelated item");
        EquipmentIndex.Init(main);
        foreach (var id in main.MechanicsByFeatureGuid.Keys)
            Require((EquipmentIndex.Feature(id) & GearMask.Main) != 0, "main feature");
        foreach (var id in extra.MechanicsByFeatureGuid.Keys)
            Require((EquipmentIndex.Feature(id) & GearMask.Expansion) != 0, "expansion feature");
        foreach (var tier in Resonance.Tiers)
            Require((EquipmentIndex.Feature(tier.guid) & GearMask.Expansion) != 0, "resonance tier");
        GearMask all = GearMask.None;
        foreach (var id in main.MechanicsByFeatureGuid.Keys.Concat(extra.MechanicsByFeatureGuid.Keys))
            all |= EquipmentIndex.Feature(id);
        Require(all == (GearMask.Both | GearMask.Concentration | GearMask.FireCost | GearMask.PirateAttacks |
            GearMask.InvisibleAttacks | GearMask.Reroll | GearMask.Concealment | GearMask.FirstRound | GearMask.LichDamage), "flags " + all);
        var cache = new Wearers<object>();
        var a = new object();
        var b = new object();
        Require(cache.Read(a, 3) == GearMask.Unknown, "spawn");
        cache.Publish(a, GearMask.None, 3);
        cache.Publish(b, GearMask.Expansion, 3);
        Require(cache.Read(a, 3) == GearMask.None, "unequipped");
        cache.Invalidate(a);
        Require(cache.Read(a, 3) == GearMask.Unknown, "replace same number of equipped items");
        cache.Publish(a, GearMask.Main, 3);
        Require((cache.Read(a, 3) | cache.Read(b, 3)) == GearMask.Both, "two participants");
        Require(cache.Read(a, 4) == GearMask.Unknown && cache.Read(a, 3) == GearMask.Unknown, "level and fact count");
        cache.Publish(a, GearMask.Both, 4);
        cache.Invalidate(a);
        Require(cache.Read(a, 4) == GearMask.Unknown && cache.Read(b, 3) == GearMask.Expansion, "respec");
        cache.Publish(a, GearMask.None, 4);
        cache.Clear();
        Require(cache.Read(a, 4) == GearMask.Unknown && cache.Read(b, 3) == GearMask.Unknown, "area unload");
        using (var targets = CombatBuffer<object>.CopyDistinct(new[] { a, b, a, b }))
            Require(targets.Items.SequenceEqual(new[] { a, b }), "unique target order");
        using (var nextTargets = CombatBuffer<object>.CopyDistinct(new[] { b, a }))
            Require(nextTargets.Items.SequenceEqual(new[] { b, a }), "no targets retained");
        var flags = new RoundFlags<object>();
        var k = new PerRoundKey("arrow", "a", 1);
        Require(flags.Add(a,k) && !flags.Add(a,new PerRoundKey("arrow","a",1)) && flags.Add(b,k) &&
            flags.Add(a,new PerRoundKey("arrow","a",2)), "round key isolation");
        flags.Reset(a);
        Require(flags.Add(a,k) && flags.Contains(b,k), "round reset");
        flags.Clear();
        Require(!flags.Contains(b,k), "combat reset");
        using (var outer = CombatBuffer<object>.Rent())
        {
            outer.Items.Add(a);
            using (var inner = CombatBuffer<object>.Copy(outer.Items))
            {
                inner.Items.Clear();
                Require(outer.Items.Count == 1, "nested snapshot");
            }
        }
        using (var next = CombatBuffer<object>.Rent()) Require(next.Items.Count == 0, "snapshot reset");
        Console.WriteLine("PASS: tint delegates, dispatcher, equipment masks, invalidation, nested snapshots and round flags");
    }

    static void CheckRoyalMaps(Dictionary<string, EquipmentLook.Map> maps)
    {
        // The two EE_FullplateRoyal variants share these diffuse and active texture keys.
        var expected = new Dictionary<string, System.Drawing.Size>
        {
            { "CF_FullplateRoyal_D", new System.Drawing.Size(360, 244) },
            { "EC_FullplateRoyal_D", new System.Drawing.Size(396, 284) },
            { "FA_ChainmailArmyDark_D", new System.Drawing.Size(584, 252) },
            { "FA_ChainmailArmy_D", new System.Drawing.Size(584, 252) },
            { "FA_FullplateRoyal_D", new System.Drawing.Size(584, 252) },
            { "FT_FullplateRoyal_D", new System.Drawing.Size(376, 316) },
            { "HD_ChainmailArmyDark_D", new System.Drawing.Size(684, 420) },
            { "HD_ChainmailArmy_D", new System.Drawing.Size(688, 420) },
            { "HN_FullplateRoyal_D", new System.Drawing.Size(360, 376) },
            { "LL_FullplateRoyal_D", new System.Drawing.Size(584, 224) },
            { "SK_FullplateRoyal_D", new System.Drawing.Size(924, 576) },
            { "SP_FullplateRoyal_D", new System.Drawing.Size(612, 460) },
            { "TS_ChainmailArmyDark_D", new System.Drawing.Size(780, 420) },
            { "TS_ChainmailArmy_D", new System.Drawing.Size(780, 420) },
            { "TS_FullplateRoyal_D", new System.Drawing.Size(780, 420) },
            { "UA_ChainmailArmyDark_D", new System.Drawing.Size(684, 260) },
            { "UA_ChainmailArmy_D", new System.Drawing.Size(688, 260) },
            { "UA_FullplateRoyal_D", new System.Drawing.Size(684, 260) },
            { "UL_FullplateRoyal_D", new System.Drawing.Size(780, 496) },
        };
        Require(maps.Count == expected.Count, "Royal diffuse count");
        foreach (var pair in expected)
        {
            EquipmentLook.Map map;
            Require(maps.TryGetValue(pair.Key, out map) && map.Width == pair.Value.Width &&
                    map.Height == pair.Value.Height, "Royal diffuse name or size " + pair.Key);
        }
    }

    static void CheckNativeLance(string file)
    {
        var item = JObject.Parse(File.ReadAllText(file));
        var id = BlueprintGuid.Parse((string)item["AssetId"]);
        Require((string)item["Data"]["m_VisualParameters"]["m_WeaponModel"]["AssetId"] ==
            "20882006f8f028241b79612be9b87e18", "original Fabled Hero's Lance model");
        var weapon = (Kingmaker.Items.ItemEntityWeapon)System.Runtime.Serialization.FormatterServices
            .GetUninitializedObject(typeof(Kingmaker.Items.ItemEntityWeapon));
        var blueprint = new Kingmaker.Blueprints.Items.Weapons.BlueprintItemWeapon();
        blueprint.AssetGuid = id;
        typeof(Kingmaker.Items.ItemEntity).GetField("m_Blueprint", All).SetValue(weapon, blueprint);
        Require(EquipmentLook.Find(id) == null && EquipmentLook.For(weapon) == null,
            "lance must keep original held and sheathed materials");
    }

    static void CheckTintedTextureNames()
    {
        const string chest = "TS_FullplateMithralArcane_D";
        Require(EquipmentLook.TintedTextureName(chest, "_HEM_22") == "TS_FullplateMithralArcane_HEM_22_D",
            "A18 diffuse suffix");
        const string helm = "HH_FullplateDragonscale_D";
        foreach (string suffix in new[] { "_HEM_47", "_HEE_Bronze", "_HEM_DarkCyan" })
        {
            string tinted = EquipmentLook.TintedTextureName(helm, suffix);
            Require(tinted != helm && tinted.EndsWith("_D", StringComparison.Ordinal) &&
                tinted == "HH_FullplateDragonscale" + suffix + "_D", "helmet diffuse suffix " + suffix);
        }
        foreach (string name in new[] { "Weapon", "Blade_Detail", "Metal_d" })
            Require(EquipmentLook.TintedTextureName(name, "_HEM_1") == name + "_HEM_1", "append suffix " + name);
    }

    static void CheckGuardianMask(EquipmentLook.Map plate)
    {
        var sample = new UnityEngine.Color32(150, 37, 0, 71);
        var pixels = Enumerable.Repeat(sample, plate.Cells.Length).ToArray();
        // Top-origin samples in the original H14 texture, stored bottom-up by Unity.
        int shell = (plate.Height - 1 - 136) * plate.Width + 112;
        int crest = (plate.Height - 1 - 168) * plate.Width + 291;
        int strap = (plate.Height - 1 - 412) * plate.Width + 170;
        int rivet = (plate.Height - 1 - 415) * plate.Width + 142;
        pixels[rivet].b = 255;
        EquipmentLook.Apply(plate, pixels, plate.Width, plate.Height, true);
        Require(pixels[shell].r == 122 && pixels[shell].b == 184 &&
            pixels[crest].r == 102 && pixels[crest].b == 210, "H14 polished steel");
        Require(pixels[strap].r == sample.r && pixels[strap].b == sample.b && pixels[rivet].b == 255 &&
            pixels.All(c => c.g == sample.g && c.a == sample.a), "H14 leather, fasteners and mask channels");
    }

    static void CheckLooks(string path)
    {
        CheckTintedTextureNames();
        var ids = new HashSet<BlueprintGuid>();
        var models = new HashSet<string>();
        var items = Directory.GetFiles(Path.Combine(path,"blueprints"), "*.jbp")
            .ToDictionary(p => Path.GetFileNameWithoutExtension(p).Split('.').Last());
        CheckNativeLance(items["e4cb7420441d5bf2981a5abff5f04981"]);
        var royal = EquipmentLook.Find(BlueprintGuid.Parse("d8aea9b25e105d6d9e182635541b8fa2"));
        Require(royal != null && royal.Number == 24 && royal.Model == "e2be62d89aa0b144daa398cb8e53ef2f",
            "A21 FullplateRoyal binding");
        var helm = EquipmentLook.Find(BlueprintGuid.Parse("8fccbc83ee6153ad8f8e5457b8519ce9"));
        var armor = EquipmentLook.Find(BlueprintGuid.Parse("2eebbe370877589bbac66de4cff5bf60"));
        Require(helm != null && helm.Number == 47 && !helm.Hand && helm.Model == "dbdac8824f516d647816bb2a353ed311",
            "H14 Guardian's Helm binding");
        Require(armor != null && armor.Number == 22 && !armor.Hand && armor.Model == "4c66bd5edb27a9b48be95e78eabd4bea",
            "A18 Shantiri armor binding");
        var swatches = typeof(EquipmentLook).GetField("swatches", All);
        var silver = (int[])swatches.GetValue(royal);
        Require(silver.SequenceEqual(new[] { 0xcfd8e2, 0xedf3f9, 0x4a5564, 0xf7fbff }) &&
            silver.SequenceEqual((int[])swatches.GetValue(helm)), "H14 must match Royal silver");
        Require(((int[])swatches.GetValue(armor)).SequenceEqual(new[] { 0x3e4c5e, 0xe6bc5c, 0x1f2733, 0x64c8ff }),
            "A18 steel, gold, lining and ice");
        var numbers = Enumerable.Range(1, 47).Where(n => n != 8).ToArray();
        Require(EquipmentLook.All.Select(look => look.Number).OrderBy(n => n).SequenceEqual(numbers),
            "preserve dye IDs with 8 retired");
        var resources = typeof(EquipmentLook).Assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith("HEM.Dyes.", StringComparison.Ordinal));
        Require(new HashSet<string>(resources).SetEquals(numbers.Select(n => "HEM.Dyes." + n)),
            "missing or orphaned dye resource");
        int hands = 0, textures = 0;
        var painted = new Dictionary<int, int>();
        foreach (var look in EquipmentLook.All)
        {
            Require(ids.Add(look.Item) && EquipmentLook.Find(look.Item) == look, "duplicate or missing dye");
            models.Add(look.Model);
            var data = JObject.Parse(File.ReadAllText(items[look.Item.ToString()]))["Data"];
            if (look.Hand) hands++;
            string model = look.Hand ? (string)data["m_VisualParameters"]["m_WeaponModel"]["AssetId"] :
                ((string)data["m_EquipmentEntity"]).Substring(4);
            Require(model == look.Model, "wrong model " + look.Number);
            var maps = look.ReadMaps(); // Also checks the embedded version and look number.
            if (look == royal) CheckRoyalMaps(maps);
            if (look == helm)
            {
                Require((int?)data["m_ForcedRampColorPresetIndex"] == 0, "H14 forced ramp");
                // Both default links and all 14 distinct race/sex entities share this diffuse and active map.
                EquipmentLook.Map plate;
                Require(maps.Count == 1 && maps.TryGetValue("HH_FullplateDragonscale_D", out plate) &&
                    plate.Width == 584 && plate.Height == 512, "H14 all race and sex variants");
                CheckGuardianMask(maps["HH_FullplateDragonscale_D"]);
            }
            if (look == armor)
            {
                Require(maps.Count == 15 && maps.ContainsKey("TS_FullplateMithralArcane_D") &&
                    maps.ContainsKey("SP_FullplateMithralArcane_D") && maps.ContainsKey("KC_FullplateMithralArcane_D"),
                    "A18 chest, shoulder and knee maps");
                // Transparent black texels used to produce a negative normalization index.
                foreach (var recipe in maps.Values.First().RecipeBook)
                    Require(recipe.Paint(new UnityEngine.Color32(0, 0, 0, 0)).a == 0, "A18 black texel");
                var chest = maps["TS_FullplateMithralArcane_D"];
                var sample = new UnityEngine.Color32(150, 150, 150, 255);
                Require(chest.Cells.Distinct().Any(i => {
                    var c = chest.RecipeBook[i].Paint(sample);
                    return c.b > c.g && c.g > c.r + 50;
                }), "A18 ice inlay");
            }
            Require(maps.Count > 0, "missing paint " + look.Number);
            int fingerprint = 0;
            foreach (var layer in maps.Values)
            {
                textures++;
                Require(layer.Width > 0 && layer.Height > 0 && layer.Cells.Max() < layer.RecipeBook.Length, "zone range");
                var pixels = Enumerable.Repeat(new UnityEngine.Color32(80, 130, 180, 71), 119).ToArray();
                EquipmentLook.Apply(layer, pixels, 17, 7);
                Require(pixels.All(c => c.a == 71) && pixels.Any(c => c.r != 80 || c.g != 130 || c.b != 180), "alpha or tint");
                foreach (var c in pixels) fingerprint = unchecked(fingerprint * 31 + c.r * 65536 + c.g * 256 + c.b);
            }
            painted.Add(look.Number, fingerprint);
        }
        Require(ids.Count == 46 && models.Count == 44 && hands == 20 && textures == 106, "appearance inventory");
        Require(painted[9] != painted[10] && painted[38] != painted[39], "shared model palettes");
        Require(EquipmentLook.Find(BlueprintGuid.Empty) == null, "unrelated item tinted");
        Console.WriteLine("PASS 0.3.6.4: 46 looks, 44 models, 20 hand, 26 outfits, 106 maps, H14 1/1, A18 15/15, Royal 19/19, diffuse texture names, native lance, shared colors and opacity");
    }


    static void CheckStaffs(string path)
    {
        var transforms = JObject.Parse(File.ReadAllText(Path.Combine(path, "AssetBundles/weapon-transforms.json")));
        Require(StaffEffects.All.Length == 15 && StaffEffects.All.Select(p => p.Name).Distinct().Count() == 15,
            "Staff profile count");
        foreach (var profile in StaffEffects.All)
        {
            var length = (double)transforms[profile.Name]["length"];
            Require(profile.Y > 0 && profile.Y < length - 1.19557, "Glow beyond tip " + profile.Name);
            var mask = StaffEffects.ReadMask(profile.Name);
            Require(mask.Max() > 128 && mask.Count(b => b != 0) < mask.Length/2, "Glow mask " + profile.Name);
        }
        Require((double)transforms["DragonboneStaff"]["length"] == 2.24 &&
                (double)transforms["StaffofCrystalRose"]["length"] == 2.16, "Selected staff lengths");
        var serializer = new System.Xml.Serialization.XmlSerializer(typeof(Settings));
        var old = (Settings)serializer.Deserialize(new StringReader("<Settings><EnableChainCasting>false</EnableChainCasting></Settings>"));
        Require(old.StaffEffects == 2 && !old.EnableChainCasting, "Staff light default on upgrade");
        for (var level=0;level<=3;level++)
        {
            old.StaffEffects = level;
            var writer = new StringWriter();
            serializer.Serialize(writer,old);
            var restored = (Settings)serializer.Deserialize(new StringReader(writer.ToString()));
            Require(restored.StaffEffects == level && !restored.EnableChainCasting, "Settings round trip");
            for(int flags=0;flags<8;flags++)
                Require(StaffEffects.Mode((flags&1)!=0,(flags&2)!=0,(flags&4)!=0,level) == (flags==7?level:0),
                    "Light while disabled, stowed or hidden");
        }
        Require(StaffEffects.Mode(true,true,true,-1)==2 && StaffEffects.Mode(true,true,true,9)==2,"Unknown level");
        Console.WriteLine("PASS 0355: 15 staff profiles and masks, 32 visibility cases, old and new UMM settings");
    }

    static List<LootEntry> Stock(SharedVendorTables tables, string id)
    {
        var rows = (IList)AccessTools.Field(typeof(SharedVendorTables), "m_PersistentTables").GetValue(tables);
        var type = rows.GetType().GetGenericArguments()[0];
        var row = Activator.CreateInstance(type, true);
        var bp = new BlueprintSharedVendorTable();
        bp.AssetGuid = BlueprintGuid.Parse(id);
        type.GetField("Table").SetValue(row, bp);
        rows.Add(row);
        return (List<LootEntry>)type.GetField("Entries").GetValue(row);
    }

    static LootEntry Entry(string id)
    {
        var reference = new BlueprintItemReference();
        AccessTools.Field(typeof(BlueprintItemReference), "deserializedGuid").SetValue(reference, BlueprintGuid.Parse(id));
        return new LootEntry(reference, 1);
    }

    static void CheckWilcer(IEnumerable<string> files, IEnumerable<string> vendors)
    {
        const string bad = "76a1f07a520e5f5296f4a9cbad455426";
        const string shield = "ab1608583aee5c0b8bb14e7b3348b0e4";
        var bp = files.Select(p => JObject.Parse(File.ReadAllText(p))).ToDictionary(x => (string)x["AssetId"], x => x["Data"]);
        var sale = new HashSet<string>(vendors);
        var batch = (string[])typeof(Arsinoe).GetField("Batch", All).GetValue(null);
        var parts = new HashSet<string>();
        foreach (var pair in bp.Where(x => x.Value["m_ArmorComponent"] != null))
        {
            Require(sale.Contains(pair.Key), "missing whole shield");
            foreach (var field in new[]{"m_ArmorComponent","m_WeaponComponent"})
            {
                string id = ((string)pair.Value[field]).Substring(4);
                Require(bp.ContainsKey(id) && parts.Add(id) && !sale.Contains(id) && !batch.Contains(id), "component for sale");
            }
        }
        Require(sale.Count == 158 && parts.Count == 8 && (string)bp[shield]["m_ArmorComponent"] == "!bp_" + bad, "shield references");
        var tables = new SharedVendorTables();
        var other = Stock(tables, Registrar.VendorTables["C3Arsinoe"]);
        other.Add(Entry(bad));
        var settings = new Dictionary<string, object>();
        Require(Wilcer.Migrate(tables, settings) < 0 && settings.Count == 0, "defer missing stock");
        var stock = Stock(tables, "5753b6f35e7db234aa44085a358c27af");
        var keep = new[]{Entry(shield), Entry("ab9eb12d53db5b1f8d044c4e4fdeaf4f"), Entry("31ba0f8c6966570097864b7534e9ce84")};
        stock.AddRange(keep);
        stock.Insert(1, Entry(bad));
        Require(Wilcer.Migrate(tables, settings) == 1 && stock.SequenceEqual(keep) && other.Count == 1, "Wilcer scope");
        Require(settings.Count == 1 && (bool)settings["HeroesEquipmentMod.036.fix_wilcer_shield_component"] &&
                Wilcer.Migrate(tables, settings) == -1 && Wilcer.Clean(tables) == 0, "Wilcer one-time marker");
        var second = new Dictionary<string, object>();
        Require(Wilcer.Migrate(tables, second) == 0 && second.ContainsKey(Wilcer.Key), "independent saves");
        Console.WriteLine("PASS HEM-035-09: targeted persistent entries, idempotence, four shields and eight internal parts");
    }

    static void CheckUnified(string root, ModData data)
    {
        var baseline = JObject.Parse(File.ReadAllText("baseline-0355.json"));
        var expected = (JObject)baseline["blueprints"];
        var delta = (JObject)JObject.Parse(File.ReadAllText("delta-0362.json"))["blueprints"];
        Require(expected.Count == 1782 && delta.Count == 4 && delta.Properties().All(e => expected[e.Name] == null),
                "original blueprint GUIDs frozen");
        expected.Merge(delta);
        var upgrade = JObject.Parse(File.ReadAllText("delta-037.json"));
        Require(expected.Count == 1786 && ((JObject)baseline["items"]).Count == 153 &&
            upgrade["blueprints"].Count() == 75 && upgrade["items"].Count() == 5, "frozen baseline");
        foreach (string group in new[]{"blueprints","items","vendors"})
        {
            var records = (JObject)baseline[group];
            foreach (var pair in ((JObject)upgrade[group]).Properties())
            {
                Require(records[pair.Name] == null, "old GUID reused " + pair.Name);
                records.Add(pair.Name,pair.Value);
            }
        }
        var found = new HashSet<string>();
        int weaponLinks = 0;
        foreach (string path in data.BlueprintFiles)
        {
            Require(Path.GetDirectoryName(path) == Path.Combine(root,"blueprints"), "non-root blueprint");
            var bp = JObject.Parse(File.ReadAllText(path));
            string id = (string)bp["AssetId"];
            var fx = bp["Data"]["WeaponFxPrefab"];
            if (fx != null && fx.Type != JTokenType.Null)
            {
                var link = fx.ToObject<Kingmaker.ResourceLinks.PrefabLink>();
                Require(link.AssetId == (string)fx["AssetId"] && !string.IsNullOrEmpty(link.AssetId),
                    "weapon prefab link " + id);
                weaponLinks++;
            }
            Require(found.Add(id) && expected[id] != null && (string)expected[id][0] == (string)bp["Data"]["$type"] &&
                (string)expected[id][1] == Path.GetFileName(path), "blueprint drift " + id);
        }
        Require(weaponLinks == 6, "expected six custom weapon effect links");
        Require(found.Count == 1861 && expected.Count == found.Count && data.Ashan.Guids.Count == 569, "blueprint coverage");
        Require(data.Items.Count == 158 && data.ItemsByGuid.Count == 158 &&
                data.DynamicAbilities.Count == 50 && data.Ashan.DynamicAbilities.Count == 2 &&
                data.Ashan.Sets.Count == 5 && data.Ashan.CodexRods.Count == 2, "unified manifest");
        foreach (var item in data.Items)
        {
            Require((string)baseline["items"][item.Guid] == item.Slug && File.Exists(item.IconFile) &&
                Path.GetDirectoryName(item.IconFile) == Path.Combine(root,"data","icons"), "item/thumbnail " + item.Slug);
            Require(data.PrimaryItems.ContainsKey(item.ItemGuid) != data.Ashan.ItemsByGuid.ContainsKey(item.ItemGuid),
                "ambiguous rule ownership " + item.Slug);
        }
        Require(data.Loc.Count == 2759 && data.Loc.Select(l => l.Key).Distinct().Count() == 2759, "locale coverage");
        Require(data.Vendors.Count == 158 && data.Vendors.Select(v => v.Item).Distinct().Count() == 158 &&
            data.Vendors.All(v => Registrar.VendorTables.ContainsKey(v.Table) && data.ItemsByGuid.ContainsKey(v.ItemGuid) &&
            (string)baseline["vendors"][v.Item][0] == v.Table && (int)baseline["vendors"][v.Item][1] == v.Count &&
            (int)baseline["vendors"][v.Item][2] == v.Cost), "vendor drift");
        Console.WriteLine("PASS HEM-036-02: {0} installation, one loader, 1786 + 75 IDs, 158 items and vendor rows",
            Directory.Exists(Path.Combine(root,"Expansion")) ? "overlay" : "clean");
    }

    static void CheckCodex()
    {
        foreach (bool zh in new[]{true,false})
        {
            var rows = CodexPanel.Filter(zh,-1,-1,"");
            Require(rows.Length == 158 && rows.Select(r => r.Id).Distinct().Count() == 158, "codex IDs");
            Require(rows.All(r => !string.IsNullOrWhiteSpace(r.Name) && !string.IsNullOrWhiteSpace(r.Source) &&
                !string.IsNullOrWhiteSpace(r.Role) && !string.IsNullOrWhiteSpace(r.Slot)), "codex columns");
            Require(Enumerable.Range(0,5).Select(c => CodexPanel.Filter(zh,-1,c,"").Length)
                .SequenceEqual(new[]{10,26,28,77,17}), "chapter coverage");
            Require(CodexPanel.Filter(zh,10,-1,"").Length == 2 && CodexPanel.Filter(zh,11,-1,"").Length == 6, "universal and utility");
            for (int i = 0; i < 10; i++)
            {
                var members = CodexPanel.Filter(zh,i,-1,"");
                Require(members.Any(r => r.Member.IsCore(i)) && members.All(r => r.Member.p[i] > 0), "set filter");
                Require(Resonance.SetTiers(i).All(t => !string.IsNullOrEmpty(Resonance.Description(t,zh,true))), "tier descriptions");
            }
            UnityEngine.Color color;
            Require(CodexPanel.Status(rows[0].Id,zh,out color) == "—", "menu ownership");
            Require(CodexPanel.Filter(zh,-1,1,zh ? "格米尔" : "gEmYl").Length == 14, "localized search");
        }
        var cache = (Dictionary<BlueprintGuid,string>)typeof(CodexPanel).GetField("held", All).GetValue(null);
        var example = CodexPanel.Filter(true,-1,-1,"")[0].Id;
        typeof(CodexPanel).GetField("sampled", All).SetValue(null,true);
        UnityEngine.Color tint;
        Require(CodexPanel.Status(example,true,out tint) == "未获取", "unsupplied");
        cache.Add(example, null);
        Require(CodexPanel.Status(example,false,out tint) == "Inventory or stash" && tint.b > tint.r, "stored");
        cache[example] = "Seelah";
        Require(CodexPanel.Status(example,true,out tint) == "已穿戴 · Seelah" && tint.g > tint.b, "equipped");
        var inactive = (HashSet<BlueprintGuid>)typeof(CodexPanel).GetField("backup", All).GetValue(null);
        inactive.Add(example);
        Require(CodexPanel.Status(example,true,out tint) == "备用武器栏 · Seelah" &&
            CodexPanel.Status(example,false,out tint) == "Inactive set · Seelah", "backup codex status");
        CodexPanel.Reset();
        Require(inactive.Count == 0 && cache.Count == 0 && CodexPanel.Status(example,false,out tint) == "—", "unload");
        Console.WriteLine("PASS HEM-036-03: 158 bilingual rows, 10 sets, utility, universal, five chapters, search and menu");
    }

    static void CheckPurify()
    {
        var levels = new UnitPartNegativeLevels();
        var rows = (IList)AccessTools.Field(typeof(UnitPartNegativeLevels), "m_LevelsData").GetValue(levels);
        var type = rows.GetType().GetGenericArguments()[0];
        foreach (var kind in new[]{EnergyDrainType.Temporary, EnergyDrainType.SaveOrBecamePermanent, EnergyDrainType.Permanent})
        {
            var row = Activator.CreateInstance(type, true);
            type.GetField("Type").SetValue(row, kind);
            type.GetField("Count").SetValue(row, 3);
            rows.Add(row);
        }
        Require(levels.Count == 9 && Dual.TemporaryLevels(levels) == 6, "native temporary and pending levels");
        Require(new[]{"VampiricTouch","LifeSteal","FastHealing5","Regeneration"}.All(Dual.PassiveHealing) &&
                !new[]{"ChannelPositiveEnergy","LayOnHands","CureCriticalWoundsMass","HealMass"}.Any(Dual.PassiveHealing), "healing exclusions");
        foreach (string spell in new[]{"CureLightWounds","CureModerateWoundsMass","CureSeriousWounds","CureCriticalWoundsMass","Heal","HealCast","HealMass","MassHeal"})
        {
            int rank = Dual.HealingRank(spell);
            bool full = !spell.StartsWith("Cure");
            Require(Dual.FullHeal(spell) == full && (!full || rank == 4), spell);
            for (int lost = 0; lost <= 12; lost++)
            {
                Require(Dual.RestoreAmount(rank,lost,false) == (rank == 4 ? lost : Math.Min(lost,rank*2)) &&
                        Dual.RestoreAmount(rank,lost,true) == (rank == 4 ? lost : Math.Min(lost,rank)), "stat recovery");
            }
            for (int t = 0; t < 9; t++)
            for (int p = 0; p < 9; p++)
            {
                int temp = t, perm = p, n = 0;
                EnergyDrainHealType a, b;
                while (Dual.NextDrain(rank, full, n, temp, perm, out a, out b))
                {
                    Require(++n <= rank && temp + perm > 0, "empty drain event");
                    Require((temp > 0) == (a != EnergyDrainHealType.None) && (perm > 0 || b == EnergyDrainHealType.None), "drain priority");
                    if (a != EnergyDrainHealType.None) temp = a == EnergyDrainHealType.All ? 0 : temp - 1;
                    if (b != EnergyDrainHealType.None) perm = b == EnergyDrainHealType.All ? 0 : perm - 1;
                }
                Require(temp == (rank == 4 ? 0 : Math.Max(0,t-rank)) &&
                        perm == (full ? 0 : Math.Max(0,p-(rank == 4 ? 4 : Math.Max(0,rank-t)))), spell + " budget");
            }
        }
        Console.WriteLine("PASS HEM-036-01: native level types, 648 drain plans, stat damage and drain caps, passive exclusions");
    }

    static void CheckTitanDisplay()
    {
        var source = (ItemEnchantment)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(ItemEnchantment));
        foreach (int level in new[] { 1, 2, 19, 20 })
        {
            var main = new DamageDescription { Dice = new DiceFormula(1, DiceType.D8), Bonus = 5 };
            var rows = new List<DamageDescription> { main };
            Dual.AppendWeaponDamage(rows, "titans-gladius", level);
            foreach (var row in rows.Skip(1)) row.SourceFact = source;
            int bonus = level / 2;
            Require(rows.Count == (bonus == 0 ? 2 : 3), "Titan combat row count");
            var ui = UIUtilityItem.MechanicDamageToUI(rows);
            int min = ui.Sum(x => x.MinValue()), max = ui.Sum(x => x.MaxValue());
            Dual.FoldTitanBonus(ui, source);
            Dual.FoldTitanBonus(ui, source);
            string dice = "1d8+" + (5 + bonus);
            var range = (string)typeof(UIUtilityItem).GetMethod("GetDamageMinMax", All)
                .Invoke(null, new object[] { ui, false });
            Require(ui.Count == 2 && ui[0].ToString() == dice && ui[1].ToString() == "3d6" &&
                    UIUtilityItem.GetDamageDiceText(ui[0].Damage.ModifiedDiceFormula, ui[0].Damage.Bonus) == dice &&
                    ui.Sum(x => x.MinValue()) == min && ui.Sum(x => x.MaxValue()) == max &&
                    min == 9 + bonus && max == 31 + bonus && range == min + "-" + max,
                    "Titan item and character damage at " + level);
            Require(main.Bonus == 5 && rows[0] == main && !main.IgnoreReduction, "Titan UI mutated base hit");
            if (bonus == 0) continue;
            var flat = rows[2].CreateDamage();
            Require(flat.Dice.ModifiedValue == DiceFormula.Zero && flat.Bonus == bonus &&
                    flat.IgnoreReduction && !flat.CriticalModifier.HasValue && !flat.Precision,
                    "Titan independent non-critical flat damage");
            var other = UIUtilityItem.MechanicDamageToUI(rows);
            rows[2].SourceFact = null;
            Dual.FoldTitanBonus(other, source);
            Require(other.Count == 3 && other[0].Damage == main, "unrelated flat damage must not merge");
        }
    }

    static void CheckElementBypass(EnergyDamage hit, string slug)
    {
        var bundle = new DamageBundle(hit);
        var deal = new RuleDealDamage(null, null, bundle);
        var prepare = new RulePrepareDamage(deal);
        Require(prepare.DamageBundle == bundle && deal.DamageBundle == bundle &&
                prepare.DamageBundle.First == hit && hit.IgnoreReduction && hit.IgnoreImmunities,
                slug + " lost element flags on prepare");
        hit.SetReductionBecauseResistance(30, null);
        hit.AddDecline(new DamageDecline(DamageDeclineType.Total, null));
        Require(hit.Immune, slug + " missing immunity fixture");
        // RuleCalculateDamage.CalculateDamageValue clears ordinary immunity before the roll.
        if (hit.IgnoreImmunities) hit.ResetDecline();
        var result = new DamageValue(hit, 12, 12, 12, 1f);
        Require(!hit.Immune && (int)hit.ReductionBecauseResistance == 30 &&
                result.Reduction == 0 && result.FinalValue == 12, slug + " resistance bypass");
    }

    static void CheckWeaponDamage(HeroesEquipmentMod.ModData main, HeroesEquipmentExpansion.AshanRules extra)
    {
        // Exercise the game's conversion from the displayed rows to actual damage objects.
        var expected = new Dictionary<string,string>
        {
            {"shroomwood-bow", "3d6 Acid pierce"},
            {"emerald-yumi-bow", "2d6 Piercing pierce"},
            {"marksman-crossbow", "1d6 Piercing precision"},
            {"pirate-crossbow", "2d6 Piercing precision"},
            {"moonblade", "2d6 Force"},
            {"armageddons-blade", "2d6 Fire pierce"},
            {"titan-storm-fauchard", "2d6 Electricity pierce"},
            {"titans-gladius", "3d6 Electricity pierce,9 Slashing pierce"},
            {"axe-of-mountain-lords", "2d6 Bludgeoning pierce"},
            {"blackshard-dead-knight", "3d6 Unholy"},
            {"sword-of-judgement", "2d6 Holy"},
            {"minotaurs-axe", "4d6 Slashing pierce"},
            {"crimson-scythe", "3d6 Slashing"}
        };
        CheckTitanDisplay();
        var primary = new DamageDescription();
        foreach (var item in extra.Items)
        {
            var rows = new List<DamageDescription> { primary };
            Dual.AppendWeaponDamage(rows, item.Slug, 19);
            Require(rows[0] == primary && primary.Dice.Rolls == 0, item.Slug + " primary damage");
            string want;
            if (!expected.TryGetValue(item.Slug, out want))
            {
                Require(rows.Count == 1, item.Slug + " unexpected extra damage");
                continue;
            }
            expected.Remove(item.Slug);
            Require(extra.ItemsByGuid[item.ItemGuid] == item, item.Slug + " GUID lookup");
            if (item.Slug == "shroomwood-bow")
            {
                var ui = Kingmaker.UI.Common.UIUtilityItem.MechanicDamageToUI(rows);
                Require(ui.Count == 2 && ui[1].ToString() == "3d6" &&
                        ui[1].MinValue() == 3 && ui[1].MaxValue() == 18, "bow UI acid dice");
            }
            var actual = new List<string>();
            foreach (var row in rows.Skip(1))
            {
                var hit = row.CreateDamage();
                var dice = hit.Dice.ModifiedValue;
                var physical = hit as PhysicalDamage;
                var energy = hit as EnergyDamage;
                if (energy != null && row.IgnoreReduction) CheckElementBypass(energy, item.Slug);
                Require(dice.Rolls == row.Dice.Rolls && hit.Bonus == row.Bonus &&
                        (dice.Rolls == 0 ? dice.Dice == DiceType.Zero : dice.Dice == DiceType.D6 && hit.Bonus == 0) &&
                        hit.IgnoreImmunities == (energy != null && hit.IgnoreReduction), item.Slug + " dice and bypass");
                string type = physical != null ? physical.Form.ToString() :
                              energy != null ? energy.EnergyType.ToString() : hit.Type.ToString();
                actual.Add((dice.Rolls == 0 ? hit.Bonus.ToString() : dice.Rolls + "d6") + " " + type +
                           (hit.IgnoreReduction ? " pierce" : "") + (hit.Precision ? " precision" : ""));
            }
            Require(string.Join(",", actual) == want, item.Slug + " got " + string.Join(",", actual));
        }
        Require(expected.Count == 0, "weapon missing from expansion");
        var preview = new List<DamageDescription>();
        Dual.AppendWeaponDamage(preview, "titans-gladius", 1);
        Require(preview.Count == 1, "no empty half-level damage row");
        CheckElementTiers(main, "silksword-of-the-kirin", "c9c2580b9b6c43e992acae157615deb5", "3011dd343b1b41c4b49734b65ca26c5d");
        CheckElementTiers(main, "sword-of-nemesis", "27e28279803f4ef58fdd3ab76e68c376", "a30a16ee048e4d1fb186c5cf4a0984b0");
        CheckElementTiers(main, "dragon-flame-tongue", "1735064e8f614d8ca0a065b5e051dbc1", "9ab28e024ad2448f8c76c9f60b398e6a");
        Console.WriteLine("PASS HEM-035-10: 13 weapons, Titan UI at levels 1/2/19/20, element bypass, precision and 3 tier progressions");
    }

    static void CheckElementTiers(HeroesEquipmentMod.ModData data, string slug, string constant, string burst)
    {
        var item = data.Items.Single(x => x.Slug == slug);
        var basicId = BlueprintGuid.Parse(constant);
        var burstId = BlueprintGuid.Parse(burst);
        Require(item.ManagedNativeEnchantGuids.Contains(basicId) && item.ManagedNativeEnchantGuids.Contains(burstId),
                slug + " managed enchantments");
        for (int stage = 1; stage <= 5; stage++)
        {
            var ids = item.Tiers.Single(t => t.Stage == stage).NativeEnchantGuids;
            Require(ids.Count(x => x == basicId) == (stage >= 3 ? 1 : 0) &&
                    ids.Count(x => x == burstId) == (stage >= 4 ? 1 : 0), slug + " stage " + stage);
        }
    }

    static ItemEntityWeapon TestWeapon(AttackType attack, bool shield = false, bool natural = false, bool unarmed = false)
    {
        var type = new BlueprintWeaponType();
        AccessTools.Field(typeof(BlueprintWeaponType), "m_AttackType").SetValue(type, attack);
        AccessTools.Field(typeof(BlueprintWeaponType), "m_IsNatural").SetValue(type, natural);
        AccessTools.Field(typeof(BlueprintWeaponType), "m_IsUnarmed").SetValue(type, unarmed);
        var reference = new BlueprintWeaponTypeReference();
        typeof(BlueprintReferenceBase).GetProperty("Cached", All).SetValue(reference, type, null);
        var bp = new BlueprintItemWeapon();
        AccessTools.Field(typeof(BlueprintItemWeapon), "m_Type").SetValue(bp, reference);
        var w = (ItemEntityWeapon)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(ItemEntityWeapon));
        typeof(ItemEntity).GetField("m_Blueprint", All).SetValue(w, bp);
        if (shield) typeof(ItemEntityWeapon).GetProperty("Shield", All).SetValue(w,
            System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(ItemEntityShield)), null);
        return w;
    }

    static void Check038(ModData data)
    {
        var blade = TestWeapon(AttackType.Melee);
        Require(Dual.IsDualMelee(blade, TestWeapon(AttackType.Melee)) && !Dual.IsDualMelee(blade, blade),
            "two distinct melee weapons");
        foreach (var other in new[] { null, TestWeapon(AttackType.Ranged), TestWeapon(AttackType.Melee, shield:true),
            TestWeapon(AttackType.Melee, natural:true), TestWeapon(AttackType.Melee, unarmed:true) })
            Require(!Dual.IsDualMelee(blade, other) && !Dual.IsDualMelee(other, blade), "both hands must be eligible");

        var empty = BlueprintGuid.Empty;
        var items = data.Items.ToDictionary(i => i.ItemGuid, i => Resonance.Membership(i.ItemGuid));
        Func<string,BlueprintGuid> id = slug => data.Items.Single(i => i.Slug == slug).ItemGuid;
        var scores = new Resonance.Scores();
        int[] melee = { 1, 3, 4, 5, 9 };
        var weapons = items.Where(x => x.Value.weapon).Select(x => x.Key).ToArray();
        var gear = new HashSet<BlueprintGuid>();
        foreach (var main in weapons)
        foreach (var off in weapons)
        foreach (bool dual in new[] { false, true })
        {
            // Stress both aggregators independently of the actual weapon-type check above.
            scores.Calculate(gear, main, off, dual, true);
            for (int s = 0; s < 10; s++)
            {
                int a = items[main].p[s], b = items[off].p[s];
                Require(scores.Points[s] == (dual ? Math.Min(a+b,4) : Math.Max(a,b)), "weapon aggregation");
                Require(scores.CanUnlockTop[s] == (melee.Contains(s) && (a > 0 || b > 0)), "weapon gate");
            }
        }
        var sword = id("sword-of-judgement");
        var shield = id("dwarven-shield");
        gear.Add(shield);
        scores.Calculate(gear, sword, shield, false);
        Require(scores.Points[4] == 2 && scores.Points[9] == 1 && scores.CanUnlockTop[4] &&
            !scores.CanUnlockTop[9] && scores.Points[8] == 0, "sword and shield, divine points excluded");
        gear.Clear();
        scores.Calculate(gear, sword, id("knights-honor-lance"), true);
        Require(scores.Points[3] == 4 && scores.Points[8] == 0 && scores.CanUnlockTop[3], "dual divine restriction");
        scores.Calculate(gear, empty, id("pirate-crossbow"), false);
        Require(scores.CanUnlockTop[4] && !scores.CanUnlockTop[7], "any held +1 weapon, even a crossbow");
        Console.WriteLine("PASS HEM-038-01: hand exclusions, shield, divine restriction, {0} weapon pairs in both modes",
            weapons.Length * weapons.Length);

        var rib = id("ribcage-armor");
        var shadow = items.Single(x => x.Value.name == "影钢护甲").Key;
        Require(items.Count == 158 && items.Values.Count(i => i.cores != null) == 1 &&
            items[rib].IsCore(0) && items[rib].IsCore(1) && !items[rib].IsCore(2) &&
            items[shadow].IsCore(1) && !items[shadow].IsCore(0), "dual and legacy core schema");
        foreach (var pair in items)
        {
            var row = pair.Value;
            Require(row.p.Length == 10 && row.p.All(p => p >= 0) && row.core >= -1 && row.core < 10 &&
                (row.cores == null || row.cores.SequenceEqual(new[] {0,1})) &&
                Enumerable.Range(0,10).All(s => !row.IsCore(s) || (!row.weapon && !row.universal && row.p[s] > 0)),
                "membership " + row.name);
        }
        gear.Add(rib);
        scores.Calculate(gear, empty, empty, false);
        Require(scores.Points[0] == 1 && scores.Points[1] == 4 && scores.CanUnlockTop[0] && !scores.CanUnlockTop[1],
            "Ribcage core points do not replace a held weapon");
        gear.Add(id("bone-boots"));
        var black = id("blackshard-dead-knight");
        scores.Calculate(gear, black, black, true);
        Require(scores.Points[0] == 2 && scores.Points[1] == 10, "duplicate blades capped separately from core and links");
        gear.Remove(rib);
        gear.Add(shadow);
        scores.Calculate(gear, black, black, true);
        Require(scores.Points[0] == 1 && scores.Points[1] == 10, "swap to Shadowsteel");
        foreach (bool zh in new[] { true, false })
        {
            var lines = Resonance.Preview(items[rib],null,false,zh,true,null).ToArray();
            var labels = Resonance.SetNames(zh);
            foreach (int s in new[] {0,1})
            {
                string bonus = s == 0 ? "+1" : "+4";
                var row = CodexPanel.Filter(zh,s,-1,labels[s]).Single(r => r.Id == rib);
                Require(row.Role.Split('\n').Single(x => x.Contains(labels[s])).Contains(labels[s]+" "+bonus) &&
                    lines.Single(x => x.Contains(labels[s]) && x.StartsWith("<b>")).Contains(">"+bonus+" "),
                    "bilingual armor contributions by set");
            }
            Require(lines.Length == 15 && !lines.Where(x => x.StartsWith("<b>")).Any(x =>
                x.Contains(" / ") || x.Contains("\n") || x.Contains(zh ? "双核心" : "dual core")), "two unadorned armor headers and 13 tiers");
        }
        Console.WriteLine("PASS HEM-038-02: 158 memberships, dual and legacy cores, armor swap, bilingual codex and tooltip");

        // The current table cannot reach every threshold without cores. Test every boundary independently.
        for (int s = 0; s < 10; s++)
        {
            int top = s == 0 ? 14 : 12;
            Require(Resonance.Top(s) == top && Resonance.NeedsWeapon(s) == melee.Contains(s), "top definition");
            foreach (bool unlocked in new[] { false, true })
            for (int p = 0; p <= top + 2; p++)
            {
                scores.Points[s] = p;
                scores.CanUnlockTop[s] = unlocked;
                foreach (var tier in Resonance.SetTiers(s))
                    Require(scores.Grants(tier) == (p >= tier.need && (tier.need < top || unlocked)), "tier boundary");
            }
        }
        // Synthetic full wardrobe exercises real lookup, reconciliation decisions and reuse across hand changes.
        gear = new HashSet<BlueprintGuid>(items.Keys);
        var axe = id("axe-of-mountain-lords");
        var assassin = id("moonblade");
        scores.Calculate(gear, empty, empty, false);
        foreach (int s in melee)
            Require(scores.Points[s] >= 12 && !scores.CanUnlockTop[s] &&
                Resonance.SetTiers(s).Count(scores.Grants) == 5, "backup cannot unlock " + s);
        foreach (int s in new[] {0,2,6,7,8})
            Require(scores.CanUnlockTop[s] && Resonance.SetTiers(s).All(scores.Grants), "core without weapon " + s);
        int previous = scores.Points[4];
        scores.Calculate(gear, axe, assassin, true);
        Require(scores.Points[4] == previous + 2 && melee.All(s =>
            scores.Grants(Resonance.SetTiers(s).Last()) == (s == 4 || s == 5 || s == 9)), "two hands unlock three sets");
        scores.Calculate(gear, axe, empty, false);
        Require(!scores.CanUnlockTop[5] && scores.CanUnlockTop[9] && scores.CanUnlockTop[4], "remove off-hand");
        scores.Calculate(gear, black, empty, false);
        Require(melee.All(s => scores.CanUnlockTop[s] == (s == 1)), "switch to a single-set weapon");
        foreach (bool zh in new[] { true, false })
        {
            var tip = Resonance.Preview(items[rib], scores, false, zh, true, t=>true).ToArray();
            Require(tip.Count(x => x.Contains("◆")) == 13 && tip.Any(x => x.Contains(Resonance.Progress(scores,1,zh))) &&
                tip.Length == 15 && Resonance.Summary(scores,1,zh,t=>true) == Resonance.Progress(scores,1,zh),
                "both top tiers lit, no redundant rule or status");
            var backup = Resonance.Preview(items[axe], scores, true, zh, true, t=>true).ToArray();
            Require(!backup.Any(x => x.Contains("◆") || x.Contains(" / ")) &&
                backup.Any(x => x.Contains(zh ? "备用武器栏" : "not counted")), "backup preview");
        }
        scores.Calculate(gear, empty, empty, false);
        foreach (bool zh in new[] { true, false })
        {
            var tip = Resonance.Preview(items[rib], scores, false, zh, true, t=>true).ToArray();
            Require(tip.Count(x => x.Contains("◆")) == 12 && tip.Any(x => x.Contains(scores.Points[1]+" / 12")) &&
                Resonance.Summary(scores,1,zh,t=>true).Contains("10"), "uncapped score and effective tier");
        }
        gear.Clear();
        scores.Calculate(gear, id("staff-of-sar-issus"), empty, false);
        Require(!scores.CanUnlockTop.Any(x => x) && scores.Grants(Resonance.SetTiers(2)[0]) &&
            scores.Grants(Resonance.SetTiers(8)[0]) && !scores.Grants(Resonance.SetTiers(2).Last()),
            "no core, no score carryover, lower tiers active");
        gear.Add(rib);
        scores.Calculate(gear, empty, empty, false);
        Require(scores.CanUnlockTop[0] && !scores.Grants(Resonance.SetTiers(0).Last()) &&
            Resonance.Progress(scores,0,true).Contains("1 / 14") &&
            Resonance.Progress(scores,0,false).Contains("1 / 14"), "core present but points short");
        Console.WriteLine("PASS HEM-038-03: 61 tiers, 10 gates, single and multi-set weapons, backups, switches");
    }

    static void CheckRespec(Resonance.Scores scores)
    {
        Require(typeof(Kingmaker.PubSubSystem.IUnitChangedAfterRespecHandler).IsAssignableFrom(typeof(Driver)),
            "respec notification must schedule a refresh even if level and gear are unchanged");
        Func<Feature> make = delegate {
            var feature = (Feature)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(Feature));
            typeof(EntityFact).GetProperty("IsActive", All).SetValue(feature, true, null);
            return feature;
        };
        var tiers = Resonance.Tiers.Where(scores.Grants).ToArray();
        var top = Resonance.SetTiers(4).Last().guid;
        var old = tiers.Where(t => t.guid != top).ToDictionary(t => t.guid, t => (EntityFact)make());
        var current = tiers.Where(t => t.s < 2 || t.guid == top).ToDictionary(t => t.guid, t => make());
        var applied = new Dictionary<BlueprintGuid, EntityFact>(old);
        Action refresh = () => Driver.AdoptCurrent(applied, current.ToDictionary(p => p.Key, p => (EntityFact)p.Value));
        refresh();
        Require(applied.Count == 10 && applied[top] == current[top] && old.Values.All(f => f.IsActive && !f.IsDisposed),
            "discard detached instances, replace existing tiers across both groups");
        Require(current.All(p => applied[p.Key] == p.Value), "replace old instances under the same GUID");
        var missing = tiers.Where(t => !applied.ContainsKey(t.guid)).ToArray();
        Require(missing.Length == 16 && missing.All(t => t.s >= 2 && t.guid != top),
            "only the 16 missing tiers need granting");
        foreach (var tier in missing) current.Add(tier.guid, make());
        refresh();
        refresh();
        Require(applied.Count == 26 && current.All(p => applied[p.Key] == p.Value), "repeat refresh needs no more grants");
        current.Clear();
        refresh();
        Require(applied.Count == 0, "no detached instances to withdraw after unequip");
        Console.WriteLine("PASS HEM-0381-05: respec, 16 stale grants, replacement, ownership, repeat sync and removal");
    }

    static Kingmaker.UnitLogic.Abilities.Ability TestAbility()
    {
        var type = typeof(Kingmaker.UnitLogic.Abilities.Ability);
        var dataType = typeof(Kingmaker.UnitLogic.Abilities.AbilityData);
        var a = (Kingmaker.UnitLogic.Abilities.Ability)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(type);
        var data = System.Runtime.Serialization.FormatterServices.GetUninitializedObject(dataType);
        dataType.GetProperty("HasActionBarSlot", All).SetValue(data, new Kingmaker.Utility.CountableFlag(), null);
        type.GetField("Data", All).SetValue(a, data);
        return a;
    }

    static void Check0383(ModData data, string path)
    {
        Require(data.Items.Single(i=>i.Slug=="staff-of-the-tides").ItemGuid == Driver.TidesStaff,
            "cold switch belongs to the Staff of the Tides");
        var cat = new GrantCatalog();
        cat.Load(data);
        Require(cat.Direct.Count == 153 && cat.Active.Count == 18 &&
            cat.ByAbility.Count == 54 && PathCharges.Groups.Count == 54, "grant domains");
        Require(cat.Direct.Contains(data.Ashan.CommanderEnduringT1) &&
            cat.Direct.Contains(data.Ashan.CommanderEnduringT2), "migrate legacy carriers");
        foreach (var g in cat.Active)
        {
            foreach (var rank in new[] { 5, 6, 7, 8, 9, 10, 8, 6, 5 })
            {
                var b = Driver.SelectBucket(null, rank, g);
                Require(rank < 6 ? b == null : b.Max == rank / 2 && cat.Direct.Contains(b.FeatureGuid)
                    && cat.ByAbility[b.AbilityGuid] == g && PathCharges.Groups[b.ResourceGuid] == g, "path tier");
            }
        }
        foreach(var item in data.Items) foreach(var rule in item.Resonances)
            if(rule.Kind == "passive") Require(!cat.Direct.Contains(rule.NativeBlueprintGuid), "native passive");
        Require(PathCharges.Balance(4, PathCharges.Used(3,1)) == 2 &&
            PathCharges.Balance(3, PathCharges.Used(5,0)) == 0 &&
            PathCharges.Balance(5, PathCharges.Used(5,0)) == 0, "spent charges");
        var ui = new UnitUISettings(null);
        var stale = TestToggle();
        ui.SetSlot(new MechanicActionBarSlotActivableAbility { ActivatableAbility = stale }, 20);
        Require(Driver.RebindShortcut(ui, stale, null, true) && !stale.HasActionBarSlot,
            "confirmed stale instance detachable only after release");
        var spell = TestAbility();
        var next = TestAbility();
        Require(Driver.IsDirectCandidate(next), "direct ability is eligible for recovery");
        typeof(EntityFact).GetProperty("SourceFact", All).SetValue(spell,next,null);
        Require(!Driver.IsDirectCandidate(spell), "a child cannot be adopted as a direct grant");
        var nextBp = (Kingmaker.UnitLogic.Abilities.Blueprints.BlueprintAbility)
            System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(Kingmaker.UnitLogic.Abilities.Blueprints.BlueprintAbility));
        typeof(EntityFact).GetProperty("Blueprint", All).SetValue(next,nextBp,null);
        var slot = new MechanicActionBarSlotAbility { Ability = spell.Data };
        ui.SetSlot(slot, 14);
        Require(Driver.RebindShortcut(ui, spell, next, true) && !spell.Data.HasActionBarSlot &&
            next.Data.HasActionBarSlot && ReferenceEquals(slot.Ability, next.Data), "ordinary slot migration");
        ui.SetSlot(new MechanicActionBarSlotAbility { Ability = spell.Data }, 21);
        Require(Driver.RebindShortcut(ui, spell, next, true) && !spell.Data.HasActionBarSlot &&
            next.Data.HasActionBarSlot, "retain existing legal spell slot");
        var auto = (HashSet<Kingmaker.Blueprints.Facts.BlueprintUnitFact>)
            typeof(UnitUISettings).GetField("m_AlreadyAutomaticallyAdded", All).GetValue(ui);
        Require(auto.Count==1 && auto.Contains(nextBp), "a rebound slot is already autofilled");
        Require(Driver.KeepItemShortcut(false,true,true,false) &&
            Driver.KeepItemShortcut(true,false,false,false) &&
            !Driver.KeepItemShortcut(false,false,true,false) &&
            !Driver.KeepItemShortcut(false,true,true,true), "preserve legal inventory placeholders only");
        var native = new Driver.NativeGrants();
        var passive = cat.Native.First();
        native.Record("hero",passive,"borrowed");
        Require(native.Owns("hero",passive,"borrowed") && !native.Owns("ally",passive,"borrowed") &&
            !native.Owns("hero",passive,"learned"),"area change keeps only the owned instance");
        native.Forget("hero",passive,"borrowed");
        Require(!native.Owns("hero",passive,"borrowed"),"released borrowed instance");
        Require(cat.ToggleSets.Count==4 && cat.Disjunctions.Count==1 && cat.Native.Count==2,"special sources");
        var families = new[] { "the-oblivion_oblivion_greater_dispel", "thunder-staff_ElementSwitch",
            "angelic-alliance_HearthAbil", "arachne_StickyWeb", "malathua-cleaver_cleaver_frenzy",
            "perfect-silksword_gap_touch", "StaffRod_Extend", "StaffRod_Asha" };
        var files = Directory.GetFiles(Path.Combine(path,"blueprints"), "*.jbp");
        var byId = files.ToDictionary(f=>Path.GetFileNameWithoutExtension(f).Split('.').Last());
        var grants = new Dictionary<string,ItemDef>();
        foreach (var item in data.Items)
            foreach (var tier in item.Tiers)
            {
                string filename;
                if (!byId.TryGetValue(tier.FeatureGuid.ToString(),out filename)) continue;
                var feature = JObject.Parse(File.ReadAllText(filename))["Data"];
                foreach(var component in feature["Components"])
                    if (component["m_Facts"] is JArray)
                        foreach(var child in component["m_Facts"].Values<string>())
                            if(child != null && child.StartsWith("!bp_")) grants[child.Substring(4)]=item;
            }
        int checkedIds = 0;
        foreach (var family in families)
        {
            var ids = grants.Keys.Where(id=>byId.ContainsKey(id) &&
                Path.GetFileName(byId[id]).StartsWith(family, StringComparison.Ordinal)).ToArray();
            Require(ids.Length >= 2 && ids.All(id => Driver.SpellFamily(grants[id],BlueprintGuid.Parse(id))==family),
                "one-to-one replacement " + family);
            checkedIds += ids.Length;
        }
        Require(checkedIds==24, "growth ability families");
        var sandro = data.Items.Single(x=>x.Slug=="sandro-staff");
        foreach (var file in files.Where(f=>Path.GetFileName(f).StartsWith("StaffRod_SandroT3")))
            Require(Driver.SpellFamily(sandro,BlueprintGuid.Parse(Path.GetFileNameWithoutExtension(file).Split('.').Last()))==null,
                "no arbitrary assignment for Sandro switches");
        Console.WriteLine("PASS HEM-0383 review: autofill, native transfers, inventory, 24 tier IDs in 8 lines");
        var low = Driver.SelectBucket(null, 6, cat.Active[0]);
        var mid = Driver.SelectBucket(null, 8, cat.Active[0]);
        var high = Driver.SelectBucket(null, 10, cat.Active[0]);
        foreach (var reverse in new[]{true,false})
        {
            var pick = new PathCharges.Selection();
            if (reverse) pick.Consider(new PathCharges.Usage(low,3,0),true,mid);
            pick.Consider(new PathCharges.Usage(mid,4,3),true,mid);
            if (!reverse) pick.Consider(new PathCharges.Usage(low,3,0),true,mid);
            Require(pick.Result.Tier == mid && pick.Result.Spent == 1, "valid current tier wins in either order");
        }
        var drop = new PathCharges.Selection();
        drop.Consider(new PathCharges.Usage(high,5,0),false,high);
        drop.Consider(new PathCharges.Usage(low,3,0),true,high);
        Require(PathCharges.Balance(5,drop.Result.Spent)==0,"downgrade overflow survives");
        var recovered = new PathCharges.Selection();
        recovered.Consider(new PathCharges.Usage(high,5,0),false,low);
        recovered.Consider(new PathCharges.Usage(low,3,2),true,low);
        Require(recovered.Result.Tier==low && recovered.Result.Spent==1,"live charges take priority after partial restoration");
        var rest = new PathCharges.Selection();
        rest.Consider(new PathCharges.Usage(high,5,5),false,high);
        rest.Consider(new PathCharges.Usage(low,3,3),true,high);
        Require(PathCharges.Balance(5,rest.Result.Spent)==5,"rest clears overflow");
        var away = new PathCharges.Selection();
        away.Consider(new PathCharges.Usage(low,3,1),false,mid);
        Require(PathCharges.Balance(4,away.Result.Spent)==2,"unequip, promote, re-equip");
        Console.WriteLine("PASS HEM-0383: 153 grant IDs, 18 active groups, 54 pools, rank transitions, shortcut detach");
    }

    static void Check0381(ModData data)
    {
        Func<string, BlueprintGuid> id = slug => data.Items.Single(i => i.Slug == slug).ItemGuid;
        var scythe = id("hollow-reaper-scythe");
        var weapon = Resonance.Membership(scythe);
        var empty = BlueprintGuid.Empty;
        var scores = new Resonance.Scores();
        var gear = new HashSet<BlueprintGuid>(new[] {
            "shadowsteel-armor", "crag-hack-helmet", "assassins-mask", "cloak-of-darkness",
            "hourglass-of-order", "pauldrons-of-the-avenger", "gauntlets-of-the-cyclops",
            "primal-rage-belt", "assassins-boots", "ring-of-celerity", "ring-of-the-unrepentant",
            "heart-of-darkness", "shantiri-moon-disc", "tear-of-asha", "legions-war-banner",
            "vial-of-poison", "cup-of-thunder"
        }.Select(id));
        scores.Calculate(gear, scythe, empty, false);
        Require(scores.Points.SequenceEqual(new[] {6,12,4,0,13,12,8,0,0,0}) &&
            scores.Grants(Resonance.SetTiers(1).Last()) && scores.Grants(Resonance.SetTiers(4).Last()) &&
            !scores.Grants(Resonance.SetTiers(5).Last()) && Resonance.Tiers.Count(scores.Grants) == 26,
            "scythe grants Armor and Warlord, Shadow stops at 10");
        CheckRespec(scores);
        foreach (bool zh in new[] {true,false})
        {
            string plain = Resonance.Progress(scores,6,zh);
            Require(plain.Contains("8 / 12") && !plain.Contains("·") && Resonance.Summary(scores,6,zh,t=>true) == plain,
                "Dragon progress needs only the score");
            var tip = Resonance.Preview(weapon,scores,false,zh,true,t=>true).ToArray();
            Require(tip.Any(x=>x.Contains("13 / 12")) && tip.Count(x=>x.Contains("◆")) == 15 &&
                !tip.Any(x=>x.Contains(Resonance.SetNames(zh)[5])), "equipped scythe: three sets, uncapped points");
            string summary = Resonance.Summary(scores,5,zh,t=>true);
            Require(summary.Contains("12 / 12") && summary.Contains("10") &&
                Resonance.Summary(scores,4,zh,t=>t.need<=8).Contains("8") &&
                Resonance.Summary(scores,4,zh,t=>false) != Resonance.Progress(scores,4,zh),
                "codex shows the actual tier even when points suffice");
            var ring = Resonance.Membership(id("ring-of-celerity"));
            var shadowTip = Resonance.Preview(ring,scores,false,zh,true,t=>true).ToArray();
            Require(shadowTip.Any(x=>x.Contains("12 / 12")) &&
                shadowTip.Single(x=>x.Contains(zh ? "[12 点] "+Resonance.SetTiers(5).Last().title : "[12 pts] "+Resonance.SetTiers(5).Last().titleEn)).Contains("◇"),
                "unavailable Shadow top tier stays dim");
        }
        gear.Remove(id("shadowsteel-armor"));
        gear.Add(id("ribcage-armor"));
        scores.Calculate(gear,scythe,empty,false);
        Require(scores.Points[0]==7 && scores.Points[1]==12 && scores.Grants(Resonance.SetTiers(1).Last()),
            "armor swap retains cursed top tier");
        scores.Calculate(gear,empty,empty,false);
        Require(scores.Points[4]==12 && !scores.Grants(Resonance.SetTiers(4).Last()) &&
            !scores.Grants(Resonance.SetTiers(1).Last()), "sheathed scythe no longer unlocks either set");
        var baseGear = new HashSet<BlueprintGuid>(new[] {
            "hourglass-of-order", "ring-of-the-unrepentant", "heart-of-darkness", "tear-of-asha", "shantiri-moon-disc"
        }.Select(id));
        foreach (string armor in new[] { "shadowsteel-armor", "ribcage-armor", "shadowsteel-armor" })
        {
            baseGear.Add(id(armor));
            scores.Calculate(baseGear, scythe, empty, false);
            Require(scores.Points[0] == (armor == "ribcage-armor" ? 7 : 6) && scores.Points[1] == 12 &&
                Resonance.SetTiers(0).Last(scores.Grants).need == 6 && scores.Grants(Resonance.SetTiers(1).Last()),
                "seven-item armor swap and restore");
            baseGear.Remove(id(armor));
        }
        Console.WriteLine("PASS HEM-0381: scythe loadout, armor swap, effective tiers, concise bilingual preview");
    }

    static void Check037(ModData data, JObject cfg)
    {
        var pin = JObject.Parse(File.ReadAllText("delta-037.json"));
        var lookup = data.BlueprintFiles.Select(f => JObject.Parse(File.ReadAllText(f)))
            .ToDictionary(row => (string)row["AssetId"],row=>row["Data"]);
        var byName = lookup.Values.Where(x=>x["name"]!=null).ToLookup(x=>(string)x["name"]);
        Func<string,JToken> bp = n => byName[n].Single();
        var loc = data.Loc.ToDictionary(l=>l.Key);
        var old = (JObject)JObject.Parse(File.ReadAllText("contracts.json"))["tiers"];
        Require(old.Count == 44 && pin["tiers"].Count() == 17, "old and new tiers");
        foreach (var t in Resonance.Tiers)
        {
            string slot = t.s + "/" + t.need;
            Require(t.id==(string)(old[slot] ?? pin["tiers"][slot]), "frozen tier "+slot);
            var translated=loc[(string)lookup[t.id]["m_Description"]["m_Key"]];
            Require(translated.Zh==t.desc && translated.En==t.descEn, "tier text "+slot);
        }
        for (int s=0;s<10;s++) Require(Resonance.SetTiers(s).Select(x=>x.need)
            .SequenceEqual(Enumerable.Range(1,s==0?7:6).Select(i=>i*2)), "tier sequence");
        var items=cfg["items"].ToObject<Resonance.Item[]>();
        Require(Stock037.Backfill(4,false,5) && !Stock037.Backfill(4,true,5) &&
            !Stock037.Backfill(3,false,5) && !Stock037.Backfill(4,false,4), "old chapter 4 stock only once");
        foreach(var pair in (JObject)pin["gear"])
            Require(Stock037.AtStoryteller(BlueprintGuid.Parse((string)pair.Value))==(pair.Key=="treeborn-quiver"),
                "old chapter 4 vendor "+pair.Key);
        var restricted=items.Where(i=>i.divineWeaponOnly).ToArray();
        Require(restricted.Length==4, "four divine requirements");
        var scores=new Resonance.Scores();
        foreach(var item in restricted)
        {
            var set = new HashSet<BlueprintGuid>{BlueprintGuid.Parse(items[102].id),BlueprintGuid.Parse(item.id)};
            Require(scores.Calculate(set,BlueprintGuid.Parse(item.id),BlueprintGuid.Empty,false,false)[8]==3 &&
                scores.Calculate(set,BlueprintGuid.Parse(item.id),BlueprintGuid.Empty,false,true)[8]==3+item.p[8] &&
                string.Join("",Resonance.Preview(item,null,false,true,true,t=>false)).Contains("神术法术书"), item.name);
        }
        Require(scores.Calculate(new HashSet<BlueprintGuid>(new[]{41,43,47,50,132}.Select(j=>BlueprintGuid.Parse(items[j-1].id))),BlueprintGuid.Empty,BlueprintGuid.Empty,false)[1]==7, "linked cap +3");
        Require(ResonanceMagic.Top(10,10) && ResonanceMagic.Top(9,9) && !ResonanceMagic.Top(9,10)
            && !ResonanceMagic.Top(0,0) && ResonanceMagic.Top(6,6), "top spell level");
        Require(ResonanceMagic.Fast(true,true,false) && !ResonanceMagic.Fast(true,true,true) &&
            !ResonanceMagic.Fast(false,true,false) && !ResonanceMagic.Fast(true,false,false), "spontaneous casting");
        Require(Dual.EchoDamage(0)==0 && Dual.EchoDamage(35+36)==35 &&
            Dual.EchoDamage(100)==50, "single half-damage echo after all rays");
        var foreign=(Metamagic)0x40000000;
        Require(ResonanceMagic.Discount(foreign,3,false)==2 && ResonanceMagic.Discount(foreign,0,false)==0 &&
            ResonanceMagic.Discount(foreign,2,true)==2 && ResonanceMagic.Discount(Metamagic.Heighten,3,false)==3 &&
            ResonanceMagic.Discount(Metamagic.Empower,1,false)==1, "metamagic floor and exclusions");
        Require(ResonanceMagic.FreePrice(4)==0 && ResonanceMagic.FreePrice(1)==0 &&
            ResonanceMagic.FreePrice(0)==0 && ResonanceMagic.FreePrice(-1)==-1, "free metamagic selector price");
        Func<int,int,Metamagic[],RuleApplyMetamagic> freeRule = (baseLevel, heighten, list) =>
        {
            var r = (RuleApplyMetamagic)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(RuleApplyMetamagic));
            typeof(RuleApplyMetamagic).GetField("BaseLevel", All).SetValue(r, baseLevel);
            typeof(RuleApplyMetamagic).GetField("HeightenLevel", All).SetValue(r, heighten);
            typeof(RuleApplyMetamagic).GetField("AppliedMetamagics", All).SetValue(r, new List<Metamagic>(list));
            var res = new Kingmaker.UnitLogic.Abilities.MetamagicData();
            foreach (var m in list) res.Add(m);
            res.HeightenLevel = list.Contains(Metamagic.Heighten) ? heighten : 0;
            typeof(RuleApplyMetamagic).GetField("Result", All).SetValue(r, res);
            return r;
        };
        var lvl10Fav = freeRule(10, 0, new[] { Metamagic.Intensified, Metamagic.Maximize });
        lvl10Fav.Result.SpellLevelCost = ResonanceMagic.FreeCost(lvl10Fav);
        Require(lvl10Fav.Result.SpellLevelCost == 0, "level 10 initial free cost");
        lvl10Fav.Result.SpellLevelCost -= 1; // Simulate external Postfix favorite reduction
        lvl10Fav.Result.SpellLevelCost = ResonanceMagic.FreeCost(lvl10Fav);
        Require(lvl10Fav.Result.SpellLevelCost == 0 && 10 + lvl10Fav.Result.SpellLevelCost == 10, "level 10 stays level 10");
        var lvl10Normal = freeRule(10, 0, new[] { Metamagic.CompletelyNormal, Metamagic.Intensified, Metamagic.Quicken });
        lvl10Normal.Result.SpellLevelCost = ResonanceMagic.FreeCost(lvl10Normal) - 1;
        lvl10Normal.Result.SpellLevelCost = ResonanceMagic.FreeCost(lvl10Normal);
        Require(lvl10Normal.Result.SpellLevelCost == -1 && 10 + lvl10Normal.Result.SpellLevelCost == 9, "level 10 CompletelyNormal drops to 9");
        var lvl9Normal = freeRule(9, 0, new[] { Metamagic.CompletelyNormal, Metamagic.Empower });
        Require(ResonanceMagic.FreeCost(lvl9Normal) == -1 && 9 + ResonanceMagic.FreeCost(lvl9Normal) == 8, "level 9 CompletelyNormal drops to 8");
        var heightened = freeRule(6, 2, new[] { Metamagic.Heighten, Metamagic.CompletelyNormal, Metamagic.Maximize });
        Require(ResonanceMagic.FreeCost(heightened) == 1, "heighten combined with CompletelyNormal");
        var cantripNormal = freeRule(0, 0, new[] { Metamagic.CompletelyNormal });
        Require(ResonanceMagic.FreeCost(cantripNormal) == 0, "non-negative final spell level floor");
        foreach (string nested in new[] { "Price", "Cost" })
        {
            var post = typeof(ResonanceMagic).GetNestedType(nested, All).GetMethod("Postfix", All);
            var prio = (HarmonyPriority)post.GetCustomAttributes(typeof(HarmonyPriority), false).Single();
            Require(prio.info.priority == Priority.Last, nested + ".Postfix must run at Priority.Last");
        }
        Require(bp("Resonance0_10")["Components"].Select(x=>(string)x["m_Feature"]).Where(x=>x!=null && x.StartsWith("FavoriteMetamagic")).Distinct().Count()==10,"ten favorites");
        var chainNames = new[]{"GraveChain","ArcaneChain","DivineChain","HolyFlame"};
        for(int idx=0;idx<chainNames.Length;idx++)
        {
            var n = chainNames[idx];
            var toggle=bp(n);
            var toggleId=BlueprintGuid.Parse(lookup.Single(x=>x.Value==toggle).Key);
            Require((string)toggle["m_ActivateWithUnitCommand"]=="Free" &&
                (string)lookup[((string)toggle["m_Buff"]).Substring(4)]["name"]==n+"Buff","toggle "+n);
            Require(ChainCasting.Channel(toggleId)==(n=="HolyFlame" ? -1 : idx), "chain badge channel "+n);
            if(n=="HolyFlame") continue;
            var pool=bp(n+"Pool");
            var id=lookup.Single(x=>x.Value==pool).Key;
            Require(toggle["Components"].Any(x=>(string)x["m_RequiredResource"]=="!bp_"+id &&
                (string)x["SpendType"]=="None"),"no double charge "+n);
            Require((int)pool["m_MaxAmount"]["BaseValue"]==3 && !((bool)pool["m_UseMax"]) &&
                lookup.Values.SelectMany(x=>x["Components"]).Any(x=>(string)x["m_Resource"]=="!bp_"+id &&
                    x["Value"] is JObject && (string)x["Value"]["Property"]=="MythicLevel"), "pool "+n);
        }
        int plus;
        Require(Dual.Upgrade(DiceType.D6,false,out plus)==DiceType.D8 && plus==0 &&
            Dual.Upgrade(DiceType.D8,true,out plus)==DiceType.D10 && plus==0 &&
            Dual.Upgrade(DiceType.D10,true,out plus)==DiceType.D10 && plus==1 &&
            Dual.Upgrade(DiceType.D12,false,out plus)==DiceType.D12 && plus==1,"dragon dice");
        Require(Dual.Archery(Kingmaker.Enums.WeaponCategory.Longbow)==1 &&
            Dual.Archery(Kingmaker.Enums.WeaponCategory.Shortbow)==1 &&
            Dual.Archery(Kingmaker.Enums.WeaponCategory.HeavyCrossbow)==2 &&
            Dual.Archery(Kingmaker.Enums.WeaponCategory.LightCrossbow)==2 &&
            Dual.Archery(Kingmaker.Enums.WeaponCategory.Glaive)==0,"archery split");
        // AddSpellsPerDay stores its running total in the save. Preserve the old
        // 4-9 bonus and grant only the difference through post-load AddFacts.
        var slots = new int[11];
        var loaded = new[]{0,0,0,0,1,1,1,1,1,1,0};
        foreach (int n in new[]{4,8})
        {
            var tier=bp("Resonance8_"+n);
            var grant=tier["Components"].Single(x=>((string)x["$type"]).EndsWith(", AddFacts"));
            var helper=lookup[((string)grant["m_Facts"][0]).Substring(4)];
            Require(!(bool)grant["DoNotRestoreMissingFacts"] && (bool)helper["HideInUI"] &&
                (string)helper["name"]=="ProphetSlots"+n, "old save slot grant");
            foreach(var owner in new[]{tier,helper})
                foreach(var component in owner["Components"].Where(x=>((string)x["$type"]).EndsWith(", AddSpellsPerDay")))
                    foreach(int level in component["Levels"].Values<int>())
                    {
                        slots[level]+=(int)component["Amount"];
                        if(owner==helper) loaded[level]+=(int)component["Amount"];
                    }
            var expected=n==4 ? new[]{0,5,5,5,3,3,3,0,0,0,0} : new[]{0,5,5,5,5,5,5,4,4,4,0};
            Require(slots.SequenceEqual(expected) && loaded.SequenceEqual(expected), "new and loaded divine slots "+n);
        }
        var edge=bp("PrimalEdge")["Components"].Single();
        Require(((string)edge["$type"]).EndsWith("WeaponCriticalEdgeStackable") && (int)edge["Bonus"]==1 &&
            bp("PrimalEdgeBuff")["Components"].Select(x=>(string)x["Slot"]).SequenceEqual(new[]{"PrimaryHand","SecondaryHand"}),"belt edge");
        var bab=bp("SacredArms")["Components"];
        Require((string)bab[0]["Stat"]=="BaseAttackBonus" && (bool)bab[0]["HasMinimal"] && (int)bab[0]["Minimal"]==0 &&
            (string)bab[1]["Value"]["Getters"][0]["m_StatValueType"]=="ModifiedValue" &&
            ((string)bab[2]["$type"]).EndsWith("RecalculateOnStatChange"),"native full BAB");
        Require(Resonance.Spells.Count==6 && Resonance.Spells["melee"].Count==13 &&
            Resonance.Spells["melee"]["ef768022b0785eb43a18969903c537c4"]==1 &&
            !Resonance.Spells["melee"].ContainsKey("645558d63604747428d55f0dd3a4cb58") &&
            Resonance.Spells.Where(k=>k.Key!="melee").Sum(k=>k.Value.Count)==22, "divine lists");
        Console.WriteLine("PASS 0.3.7: 44 frozen + 17 new tiers, linked cap, divine gate, metamagic, 3 pools, 4 toggles, dragon dice, archery, belt, BAB, chapter 4 stock, new/loaded slot totals and 35 spell grants");
    }

    static void Check0362(ModData data)
    {
        string[] tiers = { "da00a60a835a5de299e16e8829f1191e", "1545eee697df5e01a6289412c8fafade",
                           "7e39bc5bfe2b56ed826802c4c61eb9cd" };
        for (int i = 0; i < tiers.Length; i++)
        {
            var t = Resonance.Tiers[4+i];
            Require(t.s == 0 && t.need == 10 + 2*i && t.id == tiers[i], "frozen Lich tier " + i);
        }
        foreach (var tier in Resonance.Tiers)
            Require(((EquipmentIndex.Feature(tier.guid) & GearMask.LichDamage) != 0) ==
                    (tier.s == 0 && tier.need >= 10), "Lich equipment filter");
        var feast = BlueprintGuid.Parse("edf6e91ca5a468849b8326bcc9c569b2");
        var other = BlueprintGuid.Parse("03944622fbe04824684ec29ff2cec6a7");
        Require(LichDamage.Matches(SpellSchool.Necromancy, other, BlueprintGuid.Empty) &&
                LichDamage.Matches(SpellSchool.Conjuration, feast, BlueprintGuid.Empty) &&
                LichDamage.Matches(SpellSchool.None, other, feast) &&
                !LichDamage.Matches(SpellSchool.Conjuration, other, BlueprintGuid.Empty), "school, Lich and parent");
        for (int n = 0; n <= 100; n++)
            Require(LichDamage.ExtraDice(n, false, false) == 0 &&
                    LichDamage.ExtraDice(n, true, false) == (35*n+99)/100 &&
                    LichDamage.ExtraDice(n, false, true) == (50*n+99)/100 &&
                    LichDamage.ExtraDice(n, true, true) == (85*n+99)/100, "single rounding " + n);
        var dice = new DiceFormula(35, DiceType.D6);
        var low = new EnergyDamage(dice, DamageEnergyType.Unholy);
        var lowHit = new RuleDealDamage(null, null, low);
        var source = new Kingmaker.EntitySystem.EntityFact();
        LichDamage.Scale(lowHit, true, false, source);
        Require(low.Dice.ModifiedValue.Rolls == 48, "10 points at CL35");
        var copied = low.Copy();
        LichDamage.Scale(new RuleDealDamage(null, null, copied), true, false, source);
        Require(copied.Dice.ModifiedValue.Rolls == 48 && copied.Dice.Modifications.Count == 1,
                "native Copy retains the tier modifier");
        var unholy = new EnergyDamage(dice, 7, DamageEnergyType.Unholy) { BonusPercent = 15 };
        unholy.EmpowerBonus.Set(1.5f, Metamagic.Empower);
        unholy.CalculationType.Set(DamageCalculationType.Maximized, Metamagic.Maximize);
        var physical = new PhysicalDamage(new ModifiableDiceFormula(dice), 0, PhysicalDamageForm.Piercing);
        var untyped = new UntypedDamage(new DiceFormula(1, DiceType.D8), 0);
        var negative = new EnergyDamage(dice, DamageEnergyType.NegativeEnergy) { PreRolledValue = 201 };
        var flat = new DirectDamage(DiceFormula.Zero, 8);
        var precision = new DirectDamage(dice) { Precision = true };
        var bundle = new DamageBundle(unholy, physical, negative, untyped, flat, precision);
        var hit = new RuleDealDamage(null, null, bundle);
        LichDamage.Scale(hit, true, true, null);
        var harvest = new EnergyDamage(dice, DamageEnergyType.Unholy);
        bundle.Add(harvest);
        LichDamage.Scale(hit, true, true, null);
        LichDamage.ApplyDomain(hit);
        LichDamage.ApplyDomain(hit);
        Require(unholy.Dice.BaseFormula.Rolls == 35 && unholy.Dice.ModifiedValue.Rolls == 65 &&
                unholy.Dice.ModifiedValue.Dice == DiceType.D6 && unholy.Dice.Modifications.Count == 1 &&
                unholy.Bonus == 7 && unholy.EmpowerBonus.Value == 1.5f &&
                unholy.CalculationType.Value == DamageCalculationType.Maximized &&
                unholy.BonusPercent == 55, "metamagic, bonus and re-entry");
        Require(physical.Dice.ModifiedValue.Rolls == 65 && negative.Dice.ModifiedValue.Rolls == 65 &&
                negative.PreRolledValue == 201 && untyped.Dice.ModifiedValue == new DiceFormula(2, DiceType.D8) &&
                !flat.Dice.HasModifications && flat.Bonus == 8 &&
                new BaseDamage[]{flat,physical,negative,untyped}.All(d => d.BonusPercent == 40), "damage types and AoE");
        var separate = new EnergyDamage(dice, DamageEnergyType.Unholy);
        var secondary = new RuleDealDamage(null, null, separate);
        LichDamage.Prepare(secondary);
        LichDamage.ApplyDomain(secondary);
        secondary.IsFake = true;
        LichDamage.Prepare(secondary);
        Require(new BaseDamage[]{precision,harvest,separate}.All(d => !d.Dice.HasModifications && d.BonusPercent == 0),
                "precision and both Soul Harvest paths");
        Console.WriteLine("PASS 0.3.6.2: CL35 35/48/65, single rounding, parent, 4 damage types, metamagic, +40 once, Soul Harvest");

        const string ability = "072da6f286eb5549b4684d65d5df00e3";
        const string pool = "5f6d4a01155656fbbc5f6929926a5d7d";
        const string buff = "0d6d89569382526c8b32418014e11c84";
        const string gate = "c91d0fac754d5f4a939e42035c31a1df";
        Func<string,JToken> read = id => JObject.Parse(File.ReadAllText(
            data.BlueprintFiles.Single(f => f.EndsWith("." + id + ".jbp"))))["Data"];
        Func<JToken,string,JToken> component = (bp, type) => bp["Components"].Single(
            c => ((string)c["$type"]).EndsWith(", " + type));
        var eternal = read(tiers[2]);
        var skill = read(ability);
        var resource = read(pool);
        var bonus = component(eternal, "IncreaseResourceAmountBySharedValue");
        Require(WitheringDomain.Tier.ToString() == tiers[2] && WitheringDomain.Buff.ToString() == buff &&
                (string)component(eternal, "AddFacts")["m_Facts"].Single() == "!bp_" + ability &&
                !(bool)component(eternal, "AddFacts")["DoNotRestoreMissingFacts"], "tier grant on load");
        int baseUses = (int)resource["m_MaxAmount"]["BaseValue"];
        Require(baseUses == 2 && !(bool)resource["m_UseMax"] && !(bool)resource["m_MaxAmount"]["IncreasedByLevel"] &&
                (string)bonus["m_Resource"] == "!bp_" + pool && !(bool)bonus["Decrease"] &&
                (string)bonus["Value"]["ValueType"] == "CasterProperty" &&
                (string)bonus["Value"]["Property"] == "MythicLevel" &&
                new[]{3,5,8,10}.Select(rank => baseUses + rank).SequenceEqual(new[]{5,7,10,12}), "2 + MythicLevel");
        var cost = component(skill, "AbilityResourceLogic");
        var fx = component(skill, "AbilitySpawnFx");
        Require((string)skill["ActionType"] == "Free" && (string)skill["Range"] == "Personal" &&
                (string)skill["Type"] == "Supernatural" && (bool)skill["CanTargetSelf"] && (bool)skill["NotOffensive"] &&
                !(bool)skill["CanTargetEnemies"] && !(bool)skill["CanTargetPoint"] && !(bool)skill["m_IsFullRoundAction"] &&
                (bool)cost["m_IsSpendResource"] && (int)cost["Amount"] == 1 &&
                (string)cost["m_RequiredResource"] == "!bp_" + pool, "free personal resource spend");
        Require((string)fx["$type"] == "c788cf748ec86bc45b986ac4de28cf45, AbilitySpawnFx" &&
                (string)fx["Time"] == "OnApplyEffect" && (string)fx["Anchor"] == "Caster" &&
                fx["PrefabLink"].ToObject<Kingmaker.ResourceLinks.PrefabLink>().AssetId == "d80d51c0a08f35140b10dd1526e540c4",
                "Dazzling Display FX");
        var actions = component(skill, "AbilityEffectRunAction")["Actions"]["Actions"];
        Require((string)component(skill, "AbilityCasterHasNoFacts")["m_Facts"].Single() == "!bp_" + gate &&
                actions.Count() == 2 && ((string)read(gate)["m_Flags"]).Contains("HiddenInUi"), "round lockout");
        foreach (string id in new[]{gate,buff})
        {
            var action = actions.Single(a => (string)a["m_Buff"] == "!bp_" + id);
            var duration = action["DurationValue"];
            Require((bool)action["ToCaster"] && !(bool)action["Permanent"] && !(bool)action["UseDurationSeconds"] &&
                    (string)duration["Rate"] == "Rounds" && !(bool)duration["m_IsExtendable"] &&
                    (int)duration["BonusValue"]["Value"] == (id == gate ? 1 : 2) &&
                    (string)read(id)["Stacking"] == "Replace", "refresh without stacking " + id);
        }
        var loc = data.Loc.ToDictionary(l => l.Key);
        foreach (var t in Resonance.Tiers.Skip(4).Take(3))
        {
            var row = loc[(string)read(t.id)["m_Description"]["m_Key"]];
            Require(row.Zh == t.desc && row.En == t.descEn, "bilingual preview " + t.id);
        }
        string banned = "\u547d\u5323";
        Require(data.Loc.All(l => !l.Zh.Contains(banned) && !l.En.Contains(banned)), "forbidden term");
        Require((string)skill["m_Icon"]["guid"] == "d5d64933cb961d240ac685f5ae6e976e" &&
                JToken.DeepEquals(skill["m_Icon"], read(buff)["m_Icon"]) &&
                JToken.DeepEquals(skill["m_DisplayName"], read(buff)["m_DisplayName"]) &&
                (string)skill["m_DisplayName"]["m_Key"] == "e74fc84b-5d25-58f7-8034-6552cf8a9b3e" &&
                (string)skill["m_Description"]["m_Key"] == "6356bc71-0c13-50f5-935a-6d862cb638b1" &&
                (string)read(buff)["m_Description"]["m_Key"] == "462f2bfb-665c-52d2-9ec8-7afb51911fc1", "skill and buff text");
        Console.WriteLine("PASS 0.3.6.2: frozen GUIDs, free action, 2 + MythicLevel, 1/2 rounds, FX, locales and previews");
    }

    static void CheckCastingFixes()
    {
        var w = new ChainWindow();
        var t = new object();
        var now = TimeSpan.Zero;
        Require(w.Generation == 0 && w.Offer(t, now) && w.Generation == 1, "first generation");
        long first = w.Generation;
        Require(!w.Offer(t, now) && w.Generation == first && w.Matches(first,t,t), "same round generation");
        Require(ChainCasting.KeepTurn(w,t,now,true,true) &&
            !ChainCasting.KeepTurn(w,t,now,false,true) && !ChainCasting.KeepTurn(w,t,now,true,false) &&
            !ChainCasting.KeepTurn(w,new object(),now,true,true), "HasExtraAction entitlement and buff");
        Require(w.TryReserve(t,now) && !ChainCasting.KeepTurn(w,t,now,true,true), "reserved window cannot hold turn");
        w.Finish(true);
        Require(!ChainCasting.KeepTurn(w,t,now,true,true), "spent window cannot hold turn");
        var next = new object();
        Require(w.Offer(next,now) && w.Generation == 2 && !w.Matches(first,next,next) &&
            !w.Matches(2,t,next) && w.Matches(2,next,next), "stale command and stale turn");
        w = new ChainWindow();
        Require(w.Offer(null,now) && !ChainCasting.KeepTurn(w,null,now,true,true) &&
            !w.Offer(null,TimeSpan.FromMilliseconds(5999)) && w.Generation == 1 &&
            w.Offer(null,TimeSpan.FromSeconds(6)) && w.Generation == 2 && !w.Matches(1,null,null), "realtime reopen");
        var abilityType = typeof(Kingmaker.UnitLogic.Abilities.AbilityData);
        var original = (Kingmaker.UnitLogic.Abilities.AbilityData)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(abilityType);
        var replacement = (Kingmaker.UnitLogic.Abilities.AbilityData)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(abilityType);
        var record = new ChainCasting.ChainCommand { OriginalSpell = original, ConstructedSpell = original };
        Require(record.Accepts(original) && !record.Accepts(replacement) && !record.Accepts(null), "original vs unrelated spell");
        replacement.WasSubstituted = true;
        Require(record.Accepts(replacement), "engine-substituted spell");
        var extra = typeof(ChainCasting).GetNestedType("ExtraAction", All).GetMethod("Postfix", All);
        foreach (bool result in new[] { true, false })
        {
            object[] args = { null, null, result };
            extra.Invoke(null,args);
            Require((bool)args[2] == result, "HasExtraAction null and original result");
        }
        Require(!ChainCasting.SwiftReady(true) && ChainCasting.SwiftReady(false) && ChainCasting.SwiftReady(null),
            "Swift cooldown gates conversion only");
        Require(typeof(Dual).GetMethod("SwiftWord", All) != null && !Dual.SwiftWord(null), "edict predicate retained");

        var cache = new ResonanceMagic.PriceCache();
        var unit = new object();
        var book = new object();
        var bookId = BlueprintGuid.Parse("d09794fb6f93e4a40929a965b434070d");
        var id = BlueprintGuid.Parse("7d721be6d74f07f4d952ee8d6f8f44a0");
        var key = ValueTuple.Create(unit,book,bookId,id,10,Metamagic.Empower,0);
        int cost;
        Require(!cache.TryRead(key,false,true,0,out cost), "cold quote");
        cache.Store(key,0,3);
        Require(cache.TryRead(key,false,true,1,out cost) && cost == 3 &&
            cache.TryRead(key,false,true,499,out cost) && cost == 3, "repeated redraw quote");
        Require(!cache.TryRead(key,false,false,2,out cost) && !cache.TryRead(key,false,true,500,out cost),
            "real action bypass and timeout");
        var other = key;
        other.Item1 = new object();
        Require(!cache.TryRead(other,false,true,2,out cost), "owner isolation");
        other = key; other.Item2 = new object();
        Require(!cache.TryRead(other,false,true,2,out cost), "book isolation");
        other = key; other.Item3 = id;
        Require(!cache.TryRead(other,false,true,2,out cost), "book blueprint");
        other = key; other.Item4 = bookId;
        Require(!cache.TryRead(other,false,true,2,out cost), "spell blueprint");
        other = key; other.Item5 = 9;
        Require(!cache.TryRead(other,false,true,2,out cost), "level isolation");
        other = key; other.Item6 = Metamagic.Extend;
        Require(!cache.TryRead(other,false,true,2,out cost), "mask isolation");
        other = key; other.Item7 = 1;
        Require(!cache.TryRead(other,false,true,2,out cost), "heighten isolation");
        Require(cache.TryRead(key,true,true,2,out cost) && cost == 0 &&
            !cache.TryRead(key,false,true,3,out cost), "restored entitlement overrides and forgets old price");
        cache.Store(key,4,2);
        cache.Clear();
        Require(!cache.TryRead(key,false,true,5,out cost), "explicit invalidation");
        cache.Store(key,5,0);
        Require(cache.TryRead(key,false,true,6,out cost) && cost == 0, "new quote after invalidate");

        Require(!new Settings().EnableCastDiagnostics && !CastDiagnostics.Enabled, "diagnostics default off");
        var fields = typeof(CastDiagnostics).GetNestedType("Fields", All).GetFields(All);
        Require(fields.Length == 5 && fields.All(f => f.GetValue(null) is FieldInfo), "diagnostic field bindings");
        var sim = AccessTools.Field(typeof(Kingmaker.Controllers.Clicks.PointerController),"SimulatingClick");
        foreach (var methodName in new[] { "CommandCreated", "Ready", "ActionTypePostfix" })
        {
            var body = PatchProcessor.GetOriginalInstructions(typeof(ChainCasting).GetMethod(methodName, All));
            Require(body.Any(op => op.LoadsField(sim)) == (methodName == "CommandCreated"), "simulation guard " + methodName);
        }
        var draw = PatchProcessor.GetOriginalInstructions(typeof(ChainCasting).GetMethod("DrawSettings",All));
        Require(draw.Any(op => op.opcode == System.Reflection.Emit.OpCodes.Ldstr && ((string)op.operand).Contains("施法与选敌诊断日志")) &&
            draw.Any(op => op.opcode == System.Reflection.Emit.OpCodes.Ldstr && ((string)op.operand).Contains("Cast and targeting diagnostics")),
            "UMM bilingual diagnostic switch");
        var serializer = new System.Xml.Serialization.XmlSerializer(typeof(Settings));
        var oldSettings = (Settings)serializer.Deserialize(new StringReader("<Settings><EnableChainCasting>true</EnableChainCasting></Settings>"));
        Require(!oldSettings.EnableCastDiagnostics, "diagnostics off for existing installs");
        using (var xml = new MemoryStream())
        {
            oldSettings.EnableCastDiagnostics = true;
            serializer.Serialize(xml,oldSettings);
            xml.Position = 0;
            Require(((Settings)serializer.Deserialize(xml)).EnableCastDiagnostics, "diagnostics persists");
        }
        CastDiagnostics.Configure(true);
        Require(CastDiagnostics.Enabled, "diagnostics opt-in");
        CastDiagnostics.Configure(false);
        Require(!CastDiagnostics.Enabled, "diagnostics reset");
        var ring = new CastDiagnostics.ClickHistory();
        for (int i=1; i<=20; i++)
            Require(ring.Add(i,true,false,"sample"+i) == (i == 4), "only one dump for sustained dirty state");
        Require(ring.Count == 16 && ring.Dump().StartsWith("[CLICK] | sample5 |") && ring.Dump().EndsWith("sample20"),
            "click ring order");
        Require(ring.Add(20,true,true,"denial") && ring.Count == 16 && ring.Dump().EndsWith("denial"),
            "denial replaces sample in same frame");
        Require(!ring.Add(20,true,true,"denial"), "no repeated denial dump in one frame");
        Console.WriteLine("PASS: generation, replacements guard, automatic end, Swift cooldown, UI price reuse and invalidation, opt-in diagnostics and 16-frame ring");
    }

    static int Main()
    {
        try
        {
            var asm = typeof(Resonance).Assembly;
            var path = Path.GetFullPath("package/HeroesEquipmentMod");
            Require(asm.ManifestModule.ModuleVersionId == Assembly.ReflectionOnlyLoad(
                File.ReadAllBytes(Path.Combine(path,"HeroesEquipmentMod.dll"))).ManifestModule.ModuleVersionId, "DLL mismatch");
            CheckHooks(asm);
            CheckCastingFixes();
            Resonance.Load(path);
            Check0353(path);
            CheckLooks(path);
            CheckStaffs(path);
            CheckEquipmentUpdates();
            CheckRules();
            var main = HeroesEquipmentMod.ModData.Load(path);
            var extra = main.Ashan;
            CheckUnified(path, main);
            Require(main.PrimaryItems.Count == 51 && extra.Items.Count == 107 &&
                main.Mechanics.Count == 299 && extra.Mechanics.Count == 58, "manifest load");
            CheckWilcer(main.BlueprintFiles, main.Vendors.Select(v => v.Item));
            CheckWeaponDamage(main, extra);
            CheckPurify();
            CodexPanel.Init(main);
            CheckCodex();
            CheckPerformance(main, extra);
            Check0362(main);
            CheckFields(main.Mechanics);
            CheckFields(extra.Mechanics);
            var cfg = JObject.Parse(File.ReadAllText(path+"/data/resonance.json"));
            Check0351();
            Check035(path, cfg);
            Check037(main,cfg);
            Check038(main);
            Check0381(main);
            Check0383(main,path);
            var ids = cfg["items"].Select(i => BlueprintGuid.Parse((string)i["id"])).ToArray();
            var cases = JArray.Parse(File.ReadAllText("tests.json"));
            var scores = new Resonance.Scores();
            foreach (var c in cases)
            {
                var gear = new HashSet<BlueprintGuid>(c["items"].Select(x => ids[(int)x-1]));
                var weapons = gear.Where(id => Resonance.Membership(id).weapon).ToArray();
                Require(weapons.Length <= 2, "outfit hands");
                string line = string.Join(",",scores.Calculate(gear, weapons.FirstOrDefault(),
                    weapons.Skip(1).FirstOrDefault(), (bool?)c["dual"] ?? false));
                Require(line == (string)c["expect"], c["name"] + " actual " + line);
            }
            Require(scores.Calculate(new HashSet<BlueprintGuid>(),BlueprintGuid.Empty,BlueprintGuid.Empty,false).All(p => p == 0) &&
                !scores.CanUnlockTop.Any(x => x), "no score carryover");
            Console.WriteLine("PASS: incremental updates, shared scores, " + cases.Count + " outfits, parsed mechanics, chain casting, shields, legacy loading, flame targets, shields in active and backup slots and resonance previews");
            return 0;
        }
        catch (ReflectionTypeLoadException error)
        {
            foreach (var e in error.LoaderExceptions) Console.WriteLine(e.Message);
            return 1;
        }
        catch (Exception error) { Console.WriteLine(error); return 1; }
    }
}
