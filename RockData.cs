using UnityEngine;

public class RockData
{
    public Vector3 dir;          // направление от центра планеты (единичный)
    public float radius;         // характерный радиус, м (в плане)
    public float height;         // высота, м
    public float sideTaper;      // 0..0.3
    public int   sides;          // 5..8
    public int   seed;
    public Vector3 pos;          // мировая позиция основания
    public Quaternion rot;       // ориентация (Y — по радиалу)
}