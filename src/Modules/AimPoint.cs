using RoR2;
using UnityEngine;

namespace HandsomeJack.Modules
{
    internal static class AimPoint
    {
        /// <summary>The ground point under the crosshair, at most maxDistance away.</summary>
        public static Vector3 Ground(Ray ray, float maxDistance)
        {
            int mask = LayerIndex.world.mask;
            if (Physics.Raycast(ray, out var hit, maxDistance, mask, QueryTriggerInteraction.Ignore))
                return hit.point;

            var point = ray.GetPoint(maxDistance);
            if (Physics.Raycast(point + Vector3.up * 5f, Vector3.down, out hit, 200f, mask, QueryTriggerInteraction.Ignore))
                return hit.point;
            return point;
        }

        /// <summary>A random ground point in a ring around center.</summary>
        public static Vector3 Ring(Vector3 center, float minRadius, float maxRadius)
        {
            var dir = Random.insideUnitCircle.normalized;
            var offset = new Vector3(dir.x, 0f, dir.y) * Random.Range(minRadius, maxRadius);
            return SnapToGround(center + offset);
        }

        public static Vector3 SnapToGround(Vector3 point)
        {
            int mask = LayerIndex.world.mask;
            if (Physics.Raycast(point + Vector3.up * 10f, Vector3.down, out var hit, 60f, mask, QueryTriggerInteraction.Ignore))
                return hit.point;
            return point;
        }
    }
}
