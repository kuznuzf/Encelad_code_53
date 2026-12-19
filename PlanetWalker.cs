using UnityEngine;

[RequireComponent(typeof(Camera))]
public class PlanetWalker : MonoBehaviour
{
    [Header("Planet")]
    public Vector3 planetCenter = Vector3.zero;
    public float   planetRadius = 252100f;
    [Header("Reference")]
    public PlanetGenerator planetGenerator;

    [Header("Start")]
    public Vector3 startDirection = Vector3.up;

    [Header("Movement")]
    public float walkSpeed = 7000f;
    public float eyeHeight = 5f;
    public float altitudeRate = 1600f;     // как ALT_RATE = 10 * 60 в Python

    [Header("Look")]
    public float mouseSensitivity = 0.06f;
    public float minPitchDeg = -85f;
    public float maxPitchDeg = 85f;

    // ---- состояние (аналог Player в Python) ----
    Vector3 _dir;          // нормализованное направление от центра к игроку
    Vector3 _north;        // репер «севера» в касательной плоскости
    float _yaw;
    float _pitch;

    // ---- аналог planet.get_surface_radius_at для игрока ----
    float GetSurfaceRadiusAt(Vector3 dir)
    {
        if (planetGenerator != null && planetGenerator.IsReady)
            return planetGenerator.Data.GetSurfaceRadiusAt(dir, true);
        return planetRadius;
    }

    public Vector3 CurrentDir        => _dir;
    public Vector3 ViewForward       => GetViewForward();
    public Vector3 North => _north;          // репер «севера» из walker
    public Vector3 East  => Vector3.Cross(_dir, _north).normalized;
    public float   Yaw   => _yaw;
    public float   Pitch => _pitch;

    public Vector3 HorizontalForward
    {
        get
        {
            RefreshTangentBasis(out var f, out _, out _);
            return f;
        }
    }

    void Awake()
    {
        _dir = startDirection.normalized;
        // Инициализация _north: произвольный репер, спроецированный в касательную
        // плоскость. Тот же трюк с |x| < 0.9, что и в Python.
        Vector3 refVec = Mathf.Abs(_dir.x) < 0.9f ? Vector3.right : Vector3.forward;
        _north = Vector3.Cross(Vector3.Cross(_dir, refVec), _dir).normalized;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void Update()
    {
        // --- Мышь ---
        float dx = -Input.GetAxis("Mouse X");
        float dy = -Input.GetAxis("Mouse Y");
        _yaw   += dx * mouseSensitivity;
        _pitch -= dy * mouseSensitivity;
        _pitch = Mathf.Clamp(_pitch, minPitchDeg * Mathf.Deg2Rad, maxPitchDeg * Mathf.Deg2Rad);

        // --- Клавиатура ---
        float f = (Input.GetKey(KeyCode.W) ? 1f : 0f) - (Input.GetKey(KeyCode.S) ? 1f : 0f);
        float s = (Input.GetKey(KeyCode.A) ? 1f : 0f) - (Input.GetKey(KeyCode.D) ? 1f : 0f);
        if (f != 0f || s != 0f) Move(f, s, Time.deltaTime);

        // --- Высота глаз (аналог ALT_RATE в Python) ---
        if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
            eyeHeight += altitudeRate * Time.deltaTime;
        if (Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.LeftControl))
            eyeHeight -= altitudeRate * Time.deltaTime;
        eyeHeight = Mathf.Clamp(eyeHeight, 3f, planetRadius * 3f);

        ApplyTransform();
    }

    // ---- касательный базис, полностью как в Python ----
    void RefreshTangentBasis(out Vector3 fwd, out Vector3 right, out Vector3 east)
    {
        Vector3 up = _dir;

        // Пере-проекция _north на текущую касательную плоскость
        Vector3 n = _north - up * Vector3.Dot(_north, up);
        if (n.sqrMagnitude < 1e-12f)
        {
            // Вырождение в полюсе — фолбэк
            Vector3 refVec = Mathf.Abs(up.x) < 0.9f ? Vector3.right : Vector3.forward;
            n = Vector3.Cross(Vector3.Cross(up, refVec), up).normalized;
        }
        else
        {
            n.Normalize();
        }
        _north = n;

        east = Vector3.Cross(n, up);   // та же конвенция, что в Python
        float cy = Mathf.Cos(_yaw), sy = Mathf.Sin(_yaw);
        fwd   = n * cy + east * sy;
        right = east * cy - n * sy;
    }

    void Move(float forward, float strafe, float dt)
    {
        RefreshTangentBasis(out Vector3 fwd, out Vector3 right, out _);
        Vector3 mv = fwd * forward + right * strafe;
        if (mv.sqrMagnitude < 1e-8f) return;
        mv.Normalize();

        // Угловой шаг по сфере
        float r  = GetSurfaceRadiusAt(_dir);
        float st = walkSpeed * dt / r;
        float cp = Mathf.Cos(st), sp = Mathf.Sin(st);

        Vector3 newDir = _dir * cp + mv * sp;
        _dir = newDir.normalized;

        // Пере-проекция _north на новую касательную плоскость
        RefreshTangentBasis(out _, out _, out _);
    }

    Vector3 GetViewForward()
    {
        RefreshTangentBasis(out Vector3 fwd, out _, out _);
        Vector3 up = _dir;
        float cp = Mathf.Cos(_pitch), sp = Mathf.Sin(_pitch);
        return (fwd * cp + up * sp).normalized;
    }

    Vector3 GetLocalPosition()
    {
        float r = GetSurfaceRadiusAt(_dir) + eyeHeight;
        return planetCenter + _dir * r;
    }

    void ApplyTransform()
    {
        transform.position = GetLocalPosition();
        Vector3 viewFwd = GetViewForward();
        // Quaternion.LookRotation: +Z камеры → viewFwd, +Y → _dir (радиал)
        transform.rotation = Quaternion.LookRotation(viewFwd, _dir);
    }

    // ---- Гизмо, чтобы видеть, куда «смотрит» игрок в редакторе ----
    void OnDrawGizmosSelected()
    {
        if (!Application.isPlaying) return;
        Gizmos.color = Color.yellow;
        Gizmos.DrawRay(GetLocalPosition(), GetViewForward() * planetRadius * 0.1f);
        Gizmos.color = Color.green;
        Gizmos.DrawRay(GetLocalPosition(), _dir * planetRadius * 0.1f);
    }
}