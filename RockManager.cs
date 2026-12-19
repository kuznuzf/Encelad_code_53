using System.Collections.Generic;
using System.IO;
using UnityEngine;

[System.Serializable]
public class RockDataSerializable
{
    public float dx, dy, dz;
    public float radius, height, sideTaper;
    public int sides, seed;
}

[System.Serializable]
public class RockCacheFile
{
    public string version = "1";
    public int seed;
    public int count;
    public RockDataSerializable[] rocks;
}

public class RockManager : MonoBehaviour
{
    Transform _root;
    PlanetConfig _cfg;
    Material _mat;
    System.Random _rng;
    readonly List<RockData> _allRocks = new List<RockData>();

    public void Initialize(PlanetConfig cfg, Material mat)
    {
        _cfg = cfg;
        _mat = mat;
        _root = new GameObject("Rocks").transform;
        _root.SetParent(transform, false);
        _rng = new System.Random(cfg.rockSeed ^ 0x5f3759df);
    }

    public void SetAllRocks(List<RockData> rocks)
    {
        _allRocks.Clear();
        if (rocks != null) _allRocks.AddRange(rocks);
        Debug.Log($"[RockManager] total rocks: {_allRocks.Count}");
    }

    public void AssignAll(List<Chunk> roots, List<RockData> rocks)
    {
        foreach (var rock in rocks)
        {
            var owner = FindOwner(roots, rock.dir);
            if (owner == null) continue;
            owner.rocks ??= new List<RockData>();
            owner.rocks.Add(rock);
        }
    }

    public void OnChunkSubdivided(Chunk parent)
    {
        if (parent.rocks == null || parent.rocks.Count == 0) return;
        if (parent.children == null) return;

        foreach (var rock in parent.rocks)
        {
            Chunk target = FindOwner(parent.children, rock.dir);
            if (target == null) continue;
            target.rocks ??= new List<RockData>();
            target.rocks.Add(rock);
        }
        parent.rocks.Clear();
    }

    public void OnChunkDestroyed(Chunk chunk)
    {
        if (chunk.rocks != null) chunk.rocks.Clear();
        if (chunk.rockObjects != null)
        {
            foreach (var go in chunk.rockObjects)
                if (go != null) Destroy(go);
            chunk.rockObjects.Clear();
        }
    }

    public void RefreshRocks(Chunk chunk, PlanetData data)
    {
        if (chunk.rockObjects != null)
        {
            foreach (var go in chunk.rockObjects)
                if (go != null) Destroy(go);
            chunk.rockObjects.Clear();
        }
        chunk.rockObjects ??= new List<GameObject>();

        if (_allRocks.Count == 0) return;

        float chunkAng = ChunkAngularRadius(chunk);
        foreach (var r in _allRocks)
        {
            float ang = Mathf.Acos(Mathf.Clamp(Vector3.Dot(r.dir, chunk.centerDir), -1f, 1f));
            if (ang > chunkAng) continue;
            SpawnRock(chunk, r, data);
        }
    }

    public void SpawnForChunk(Chunk chunk, PlanetData data)
    {
        if (chunk.rocks == null || chunk.rocks.Count == 0) return;
        chunk.rockObjects ??= new List<GameObject>();
        if (chunk.rockObjects.Count > 0) return;

        foreach (var r in chunk.rocks)
            SpawnRock(chunk, r, data);
    }

    void SpawnRock(Chunk chunk, RockData r, PlanetData data)
    {
        // Полигон в нормированных координатах [-1, 1] для VoxelRockGenerator
        var localRng = new System.Random(r.seed);
        var polyMeters = RockMesh.RandomPolygon(r.sides, r.radius, localRng);
        var polyN = new Vector3[polyMeters.Length];
        for (int i = 0; i < polyMeters.Length; i++)
            polyN[i] = polyMeters[i] / Mathf.Max(1e-4f, r.radius);

        // Высота в вокселях: n=12 (детальный) / 8 / 4
        int nMain = Mathf.Clamp(Mathf.RoundToInt(r.height / Mathf.Max(1f, r.radius) * 8f), 4, 16);
        int nDet  = Mathf.Clamp(nMain * 2, 8, 24);

        var mask = RockVoxelGenerator.Generate(polyN, nDet, r.height * nDet / (2f * r.radius),
                                            r.seed, 0.18f, 0.35f);
        float voxelSize = 2f * r.radius / nDet;   // диаметр / n
        var mesh = VoxelRockMesh.Build(mask, nDet, voxelSize);
        if (mesh == null)
        {
            // fallback: простой меш, если маска пустая
            mesh = RockMesh.Build(polyMeters, r.height, r.sideTaper);
        }

        var go = new GameObject($"Rock_{r.seed}");
        go.transform.SetParent(_root, false);

        float surfaceR = data.GetSurfaceRadiusAt(r.dir, false);
        Vector3 pos = r.dir * surfaceR;

        Vector3 refVec = Mathf.Abs(r.dir.x) < 0.9f ? Vector3.right : Vector3.forward;
        Vector3 t1 = Vector3.Cross(r.dir, refVec).normalized;
        Vector3 t2 = Vector3.Cross(r.dir, t1);

        go.transform.position = pos - r.dir * (r.height * 0.05f);
        go.transform.rotation = Quaternion.LookRotation(t2, r.dir);

        var mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = _mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;

        chunk.rockObjects.Add(go);
    }

    static float ChunkAngularRadius(Chunk chunk)
    {
        float maxAng = 0f;
        for (int i = 0; i < 3; i++)
        {
            float a = Mathf.Acos(Mathf.Clamp(Vector3.Dot(chunk.v[i], chunk.centerDir), -1f, 1f));
            if (a > maxAng) maxAng = a;
        }
        return maxAng * 1.05f;
    }

    Chunk FindOwner(IList<Chunk> nodes, Vector3 dir)
    {
        Chunk best = null;
        float bestDot = -2f;
        foreach (var c in nodes)
        {
            float d = Vector3.Dot(c.centerDir, dir);
            if (d > bestDot) { bestDot = d; best = c; }
        }
        return best;
    }

    // ---------- Cache ----------

    public static void SaveRocks(string path, List<RockData> rocks, int seed)
    {
        var file = new RockCacheFile
        {
            seed  = seed,
            count = rocks.Count,
            rocks = new RockDataSerializable[rocks.Count]
        };
        for (int i = 0; i < rocks.Count; i++)
        {
            var r = rocks[i];
            file.rocks[i] = new RockDataSerializable
            {
                dx = r.dir.x, dy = r.dir.y, dz = r.dir.z,
                radius = r.radius, height = r.height, sideTaper = r.sideTaper,
                sides = r.sides, seed = r.seed
            };
        }
        File.WriteAllText(path, JsonUtility.ToJson(file, true));
    }

    public static List<RockData> LoadRocks(string path, int expectedSeed)
    {
        if (!File.Exists(path)) return null;
        try
        {
            var json = File.ReadAllText(path);
            var file = JsonUtility.FromJson<RockCacheFile>(json);
            if (file == null || file.seed != expectedSeed || file.rocks == null) return null;

            var list = new List<RockData>(file.rocks.Length);
            foreach (var s in file.rocks)
            {
                list.Add(new RockData
                {
                    dir       = new Vector3(s.dx, s.dy, s.dz).normalized,
                    radius    = s.radius,
                    height    = s.height,
                    sideTaper = s.sideTaper,
                    sides     = s.sides,
                    seed      = s.seed,
                });
            }
            return list;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[RockManager] cache read failed: {e.Message}");
            return null;
        }
    }
}

public class RockInstance
{
    public GameObject go;
    public MeshFilter mf;
    public Mesh[] lodMeshes;   // 0 — самый детальный
    public float[] lodDist;    // дистанции переключения
    public int currentLod = -1;

    void UpdateRockLod(RockInstance ri, Vector3 camPos)
    {
        float d = Vector3.Distance(camPos, ri.go.transform.position);
        int lod = 0;
        for (int i = 0; i < ri.lodDist.Length; i++)
            if (d > ri.lodDist[i]) lod = i + 1;
        if (lod >= ri.lodMeshes.Length) lod = ri.lodMeshes.Length - 1;
        if (lod != ri.currentLod)
        {
            ri.mf.sharedMesh = ri.lodMeshes[lod];
            ri.currentLod = lod;
        }
    }
}





