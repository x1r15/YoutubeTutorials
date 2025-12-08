using System.Collections.Generic;
using UnityEngine;
using UnityEditor;

namespace PrefabPlacer
{
    public class PlacementPreview
    {
        private GameObject previewInstance;
        private GameObject sourcePrefab;
        private Material previewMaterial;
        private Material collisionMaterial;
        private Dictionary<Renderer, Material[]> originalMaterials = new Dictionary<Renderer, Material[]>();
        private float previewAlpha = 0.5f;
        private Vector3 lowestPointOffset;

        private List<Collider> previewColliders = new List<Collider>();
        private Bounds combinedColliderBounds;
        private bool hasColliders;
        private bool isColliding;
        private bool wasColliding = false;
        private Color normalPreviewColor = new Color(1f, 1f, 1f, 0.5f);
        private Color collisionPreviewColor = new Color(1f, 0.3f, 0.3f, 0.5f);

        public bool IsActive => previewInstance != null;
        public GameObject PreviewInstance => previewInstance;
        public bool IsColliding => isColliding;
        public bool CollisionDetectionEnabled { get; set; } = true;

        public PlacementPreview()
        {
            LoadPreviewMaterial();
        }

        private void LoadPreviewMaterial()
        {
            Shader previewShader = Shader.Find("Hidden/PrefabPlacer/PreviewTransparent");
            if (previewShader != null)
            {
                previewMaterial = new Material(previewShader);
                previewMaterial.SetFloat("_Alpha", previewAlpha);

                collisionMaterial = new Material(previewShader);
                collisionMaterial.SetFloat("_Alpha", previewAlpha);
                collisionMaterial.SetColor("_Color", collisionPreviewColor);
            }
            else
            {
                previewMaterial = new Material(Shader.Find("Transparent/Diffuse"));
                previewMaterial.color = normalPreviewColor;

                collisionMaterial = new Material(Shader.Find("Transparent/Diffuse"));
                collisionMaterial.color = collisionPreviewColor;
            }
        }

        public void CreatePreview(GameObject prefab)
        {
            DestroyPreview();

            if (prefab == null) return;

            sourcePrefab = prefab;
            previewInstance = Object.Instantiate(prefab);
            previewInstance.name = "[Preview] " + prefab.name;
            previewInstance.hideFlags = HideFlags.HideAndDontSave;

            GatherColliderInfo();
            DisableComponents(previewInstance);
            CalculateLowestPointOffset();
            ApplyPreviewMaterials();

            isColliding = false;
        }

        private void DisableComponents(GameObject obj)
        {
            foreach (var collider in obj.GetComponentsInChildren<Collider>())
                collider.enabled = false;

            foreach (var rb in obj.GetComponentsInChildren<Rigidbody>())
                Object.DestroyImmediate(rb);

            foreach (var audio in obj.GetComponentsInChildren<AudioSource>())
                audio.enabled = false;

            foreach (var ps in obj.GetComponentsInChildren<ParticleSystem>())
            {
                ps.Stop();
                ps.Clear();
            }

            foreach (var light in obj.GetComponentsInChildren<Light>())
                light.enabled = false;

            foreach (var mb in obj.GetComponentsInChildren<MonoBehaviour>())
                mb.enabled = false;
        }

        private void GatherColliderInfo()
        {
            previewColliders.Clear();
            hasColliders = false;

            if (previewInstance == null) return;

            var colliders = previewInstance.GetComponentsInChildren<Collider>();
            if (colliders.Length == 0) return;

            hasColliders = true;
            previewColliders.AddRange(colliders);

            previewInstance.transform.position = Vector3.zero;
            previewInstance.transform.rotation = Quaternion.identity;
            previewInstance.transform.localScale = Vector3.one;

            combinedColliderBounds = colliders[0].bounds;
            for (int i = 1; i < colliders.Length; i++)
                combinedColliderBounds.Encapsulate(colliders[i].bounds);
        }

        private void CheckBoundsOverlap(Vector3 targetPosition, Quaternion rotation, float scale)
        {
            if (!CollisionDetectionEnabled || !hasColliders || previewInstance == null)
            {
                isColliding = false;
                return;
            }

            Vector3 boundsCenter = targetPosition + rotation * (combinedColliderBounds.center * scale);
            Vector3 halfExtents = combinedColliderBounds.extents * scale * 0.95f;

            Collider[] overlaps = Physics.OverlapBox(
                boundsCenter,
                halfExtents,
                rotation,
                SurfaceDetector.layerMask,
                QueryTriggerInteraction.Ignore
            );

            foreach (var col in overlaps)
            {
                if (col.transform.IsChildOf(previewInstance.transform)) continue;

                isColliding = true;
                return;
            }

            isColliding = false;
        }

        private void CalculateLowestPointOffset()
        {
            if (previewInstance == null) return;

            Bounds combinedBounds = new Bounds(previewInstance.transform.position, Vector3.zero);
            bool hasBounds = false;

            foreach (var renderer in previewInstance.GetComponentsInChildren<Renderer>())
            {
                if (!hasBounds)
                {
                    combinedBounds = renderer.bounds;
                    hasBounds = true;
                }
                else
                {
                    combinedBounds.Encapsulate(renderer.bounds);
                }
            }

            if (hasBounds)
            {
                lowestPointOffset = previewInstance.transform.position - new Vector3(
                    previewInstance.transform.position.x,
                    combinedBounds.min.y,
                    previewInstance.transform.position.z
                );
            }
            else
            {
                lowestPointOffset = Vector3.zero;
            }
        }

        private void ApplyPreviewMaterials()
        {
            if (previewInstance == null || previewMaterial == null) return;

            originalMaterials.Clear();

            foreach (var renderer in previewInstance.GetComponentsInChildren<Renderer>())
            {
                originalMaterials[renderer] = renderer.sharedMaterials;

                Material[] transparentMats = new Material[renderer.sharedMaterials.Length];
                for (int i = 0; i < renderer.sharedMaterials.Length; i++)
                {
                    Material originalMat = renderer.sharedMaterials[i];
                    Material newMat = new Material(previewMaterial);

                    if (originalMat != null && originalMat.HasProperty("_MainTex"))
                        newMat.SetTexture("_MainTex", originalMat.GetTexture("_MainTex"));

                    if (originalMat != null && originalMat.HasProperty("_Color"))
                    {
                        Color origColor = originalMat.GetColor("_Color");
                        origColor.a = previewAlpha;
                        newMat.SetColor("_Color", origColor);
                    }

                    transparentMats[i] = newMat;
                }

                renderer.sharedMaterials = transparentMats;
            }
        }

        public void UpdateTransform(Vector3 surfacePoint, Quaternion rotation, float scale = 1f)
        {
            UpdateTransform(surfacePoint, rotation, scale, Vector3.up);
        }

        public void UpdateTransform(Vector3 surfacePoint, Quaternion rotation, float scale, Vector3 surfaceNormal)
        {
            if (previewInstance == null) return;

            Vector3 scaledOffset = lowestPointOffset * scale;
            Vector3 targetPosition = surfacePoint + rotation * scaledOffset;

            previewInstance.transform.localScale = Vector3.one * scale;
            previewInstance.transform.position = targetPosition;
            previewInstance.transform.rotation = rotation;

            CheckBoundsOverlap(targetPosition, rotation, scale);
            UpdateCollisionVisuals();
        }

        private void UpdateCollisionVisuals()
        {
            if (wasColliding == isColliding) return;
            wasColliding = isColliding;

            if (previewInstance == null) return;

            foreach (var renderer in previewInstance.GetComponentsInChildren<Renderer>())
            {
                Material[] mats = renderer.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] != null)
                    {
                        Color targetColor = isColliding ? collisionPreviewColor : normalPreviewColor;
                        mats[i].SetColor("_Color", targetColor);
                    }
                }
            }
        }

        public void SetVisible(bool visible)
        {
            if (previewInstance != null)
                previewInstance.SetActive(visible);
        }

        public void DestroyPreview()
        {
            if (previewInstance != null)
            {
                foreach (var renderer in previewInstance.GetComponentsInChildren<Renderer>())
                {
                    foreach (var mat in renderer.sharedMaterials)
                    {
                        if (mat != null)
                            Object.DestroyImmediate(mat);
                    }
                }

                Object.DestroyImmediate(previewInstance);
                previewInstance = null;
            }

            originalMaterials.Clear();
            sourcePrefab = null;
        }

        public GameObject GetSourcePrefab()
        {
            return sourcePrefab;
        }

        public (Vector3 position, Quaternion rotation, Vector3 scale) GetPlacementTransform()
        {
            if (previewInstance == null)
                return (Vector3.zero, Quaternion.identity, Vector3.one);

            return (previewInstance.transform.position, previewInstance.transform.rotation, previewInstance.transform.localScale);
        }

        public void SetAlpha(float alpha)
        {
            previewAlpha = Mathf.Clamp01(alpha);
            if (previewMaterial != null)
                previewMaterial.SetFloat("_Alpha", previewAlpha);

            if (previewInstance != null)
                ApplyPreviewMaterials();
        }
    }
}
