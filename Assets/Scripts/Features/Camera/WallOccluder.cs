using System.Collections.Generic;
using UnityEngine;
using FarmBeware.Core.Runtime;

namespace FeaturesCamera
{
    /// <summary>
    /// Per-wall occlusion transparency controller.
    /// Handles fade in/out when wall occludes camera view of player.
    /// </summary>
    public class WallOccluder : MonoBehaviour, IOccluder
    {
        [Header("Settings")]
        [Tooltip("Target alpha when wall is occluding (0 = invisible, 1 = opaque)")]
        [Range(0f, 1f)]
        public float transparentAlpha = 0.15f;

        [Tooltip("Fade speed (higher = faster)")]
        public float fadeSpeed = 4.8f;

        [Header("References (auto-assigned if empty)")]
        [SerializeField] private MeshRenderer meshRenderer;
        [SerializeField] private Material originalMaterial;
        [SerializeField] private Material transparentMaterial;

        [Header("Grouping")]
        [Tooltip("The wall group this segment belongs to. When occluded, all segments in this group fade together.")]
        [SerializeField] private WallOcclusionGroup group;
        public WallOcclusionGroup Group
        {
            get
            {
                if (group == null && transform.parent != null)
                {
                    group = transform.parent.GetComponent<WallOcclusionGroup>();
                }
                return group;
            }
            set => group = value;
        }

        // Multi-material support
        private Material[] originalMaterials;
        private Material[] transparentMaterials;
        private bool isUsingTransparentMaterials = false;

        // Runtime
        private float currentAlpha = 1f;
        private bool isOccluding = false;
        private bool isInitialized = false;
        private LODGroup lodGroup;

        public bool IsOccluding => isOccluding;
        public float CurrentAlpha => currentAlpha;
        public Material[] OriginalMaterials => originalMaterials;

        private void Awake()
        {
            Initialize();
        }

        [Header("Linked Renderers (for attached objects like mirrors)")]
        [SerializeField] private List<Renderer> additionalRenderers = new List<Renderer>();
        public List<Renderer> AdditionalRenderers => additionalRenderers;

        [Tooltip("If true, linked additional renderers (such as attached wall mirrors) will fade to 0 alpha and disable completely when this wall fades.")]
        [SerializeField] private bool hideAdditionalRenderersOnFade = true;
        public bool HideAdditionalRenderersOnFade
        {
            get => hideAdditionalRenderersOnFade;
            set => hideAdditionalRenderersOnFade = value;
        }

        private List<Material[]> additionalOriginalMaterialsList = new List<Material[]>();
        private List<Material[]> additionalTransparentMaterialsList = new List<Material[]>();
        private List<bool> additionalUsingTransparentList = new List<bool>();

        private void Initialize()
        {
            if (isInitialized) return;

            if (lodGroup == null)
                lodGroup = GetComponent<LODGroup>();
                if (lodGroup == null) lodGroup = GetComponentInParent<LODGroup>();

            // Auto-get MeshRenderer
            if (meshRenderer == null)
                meshRenderer = GetComponent<MeshRenderer>();

            // Store original materials
            if (meshRenderer != null)
            {
                var mats = meshRenderer.sharedMaterials;
                bool isClean = mats != null && mats.Length > 0 && mats[0] != null &&
                    !mats[0].name.Contains("Transparent_Instance") &&
                    !mats[0].name.Contains("Mat_Highlight");

                if (isClean || originalMaterials == null || originalMaterials.Length == 0)
                {
                    originalMaterials = mats;
                    if (originalMaterial == null && originalMaterials != null && originalMaterials.Length > 0)
                        originalMaterial = originalMaterials[0];
                }
            }

            // Create transparent material instance
            CreateTransparentMaterial();

            currentAlpha = 1f;
            isInitialized = true;
        }

        private void SetupTransparentMaterialProperties(Material mat)
        {
            if (mat == null) return;
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);

            // Disable specular highlights and environment reflections on transparent materials to avoid glares/solid-looking reflections
            if (mat.HasProperty("_EnvironmentReflections")) mat.SetFloat("_EnvironmentReflections", 0f);
            if (mat.HasProperty("_SpecularHighlights")) mat.SetFloat("_SpecularHighlights", 0f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
            if (mat.HasProperty("_SrcBlendAlpha")) mat.SetFloat("_SrcBlendAlpha", 1f);
            if (mat.HasProperty("_DstBlendAlpha")) mat.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);

            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.DisableKeyword("_ALPHAMODULATE_ON");
            mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            mat.EnableKeyword("_RECEIVE_SHADOWS_OFF");
            mat.renderQueue = 3000;
        }

        private void OnDestroy()
        {
            DestroyTransparentMaterials();
        }

        private void DestroyTransparentMaterials()
        {
            if (transparentMaterials != null)
            {
                for (int i = 0; i < transparentMaterials.Length; i++)
                {
                    if (transparentMaterials[i] != null)
                        RuntimeUnityHelpers.SafeDestroy(transparentMaterials[i]);
                }
                transparentMaterials = null;
            }
            transparentMaterial = null;

            if (additionalTransparentMaterialsList != null)
            {
                for (int i = 0; i < additionalTransparentMaterialsList.Count; i++)
                {
                    var arr = additionalTransparentMaterialsList[i];
                    if (arr == null) continue;
                    for (int m = 0; m < arr.Length; m++)
                    {
                        if (arr[m] != null)
                            RuntimeUnityHelpers.SafeDestroy(arr[m]);
                    }
                }
                additionalTransparentMaterialsList.Clear();
            }
        }

        private void CreateTransparentMaterial()
        {
            DestroyTransparentMaterials();
            // Load base transparent template from assets
            var baseTransparentMat = Resources.Load<Material>("Materials/Walls/Mat_Wall_Transparent");
            if (baseTransparentMat == null) {
#if UNITY_EDITOR
                var guids = UnityEditor.AssetDatabase.FindAssets("Mat_Wall_Transparent t:Material");
                if (guids.Length > 0) {
                    string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[0]);
                    baseTransparentMat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(path);
                }
#endif
            }

            // Create transparent variants for all submeshes on meshRenderer
            if (originalMaterials != null && originalMaterials.Length > 0)
            {
                transparentMaterials = new Material[originalMaterials.Length];
                for (int i = 0; i < originalMaterials.Length; i++)
                {
                    var orig = originalMaterials[i];
                    if (orig == null) continue;

                    Material tMat = null;
                    if (baseTransparentMat != null)
                    {
                        tMat = new Material(baseTransparentMat);
                        if (orig.HasProperty("_BaseMap") && orig.GetTexture("_BaseMap") != null)
                        {
                            tMat.SetTexture("_BaseMap", orig.GetTexture("_BaseMap"));
                            tMat.SetTextureScale("_BaseMap", orig.GetTextureScale("_BaseMap"));
                            tMat.SetTextureOffset("_BaseMap", orig.GetTextureOffset("_BaseMap"));
                        }
                        else if (orig.HasProperty("_MainTex") && orig.GetTexture("_MainTex") != null)
                        {
                            tMat.SetTexture("_MainTex", orig.GetTexture("_MainTex"));
                            tMat.SetTextureScale("_MainTex", orig.GetTextureScale("_MainTex"));
                            tMat.SetTextureOffset("_MainTex", orig.GetTextureOffset("_MainTex"));
                        }

                        if (orig.HasProperty("_BaseColor"))
                            tMat.SetColor("_BaseColor", orig.GetColor("_BaseColor"));
                        else if (orig.HasProperty("_Color"))
                            tMat.SetColor("_Color", orig.GetColor("_Color"));
                    }
                    else
                    {
                        tMat = new Material(orig);
                    }

                    SetupTransparentMaterialProperties(tMat);
                    tMat.name = orig.name + "_Transparent_Instance";
                    transparentMaterials[i] = tMat;
                }
                if (transparentMaterials.Length > 0)
                    transparentMaterial = transparentMaterials[0];
            }

            // Create transparent materials for additional renderers
            var oldOrigList = new List<Material[]>(additionalOriginalMaterialsList);
            additionalOriginalMaterialsList.Clear();
            additionalTransparentMaterialsList.Clear();
            additionalUsingTransparentList.Clear();
            for (int i = 0; i < additionalRenderers.Count; i++)
            {
                additionalUsingTransparentList.Add(false);
                var rend = additionalRenderers[i];
                if (rend == null)
                {
                    additionalOriginalMaterialsList.Add(null);
                    additionalTransparentMaterialsList.Add(null);
                    continue;
                }

                Material[] origMats = null;
                if (i < oldOrigList.Count && oldOrigList[i] != null && oldOrigList[i].Length > 0 &&
                    oldOrigList[i][0] != null && !oldOrigList[i][0].name.Contains("Transparent_"))
                {
                    origMats = oldOrigList[i];
                }
                else
                {
                    var currentMats = rend.sharedMaterials;
                    if (currentMats != null && currentMats.Length > 0 && currentMats[0] != null && currentMats[0].name.Contains("Transparent_"))
                    {
                        var cleanMats = new Material[currentMats.Length];
                        for (int cm = 0; cm < currentMats.Length; cm++)
                        {
                            if (currentMats[cm] != null)
                            {
                                string baseName = currentMats[cm].name;
                                int idx = baseName.IndexOf("_Transparent_");
                                if (idx > 0) baseName = baseName.Substring(0, idx);
#if UNITY_EDITOR
                                var guids = UnityEditor.AssetDatabase.FindAssets($"{baseName} t:Material");
                                for (int g = 0; g < guids.Length; g++)
                                {
                                    var loaded = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(UnityEditor.AssetDatabase.GUIDToAssetPath(guids[g]));
                                    if (loaded != null && loaded.name == baseName)
                                    {
                                        cleanMats[cm] = loaded;
                                        break;
                                    }
                                }
#endif
                                if (cleanMats[cm] == null) cleanMats[cm] = currentMats[cm];
                            }
                        }
                        origMats = cleanMats;
                    }
                    else
                    {
                        origMats = currentMats;
                    }
                }
                additionalOriginalMaterialsList.Add(origMats);

                Material[] addTransMats = new Material[origMats != null ? origMats.Length : 0];
                for (int m = 0; m < (origMats != null ? origMats.Length : 0); m++)
                {
                    var orig = origMats[m];
                    if (orig == null) continue;
                    Material tMat = null;
                    if (baseTransparentMat != null)
                    {
                        tMat = new Material(baseTransparentMat);
                        if (orig.HasProperty("_BaseMap") && orig.GetTexture("_BaseMap") != null)
                        {
                            tMat.SetTexture("_BaseMap", orig.GetTexture("_BaseMap"));
                            tMat.SetTextureScale("_BaseMap", orig.GetTextureScale("_BaseMap"));
                            tMat.SetTextureOffset("_BaseMap", orig.GetTextureOffset("_BaseMap"));
                        }
                        else if (orig.HasProperty("_MainTex") && orig.GetTexture("_MainTex") != null)
                        {
                            tMat.SetTexture("_MainTex", orig.GetTexture("_MainTex"));
                            tMat.SetTextureScale("_MainTex", orig.GetTextureScale("_MainTex"));
                            tMat.SetTextureOffset("_MainTex", orig.GetTextureOffset("_MainTex"));
                        }
                        if (orig.HasProperty("_BaseColor"))
                            tMat.SetColor("_BaseColor", orig.GetColor("_BaseColor"));
                        else if (orig.HasProperty("_Color"))
                            tMat.SetColor("_Color", orig.GetColor("_Color"));
                    }
                    else
                    {
                        tMat = new Material(orig);
                    }
                    SetupTransparentMaterialProperties(tMat);
                    tMat.name = orig.name + "_Transparent_Add_" + i + "_" + m;
                    addTransMats[m] = tMat;
                }
                additionalTransparentMaterialsList.Add(addTransMats);
            }
        }

        /// <summary>
        /// Reinitializes materials and renderers. Call after modifying additionalRenderers at runtime or in editor.
        /// </summary>
        public void Reinitialize()
        {
            isInitialized = false;
            Initialize();
        }

        private void Update()
        {
            if (!isInitialized) Initialize();
            FadeAlpha();
        }

        /// <summary>
        /// Call this to set whether this wall is currently occluding the view
        /// </summary>
        public void SetOccluding(bool occluding)
        {
            if (!isInitialized) Initialize();
            isOccluding = occluding;
        }

        private void FadeAlpha()
        {
            if (!isInitialized) Initialize();
            else if (additionalRenderers != null && additionalTransparentMaterialsList.Count != additionalRenderers.Count)
            {
                CreateTransparentMaterial();
            }

            if (meshRenderer == null && (additionalRenderers == null || additionalRenderers.Count == 0)) return;

            float targetAlpha = isOccluding ? transparentAlpha : 1f;

            // Only poll/swap sharedMaterials when alpha or swap state actually needs transitioning (avoids per-frame Material[] alloc)
            bool needsFadeUpdate = !Mathf.Approximately(currentAlpha, targetAlpha);
            if (!needsFadeUpdate && isUsingTransparentMaterials == (currentAlpha < 1f))
            {
                return;
            }

            // Smooth fade using MoveTowards for consistent speed
            currentAlpha = Mathf.MoveTowards(currentAlpha, targetAlpha, fadeSpeed * Time.deltaTime);

            // Apply alpha to main renderer materials
            if (meshRenderer != null && transparentMaterials != null && transparentMaterials.Length > 0)
            {
                for (int i = 0; i < transparentMaterials.Length; i++)
                {
                    if (transparentMaterials[i] != null)
                    {
                        if (transparentMaterials[i].HasProperty("_BaseColor"))
                        {
                            Color c = transparentMaterials[i].GetColor("_BaseColor");
                            c.a = currentAlpha;
                            transparentMaterials[i].SetColor("_BaseColor", c);
                        }
                        if (transparentMaterials[i].HasProperty("_Color"))
                        {
                            Color c = transparentMaterials[i].GetColor("_Color");
                            c.a = currentAlpha;
                            transparentMaterials[i].SetColor("_Color", c);
                        }
                    }
                }

                bool needsTransparentMaterials = !isUsingTransparentMaterials;

                if (currentAlpha < 1f && needsTransparentMaterials)
                {
                    // Sync latest textures (e.g. for dynamic textures like mirror render textures)
                    if (originalMaterials != null)
                    {
                        for (int i = 0; i < Mathf.Min(originalMaterials.Length, transparentMaterials.Length); i++)
                        {
                            var orig = originalMaterials[i];
                            var trans = transparentMaterials[i];
                            if (orig != null && trans != null)
                            {
                                if (orig.HasProperty("_BaseMap") && trans.HasProperty("_BaseMap"))
                                {
                                    var tex = orig.GetTexture("_BaseMap");
                                    if (tex != null && trans.GetTexture("_BaseMap") != tex)
                                        trans.SetTexture("_BaseMap", tex);
                                }
                                else if (orig.HasProperty("_MainTex") && trans.HasProperty("_MainTex"))
                                {
                                    var tex = orig.GetTexture("_MainTex");
                                    if (tex != null && trans.GetTexture("_MainTex") != tex)
                                        trans.SetTexture("_MainTex", tex);
                                }
                            }
                        }
                    }

                    meshRenderer.sharedMaterials = transparentMaterials;
                    isUsingTransparentMaterials = true;
                }
                else if (currentAlpha >= 1f && isUsingTransparentMaterials)
                {
                    meshRenderer.sharedMaterials = originalMaterials;
                    isUsingTransparentMaterials = false;
                }
            }

            // Apply alpha to additional renderers
            if (additionalRenderers != null && additionalRenderers.Count > 0)
            {
                float addTargetAlpha = hideAdditionalRenderersOnFade ? 0f : transparentAlpha;
                float addCurrentAlpha;
                if (hideAdditionalRenderersOnFade)
                {
                    float denom = Mathf.Max(0.01f, 1f - transparentAlpha);
                    addCurrentAlpha = Mathf.Clamp01((currentAlpha - transparentAlpha) / denom);
                }
                else
                {
                    addCurrentAlpha = currentAlpha;
                }

                for (int i = 0; i < additionalRenderers.Count; i++)
                {
                    var rend = additionalRenderers[i];
                    if (rend == null) continue;

                    var transMats = i < additionalTransparentMaterialsList.Count ? additionalTransparentMaterialsList[i] : null;
                    var origMats = i < additionalOriginalMaterialsList.Count ? additionalOriginalMaterialsList[i] : null;

                    if (transMats == null || origMats == null) continue;

                    for (int m = 0; m < transMats.Length; m++)
                    {
                        if (transMats[m] != null)
                        {
                            if (transMats[m].HasProperty("_BaseColor"))
                            {
                                Color c = transMats[m].GetColor("_BaseColor");
                                c.a = addCurrentAlpha;
                                transMats[m].SetColor("_BaseColor", c);
                            }
                            if (transMats[m].HasProperty("_Color"))
                            {
                                Color c = transMats[m].GetColor("_Color");
                                c.a = addCurrentAlpha;
                                transMats[m].SetColor("_Color", c);
                            }
                        }
                    }

                    bool isTrans = i < additionalUsingTransparentList.Count && additionalUsingTransparentList[i];
                    bool needsAddTrans = !isTrans;
                    if (currentAlpha < 1f && needsAddTrans)
                    {
                        // Sync dynamic textures to additional transparent materials
                        for (int m = 0; m < Mathf.Min(origMats.Length, transMats.Length); m++)
                        {
                            var orig = origMats[m];
                            var trans = transMats[m];
                            if (orig != null && trans != null)
                            {
                                if (orig.HasProperty("_BaseMap") && trans.HasProperty("_BaseMap"))
                                {
                                    var tex = orig.GetTexture("_BaseMap");
                                    if (tex != null && trans.GetTexture("_BaseMap") != tex)
                                        trans.SetTexture("_BaseMap", tex);
                                    trans.SetTextureScale("_BaseMap", orig.GetTextureScale("_BaseMap"));
                                    trans.SetTextureOffset("_BaseMap", orig.GetTextureOffset("_BaseMap"));
                                }
                                else if (orig.HasProperty("_MainTex") && trans.HasProperty("_MainTex"))
                                {
                                    var tex = orig.GetTexture("_MainTex");
                                    if (tex != null && trans.GetTexture("_MainTex") != tex)
                                        trans.SetTexture("_MainTex", tex);
                                    trans.SetTextureScale("_MainTex", orig.GetTextureScale("_MainTex"));
                                    trans.SetTextureOffset("_MainTex", orig.GetTextureOffset("_MainTex"));
                                }
                            }
                        }

                        rend.sharedMaterials = transMats;
                        if (i < additionalUsingTransparentList.Count)
                            additionalUsingTransparentList[i] = true;
                    }
                    else if (currentAlpha >= 1f && isTrans)
                    {
                        rend.sharedMaterials = origMats;
                        if (i < additionalUsingTransparentList.Count)
                            additionalUsingTransparentList[i] = false;
                    }

                    if (addTargetAlpha <= 0.01f)
                    {
                        bool shouldBeEnabled = addCurrentAlpha > 0.01f;
                        if (rend.enabled != shouldBeEnabled)
                            rend.enabled = shouldBeEnabled;
                    }
                    else if (!rend.enabled && lodGroup == null)
                    {
                        rend.enabled = true;
                    }
                }
            }

            if (meshRenderer != null)
            {
                if (transparentAlpha <= 0.01f)
                {
                    bool shouldBeEnabled = currentAlpha > 0.01f;
                    if (meshRenderer.enabled != shouldBeEnabled)
                        meshRenderer.enabled = shouldBeEnabled;
                }
                else if (!meshRenderer.enabled && lodGroup == null)
                {
                    meshRenderer.enabled = true;
                }
            }
        }

        /// <summary>
        /// Instantly snaps this wall and all attached renderers back to fully opaque with zero transition latency.
        /// Useful during camera mode switches (e.g. Wardrobe or Trophy mode).
        /// </summary>
        public void ForceOpaque()
        {
            currentAlpha = 1f;
            isOccluding = false;

            if (meshRenderer != null)
            {
                if (lodGroup == null) meshRenderer.enabled = true;
                if (originalMaterials != null && originalMaterials.Length > 0)
                {
                    meshRenderer.sharedMaterials = originalMaterials;
                    isUsingTransparentMaterials = false;
                }
            }

            if (additionalRenderers != null)
            {
                for (int i = 0; i < additionalRenderers.Count; i++)
                {
                    var rend = additionalRenderers[i];
                    if (rend != null)
                    {
                        if (lodGroup == null) rend.enabled = true;
                        var origMats = i < additionalOriginalMaterialsList.Count ? additionalOriginalMaterialsList[i] : null;
                        if (origMats != null && origMats.Length > 0)
                        {
                            rend.sharedMaterials = origMats;
                        }
                        if (i < additionalUsingTransparentList.Count)
                            additionalUsingTransparentList[i] = false;
                    }
                }
            }
        }

        // Reset to original state (call on scene unload or disable)
        private void OnDisable()
        {
            if (meshRenderer != null)
            {
                if (lodGroup == null) meshRenderer.enabled = true;
                if (originalMaterials != null && originalMaterials.Length > 0)
                {
                    meshRenderer.sharedMaterials = originalMaterials;
                    isUsingTransparentMaterials = false;
                }
            }

            // Restore additional renderers
            if (additionalRenderers != null)
            {
                for (int i = 0; i < additionalRenderers.Count; i++)
                {
                    var rend = additionalRenderers[i];
                    if (rend != null && lodGroup == null) rend.enabled = true;
                    var origMats = i < additionalOriginalMaterialsList.Count ? additionalOriginalMaterialsList[i] : null;
                    if (rend != null && origMats != null && origMats.Length > 0)
                    {
                        rend.sharedMaterials = origMats;
                    }
                    if (i < additionalUsingTransparentList.Count)
                        additionalUsingTransparentList[i] = false;
                }
            }
        }

        private void OnValidate()
        {
            if (meshRenderer == null)
                meshRenderer = GetComponent<MeshRenderer>();
        }
    }
}