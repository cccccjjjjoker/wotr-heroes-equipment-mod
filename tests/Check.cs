using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Reflection;
using HarmonyLib;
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
        Require(classes == 39 && hooks == 42 && attach == 1 && detach == 1 && locale == 1, "Patch inventory");
        var handlers = asm.GetTypes().Where(t => t.GetInterfaces().Any(i =>
            i.Name.StartsWith("IGlobalRulebookHandler"))).ToArray();
        Require(handlers.Length == 1 && handlers[0] == typeof(EquipmentRules) &&
            handlers[0].GetInterfaces().Count(i => i.Name.StartsWith("IGlobalRulebookHandler")) == 20,
            "Expected a single dispatcher for 20 rule types");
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
