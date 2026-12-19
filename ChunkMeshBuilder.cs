using System.Collections.Generic;
using UnityEngine;

public class ChunkBuildResult
{
    public Vector3   centerWorld;
    public Vector3[] vertices;
    public Vector3[] normals;
    public Color[]   colors;
    public int[]     triangles;
}

public static class ChunkMeshBuilder
{
    public static ChunkBuildResult Build(PlanetData planet, Chunk chunk, int subdivisions)
    {
        var verts = new List<Vector3> { chunk.v[0], chunk.v[1], chunk.v[2] };
        var faces = new List<(int, int, int)> { (0, 1, 2) };
        var midCache = new Dictionary<(int, int), int>();

        int GetMid(int a, int b)
        {
            var key = a < b ? (a, b) : (b, a);
            if (midCache.TryGetValue(key, out int idx)) return idx;
            Vector3 m = ((verts[a] + verts[b]) / 2f).normalized;
            midCache[key] = verts.Count;
            verts.Add(m);
            return verts.Count - 1;
        }

        for (int s = 0; s < subdivisions; s++)
        {
            var newFaces = new List<(int, int, int)>(faces.Count * 4);
            foreach (var (a, b, c) in faces)
            {
                int ab = GetMid(a, b);
                int bc = GetMid(b, c);
                int ca = GetMid(c, a);
                newFaces.Add((a, ab, ca));
                newFaces.Add((b, bc, ab));
                newFaces.Add((c, ca, bc));
                newFaces.Add((ab, bc, ca));
            }
            faces = newFaces;
        }

        var world = new Vector3[verts.Count];
        for (int i = 0; i < verts.Count; i++)
        {
            float r = planet.GetSurfaceRadiusAt(verts[i], true);
            world[i] = verts[i] * r;
        }

        float r0 = planet.GetSurfaceRadiusAt(chunk.v[0], true);
        float r1 = planet.GetSurfaceRadiusAt(chunk.v[1], true);
        float r2 = planet.GetSurfaceRadiusAt(chunk.v[2], true);
        Vector3 center = (chunk.v[0] * r0 + chunk.v[1] * r1 + chunk.v[2] * r2) / 3f;

        var normals = new Vector3[verts.Count];
        for (int i = 0; i < verts.Count; i++)
            normals[i] = ComputeSmoothNormal(verts[i], planet);

        int triCount = faces.Count * 3;
        var result = new ChunkBuildResult
        {
            centerWorld = center,
            vertices    = new Vector3[triCount],
            normals     = new Vector3[triCount],
            colors      = new Color[triCount],
            triangles   = new int[triCount],
        };
        var col = new Color(0.9f, 0.9f, 1f, 1f);
        int vi = 0;

        foreach (var (a, b, c) in faces)
        {
            result.vertices[vi]  = world[a] - center;
            result.normals[vi]   = normals[a];
            result.colors[vi]    = col;
            result.triangles[vi] = vi;
            vi++;

            result.vertices[vi]  = world[b] - center;
            result.normals[vi]   = normals[b];
            result.colors[vi]    = col;
            result.triangles[vi] = vi;
            vi++;

            result.vertices[vi]  = world[c] - center;
            result.normals[vi]   = normals[c];
            result.colors[vi]    = col;
            result.triangles[vi] = vi;
            vi++;
        }

        return result;
    }

        static Vector3 ComputeSmoothNormal(Vector3 d, PlanetData planet, float eps = 0.003f)
    {
        Vector3 refVec = Mathf.Abs(d.x) < 0.9f ? Vector3.right : Vector3.forward;
        Vector3 t1 = Vector3.Cross(d, refVec).normalized;
        Vector3 t2 = Vector3.Cross(d, t1);

        // Центральные разности по 4 точкам
        Vector3 dPlus1  = (d + eps * t1).normalized;
        Vector3 dMinus1 = (d - eps * t1).normalized;
        Vector3 dPlus2  = (d + eps * t2).normalized;
        Vector3 dMinus2 = (d - eps * t2).normalized;

        float rp1 = planet.GetSurfaceRadiusAt(dPlus1, true);
        float rm1 = planet.GetSurfaceRadiusAt(dMinus1, true);
        float rp2 = planet.GetSurfaceRadiusAt(dPlus2, true);
        float rm2 = planet.GetSurfaceRadiusAt(dMinus2, true);

        // Производные по касательным направлениям
        Vector3 dP1 = (dPlus1 * rp1 - dMinus1 * rm1) / (2f * eps);
        Vector3 dP2 = (dPlus2 * rp2 - dMinus2 * rm2) / (2f * eps);

        Vector3 n = Vector3.Cross(dP1, dP2);
        float len = n.magnitude;
        if (len < 1e-12f) return d;
        n /= len;

        // Гарантируем наружу (скалярное с d > 0)
        if (Vector3.Dot(n, d) < 0f) n = -n;
        return n;
    }
}