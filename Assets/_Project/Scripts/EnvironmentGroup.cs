using UnityEngine;

[ExecuteAlways]
public class EnvironmentGroup : MonoBehaviour
{
    private void Awake() => ApplyCollidersToChildren();
    private void OnTransformChildrenChanged() => ApplyCollidersToChildren();

    [ContextMenu("Force Refresh Colliders")]
    public void ApplyCollidersToChildren()
    {
        for (int i = 0; i < transform.childCount; i++)
        {
            Transform child = transform.GetChild(i);

            // Lewati jika objek atau child-nya sudah punya Collider bawaan
            if (child.GetComponentInChildren<Collider>(true) != null) continue;

            Renderer[] renderers = child.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) continue;

            // Hitung bounding box akurat dengan mereset rotasi sementara
            Quaternion originalRot = child.rotation;
            child.rotation = Quaternion.identity;

            Bounds combinedBounds = renderers[0].bounds;
            for (int r = 1; r < renderers.Length; r++)
            {
                combinedBounds.Encapsulate(renderers[r].bounds);
            }

            BoxCollider box = child.gameObject.AddComponent<BoxCollider>();
            box.center = child.InverseTransformPoint(combinedBounds.center);

            Vector3 scale = child.lossyScale;
            box.size = new Vector3(
                combinedBounds.size.x / (Mathf.Approximately(scale.x, 0f) ? 1f : scale.x),
                combinedBounds.size.y / (Mathf.Approximately(scale.y, 0f) ? 1f : scale.y),
                combinedBounds.size.z / (Mathf.Approximately(scale.z, 0f) ? 1f : scale.z)
            );

            child.rotation = originalRot;
        }
    }
}