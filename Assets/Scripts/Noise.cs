using UnityEngine;

public class Noise : MonoBehaviour
{
    public BlockManager blockManager;
    public Biomes biomes; 

    [Header("Teren")]
    [Min(1)] public int maxHeight = 48; 

    [Header("Szum")]
    public int seed = 0;
    [Min(0.0001f)] public float noiseScale = 60f; 
    [Range(1, 8)] public int octaves = 4; 
    [Range(0f, 1f)] public float persistence = 0.5f; 
    [Min(1f)] public float lacunarity = 2f; 
    public Vector2 offset; 

    [Header("Odświeżanie")]
    public bool autoRefresh = true; 

    public bool Changed { get; set; }

    private Vector2[] octaveOffsets; 
    private byte stoneId;
    private byte grassId; 

    void OnValidate()
    {
        if (autoRefresh && Application.isPlaying)
            Changed = true;
    }

    public void Prepare() 
    {
        stoneId = blockManager.Id("Stone");
        grassId = blockManager.Id("Grass");

        System.Random prng = new System.Random(seed);
        octaveOffsets = new Vector2[octaves];

        for (int i = 0; i < octaves; i++)
        {
            float ox = 1000f + (float)prng.NextDouble() * 9000f + offset.x;
            float oz = 1000f + (float)prng.NextDouble() * 9000f + offset.y;
            octaveOffsets[i] = new Vector2(ox, oz);
        }

        if (biomes != null)
            biomes.Prepare();
    }

    public float Sample(float x, float z) 
    {
        float amplitude = 1f; 
        float frequency = 1f; 
        float sum = 0f;
        float maxSum = 0f; 

        for (int i = 0; i < octaves; i++)
        {
            float px = x / noiseScale * frequency + octaveOffsets[i].x;
            float pz = z / noiseScale * frequency + octaveOffsets[i].y;

            sum += Mathf.PerlinNoise(px, pz) * amplitude;
            maxSum += amplitude;

            amplitude *= persistence;
            frequency *= lacunarity;
        }

        return Mathf.Clamp01(sum / maxSum);
    }

    public int Height(int x, int z)
    {
        if (biomes != null)
            return biomes.Height(x, z);
        return Mathf.Clamp(Mathf.RoundToInt(Sample(x, z) * maxHeight), 1, maxHeight);
    }

    public byte BlockAtHeight(int y, int columnHeight) 
    {
        if (y < 0 || y >= columnHeight)
            return BlockManager.Empty;
        return y == columnHeight - 1 ? grassId : stoneId;
    }
}
