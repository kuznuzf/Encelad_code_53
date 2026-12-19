using UnityEngine;

public static class RockMesh
{
    public static Mesh Build(Vector3[] polygon, float height, float sideTaper)
    {
        int n = polygon.Length;
        float topScale = 1f - sideTaper;

        // По 3 вершины на боковую грань (2 треугольника) + (n-2) треугольников на крышку.
        int sideTriCount = n * 2;
        int capTriCount  = n - 2;
        int totalVerts   = (sideTriCount + capTriCount) * 3;

        var verts   = new Vector3[totalVerts];
        var normals = new Vector3[totalVerts];
        var tris    = new int[totalVerts];
        int vi = 0;

        // --- Боковые грани: каждая грань получает свою плоскую нормаль ---
        for (int i = 0; i < n; i++)
        {
            int j = (i + 1) % n;
            Vector3 b0 = new Vector3(polygon[i].x, 0f, polygon[i].z);
            Vector3 b1 = new Vector3(polygon[j].x, 0f, polygon[j].z);
            Vector3 t0 = new Vector3(polygon[i].x * topScale, height, polygon[i].z * topScale);
            Vector3 t1 = new Vector3(polygon[j].x * topScale, height, polygon[j].z * topScale);

            // Нормаль грани (наружу). Основание CCW при взгляде сверху → cross(b1-b0, t0-b0) даёт нормаль наружу.
            Vector3 nrm = Vector3.Cross(b1 - b0, t0 - b0).normalized;
            if (nrm.sqrMagnitude < 1e-8f) nrm = Vector3.up; // вырожденный случай

            // Треугольник 1
            verts[vi] = b0; normals[vi] = nrm; tris[vi] = vi; vi++;
            verts[vi] = t1; normals[vi] = nrm; tris[vi] = vi; vi++;
            verts[vi] = b1; normals[vi] = nrm; tris[vi] = vi; vi++;
            
            // Треугольник 2
            verts[vi] = b0; normals[vi] = nrm; tris[vi] = vi; vi++;
            verts[vi] = t0; normals[vi] = nrm; tris[vi] = vi; vi++;
            verts[vi] = t1; normals[vi] = nrm; tris[vi] = vi; vi++;
        }

        // --- Верхняя крышка: нормаль (0,1,0) для всех треугольников ---
        Vector3 capN = Vector3.up;
        Vector3 cap0 = new Vector3(polygon[0].x * topScale, height, polygon[0].z * topScale);
        for (int i = 1; i < n - 1; i++)
        {
            Vector3 capA = new Vector3(polygon[i].x * topScale, height, polygon[i].z * topScale);
            Vector3 capB = new Vector3(polygon[i + 1].x * topScale, height, polygon[i + 1].z * topScale);

            // CCW при взгляде сверху: cap0, capB, capA → нормаль вверх
            verts[vi] = cap0; normals[vi] = capN; tris[vi] = vi; vi++;
            verts[vi] = capB; normals[vi] = capN; tris[vi] = vi; vi++;
            verts[vi] = capA; normals[vi] = capN; tris[vi] = vi; vi++;
        }

        var mesh = new Mesh { name = "RockMesh" };
        mesh.vertices  = verts;
        mesh.normals   = normals;
        mesh.triangles = tris;
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>Случайный выпуклый многоугольник в плоскости XZ (Y=0), CCW.</summary>
    public static Vector3[] RandomPolygon(int sides, float radius, System.Random rng)
    {
        var poly = new Vector3[sides];
        float baseAngle = (float)rng.NextDouble() * Mathf.PI * 2f;
        for (int k = 0; k < sides; k++)
        {
            float a = baseAngle + Mathf.PI * 2f * k / sides
                      + ((float)rng.NextDouble() - 0.5f) * 0.35f;
            float r = radius * Mathf.Lerp(0.65f, 1f, (float)rng.NextDouble());
            poly[k] = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
        }
        EnsureCCW(poly);
        return poly;
    }

    static void EnsureCCW(Vector3[] poly)
    {
        float area = 0f;
        for (int i = 0; i < poly.Length; i++)
        {
            int j = (i + 1) % poly.Length;
            area += poly[i].x * poly[j].z - poly[j].x * poly[i].z;
        }
        if (area < 0f) System.Array.Reverse(poly);
    }
}