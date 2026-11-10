using System;

public class Octree
{
    private class Node 
    {
        public byte block;
        public Node[] children; 

        public bool IsLeaf => children == null; 
    }

    public readonly int size; 
    public int NodeCount { get; private set; } 

    private readonly Node root; 

    public Octree(int size, Func<int, int, int, byte> source) 
    {
        if (size <= 0 || (size & (size - 1)) != 0)
            throw new ArgumentException("Rozmiar octree musi być potęgą dwójki.");

        this.size = size;
        root = Build(0, 0, 0, size, source);
    }

    private Node Build(int x, int y, int z, int r, Func<int, int, int, byte> source) 
    {
        if (r == 1)
        {
            NodeCount++;
            return new Node { block = source(x, y, z) };
        }

        int half = r / 2;
        Node[] children = new Node[8]; 
        bool uniform = true; 

        for (int i = 0; i < 8; i++)
        {
            children[i] = Build(
                x + (i & 1) * half,
                y + ((i >> 1) & 1) * half,
                z + ((i >> 2) & 1) * half,
                half, source);

            if (!children[i].IsLeaf || children[i].block != children[0].block)
                uniform = false;
        }

        if (uniform)
        {
            NodeCount -= 7;
            return children[0];
        }

        NodeCount++;
        return new Node { children = children };
    }

    public byte Get(int x, int y, int z) 
    {
        Node node = root; 
        int half = size / 2; 

        while (!node.IsLeaf)
        {
            int i = (x >= half ? 1 : 0) | (y >= half ? 2 : 0) | (z >= half ? 4 : 0);
            node = node.children[i];

            if (x >= half) x -= half;
            if (y >= half) y -= half;
            if (z >= half) z -= half;
            half /= 2;
        }

        return node.block;
    }

    public void ForEachLeaf(Action<int, int, int, int, byte> action)
    {
        Visit(root, 0, 0, 0, size, action);
    }

    private static void Visit(Node node, int x, int y, int z, int r, Action<int, int, int, int, byte> action) 
    {
        if (node.IsLeaf)
        {
            action(x, y, z, r, node.block);
            return;
        }

        int half = r / 2; 
        for (int i = 0; i < 8; i++)
        {
            Visit(node.children[i],
                x + (i & 1) * half,
                y + ((i >> 1) & 1) * half,
                z + ((i >> 2) & 1) * half,
                half, action);
        }
    }
}
