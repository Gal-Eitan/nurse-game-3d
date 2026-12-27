using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Menu: Tools > Last Shift > Generate Placeholder Icons
/// Writes 16x16 pixel-art placeholder sprites (matching the 2D item icon style) to
/// Assets/Art/Icons/Generated for items that have no art yet. Replace freely with real art.
/// </summary>
public static class PlaceholderIconGenerator
{
    public const string Folder = "Assets/Art/Icons/Generated";

    private static readonly Dictionary<char, Color32> Palette = new()
    {
        { '.', new Color32(0, 0, 0, 0) },
        { 'o', new Color32(24, 28, 36, 255) },     // outline
        { 'W', new Color32(255, 255, 255, 255) },  // highlight
        { 'L', new Color32(236, 236, 228, 255) },  // label
        { 'B', new Color32(120, 190, 255, 255) },  // water blue
        { 'C', new Color32(40, 90, 200, 255) },    // dark blue cap
        { 'G', new Color32(90, 190, 110, 255) },   // disinfectant green
        { 'H', new Color32(210, 214, 220, 255) },  // sprayer head grey
        { 'R', new Color32(220, 50, 50, 255) },    // red cross / cap
        { 'T', new Color32(245, 240, 225, 255) },  // ointment tube
        { 'S', new Color32(190, 196, 206, 255) },  // blister foil
        { 'P', new Color32(240, 120, 180, 255) },  // pink pill
    };

    // Each map is 16 rows of 16 characters, top row first.
    private static readonly Dictionary<string, string[]> Icons = new()
    {
        {
            "Icon_Water",
            new[]
            {
                "................",
                "......oooo......",
                "......oCCo......",
                "......oCCo......",
                ".....oooooo.....",
                "....oBBBBBBo....",
                "....oBWBBBBo....",
                "....oBWBBBBo....",
                "....oLLLLLLo....",
                "....oLCCCCLo....",
                "....oLLLLLLo....",
                "....oBWBBBBo....",
                "....oBBBBBBo....",
                "....oBBBBBBo....",
                ".....oooooo.....",
                "................",
            }
        },
        {
            "Icon_Disinfectant",
            new[]
            {
                "................",
                ".....oooooo.....",
                "....oHHHHHHooo..",
                "....oHHHHHHHHHo.",
                ".....oooHHoooo..",
                ".......oHHo.....",
                ".....oooooooo...",
                "....oGGGGGGGGo..",
                "....oGWGGGGGGo..",
                "....oLLLRLLLLo..",
                "....oLLRRRLLLo..",
                "....oLLLRLLLLo..",
                "....oGWGGGGGGo..",
                "....oGGGGGGGGo..",
                ".....oooooooo...",
                "................",
            }
        },
        {
            "Icon_Ointment",
            new[]
            {
                "................",
                "................",
                "................",
                "................",
                "..oooooooooo....",
                ".oTTTTTTTTTToo..",
                "oTWWWWWWWWWTTRo.",
                "oTTTRTTTTTTTTRRo",
                "oTTRRRTTTTTTTRRo",
                "oTTTRTTTTTTTTRo.",
                ".oTTTTTTTTTToo..",
                "..oooooooooo....",
                "................",
                "................",
                "................",
                "................",
            }
        },
        {
            "Icon_Antihistamine",
            new[]
            {
                "................",
                "................",
                "..oooooooooooo..",
                "..oSSSSSSSSSSo..",
                "..oSPPSPPSPPSo..",
                "..oSPPSPPSPPSo..",
                "..oSSSSSSSSSSo..",
                "..oSPPSPPSPPSo..",
                "..oSPPSPPSPPSo..",
                "..oSSSSSSSSSSo..",
                "..oSPPSPPSPPSo..",
                "..oSPPSPPSPPSo..",
                "..oSSSSSSSSSSo..",
                "..oooooooooooo..",
                "................",
                "................",
            }
        },
    };

    [MenuItem("Tools/Last Shift/Generate Placeholder Icons")]
    public static void GenerateAll()
    {
        Directory.CreateDirectory(Folder);

        foreach (KeyValuePair<string, string[]> icon in Icons)
            Write(icon.Key, icon.Value);

        AssetDatabase.Refresh();

        foreach (string name in Icons.Keys)
            ConfigurePixelSprite($"{Folder}/{name}.png");

        Debug.Log($"Generated {Icons.Count} placeholder icons in {Folder}");
    }

    private static void Write(string name, string[] rows)
    {
        if (rows.Length != 16)
            throw new System.ArgumentException($"{name}: expected 16 rows, got {rows.Length}");

        var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);

        for (int y = 0; y < 16; y++)
        {
            string row = rows[y];
            if (row.Length != 16)
                throw new System.ArgumentException($"{name}: row {y} has {row.Length} characters");

            for (int x = 0; x < 16; x++)
            {
                if (!Palette.TryGetValue(row[x], out Color32 c))
                    throw new System.ArgumentException($"{name}: unknown palette key '{row[x]}'");

                tex.SetPixel(x, 15 - y, c); // texture origin is bottom-left
            }
        }

        File.WriteAllBytes($"{Folder}/{name}.png", tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
    }

    /// <summary>Imports a texture as a crisp single sprite, matching the 2D item icons.</summary>
    public static void ConfigurePixelSprite(string assetPath)
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(assetPath);
        if (importer == null)
            return;

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = 16;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.SaveAndReimport();
    }
}
