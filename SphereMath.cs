using UnityEngine;

public static class SphereMath
{
    public static Vector3 Normalize(Vector3 v)
    {
        float len = Mathf.Sqrt(v.x * v.x + v.y * v.y + v.z * v.z);
        return len < 1e-12f ? Vector3.zero : new Vector3(v.x / len, v.y / len, v.z / len);
    }

    /// <summary>Касательный базис (t1 — "восток", t2 = d × t1 — "север").</summary>
    public static void TangentBasis(Vector3 d, out Vector3 t1, out Vector3 t2)
    {
        Vector3 refVec = Mathf.Abs(d.x) < 0.9f ? Vector3.right : Vector3.forward;
        t1 = Vector3.Cross(d, refVec).normalized;
        t2 = Vector3.Cross(d, t1);
    }
}