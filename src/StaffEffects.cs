using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using HarmonyLib;
using Kingmaker.Blueprints;
using Kingmaker.View.Equipment;
using UnityEngine;
using UnityModManagerNet;
using Object = UnityEngine.Object;

namespace HeroesEquipmentMod;

internal static class StaffEffects
{
    internal enum Accent { Spirit, Shadow, Storm, Frost, Fire, Plasma, Sun, Acid }

    internal sealed class Profile
    {
        internal readonly string Name;
        internal readonly float X, Y, Z;
        internal readonly int Rgb;
        internal readonly Accent Style;
        internal Profile(string name, float y, int rgb, Accent style, float x = 0f, float z = 0f)
        {
            Name = name;
            X = x;
            Y = y;
            Z = z;
            Rgb = rgb;
            Style = style;
        }
        internal Color Tint => new Color((Rgb >> 16)/255f, ((Rgb >> 8)&255)/255f, (Rgb&255)/255f);
    }

    // Coordinates are relative to the baked grip in the "model" child.
    internal static readonly Profile[] All =
    {
        new("StaffoftheNetherworld", .6284f, 0xb168ff, Accent.Shadow, -.01f, -.012f),
        new("LivingArtifact_NecromancersStaff", .6144f, 0x59dfef, Accent.Spirit),
        new("LivingArtifact_ThunderStaff", .6744f, 0x71afff, Accent.Storm),
        new("LivingArtifact_HavenStaff", .5914f, 0x93dfff, Accent.Frost),
        new("StaffofCrystalRose", .8664f, 0xff4932, Accent.Fire),
        new("LivingArtifact_WillOfUrgash", .6264f, 0xf43e22, Accent.Fire, 0, .02f),
        new("LivingArtifact_SoulreaverStaff", .5804f, 0xc159fa, Accent.Shadow),
        new("DragonboneStaff", .6354f, 0x96ee47, Accent.Acid, -.025f, .003f),
        new("LivingArtifact_StrongholdStaff", .5994f, 0xffb343, Accent.Fire),
        new("LivingArtifact_StaffOfTheTides", .6354f, 0x33c6eb, Accent.Frost),
        new("NamelessStaffs", .6214f, 0x9279ff, Accent.Plasma),
        new("LivingArtifact_TheOblivion", .6124f, 0x9856ff, Accent.Plasma),
        new("LivingArtifact_StaffOfSarAggreth", .6164f, 0xffd25a, Accent.Sun),
        new("Staff_Ashas_Eightfold", .6014f, 0x52eaa0, Accent.Spirit),
        new("LivingArtifact_StaffOfCleansing", .6504f, 0xfff6dc, Accent.Sun)
    };

    private static readonly string[] Chinese = { "关闭", "极简", "轻量", "完整" };
    private static readonly string[] English = { "Off", "Minimal", "Light", "Full" };
    private static readonly string[] Details =
    {
        "关闭额外光效，保留游戏原有附魔显示。", "仅点亮杖上晶石与饰纹。",
        "自发光和少量星屑（默认）。", "自发光、星屑和各法杖的专属粒子。"
    };
    private static readonly string[] DetailsEn =
    {
        "Disable extra effects and keep normal enchantments.", "Emissive crystals and ornaments only.",
        "Glow with a few motes (default).", "Glow, motes and a distinct particle effect for each staff."
    };

    internal static int Mode(bool enabled, bool held, bool visible, int option) =>
        !enabled || !held || !visible ? 0 : option is >= 0 and <= 3 ? option : 2;

    internal static void Draw(Settings settings, ModEntry entry, bool zh)
    {
        GUILayout.Label(zh ? "法杖光效（仅手持时）" : "Staff effects (while held)");
        int current = Mode(true, true, true, settings.StaffEffects);
        int next = GUILayout.Toolbar(current, zh ? Chinese : English);
        GUILayout.Label((zh ? Details : DetailsEn)[next]);
        if (next == settings.StaffEffects) return;
        settings.StaffEffects = next;
        settings.Save(entry);
        Refresh();
    }

    private static readonly Dictionary<string, Profile> Names = BuildNames();
    private static Dictionary<string, Profile> BuildNames()
    {
        var names = new Dictionary<string, Profile>(StringComparer.Ordinal);
        foreach (var profile in All) names.Add(profile.Name + "_hv(Clone)", profile);
        return names;
    }

    private static readonly Dictionary<GameObject, StaffLight> Active = new();
    private static readonly Dictionary<string, GameObject> Sources = new();
    private static readonly Dictionary<string, Texture2D> Masks = new();
    private static readonly HashSet<string> Warnings = new();

    internal static void Warn(string message)
    {
        if (Warnings.Add(message)) Main.ModEntry?.Logger.Warning("[staff] " + message);
    }

    internal static byte[] ReadMask(string name)
    {
        using var raw = typeof(StaffEffects).Assembly.GetManifestResourceStream("HEM.Staff." + name);
        using var zip = new GZipStream(raw, CompressionMode.Decompress);
        using var reader = new BinaryReader(zip);
        var bytes = reader.ReadBytes(256 * 256);
        if (bytes.Length != 65536 || zip.ReadByte() != -1) throw new InvalidDataException(name);
        return bytes;
    }

    private static Texture2D Mask(string name)
    {
        if (Masks.TryGetValue(name, out var mask) && mask) return mask;
        var data = ReadMask(name);
        mask = new Texture2D(256, 256, TextureFormat.Alpha8, false, true)
            { name = "HEM.Glow." + name, hideFlags = HideFlags.HideAndDontSave };
        mask.LoadRawTextureData(data);
        mask.Apply(false,true);
        Masks[name] = mask;
        return mask;
    }

    internal static (string id, string child) Source(Accent accent) => accent switch
    {
        Accent.Shadow => ("e098bc50ec458af4cb7c2d828db0ce18", "Rings (2)"),
        Accent.Storm => ("11e117b5eb3817e43a8f941e6b8ee9eb", "Lightning"),
        Accent.Frost => ("e9930f40a35b67c418e78a98c601c93b", "snezhinke"),
        Accent.Fire => ("98080b9ed84b7d845bc9549e99652048", "FlamesUp+OverDistance"),
        Accent.Plasma => ("8b4cdfa9278c16341b1e9e04c26bc8a3", "FlamesUp+OverDistance"),
        Accent.Sun => ("d739a9e236ba6164ab854b356bfb6ed5", "Sparks"),
        Accent.Acid => ("bfafef74d59950242915a8e294e6fac0", "Sparks"),
        _ => ("d7b9bfb16264e4d4aad2abef2c80f835", "Rings (4)")
    };

    private static ParticleSystem Emitter(string id, string child)
    {
        if (!Sources.TryGetValue(id, out var source) || !source)
        {
            source = ResourcesLibrary.TryGetResource<GameObject>(id, ignorePreloadWarning: true, hold: true);
            if (!source) throw new InvalidOperationException("Missing FX " + id);
            Sources[id] = source;
        }
        foreach (var ps in source.GetComponentsInChildren<ParticleSystem>(true))
            if (ps.name == child && ps.transform.childCount == 0 &&
                ps.GetComponent<ParticleSystemRenderer>()?.sharedMaterial) return ps;
        throw new InvalidOperationException("Missing emitter " + id + "/" + child);
    }

    // Track only HEM's own model instances. The inventory doll and the
    // character in the scene can have separate instances of the same item.
    internal static void Bind(GameObject root)
    {
        if (!root || !Names.TryGetValue(root.name, out var p) || Active.ContainsKey(root)) return;
        try
        {
            var mesh = root.transform.Find("model")?.GetComponent<MeshRenderer>();
            if (!mesh || !mesh.sharedMaterial) return;
            var light = root.AddComponent<StaffLight>();
            light.Init(mesh, p, Mask, Emitter, Warn, () => Active.Remove(root));
            Active.Add(root, light);
        }
        catch (Exception ex) { Warn(p.Name + " " + ex.Message); }
    }

    // ShowItem already accounts for doll room visibility and gets called
    // after every AttachModel. Never add a gameplay enchantment to the item.
    [HarmonyPatch(typeof(UnitViewHandSlotData), nameof(UnitViewHandSlotData.ShowItem))]
    private static class OnShow
    {
        private static void Postfix(UnitViewHandSlotData __instance)
        {
            var model = __instance.VisualModel;
            if (!model || !Active.TryGetValue(model, out var light) || !light) return;
            light.Held = __instance.IsInHand && __instance.IsActiveSet;
            Apply(light);
        }
    }

    private static void Apply(StaffLight light)
    {
        light.SetMode(Mode(Main.Enabled, light.Held, light.Visible, ChainCasting.Options.StaffEffects));
    }

    internal static void Refresh()
    {
        foreach (var light in Active.Values) if (light) Apply(light);
    }

    internal static void Release()
    {
        foreach (var light in Active.Values) if (light) light.SetMode(0);
        Active.Clear();
        foreach (var mask in Masks.Values) if (mask) Object.Destroy(mask);
        Masks.Clear();
        Sources.Clear();
    }
}
