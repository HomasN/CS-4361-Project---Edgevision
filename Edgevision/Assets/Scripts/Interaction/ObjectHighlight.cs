using UnityEngine;

namespace Edgevision
{
    /// <summary>
    /// Highlights the grabbable object under the crosshair with a white
    /// silhouette outline. The object's own colours are left untouched: the
    /// outline is an extra material (Edgevision/Outline shader) appended to the
    /// renderer while targeted and removed again afterwards.
    /// ObjectGrabber drives SetTarget().
    /// </summary>
    public class ObjectHighlight : MonoBehaviour
    {
        [Tooltip("Material using the Edgevision/Outline shader. If empty, one is created at runtime.")]
        [SerializeField] private Material outlineMaterial;
        [SerializeField] private Color outlineColor = Color.white;
        [Tooltip("Outline thickness in screen pixels.")]
        [SerializeField] private float outlineWidth = 4f;

        private static readonly int ColorId = Shader.PropertyToID("_OutlineColor");
        private static readonly int WidthId = Shader.PropertyToID("_OutlineWidth");
        private static readonly int CenterId = Shader.PropertyToID("_CenterOS");

        private Material runtimeMaterial;
        private Renderer current;
        private Material[] originalMaterials;

        private void Awake()
        {
            if (outlineMaterial != null)
            {
                runtimeMaterial = new Material(outlineMaterial);
            }
            else
            {
                Shader shader = Shader.Find("Edgevision/Outline");
                if (shader != null)
                    runtimeMaterial = new Material(shader);
                else
                    Debug.LogWarning("[ObjectHighlight] 'Edgevision/Outline' shader not found; no highlight will be drawn.", this);
            }

            if (runtimeMaterial != null)
            {
                runtimeMaterial.name = "Outline (runtime)";
                runtimeMaterial.SetColor(ColorId, outlineColor);
                runtimeMaterial.SetFloat(WidthId, outlineWidth);
            }
        }

        /// <summary>Set the renderer to outline, or null to clear.</summary>
        public void SetTarget(Renderer renderer)
        {
            if (renderer == current)
                return;

            ClearCurrent();
            current = renderer;

            if (current != null && runtimeMaterial != null)
            {
                // Push the outline out from the mesh's centre, not its pivot
                // (some models have the pivot on their bottom face).
                MeshFilter mf = current.GetComponent<MeshFilter>();
                Vector3 centre = mf != null && mf.sharedMesh != null ? mf.sharedMesh.bounds.center : Vector3.zero;
                runtimeMaterial.SetVector(CenterId, centre);

                originalMaterials = current.sharedMaterials;
                var withOutline = new Material[originalMaterials.Length + 1];
                originalMaterials.CopyTo(withOutline, 0);
                withOutline[withOutline.Length - 1] = runtimeMaterial;
                current.sharedMaterials = withOutline;
            }
        }

        private void ClearCurrent()
        {
            if (current != null && originalMaterials != null)
                current.sharedMaterials = originalMaterials;
            current = null;
            originalMaterials = null;
        }

        private void OnDisable() => ClearCurrent();

        private void OnDestroy()
        {
            if (runtimeMaterial != null)
                Destroy(runtimeMaterial);
        }
    }
}
