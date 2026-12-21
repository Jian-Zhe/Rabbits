using UnityEngine;

[RequireComponent(typeof(Light))]
public class DungeonTorchLight : MonoBehaviour
{
    [Header("Flicker Settings")]
    [SerializeField] private float flickerAmplitude = 0.14f;
    [SerializeField] private float flickerSpeed = 4.8f;
    [SerializeField] private bool useSynchronizedFlicker = false;
    [SerializeField] private Color coolFlameTint = new Color(1.0f, 0.40f, 0.09f, 1.0f);
    [SerializeField] private Color warmFlameTint = new Color(1.0f, 0.60f, 0.20f, 1.0f);

    [Header("Visual Flame FX")]
    [SerializeField] private bool createFlameParticles = true;
    [SerializeField] private float flameScale = 1.0f;

    private Light _light;
    private float _baseIntensity;
    private float _noiseSeed;
    private Vector3 _baseLocalPos;

    private static Texture2D _sharedFlameTexture;
    private static Material _sharedFlameMaterial;

    private void Awake()
    {
        _light = GetComponent<Light>();
        _baseIntensity = _light != null ? _light.intensity : 20f;
        _baseLocalPos = transform.localPosition;

        if (useSynchronizedFlicker)
        {
            _noiseSeed = 42.0f;
        }
        else
        {
            Vector3 p = transform.position;
            _noiseSeed = Mathf.Abs(p.x * 17.31f + p.y * 31.73f + p.z * 47.19f) % 997f;
        }

        if (createFlameParticles)
        {
            BuildTorchFlameVisuals();
        }
    }

    private void Update()
    {
        if (_light == null) return;

        float t = Time.time * flickerSpeed + _noiseSeed;
        float n1 = Mathf.PerlinNoise(t, _noiseSeed * 0.13f);
        float n2 = Mathf.PerlinNoise(t * 2.4f + 19.7f, _noiseSeed * 0.37f);
        float combined = n1 * 0.65f + n2 * 0.35f; // [0..1]

        float delta = (combined - 0.5f) * 2f * flickerAmplitude;
        _light.intensity = Mathf.Max(0.1f, _baseIntensity * (1f + delta));
        _light.color = Color.Lerp(coolFlameTint, warmFlameTint, combined);

        // Subtle flame dance offset so shadows feel alive
        float jitterX = (n2 - 0.5f) * 0.025f;
        float jitterY = (n1 - 0.5f) * 0.030f;
        transform.localPosition = _baseLocalPos + new Vector3(jitterX, jitterY, 0f);
    }

    private void BuildTorchFlameVisuals()
    {
        if (transform.Find("TorchFlameFX") != null) return;

        Material mat = GetOrCreateFlameMaterial();
        if (mat == null) return;

        GameObject flameGo = new GameObject("TorchFlameFX");
        flameGo.transform.SetParent(transform, false);
        flameGo.transform.localPosition = new Vector3(0f, -0.05f, 0f);

        ParticleSystem ps = flameGo.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = true;
        main.playOnAwake = true;
        main.duration = 2f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.80f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.28f * flameScale, 0.58f * flameScale);
        main.startSize = new ParticleSystem.MinMaxCurve(0.20f * flameScale, 0.34f * flameScale);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1f, 0.88f, 0.45f, 0.95f),
            new Color(1f, 0.46f, 0.10f, 0.90f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 24;

        var emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 16f;

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 12f;
        shape.radius = 0.045f * flameScale;
        shape.rotation = new Vector3(-90f, 0f, 0f);

        var colorOverLife = ps.colorOverLifetime;
        colorOverLife.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new GradientColorKey[]
            {
                new GradientColorKey(new Color(1f, 0.96f, 0.72f), 0.0f),
                new GradientColorKey(new Color(1f, 0.56f, 0.14f), 0.45f),
                new GradientColorKey(new Color(0.75f, 0.16f, 0.04f), 0.85f),
                new GradientColorKey(new Color(0.25f, 0.04f, 0.01f), 1.0f)
            },
            new GradientAlphaKey[]
            {
                new GradientAlphaKey(0.0f, 0.0f),
                new GradientAlphaKey(0.95f, 0.15f),
                new GradientAlphaKey(0.65f, 0.65f),
                new GradientAlphaKey(0.0f, 1.0f)
            });
        colorOverLife.color = g;

        var sizeOverLife = ps.sizeOverLifetime;
        sizeOverLife.enabled = true;
        AnimationCurve sizeCurve = new AnimationCurve(
            new Keyframe(0.0f, 0.65f),
            new Keyframe(0.25f, 1.0f),
            new Keyframe(1.0f, 0.10f));
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.08f * flameScale;
        noise.frequency = 2.5f;

        var psr = flameGo.GetComponent<ParticleSystemRenderer>();
        psr.renderMode = ParticleSystemRenderMode.Billboard;
        psr.sharedMaterial = mat;
        psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        psr.receiveShadows = false;

        ps.Play();

        // Subtle rising sparks / embers
        GameObject emberGo = new GameObject("TorchEmbersFX");
        emberGo.transform.SetParent(transform, false);
        emberGo.transform.localPosition = new Vector3(0f, 0.04f, 0f);

        ParticleSystem eps = emberGo.AddComponent<ParticleSystem>();
        eps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var eMain = eps.main;
        eMain.loop = true;
        eMain.playOnAwake = true;
        eMain.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
        eMain.startSpeed = new ParticleSystem.MinMaxCurve(0.35f * flameScale, 0.75f * flameScale);
        eMain.startSize = new ParticleSystem.MinMaxCurve(0.025f * flameScale, 0.055f * flameScale);
        eMain.startColor = new Color(1f, 0.78f, 0.35f, 1f);
        eMain.simulationSpace = ParticleSystemSimulationSpace.World;
        eMain.maxParticles = 10;

        var eEmission = eps.emission;
        eEmission.enabled = true;
        eEmission.rateOverTime = 3.5f;

        var eShape = eps.shape;
        eShape.enabled = true;
        eShape.shapeType = ParticleSystemShapeType.Cone;
        eShape.angle = 22f;
        eShape.radius = 0.05f * flameScale;
        eShape.rotation = new Vector3(-90f, 0f, 0f);

        var eNoise = eps.noise;
        eNoise.enabled = true;
        eNoise.strength = 0.18f;
        eNoise.frequency = 1.6f;

        var eCol = eps.colorOverLifetime;
        eCol.enabled = true;
        Gradient eg = new Gradient();
        eg.SetKeys(
            new GradientColorKey[]
            {
                new GradientColorKey(new Color(1f, 0.9f, 0.55f), 0f),
                new GradientColorKey(new Color(1f, 0.42f, 0.1f), 1f)
            },
            new GradientAlphaKey[]
            {
                new GradientAlphaKey(0.95f, 0f),
                new GradientAlphaKey(0f, 1f)
            });
        eCol.color = eg;

        var epsr = emberGo.GetComponent<ParticleSystemRenderer>();
        epsr.renderMode = ParticleSystemRenderMode.Billboard;
        epsr.sharedMaterial = mat;
        epsr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        epsr.receiveShadows = false;

        eps.Play();
    }

    private static Material GetOrCreateFlameMaterial()
    {
        if (_sharedFlameMaterial != null) return _sharedFlameMaterial;

        if (_sharedFlameTexture == null)
        {
            const int size = 64;
            _sharedFlameTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            _sharedFlameTexture.wrapMode = TextureWrapMode.Clamp;
            Color[] pixels = new Color[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - r);
                    a = a * a * a;
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            _sharedFlameTexture.SetPixels(pixels);
            _sharedFlameTexture.Apply(false, true);
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader == null) return null;

        _sharedFlameMaterial = new Material(shader);
        _sharedFlameMaterial.name = "DungeonTorchFlame_Additive";
        if (_sharedFlameMaterial.HasProperty("_BaseMap")) _sharedFlameMaterial.SetTexture("_BaseMap", _sharedFlameTexture);
        if (_sharedFlameMaterial.HasProperty("_MainTex")) _sharedFlameMaterial.SetTexture("_MainTex", _sharedFlameTexture);
        if (_sharedFlameMaterial.HasProperty("_Surface")) _sharedFlameMaterial.SetFloat("_Surface", 1f); // Transparent
        if (_sharedFlameMaterial.HasProperty("_Blend")) _sharedFlameMaterial.SetFloat("_Blend", 2f); // Additive in URP Particles/Unlit
        if (_sharedFlameMaterial.HasProperty("_SrcBlend")) _sharedFlameMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        if (_sharedFlameMaterial.HasProperty("_DstBlend")) _sharedFlameMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
        if (_sharedFlameMaterial.HasProperty("_ZWrite")) _sharedFlameMaterial.SetInt("_ZWrite", 0);
        _sharedFlameMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        _sharedFlameMaterial.EnableKeyword("_BLENDMODE_ADD");
        _sharedFlameMaterial.renderQueue = 3000;

        return _sharedFlameMaterial;
    }
}

