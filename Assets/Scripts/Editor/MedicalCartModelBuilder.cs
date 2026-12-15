using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Menu: Tools > Last Shift > Generate Medical Cart Model
/// Writes the low-poly medical cart model (Assets/Hospital3D/Models/Medical_Cart.obj + .mtl) from code:
/// a white cabinet on four casters with coloured drawers (red emergency drawer on top), a worktop with a
/// raised rim, a push handle on one side and a red cross on the other, in the palette of the supply closet
/// model. Boxes use the same 8-vertex layout and face order as the level models; the wheels are 8-sided.
/// Metres, Y up, drawers facing +Z (file space; Unity's OBJ importer mirrors X, which the cart's
/// left/right symmetry makes irrelevant). Footprint about 0.9 x 0.5 m, 0.97 m tall.
/// </summary>
public static class MedicalCartModelBuilder
{
    public const string ModelPath = "Assets/Hospital3D/Models/Medical_Cart.obj";
    private const string MaterialFile = "Medical_Cart.mtl";

    // Palette (from closet_stocked.mtl, so the cart sits with the other props).
    private static readonly (string name, Color color)[] Materials =
    {
        ("Cart_Body", new Color(0.914f, 0.933f, 0.941f)),
        ("Cart_Frame", new Color(0.204f, 0.275f, 0.314f)),
        ("Cart_Top", new Color(0.722f, 0.851f, 0.875f)),
        ("Cart_Red", new Color(0.788f, 0.302f, 0.333f)),
        ("Cart_Blue", new Color(0.314f, 0.525f, 0.773f)),
        ("Cart_Teal", new Color(0.306f, 0.612f, 0.600f)),
        ("Cart_Metal", new Color(0.600f, 0.640f, 0.680f)),
        ("Cart_Wheel", new Color(0.150f, 0.160f, 0.180f)),
    };

    // Same triangle order as every box in the level models (vertices: x outer, then y, then z).
    private static readonly int[] BoxFaces =
        { 2, 4, 1, 5, 2, 1, 1, 4, 3, 3, 5, 1, 2, 8, 4, 6, 2, 5, 6, 8, 2, 4, 8, 3, 7, 5, 3, 3, 8, 7, 7, 6, 5, 8, 6, 7 };

    private const int WheelSides = 8;

    private sealed class Part
    {
        public string Name, Material;
        public readonly List<Vector3> Vertices = new();
        public readonly List<int> Triangles = new(); // 1-based within the part
    }

    [MenuItem("Tools/Last Shift/Generate Medical Cart Model")]
    public static void Generate()
    {
        string folder = Path.GetDirectoryName(ModelPath);
        File.WriteAllText(Path.Combine(folder, MaterialFile), BuildMtl());
        File.WriteAllText(ModelPath, BuildObj(BuildParts()));
        AssetDatabase.ImportAsset(Path.Combine(folder, MaterialFile).Replace('\\', '/'));
        AssetDatabase.ImportAsset(ModelPath);
        Debug.Log("Medical cart model written to " + ModelPath);
    }

    /// <summary>Generates the model only if it doesn't exist yet (used by Build Level Props).</summary>
    public static void EnsureModel()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath) == null)
            Generate();
    }

    private static List<Part> BuildParts()
    {
        var parts = new List<Part>();
        void Box(string name, string mat, float x0, float x1, float y0, float y1, float z0, float z1) =>
            parts.Add(MakeBox(name, mat, new Vector3(x0, y0, z0), new Vector3(x1, y1, z1)));

        // Casters: wheel plus the swivel mount above it.
        int caster = 0;
        foreach (float x in new[] { -0.30f, 0.30f })
            foreach (float z in new[] { -0.18f, 0.18f })
            {
                parts.Add(MakeWheel($"Wheel_{caster}", "Cart_Wheel", new Vector3(x, 0.05f, z), 0.05f, 0.018f));
                Box($"Caster_{caster}", "Cart_Metal", x - 0.025f, x + 0.025f, 0.09f, 0.14f, z - 0.025f, z + 0.025f);
                caster++;
            }

        Box("Base", "Cart_Frame", -0.36f, 0.36f, 0.14f, 0.18f, -0.23f, 0.23f);
        Box("Body", "Cart_Body", -0.34f, 0.34f, 0.18f, 0.86f, -0.22f, 0.22f);

        // Drawers on the front (+Z), top to bottom; each has a metal pull near its top edge.
        (string mat, float y0, float y1)[] drawers =
        {
            ("Cart_Red", 0.74f, 0.84f), ("Cart_Blue", 0.58f, 0.72f), ("Cart_Teal", 0.39f, 0.56f), ("Cart_Blue", 0.20f, 0.37f),
        };
        for (int i = 0; i < drawers.Length; i++)
        {
            (string mat, float y0, float y1) = drawers[i];
            Box($"Drawer_{i}", mat, -0.31f, 0.31f, y0, y1, 0.22f, 0.235f);
            Box($"Pull_{i}", "Cart_Metal", -0.09f, 0.09f, y1 - 0.045f, y1 - 0.028f, 0.235f, 0.258f);
        }

        // Worktop with a rim on three sides (open at the front).
        Box("Top", "Cart_Top", -0.37f, 0.37f, 0.86f, 0.89f, -0.25f, 0.25f);
        Box("Rim_Back", "Cart_Body", -0.37f, 0.37f, 0.89f, 0.93f, -0.25f, -0.235f);
        Box("Rim_Left", "Cart_Body", -0.37f, -0.355f, 0.89f, 0.93f, -0.235f, 0.25f);
        Box("Rim_Right", "Cart_Body", 0.355f, 0.37f, 0.89f, 0.93f, -0.235f, 0.25f);

        // Push handle on the +X side: a horizontal bar on two short arms, just above the worktop.
        Box("Handle_Mount_0", "Cart_Metal", 0.37f, 0.44f, 0.895f, 0.915f, -0.165f, -0.14f);
        Box("Handle_Mount_1", "Cart_Metal", 0.37f, 0.44f, 0.895f, 0.915f, 0.14f, 0.165f);
        Box("Handle_Bar", "Cart_Metal", 0.43f, 0.455f, 0.89f, 0.92f, -0.19f, 0.19f);

        // Red cross on the -X side (the horizontal bar sits a hair further out, so the overlap doesn't flicker).
        Box("Cross_V", "Cart_Red", -0.352f, -0.34f, 0.45f, 0.69f, -0.03f, 0.03f);
        Box("Cross_H", "Cart_Red", -0.355f, -0.34f, 0.54f, 0.60f, -0.12f, 0.12f);

        // A supply box on the worktop.
        Box("Supply_Box", "Cart_Blue", -0.26f, -0.08f, 0.89f, 0.97f, -0.13f, 0.02f);
        return parts;
    }

    private static Part MakeBox(string name, string material, Vector3 min, Vector3 max)
    {
        var part = new Part { Name = name, Material = material };
        foreach (float x in new[] { min.x, max.x })
            foreach (float y in new[] { min.y, max.y })
                foreach (float z in new[] { min.z, max.z })
                    part.Vertices.Add(new Vector3(x, y, z));
        part.Triangles.AddRange(BoxFaces);
        return part;
    }

    /// <summary>An n-sided prism along X (a caster wheel), with triangles wound to face outward.</summary>
    private static Part MakeWheel(string name, string material, Vector3 centre, float radius, float halfWidth)
    {
        var part = new Part { Name = name, Material = material };
        foreach (float side in new[] { -halfWidth, halfWidth })
            for (int i = 0; i < WheelSides; i++)
            {
                float a = (i + 0.5f) * Mathf.PI * 2f / WheelSides;
                part.Vertices.Add(centre + new Vector3(side, Mathf.Sin(a) * radius, Mathf.Cos(a) * radius));
            }

        void Tri(int a, int b, int c)
        {
            // Keep the right-hand normal pointing away from the wheel's centre (same convention as the boxes).
            Vector3 pa = part.Vertices[a], pb = part.Vertices[b], pc = part.Vertices[c];
            Vector3 normal = Vector3.Cross(pb - pa, pc - pa);
            Vector3 outward = (pa + pb + pc) / 3f - centre;
            if (Vector3.Dot(normal, outward) < 0f)
                (b, c) = (c, b);
            part.Triangles.AddRange(new[] { a + 1, b + 1, c + 1 });
        }

        for (int i = 0; i < WheelSides; i++)
        {
            int next = (i + 1) % WheelSides;
            Tri(i, next, WheelSides + i);                 // tread
            Tri(next, WheelSides + next, WheelSides + i);
        }
        for (int i = 1; i < WheelSides - 1; i++)
        {
            Tri(0, i, i + 1);                                         // inner hub face
            Tri(WheelSides, WheelSides + i, WheelSides + i + 1);      // outer hub face
        }
        return part;
    }

    private static string BuildObj(List<Part> parts)
    {
        var sb = new StringBuilder();
        sb.Append("# Last Shift medical cart, generated by MedicalCartModelBuilder (Tools > Last Shift > Generate Medical Cart Model)\n");
        sb.Append("mtllib ").Append(MaterialFile).Append('\n');
        int offset = 0;
        foreach (Part part in parts)
        {
            sb.Append("o ").Append(part.Name).Append('\n');
            sb.Append("usemtl ").Append(part.Material).Append('\n');
            foreach (Vector3 v in part.Vertices)
                sb.Append("v ").Append(F(v.x)).Append(' ').Append(F(v.y)).Append(' ').Append(F(v.z)).Append('\n');
            for (int i = 0; i < part.Triangles.Count; i += 3)
                sb.Append("f ").Append(part.Triangles[i] + offset).Append(' ')
                  .Append(part.Triangles[i + 1] + offset).Append(' ')
                  .Append(part.Triangles[i + 2] + offset).Append('\n');
            offset += part.Vertices.Count;
        }
        return sb.ToString();
    }

    private static string BuildMtl()
    {
        var sb = new StringBuilder();
        foreach ((string name, Color c) in Materials)
            sb.Append("newmtl ").Append(name).Append('\n')
              .Append("Kd ").Append(F(c.r)).Append(' ').Append(F(c.g)).Append(' ').Append(F(c.b)).Append('\n')
              .Append("Ka 0.1 0.1 0.1\nKs 0 0 0\n\n");
        return sb.ToString();
    }

    private static string F(float v) => v.ToString("0.00000", CultureInfo.InvariantCulture);
}
