using UnityEngine;

public sealed class GemRenderTextures : MonoBehaviour
{
    [System.Serializable]
    private struct SceneGem
    {
        public RenderTexture Texture;
        public string DisplayName;
        public Color LabelColor;
    }

    [SerializeField, Tooltip("Optional scene camera outputs in GemType order: Ruby, Emerald, Sapphire, Amethyst, Topaz, Aquamarine, Rose Quartz.")]
    private SceneGem[] sceneGems = new SceneGem[MatchThreeBoard.GemTypeCount];

    [Header("Fallback Preview Rig")]
    [SerializeField] private GameObject[] gemModels;
    [SerializeField, Range(64, 256)] private int textureSize = 96;
    [SerializeField, Range(12, 60)] private int refreshRate = 24;
    [SerializeField, Min(0)] private float degreesPerSecond = 55;

    private static readonly Color[] GemColors =
    {
        new Color32(255, 68, 104, 255), new Color32(49, 230, 110, 255),
        new Color32(67, 116, 255, 255), new Color32(159, 83, 246, 255),
        new Color32(255, 193, 46, 255), new Color32(43, 224, 232, 255), new Color32(255, 117, 198, 255)
    };

    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private readonly RenderTexture[] textures = new RenderTexture[MatchThreeBoard.GemTypeCount];
    private readonly Transform[] models = new Transform[MatchThreeBoard.GemTypeCount];
    private readonly Camera[] cameras = new Camera[MatchThreeBoard.GemTypeCount];
    private Transform previewRoot;
    private float nextRefresh;
    private float angle;

    public static Color ColorFor(GemType type) => GemColors[(int)type];
    public Texture TextureFor(GemType type) => SceneGemFor((int)type).Texture ?? textures[(int)type];

    public string DisplayNameFor(GemType type)
    {
        var entry = SceneGemFor((int)type);
        return string.IsNullOrEmpty(entry.DisplayName) ? type.ToString() : entry.DisplayName;
    }

    public Color LabelColorFor(GemType type)
    {
        var entry = SceneGemFor((int)type);
        return entry.LabelColor.a > 0 ? entry.LabelColor : ColorFor(type);
    }

    private SceneGem SceneGemFor(int index) => sceneGems != null && index < sceneGems.Length ? sceneGems[index] : default;

    private void Awake()
    {
        for (int index = 0; gemModels != null && index < textures.Length && index < gemModels.Length; index++)
        {
            if (SceneGemFor(index).Texture != null || gemModels[index] == null) continue;
            if (previewRoot == null) SetUpFallbackRig();
            SetUpGem(index);
        }

        if (previewRoot != null) previewRoot.gameObject.SetActive(true);
    }

    private void SetUpFallbackRig()
    {
        previewRoot = new GameObject("Render Texture Previews").transform;
        previewRoot.SetParent(transform, false);
        previewRoot.localPosition = new Vector3(1000, 0, 0);
        previewRoot.gameObject.SetActive(false);
        AddLight("Key Light", new Vector3(36, -40, 0), 1.6f);
        AddLight("Fill Light", new Vector3(15, 150, -35), 0.9f);
    }

    private void SetUpGem(int index)
    {
        string gemName = ((GemType)index).ToString();
        var stage = new GameObject(gemName).transform;
        stage.SetParent(previewRoot, false);
        stage.localPosition = Vector3.right * (index * 12);

        var turntable = new GameObject("Spin").transform;
        turntable.SetParent(stage, false);
        GameObject model = Instantiate(gemModels[index], turntable);
        foreach (Behaviour behaviour in model.GetComponentsInChildren<Behaviour>(true)) behaviour.enabled = false;
        var renderers = model.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return;

        Bounds bounds = renderers[0].bounds;
        var properties = new MaterialPropertyBlock();
        foreach (Renderer renderer in renderers)
        {
            bounds.Encapsulate(renderer.bounds);
            renderer.GetPropertyBlock(properties);
            properties.SetColor(BaseColor, ColorFor((GemType)index));
            renderer.SetPropertyBlock(properties);
        }

        model.transform.position += turntable.position - bounds.center;
        float diameter = Mathf.Max(0.001f, Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z));
        turntable.localScale = Vector3.one * (1.36f / diameter);
        models[index] = turntable;

        var texture = new RenderTexture(textureSize, textureSize, 16, RenderTextureFormat.ARGB32)
        {
            name = $"{gemName} Gem Preview",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        texture.Create();
        textures[index] = texture;

        var camera = new GameObject("Preview Camera").AddComponent<Camera>();
        camera.transform.SetParent(stage, false);
        camera.transform.localPosition = new Vector3(0, 0.5f, -4);
        camera.transform.LookAt(stage.position);
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.clear;
        camera.orthographic = true;
        camera.orthographicSize = 1;
        camera.nearClipPlane = 0.1f;
        camera.farClipPlane = 8;
        camera.allowHDR = false;
        camera.allowMSAA = false;
        camera.targetTexture = texture;
        cameras[index] = camera;
    }

    private void AddLight(string lightName, Vector3 rotation, float intensity)
    {
        var light = new GameObject(lightName).AddComponent<Light>();
        light.transform.SetParent(previewRoot, false);
        light.transform.localEulerAngles = rotation;
        light.type = LightType.Directional;
        light.intensity = intensity;
        light.shadows = LightShadows.None;
    }

    private void LateUpdate()
    {
        if (previewRoot == null) return;
        angle = Mathf.Repeat(angle + degreesPerSecond * Time.unscaledDeltaTime, 360f);
        bool refresh = Time.unscaledTime >= nextRefresh;
        if (refresh) nextRefresh = Time.unscaledTime + 1f / refreshRate;
        for (int index = 0; index < cameras.Length; index++)
        {
            if (cameras[index] == null) continue;
            cameras[index].enabled = refresh;
            if (refresh) models[index].localEulerAngles = new Vector3(12, angle, 0);
        }
    }

    private void OnDestroy()
    {
        for (int index = 0; index < textures.Length; index++)
        {
            if (cameras[index] != null) cameras[index].targetTexture = null;
            if (textures[index] == null) continue;
            textures[index].Release();
            Destroy(textures[index]);
        }
    }
}
