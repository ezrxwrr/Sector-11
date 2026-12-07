using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class FinalPolishDirector : MonoBehaviour
{
    [Header("UI Scale Adjustment for Sina's Canvas")]
    [SerializeField] private Vector2 targetReferenceResolution = new Vector2(3840f, 2160f);

    private AudioSource sfxSource;
    private AudioClip beepClip;
    private AudioClip buyClip;
    private int lastCurrency;
    private int lastTotalItems;

    private void Awake()
    {
        transform.SetParent(null);
        DontDestroyOnLoad(gameObject);

        sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.playOnAwake = false;
        beepClip = CreateTone(740f, 0.08f);
        buyClip = CreateTone(1040f, 0.11f);
    }

    private void Start()
    {
        GameInventory inv = GameInventory.EnsureExists();
        inv.GenerateRandomSeed();
        lastCurrency = inv.Currency;
        lastTotalItems = CountAllItems(inv);
        ShrinkOversizedCanvases();
    }

    private void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
    private void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ShrinkOversizedCanvases();
        if (scene.name == "_Base")
        {
            GameInventory.EnsureExists().GenerateRandomSeed();
        }
    }

    private void Update()
    {
        if (Time.frameCount % 30 == 0)
        {
            ShrinkOversizedCanvases();
        }

        GameInventory inv = GameInventory.Instance;
        if (inv != null)
        {
            if (inv.Currency != lastCurrency)
            {
                lastCurrency = inv.Currency;
                sfxSource?.PlayOneShot(buyClip, 0.45f);
            }

            int currentItems = CountAllItems(inv);
            if (currentItems > lastTotalItems)
            {
                sfxSource?.PlayOneShot(beepClip, 0.45f);
            }
            lastTotalItems = currentItems;
        }

        if (ReadReloadOrTogglePressed())
        {
            sfxSource?.PlayOneShot(beepClip, 0.25f);
        }
    }

    private void ShrinkOversizedCanvases()
    {
        CanvasScaler[] scalers = FindObjectsByType<CanvasScaler>(FindObjectsSortMode.None);
        for (int i = 0; i < scalers.Length; i++)
        {
            if (scalers[i].uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize &&
                scalers[i].referenceResolution.x < targetReferenceResolution.x - 10f)
            {
                scalers[i].referenceResolution = targetReferenceResolution;
            }
        }
    }

    private int CountAllItems(GameInventory inv)
    {
        int sum = 0;
        foreach (MaterialType t in System.Enum.GetValues(typeof(MaterialType)))
        {
            sum += inv.GetStashCount(t) + inv.GetBackpackCount(t);
        }
        return sum;
    }

    private bool ReadReloadOrTogglePressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && (Keyboard.current.rKey.wasPressedThisFrame || Keyboard.current.tKey.wasPressedThisFrame);
#else
        return Input.GetKeyDown(KeyCode.R) || Input.GetKeyDown(KeyCode.T);
#endif
    }

    private AudioClip CreateTone(float freq, float duration)
    {
        int sampleRate = 22050;
        int samples = Mathf.CeilToInt(sampleRate * duration);
        float[] data = new float[samples];
        for (int i = 0; i < samples; i++)
        {
            float t = (float)i / sampleRate;
            data[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * Mathf.Exp(-t * 25f) * 0.45f;
        }
        AudioClip clip = AudioClip.Create("SFX", samples, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }
}