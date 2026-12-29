using UnityEngine;

/// <summary>
/// Efek partikel berlapis tanpa aset eksternal untuk menyapu debu,
/// penyegelan sarang tikus (RatNest), dan jepretan perangkap (RatTrap).
/// Otomatis menyesuaikan Sorting Layer teratas di setiap sektor.
/// </summary>
public static class DustBurst
{
    private const int MinSortingOrder = 60;

    private static Material softMaterial;
    private static Material crispMaterial;
    private static Texture2D softCircleTex;
    private static Texture2D diamondSparkTex;
    private static bool warned;

    // =====================================
    // 1. EFEK STANDAR (DEBU / SAPU)
    // =====================================

    public static void Spawn(Vector3 position, Color color, int count = 14)
    {
        Material mat = GetSoftMaterial();
        if (mat == null)
            return;

        GetTopWorldSorting(out int layerId, out int baseOrder);
        GameObject root = CreateRoot("DustBurst", position, 1.1f);

        ParticleSystem ps = AddLayer(
            root.transform,
            "DustPuffs",
            mat,
            count: Mathf.Max(1, count),
            lifetimeMin: 0.35f,
            lifetimeMax: 0.70f,
            speedMin: 1.4f,
            speedMax: 3.2f,
            sizeMin: 0.14f,
            sizeMax: 0.28f,
            startColor: color,
            endColor: new Color(color.r, color.g, color.b, 0f),
            radius: 0.22f,
            gravity: 0f,
            dampen: 0.18f,
            shrinkToZero: true,
            sortingLayerId: layerId,
            sortingOrder: baseOrder);

        ps.Play();
    }

    // =====================================
    // 2. EFEK SPESIAL SARANG TIKUS (RAT NEST)
    // =====================================

    public static void SpawnNestSeal(Vector3 position)
    {
        Material soft = GetSoftMaterial();
        Material crisp = GetCrispMaterial();
        if (soft == null || crisp == null)
            return;

        GetTopWorldSorting(out int layerId, out int baseOrder);
        GameObject root = CreateRoot("NestSealBurst", position, 1.5f);

        ParticleSystem smoke = AddLayer(
            root.transform,
            "NestSmoke",
            soft,
            count: 22,
            lifetimeMin: 0.50f,
            lifetimeMax: 0.95f,
            speedMin: 1.6f,
            speedMax: 4.0f,
            sizeMin: 0.28f,
            sizeMax: 0.52f,
            startColor: new Color(0.54f, 0.38f, 0.24f, 0.95f),
            endColor: new Color(0.76f, 0.68f, 0.56f, 0f),
            radius: 0.32f,
            gravity: -0.15f,
            dampen: 0.24f,
            shrinkToZero: false,
            sortingLayerId: layerId,
            sortingOrder: baseOrder);

        ParticleSystem debris = AddLayer(
            root.transform,
            "NestDebris",
            crisp,
            count: 14,
            lifetimeMin: 0.40f,
            lifetimeMax: 0.75f,
            speedMin: 2.2f,
            speedMax: 4.8f,
            sizeMin: 0.10f,
            sizeMax: 0.19f,
            startColor: new Color(0.36f, 0.23f, 0.13f, 1f),
            endColor: new Color(0.36f, 0.23f, 0.13f, 0f),
            radius: 0.25f,
            gravity: 0.85f,
            dampen: 0.10f,
            shrinkToZero: true,
            sortingLayerId: layerId,
            sortingOrder: baseOrder + 1,
            spinDegrees: 420f);

        ParticleSystem goldSparks = AddLayer(
            root.transform,
            "SealGoldSparks",
            crisp,
            count: 18,
            lifetimeMin: 0.55f,
            lifetimeMax: 1.05f,
            speedMin: 1.2f,
            speedMax: 3.4f,
            sizeMin: 0.12f,
            sizeMax: 0.24f,
            startColor: new Color(1f, 0.84f, 0.32f, 1f),
            endColor: new Color(1f, 0.96f, 0.75f, 0f),
            radius: 0.35f,
            gravity: -0.45f,
            dampen: 0.15f,
            shrinkToZero: true,
            sortingLayerId: layerId,
            sortingOrder: baseOrder + 2,
            spinDegrees: 240f);

        ParticleSystem shockwave = AddShockwaveRing(
            root.transform,
            "SealShockwave",
            soft,
            startSize: 0.35f,
            endSize: 2.4f,
            lifetime: 0.36f,
            color: new Color(0.95f, 0.78f, 0.35f, 0.85f),
            sortingLayerId: layerId,
            sortingOrder: baseOrder + 3);

        smoke.Play();
        debris.Play();
        goldSparks.Play();
        shockwave.Play();
    }

    // =====================================
    // 3. EFEK SPESIAL PERANGKAP TIKUS (RAT TRAP)
    // =====================================

    public static void SpawnTrapSnap(Vector3 position)
    {
        Material soft = GetSoftMaterial();
        Material crisp = GetCrispMaterial();
        if (soft == null || crisp == null)
            return;

        GetTopWorldSorting(out int layerId, out int baseOrder);
        GameObject root = CreateRoot("TrapSnapBurst", position, 1.1f);

        ParticleSystem flash = AddShockwaveRing(
            root.transform,
            "SnapFlash",
            soft,
            startSize: 0.95f,
            endSize: 0.15f,
            lifetime: 0.14f,
            color: new Color(1f, 0.96f, 0.80f, 1f),
            sortingLayerId: layerId,
            sortingOrder: baseOrder + 3);

        ParticleSystem sparks = AddLayer(
            root.transform,
            "SnapSparks",
            crisp,
            count: 18,
            lifetimeMin: 0.22f,
            lifetimeMax: 0.45f,
            speedMin: 3.4f,
            speedMax: 6.5f,
            sizeMin: 0.09f,
            sizeMax: 0.18f,
            startColor: new Color(1f, 0.90f, 0.45f, 1f),
            endColor: new Color(1f, 0.52f, 0.15f, 0f),
            radius: 0.12f,
            gravity: 0.35f,
            dampen: 0.32f,
            shrinkToZero: true,
            sortingLayerId: layerId,
            sortingOrder: baseOrder + 2,
            spinDegrees: 540f);

        ParticleSystem dust = AddLayer(
            root.transform,
            "SnapDust",
            soft,
            count: 10,
            lifetimeMin: 0.28f,
            lifetimeMax: 0.52f,
            speedMin: 1.1f,
            speedMax: 2.5f,
            sizeMin: 0.18f,
            sizeMax: 0.32f,
            startColor: new Color(0.86f, 0.82f, 0.74f, 0.80f),
            endColor: new Color(0.86f, 0.82f, 0.74f, 0f),
            radius: 0.18f,
            gravity: 0f,
            dampen: 0.22f,
            shrinkToZero: false,
            sortingLayerId: layerId,
            sortingOrder: baseOrder);

        flash.Play();
        sparks.Play();
        dust.Play();
    }

    // =====================================
    // DETEKSI SORTING LAYER TERATAS SCENE
    // =====================================

    private static void GetTopWorldSorting(out int bestLayerId, out int bestOrder)
    {
        bestLayerId = 0;
        int bestLayerValue = int.MinValue;
        int highestOrderInLayer = 0;

        Renderer[] renderers = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null || !r.enabled || r is ParticleSystemRenderer)
                continue;

            if (r.GetComponentInParent<Canvas>() != null)
                continue;

            int layerVal = SortingLayer.GetLayerValueFromID(r.sortingLayerID);
            if (layerVal > bestLayerValue)
            {
                bestLayerValue = layerVal;
                bestLayerId = r.sortingLayerID;
                highestOrderInLayer = r.sortingOrder;
            }
            else if (layerVal == bestLayerValue && r.sortingOrder > highestOrderInLayer)
            {
                highestOrderInLayer = r.sortingOrder;
            }
        }

        if (bestLayerValue == int.MinValue)
        {
            SortingLayer[] layers = SortingLayer.layers;
            if (layers != null && layers.Length > 0)
                bestLayerId = layers[layers.Length - 1].id;
        }

        bestOrder = Mathf.Max(MinSortingOrder, highestOrderInLayer + 25);
    }

    // =====================================
    // PEMBANGUN LAYER PARTIKEL
    // =====================================

    private static GameObject CreateRoot(string name, Vector3 position, float autoDestroySeconds)
    {
        GameObject root = new GameObject(name);
        root.transform.position = new Vector3(position.x, position.y, 0f);
        Object.Destroy(root, autoDestroySeconds);
        return root;
    }

    private static ParticleSystem AddLayer(
        Transform parent,
        string name,
        Material mat,
        int count,
        float lifetimeMin,
        float lifetimeMax,
        float speedMin,
        float speedMax,
        float sizeMin,
        float sizeMax,
        Color startColor,
        Color endColor,
        float radius,
        float gravity,
        float dampen,
        bool shrinkToZero,
        int sortingLayerId,
        int sortingOrder,
        float spinDegrees = 0f)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.duration = lifetimeMax;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifetimeMin, lifetimeMax);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
        main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
        main.startColor = Color.white;
        main.gravityModifier = gravity;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        if (spinDegrees > 0f)
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[]
        {
            new ParticleSystem.Burst(0f, (short)Mathf.Max(1, count))
        });

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius;

        if (dampen > 0f)
        {
            ParticleSystem.LimitVelocityOverLifetimeModule drag = ps.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.limit = 0.25f;
            drag.dampen = dampen;
        }

        if (spinDegrees > 0f)
        {
            ParticleSystem.RotationOverLifetimeModule rot = ps.rotationOverLifetime;
            rot.enabled = true;
            float rad = spinDegrees * Mathf.Deg2Rad;
            rot.z = new ParticleSystem.MinMaxCurve(-rad, rad);
        }

        if (shrinkToZero)
        {
            ParticleSystem.SizeOverLifetimeModule sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(
                1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
        }

        ParticleSystem.ColorOverLifetimeModule fade = ps.colorOverLifetime;
        fade.enabled = true;

        Color midColor = Color.Lerp(startColor, endColor, 0.35f);
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(startColor, 0f),
                new GradientColorKey(midColor, 0.35f),
                new GradientColorKey(endColor, 1f)
            },
            new[]
            {
                new GradientAlphaKey(startColor.a, 0f),
                new GradientAlphaKey(midColor.a * 0.85f, 0.35f),
                new GradientAlphaKey(0f, 1f)
            });
        fade.color = gradient;

        ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
        psr.material = mat;
        psr.sortingLayerID = sortingLayerId;
        psr.sortingOrder = sortingOrder;

        return ps;
    }

    private static ParticleSystem AddShockwaveRing(
        Transform parent,
        string name,
        Material mat,
        float startSize,
        float endSize,
        float lifetime,
        Color color,
        int sortingLayerId,
        int sortingOrder)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.duration = lifetime;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = lifetime;
        main.startSpeed = 0f;
        main.startSize = Mathf.Max(startSize, endSize);
        main.startColor = Color.white;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = false;

        float peak = Mathf.Max(0.01f, Mathf.Max(startSize, endSize));
        ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(
            1f, AnimationCurve.EaseInOut(0f, startSize / peak, 1f, endSize / peak));

        ParticleSystem.ColorOverLifetimeModule fade = ps.colorOverLifetime;
        fade.enabled = true;

        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(color, 0f), new GradientColorKey(color, 1f) },
            new[] { new GradientAlphaKey(color.a, 0f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;

        ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
        psr.material = mat;
        psr.sortingLayerID = sortingLayerId;
        psr.sortingOrder = sortingOrder;

        return ps;
    }

    // =====================================
    // MATERIAL & TEKSTUR PROSEDURAL
    // =====================================

    private static Material GetSoftMaterial()
    {
        if (softMaterial != null && softCircleTex != null)
            return softMaterial;

        Shader shader = FindSpriteShader();
        if (shader == null)
            return null;

        softMaterial = new Material(shader);
        softMaterial.mainTexture = GetSoftCircleTexture();
        return softMaterial;
    }

    private static Material GetCrispMaterial()
    {
        if (crispMaterial != null && diamondSparkTex != null)
            return crispMaterial;

        Shader shader = FindSpriteShader();
        if (shader == null)
            return null;

        crispMaterial = new Material(shader);
        crispMaterial.mainTexture = GetDiamondSparkTexture();
        return crispMaterial;
    }

    private static Shader FindSpriteShader()
    {
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null && !warned)
        {
            Debug.LogWarning("[DustBurst] Shader 'Sprites/Default' tidak ditemukan. Partikel dilewati.");
            warned = true;
        }
        return shader;
    }

    private static Texture2D GetSoftCircleTexture()
    {
        if (softCircleTex != null)
            return softCircleTex;

        const int size = 32;
        softCircleTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        softCircleTex.wrapMode = TextureWrapMode.Clamp;
        softCircleTex.filterMode = FilterMode.Bilinear;

        float center = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - center) / center;
                float dy = (y - center) / center;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.Clamp01(1f - dist);
                alpha *= alpha;
                softCircleTex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        softCircleTex.Apply(false, true);
        return softCircleTex;
    }

    private static Texture2D GetDiamondSparkTexture()
    {
        if (diamondSparkTex != null)
            return diamondSparkTex;

        const int size = 16;
        diamondSparkTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        diamondSparkTex.wrapMode = TextureWrapMode.Clamp;
        diamondSparkTex.filterMode = FilterMode.Bilinear;

        float center = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Abs(x - center) / center;
                float dy = Mathf.Abs(y - center) / center;
                float manhattan = dx + dy;
                float alpha = Mathf.Clamp01((1.15f - manhattan) * 2.2f);
                diamondSparkTex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        diamondSparkTex.Apply(false, true);
        return diamondSparkTex;
    }
}
