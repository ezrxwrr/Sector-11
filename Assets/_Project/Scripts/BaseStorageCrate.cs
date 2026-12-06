using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[RequireComponent(typeof(Collider))]
public class BaseStorageCrate : MonoBehaviour
{
    [SerializeField] private string playerTag = "Player";

    private static readonly Dictionary<MaterialType, int> crateStorage = new Dictionary<MaterialType, int>();
    private static bool initialized;

    private bool playerInRange;
    private bool isOpen;

    private void Awake()
    {
        GetComponent<Collider>().isTrigger = true;
        EnsureStorageInit();
    }

    private static void EnsureStorageInit()
    {
        if (initialized) return;
        foreach (MaterialType type in System.Enum.GetValues(typeof(MaterialType)))
        {
            crateStorage[type] = 0;
        }
        initialized = true;
    }

    private void Update()
    {
        if (playerInRange && ReadInteractPressed())
        {
            isOpen = !isOpen;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag(playerTag) || other.transform.root.CompareTag(playerTag))
            playerInRange = true;
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag(playerTag) || other.transform.root.CompareTag(playerTag))
        {
            playerInRange = false;
            isOpen = false;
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
        if (playerInRange && !isOpen)
        {
            GUIStyle promptStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            GUI.Box(new Rect((Screen.width - 360f) * 0.5f, Screen.height - 95f, 360f, 36f),
                "PRESS [F] / [E] TO OPEN BASE STORAGE", promptStyle);
        }

        if (!isOpen) return;

        EnsureStorageInit();
        GameInventory inv = GameInventory.EnsureExists();

        float width = 540f;
        float height = 400f;
        float x = (Screen.width - width) * 0.5f;
        float y = (Screen.height - height) * 0.5f;

        GUIStyle panelStyle = new GUIStyle(GUI.skin.box)
        {
            fontSize = 14,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.UpperCenter
        };
        GUI.Box(new Rect(x, y, width, height), "\nSAFE HOUSE STORAGE CRATE (STASH  ⇄  BASE CRATE)", panelStyle);

        if (GUI.Button(new Rect(x + width - 38, y + 10, 28, 26), "X"))
        {
            isOpen = false;
        }

        GUIStyle colHeader = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold };
        GUI.Label(new Rect(x + 20, y + 44, 200, 22), "ITEM NAME", colHeader);
        GUI.Label(new Rect(x + 225, y + 44, 65, 22), "STASH", colHeader);
        GUI.Label(new Rect(x + 290, y + 44, 65, 22), "CRATE", colHeader);
        GUI.Label(new Rect(x + 360, y + 44, 150, 22), "TRANSFER", colHeader);

        float rowY = y + 70f;
        foreach (MaterialType type in System.Enum.GetValues(typeof(MaterialType)))
        {
            int inStash = inv.GetStashCount(type);
            int inCrate = crateStorage[type];

            GUI.Label(new Rect(x + 20, rowY, 200, 26), ItemInfo.GetName(type));
            GUI.Label(new Rect(x + 225, rowY, 55, 26), inStash.ToString());
            GUI.Label(new Rect(x + 290, rowY, 55, 26), inCrate.ToString());

            if (GUI.Button(new Rect(x + 360, rowY, 74, 25), "STORE >"))
            {
                if (inv.TryTakeFromStash(type, 1))
                {
                    crateStorage[type] += 1;
                }
            }

            if (GUI.Button(new Rect(x + 440, rowY, 76, 25), "< TAKE"))
            {
                if (crateStorage[type] > 0)
                {
                    crateStorage[type] -= 1;
                    inv.AddStashItem(type, 1);
                }
            }

            rowY += 32f;
        }

        if (GUI.Button(new Rect(x + 180, y + height - 42, 180, 28), "STORE ALL ITEMS"))
        {
            foreach (MaterialType type in System.Enum.GetValues(typeof(MaterialType)))
            {
                int count = inv.GetStashCount(type);
                if (count > 0 && inv.TryTakeFromStash(type, count))
                {
                    crateStorage[type] += count;
                }
            }
        }
    }
}