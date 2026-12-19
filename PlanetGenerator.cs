using System.Collections.Generic;
using System.IO;
using UnityEngine;

public class PlanetGenerator : MonoBehaviour
{
    public PlanetConfig config;
    public Transform    playerTransform;
    public Material     chunkMaterial;
    public Material     rockMaterial;

    PlanetData _data;
    RockManager _rockManager;  
    readonly List<Chunk> _roots = new List<Chunk>();
    float _timer;

    // Очередь готовых результатов из фоновых потоков
    readonly Queue<(Chunk chunk, ChunkBuildResult result)> _completed = new Queue<(Chunk, ChunkBuildResult)>();
    readonly object _lock = new object();

    public bool IsReady => _data != null;
    public PlanetData Data => _data;

    public void Initialize(PlanetConfig cfg, Transform player, Material mat, Material rockM)
    {
        config = cfg;
        playerTransform = player;
        chunkMaterial = mat;
        rockMaterial = rockM;
        _data = new PlanetData(config);

        _rockManager = gameObject.AddComponent<RockManager>();
        _rockManager.Initialize(config, rockMaterial != null ? rockMaterial : mat);
        var allRocks = RockPlacer.Place(_data, config);
        if (config.rocksUseCache)
        {
            string path = Path.Combine(Application.persistentDataPath,
                $"rocks_{config.rockSeed}_{config.rockCount}.json");
            var cached = RockManager.LoadRocks(path, config.rockSeed);
            if (cached != null && cached.Count > 0)
            {
                allRocks = cached;
                Debug.Log($"[RockManager] loaded {cached.Count} rocks from cache");
            }
            else
            {
                RockManager.SaveRocks(path, allRocks, config.rockSeed);
                Debug.Log($"[RockManager] saved {allRocks.Count} rocks to cache");
            }
        }
        _rockManager.SetAllRocks(allRocks);

        var (verts, faces) = CreateIcosahedron();
        var chunks = new List<Chunk>();
        foreach (var (a, b, c) in faces)
            chunks.Add(new Chunk(verts[a], verts[b], verts[c], 0));

        for (int s = 0; s < config.baseSubdiv; s++)
        {
            var next = new List<Chunk>(chunks.Count * 4);
            foreach (var ch in chunks) next.AddRange(ch.Subdivide());
            chunks = next;
        }
        
        _roots.Clear();
        _roots.AddRange(chunks);

        UpdateLOD();   // первый проход — сразу, синхронно/асинхронно по настройке
    }

    void Update()
    {
        if (_data == null || playerTransform == null) return;

        DrainCompleted();

        _timer -= Time.deltaTime;
        if (_timer <= 0f)
        {
            _timer = config.updateInterval;
            UpdateLOD();
        }
    }

    // ---------- LOD ----------

    void UpdateLOD()
    {
        Vector3 playerDir = playerTransform.position.normalized;
        float loadAngle = config.loadAngleDeg * Mathf.Deg2Rad;
        int baseSubdiv = config.baseSubdiv;
        int maxLevel = Mathf.Max(config.maxLevel, baseSubdiv);

        void Process(Chunk c)
        {
            float ang = Mathf.Acos(Mathf.Clamp(Vector3.Dot(c.centerDir, playerDir), -1f, 1f));

            if (ang > loadAngle)
            {
                DestroySubtree(c);
                return;
            }

            float t = 1f - ang / loadAngle;
            int target = Mathf.Min(baseSubdiv + Mathf.FloorToInt(t * (maxLevel - baseSubdiv)), maxLevel);

            if (c.level < target)
            {
                if (c.children == null) c.Subdivide();
                foreach (var ch in c.children) Process(ch);
                DestroyMesh(c);            // родитель больше не лист
            }
            else
            {
                if (c.children != null)
                {
                    foreach (var ch in c.children) DestroySubtree(ch);
                    c.children = null;
                }
                if (c.needsUpdate || c.meshObject == null)
                {
                    if (!c.building)
                    {
                        int subdiv = SubdivisionsForLevel(c.level, baseSubdiv, config.growth, config.subdivBias);
                        BuildChunk(c, subdiv);
                    }
                }
            }
        }

        foreach (var root in _roots) Process(root);
    }

    static int SubdivisionsForLevel(int level, int baseLevel, float growth, int bias)
    {
        int delta = Mathf.Max(0, level - baseLevel);
        float target = 4f * Mathf.Pow(growth, delta);
        int s = Mathf.RoundToInt(Mathf.Log(target, 4f));
        return Mathf.Max(1, s + bias);
    }

    // ---------- Построение ----------

    void BuildChunk(Chunk chunk, int subdivisions)
    {
        chunk.building = true;
        chunk.needsUpdate = false;

        if (config.asyncBuild)
        {
            System.Threading.Tasks.Task.Run(() =>
            {
                try
                {
                    var res = ChunkMeshBuilder.Build(_data, chunk, subdivisions);
                    lock (_lock) _completed.Enqueue((chunk, res));
                }
                catch (System.Exception e)
                {
                    Debug.LogError($"Chunk build failed: {e}");
                }
                finally { chunk.building = false; }
            });
        }
        else
        {
            var res = ChunkMeshBuilder.Build(_data, chunk, subdivisions);
            ApplyMesh(chunk, res);
            chunk.building = false;
        }
    }

    void DrainCompleted()
    {
        while (true)
        {
            (Chunk chunk, ChunkBuildResult res) item;
            lock (_lock)
            {
                if (_completed.Count == 0) break;
                item = _completed.Dequeue();
            }
            if (item.chunk.meshObject == null && !item.chunk.building || item.chunk.meshObject != null)
                ApplyMesh(item.chunk, item.res);
        }
    }

    void ApplyMesh(Chunk chunk, ChunkBuildResult res)
    {
        if (chunk.meshObject == null)
        {
            chunk.meshObject = new GameObject($"Chunk_L{chunk.level}");
            chunk.meshObject.transform.SetParent(transform, false);
            chunk.filter   = chunk.meshObject.AddComponent<MeshFilter>();
            chunk.renderer = chunk.meshObject.AddComponent<MeshRenderer>();
            chunk.renderer.sharedMaterial = chunkMaterial;
        }
        chunk.meshObject.transform.position = res.centerWorld;

        if (chunk.mesh == null)
        {
            chunk.mesh = new Mesh { name = $"ChunkMesh_L{chunk.level}" };
            chunk.mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;   // >65k вершин на чанк
        }
        else chunk.mesh.Clear();

        chunk.mesh.vertices  = res.vertices;
        chunk.mesh.normals   = res.normals;
        chunk.mesh.colors    = res.colors;
        chunk.mesh.triangles = res.triangles;

        chunk.mesh.RecalculateBounds();

        chunk.filter.sharedMesh = chunk.mesh;
        if (chunk.children == null || chunk.children.Length == 0)
            _rockManager.RefreshRocks(chunk, _data);
        chunk.needsUpdate = false;
    }

    void DestroyMesh(Chunk chunk)
    {
        if (chunk.meshObject != null) { Destroy(chunk.meshObject); chunk.meshObject = null; }
        if (chunk.mesh      != null) { Destroy(chunk.mesh);      chunk.mesh      = null; }
        if (chunk.rockObjects != null)
        {
            foreach (var go in chunk.rockObjects)
                if (go != null) Destroy(go);
            chunk.rockObjects.Clear();
        }
        chunk.needsUpdate = true;
    }

    void DestroySubtree(Chunk chunk)
    {
        if (chunk.children != null)
        {
            foreach (var c in chunk.children) DestroySubtree(c);
            chunk.children = null;
        }
        DestroyMesh(chunk);
    }

    // ---------- Икосаэдр ----------

    static (Vector3[] verts, (int, int, int)[] faces) CreateIcosahedron()
    {
        float t = (1f + Mathf.Sqrt(5f)) / 2f;
        Vector3[] verts =
        {
            new Vector3(-1,  t,  0).normalized, new Vector3( 1,  t,  0).normalized,
            new Vector3(-1, -t,  0).normalized, new Vector3( 1, -t,  0).normalized,
            new Vector3( 0, -1,  t).normalized, new Vector3( 0,  1,  t).normalized,
            new Vector3( 0, -1, -t).normalized, new Vector3( 0,  1, -t).normalized,
            new Vector3( t,  0, -1).normalized, new Vector3( t,  0,  1).normalized,
            new Vector3(-t,  0, -1).normalized, new Vector3(-t,  0,  1).normalized,
        };
        var faces = new[]
        {
            (0, 11, 5), (0, 5, 1), (0, 1, 7), (0, 7, 10), (0, 10, 11),
            (1, 5, 9), (5, 11, 4), (11, 10, 2), (10, 7, 6), (7, 1, 8),
            (3, 9, 4), (3, 4, 2), (3, 2, 6), (3, 6, 8), (3, 8, 9),
            (4, 9, 5), (2, 4, 11), (6, 2, 10), (8, 6, 7), (9, 8, 1)
        };
        return (verts, faces);
    }
}