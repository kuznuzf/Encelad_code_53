using System.Collections.Generic;
using UnityEngine;

public static class SurfaceNets
{
    /// <summary>
    /// Строит замкнутый гладкий меш из скалярного поля n×n×n.
    /// Внутри — field > 0. Возвращает null, если поле пустое.
    /// </summary>
    public static Mesh Build(float[] field, int n, float voxelSize)
    {
        int V(int x, int y, int z) => (z * n + y) * n + x;

        // --- 1. Для каждой клетки (x,y,z), где знак поля меняется, создаём вершину ---
        var cellIndex = new Dictionary<int, int>();
        var verts = new List<Vector3>();

        for (int z = 0; z < n - 1; z++)
        for (int y = 0; y < n - 1; y++)
        for (int x = 0; x < n - 1; x++)
        {
            float f000 = field[V(x,     y,     z    )];
            float f100 = field[V(x + 1, y,     z    )];
            float f010 = field[V(x,     y + 1, z    )];
            float f110 = field[V(x + 1, y + 1, z    )];
            float f001 = field[V(x,     y,     z + 1)];
            float f101 = field[V(x + 1, y,     z + 1)];
            float f011 = field[V(x,     y + 1, z + 1)];
            float f111 = field[V(x + 1, y + 1, z + 1)];

            bool anyPos = f000 > 0 || f100 > 0 || f010 > 0 || f110 > 0 ||
                          f001 > 0 || f101 > 0 || f011 > 0 || f111 > 0;
            bool anyNeg = f000 < 0 || f100 < 0 || f010 < 0 || f110 < 0 ||
                          f001 < 0 || f101 < 0 || f011 < 0 || f111 < 0;
            if (!(anyPos && anyNeg)) continue;

            // Средняя точка пересечений по 12 рёбрам клетки
            Vector3 acc = Vector3.zero;
            int cnt = 0;

            void Edge(Vector3 a, Vector3 b, float fa, float fb)
            {
                if ((fa > 0) == (fb > 0)) return;
                float t = fa / (fa - fb + 1e-9f);
                acc += Vector3.Lerp(a, b, t);
                cnt++;
            }

            Vector3 p000 = new Vector3(x,     y,     z    );
            Vector3 p100 = new Vector3(x + 1, y,     z    );
            Vector3 p010 = new Vector3(x,     y + 1, z    );
            Vector3 p110 = new Vector3(x + 1, y + 1, z    );
            Vector3 p001 = new Vector3(x,     y,     z + 1);
            Vector3 p101 = new Vector3(x + 1, y,     z + 1);
            Vector3 p011 = new Vector3(x,     y + 1, z + 1);
            Vector3 p111 = new Vector3(x + 1, y + 1, z + 1);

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

            int idx = verts.Count;
            verts.Add((acc / cnt) * voxelSize);
            cellIndex[V(x, y, z)] = idx;
        }

        if (verts.Count == 0) return null;

        // --- 2. Квады на пересечениях рёбер сетки ---
                // --- 2. Квады на пересечениях рёбер сетки ---
        var tris = new List<int>();
        int Get(int x, int y, int z)
        {
            if ((uint)x >= (uint)(n - 1) || (uint)y >= (uint)(n - 1) || (uint)z >= (uint)(n - 1))
                return -1;
            return cellIndex.TryGetValue(V(x, y, z), out int v) ? v : -1;
        }

        // Добавить квад с проверкой ориентации по градиенту поля.
        // a,b,c,d — 4 соседние клетки (в порядке обхода).
        // grad — приблизительный вектор градиента поля в центре ребра (от отрицательного к положительному).
        void Quad(int a, int b, int c, int d, Vector3 grad)
        {
            if (a < 0 || b < 0 || c < 0 || d < 0) return;
            Vector3 n = Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]);
            if (Vector3.Dot(n, grad) < 0f)
            {
                // инвертируем обход, чтобы нормаль смотрела наружу (по градиенту)
                tris.Add(a); tris.Add(c); tris.Add(b);
                tris.Add(a); tris.Add(d); tris.Add(c);
            }
            else
            {
                tris.Add(a); tris.Add(b); tris.Add(c);
                tris.Add(a); tris.Add(c); tris.Add(d);
            }
        }

        for (int z = 1; z < n - 1; z++)
        for (int y = 1; y < n - 1; y++)
        for (int x = 1; x < n - 1; x++)
        {
            float f = field[V(x, y, z)];

            // Ребро вдоль X: (x,y,z) → (x+1,y,z)
            float fx = field[V(x + 1, y, z)];
            if ((f > 0) != (fx > 0))
            {
                int a = Get(x, y - 1, z - 1);
                int b = Get(x, y,     z - 1);
                int c = Get(x, y,     z    );
                int d = Get(x, y - 1, z    );
                Vector3 grad = new Vector3(fx - f, 0f, 0f);
                Quad(a, b, c, d, grad);
            }

            // Ребро вдоль Y
            float fy = field[V(x, y + 1, z)];
            if ((f > 0) != (fy > 0))
            {
                int a = Get(x - 1, y, z - 1);
                int b = Get(x,     y, z - 1);
                int c = Get(x,     y, z    );
                int d = Get(x - 1, y, z    );
                Vector3 grad = new Vector3(0f, fy - f, 0f);
                Quad(a, b, c, d, grad);
            }

            // Ребро вдоль Z
            float fz = field[V(x, y, z + 1)];
            if ((f > 0) != (fz > 0))
            {
                int a = Get(x - 1, y - 1, z);
                int b = Get(x,     y - 1, z);
                int c = Get(x,     y,     z);
                int d = Get(x - 1, y,     z);
                Vector3 grad = new Vector3(0f, 0f, fz - f);
                Quad(a, b, c, d, grad);
            }
        }
        var mesh = new Mesh { name = "SmoothRock" };
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
