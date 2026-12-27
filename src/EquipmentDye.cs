using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using Kingmaker.Blueprints;
using UnityEngine;

namespace HeroesEquipmentMod;

internal sealed partial class EquipmentLook
{
    internal readonly BlueprintGuid Item;
    internal readonly string Model;
    internal readonly int Number;
    internal bool Hand => Number <= 21;
    private readonly int[] swatches;
    private static readonly Dictionary<BlueprintGuid, EquipmentLook> ById = new();

    private EquipmentLook(int number, string id, string model, params int[] colors)
    {
        Number = number;
        Item = BlueprintGuid.Parse(id);
        Model = model;
        swatches = colors;
    }

    static EquipmentLook()
    {
        foreach (var look in All) ById.Add(look.Item, look);
    }

    internal static EquipmentLook Find(BlueprintGuid id) => ById.TryGetValue(id, out var look) ? look : null;

    // A map stores only a paint recipe per UV cell. Luminance, fine surface detail and
    // opacity still come from the game's own texture at its current resolution.
    internal sealed class Map
    {
        internal readonly int Width, Height;
        internal readonly byte[] Cells;
        internal readonly Recipe[] RecipeBook;
        internal Map(BinaryReader input, int width, int height, Recipe[] recipes)
        {
            Width = width;
            Height = height;
            RecipeBook = recipes;
            Cells = input.ReadBytes(checked(width * height));
            if (Cells.Length != width * height) throw new EndOfStreamException();
        }
    }

    internal Dictionary<string, Map> ReadMaps()
    {
        using var stream = typeof(EquipmentLook).Assembly.GetManifestResourceStream("HEM.Dyes." + Number);
        using var data = new GZipStream(stream, CompressionMode.Decompress);
        using var input = new BinaryReader(data);
        if (input.ReadByte() != 1 || input.ReadByte() != Number) throw new InvalidDataException();
        int count = input.ReadByte();
        var recipes = new Recipe[input.ReadByte()];
        for (int i = 0; i < recipes.Length; i++)
            recipes[i] = new Recipe(this, input.ReadByte(), input.ReadSByte(), input.ReadByte(), input.ReadByte());
        var maps = new Dictionary<string, Map>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < count; i++)
        {
            int width = input.ReadUInt16(), height = input.ReadUInt16();
            var name = Encoding.UTF8.GetString(input.ReadBytes(input.ReadByte()));
            maps.Add(name, new Map(input, width, height, recipes));
        }
        return maps;
    }

    // Precompute the non-linear parts once instead of evaluating pow/exp per texel.
    private static readonly float[] Tone = Curve(256, n => .12 + .79 * Math.Pow(n / 146d, .82));
    private static readonly float[] Highlight = Curve(256, n => .26 * Math.Pow(Math.Max(0, n - 168) / 93d, 2));
    private static readonly float[] Normalize = Curve(640, n => n <= 167 ? 1 : (167 + 65 * (1 - Math.Exp(-(n-167) / 110d))) / n);
    private static float[] Curve(int size, Func<int, double> function)
    {
        var values = new float[size];
        for (int i = 0; i < size; i++) values[i] = (float)function(i);
        return values;
    }

    internal readonly struct Recipe
    {
        private readonly float r, g, b, lift, rim, keep;
        private readonly bool ice;
        private readonly byte swatch;
        internal Recipe(EquipmentLook look, int key, int boost, int edge, int blend)
        {
            swatch = (byte)key;
            ice = key == 4; // Sar-Issus shaft, 75% #C2D4EB
            int main = look.swatches[0], accent = look.swatches[ice ? 2 : key];
            float mix = ice ? 1 : blend * .01f;
            r = (main >> 16) * (1 - mix) + (accent >> 16) * mix;
            g = ((main >> 8) & 255) * (1 - mix) + ((accent >> 8) & 255) * mix;
            b = (main & 255) * (1 - mix) + (accent & 255) * mix;
            lift = boost * .01f;
            rim = edge * .0035f;
            keep = ice ? .25f : look.Number == 2 ? .53f : .085f;
        }

        private static byte Channel(float c) => c <= 0 ? (byte)0 : c >= 255 ? (byte)255 : (byte)(c + .5f);
        internal Color32 GuardianMask(Color32 mask)
        {
            if (swatch == 2) return mask; // Straps and recessed lining.
            // R = roughness, B = metallic. Preserve fine variation and already metallic fasteners.
            int roughness = swatch == 0 ? 122 : 102;
            int metallic = swatch == 0 ? 184 : 210;
            mask.r = (byte)(roughness + (mask.r - 150) / 2);
            mask.b = (byte)Math.Max(metallic, (int)mask.b);
            return mask;
        }

        internal Color32 Paint(Color32 original)
        {
            int light = (original.r * 26 + original.g * 62 + original.b * 12 + 50) / 100;
            float tone = (ice ? .51f + .51f * light / 165 : Tone[light] + lift) * (1 - keep);
            float x = r * tone + original.r * keep, y = g * tone + original.g * keep, z = b * tone + original.b * keep;
            if (!ice)
            {
                int peak = (int)(Math.Max(Math.Max(x,y),z) + .5f);
                float spec = Highlight[light] + rim, factor = Normalize[peak] * (1 - spec);
                x = x * factor + 234 * spec;
                y = y * factor + 238 * spec;
                z = z * factor + 242 * spec;
            }
            return new Color32(Channel(x), Channel(y), Channel(z), original.a);
        }
    }

    internal static void Apply(Map map, Color32[] pixels, int width, int height, bool guardianMask = false)
    {
        var columns = new int[width];
        for (int x = 0; x < width; x++) columns[x] = (2*x + 1) * map.Width / (2*width);
        for (int y = 0; y < height; y++)
        {
            int row = (2*y + 1) * map.Height / (2*height) * map.Width;
            for (int x = 0, p = y*width; x < width; x++, p++)
            {
                var recipe = map.RecipeBook[map.Cells[row + columns[x]]];
                pixels[p] = guardianMask ? recipe.GuardianMask(pixels[p]) : recipe.Paint(pixels[p]);
            }
        }
    }
}
