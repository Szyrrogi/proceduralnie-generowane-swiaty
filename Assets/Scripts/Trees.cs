using UnityEngine;


public class Trees : MonoBehaviour
{
    public Noise noise;

    [Tooltip("Szansa, że w danej kolumnie (x, z) rośnie drzewo. Używana tylko bez biomów - z biomami każdy biom ma własną.")]
    [Range(0f, 0.1f)] public float treeChance = 0.01f;
    [Min(1)] public int minTrunk = 4;
    [Min(1)] public int maxTrunk = 6;

    public bool Changed { get; set; }

    public int ExtraHeight => Mathf.Max(minTrunk, maxTrunk) + 2;

    private const int CrownRadius = 2;
    private const int Salt = 10;

    private int seed;
    private byte woodId;
    private byte leavesId;

    void OnValidate()
    {
        if (Application.isPlaying)
            Changed = true;
    }

    public void Prepare()
    {
        seed = noise.seed;
        woodId = noise.blockManager.Id("Wood");
        leavesId = noise.blockManager.Id("Leaves");
    }


    public byte[] BuildOverlay(Vector3Int chunkPosition)
    {
        const int size = Caves.MaskSize;
        Vector3Int origin = chunkPosition * Chunk.Size - Vector3Int.one;
        if (origin.y >= noise.maxHeight + ExtraHeight)
            return null; 

        byte[] overlay = null;
        Biomes biomes = noise.biomes;
        float maxChance = biomes != null ? biomes.MaxTreeChance : treeChance;

        for (int pass = 0; pass < 2; pass++)
        {
            for (int wx = origin.x - CrownRadius; wx < origin.x + size + CrownRadius; wx++)
                for (int wz = origin.z - CrownRadius; wz < origin.z + size + CrownRadius; wz++)
                {
                    float roll = WorldHash.Random01(wx, 0, wz, seed, Salt);
                    if (roll >= maxChance)
                        continue;

                    int ground;
                    if (biomes != null)
                    {
                        ground = biomes.ColumnAt(wx, wz, out byte biome);
                        if (roll >= biomes.TreeChance(biome))
                            continue; 
                    }
                    else
                    {
                        ground = noise.Height(wx, wz);
                    }
                    int low = Mathf.Min(minTrunk, maxTrunk), high = Mathf.Max(minTrunk, maxTrunk);
                    int trunk = low + (int)(WorldHash.Random01(wx, 1, wz, seed, Salt) * (high - low + 1));
                    int top = ground + trunk - 1; 

                    if (pass == 0)
                        PlaceCrown(wx, top, wz, origin, ref overlay);
                    else
                        for (int y = ground; y <= top; y++)
                            Set(wx, y, wz, woodId, origin, ref overlay);
                }
        }
        return overlay;
    }


    private void PlaceCrown(int cx, int top, int cz, Vector3Int origin, ref byte[] overlay)
    {
        for (int dy = -1; dy <= 2; dy++)
            for (int dx = -2; dx <= 2; dx++)
                for (int dz = -2; dz <= 2; dz++)
                {
                    int ax = Mathf.Abs(dx), az = Mathf.Abs(dz);
                    bool leaf;
                    if (dy <= 0) leaf = !(ax == 2 && az == 2);
                    else if (dy == 1) leaf = ax <= 1 && az <= 1;
                    else leaf = ax + az <= 1;

                    if (leaf)
                        Set(cx + dx, top + dy, cz + dz, leavesId, origin, ref overlay);
                }
    }

    private static void Set(int wx, int wy, int wz, byte block, Vector3Int origin, ref byte[] overlay)
    {
        const int size = Caves.MaskSize;
        int x = wx - origin.x, y = wy - origin.y, z = wz - origin.z;
        if (x < 0 || x >= size || y < 0 || y >= size || z < 0 || z >= size)
            return; 
        if (overlay == null)
            overlay = new byte[size * size * size];
        overlay[Caves.MaskIndex(x, y, z)] = block;
    }
}
