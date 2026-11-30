using UnityEngine;
using System.Collections.Generic;

[System.Serializable]
public struct BlockDefinition
{
    public string blockName;
    public Material material;
    public bool transparent; 
}

public class BlockManager : MonoBehaviour
{
    public const byte Empty = 0; 

    public float scale = 1f; 
    public List<BlockDefinition> allBlocks; 

    public byte Id(string blockName)
    {
        for (int i = 0; i < allBlocks.Count; i++)
        {
            if (allBlocks[i].blockName == blockName)
                return (byte)(i + 1);
        }

        Debug.LogError($"Niepoprawna nazwa bloku: {blockName}");
        return Empty;
    }

    public Material[] GetMaterials() 
    {
        Material[] materials = new Material[allBlocks.Count];
        for (int i = 0; i < materials.Length; i++)
            materials[i] = allBlocks[i].material;
        return materials;
    }

    public bool[] GetTransparency()
    {
        bool[] transparent = new bool[allBlocks.Count + 1];
        transparent[Empty] = true;
        for (int i = 0; i < allBlocks.Count; i++)
            transparent[i + 1] = allBlocks[i].transparent;
        return transparent;
    }
}
