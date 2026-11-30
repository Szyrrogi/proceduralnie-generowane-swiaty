using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;


public class World : MonoBehaviour
{
    public BlockManager blockManager;
    public Noise noise;
    public Caves caves;
    public Trees trees; // może być puste - wtedy świat bez drzew
    public Camera targetCamera;

    [Min(1)] public int viewDistance = 8; 
    [Min(0)] public int nearDistance = 2; 
    [Min(1)] public int unloadMargin = 2; 
    [Min(0.1f)] public float msPerFrame = 4f; 

    public bool showChunks;
    public bool showOctree;

    public int loadedChunks; 
    public long blocks; 
    public long visibleFaces; 
    public long facesWithoutCulling; 

    private readonly Dictionary<Vector3Int, Chunk> chunks = new Dictionary<Vector3Int, Chunk>(); 
    private readonly List<(Vector3Int position, float distance)> queue = new List<(Vector3Int, float)>();
    private readonly List<Vector3Int> toRemove = new List<Vector3Int>(); 
    private readonly Plane[] frustumPlanes = new Plane[6]; 
    private readonly Stopwatch stopwatch = new Stopwatch(); 
    private Material[] materials;
    private bool[] transparent;

    void Start()
    {
        if (targetCamera == null)
            targetCamera = Camera.main;

        materials = blockManager.GetMaterials();
        transparent = blockManager.GetTransparency();
        Prepare();
    }

    private void Prepare()
    {
        noise.Prepare();
        noise.Changed = false;
        if (caves != null)
        {
            caves.Prepare();
            caves.Changed = false;
        }
        if (trees != null)
        {
            trees.Prepare();
            trees.Changed = false;
        }
    }

    void Update()
    {
        if (noise.Changed || (caves != null && caves.Changed) || (trees != null && trees.Changed))
        {
            Prepare();
            RemoveAll();
        }


        transform.localScale = Vector3.one * blockManager.scale;

        Vector3 cameraInChunks = transform.InverseTransformPoint(targetCamera.transform.position) / Chunk.Size; 

        UnloadFarChunks(cameraInChunks);
        FindMissingChunks(cameraInChunks);
        GenerateWithinBudget();
    }

    private void UnloadFarChunks(Vector3 cameraInChunks) 
    {
        float limit = viewDistance + unloadMargin; 

        toRemove.Clear();
        foreach (Vector3Int p in chunks.Keys)
        {
            if ((ChunkCenter(p) - cameraInChunks).sqrMagnitude > limit * limit)
                toRemove.Add(p);
        }

        foreach (Vector3Int p in toRemove)
            RemoveChunk(p);
    }

    private void FindMissingChunks(Vector3 cameraInChunks) 
    {
        GeometryUtility.CalculateFrustumPlanes(targetCamera, frustumPlanes);

        int top = noise.maxHeight + (trees != null ? trees.ExtraHeight : 0);
        int layers = Mathf.CeilToInt((float)top / Chunk.Size);
        int cx = Mathf.FloorToInt(cameraInChunks.x);
        int cz = Mathf.FloorToInt(cameraInChunks.z);

        queue.Clear();
        for (int x = cx - viewDistance; x <= cx + viewDistance; x++)
        {
            for (int z = cz - viewDistance; z <= cz + viewDistance; z++)
            {
                for (int y = 0; y < layers; y++)
                {
                    Vector3Int p = new Vector3Int(x, y, z);
                    if (chunks.ContainsKey(p))
                        continue;

                    float distance = (ChunkCenter(p) - cameraInChunks).sqrMagnitude; 
                    if (distance > viewDistance * viewDistance)
                        continue;

                    if (distance <= nearDistance * nearDistance || IsInView(p))
                        queue.Add((p, distance));
                }
            }
        }

        queue.Sort((a, b) => a.distance.CompareTo(b.distance));
    }

    private void GenerateWithinBudget()
    {
        stopwatch.Restart();
        foreach (var (position, _) in queue)
        {
            Chunk chunk = new Chunk(position, noise, caves, trees, transform, materials, transparent);
            chunks.Add(position, chunk);
            UpdateStats(chunk, 1);

            if (stopwatch.Elapsed.TotalMilliseconds >= msPerFrame)
                break;
        }
    }

    private bool IsInView(Vector3Int p)
    {
        float scale = blockManager.scale; 
        Bounds bounds = new Bounds(
            transform.TransformPoint(ChunkCenter(p) * Chunk.Size),
            Vector3.one * Chunk.Size * scale);
        return GeometryUtility.TestPlanesAABB(frustumPlanes, bounds);
    }

    private static Vector3 ChunkCenter(Vector3Int p) 
    {
        return p + Vector3.one * 0.5f;
    }

    private void RemoveChunk(Vector3Int p) 
    {
        Chunk chunk = chunks[p];
        UpdateStats(chunk, -1);
        chunk.Destroy();
        chunks.Remove(p);
    }

    private void RemoveAll() 
    {
        foreach (Chunk chunk in chunks.Values)
            chunk.Destroy();
        chunks.Clear();

        loadedChunks = 0;
        blocks = 0;
        visibleFaces = 0;
        facesWithoutCulling = 0;
    }

    private void UpdateStats(Chunk chunk, int sign) 
    {
        loadedChunks += sign;
        blocks += sign * chunk.BlockCount;
        visibleFaces += sign * chunk.FaceCount;
        facesWithoutCulling += sign * chunk.BlockCount * 6;
    }

    void OnDrawGizmos()
    {
        if (!showChunks && !showOctree)
            return;

        Gizmos.matrix = transform.localToWorldMatrix;
        Vector3 cameraInChunks = targetCamera != null
            ? transform.InverseTransformPoint(targetCamera.transform.position) / Chunk.Size
            : Vector3.zero;

        foreach (Chunk chunk in chunks.Values)
        {
            Vector3 origin = chunk.position * Chunk.Size; 

            if (showChunks)
            {
                Gizmos.color = Color.yellow;
                Gizmos.DrawWireCube(origin + Vector3.one * Chunk.Size * 0.5f, Vector3.one * Chunk.Size);
            }

            if (showOctree && (ChunkCenter(chunk.position) - cameraInChunks).sqrMagnitude <= nearDistance * nearDistance)
            {
                Gizmos.color = Color.cyan;
                chunk.data.ForEachLeaf((x, y, z, r, block) =>
                {
                    if (block != BlockManager.Empty)
                        Gizmos.DrawWireCube(origin + new Vector3(x, y, z) + Vector3.one * r * 0.5f, Vector3.one * r);
                });
            }
        }
    }
}
