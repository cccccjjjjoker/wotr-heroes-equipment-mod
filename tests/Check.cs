using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Reflection;
using HarmonyLib;
using Dual = HeroesEquipmentExpansion.ExpansionMechanics;
using Kingmaker.UI.UnitSettings;
using Kingmaker.UnitLogic.ActivatableAbilities;
using Kingmaker.EntitySystem.Stats;
using HeroesEquipmentMod;
using Kingmaker.Blueprints;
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
        Require(!Driver.RebindColdShortcut(ui, stale, null) && stale.HasActionBarSlot, "Keep backup shortcut");
        Require(Driver.RebindColdShortcut(ui, stale, live) && !stale.HasActionBarSlot && live.HasActionBarSlot
            && ReferenceEquals(old.ActivatableAbility, live), "Reconnect disabled shortcut");
        ui.SetSlot(new MechanicActionBarSlotActivableAbility { ActivatableAbility = stale }, 29);
        Require(Driver.RebindColdShortcut(ui, stale, live), "Remove stale duplicate");
        var slots = (MechanicActionBarSlot[])typeof(UnitUISettings).GetField("m_Slots", All).GetValue(ui);
        Require(slots[29] == null && ReferenceEquals(slots[30], old) && ReferenceEquals(slots[31], neighbor)
            && !stale.HasActionBarSlot && live.HasActionBarSlot && other.HasActionBarSlot
            && !Driver.RebindColdShortcut(ui, stale, live), "Preserve neighbor and avoid repeat updates");
        ui.SetSlot(null, 30);
        Require(!live.HasActionBarSlot, "Shortcut reference count balanced");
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
        Require(cfg["sets"].Count() == 10 && cfg["tiers"].Count() == 44 && cfg["items"].Count() == 153, "Resonance dimensions");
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

        var images = Directory.GetFiles(path, "*.png", SearchOption.AllDirectories)
            .Where(x => Path.GetFileName(Path.GetDirectoryName(x)) == "icons").ToArray();
        Require(images.Length == 153, "Icon coverage");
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
        Console.WriteLine("PASS: 153 distinct transparent icons, 10 sets, 44 tiers, 22 party effects, spell recovery, healing and rest income");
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
                var tip = string.Join(" ",Resonance.Preview(staff,new int[10],backup,true,true,t=>false));
                Require(!tip.Contains("圣堂守护与天使联盟") && tip.Contains("魔导师与先知") && tip.Contains("圣言先知"),staff.name);
            }
            foreach(int set in new[]{2,3,8})
            {
                var ids = new HashSet<BlueprintGuid>();
                var scores = new Resonance.Scores();
                foreach(var core in items.Where(i=>i.core==set && i.p[set]>0 && !i.weapon && !i.universal))
                {
                    ids.Add(BlueprintGuid.Parse(core.id));
                    int initial=scores.Calculate(ids)[set];
                    ids.Add(BlueprintGuid.Parse(staff.id));
                    Require(scores.Calculate(ids)[set]==initial+(set==3?0:1),staff.name+" core");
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
        Require(classes == 48 && hooks == 51 && attach == 1 && detach == 1 && locale == 1, "Patch inventory");
        var handlers = asm.GetTypes().Where(t => t.GetInterfaces().Any(i =>
            i.Name.StartsWith("IGlobalRulebookHandler"))).ToArray();
        Require(handlers.Length == 1 && handlers[0] == typeof(EquipmentRules) &&
            handlers[0].GetInterfaces().Count(i => i.Name.StartsWith("IGlobalRulebookHandler")) == 19,
            "Expected a single dispatcher for 19 rule types");
    }

    static void CheckEquipmentUpdates()
    {
        Require(typeof(UnityEngine.MonoBehaviour).IsAssignableFrom(typeof(HeroesEquipmentMod.Driver))
            && !typeof(UnityEngine.MonoBehaviour).IsAssignableFrom(typeof(HeroesEquipmentExpansion.Driver))
            && typeof(HeroesEquipmentExpansion.Driver).GetMethod("Update", All) == null,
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
        Require(!w.Pending && !w.IsAvailable(turn, time) && !w.Offer(new object(), time), "once");
        w = new ChainWindow();
        w.Offer(turn, time);
        Require(!w.IsAvailable(new object(), time) && !w.IsAvailable(null, time), "turn expiry");
        Require(!ChainCasting.CanFollow(0) && w.IsAvailable(turn, time), "cantrip does not consume");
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
        for (int level = 0; level <= 10; level++)
        {
            Require(ChainCasting.CanPrime(level,true,false,true,false) == (level >= 5) &&
                !ChainCasting.CanPrime(level,false,false,true,false) &&
                ChainCasting.CanPrime(level,false,true,true,false) &&
                !ChainCasting.CanPrime(level,true,true,false,false) &&
                !ChainCasting.CanPrime(level,true,true,true,true) &&
                ChainCasting.CanFollow(level) == (level >= 1 && level <= 4), "level " + level);
        }
        Require(ChainCasting.IsLichSpell(BlueprintGuid.Parse("bbbcaa880ac0fa0479ce3ee8ac937d50")) &&
            !ChainCasting.IsLichSpell(BlueprintGuid.Parse("03944622fbe04824684ec29ff2cec6a7")), "exclusive lich spells");
        var t = Resonance.Tiers.Single(x => x.s == 0 && x.need == 8);
        Require(t.id == ChainCasting.TierId && Resonance.Description(t,true,true).Contains("自由动作") &&
            !Resonance.Description(t,true,false).Contains("冥法连咏") &&
            Resonance.Description(t,false,true).Contains("free action") &&
            !Resonance.Description(t,false,false).Contains("Chain Casting"), "chain text");
        var core = new Resonance.Item { core = 0, p = new int[] {2,0,0,0,0,0,0} };
        var any = new Resonance.Item { core = -1, universal = true, p = new int[] {1,1,1,1,1,1,1} };
        var score = new int[] {8,0,0,0,0,0,0};
        Func<Resonance.Tier,bool> lit = tier => tier.need <= 8;
        var shop = Resonance.Preview(core,null,false,true,true,lit).ToArray();
        var worn = Resonance.Preview(core,score,false,true,false,lit).ToArray();
        Require(shop.Count(line => line.Contains("◇")) == 7 && shop.Any(line => line.Contains("一至四环"))
            && worn.First().Contains("8 / 14") && worn.Count(line => line.Contains("◆")) == 4 &&
            worn.Count(line => line.Contains("◇")) == 3 && !worn.Any(line => line.Contains("冥法连咏")), "shop and equipped");
        Require(Resonance.Preview(core,null,true,false,true,lit).First().Contains("not counted") &&
            Resonance.Preview(any,null,false,true,true,lit).Count() == 2 &&
            Resonance.Preview(any,new int[7],false,true,true,lit).Count() == 2 &&
            Resonance.Preview(any,score,false,false,true,lit).Count(line => line.Contains("[Resonance")) == 1, "universal and backup");
        // Both shields are Sanctuary core items, not weapons. A backup shield only previews tiers.
        var shield = new Resonance.Item { weapon = false, core = 3, p = new int[] {0,0,0,1,0,0,0} };
        var shieldScore = new int[] {0,0,0,8,0,0,0};
        foreach (bool zh in new[] { true, false })
        {
            var inactive = Resonance.Preview(shield, null, true, zh, true, lit).ToArray();
            var equipped = Resonance.Preview(shield, shieldScore, false, zh, true, lit).ToArray();
            int tiers = Resonance.Tiers.Count(tier => tier.s == 3);
            Require(inactive.First().Contains(zh ? "位于备用武器栏（当前未计分）" : "Inactive weapon set (not counted)")
                && !inactive.First().Contains(" / ") && !inactive.Any(line => line.Contains("◆"))
                && inactive.Count(line => line.Contains("◇") && line.Contains("#7A7168")) == tiers
                && equipped.First().Contains("8 / 8") && equipped.Count(line => line.Contains("◆")) == tiers,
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

    static void CheckPerformance(HeroesEquipmentMod.ModData main, HeroesEquipmentExpansion.ModData extra)
    {
        var settings = ChainCasting.Options;
        Require(settings.IndexTintItems && settings.ReuseCombatBuffers && settings.FilterEquipmentEvents &&
            settings.EventDrivenLocalization && settings.ReusePreviewScores, "performance defaults");
        EquipmentVisualTintPatch.Init(main, extra);
        Require(EquipmentVisualTintPatch.Bind(), "equipment delegates");
        foreach (var item in main.Items)
            Require(EquipmentVisualTintPatch.Style(item.ItemGuid) == (item.Slug == "spiders-helm" ? 1 : 0), item.Slug);
        foreach (var item in extra.Items)
            Require(EquipmentVisualTintPatch.Style(item.ItemGuid) == (item.Slug == "crag-hack-helmet" ? 2 : 0), item.Slug);
        Require(EquipmentVisualTintPatch.Style(BlueprintGuid.Empty) == 0, "unrelated item");
        EquipmentIndex.Init(main, extra);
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
            GearMask.InvisibleAttacks | GearMask.Reroll | GearMask.Concealment | GearMask.FirstRound), "flags " + all);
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

    static void CheckLooks(string path)
    {
        var ids = new HashSet<BlueprintGuid>();
        var models = new HashSet<string>();
        var items = Directory.GetFiles(path, "*.jbp", SearchOption.AllDirectories)
            .ToDictionary(p => Path.GetFileNameWithoutExtension(p).Split('.').Last());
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
            var maps = look.ReadMaps();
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
        Require(ids.Count == 46 && models.Count == 44 && hands == 21 && textures == 103, "appearance inventory");
        Require(painted[9] != painted[10] && painted[38] != painted[39], "shared model palettes");
        Require(EquipmentLook.Find(BlueprintGuid.Empty) == null, "unrelated item tinted");
        Console.WriteLine("PASS 0354: 46 looks, 21 hand models, 25 outfits, 103 dye maps, shared-model colors and opacity");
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

    static int Main()
    {
        try
        {
            var asm = typeof(Resonance).Assembly;
            var path = Path.GetFullPath("package/HeroesEquipmentMod");
            Require(asm.ManifestModule.ModuleVersionId == Assembly.ReflectionOnlyLoad(
                File.ReadAllBytes(Path.Combine(path,"HeroesEquipmentMod.dll"))).ManifestModule.ModuleVersionId, "DLL mismatch");
            CheckHooks(asm);
            Resonance.Load(path);
            Check0353(path);
            CheckLooks(path);
            CheckStaffs(path);
            CheckEquipmentUpdates();
            CheckRules();
            var main = HeroesEquipmentMod.ModData.Load(path);
            var extra = HeroesEquipmentExpansion.ModData.Load(Path.Combine(path,"Expansion"));
            Require(main.Items.Count == 51 && extra.Items.Count == 102 &&
                main.Mechanics.Count == 299 && extra.Mechanics.Count == 58, "manifest load");
            CheckPerformance(main, extra);
            CheckFields(main.Mechanics);
            CheckFields(extra.Mechanics);
            var cfg = JObject.Parse(File.ReadAllText(path+"/data/resonance.json"));
            Check0351();
            Check035(path, cfg);
            var ids = cfg["items"].Select(i => BlueprintGuid.Parse((string)i["id"])).ToArray();
            var cases = JArray.Parse(File.ReadAllText("tests.json"));
            var scores = new Resonance.Scores();
            foreach (var c in cases)
            {
                var gear = new HashSet<BlueprintGuid>(c["items"].Select(x => ids[(int)x-1]));
                string line = string.Join(",",scores.Calculate(gear));
                Require(line == (string)c["expect"], c["name"] + " actual " + line);
            }
            Require(scores.Calculate(new HashSet<BlueprintGuid>()).All(p => p == 0), "no score carryover");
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
