using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class RaidSeedDirector : MonoBehaviour
{
    [Header("Ammo Randomization")]
    [SerializeField] private bool spawnExtraAmmoCrate = true;

    [Header("Optional Parent Folders (Boleh Kosong)")]
    [SerializeField] private Transform extractionsParent;
    [SerializeField] private Transform barricadesParent;

    private string activeSeed = "";
    private string activeExtractName = "ACTIVE ZONE";
    private readonly List<Vector3> usedPositions = new List<Vector3>();

    private void Start()
    {
        SpawnAllSeededObjects(useCurrentInventorySeed: true);
    }

    [ContextMenu("Preview Spawn All Placeholder Cubes Now")]
    public void PreviewSpawnInEditor()
    {
        SpawnAllSeededObjects(useCurrentInventorySeed: false);
    }

    private void SpawnAllSeededObjects(bool useCurrentInventorySeed)
    {
        usedPositions.Clear();

        // Bersihkan bekas preview jika ada
        Transform oldContainer = transform.Find("Spawned_SupplyBoxes");
        if (oldContainer != null)
        {
            if (Application.isPlaying) Destroy(oldContainer.gameObject);
            else DestroyImmediate(oldContainer.gameObject);
        }

        GameObject containerObj = new GameObject("Spawned_SupplyBoxes");
        containerObj.transform.SetParent(transform, false);

        // Pastikan semua bangunan di Environment_Group punya collider agar kotak tidak masuk ke dalam objek
        EnvironmentGroup envGroup = FindFirstObjectByType<EnvironmentGroup>();
        if (envGroup != null)
        {
            envGroup.ApplyCollidersToChildren();
        }

        int seedHash = 11042;
        if (useCurrentInventorySeed && Application.isPlaying)
        {
            GameInventory inv = GameInventory.EnsureExists();
            activeSeed = inv.CurrentSeed;
            seedHash = inv.GetSeedHash();
        }
        else
        {
            activeSeed = "SEC11-PREVIEW";
            seedHash = UnityEngine.Random.Range(1000, 99999);
        }

        System.Random rng = new System.Random(seedHash);
        Bounds arenaBounds = ComputePlayableBounds();
        Transform player = GameObject.FindGameObjectWithTag("Player")?.transform;

        // 1. Acak Extraction Zone jika ada beberapa child di extractionsParent
        if (extractionsParent != null && extractionsParent.childCount > 0)
        {
            int chosen = rng.Next(0, extractionsParent.childCount);
            for (int i = 0; i < extractionsParent.childCount; i++)
            {
                GameObject zone = extractionsParent.GetChild(i).gameObject;
                bool active = (i == chosen);
                zone.SetActive(active);
                if (active) activeExtractName = zone.name.ToUpper();
            }
        }
        else
        {
            ExtractionZone existingExtract = FindFirstObjectByType<ExtractionZone>();
            if (existingExtract != null) activeExtractName = existingExtract.gameObject.name.ToUpper();
        }

        // 2. Acak Barikade jika ada
        if (barricadesParent != null)
        {
            for (int i = 0; i < barricadesParent.childCount; i++)
            {
                barricadesParent.GetChild(i).gameObject.SetActive(rng.NextDouble() > 0.45);
            }
        }

        // 3. Randomize Spawn AmmoCrate di ruang kosong Y = 0
        if (Application.isPlaying)
        {
            AmmoCrate existingAmmo = FindFirstObjectByType<AmmoCrate>();
            if (existingAmmo != null)
            {
                Collider[] ammoCols = existingAmmo.GetComponentsInChildren<Collider>();
                for (int i = 0; i < ammoCols.Length; i++) ammoCols[i].enabled = false;

                if (TryFindEmptyFloorSpot(rng, arenaBounds, player, 1.1f, 4.0f, out Vector3 ammoPos))
                {
                    existingAmmo.transform.position = new Vector3(ammoPos.x, 0f, ammoPos.z);
                    usedPositions.Add(ammoPos);
                }

                for (int i = 0; i < ammoCols.Length; i++) ammoCols[i].enabled = true;

                if (spawnExtraAmmoCrate && TryFindEmptyFloorSpot(rng, arenaBounds, player, 1.1f, 6.0f, out Vector3 extraAmmoPos))
                {
                    GameObject clone = Instantiate(existingAmmo.gameObject, new Vector3(extraAmmoPos.x, 0f, extraAmmoPos.z), existingAmmo.transform.rotation, containerObj.transform);
                    clone.name = "AmmoCrate_Seeded";
                    usedPositions.Add(extraAmmoPos);
                }
            }
        }

        // 4. Sebar 12 Cube 3D Placeholder (Water Filter, Lampu, Optic, Helmet, Armor, Materials) di ruang kosong Y = 0
        List<SupplyCrateContent> lootPool = BuildCompleteLootPool(rng);
        for (int i = 0; i < lootPool.Count; i++)
        {
            if (TryFindEmptyFloorSpot(rng, arenaBounds, player, 0.95f, 3.0f, out Vector3 spawnPos))
            {
                usedPositions.Add(spawnPos);
                float randomYaw = (float)(rng.NextDouble() * 360.0);
                CreateSupplyCrateCube(containerObj.transform, spawnPos, randomYaw, lootPool[i], i + 1);
            }
        }
    }

    private List<SupplyCrateContent> BuildCompleteLootPool(System.Random rng)
    {
        List<SupplyCrateContent> pool = new List<SupplyCrateContent>
        {
            // 3 Part Water Filtration
            SupplyCrateContent.CreateMaterial(MaterialType.Charcoal, "Water Filtration Part (1/3)"),
            SupplyCrateContent.CreateMaterial(MaterialType.FilterCloth, "Water Filtration Part (2/3)"),
            SupplyCrateContent.CreateMaterial(MaterialType.WaterPipe, "Water Filtration Part (3/3)"),

            // 1 Part Build Lampu Safe House
            SupplyCrateContent.CreateMaterial(MaterialType.Lamp, "Safe House Lamp Build Part"),

            // 4 Gear Tempur Langsung Pakai (Optic, Helmet, Body Armor)
            SupplyCrateContent.CreateOptic("2x Tactical Optic", 1.25f, "Usable Optic (+25% Hit Accuracy)"),
            SupplyCrateContent.CreateOptic("4x ACOG Scope", 1.50f, "Usable Optic (+50% Hit Accuracy)"),
            SupplyCrateContent.CreateHelmet(0.45f, "Usable Helmet (45% Headshot Save)"),
            SupplyCrateContent.CreateArmor(0.40f, "Usable Armor (-40% Body Damage)"),

            // 4 Material Tambahan
            SupplyCrateContent.CreateMaterial(MaterialType.Wiring, "Electronics Material"),
            SupplyCrateContent.CreateMaterial(MaterialType.Compressor, "Mechanical Part"),
            SupplyCrateContent.CreateMaterial(MaterialType.EngineParts, "Engine Component"),
            SupplyCrateContent.CreateMaterial(MaterialType.Fuel, "Generator Fuel")
        };

        // Acak urutan posisi berdasarkan Seed
        for (int i = pool.Count - 1; i > 0; i--)
        {
            int j = rng.Next(0, i + 1);
            (pool[i], pool[j]) = (pool[j], pool[i]);
        }

        return pool;
    }

    private Bounds ComputePlayableBounds()
    {
        float minX = -22f, maxX = 22f, minZ = -22f, maxZ = 22f;
        bool foundX = false, foundZ = false;

        Collider[] allCols = FindObjectsByType<Collider>(FindObjectsSortMode.None);
        for (int i = 0; i < allCols.Length; i++)
        {
            Collider c = allCols[i];
            if (!c.gameObject.name.ToLower().Contains("boundary")) continue;

            Bounds b = c.bounds;
            if (b.size.x > b.size.z)
            {
                if (b.center.z > 0f) { maxZ = Mathf.Min(maxZ, b.min.z - 2.0f); foundZ = true; }
                else { minZ = Mathf.Max(minZ, b.max.z + 2.0f); foundZ = true; }
            }
            else
            {
                if (b.center.x > 0f) { maxX = Mathf.Min(maxX, b.min.x - 2.0f); foundX = true; }
                else { minX = Mathf.Max(minX, b.max.x + 2.0f); foundX = true; }
            }
        }

        if (!foundX || !foundZ)
        {
            GameObject ground = GameObject.Find("Ground");
            if (ground != null && ground.TryGetComponent<Renderer>(out Renderer rend))
            {
                Bounds gb = rend.bounds;
                minX = Mathf.Max(-26f, gb.min.x + 2.5f);
                maxX = Mathf.Min(26f, gb.max.x - 2.5f);
                minZ = Mathf.Max(-26f, gb.min.z + 2.5f);
                maxZ = Mathf.Min(26f, gb.max.z - 2.5f);
            }
        }

        Bounds result = new Bounds();
        result.SetMinMax(new Vector3(minX, 0f, minZ), new Vector3(maxX, 0f, maxZ));
        return result;
    }

    private bool TryFindEmptyFloorSpot(System.Random rng, Bounds bounds, Transform player, float clearanceRadius, float minSpacing, out Vector3 result)
    {
        for (int attempt = 0; attempt < 200; attempt++)
        {
            float x = Mathf.Lerp(bounds.min.x, bounds.max.x, (float)rng.NextDouble());
            float z = Mathf.Lerp(bounds.min.z, bounds.max.z, (float)rng.NextDouble());
            Vector3 candidate = new Vector3(x, 0f, z);

            if (player != null && Vector3.Distance(candidate, new Vector3(player.position.x, 0f, player.position.z)) < 4.5f)
                continue;

            bool tooClose = false;
            for (int i = 0; i < usedPositions.Count; i++)
            {
                if (Vector3.Distance(candidate, usedPositions[i]) < minSpacing)
                {
                    tooClose = true;
                    break;
                }
            }
            if (tooClose) continue;

            // Cek ruang kosong di atas lantai Y = 0 agar tidak masuk ke dalam gedung/mobil/tembok
            Vector3 solidCheckCenter = new Vector3(x, clearanceRadius + 0.25f, z);
            Collider[] solidHits = Physics.OverlapSphere(solidCheckCenter, clearanceRadius, ~0, QueryTriggerInteraction.Ignore);
            bool blockedByObject = false;
            for (int s = 0; s < solidHits.Length; s++)
            {
                string hitName = solidHits[s].gameObject.name.ToLower();
                if (hitName.Contains("ground") || hitName.Contains("road")) continue;
                blockedByObject = true;
                break;
            }
            if (blockedByObject) continue;

            // Pastikan tidak menumpuk di atas ExtractionZone atau trigger lain
            Collider[] triggerHits = Physics.OverlapSphere(new Vector3(x, 0.5f, z), 1.4f, ~0, QueryTriggerInteraction.Collide);
            bool hitsTrigger = false;
            for (int t = 0; t < triggerHits.Length; t++)
            {
                if (triggerHits[t].isTrigger)
                {
                    hitsTrigger = true;
                    break;
                }
            }
            if (hitsTrigger) continue;

            result = candidate;
            return true;
        }

        result = Vector3.zero;
        return false;
    }

    private void CreateSupplyCrateCube(Transform parent, Vector3 pos, float yaw, SupplyCrateContent content, int index)
    {
        GameObject root = new GameObject($"SupplyCube_{index:00}_{content.itemName.Replace(" ", "")}");
        root.transform.SetParent(parent, false);
        root.transform.position = new Vector3(pos.x, 0f, pos.z);
        root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

        SphereCollider trigger = root.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.radius = 1.65f;
        trigger.center = new Vector3(0f, 0.35f, 0f);

        // Cube 3D Utama (duduk pas di Y = 0)
        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
        body.name = "PlaceholderCube";
        body.transform.SetParent(root.transform, false);
        body.transform.localPosition = new Vector3(0f, 0.20f, 0f);
        body.transform.localScale = new Vector3(0.55f, 0.40f, 0.45f);
        if (Application.isPlaying) Destroy(body.GetComponent<Collider>());
        else DestroyImmediate(body.GetComponent<Collider>());
        SetObjectColor(body, new Color(0.22f, 0.28f, 0.24f));

        // Strip indikator kuning di atas Cube agar terlihat jelas di malam hari
        GameObject stripe = GameObject.CreatePrimitive(PrimitiveType.Cube);
        stripe.name = "IndicatorStrip";
        stripe.transform.SetParent(root.transform, false);
        stripe.transform.localPosition = new Vector3(0f, 0.41f, 0f);
        stripe.transform.localScale = new Vector3(0.46f, 0.04f, 0.10f);
        if (Application.isPlaying) Destroy(stripe.GetComponent<Collider>());
        else DestroyImmediate(stripe.GetComponent<Collider>());
        SetObjectColor(stripe, new Color(0.95f, 0.72f, 0.18f));

        InspectableSupplyCrate crate = root.AddComponent<InspectableSupplyCrate>();
        crate.Initialize(content, stripe);
    }

    private static void SetObjectColor(GameObject obj, Color col)
    {
        if (!obj.TryGetComponent<Renderer>(out Renderer r)) return;
        Material mat = Application.isPlaying ? r.material : new Material(r.sharedMaterial);
        mat.color = col;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
        if (!Application.isPlaying) r.sharedMaterial = mat;
    }

    private void OnGUI()
    {
        if (!Application.isPlaying) return;
        GUIStyle banner = new GUIStyle(GUI.skin.box)
        {
            fontSize = 13,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        GUI.Box(new Rect((Screen.width - 440f) * 0.5f, 10, 440f, 30f),
            $"SEED: {activeSeed}  |  EXTRACT: {activeExtractName}", banner);
    }
}

public enum SupplyCategory { Material, Optic, Helmet, BodyArmor }

public struct SupplyCrateContent
{
    public SupplyCategory category;
    public MaterialType materialType;
    public string itemName;
    public string description;
    public float statValue;

    public static SupplyCrateContent CreateMaterial(MaterialType mat, string desc)
    {
        return new SupplyCrateContent
        {
            category = SupplyCategory.Material,
            materialType = mat,
            itemName = ItemInfo.GetName(mat),
            description = $"{desc} (Value: Rp {ItemInfo.GetSellPrice(mat):N0})"
        };
    }

    public static SupplyCrateContent CreateOptic(string name, float mult, string desc)
    {
        return new SupplyCrateContent
        {
            category = SupplyCategory.Optic,
            itemName = name,
            description = desc,
            statValue = mult
        };
    }

    public static SupplyCrateContent CreateHelmet(float saveChance, string desc)
    {
        return new SupplyCrateContent
        {
            category = SupplyCategory.Helmet,
            itemName = "Ballistic Helmet",
            description = desc,
            statValue = saveChance
        };
    }

    public static SupplyCrateContent CreateArmor(float reduction, string desc)
    {
        return new SupplyCrateContent
        {
            category = SupplyCategory.BodyArmor,
            itemName = "Kevlar Body Armor",
            description = desc,
            statValue = reduction
        };
    }
}

public class InspectableSupplyCrate : MonoBehaviour
{
    private SupplyCrateContent content;
    private GameObject stripeIndicator;
    private bool playerInRange;
    private bool isInspected;
    private string warningMsg = "";

    public void Initialize(SupplyCrateContent crateContent, GameObject indicator)
    {
        content = crateContent;
        stripeIndicator = indicator;
    }

    private void Update()
    {
        if (!playerInRange) return;

        if (ReadInteractPressed())
        {
            if (!isInspected) InspectCrate();
            else PickUpItem();
        }
    }

    private void InspectCrate()
    {
        isInspected = true;
        if (stripeIndicator != null && stripeIndicator.TryGetComponent<Renderer>(out Renderer r))
        {
            Color revealedCol = content.category == SupplyCategory.Material
                ? new Color(0.25f, 0.85f, 0.45f)
                : new Color(0.25f, 0.75f, 1.0f);
            r.material.color = revealedCol;
            if (r.material.HasProperty("_BaseColor")) r.material.SetColor("_BaseColor", revealedCol);
        }
    }

    private void PickUpItem()
    {
        GameInventory inv = GameInventory.EnsureExists();

        if (content.category == SupplyCategory.Material)
        {
            if (!inv.TryAddRaidLoot(content.materialType, 1))
            {
                warningMsg = $"BACKPACK FULL ({inv.GetBackpackTotal()}/{inv.BackpackCapacity})!";
                return;
            }
            Health.SetHitFeedback($"PICKED UP: {content.itemName.ToUpper()}");
        }
        else if (content.category == SupplyCategory.Optic)
        {
            inv.EquipScope(content.itemName, content.statValue);
            Health.SetHitFeedback($"EQUIPPED OPTIC: {content.itemName.ToUpper()}");
        }
        else if (content.category == SupplyCategory.Helmet)
        {
            inv.EquipHelmetGear(content.statValue);
            Health.SetHitFeedback("EQUIPPED: BALLISTIC HELMET");
        }
        else if (content.category == SupplyCategory.BodyArmor)
        {
            inv.EquipBodyArmorGear(content.statValue);
            Health.SetHitFeedback("EQUIPPED: KEVLAR BODY ARMOR");
        }

        Destroy(gameObject);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player") || other.transform.root.CompareTag("Player"))
        {
            playerInRange = true;
            warningMsg = "";
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player") || other.transform.root.CompareTag("Player"))
        {
            playerInRange = false;
            warningMsg = "";
        }
    }

    private bool ReadInteractPressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && (Keyboard.current.fKey.wasPressedThisFrame || Keyboard.current.eKey.wasPressedThisFrame);
#else
        return Input.GetKeyDown(KeyCode.F) || Input.GetKeyDown(KeyCode.E);
#endif
    }

    private void OnGUI()
    {
        if (!playerInRange) return;

        float width = 380f;
        float height = isInspected ? 115f : 74f;
        float x = (Screen.width - width) * 0.5f;
        float y = Screen.height - height - 55f;

        GUIStyle boxStyle = new GUIStyle(GUI.skin.box)
        {
            fontSize = 13,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.UpperCenter
        };

        if (!isInspected)
        {
            GUI.Box(new Rect(x, y, width, height), "\nUNIDENTIFIED SUPPLY CUBE", boxStyle);
            if (GUI.Button(new Rect(x + 85f, y + 36f, 210f, 28f), "INSPECT CUBE [F / E]"))
            {
                InspectCrate();
            }
        }
        else
        {
            GUI.Box(new Rect(x, y, width, height), $"\nFOUND: {content.itemName.ToUpper()}", boxStyle);

            GUIStyle descStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                alignment = TextAnchor.MiddleCenter
            };
            string statusLine = string.IsNullOrEmpty(warningMsg) ? content.description : warningMsg;
            GUI.Label(new Rect(x + 12f, y + 36f, width - 24f, 24f), statusLine, descStyle);

            string btnLabel = content.category == SupplyCategory.Material ? "PICK UP ITEM [F / E]" : "EQUIP GEAR [F / E]";
            if (GUI.Button(new Rect(x + 85f, y + 68f, 210f, 30f), btnLabel))
            {
                PickUpItem();
            }
        }
    }
}