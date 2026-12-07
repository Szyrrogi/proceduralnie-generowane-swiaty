using System;
using System.IO;
using UnityEngine;

[Serializable]
public class BiomeDefinition
{
    public string name;
    [Tooltip("Kolor na podglądzie mapy biomów.")]
    public Color mapColor = Color.white;

    [Tooltip("Punkt biomu w przestrzeni klimatu (ważne tylko dla biomów lądowych).")]
    [Range(0f, 1f)] public float temperature = 0.5f;
    [Range(0f, 1f)] public float humidity = 0.5f;

    [Tooltip("Blok na samej górze kolumny.")]
    public string topBlock = "Grass";
    [Tooltip("Blok pod wierzchnim (np. piasek pod piaskiem na pustyni).")]
    public string fillerBlock = "Stone";
    [Tooltip("Ile bloków fillerBlock leży pod wierzchnim. Niżej zawsze kamień.")]
    [Min(0)] public int fillerDepth;

    [Range(0f, 0.1f)] public float treeChance;

    [Tooltip("O ile bloków biom podnosi teren (ważne tylko dla biomów lądowych).")]
    public float heightOffset;
    [Tooltip("Jak mocno szum szczegółów faluje teren, w blokach (ważne tylko dla biomów lądowych).")]
    [Min(0f)] public float heightAmplitude = 4f;

    [NonSerialized] public byte topId;
    [NonSerialized] public byte fillerId;
}

public class Biomes : MonoBehaviour
{
    public const byte SeaId = 0;
    public const byte BeachId = 1;
    public const byte FirstLandId = 2;

    public Noise noise;

    [Header("Morze")]
    [Tooltip("Woda wypełnia wszystko poniżej tej wysokości.")]
    [Min(1)] public int seaLevel = 20;
    public string waterBlock = "Water";
    [Min(1)] public int beachMinWidth = 3;
    [Min(1)] public int beachMaxWidth = 5;
    [Tooltip("Plaża tylko wtedy, gdy teren jest najwyżej tyle bloków nad wodą (wyżej: brzeg skalny).")]
    [Min(0)] public int beachMaxRise = 3;

    [Header("Kontynenty")]
    [Tooltip("Rozmiar kontynentów i mórz w blokach.")]
    [Min(1f)] public float continentScale = 400f;
    [Tooltip("Jak wysoko nad wodę wznoszą się kontynenty i jak głęboko schodzi dno.")]
    [Min(0f)] public float continentHeight = 18f;
    [Tooltip("Więcej = więcej lądu, mniej = więcej morza (od -1 do 1).")]
    [Range(-1f, 1f)] public float landAmount = 0.1f;

    [Header("Klimat")]
    [Tooltip("Rozmiar stref klimatycznych (czyli biomów) w blokach.")]
    [Min(1f)] public float climateScale = 250f;
    [Tooltip("Rozciąga szum klimatu, żeby skrajne wartości (bardzo gorąco, bardzo sucho) były częstsze.")]
    [Min(0.1f)] public float climateContrast = 2.5f;
    [Tooltip("Szerokość przejścia wysokości terenu między biomami (w jednostkach klimatu).")]
    [Min(0.01f)] public float blendWidth = 0.12f;

    [Header("Biomy")]
    public BiomeDefinition sea = new BiomeDefinition
    {
        name = "Morze", mapColor = new Color(0.16f, 0.36f, 0.78f),
        topBlock = "Sand", fillerBlock = "Sand", fillerDepth = 1
    };
    public BiomeDefinition beach = new BiomeDefinition
    {
        name = "Plaża", mapColor = new Color(0.93f, 0.86f, 0.55f),
        topBlock = "Sand", fillerBlock = "Sand", fillerDepth = 2
    };
    public BiomeDefinition[] land =
    {
        new BiomeDefinition
        {
            name = "Łąka", mapColor = new Color(0.55f, 0.80f, 0.35f),
            temperature = 0.5f, humidity = 0.45f,
            topBlock = "Grass", fillerBlock = "Stone", treeChance = 0.005f,
            heightOffset = 1f, heightAmplitude = 5f
        },
        new BiomeDefinition
        {
            name = "Gęsty las", mapColor = new Color(0.13f, 0.45f, 0.18f),
            temperature = 0.4f, humidity = 0.8f,
            topBlock = "Grass", fillerBlock = "Stone", treeChance = 0.06f,
            heightOffset = 3f, heightAmplitude = 8f
        },
        new BiomeDefinition
        {
            name = "Pustynia", mapColor = new Color(0.86f, 0.72f, 0.35f),
            temperature = 0.85f, humidity = 0.15f,
            topBlock = "Sand", fillerBlock = "Sand", fillerDepth = 3, treeChance = 0f,
            heightOffset = 2f, heightAmplitude = 3f
        }
    };

    public float MaxTreeChance { get; private set; }

    private const int SaltContinent = 20, SaltTemperature = 21, SaltHumidity = 22, SaltBeach = 23;

    private Vector2 continentOffset, temperatureOffset, humidityOffset, beachOffset;
    private byte stoneId, waterId;
    private Func<int, int, int> heightLookup;

    void OnValidate()
    {
        if (Application.isPlaying && noise != null)
            noise.Changed = true;
    }

    public void Prepare()
    {
        BlockManager blocks = noise.blockManager;
        stoneId = blocks.Id("Stone");
        waterId = blocks.Id(waterBlock);

        MaxTreeChance = 0f;
        for (int id = 0; id < FirstLandId + land.Length; id++)
        {
            BiomeDefinition b = Get((byte)id);
            b.topId = blocks.Id(b.topBlock);
            b.fillerId = blocks.Id(b.fillerBlock);
            MaxTreeChance = Mathf.Max(MaxTreeChance, b.treeChance);
        }

        int seed = noise.seed;
        continentOffset = RandomOffset(seed, SaltContinent);
        temperatureOffset = RandomOffset(seed, SaltTemperature);
        humidityOffset = RandomOffset(seed, SaltHumidity);
        beachOffset = RandomOffset(seed, SaltBeach);

        heightLookup = Height;
    }

    public BiomeDefinition Get(byte id)
    {
        return id == SeaId ? sea : id == BeachId ? beach : land[id - FirstLandId];
    }

    public int Height(int wx, int wz)
    {
        return HeightAndLand(wx, wz, out _);
    }

    public bool AllowsCaves(byte biome) => biome >= FirstLandId;

    public float TreeChance(byte biome) => Get(biome).treeChance;

    public int ColumnAt(int wx, int wz, out byte biome)
    {
        int h = HeightAndLand(wx, wz, out int landIndex);
        biome = Classify(wx, wz, h, landIndex, heightLookup);
        return h;
    }

    public void FillColumns(int originX, int originZ, int size, int[] heights, byte[] biomeIds)
    {
        int pad = Mathf.Max(beachMinWidth, beachMaxWidth); // tyle plaża może patrzeć na boki
        int g = size + 2 * pad;
        int[] grid = new int[g * g];
        int[] landIndex = new int[size * size];

        for (int gz = 0; gz < g; gz++)
            for (int gx = 0; gx < g; gx++)
            {
                int x = gx - pad, z = gz - pad;
                grid[gx + g * gz] = HeightAndLand(originX + x, originZ + z, out int li);
                if (x >= 0 && x < size && z >= 0 && z < size)
                    landIndex[x + size * z] = li;
            }

        Func<int, int, int> lookup = (wx, wz) => grid[(wx - originX + pad) + g * (wz - originZ + pad)];

        for (int z = 0; z < size; z++)
            for (int x = 0; x < size; x++)
            {
                int i = x + size * z;
                int h = grid[(x + pad) + g * (z + pad)];
                heights[i] = h;
                biomeIds[i] = Classify(originX + x, originZ + z, h, landIndex[i], lookup);
            }
    }

    public byte BlockAt(int y, int height, byte biome)
    {
        if (y < 0)
            return BlockManager.Empty;
        if (y >= height)
            return y < seaLevel ? waterId : BlockManager.Empty;

        BiomeDefinition b = Get(biome);
        int depth = height - 1 - y; 
        if (depth == 0) return b.topId;
        if (depth <= b.fillerDepth) return b.fillerId;
        return stoneId;
    }


    private int HeightAndLand(int wx, int wz, out int landIndex)
    {
        float c = Fbm(wx, wz, continentScale, 3, continentOffset);
        c = Mathf.Clamp((c - 0.5f) * 3f + landAmount, -1f, 1f);

        Climate(wx, wz, out float t, out float h);

        landIndex = 0;
        float bestDistance = float.MaxValue, weightSum = 0f, offset = 0f, amplitude = 0f;
        for (int i = 0; i < land.Length; i++)
        {
            float dt = t - land[i].temperature, dh = h - land[i].humidity;
            float d2 = dt * dt + dh * dh;
            if (d2 < bestDistance) { bestDistance = d2; landIndex = i; }

            float w = Mathf.Exp(-d2 / (blendWidth * blendWidth));
            weightSum += w;
            offset += w * land[i].heightOffset;
            amplitude += w * land[i].heightAmplitude;
        }
        if (weightSum > 1e-20f)
        {
            offset /= weightSum;
            amplitude /= weightSum;
        }
        else
        {
            offset = land[landIndex].heightOffset;
            amplitude = land[landIndex].heightAmplitude;
        }

        float detail = (noise.Sample(wx, wz) - 0.5f) * 2f;
        float height = seaLevel + c * continentHeight + offset + detail * amplitude;
        return Mathf.Clamp(Mathf.RoundToInt(height), 1, noise.maxHeight);
    }

    public void Climate(int wx, int wz, out float temperature, out float humidity)
    {
        temperature = Stretch(Fbm(wx, wz, climateScale, 2, temperatureOffset));
        humidity = Stretch(Fbm(wx, wz, climateScale, 2, humidityOffset));
    }


    private byte Classify(int wx, int wz, int h, int landIndex, Func<int, int, int> height)
    {
        if (h < seaLevel)
            return SeaId;

        if (h <= seaLevel + beachMaxRise)
        {
            int r = BeachWidth(wx, wz);
            for (int dz = -r; dz <= r; dz++)
                for (int dx = -r; dx <= r; dx++)
                    if (dx * dx + dz * dz <= r * r && height(wx + dx, wz + dz) < seaLevel)
                        return BeachId;
        }
        return (byte)(FirstLandId + landIndex);
    }

    private int BeachWidth(int wx, int wz)
    {
        int low = Mathf.Min(beachMinWidth, beachMaxWidth), high = Mathf.Max(beachMinWidth, beachMaxWidth);
        float n = Mathf.Clamp01(Mathf.PerlinNoise(wx / 24f + beachOffset.x, wz / 24f + beachOffset.y));
        return Mathf.Min(high, low + Mathf.FloorToInt(n * (high - low + 1)));
    }


    private float Stretch(float v)
    {
        return Mathf.Clamp01(0.5f + (v - 0.5f) * climateContrast);
    }

    private static float Fbm(float x, float z, float scale, int octaves, Vector2 offset)
    {
        float sum = 0f, max = 0f, amplitude = 1f, frequency = 1f;
        for (int i = 0; i < octaves; i++)
        {
            sum += amplitude * Mathf.PerlinNoise(
                x / scale * frequency + offset.x + i * 17.31f,
                z / scale * frequency + offset.y + i * 31.77f);
            max += amplitude;
            amplitude *= 0.5f;
            frequency *= 2f;
        }
        return sum / max;
    }

    private static Vector2 RandomOffset(int seed, int salt)
    {
        return new Vector2(
            1000f + WorldHash.Random01(0, 0, 0, seed, salt) * 9000f,
            1000f + WorldHash.Random01(1, 0, 0, seed, salt) * 9000f);
    }


    public Texture2D RenderMap(int centerX, int centerZ, int pixels, int blocksPerPixel)
    {
        Texture2D texture = new Texture2D(pixels, pixels, TextureFormat.RGB24, false);
        int half = pixels * blocksPerPixel / 2;
        for (int pz = 0; pz < pixels; pz++)
            for (int px = 0; px < pixels; px++)
            {
                int wx = centerX - half + px * blocksPerPixel;
                int wz = centerZ - half + pz * blocksPerPixel;
                int h = ColumnAt(wx, wz, out byte biome);
                float shade = biome == SeaId
                    ? Mathf.Lerp(0.55f, 1f, (float)h / seaLevel)            
                    : Mathf.Lerp(0.8f, 1.15f, (float)(h - seaLevel) / 20f);   
                texture.SetPixel(px, pz, Get(biome).mapColor * shade);
            }
        texture.Apply();
        return texture;
    }

    [ContextMenu("BiomeMap.png")]
    private void SaveMap()
    {
        noise.Prepare(); 
        Texture2D map = RenderMap(0, 0, 512, 4);
        string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "BiomeMap.png"));
        File.WriteAllBytes(path, map.EncodeToPNG());
        Debug.Log($"Zapisano: {path}");
    }
}
