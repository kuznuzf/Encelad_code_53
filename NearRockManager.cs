using System.Collections.Generic;
using UnityEngine;

public class NearRockManager : MonoBehaviour
{
    PlanetConfig _cfg;
    PlanetData _data;
    Material _mat;
    Transform _cam;
    Vector3 _planetCenter;

    Vector3Int _lastCamCell;
    float _timer;
    bool _hasLast;

    Mesh[] _protos;
    Transform _root;

    readonly Stack<GameObject> _pool = new Stack<GameObject>();
    readonly Dictionary<Vector3Int, GameObject> _active = new Dictionary<Vector3Int, GameObject>();
    readonly HashSet<Vector3Int> _needed = new HashSet<Vector3Int>();
    readonly List<Vector3Int> _toRemove = new List<Vector3Int>();

    public void Initialize(PlanetConfig cfg, PlanetData data, Material mat, Transform cam, Vector3 planetCenter)
    {
        _cfg = cfg;
        _data = data;
        _mat = mat;
        _cam = cam;
        _planetCenter = planetCenter;

        _root = new GameObject("NearRocks").transform;
        _root.SetParent(transform, false);

        _protos = BuildPrototypeMeshes(cfg.smallRockSeed, 6);
    }

    void Update()
    {
        if (_cfg == null || _data == null || _cam == null || !_cfg.smallRocksEnabled) return;

        float cellSize = Mathf.Max(0.5f, _cfg.smallRockCellSize);
        Vector3 camPos = _cam.position - _planetCenter;
        Vector3Int camCell = WorldToCell(camPos, cellSize);

        _timer -= Time.deltaTime;
        if (_hasLast && camCell == _lastCamCell && _timer > 0f) return;
        _timer = 0.12f;
        _lastCamCell = camCell;
        _hasLast = true;

        RebuildActive(camPos, cellSize);
    }

    void RebuildActive(Vector3 camPos, float cellSize)
    {
        float R = _cfg.smallRockRadius;
        float R2 = R * R;
        int minX = Mathf.FloorToInt((camPos.x - R) / cellSize);
        int maxX = Mathf.FloorToInt((camPos.x + R) / cellSize);
        int minY = Mathf.FloorToInt((camPos.y - R) / cellSize);
        int maxY = Mathf.FloorToInt((camPos.y + R) / cellSize);
        int minZ = Mathf.FloorToInt((camPos.z - R) / cellSize);
        int maxZ = Mathf.FloorToInt((camPos.z + R) / cellSize);

        _needed.Clear();
        float planetR = _data.radius;
        float shellMargin = cellSize * 1.5f + _cfg.demAmplitude + 50f;

        for (int cz = minZ; cz <= maxZ; cz++)
        for (int cy = minY; cy <= maxY; cy++)
        for (int cx = minX; cx <= maxX; cx++)
        {
            Vector3 cPos = new Vector3(cx + 0.5f, cy + 0.5f, cz + 0.5f) * cellSize;

            if ((cPos - camPos).sqrMagnitude > R2) continue;

            float distFromCenter = cPos.magnitude;
            if (Mathf.Abs(distFromCenter - planetR) > shellMargin) continue;

            Vector3 dir = distFromCenter > 1e-3f ? cPos / distFromCenter : Vector3.up;
            float surfR = _data.GetSurfaceRadiusAt(dir, false);
            if (Mathf.Abs(distFromCenter - surfR) > cellSize * 1.4f) continue;

            float h = Hash01(cx, cy, cz, _cfg.smallRockSeed);
            if (h > _cfg.smallRockDensity) continue;

            _needed.Add(new Vector3Int(cx, cy, cz));
        }

        _toRemove.Clear();
        foreach (var kv in _active)
            if (!_needed.Contains(kv.Key)) _toRemove.Add(kv.Key);

        foreach (var key in _toRemove)
        {
            var go = _active[key];
            _active.Remove(key);
            go.SetActive(false);
            _pool.Push(go);
        }

        foreach (var cell in _needed)
        {
            if (_active.ContainsKey(cell)) continue;
            var go = SpawnForCell(cell, cellSize);
            if (go != null) _active[cell] = go;
        }
    }

    GameObject SpawnForCell(Vector3Int cell, float cellSize)
    {
        Vector3 cPos = new Vector3(cell.x + 0.5f, cell.y + 0.5f, cell.z + 0.5f) * cellSize;
        float distFromCenter = cPos.magnitude;
        if (distFromCenter < 1e-3f) return null;

        Vector3 dir = cPos / distFromCenter;
        Vector3 refVec = Mathf.Abs(dir.x) < 0.9f ? Vector3.right : Vector3.forward;
        Vector3 t1 = Vector3.Cross(dir, refVec).normalized;
        Vector3 t2 = Vector3.Cross(dir, t1);

        float ox = (Hash01(cell.x, cell.y, cell.z, _cfg.smallRockSeed + 11) - 0.5f) * cellSize;
        float oz = (Hash01(cell.x, cell.y, cell.z, _cfg.smallRockSeed + 23) - 0.5f) * cellSize;

        float approxR = Mathf.Max(1f, _data.GetSurfaceRadiusAt(dir, false));
        Vector3 dir2 = (dir + (t1 * ox + t2 * oz) / approxR).normalized;
        float surfR = _data.GetSurfaceRadiusAt(dir2, false);

        if (_cfg.smallRockMaxSlope < 0.99f)
        {
            const float eps = 0.002f;
            float rp1 = _data.GetSurfaceRadiusAt((dir2 + eps * t1).normalized, true);
            float rm1 = _data.GetSurfaceRadiusAt((dir2 - eps * t1).normalized, true);
            float rp2 = _data.GetSurfaceRadiusAt((dir2 + eps * t2).normalized, true);
            float rm2 = _data.GetSurfaceRadiusAt((dir2 - eps * t2).normalized, true);

            Vector3 p1 = (dir2 + eps * t1).normalized * rp1;
            Vector3 p0a = (dir2 - eps * t1).normalized * rm1;
            Vector3 p2 = (dir2 + eps * t2).normalized * rp2;
            Vector3 p0b = (dir2 - eps * t2).normalized * rm2;

            Vector3 n = Vector3.Cross(p1 - p0a, p2 - p0b).normalized;
            if (Vector3.Dot(n, dir2) < 0f) n = -n;
            float slope = 1f - Mathf.Clamp(Vector3.Dot(n, dir2), 0f, 1f);
            if (slope > _cfg.smallRockMaxSlope) return null;
        }

        float scaleRnd = Hash01(cell.x, cell.y, cell.z, _cfg.smallRockSeed + 37);
        float size = Mathf.Lerp(_cfg.smallRockMinScale, _cfg.smallRockMaxScale, scaleRnd * scaleRnd);
        float yaw = Hash01(cell.x, cell.y, cell.z, _cfg.smallRockSeed + 53) * 360f;

        GameObject go = _pool.Count > 0 ? _pool.Pop() : CreateNewStone();
        go.SetActive(true);
        go.transform.SetParent(_root, false);

        go.transform.position = _planetCenter + dir2 * (surfR - size * _cfg.smallRockSink);
        Quaternion baseRot = Quaternion.LookRotation(t2, dir2);
        go.transform.rotation = Quaternion.AngleAxis(yaw, dir2) * baseRot;
        go.transform.localScale = Vector3.one * size;

        int meshIdx = Mathf.FloorToInt(Hash01(cell.x, cell.y, cell.z, _cfg.smallRockSeed + 71) * _protos.Length) % _protos.Length;
        go.GetComponent<MeshFilter>().sharedMesh = _protos[meshIdx];

        return go;
    }

    GameObject CreateNewStone()
    {
        var go = new GameObject("SmallRock");
        go.AddComponent<MeshFilter>();
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = _mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        return go;
    }

    static Vector3Int WorldToCell(Vector3 pos, float cellSize)
    {
        return new Vector3Int(
            Mathf.FloorToInt(pos.x / cellSize),
            Mathf.FloorToInt(pos.y / cellSize),
            Mathf.FloorToInt(pos.z / cellSize));
    }

    static float Hash01(int x, int y, int z, int seed)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + z * 1274126177 + seed * 144665);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / 16777215f;
        }
    }

    // ---------- Локальная генерация прототипов (без RockMesh) ----------

    static Mesh[] BuildPrototypeMeshes(int seed, int count)
    {
        var meshes = new Mesh[count];
        for (int i = 0; i < count; i++)
        {
            var rng = new System.Random(seed + i * 7919);
            int sides = rng.Next(5, 8);
            var poly = RandomPolygon(sides, 1f, rng);
            float height = Mathf.Lerp(0.8f, 1.8f, (float)rng.NextDouble());
            float taper = Mathf.Lerp(0.15f, 0.45f, (float)rng.NextDouble());
            meshes[i] = BuildFacetedMesh(poly, height, taper);
        }
        return meshes;
    }

    static Vector3[] RandomPolygon(int sides, float radius, System.Random rng)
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

    static Mesh BuildFacetedMesh(Vector3[] polygon, float height, float sideTaper)
    {
        int n = polygon.Length;
        float topScale = 1f - sideTaper;

        int sideTriCount = n * 2;
        int capTriCount  = n - 2;
        int totalVerts   = (sideTriCount + capTriCount) * 3;

        var verts   = new Vector3[totalVerts];
        var normals = new Vector3[totalVerts];
        var tris    = new int[totalVerts];
        int vi = 0;

        for (int i = 0; i < n; i++)
        {
            int j = (i + 1) % n;
            Vector3 b0 = new Vector3(polygon[i].x, 0f, polygon[i].z);
            Vector3 b1 = new Vector3(polygon[j].x, 0f, polygon[j].z);
            Vector3 t0 = new Vector3(polygon[i].x * topScale, height, polygon[i].z * topScale);
            Vector3 t1 = new Vector3(polygon[j].x * topScale, height, polygon[j].z * topScale);

            Vector3 nrm = Vector3.Cross(b1 - b0, t0 - b0).normalized;
            if (nrm.sqrMagnitude < 1e-8f) nrm = Vector3.up;

            // CW снаружи (Unity front)
            verts[vi] = b0; normals[vi] = nrm; tris[vi] = vi; vi++;
            verts[vi] = b1; normals[vi] = nrm; tris[vi] = vi; vi++;
            verts[vi] = t1; normals[vi] = nrm; tris[vi] = vi; vi++;

            verts[vi] = b0; normals[vi] = nrm; tris[vi] = vi; vi++;
            verts[vi] = t1; normals[vi] = nrm; tris[vi] = vi; vi++;
            verts[vi] = t0; normals[vi] = nrm; tris[vi] = vi; vi++;
        }

        Vector3 capN = Vector3.up;
        Vector3 cap0 = new Vector3(polygon[0].x * topScale, height, polygon[0].z * topScale);
        for (int i = 1; i < n - 1; i++)
        {
            Vector3 capA = new Vector3(polygon[i].x * topScale, height, polygon[i].z * topScale);
            Vector3 capB = new Vector3(polygon[i + 1].x * topScale, height, polygon[i + 1].z * topScale);

            verts[vi] = cap0; normals[vi] = capN; tris[vi] = vi; vi++;
            verts[vi] = capB; normals[vi] = capN; tris[vi] = vi; vi++;
            verts[vi] = capA; normals[vi] = capN; tris[vi] = vi; vi++;
        }

        var mesh = new Mesh { name = "NearRockProto" };
        mesh.vertices  = verts;
        mesh.normals   = normals;
        mesh.triangles = tris;
        mesh.RecalculateBounds();
        return mesh;
    }
}
