using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class RaidSeedDirector : MonoBehaviour
{
    [Header("Spawn Counts")]
    [SerializeField] private int extraAmmoChestsToSpawn = 5; // Total 6 chests (1 existing + 5 clones)
    [SerializeField] private int totalSupplyCubes = 20;

    [Header("Optional Parent Folders (Leave Empty If Unused)")]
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

        Transform oldContainer = transform.Find("Spawned_SupplyBoxes");
        if (oldContainer != null)
        {
            if (Application.isPlaying) Destroy(oldContainer.gameObject);
            else DestroyImmediate(oldContainer.gameObject);
        }

        GameObject containerObj = new GameObject("Spawned_SupplyBoxes");
        containerObj.transform.SetParent(transform, false);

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

        // 1. Randomize Extraction Zone if multiple exist under extractionsParent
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

        // 2. Randomize Barricades if assigned
        if (barricadesParent != null)
        {
            for (int i = 0; i < barricadesParent.childCount; i++)
            {
                barricadesParent.GetChild(i).gameObject.SetActive(rng.NextDouble() > 0.45);
            }
        }

        // 3. Randomize & Spawn Multiple Supply Chests (AmmoCrate)
        int chestCount = 0;
        if (Application.isPlaying)
        {
            AmmoCrate existingAmmo = FindFirstObjectByType<AmmoCrate>();
            if (existingAmmo != null)
            {
                chestCount = 1;
                Collider[] ammoCols = existingAmmo.GetComponentsInChildren<Collider>();
                for (int i = 0; i < ammoCols.Length; i++) ammoCols[i].enabled = false;

                if (TryFindEmptyFloorSpot(rng, arenaBounds, player, 0.80f, 2.2f, out Vector3 ammoPos))
                {
                    existingAmmo.transform.position = ammoPos;
                    usedPositions.Add(ammoPos);
                }

                for (int i = 0; i < ammoCols.Length; i++) ammoCols[i].enabled = true;

                for (int c = 0; c < extraAmmoChestsToSpawn; c++)
                {
                    if (TryFindEmptyFloorSpot(rng, arenaBounds, player, 0.80f, 2.2f, out Vector3 extraChestPos))
                    {
                        float yaw = (float)(rng.NextDouble() * 360.0);
                        GameObject clone = Instantiate(existingAmmo.gameObject, extraChestPos, Quaternion.Euler(0f, yaw, 0f), containerObj.transform);
                        clone.name = $"SupplyChest_Seeded_{c + 2:00}";
                        usedPositions.Add(extraChestPos);
                        chestCount++;
                    }
                }
            }
        }

        // 4. Spawn 20 Oversized 3D Supply Cubes on Open Ground/Roads
        List<SupplyCrateContent> lootPool = BuildCompleteLootPool(rng);
        int spawnedCrates = 0;
        for (int i = 0; i < lootPool.Count; i++)
        {
            if (TryFindEmptyFloorSpot(rng, arenaBounds, player, 0.75f, 1.65f, out Vector3 spawnPos))
            {
                usedPositions.Add(spawnPos);
                float randomYaw = (float)(rng.NextDouble() * 360.0);
                CreateSupplyCrateCube(containerObj.transform, spawnPos, randomYaw, lootPool[i], i + 1);
                spawnedCrates++;
            }
        }

        Debug.Log($"[RaidSeedDirector] Seed {activeSeed}: Spawned {spawnedCrates}/{totalSupplyCubes} Supply Cubes & {chestCount} Supply Chests.");
    }

    private List<SupplyCrateContent> BuildCompleteLootPool(System.Random rng)
    {
        List<SupplyCrateContent> pool = new List<SupplyCrateContent>
        {
            // SDG 11 Water Filtration & Safe House Lighting Parts
            SupplyCrateContent.CreateMaterial(MaterialType.Charcoal, "Water Filtration Part (1/3)"),
            SupplyCrateContent.CreateMaterial(MaterialType.FilterCloth, "Water Filtration Part (2/3)"),
            SupplyCrateContent.CreateMaterial(MaterialType.WaterPipe, "Water Filtration Part (3/3)"),
            SupplyCrateContent.CreateMaterial(MaterialType.Lamp, "Safe House Lamp Build Part"),

            // Usable Combat Gear
            SupplyCrateContent.CreateOptic("2x Tactical Optic", 1.25f, "Usable Optic (+25% Hit Accuracy)"),
            SupplyCrateContent.CreateOptic("4x ACOG Scope", 1.50f, "Usable Optic (+50% Hit Accuracy)"),
            SupplyCrateContent.CreateHelmet(0.45f, "Usable Helmet (45% Headshot Save)"),
            SupplyCrateContent.CreateArmor(0.40f, "Usable Armor (-40% Body Damage)"),

            // Additional Materials
            SupplyCrateContent.CreateMaterial(MaterialType.Wiring, "Electronics Material"),
            SupplyCrateContent.CreateMaterial(MaterialType.Compressor, "Mechanical Part"),
            SupplyCrateContent.CreateMaterial(MaterialType.EngineParts, "Engine Component"),
            SupplyCrateContent.CreateMaterial(MaterialType.Fuel, "Generator Fuel")
        };

        while (pool.Count < totalSupplyCubes)
        {
            int pick = rng.Next(0, 7);
            if (pick == 0) pool.Add(SupplyCrateContent.CreateMaterial(MaterialType.Charcoal, "Water Filtration Part"));
            else if (pick == 1) pool.Add(SupplyCrateContent.CreateMaterial(MaterialType.FilterCloth, "Water Filtration Part"));
            else if (pick == 2) pool.Add(SupplyCrateContent.CreateMaterial(MaterialType.WaterPipe, "Water Filtration Part"));
            else if (pick == 3) pool.Add(SupplyCrateContent.CreateMaterial(MaterialType.Lamp, "Safe House Lamp Build Part"));
            else if (pick == 4) pool.Add(SupplyCrateContent.CreateArmor(0.40f, "Usable Armor (-40% Body Damage)"));
            else if (pick == 5) pool.Add(SupplyCrateContent.CreateHelmet(0.45f, "Usable Helmet (45% Headshot Save)"));
            else
            {
                int rounds = rng.Next(15, 36);
                pool.Add(SupplyCrateContent.CreateAmmo(rounds, $"Partial Magazine Top-Up (+{rounds} Rounds)"));
            }
        }

        for (int i = pool.Count - 1; i > 0; i--)
        {
            int j = rng.Next(0, i + 1);
            (pool[i], pool[j]) = (pool[j], pool[i]);
        }

        return pool;
    }

    private Bounds ComputePlayableBounds()
    {
        float minX = -20f, maxX = 20f, minZ = -20f, maxZ = 20f;
        bool foundX = false, foundZ = false;

        Collider[] allCols = FindObjectsByType<Collider>(FindObjectsSortMode.None);
        for (int i = 0; i < allCols.Length; i++)
        {
            Collider c = allCols[i];
            if (!c.gameObject.name.ToLower().Contains("boundary")) continue;

            Bounds b = c.bounds;
            if (b.size.x > b.size.z)
            {
                if (b.center.z > 0f) { maxZ = Mathf.Min(maxZ, b.min.z - 1.8f); foundZ = true; }
                else { minZ = Mathf.Max(minZ, b.max.z + 1.8f); foundZ = true; }
            }
            else
            {
                if (b.center.x > 0f) { maxX = Mathf.Min(maxX, b.min.x - 1.8f); foundX = true; }
                else { minX = Mathf.Max(minX, b.max.x + 1.8f); foundX = true; }
            }
        }

        if (!foundX || !foundZ)
        {
            GameObject ground = GameObject.Find("Ground");
            if (ground != null && ground.TryGetComponent<Renderer>(out Renderer rend))
            {
                Bounds gb = rend.bounds;
                minX = Mathf.Max(-24f, gb.min.x + 2.0f);
                maxX = Mathf.Min(24f, gb.max.x - 2.0f);
                minZ = Mathf.Max(-24f, gb.min.z + 2.0f);
                maxZ = Mathf.Min(24f, gb.max.z - 2.0f);
            }
        }

        Bounds result = new Bounds();
        result.SetMinMax(new Vector3(minX, 0f, minZ), new Vector3(maxX, 0f, maxZ));
        return result;
    }

    private bool TryFindEmptyFloorSpot(System.Random rng, Bounds bounds, Transform player, float clearanceRadius, float minSpacing, out Vector3 result)
    {
        for (int attempt = 0; attempt < 350; attempt++)
        {
            float activeSpacing = attempt > 200 ? minSpacing * 0.55f : minSpacing;
            float x = Mathf.Lerp(bounds.min.x, bounds.max.x, (float)rng.NextDouble());
            float z = Mathf.Lerp(bounds.min.z, bounds.max.z, (float)rng.NextDouble());
            float floorY = GetFloorSurfaceY(x, z);
            Vector3 candidate = new Vector3(x, floorY, z);

            if (player != null && Vector3.Distance(candidate, new Vector3(player.position.x, floorY, player.position.z)) < 3.2f)
                continue;

            bool tooClose = false;
            for (int i = 0; i < usedPositions.Count; i++)
            {
                if (Vector3.Distance(candidate, usedPositions[i]) < activeSpacing)
                {
                    tooClose = true;
                    break;
                }
            }
            if (tooClose) continue;

            Vector3 solidCheckCenter = new Vector3(x, floorY + clearanceRadius + 0.40f, z);
            Collider[] solidHits = Physics.OverlapSphere(solidCheckCenter, clearanceRadius, ~0, QueryTriggerInteraction.Ignore);
            bool blockedByObject = false;
            for (int s = 0; s < solidHits.Length; s++)
            {
                Collider col = solidHits[s];
                string hitName = col.gameObject.name.ToLower();
                if (hitName.Contains("ground") || hitName.Contains("road") || hitName.Contains("floor") ||
                    hitName.Contains("plane") || hitName.Contains("terrain") || hitName.Contains("sidewalk"))
                    continue;

                if (col.bounds.max.y <= floorY + 0.35f) continue;

                blockedByObject = true;
                break;
            }
            if (blockedByObject) continue;

            result = candidate;
            return true;
        }

        result = Vector3.zero;
        return false;
    }

    private float GetFloorSurfaceY(float x, float z)
    {
        if (Physics.Raycast(new Vector3(x, 12f, z), Vector3.down, out RaycastHit hit, 20f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.point.y >= -0.2f && hit.point.y <= 0.6f)
            {
                return hit.point.y;
            }
        }
        return 0f;
    }

    private void CreateSupplyCrateCube(Transform parent, Vector3 pos, float yaw, SupplyCrateContent content, int index)
    {
        GameObject root = new GameObject($"SupplyCube_{index:00}_{content.itemName.Replace(" ", "")}");
        root.transform.SetParent(parent, false);
        root.transform.position = pos;
        root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

        SphereCollider trigger = root.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.radius = 2.1f;
        trigger.center = new Vector3(0f, 0.5f, 0f);

        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
        body.name = "PlaceholderCube";
        body.transform.SetParent(root.transform, false);
        body.transform.localPosition = new Vector3(0f, 0.48f, 0f);
        body.transform.localScale = new Vector3(1.25f, 0.96f, 1.05f);
        if (Application.isPlaying) Destroy(body.GetComponent<Collider>());
        else DestroyImmediate(body.GetComponent<Collider>());
        SetObjectColor(body, new Color(0.26f, 0.34f, 0.28f));

        GameObject stripe = GameObject.CreatePrimitive(PrimitiveType.Cube);
        stripe.name = "IndicatorStrip";
        stripe.transform.SetParent(root.transform, false);
        stripe.transform.localPosition = new Vector3(0f, 0.99f, 0f);
        stripe.transform.localScale = new Vector3(1.10f, 0.08f, 0.28f);
        if (Application.isPlaying) Destroy(stripe.GetComponent<Collider>());
        else DestroyImmediate(stripe.GetComponent<Collider>());
        SetObjectColor(stripe, new Color(1.0f, 0.78f, 0.15f));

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
            fontSize = 12,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        GUI.Box(new Rect((Screen.width - 380f) * 0.5f, 10, 380f, 26f),
            $"SEED: {activeSeed}  |  EXTRACT: {activeExtractName}", banner);
    }
}

public enum SupplyCategory { Material, Optic, Helmet, BodyArmor, Ammo }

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

    public static SupplyCrateContent CreateAmmo(int rounds, string desc)
    {
        return new SupplyCrateContent
        {
            category = SupplyCategory.Ammo,
            itemName = $"Ammo Pack (+{rounds} Rounds)",
            description = desc,
            statValue = rounds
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
        else if (content.category == SupplyCategory.Ammo)
        {
            int rounds = Mathf.RoundToInt(content.statValue);
            GivePartialAmmo(rounds);
            Health.SetHitFeedback($"AMMO REFILLED: +{rounds} ROUNDS");
        }

        Destroy(gameObject);
    }

    private void GivePartialAmmo(int roundsToAdd)
    {
        PlayerShooter shooter = FindFirstObjectByType<PlayerShooter>();
        if (shooter == null) return;

        BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        System.Type type = shooter.GetType();

        MethodInfo addMethod = type.GetMethod("AddAmmo", flags, null, new[] { typeof(int) }, null);
        if (addMethod != null)
        {
            addMethod.Invoke(shooter, new object[] { roundsToAdd });
            return;
        }

        FieldInfo[] fields = type.GetFields(flags);
        FieldInfo reserveField = null;
        int maxCap = 999;

        for (int i = 0; i < fields.Length; i++)
        {
            if (fields[i].FieldType != typeof(int)) continue;
            string n = fields[i].Name.ToLower();
            if (n.Contains("max") && (n.Contains("reserve") || n.Contains("ammo")))
                maxCap = Mathf.Max(1, (int)fields[i].GetValue(shooter));
            else if (n.Contains("reserve") || (n.Contains("ammo") && !n.Contains("mag") && !n.Contains("clip") && !n.Contains("size")))
                reserveField = fields[i];
        }

        if (reserveField != null)
        {
            int current = (int)reserveField.GetValue(shooter);
            reserveField.SetValue(shooter, Mathf.Min(maxCap, current + roundsToAdd));
        }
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

        float width = 320f;
        float height = isInspected ? 98f : 64f;
        float x = (Screen.width - width) * 0.5f;
        float y = Screen.height - height - 45f;

        GUIStyle boxStyle = new GUIStyle(GUI.skin.box)
        {
            fontSize = 12,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.UpperCenter
        };

        if (!isInspected)
        {
            GUI.Box(new Rect(x, y, width, height), "\nUNIDENTIFIED SUPPLY CUBE", boxStyle);
            if (GUI.Button(new Rect(x + 65f, y + 30f, 190f, 25f), "INSPECT CUBE [F / E]"))
            {
                InspectCrate();
            }
        }
        else
        {
            GUI.Box(new Rect(x, y, width, height), $"\nFOUND: {content.itemName.ToUpper()}", boxStyle);

            GUIStyle descStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                alignment = TextAnchor.MiddleCenter
            };
            string statusLine = string.IsNullOrEmpty(warningMsg) ? content.description : warningMsg;
            GUI.Label(new Rect(x + 10f, y + 30f, width - 20f, 22f), statusLine, descStyle);

            string btnLabel = (content.category == SupplyCategory.Material || content.category == SupplyCategory.Ammo)
                ? "PICK UP ITEM [F / E]"
                : "EQUIP GEAR [F / E]";
            if (GUI.Button(new Rect(x + 65f, y + 58f, 190f, 26f), btnLabel))
            {
                PickUpItem();
            }
        }
    }
}
