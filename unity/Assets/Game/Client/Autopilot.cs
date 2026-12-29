using UnityEngine;

namespace NotMyBag.Client
{
    /// <summary>Walks a player around walls and furniture, through open doors. For checks and clips.</summary>
    public static class Autopilot
    {
        public static WalkInput Towards(Walker me, float x, float z, bool run = true)
        {
            var at = me.transform.position;
            var (nextX, nextZ) = Paths.Next(at.x, at.z, x, z);
            var way = new Vector3(nextX - at.x, 0f, nextZ - at.z);
            if (way.magnitude < 0.05f) return new WalkInput { Yaw = me.transform.eulerAngles.y };
            return new WalkInput { Yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, Move = Vector2.up, Run = run && way.magnitude > 0.3f };
        }
    }
}
