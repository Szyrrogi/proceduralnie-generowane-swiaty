using System.Collections.Generic;
using UnityEngine;

public class Chunk
{
    public const int Size = 16; 

    private static readonly Vector3Int[] Directions = 
    {
        Vector3Int.right, Vector3Int.left, Vector3Int.up, Vector3Int.down,
        new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1)
    };

    private static readonly Vector3[,] FaceCorners = 
    {
        { new Vector3(1, 0, 0), new Vector3(1, 1, 0), new Vector3(1, 1, 1), new Vector3(1, 0, 1) },
        { new Vector3(0, 0, 1), new Vector3(0, 1, 1), new Vector3(0, 1, 0), new Vector3(0, 0, 0) },
        { new Vector3(0, 1, 0), new Vector3(0, 1, 1), new Vector3(1, 1, 1), new Vector3(1, 1, 0) },
        { new Vector3(0, 0, 0), new Vector3(1, 0, 0), new Vector3(1, 0, 1), new Vector3(0, 0, 1) },
        { new Vector3(1, 0, 1), new Vector3(1, 1, 1), new Vector3(0, 1, 1), new Vector3(0, 0, 1) },
        { new Vector3(0, 0, 0), new Vector3(0, 1, 0), new Vector3(1, 1, 0), new Vector3(1, 0, 0) }
    };

    private static readonly List<Vector3> vertices = new List<Vector3>();
    private static readonly List<Vector3> normals = new List<Vector3>(); 

    public readonly Vector3Int position; 
    public readonly Octree data;
    public int BlockCount { get; private set; } 
    public int FaceCount { get; private set; } 

    private readonly Noise noise;
    private readonly int[,] heights;
    private readonly bool[] caveMask;
    private readonly byte[] treeBlocks; 
    private readonly bool[] transparent; 
    private GameObject chunkObject;
    private Mesh mesh;

    public Chunk(Vector3Int position, Noise noise, Caves caves, Trees trees, Transform parent, Material[] materials, bool[] transparent)
    {
        this.position = position;
        this.noise = noise;
        this.transparent = transparent;

        Vector3Int origin = position * Size;
        heights = new int[Size + 2, Size + 2];
        for (int x = -1; x <= Size; x++)
        {
            for (int z = -1; z <= Size; z++)
                heights[x + 1, z + 1] = noise.Height(origin.x + x, origin.z + z);
        }

        caveMask = caves != null ? caves.BuildMask(position) : null;
        treeBlocks = trees != null ? trees.BuildOverlay(position) : null;

        data = new Octree(Size, BlockFromTerrain);
        BuildMesh(parent, materials);
    }


    private byte BlockFromTerrain(int x, int y, int z) 
    {
        int i = Caves.MaskIndex(x + 1, y + 1, z + 1);

        byte block = caveMask != null && caveMask[i]
            ? BlockManager.Empty
            : noise.BlockAtHeight(position.y * Size + y, heights[x + 1, z + 1]);

        if (block == BlockManager.Empty && treeBlocks != null)
            block = treeBlocks[i];
        return block;
    }

    private byte GetBlock(int x, int y, int z) 
    {
        bool inside = x >= 0 && x < Size && y >= 0 && y < Size && z >= 0 && z < Size; 
        return inside ? data.Get(x, y, z) : BlockFromTerrain(x, y, z);
    }

    private void BuildMesh(Transform parent, Material[] materials)
    {
        vertices.Clear();
        normals.Clear();

        List<int>[] triangles = new List<int>[materials.Length]; 
        for (int i = 0; i < triangles.Length; i++)
            triangles[i] = new List<int>();

        data.ForEachLeaf((x, y, z, r, block) =>
        {
            if (block == BlockManager.Empty)
                return;

            BlockCount += r * r * r;
            AddLeafFaces(new Vector3Int(x, y, z), r, block, triangles[block - 1]);
        });

        if (FaceCount == 0)
            return;

        mesh = new Mesh();
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.subMeshCount = triangles.Length;
        for (int i = 0; i < triangles.Length; i++)
            mesh.SetTriangles(triangles[i], i);

        chunkObject = new GameObject($"Chunk {position}", typeof(MeshFilter), typeof(MeshRenderer));
        chunkObject.transform.SetParent(parent, false);
        chunkObject.transform.localPosition = position * Size;
        chunkObject.GetComponent<MeshFilter>().sharedMesh = mesh;
        chunkObject.GetComponent<MeshRenderer>().sharedMaterials = materials;
    }


    private bool FaceVisible(byte block, byte neighbor)
    {
        return neighbor == BlockManager.Empty || (transparent[neighbor] && neighbor != block);
    }

    private void AddLeafFaces(Vector3Int origin, int r, byte block, List<int> triangles)
    {
        for (int direction = 0; direction < 6; direction++)  
        {
            int axis = direction / 2; 
            int axisA = (axis + 1) % 3; 
            int axisB = (axis + 2) % 3;

            Vector3Int cell = origin;
            if (direction % 2 == 0)
                cell[axis] += r - 1;

            for (int a = 0; a < r; a++)
            {
                for (int b = 0; b < r; b++)
                {
                    Vector3Int current = cell; 
                    current[axisA] += a;
                    current[axisB] += b;

                    Vector3Int neighbor = current + Directions[direction]; 
                    if (FaceVisible(block, GetBlock(neighbor.x, neighbor.y, neighbor.z)))
                        AddFace(current, direction, triangles);
                }
            }
        }
    }

    private void AddFace(Vector3Int cell, int direction, List<int> triangles) 
    {
        int start = vertices.Count;

        for (int i = 0; i < 4; i++)
        {
            vertices.Add(cell + FaceCorners[direction, i]);
            normals.Add(Directions[direction]);
        }

        triangles.Add(start);
        triangles.Add(start + 1);
        triangles.Add(start + 2);
        triangles.Add(start);
        triangles.Add(start + 2);
        triangles.Add(start + 3);

        FaceCount++;
    }

    public void Destroy() 
    {
        if (mesh != null) Object.Destroy(mesh);
        if (chunkObject != null) Object.Destroy(chunkObject);
    }
}
