using UnityEngine;

[ExecuteAlways]
public class CollectiblesGroup : MonoBehaviour
{
    [SerializeField] private float pickupRadius = 1.2f;

    private void Awake() => SetupCollectibles();
    private void OnTransformChildrenChanged() => SetupCollectibles();

    [ContextMenu("Force Refresh Collectibles")]
    public void SetupCollectibles()
    {
        for (int i = 0; i < transform.childCount; i++)
        {
            Transform child = transform.GetChild(i);

            // Pastikan semua collider bawaan menjadi trigger agar player tidak tersangkut
            Collider[] existingCols = child.GetComponentsInChildren<Collider>(true);
            for (int c = 0; c < existingCols.Length; c++)
            {
                existingCols[c].isTrigger = true;
            }

            // Tambahkan SphereCollider trigger di root item agar mudah diambil
            SphereCollider triggerCol = child.GetComponent<SphereCollider>();
            if (triggerCol == null)
            {
                triggerCol = child.gameObject.AddComponent<SphereCollider>();
            }
            triggerCol.isTrigger = true;
            triggerCol.radius = pickupRadius;

            // Pasang LootPickup dan baca jenis material dari nama GameObject
            LootPickup pickup = child.GetComponent<LootPickup>();
            if (pickup == null)
            {
                pickup = child.gameObject.AddComponent<LootPickup>();
            }

            DetectMaterialFromName(child.name, out MaterialType detectedType, out string detectedLabel);
            pickup.Configure(detectedType, detectedLabel);
        }
    }

    private void DetectMaterialFromName(string objName, out MaterialType type, out string label)
    {
        string lower = objName.ToLower();

        if (lower.Contains("charcoal"))
        {
            type = MaterialType.Charcoal;
            label = "Activated Charcoal";
            return;
        }
        if (lower.Contains("cloth") || lower.Contains("filter"))
        {
            type = MaterialType.FilterCloth;
            label = "Micro-Filter Cloth";
            return;
        }
        if (lower.Contains("pipe"))
        {
            type = MaterialType.WaterPipe;
            label = "PVC Water Pipe";
            return;
        }
        if (lower.Contains("lamp"))
        {
            type = MaterialType.Lamp;
            label = "Industrial Work Lamp";
            return;
        }

        // Cocokkan otomatis dengan enum MaterialType lain (termasuk tambahan dari branch sina)
        foreach (MaterialType enumVal in System.Enum.GetValues(typeof(MaterialType)))
        {
            if (lower.Contains(enumVal.ToString().ToLower()))
            {
                type = enumVal;
                label = enumVal.ToString();
                return;
            }
        }

        type = MaterialType.Charcoal;
        label = objName;
    }
}