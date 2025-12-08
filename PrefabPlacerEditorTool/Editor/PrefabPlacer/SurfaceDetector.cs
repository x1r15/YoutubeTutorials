using UnityEngine;
using UnityEditor;

namespace PrefabPlacer
{
    public static class SurfaceDetector
    {
        public static bool useCollidersOnly = false;
        public static LayerMask layerMask = ~(1 << 2);

        public struct SurfaceHit
        {
            public bool didHit;
            public Vector3 point;
            public Vector3 normal;
            public GameObject hitObject;
        }

        public static SurfaceHit DetectSurface(SceneView sceneView, Vector2 mousePosition)
        {
            var result = new SurfaceHit { didHit = false };

            Ray ray = HandleUtility.GUIPointToWorldRay(mousePosition);

            if (useCollidersOnly)
            {
                if (Physics.Raycast(ray, out RaycastHit hit, 1000f, layerMask))
                {
                    result.didHit = true;
                    result.point = hit.point;
                    result.normal = hit.normal;
                    result.hitObject = hit.collider.gameObject;
                }
            }
            else
            {
                object hitResult = HandleUtility.RaySnap(ray);
                if (hitResult != null && hitResult is RaycastHit meshHit)
                {
                    if ((layerMask.value & (1 << meshHit.collider.gameObject.layer)) != 0)
                    {
                        result.didHit = true;
                        result.point = meshHit.point;
                        result.normal = meshHit.normal;
                        result.hitObject = meshHit.collider.gameObject;
                    }
                }

                if (!result.didHit && Physics.Raycast(ray, out RaycastHit physicsHit, 1000f, layerMask))
                {
                    result.didHit = true;
                    result.point = physicsHit.point;
                    result.normal = physicsHit.normal;
                    result.hitObject = physicsHit.collider.gameObject;
                }
            }

            return result;
        }

        public static Quaternion GetSurfaceAlignedRotation(Vector3 surfaceNormal, float yawAngle = 0f)
        {
            Vector3 up = surfaceNormal;
            Vector3 forward;

            if (Mathf.Abs(Vector3.Dot(surfaceNormal, Vector3.up)) > 0.9f)
            {
                forward = Vector3.forward;
            }
            else
            {
                forward = Vector3.up - Vector3.Dot(Vector3.up, surfaceNormal) * surfaceNormal;
                if (forward.sqrMagnitude < 0.001f)
                    forward = Vector3.forward;
            }

            forward = forward.normalized;
            Quaternion baseRotation = Quaternion.LookRotation(forward, up);
            Quaternion yawRotation = Quaternion.AngleAxis(yawAngle, up);

            return yawRotation * baseRotation;
        }

        public static float CalculateYawFromDrag(Vector3 objectPosition, Vector3 surfaceNormal, Vector2 mousePosition, Camera sceneCamera)
        {
            Ray mouseRay = HandleUtility.GUIPointToWorldRay(mousePosition);
            Plane objectPlane = new Plane(surfaceNormal, objectPosition);

            if (objectPlane.Raycast(mouseRay, out float distance))
            {
                Vector3 mouseWorldPos = mouseRay.GetPoint(distance);
                Vector3 direction = mouseWorldPos - objectPosition;

                direction = direction - Vector3.Dot(direction, surfaceNormal) * surfaceNormal;

                if (direction.sqrMagnitude > 0.001f)
                {
                    direction.Normalize();

                    Vector3 referenceForward;
                    if (Mathf.Abs(Vector3.Dot(surfaceNormal, Vector3.up)) > 0.9f)
                    {
                        referenceForward = Vector3.forward;
                    }
                    else
                    {
                        referenceForward = Vector3.up - Vector3.Dot(Vector3.up, surfaceNormal) * surfaceNormal;
                        referenceForward.Normalize();
                    }

                    float angle = Vector3.SignedAngle(referenceForward, direction, surfaceNormal);
                    return angle;
                }
            }

            return 0f;
        }
    }
}
