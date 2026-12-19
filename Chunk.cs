using UnityEngine;
using System.Collections.Generic;

public class Chunk
{
    public Vector3[] v;
    public int level;
    public Chunk[] children;
    public Vector3 centerDir;

    public List<RockData> rocks;
    public List<GameObject> rockObjects;   // ← новое поле
    public PlanetData OwnerData;           // ← новое поле

    // Rendering
    public GameObject meshObject;
    public MeshFilter filter;
    public MeshRenderer renderer;
    public Mesh mesh;

    public bool needsUpdate = true;
    public bool building    = false;

    public Chunk(Vector3 v0, Vector3 v1, Vector3 v2, int level = 0)
    {
        v = new[] { v0, v1, v2 };
        this.level = level;
        centerDir = ((v0 + v1 + v2) / 3f).normalized;
    }

    public Chunk[] Subdivide()
    {
        Vector3 v0 = v[0], v1 = v[1], v2 = v[2];
        Vector3 m01 = ((v0 + v1) / 2f).normalized;
        Vector3 m12 = ((v1 + v2) / 2f).normalized;
        Vector3 m20 = ((v2 + v0) / 2f).normalized;
        children = new[]
        {
            new Chunk(v0,  m01, m20, level + 1),
            new Chunk(v1,  m12, m01, level + 1),
            new Chunk(v2,  m20, m12, level + 1),
            new Chunk(m01, m12, m20, level + 1),
        };
        // Прокинуть OwnerData детям
        foreach (var c in children) c.OwnerData = OwnerData;
        return children;
    }
}