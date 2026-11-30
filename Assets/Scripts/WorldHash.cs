
public static class WorldHash
{
    public static uint Hash(int x, int y, int z, int seed)
    {
        unchecked
        {
            uint h = (uint)seed * 0x9E3779B1u;
            h ^= (uint)x * 0x85EBCA6Bu; h = (h << 13) | (h >> 19);
            h ^= (uint)y * 0xC2B2AE35u; h = (h << 13) | (h >> 19);
            h ^= (uint)z * 0x27D4EB2Fu;
            h ^= h >> 16; h *= 0x85EBCA6Bu;
            h ^= h >> 13; h *= 0xC2B2AE35u;
            h ^= h >> 16;
            return h;
        }
    }


    public static float Random01(int x, int y, int z, int seed, int salt)
    {
        return (Hash(x, y, z, seed * 31 + salt) >> 8) * (1f / 16777216f);
    }
}
