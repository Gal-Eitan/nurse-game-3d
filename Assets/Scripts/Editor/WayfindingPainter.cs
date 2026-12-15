using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>
/// Paints hospital-style wayfinding lines on a level's floor: one coloured line per destination
/// (each supply closet, and the break room with the vending machines), running from the entrance
/// (PlayerSpawn) and from every patient door (taken from the RoomSigns) to the destination, with
/// chevrons pointing the way and the destination's name painted along the line near each start.
///
/// Routes come from the baked NavMesh: a search over a 25 cm grid from each destination that prefers
/// corridor centres and few turns, so lines are straight, centred and merge into shared trunks.
/// Lines sharing a corridor run in parallel lanes. Everything is generated: one mesh asset per level
/// (Assets/Scenes/&lt;Level&gt;/Wayfinding-&lt;Level&gt;.asset, refilled in place) and a "Wayfinding" root
/// in the scene that is replaced on every run. Needs the level's NavMesh to be baked.
///
/// Menu: Tools > Last Shift > Paint Wayfinding Lines (all levels). Level builders call Paint() too.
/// </summary>
public static class WayfindingPainter
{
    public const string RootName = "Wayfinding";
    private const string MaterialFolder = "Assets/Art/Materials/Wayfinding";

    private const float Cell = 0.25f;
    private const float LineWidth = 0.1f;
    private const float LaneSpacing = 0.3f;
    private const float ChevronSpacing = 1.5f;
    private const float TurnCost = 1.5f;          // metres of detour one turn is worth avoiding
    private const float CentreWeight = 4f;        // extra cost near walls, so lines run mid-corridor
    private const float ReuseFactor = 0.5f;       // cells this line already uses are cheaper: routes merge into one trunk
    private const float ShareFactor = 0.8f;       // cells other lines use are a bit cheaper: lines share corridors in lanes
    private const float OpenFloorClearance = 1.2f; // farther than this from any wall = open floor (halls, stations), not a corridor
    private const float OpenFloorFactor = 1.5f;   // lines follow corridors and cross open floor only when it saves real distance
    private const float LabelSpacing = 5f;
    private const float ClearanceCap = 1.0f;      // beyond this distance from a wall, all cells are equal
    private const float Lift = 0.02f;             // above the floor, against z-fighting

    private static readonly int[] DX = { 1, 0, -1, 0 };
    private static readonly int[] DZ = { 0, 1, 0, -1 };
    private const int Arrived = 4;

    private static readonly (string slug, Color color)[] ClosetPalette =
    {
        ("Blue", new Color(0.20f, 0.55f, 1.00f)),
        ("Purple", new Color(0.72f, 0.38f, 0.95f)),
        ("Green", new Color(0.25f, 0.78f, 0.45f)),
    };
    private static readonly (string slug, Color color) BreakRoomColor = ("Orange", new Color(1.00f, 0.55f, 0.12f));

    public static readonly string[] LevelScenes =
    {
        TutorialLevelBuilder.ScenePath, EasyLevelBuilder.ScenePath, MediumLevelBuilder.ScenePath,
        HardLevelBuilder.ScenePath,
    };

    [MenuItem("Tools/Last Shift/Paint Wayfinding Lines (all levels)")]
    public static void PaintAll()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        foreach (string path in LevelScenes)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null)
                continue;

            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            int lines = Paint(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"{scene.name}: {lines} wayfinding line(s) painted.");
        }
    }

    // ================================================================ data

    private class Destination
    {
        public string Name;
        public string Slug;
        public Color Color;
        public Transform Target;
        public Vector3 Goal;
    }

    private class Grid
    {
        public Vector3 Origin;
        public int NX, NZ;
        public bool[] Walk;
        public float[] Clearance;
        public float[] FloorY;
        public bool[] Link; // [cell * 4 + dir]

        public int Count => NX * NZ;
        public int Neighbour(int i, int d)
        {
            int x = i % NX + DX[d], z = i / NX + DZ[d];
            return x < 0 || z < 0 || x >= NX || z >= NZ ? -1 : z * NX + x;
        }
        public Vector3 Centre(int i) => new Vector3(Origin.x + (i % NX) * Cell, FloorY[i], Origin.z + (i / NX) * Cell);
    }

    // ================================================================ paint

    /// <summary>Replaces the scene's wayfinding with freshly generated lines. Returns the number of lines.</summary>
    public static int Paint(Scene scene)
    {
        Transform old = scene.GetRootGameObjects().Select(g => g.transform).FirstOrDefault(t => t.name == RootName);
        if (old != null)
            Object.DestroyImmediate(old.gameObject);

        List<Destination> destinations = FindDestinations(scene);
        List<Vector3> starts = FindStarts(scene);
        if (destinations.Count == 0 || starts.Count == 0)
        {
            Debug.LogWarning($"{scene.name}: no destinations or starts for wayfinding.");
            return 0;
        }

        Grid grid = BuildGrid(starts[0]);
        if (grid == null)
        {
            Debug.LogWarning($"{scene.name}: no baked NavMesh, so no wayfinding lines.");
            return 0;
        }

        var root = new GameObject(RootName);
        SceneManager.MoveGameObjectToScene(root, scene);

        var vertices = new List<Vector3>();
        var submeshes = new List<List<int>>();
        var materials = new List<Material>();

        // Route and label every line first, so no line is painted through another line's label.
        var routes = new List<List<List<int>>>();
        var lanes = new List<float>();
        var labels = new List<LabelSpot>();
        var painted = new HashSet<int>(); // cells used by the lines routed so far
        for (int li = 0; li < destinations.Count; li++)
        {
            Destination dest = destinations[li];
            var lineGo = new GameObject("Line - " + dest.Name);
            lineGo.transform.SetParent(root.transform, false);
            lineGo.AddComponent<WayfindingLine>().Configure(dest.Name, dest.Color, dest.Target);

            float lane = (li - (destinations.Count - 1) / 2f) * LaneSpacing;
            List<List<int>> paths = Route(grid, dest.Goal, starts, painted);
            foreach (List<int> path in paths) painted.UnionWith(path);
            PlaceLabels(grid, paths, lane, dest, lineGo.transform, labels);
            routes.Add(paths);
            lanes.Add(lane);
        }

        for (int li = 0; li < destinations.Count; li++)
        {
            var tris = new List<int>();
            DrawLine(grid, routes[li], lanes[li], labels, vertices, tris);
            submeshes.Add(tris);
            materials.Add(LoadOrCreateMaterial(destinations[li].Slug, destinations[li].Color));
        }

        Mesh mesh = LevelMesh(scene);
        mesh.Clear();
        mesh.indexFormat = vertices.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
        mesh.SetVertices(vertices);
        mesh.subMeshCount = submeshes.Count;
        for (int i = 0; i < submeshes.Count; i++)
            mesh.SetTriangles(submeshes[i], i);
        mesh.SetNormals(Enumerable.Repeat(Vector3.up, vertices.Count).ToList());
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        AssetDatabase.SaveAssetIfDirty(mesh);

        var paint = new GameObject("Paint");
        paint.transform.SetParent(root.transform, false);
        paint.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = paint.AddComponent<MeshRenderer>();
        renderer.sharedMaterials = materials.ToArray();
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        GameObjectUtility.SetStaticEditorFlags(paint, StaticEditorFlags.BatchingStatic);

        return destinations.Count;
    }

    // ================================================================ destinations and starts

    private static List<Destination> FindDestinations(Scene scene)
    {
        var result = new List<Destination>();
        // Supply closets only: a medical cart starts empty (the nurse's own storage), so it isn't a destination.
        List<MedicalContainer> closets = All<MedicalContainer>(scene).Where(c => c is not MedicalCart)
            .OrderBy(c => c.ContainerName).ToList();
        for (int i = 0; i < closets.Count; i++)
        {
            (string slug, Color color) = ClosetPalette[i % ClosetPalette.Length];
            Transform t = closets[i].transform;
            result.Add(new Destination
            {
                Name = closets[i].ContainerName,
                Slug = slug,
                Color = color,
                Target = t,
                Goal = t.position + t.forward * 0.9f,
            });
        }

        List<VendingMachine> machines = All<VendingMachine>(scene).ToList();
        if (machines.Count > 0)
        {
            Vector3 centre = machines.Aggregate(Vector3.zero, (s, m) => s + m.transform.position) / machines.Count;
            result.Add(new Destination
            {
                Name = "Break Room",
                Slug = BreakRoomColor.slug,
                Color = BreakRoomColor.color,
                Target = machines[0].transform,
                Goal = centre + machines[0].transform.forward * 0.9f,
            });
        }
        return result;
    }

    /// <summary>The entrance first, then the corridor in front of every patient door (from its RoomSign).</summary>
    private static List<Vector3> FindStarts(Scene scene)
    {
        var starts = new List<Vector3>();
        Transform spawn = All<Transform>(scene).FirstOrDefault(t => t.name == "PlayerSpawn");
        if (spawn != null)
            starts.Add(spawn.position);

        // RoomSign: forward = along the wall (away from the door), right = into the corridor.
        foreach (RoomSign sign in All<RoomSign>(scene).OrderBy(s => s.transform.parent.name))
        {
            Vector3 door = sign.transform.position - sign.transform.forward * LevelBuildKit.SignBesideDoor;
            door.y = starts.Count > 0 ? starts[0].y : 0f;
            starts.Add(CorridorMiddle(door, sign.transform.right));
        }
        return starts;
    }

    /// <summary>The point straight out from a door that is farthest from any wall: the corridor's middle.</summary>
    private static Vector3 CorridorMiddle(Vector3 door, Vector3 intoCorridor)
    {
        Vector3 best = door + intoCorridor * 0.8f;
        float bestClearance = -1f;
        for (float k = 0.3f; k <= 3f; k += 0.1f)
        {
            if (!NavMesh.SamplePosition(door + intoCorridor * k, out NavMeshHit hit, 0.15f, NavMesh.AllAreas))
            {
                if (bestClearance >= 0f) break; // reached the far wall
                continue;
            }
            if (NavMesh.FindClosestEdge(hit.position, out NavMeshHit edge, NavMesh.AllAreas) && edge.distance > bestClearance + 0.01f)
            {
                bestClearance = edge.distance;
                best = hit.position;
            }
        }
        return best;
    }

    private static IEnumerable<T> All<T>(Scene scene) where T : Component =>
        scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true));

    // ================================================================ grid and routing

    private static Grid BuildGrid(Vector3 reference)
    {
        NavMeshTriangulation tri = NavMesh.CalculateTriangulation();
        if (tri.vertices == null || tri.vertices.Length == 0)
            return null;
        if (!NavMesh.SamplePosition(reference, out NavMeshHit refHit, 2f, NavMesh.AllAreas))
            return null;

        float floor = refHit.position.y;
        Vector3 min = tri.vertices.Aggregate(Vector3.positiveInfinity, Vector3.Min);
        Vector3 max = tri.vertices.Aggregate(Vector3.negativeInfinity, Vector3.Max);

        var g = new Grid
        {
            Origin = new Vector3(Mathf.Floor(min.x / Cell) * Cell, 0f, Mathf.Floor(min.z / Cell) * Cell),
        };
        g.NX = Mathf.CeilToInt((max.x - g.Origin.x) / Cell) + 1;
        g.NZ = Mathf.CeilToInt((max.z - g.Origin.z) / Cell) + 1;
        g.Walk = new bool[g.Count];
        g.Clearance = new float[g.Count];
        g.FloorY = new float[g.Count];
        g.Link = new bool[g.Count * 4];
        var snapped = new Vector3[g.Count];

        Physics.SyncTransforms();
        for (int i = 0; i < g.Count; i++)
        {
            var p = new Vector3(g.Origin.x + (i % g.NX) * Cell, floor, g.Origin.z + (i / g.NX) * Cell);
            if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 0.4f, NavMesh.AllAreas))
                continue;
            if (Mathf.Abs(hit.position.y - floor) > 0.25f || new Vector2(hit.position.x - p.x, hit.position.z - p.z).magnitude > 0.2f)
                continue; // furniture tops, or too far from this cell

            g.Walk[i] = true;
            snapped[i] = hit.position;
            g.Clearance[i] = NavMesh.FindClosestEdge(hit.position, out NavMeshHit edge, NavMesh.AllAreas) ? edge.distance : 0f;
            g.FloorY[i] = FloorHeight(hit.position);
        }

        for (int i = 0; i < g.Count; i++)
        {
            if (!g.Walk[i])
                continue;
            for (int d = 0; d < 2; d++) // +X and +Z; the reverse links mirror them
            {
                int j = g.Neighbour(i, d);
                if (j < 0 || !g.Walk[j] || Mathf.Abs(g.FloorY[i] - g.FloorY[j]) > 0.2f)
                    continue;
                if (NavMesh.Raycast(snapped[i], snapped[j], out _, NavMesh.AllAreas))
                    continue;
                g.Link[i * 4 + d] = true;
                g.Link[j * 4 + d + 2] = true;
            }
        }
        return g;
    }

    /// <summary>
    /// The walked-on floor under a NavMesh point: the highest surface within reach below it (the NavMesh
    /// floats a little above the floor; lower hits are layers under the visible tiles). The nurse doesn't count.
    /// </summary>
    private static float FloorHeight(Vector3 navPoint)
    {
        float best = float.NegativeInfinity;
        foreach (RaycastHit h in Physics.RaycastAll(navPoint + Vector3.up * 0.05f, Vector3.down, 0.5f, ~0, QueryTriggerInteraction.Ignore))
            if (!(h.collider is CharacterController))
                best = Mathf.Max(best, h.point.y);
        return float.IsNegativeInfinity(best) ? navPoint.y - 0.05f : best;
    }

    /// <summary>
    /// Routes (cell lists, start -> goal) from every start to the goal. Starts are routed in order and
    /// each prefers the cells earlier routes use, so the line forms one trunk with short branches.
    /// </summary>
    private static List<List<int>> Route(Grid g, Vector3 goalPoint, List<Vector3> starts, HashSet<int> otherLines)
    {
        int goal = NearestCell(g, goalPoint, null);
        var used = new HashSet<int>();
        var paths = new List<List<int>>();
        foreach (Vector3 start in starts)
        {
            List<int> path = RouteOne(g, goal, start, used, otherLines);
            if (path == null)
                continue;
            paths.Add(path);
            used.UnionWith(path);
        }
        return paths;
    }

    private static List<int> RouteOne(Grid g, int goal, Vector3 start, HashSet<int> used, HashSet<int> otherLines)
    {
        int states = g.Count * 5;
        var dist = new float[states];
        var parent = new int[states];
        for (int i = 0; i < states; i++) { dist[i] = float.PositiveInfinity; parent[i] = -1; }

        // State (cell, d): at cell, about to move in direction d toward the goal (Arrived at the goal).
        var heap = new MinHeap();
        int goalState = goal * 5 + Arrived;
        dist[goalState] = 0f;
        heap.Push(0f, goalState);
        while (heap.Count > 0)
        {
            (float cost, int s) = heap.Pop();
            if (cost > dist[s])
                continue;
            int cell = s / 5, d = s % 5;
            for (int e = 0; e < 4; e++)
            {
                int p = g.Neighbour(cell, (e + 2) % 4); // p steps in direction e into cell
                if (p < 0 || !g.Link[p * 4 + e])
                    continue;
                float step = Cell * (1f + CentreWeight * (1f - Mathf.Min(g.Clearance[p], ClearanceCap) / ClearanceCap))
                    * (g.Clearance[p] > OpenFloorClearance ? OpenFloorFactor : 1f)
                    * (used.Contains(p) && used.Contains(cell) ? ReuseFactor
                        : otherLines.Contains(p) && otherLines.Contains(cell) ? ShareFactor : 1f);
                float next = cost + step + (d != Arrived && d != e ? TurnCost : 0f);
                int ps = p * 5 + e;
                if (next < dist[ps])
                {
                    dist[ps] = next;
                    parent[ps] = s;
                    heap.Push(next, ps);
                }
            }
        }

        bool Reached(int c)
        {
            for (int d = 0; d < 5; d++)
                if (!float.IsInfinity(dist[c * 5 + d])) return true;
            return false;
        }

        {
            int s = NearestCell(g, start, Reached);
            if (s < 0)
                return null;

            int state = -1;
            for (int d = 0; d < 5; d++)
                if (state < 0 || dist[s * 5 + d] < dist[state])
                    state = s * 5 + d;

            var cells = new List<int> { s };
            while (state % 5 != Arrived && parent[state] >= 0)
            {
                state = parent[state];
                cells.Add(state / 5);
            }
            return cells.Count > 1 ? cells : null;
        }
    }

    private static int NearestCell(Grid g, Vector3 point, System.Func<int, bool> accept)
    {
        int best = -1;
        float bestD = float.PositiveInfinity;
        for (int i = 0; i < g.Count; i++)
        {
            if (!g.Walk[i] || (accept != null && !accept(i)))
                continue;
            Vector3 c = g.Centre(i);
            float d = (c.x - point.x) * (c.x - point.x) + (c.z - point.z) * (c.z - point.z);
            if (d < bestD) { bestD = d; best = i; }
        }
        return best;
    }

    // ================================================================ drawing

    private static long EdgeKey(int a, int b) => a < b ? (long)a << 32 | (uint)b : (long)b << 32 | (uint)a;

    private class LabelSpot
    {
        public Vector3 Centre;
        public Vector3 Travel;
        public float Length;
        public string Line;

        /// <summary>Whether a point of paint would show under (or right next to) this label.</summary>
        public bool Covers(Vector3 p)
        {
            Vector3 d = p - Centre;
            d.y = 0f;
            float along = Mathf.Abs(Vector3.Dot(d, Travel));
            float across = Mathf.Abs(Vector3.Dot(d, new Vector3(-Travel.z, 0f, Travel.x)));
            return along <= Length / 2f + 0.15f && across <= 0.2f;
        }
    }

    /// <summary>The destination's name along the line near each start (spawn first), on a straight stretch.</summary>
    private static void PlaceLabels(Grid g, List<List<int>> paths, float lane, Destination dest, Transform parent, List<LabelSpot> labels)
    {
        string text = dest.Name.ToUpperInvariant();
        float length = text.Length * 0.11f + 0.2f;
        int span = Mathf.CeilToInt(length / Cell) + 1;
        foreach (List<int> path in paths)
        {
            int k = Mathf.CeilToInt(0.5f / Cell);
            while (k + span < path.Count)
            {
                int dir = path[k + 1] - path[k];
                int run = 0;
                while (k + run + 1 < path.Count && path[k + run + 1] - path[k + run] == dir) run++;
                if (run >= span + 1)
                {
                    int from = k + 1, to = from + span; // leave a cell of line before the text
                    var spot = new LabelSpot
                    {
                        Centre = (g.Centre(path[from]) + g.Centre(path[to])) / 2f + LaneOffset(dir, lane),
                        Travel = (g.Centre(path[to]) - g.Centre(path[from])).normalized,
                        Length = length,
                        Line = dest.Name,
                    };
                    bool sameLineNearby = labels.Any(l => l.Line == dest.Name && (l.Centre - spot.Centre).sqrMagnitude < LabelSpacing * LabelSpacing);
                    if (sameLineNearby)
                        break; // this start already has a label close by
                    bool overlaps = labels.Any(l => (l.Centre - spot.Centre).magnitude < (l.Length + spot.Length) / 2f + 0.1f);
                    if (!overlaps)
                    {
                        labels.Add(spot);
                        Label(parent, text, dest.Color, spot.Centre + Vector3.up * (Lift + 0.002f), spot.Travel, length);
                        break;
                    }
                }
                k += Mathf.Max(run, 1);
            }
        }
    }

    private static void DrawLine(Grid g, List<List<int>> paths, float lane, List<LabelSpot> labels,
        List<Vector3> vertices, List<int> tris)
    {
        bool UnderLabel(Vector3 p) => labels.Any(l => l.Covers(p));

        var edges = new HashSet<long>();
        var axes = new Dictionary<int, int>(); // cell -> bit 1: has X-axis edges, bit 2: has Z-axis edges
        foreach (List<int> path in paths)
            for (int k = 0; k + 1 < path.Count; k++)
            {
                int a = path[k], b = path[k + 1];
                if (!edges.Add(EdgeKey(a, b)))
                    continue;
                int bit = Mathf.Abs(b - a) == 1 ? 1 : 2;
                axes[a] = axes.TryGetValue(a, out int ma) ? ma | bit : bit;
                axes[b] = axes.TryGetValue(b, out int mb) ? mb | bit : bit;
            }

        // ---- line segments, cell centre to cell centre, in this line's lane
        foreach (long key in edges)
        {
            int a = (int)(key >> 32), b = (int)(key & 0xffffffff);
            bool alongX = b - a == 1;
            Vector3 off = LaneOffset(b - a, lane);
            Vector3 pa = g.Centre(a) + off, pb = g.Centre(b) + off;
            if (UnderLabel((pa + pb) / 2f))
                continue;
            Vector3 axis = (pb - pa).normalized;

            // At a turn, meet the perpendicular line's lane and cover its width.
            int otherBit = alongX ? 2 : 1;
            if (axes.TryGetValue(a, out int ma) && (ma & otherBit) != 0) pa += axis * lane - axis * (LineWidth / 2f);
            if (axes.TryGetValue(b, out int mb) && (mb & otherBit) != 0) pb += axis * lane + axis * (LineWidth / 2f);
            Quad(pa, pb, LineWidth, Lift, vertices, tris);
        }

        // ---- chevrons every ChevronSpacing along each route, measured from the goal (so they line up)
        var chevrons = new HashSet<long>();
        foreach (List<int> path in paths)
        {
            float travelled = 0f, next = 0.75f;
            for (int k = path.Count - 2; k >= 0; k--)
            {
                travelled += Cell;
                if (travelled < next)
                    continue;
                next += ChevronSpacing;
                if (!chevrons.Add(EdgeKey(path[k], path[k + 1])))
                    continue;
                Vector3 t = (g.Centre(path[k + 1]) - g.Centre(path[k])).normalized;
                Vector3 m = (g.Centre(path[k]) + g.Centre(path[k + 1])) / 2f + LaneOffset(path[k + 1] - path[k], lane);
                if (UnderLabel(m))
                    continue;
                Vector3 side = new Vector3(-t.z, 0f, t.x);
                Vector3 tip = m + t * 0.09f;
                Quad(m - t * 0.09f + side * 0.13f, tip, 0.06f, Lift + 0.003f, vertices, tris);
                Quad(m - t * 0.09f - side * 0.13f, tip, 0.06f, Lift + 0.003f, vertices, tris);
            }
        }
    }

    /// <summary>Lane offsets are direction-independent: lines along X shift in +Z, lines along Z shift in +X.</summary>
    private static Vector3 LaneOffset(int cellStep, float lane) =>
        Mathf.Abs(cellStep) == 1 ? new Vector3(0f, 0f, lane) : new Vector3(lane, 0f, 0f);

    private static void Quad(Vector3 a, Vector3 b, float width, float lift, List<Vector3> vertices, List<int> tris)
    {
        Vector3 dir = b - a;
        dir.y = 0f;
        if (dir.sqrMagnitude < 1e-6f)
            return;
        dir.Normalize();
        Vector3 perp = new Vector3(-dir.z, 0f, dir.x) * (width / 2f);
        Vector3 up = Vector3.up * lift;
        int i = vertices.Count;
        vertices.Add(a - perp + up);
        vertices.Add(a + perp + up);
        vertices.Add(b + perp + up);
        vertices.Add(b - perp + up);
        // perp is to the left of dir, so (a-perp, a+perp, b+perp) is clockwise seen from above: facing up.
        tris.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
    }

    private static void Label(Transform parent, string text, Color color, Vector3 position, Vector3 travel, float length)
    {
        var go = new GameObject("Label " + text, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        // Lying face-up, reading along the direction of travel.
        go.transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.Cross(travel, Vector3.up));
        var tmp = go.AddComponent<TextMeshPro>();
        tmp.text = text;
        tmp.color = color;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMax = 1.8f;
        tmp.fontSizeMin = 1.0f;
        ((RectTransform)go.transform).sizeDelta = new Vector2(length, 0.24f);
        go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    // ================================================================ assets

    /// <summary>The level's line mesh asset, created once and then refilled in place (its GUID stays).</summary>
    private static Mesh LevelMesh(Scene scene)
    {
        string folder = Path.GetDirectoryName(scene.path).Replace('\\', '/') + "/" + scene.name;
        if (!AssetDatabase.IsValidFolder(folder))
            AssetDatabase.CreateFolder(Path.GetDirectoryName(folder).Replace('\\', '/'), scene.name);

        string path = $"{folder}/Wayfinding-{scene.name}.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null)
        {
            mesh = new Mesh { name = "Wayfinding-" + scene.name };
            AssetDatabase.CreateAsset(mesh, path);
        }
        return mesh;
    }

    private static Material LoadOrCreateMaterial(string slug, Color color)
    {
        string path = $"{MaterialFolder}/Wayfinding_{slug}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null)
            return material;

        if (!AssetDatabase.IsValidFolder("Assets/Art/Materials"))
            AssetDatabase.CreateFolder("Assets/Art", "Materials");
        if (!AssetDatabase.IsValidFolder(MaterialFolder))
            AssetDatabase.CreateFolder("Assets/Art/Materials", "Wayfinding");
        material = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "Wayfinding_" + slug };
        material.SetColor("_BaseColor", color);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    // ================================================================ heap

    private class MinHeap
    {
        private readonly List<(float cost, int state)> items = new List<(float, int)>();
        public int Count => items.Count;

        public void Push(float cost, int state)
        {
            items.Add((cost, state));
            int i = items.Count - 1;
            while (i > 0)
            {
                int p = (i - 1) / 2;
                if (items[p].cost <= items[i].cost) break;
                (items[p], items[i]) = (items[i], items[p]);
                i = p;
            }
        }

        public (float cost, int state) Pop()
        {
            (float, int) top = items[0];
            items[0] = items[items.Count - 1];
            items.RemoveAt(items.Count - 1);
            int i = 0;
            while (true)
            {
                int l = 2 * i + 1, r = l + 1, m = i;
                if (l < items.Count && items[l].cost < items[m].cost) m = l;
                if (r < items.Count && items[r].cost < items[m].cost) m = r;
                if (m == i) break;
                (items[m], items[i]) = (items[i], items[m]);
                i = m;
            }
            return top;
        }
    }
}
