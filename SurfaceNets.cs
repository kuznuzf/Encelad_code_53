using System.Collections.Generic;
using UnityEngine;

public static class SurfaceNets
{
    /// <summary>
    /// Строит гладкий меш из скалярного поля n×n×n.
    /// Внутри — field > 0.
    /// </summary>
    public static Mesh Build(float[] field, int n, float voxelSize)
    {
        var verts = new List<Vector3>();
        var tris  = new List<int>();
        // Для каждой клетки (x,y,z), где знак поля меняется, создаём вершину в среднем
        // положении пересечений по рёбрам.
        var cellIndex = new Dictionary<int, int>(); // (x,y,z) → index of vertex

        int V(int x, int y, int z) => (z * n + y) * n + x;

        // 1. Найти все активные клетки
        for (int z = 0; z < n - 1; z++)
        for (int y = 0; y < n - 1; y++)
        for (int x = 0; x < n - 1; x++)
        {
            float f000 = field[V(x, y, z)];
            float f100 = field[V(x+1, y, z)];
            float f010 = field[V(x, y+1, z)];
            float f110 = field[V(x+1, y+1, z)];
            float f001 = field[V(x, y, z+1)];
            float f101 = field[V(x+1, y, z+1)];
            float f011 = field[V(x, y+1, z+1)];
            float f111 = field[V(x+1, y+1, z+1)];

            bool anyPos = f000 > 0 || f100 > 0 || f010 > 0 || f110 > 0 ||
                          f001 > 0 || f101 > 0 || f011 > 0 || f111 > 0;
            bool anyNeg = f000 < 0 || f100 < 0 || f010 < 0 || f110 < 0 ||
                          f001 < 0 || f101 < 0 || f011 < 0 || f111 < 0;
            if (!(anyPos && anyNeg)) continue;   // клетка однородна

            // Среднее положение пересечений по 12 рёбрам
            Vector3 acc = Vector3.zero;
            int cnt = 0;

            void Edge(Vector3 a, Vector3 b, float fa, float fb)
            {
                if ((fa > 0) == (fb > 0)) return;
                float t = fa / (fa - fb);
                acc += Vector3.Lerp(a, b, t);
                cnt++;
            }

            Vector3 p000 = new Vector3(x, y, z);
            Vector3 p100 = new Vector3(x+1, y, z);
            Vector3 p010 = new Vector3(x, y+1, z);
            Vector3 p110 = new Vector3(x+1, y+1, z);
            Vector3 p001 = new Vector3(x, y, z+1);
            Vector3 p101 = new Vector3(x+1, y, z+1);
            Vector3 p011 = new Vector3(x, y+1, z+1);
            Vector3 p111 = new Vector3(x+1, y+1, z+1);

            Edge(p000, p100, f000, f100);
            Edge(p010, p110, f010, f110);
            Edge(p001, p101, f001, f101);
            Edge(p011, p111, f011, f111);
            Edge(p000, p010, f000, f010);
            Edge(p100, p110, f100, f110);
            Edge(p001, p011, f001, f011);
            Edge(p101, p111, f101, f111);
            Edge(p000, p001, f000, f001);
            Edge(p100, p101, f100, f101);
            Edge(p010, p011, f010, f011);
            Edge(p110, p111, f110, f111);

            if (cnt == 0) continue;

            Vector3 center = acc / cnt * voxelSize;
            int idx = verts.Count;
            verts.Add(center);
            cellIndex[V(x, y, z)] = idx;
        }

        // 2. Для каждой границы между клетками (по осям X, Y, Z) добавить два треугольника
        void Quad(int a, int b, int c, int d)
        {
            tris.Add(a); tris.Add(b); tris.Add(c);
            tris.Add(a); tris.Add(c); tris.Add(d);
        }

        for (int z = 1; z < n - 1; z++)
        for (int y = 1; y < n - 1; y++)
        for (int x = 1; x < n - 1; x++)
        {
            float f0 = field[V(x, y, z)];
            float f1x = field[V(x+1, y, z)]; if ((f0 > 0) == (f1x > 0)) { /* нет перехода по X */ }
            // Проще: для каждого ребра сетки, где знак меняется, найти 4 клетки вокруг и создать квад.
            // Ниже — стандартный surface nets обход по осям.

            // X-рёбра (вдоль X):
            if ((field[V(x,y,z)] > 0) != (field[V(x+1,y,z)] > 0))
            {
                int c0 = GetCell(cellIndex, V(x, y-1, z-1));
                int c1 = GetCell(cellIndex, V(x, y,   z-1));
                int c2 = GetCell(cellIndex, V(x, y,   z  ));
                int c3 = GetCell(cellIndex, V(x, y-1, z  ));
                if (c0 >= 0 && c1 >= 0 && c2 >= 0 && c3 >= 0)
                    Quad(c0, c1, c2, c3);
            }
            // Y-рёбра:
            if ((field[V(x,y,z)] > 0) != (field[V(x,y+1,z)] > 0))
            {
                int c0 = GetCell(cellIndex, V(x-1, y, z-1));
                int c1 = GetCell(cellIndex, V(x,   y, z-1));
                int c2 = GetCell(cellIndex, V(x,   y, z  ));
                int c3 = GetCell(cellIndex, V(x-1, y, z  ));
                if (c0 >= 0 && c1 >= 0 && c2 >= 0 && c3 >= 0)
                    Quad(c0, c1, c2, c3);
            }
            // Z-рёбра:
            if ((field[V(x,y,z)] > 0) != (field[V(x,y,z+1)] > 0))
            {
                int c0 = GetCell(cellIndex, V(x-1, y-1, z));
                int c1 = GetCell(cellIndex, V(x,   y-1, z));
                int c2 = GetCell(cellIndex, V(x,   y,   z));
                int c3 = GetCell(cellIndex, V(x-1, y,   z));
                if (c0 >= 0 && c1 >= 0 && c2 >= 0 && c3 >= 0)
                    Quad(c0, c1, c2, c3);
            }
        }

        var mesh = new Mesh { name = "SmoothRock" };
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    static int GetCell(Dictionary<int, int> map, int key)
        => map.TryGetValue(key, out int v) ? v : -1;
}
