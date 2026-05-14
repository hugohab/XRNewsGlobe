using UnityEngine;
using WPM;

namespace XRNewsGlobe.Util
{
    /// <summary>
    /// Shared helpers for converting between lat/lon and world-space positions on the
    /// WPMapGlobeEditionLite globe, and for resolving a country from a 3D position.
    ///
    /// The WPMapGlobeEditionLite globe lives on a unit sphere in its local space, so
    /// <see cref="Country.center"/> is a unit-length Vector3 pointing from the globe's
    /// origin to the country's centroid. The world-space position therefore depends on
    /// the globe GameObject's scale (the visual radius is roughly 0.5 in world units
    /// for the default prefab).
    /// </summary>
    public static class GlobeGeoUtils
    {
        /// <summary>Default local-space radius of the WPM globe sphere (unit sphere).</summary>
        public const float DefaultLocalRadius = 0.5f;

        /// <summary>
        /// Converts a lat/lon (degrees) to a point on the sphere surface in the globe's
        /// local space. The returned vector has magnitude = <paramref name="radius"/>.
        /// </summary>
        public static Vector3 LatLonToLocal(float latDeg, float lonDeg, float radius = DefaultLocalRadius)
        {
            float lat = latDeg * Mathf.Deg2Rad;
            float lon = lonDeg * Mathf.Deg2Rad;
            return new Vector3(
                radius * Mathf.Cos(lat) * Mathf.Sin(lon),
                radius * Mathf.Sin(lat),
                radius * Mathf.Cos(lat) * Mathf.Cos(lon)
            );
        }

        /// <summary>
        /// Converts a lat/lon (degrees) to a world-space point on the globe surface.
        /// The audio source / highlight marker should be parented to the globe so it
        /// inherits the globe's rotation, but if you need the absolute world position
        /// (e.g. for a one-shot raycast or gizmo) this is the helper.
        /// </summary>
        public static Vector3 LatLonToWorld(float latDeg, float lonDeg, Transform globeTransform, float radius = DefaultLocalRadius)
        {
            Vector3 local = LatLonToLocal(latDeg, lonDeg, radius);
            return globeTransform != null ? globeTransform.TransformPoint(local) : local;
        }

        /// <summary>
        /// Converts a WPM <see cref="Country.center"/> (unit-sphere direction in local
        /// space) into a world-space point on the visual sphere surface.
        /// </summary>
        public static Vector3 CountryCenterToWorld(Vector3 sphereCenter, Transform globeTransform, float radius = DefaultLocalRadius)
        {
            Vector3 local = sphereCenter.normalized * radius;
            return globeTransform != null ? globeTransform.TransformPoint(local) : local;
        }

        /// <summary>
        /// Converts a point in the globe's local space to lat/lon (degrees).
        /// </summary>
        public static void LocalToLatLon(Vector3 localPoint, out float latDeg, out float lonDeg)
        {
            Vector3 n = localPoint.sqrMagnitude > 1e-8f ? localPoint.normalized : Vector3.forward;
            latDeg = Mathf.Asin(Mathf.Clamp(n.y, -1f, 1f)) * Mathf.Rad2Deg;
            lonDeg = Mathf.Atan2(n.x, n.z) * Mathf.Rad2Deg;
        }

        /// <summary>
        /// Converts a world-space point to lat/lon on the globe, taking the globe's
        /// transform into account.
        /// </summary>
        public static void WorldToLatLon(Vector3 worldPoint, Transform globeTransform, out float latDeg, out float lonDeg)
        {
            Vector3 local = globeTransform != null ? globeTransform.InverseTransformPoint(worldPoint) : worldPoint;
            LocalToLatLon(local, out latDeg, out lonDeg);
        }

        /// <summary>
        /// Finds the index of the country whose centroid is closest to the given lat/lon.
        /// Returns -1 if there are no countries. Uses great-circle (angular) distance via
        /// the dot product of the unit-sphere direction vectors — cheaper and avoids the
        /// 180°/-180° longitude wrap-around bug that a naive Euclidean distance has.
        /// </summary>
        public static int FindNearestCountry(WorldMapGlobe globe, float latDeg, float lonDeg)
        {
            if (globe == null || globe.countries == null || globe.countries.Length == 0)
                return -1;

            Vector3 target = LatLonToLocal(latDeg, lonDeg, 1f);
            int bestIdx = -1;
            float bestDot = -2f;
            for (int i = 0; i < globe.countries.Length; i++)
            {
                Country c = globe.countries[i];
                if (c == null) continue;
                Vector3 center = c.center;
                if (center.sqrMagnitude < 1e-8f) continue;
                float dot = Vector3.Dot(target, center.normalized);
                if (dot > bestDot)
                {
                    bestDot = dot;
                    bestIdx = i;
                }
            }
            return bestIdx;
        }

        /// <summary>
        /// Convenience: find the nearest country to a point in the globe's local space.
        /// </summary>
        public static int FindNearestCountry(WorldMapGlobe globe, Vector3 localPoint)
        {
            LocalToLatLon(localPoint, out float lat, out float lon);
            return FindNearestCountry(globe, lat, lon);
        }
    }
}
