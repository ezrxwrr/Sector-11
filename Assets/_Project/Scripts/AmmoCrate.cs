using System.Reflection;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class AmmoCrate : MonoBehaviour
{
    [Header("Chest Interaction")]
    [SerializeField] private float interactRange = 2.2f;

    private SupplyCrateContent reward;
    private Transform playerTransform;
    private bool playerInTrigger;
    private bool isOpened;
    private bool isLooted;
    private string warningMsg = "";

    private void Awake()
    {
        bool hasTrigger = false;
        Collider[] cols = GetComponents<Collider>();
        for (int i = 0; i < cols.Length; i++)
        {
            if (cols[i].isTrigger)
            {
                hasTrigger = true;
                break;
            }
        }

        if (!hasTrigger)
        {
            SphereCollider trigger = gameObject.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = interactRange;
            trigger.center = new Vector3(0f, 0.5f, 0f);
        }
    }

    private void Start()
    {
        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null) playerTransform = playerObj.transform;

        int baseSeed = GameInventory.EnsureExists().GetSeedHash();
        int posSalt = Mathf.RoundToInt(transform.position.x * 73f) ^ Mathf.RoundToInt(transform.position.z * 137f);
        System.Random rng = new System.Random(baseSeed ^ posSalt);

        reward = RollChestLoot(rng);
    }

    private SupplyCrateContent RollChestLoot(System.Random rng)
    {
        // 40% chance for partial ammo (+15 to +40 rounds, never full refill), 60% build parts/armor/optics
        if (rng.NextDouble() < 0.40)
        {
            int rounds = rng.Next(15, 41);
            return SupplyCrateContent.CreateAmmo(rounds, $"Partial Ammo Supply (+{rounds} Rounds)");
        }

        SupplyCrateContent[] pool =
        {
            SupplyCrateContent.CreateMaterial(MaterialType.Charcoal, "Water Filtration Part (1/3)"),
            SupplyCrateContent.CreateMaterial(MaterialType.FilterCloth, "Water Filtration Part (2/3)"),
            SupplyCrateContent.CreateMaterial(MaterialType.WaterPipe, "Water Filtration Part (3/3)"),
            SupplyCrateContent.CreateMaterial(MaterialType.Lamp, "Safe House Lamp Build Part"),
            SupplyCrateContent.CreateOptic("2x Tactical Optic", 1.25f, "Usable Optic (+25% Hit Accuracy)"),
            SupplyCrateContent.CreateOptic("4x ACOG Scope", 1.50f, "Usable Optic (+50% Hit Accuracy)"),
            SupplyCrateContent.CreateHelmet(0.45f, "Usable Helmet (45% Headshot Save)"),
            SupplyCrateContent.CreateArmor(0.40f, "Usable Armor (-40% Body Damage)"),
            SupplyCrateContent.CreateMaterial(MaterialType.Wiring, "Electronics Build Material"),
            SupplyCrateContent.CreateMaterial(MaterialType.Compressor, "Mechanical Build Part"),
            SupplyCrateContent.CreateMaterial(MaterialType.EngineParts, "Engine Build Component"),
            SupplyCrateContent.CreateMaterial(MaterialType.Fuel, "Generator Resource")
        };

        return pool[rng.Next(0, pool.Length)];
    }

    public static void AddPartialAmmoToPlayer(int roundsToAdd)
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
            {
                maxCap = Mathf.Max(1, (int)fields[i].GetValue(shooter));
            }
            else if (n.Contains("reserve") || (n.Contains("ammo") && !n.Contains("mag") && !n.Contains("clip") && !n.Contains("size")))
            {
                reserveField = fields[i];
            }
        }

        if (reserveField != null)
        {
            int current = (int)reserveField.GetValue(shooter);
            int updated = Mathf.Min(maxCap, current + roundsToAdd);
            reserveField.SetValue(shooter, updated);
        }
    }

    private bool IsPlayerNearChest()
    {
        if (playerInTrigger) return true;
        if (playerTransform == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) playerTransform = p.transform;
        }
        if (playerTransform == null) return false;

        Vector3 a = new Vector3(transform.position.x, 0f, transform.position.z);
        Vector3 b = new Vector3(playerTransform.position.x, 0f, playerTransform.position.z);
        return Vector3.Distance(a, b) <= interactRange;
    }

    private void Update()
    {
        if (isLooted || !IsPlayerNearChest()) return;

        if (ReadInteractPressed())
        {
            if (!isOpened) isOpened = true;
            else TakeChestReward();
        }
    }

    private void TakeChestReward()
    {
        GameInventory inv = GameInventory.EnsureExists();

        if (reward.category == SupplyCategory.Material)
        {
            if (!inv.TryAddRaidLoot(reward.materialType, 1))
            {
                warningMsg = $"BACKPACK FULL ({inv.GetBackpackTotal()}/{inv.BackpackCapacity})!";
                return;
            }
            Health.SetHitFeedback($"CHEST LOOT: {reward.itemName.ToUpper()}");
        }
        else if (reward.category == SupplyCategory.Optic)
        {
            inv.EquipScope(reward.itemName, reward.statValue);
            Health.SetHitFeedback($"EQUIPPED OPTIC: {reward.itemName.ToUpper()}");
        }
        else if (reward.category == SupplyCategory.Helmet)
        {
            inv.EquipHelmetGear(reward.statValue);
            Health.SetHitFeedback("EQUIPPED: BALLISTIC HELMET");
        }
        else if (reward.category == SupplyCategory.BodyArmor)
        {
            inv.EquipBodyArmorGear(reward.statValue);
            Health.SetHitFeedback("EQUIPPED: KEVLAR BODY ARMOR");
        }
        else if (reward.category == SupplyCategory.Ammo)
        {
            int rounds = Mathf.RoundToInt(reward.statValue);
            AddPartialAmmoToPlayer(rounds);
            Health.SetHitFeedback($"AMMO REFILLED: +{rounds} ROUNDS");
        }

        isLooted = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player") || other.transform.root.CompareTag("Player"))
        {
            playerInTrigger = true;
            warningMsg = "";
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player") || other.transform.root.CompareTag("Player"))
        {
            playerInTrigger = false;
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
        if (!IsPlayerNearChest()) return;

        float width = 320f;
        float height = isLooted ? 48f : (isOpened ? 98f : 64f);
        float x = (Screen.width - width) * 0.5f;
        float y = Screen.height - height - 45f;

        GUIStyle boxStyle = new GUIStyle(GUI.skin.box)
        {
            fontSize = 12,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.UpperCenter
        };

        if (isLooted)
        {
            GUI.Box(new Rect(x, y, width, height), "\nSUPPLY CHEST [EMPTY]", boxStyle);
            return;
        }

        if (!isOpened)
        {
            GUI.Box(new Rect(x, y, width, height), "\nMILITARY SUPPLY CHEST", boxStyle);
            if (GUI.Button(new Rect(x + 65f, y + 30f, 190f, 25f), "OPEN CHEST [F / E]"))
            {
                isOpened = true;
            }
        }
        else
        {
            GUI.Box(new Rect(x, y, width, height), $"\nCHEST CONTAINS: {reward.itemName.ToUpper()}", boxStyle);

            GUIStyle descStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                alignment = TextAnchor.MiddleCenter
            };
            string statusLine = string.IsNullOrEmpty(warningMsg) ? reward.description : warningMsg;
            GUI.Label(new Rect(x + 10f, y + 30f, width - 20f, 22f), statusLine, descStyle);

            string btnLabel = (reward.category == SupplyCategory.Material || reward.category == SupplyCategory.Ammo)
                ? "TAKE ITEM [F / E]"
                : "EQUIP GEAR [F / E]";
            if (GUI.Button(new Rect(x + 65f, y + 58f, 190f, 26f), btnLabel))
            {
                TakeChestReward();
            }
        }
    }
}