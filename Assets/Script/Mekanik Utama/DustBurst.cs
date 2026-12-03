using UnityEngine;

/// <summary>
/// Ledakan partikel kecil (tanpa aset tambahan) saat debu bersih / dikotori lagi.
/// Pemakaian: DustBurst.Spawn(posisi, warna);
/// </summary>
public static class DustBurst
{
    private static Material material;
    private static bool warned;

    public static void Spawn(Vector3 position, Color color, int count = 14)
    {
        Material mat = GetMaterial();

        if (mat == null)
            return;

        GameObject go = new GameObject("DustBurst");
        go.transform.position = position;

        ParticleSystem ps = go.AddComponent<ParticleSystem>();

        // Hentikan dulu agar pengaturan durasi boleh diubah.
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.duration = 0.5f;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
        main.startColor = color;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.stopAction = ParticleSystemStopAction.Destroy;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBurst(0, new ParticleSystem.Burst(0f, (short)count));

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.2f;

        // Memudar di akhir hidup partikel.
        ParticleSystem.ColorOverLifetimeModule fade = ps.colorOverLifetime;
        fade.enabled = true;

        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(Color.white, 0f),
                new GradientColorKey(Color.white, 1f)
            },
            new[]
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(0f, 1f)
            });

        fade.color = gradient;

        ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
        psr.material = mat;
        psr.sortingOrder = 50;

        ps.Play();
    }

    private static Material GetMaterial()
    {
        if (material != null)
            return material;

        Shader shader = Shader.Find("Sprites/Default");

        if (shader == null)
        {
            if (!warned)
            {
                Debug.LogWarning(
                    "[DustBurst] Shader 'Sprites/Default' tidak ditemukan. Partikel dilewati.");
                warned = true;
            }

            return null;
        }

        material = new Material(shader);
        material.mainTexture = Texture2D.whiteTexture;

        return material;
    }
}
