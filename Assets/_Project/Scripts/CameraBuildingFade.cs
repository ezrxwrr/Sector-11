using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class CameraBuildingFade : MonoBehaviour
{
    [Header("Target & Raycast Settings")]
    [SerializeField] private Transform playerTarget;
    [SerializeField] private float playerChestOffset = 1.0f;
    [SerializeField] private float castRadius = 0.45f;

    [Header("Transparency Settings (0.25 = 75% Transparent)")]
    [Range(0.05f, 0.30f)] [SerializeField] private float occludedAlpha = 0.25f;
    [SerializeField] private float fadeSpeed = 12f;

    private class FadedBuilding
    {
        public Renderer[] renderers;
        public Material[][] originalSharedMats;
        public Material[][] fadedMats;
        public float currentAlpha = 1f;
        public bool occludedThisFrame;
    }

    private readonly Dictionary<GameObject, FadedBuilding> trackedBuildings = new Dictionary<GameObject, FadedBuilding>();
    private readonly List<GameObject> completedKeys = new List<GameObject>();
    private Camera cam;

    private void Awake()
    {
        cam = GetComponent<Camera>();
        if (cam == null) cam = Camera.main;
    }

    private void Start()
    {
        if (playerTarget == null)
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null) playerTarget = playerObj.transform;
        }
    }

    private void LateUpdate()
    {
        if (cam == null || playerTarget == null) return;

        foreach (var pair in trackedBuildings)
        {
            pair.Value.occludedThisFrame = false;
        }

        Vector3 camPos = cam.transform.position;
        Vector3 targetPos = playerTarget.position + Vector3.up * playerChestOffset;
        Vector3 dir = targetPos - camPos;
        float dist = dir.magnitude;

        if (dist > 0.1f)
        {
            RaycastHit[] hits = Physics.SphereCastAll(camPos, castRadius, dir.normalized, dist, ~0, QueryTriggerInteraction.Ignore);

            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null) continue;

                // Hanya proses objek yang berada di dalam Environment_Group (Ground, Player, Enemy aman)
                EnvironmentGroup envGroup = col.GetComponentInParent<EnvironmentGroup>();
                if (envGroup == null) continue;

                GameObject buildingRoot = GetDirectChildOfGroup(col.transform, envGroup.transform);
                if (buildingRoot == null) continue;

                if (!trackedBuildings.TryGetValue(buildingRoot, out FadedBuilding state))
                {
                    state = CreateFadedState(buildingRoot);
                    if (state == null) continue;
                    trackedBuildings[buildingRoot] = state;
                }

                state.occludedThisFrame = true;
            }
        }

        completedKeys.Clear();

        foreach (var pair in trackedBuildings)
        {
            GameObject key = pair.Key;
            FadedBuilding state = pair.Value;

            if (key == null)
            {
                completedKeys.Add(key);
                continue;
            }

            float targetAlpha = state.occludedThisFrame ? occludedAlpha : 1f;
            state.currentAlpha = Mathf.MoveTowards(state.currentAlpha, targetAlpha, fadeSpeed * Time.deltaTime);

            if (!state.occludedThisFrame && state.currentAlpha >= 0.99f)
            {
                RestoreOriginalMaterials(state);
                completedKeys.Add(key);
            }
            else
            {
                ApplyAlpha(state, state.currentAlpha);
            }
        }

        for (int i = 0; i < completedKeys.Count; i++)
        {
            trackedBuildings.Remove(completedKeys[i]);
        }
    }

    private GameObject GetDirectChildOfGroup(Transform current, Transform groupRoot)
    {
        while (current != null && current.parent != groupRoot)
        {
            current = current.parent;
        }
        return current != null ? current.gameObject : null;
    }

    private FadedBuilding CreateFadedState(GameObject root)
    {
        Renderer[] rends = root.GetComponentsInChildren<Renderer>(true);
        if (rends == null || rends.Length == 0) return null;

        FadedBuilding state = new FadedBuilding
        {
            renderers = rends,
            originalSharedMats = new Material[rends.Length][],
            fadedMats = new Material[rends.Length][],
            currentAlpha = 1f,
            occludedThisFrame = true
        };

        for (int r = 0; r < rends.Length; r++)
        {
            Material[] shared = rends[r].sharedMaterials;
            state.originalSharedMats[r] = shared;
            state.fadedMats[r] = new Material[shared.Length];

            for (int m = 0; m < shared.Length; m++)
            {
                if (shared[m] == null) continue;
                Material clone = new Material(shared[m]);
                ConfigureURPTransparent(clone);
                state.fadedMats[r][m] = clone;
            }

            rends[r].materials = state.fadedMats[r];
        }

        return state;
    }

    private void ConfigureURPTransparent(Material mat)
    {
        // Ubah shader URP Lit / Simple Lit dari Opaque ke Transparent saat runtime
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
        if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
        if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);

        mat.DisableKeyword("_ALPHATEST_ON");
        mat.EnableKeyword("_ALPHABLEND_ON");
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.renderQueue = (int)RenderQueue.Transparent;
    }

    private void ApplyAlpha(FadedBuilding state, float alpha)
    {
        for (int r = 0; r < state.fadedMats.Length; r++)
        {
            Material[] mats = state.fadedMats[r];
            for (int m = 0; m < mats.Length; m++)
            {
                Material mat = mats[m];
                if (mat == null) continue;

                if (mat.HasProperty("_BaseColor"))
                {
                    Color c = mat.GetColor("_BaseColor");
                    c.a = alpha;
                    mat.SetColor("_BaseColor", c);
                }
                if (mat.HasProperty("_Color"))
                {
                    Color c = mat.GetColor("_Color");
                    c.a = alpha;
                    mat.SetColor("_Color", c);
                }
            }
        }
    }

    private void RestoreOriginalMaterials(FadedBuilding state)
    {
        for (int r = 0; r < state.renderers.Length; r++)
        {
            if (state.renderers[r] != null)
            {
                state.renderers[r].sharedMaterials = state.originalSharedMats[r];
            }

            Material[] clones = state.fadedMats[r];
            for (int m = 0; m < clones.Length; m++)
            {
                if (clones[m] != null) Destroy(clones[m]);
            }
        }
    }
}