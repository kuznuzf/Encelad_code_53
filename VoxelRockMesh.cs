using System.Collections.Generic;
using UnityEngine;

public static class VoxelRockMesh
{
    /// <summary>Строит меш из 3D-битмаски. Возвращает null, если пусто.</summary>
    public static Mesh Build(byte[] mask, int n, float voxelSize)
    {
        var verts   = new List<Vector3>();
        var normals = new List<Vector3>();
        var tris    = new List<int>();

        // 6 направлений
        int[] dx = {  1, -1, 0, 0, 0, 0 };
        int[] dy = {  0, 0,  1,-1, 0, 0 };
        int[] dz = {  0, 0, 0, 0,  1,-1 };
        Vector3[] faceN = {
            Vector3.right, Vector3.left,
            Vector3.up,    Vector3.down,
            Vector3.forward, Vector3.back
        };

        // Для каждой грани — 4 вершины в CCW (при взгляде снаружи)
        // (порядок обхода зависит от нормали)
        Vector3[][] faceVerts = {
            // +X
            new[] { new Vector3(1,0,0), new Vector3(1,0,1), new Vector3(1,1,1), new Vector3(1,1,0) },
            // -X
            new[] { new Vector3(0,0,0), new Vector3(0,1,0), new Vector3(0,1,1), new Vector3(0,0,1) },
            // +Y
            new[] { new Vector3(0,1,0), new Vector3(1,1,0), new Vector3(1,1,1), new Vector3(0,1,1) },
            // -Y
            new[] { new Vector3(0,0,0), new Vector3(0,0,1), new Vector3(1,0,1), new Vector3(1,0,0) },
            // +Z
            new[] { new Vector3(0,0,1), new Vector3(0,1,1), new Vector3(1,1,1), new Vector3(1,0,1) },
            // -Z
            new[] { new Vector3(0,0,0), new Vector3(1,0,0), new Vector3(1,1,0), new Vector3(0,1,0) },
        };

        for (int z = 0; z < n; z++)
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            int idx = (z * n + y) * n + x;
            if (mask[idx] == 0) continue;

            for (int f = 0; f < 6; f++)
            {
                int nx = x + dx[f], ny = y + dy[f], nz = z + dz[f];
                bool neighborSolid = false;
                if ((uint)nx < (uint)n && (uint)ny < (uint)n && (uint)nz < (uint)n)
                    neighborSolid = mask[(nz * n + ny) * n + nx] != 0;

                if (neighborSolid) continue;

                // Добавить грань
                int baseV = verts.Count;
                Vector3 nrm = faceN[f];
                Vector3 offset = new Vector3(x, y, z) * voxelSize;
                var fv = faceVerts[f];

                for (int k = 0; k < 4; k++)
                {
                    verts.Add(offset + fv[k] * voxelSize);
                    normals.Add(nrm);
                }

                // Unity CW снаружи. faceVerts заданы CCW снаружи (OpenGL).
                // Для Unity: обходим в обратную сторону.
                tris.Add(baseV + 0); tris.Add(baseV + 2); tris.Add(baseV + 1);
                tris.Add(baseV + 0); tris.Add(baseV + 3); tris.Add(baseV + 2);
            }
        }

        if (verts.Count == 0) return null;

        var mesh = new Mesh { name = "VoxelRock" };
        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        return mesh;
    }
}