using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

public class Caves : MonoBehaviour
{
    public enum Method { Worms, Cellular, Guided }

    public enum Layout { Union, Stripes }

    public Noise noise;

    [Header("Metody")]
    public bool worms = true;
    public bool cellular;
    public bool guided;
    public Layout layout = Layout.Union;
    [Tooltip("Szerokość pasa w blokach (tylko dla Layout = Stripes).")]
    [Min(16)] public int stripeWidth = 64;

    [Header("Robaki")]
    [Tooltip("Szansa, że w danej kolumnie chunków startuje robak.")]
    [Range(0f, 1f)] public float wormChance = 0.15f;
    [Tooltip("Długość robaka w krokach (1 krok = 1 blok).")]
    [Min(1)] public int wormLength = 120;
    [Min(0.5f)] public float wormRadius = 2.5f;
    [Tooltip("Jak mocno robak skręca na boki (1 = do ±180°).")]
    [Range(0f, 1f)] public float wormTurn = 0.5f;
    [Tooltip("Jak mocno robak idzie w górę/w dół (1 = do ±90°).")]
    [Range(0f, 1f)] public float wormPitch = 0.3f;
    [Tooltip("Zakres wysokości, na której robak startuje.")]
    public Vector2Int wormStartY = new Vector2Int(6, 24);

    [Header("Automat komórkowy")]
    [Tooltip("Szansa na powietrze w stanie początkowym. Bardzo czułe - zmieniaj po 0.01-0.02.")]
    [Range(0f, 1f)] public float cellularAirChance = 0.34f;
    [Range(0, 8)] public int cellularSteps = 5;

    [Tooltip("Skała zostaje skałą, gdy ma co najmniej tyle skalnych sąsiadów (inaczej staje się powietrzem).")]
    [Range(0, 26)] public int rockStays = 15;
    [Tooltip("Powietrze zostaje zasypane, gdy ma co najmniej tyle skalnych sąsiadów.")]
    [Range(0, 26)] public int airFills = 16;
    [Tooltip("Automat działa tylko tyle bloków (lub więcej) pod powierzchnią, żeby nie dziurawić trawy.")]
    [Min(0)] public int minDepth = 3;

    [Header("Połączenie (robak + automat)")]
    [Tooltip("Automat działa tylko w tej odległości od trasy robaka.")]
    [Min(1f)] public float guideRadius = 6f;
    [Range(0f, 1f)] public float guidedAirChance = 0.6f;
    [Tooltip("Próg reguły większości dla Guided: skała, gdy co najmniej tyle skalnych sąsiadów.")]
    [Range(0, 26)] public int guidedRockNeighbors = 14;

    [Header("Statystyki (średni czas na chunk, ms)")]
    public float wormsMs;
    public float cellularMs;
    public float guidedMs;

    public bool Changed { get; set; }

    public const int MaskSize = Chunk.Size + 2;

    private class Worm
    {
        public Vector3[] points;
        public float[] radii;    
        public Vector3 min, max;
    }

    private readonly Dictionary<Vector2Int, Worm> wormCache = new Dictionary<Vector2Int, Worm>();
    private readonly List<Method> activeMethods = new List<Method>();
    private readonly Stopwatch stopwatch = new Stopwatch();
    private readonly double[] timeSum = new double[3];
    private readonly int[] timeCount = new int[3];
    private int seed;

    private const int SaltWorm = 1;
    private const int SaltCellular = 2;
    private const int SaltGuided = 3;

    void OnValidate()
    {
        if (Application.isPlaying)
            Changed = true;
    }

    public void Prepare()
    {
        seed = noise.seed;
        wormCache.Clear();
        for (int i = 0; i < 3; i++) { timeSum[i] = 0; timeCount[i] = 0; }
        wormsMs = cellularMs = guidedMs = 0f;

        activeMethods.Clear();
        if (worms) activeMethods.Add(Method.Worms);
        if (cellular) activeMethods.Add(Method.Cellular);
        if (guided) activeMethods.Add(Method.Guided);
    }

    public static int MaskIndex(int x, int y, int z)
    {
        return x + MaskSize * (y + MaskSize * z);
    }

    public bool[] BuildMask(Vector3Int chunkPosition)
    {
        if (activeMethods.Count == 0)
            return null;

        Vector3Int origin = chunkPosition * Chunk.Size - Vector3Int.one; 
        if (origin.y >= noise.maxHeight)
            return null; 

        bool[] result = null;
        foreach (Method method in activeMethods)
        {
            if (layout == Layout.Stripes && !StripeTouches(method, origin.x))
                continue;

            stopwatch.Restart();
            bool[] mask = method == Method.Worms
                ? WormMask(chunkPosition, origin)
                : AutomatonMask(chunkPosition, origin, method == Method.Guided);
            AddTime(method, stopwatch.Elapsed.TotalMilliseconds);

            if (mask == null)
                continue;

            for (int z = 0; z < MaskSize; z++)
                for (int y = 0; y < MaskSize; y++)
                    for (int x = 0; x < MaskSize; x++)
                    {
                        int i = MaskIndex(x, y, z);
                        if (!mask[i])
                            continue;
                        if (layout == Layout.Stripes && MethodAt(origin.x + x) != method)
                            continue;
                        if (result == null)
                            result = new bool[MaskSize * MaskSize * MaskSize];
                        result[i] = true;
                    }
        }
        return result;
    }

    private Method MethodAt(int worldX)
    {
        int stripe = FloorDiv(worldX, stripeWidth);
        int n = activeMethods.Count;
        return activeMethods[((stripe % n) + n) % n];
    }

    private bool StripeTouches(Method method, int originX)
    {
        int first = FloorDiv(originX, stripeWidth);
        int last = FloorDiv(originX + MaskSize - 1, stripeWidth);
        for (int s = first; s <= last; s++)
            if (MethodAt(s * stripeWidth) == method)
                return true;
        return false;
    }

    private int WormReach(float radius)
    {
        return Mathf.CeilToInt((wormLength + radius) / Chunk.Size) + 1;
    }

    private bool[] WormMask(Vector3Int chunkPosition, Vector3Int origin)
    {
        bool[] mask = null;
        float maxRadius = wormRadius * 1.3f;
        int reach = WormReach(maxRadius);

        for (int cx = chunkPosition.x - reach; cx <= chunkPosition.x + reach; cx++)
            for (int cz = chunkPosition.z - reach; cz <= chunkPosition.z + reach; cz++)
            {
                Worm worm = GetWorm(cx, cz);
                if (worm != null)
                    Carve(worm, 0f, maxRadius, origin, MaskSize, ref mask);
            }
        return mask;
    }

    private Worm GetWorm(int cx, int cz)
    {
        Vector2Int key = new Vector2Int(cx, cz);
        if (wormCache.TryGetValue(key, out Worm cached))
            return cached;

        Worm worm = Random01(cx, 0, cz, SaltWorm) < wormChance ? SimulateWorm(cx, cz) : null;

        if (wormCache.Count > 20000)
            wormCache.Clear();
        wormCache[key] = worm;
        return worm;
    }


    private Worm SimulateWorm(int cx, int cz)
    {
        Vector3 pos = new Vector3(
            (cx + Random01(cx, 1, cz, SaltWorm)) * Chunk.Size,
            Mathf.Lerp(wormStartY.x, wormStartY.y, Random01(cx, 2, cz, SaltWorm)),
            (cz + Random01(cx, 3, cz, SaltWorm)) * Chunk.Size);

        float baseYaw = Random01(cx, 4, cz, SaltWorm) * 2f * Mathf.PI;
        float yawOffset = 1000f + Random01(cx, 5, cz, SaltWorm) * 9000f;
        float pitchOffset = 1000f + Random01(cx, 6, cz, SaltWorm) * 9000f;
        float radiusOffset = 1000f + Random01(cx, 7, cz, SaltWorm) * 9000f;
        const float frequency = 0.04f; 

        Worm worm = new Worm
        {
            points = new Vector3[wormLength],
            radii = new float[wormLength],
            min = pos,
            max = pos
        };

        for (int i = 0; i < wormLength; i++)
        {
            float t = i * frequency;
            worm.points[i] = pos;
            worm.radii[i] = wormRadius * (0.7f + 0.6f * Mathf.PerlinNoise(radiusOffset + t, 0.5f));
            worm.min = Vector3.Min(worm.min, pos);
            worm.max = Vector3.Max(worm.max, pos);

            float yaw = baseYaw + (Mathf.PerlinNoise(yawOffset + t, 0.5f) - 0.5f) * 2f * Mathf.PI * wormTurn;
            float pitch = (Mathf.PerlinNoise(pitchOffset + t, 0.5f) - 0.5f) * Mathf.PI * wormPitch;
            pos += new Vector3(
                Mathf.Cos(pitch) * Mathf.Cos(yaw),
                Mathf.Sin(pitch),
                Mathf.Cos(pitch) * Mathf.Sin(yaw));
        }
        return worm;
    }

    private static void Carve(Worm worm, float fixedRadius, float maxRadius, Vector3Int boxOrigin, int size, ref bool[] mask)
    {
        if (worm.max.x + maxRadius < boxOrigin.x || worm.min.x - maxRadius > boxOrigin.x + size ||
            worm.max.y + maxRadius < boxOrigin.y || worm.min.y - maxRadius > boxOrigin.y + size ||
            worm.max.z + maxRadius < boxOrigin.z || worm.min.z - maxRadius > boxOrigin.z + size)
            return;

        for (int i = 0; i < worm.points.Length; i++)
        {
            float r = fixedRadius > 0f ? fixedRadius : worm.radii[i];
            Vector3 p = worm.points[i] - boxOrigin;

            int x0 = Mathf.Max(0, Mathf.FloorToInt(p.x - r)), x1 = Mathf.Min(size - 1, Mathf.FloorToInt(p.x + r));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(p.y - r)), y1 = Mathf.Min(size - 1, Mathf.FloorToInt(p.y + r));
            int z0 = Mathf.Max(0, Mathf.FloorToInt(p.z - r)), z1 = Mathf.Min(size - 1, Mathf.FloorToInt(p.z + r));

            for (int z = z0; z <= z1; z++)
                for (int y = y0; y <= y1; y++)
                {
                    if (boxOrigin.y + y < 1)
                        continue; 
                    for (int x = x0; x <= x1; x++)
                    {
                        float dx = x + 0.5f - p.x, dy = y + 0.5f - p.y, dz = z + 0.5f - p.z;
                        if (dx * dx + dy * dy + dz * dz > r * r)
                            continue;
                        if (mask == null)
                            mask = new bool[size * size * size];
                        mask[x + size * (y + size * z)] = true;
                    }
                }
        }
    }

    private bool[] AutomatonMask(Vector3Int chunkPosition, Vector3Int origin, bool guidedMode)
    {
        int steps = cellularSteps;
        int size = MaskSize + 2 * steps;
        Vector3Int box = origin - Vector3Int.one * steps; 

        int[] limit = new int[size * size];
        int highest = int.MinValue;
        for (int z = 0; z < size; z++)
            for (int x = 0; x < size; x++)
            {
                int l = noise.Height(box.x + x, box.z + z) - minDepth;
                limit[x + size * z] = l;
                highest = Mathf.Max(highest, l);
            }
        if (box.y >= highest)
            return null; 
        bool[] guide = null;
        if (guidedMode)
        {
            int reach = WormReach(guideRadius);
            for (int cx = chunkPosition.x - reach; cx <= chunkPosition.x + reach; cx++)
                for (int cz = chunkPosition.z - reach; cz <= chunkPosition.z + reach; cz++)
                {
                    Worm worm = GetWorm(cx, cz);
                    if (worm != null)
                        Carve(worm, guideRadius, guideRadius, box, size, ref guide);
                }
            if (guide == null)
                return null;
        }

        int total = size * size * size;
        byte[] current = new byte[total]; 
        byte[] next = new byte[total];
        bool[] allowed = new bool[total];
        float airChance = guidedMode ? guidedAirChance : cellularAirChance;
        int salt = guidedMode ? SaltGuided : SaltCellular;
        int stayLimit = guidedMode ? guidedRockNeighbors : rockStays; 
        int fillLimit = guidedMode ? guidedRockNeighbors : airFills;  

        for (int z = 0; z < size; z++)
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int i = x + size * (y + size * z);
                    int wy = box.y + y;
                    bool ok = wy >= 1 && wy < limit[x + size * z] && (guide == null || guide[i]);
                    allowed[i] = ok;
                    current[i] = (byte)(ok && Random01(box.x + x, wy, box.z + z, salt) < airChance ? 0 : 1);
                }

        int[] neighbors = new int[26];
        int n = 0;
        for (int dz = -1; dz <= 1; dz++)
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    if (dx != 0 || dy != 0 || dz != 0)
                        neighbors[n++] = dx + size * (dy + size * dz);

        for (int step = 1; step <= steps; step++)
        {

            int lo = step, hi = size - 1 - step;
            for (int z = lo; z <= hi; z++)
                for (int y = lo; y <= hi; y++)
                    for (int x = lo; x <= hi; x++)
                    {
                        int i = x + size * (y + size * z);
                        if (!allowed[i])
                        {
                            next[i] = 1;
                            continue;
                        }
                        int rock = 0;
                        for (int k = 0; k < 26; k++)
                            rock += current[i + neighbors[k]];
                        int limitHere = current[i] == 1 ? stayLimit : fillLimit;
                        next[i] = (byte)(rock >= limitHere ? 1 : 0);
                    }

            byte[] swap = current;
            current = next;
            next = swap;
        }

        bool[] mask = null;
        for (int z = 0; z < MaskSize; z++)
            for (int y = 0; y < MaskSize; y++)
                for (int x = 0; x < MaskSize; x++)
                {
                    int i = (x + steps) + size * ((y + steps) + size * (z + steps));
                    if (current[i] != 0)
                        continue;
                    if (mask == null)
                        mask = new bool[MaskSize * MaskSize * MaskSize];
                    mask[MaskIndex(x, y, z)] = true;
                }
        return mask;
    }


    private void AddTime(Method method, double ms)
    {
        int m = (int)method;
        timeSum[m] += ms;
        timeCount[m]++;
        float average = (float)(timeSum[m] / timeCount[m]);
        if (method == Method.Worms) wormsMs = average;
        else if (method == Method.Cellular) cellularMs = average;
        else guidedMs = average;
    }

    private float Random01(int x, int y, int z, int salt)
    {
        return WorldHash.Random01(x, y, z, seed, salt);
    }

    private static int FloorDiv(int a, int b)
    {
        return a >= 0 ? a / b : (a - b + 1) / b;
    }
}
